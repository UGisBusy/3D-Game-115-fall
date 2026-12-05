using UnityEngine;

namespace PlayerSystem
{
    /// <summary>
    /// Drives the Player character's Animator from how the Player moves (visual only, no gameplay).
    ///   Charging (bool parameter) = the Bow is charging: the controller switches from the run to the walk.
    ///   Speed (float parameter) = flat speed / the active clip's reference speed (run: Walk Anim Speed,
    ///   charging: Charge Walk Anim Speed), smoothed. Each blends from a standing pose at 0 to its loop.
    ///   While moving, the clip plays faster or slower with the speed, so the feet roughly keep up.
    ///   Airborne (bool) + AirPhase (float, the jump clip's Motion Time): in the air the jump clip doesn't play
    ///   on its own; its frame follows the vertical speed, so the pose always matches the real arc:
    ///     going up at Jump Speed -> Air Window x (takeoff), 0 -> the middle (top), falling at Jump Speed or
    ///     faster -> Air Window y (about to land). Jumps, ledge drops and knockbacks all use it.
    ///   MoveRate (float): the run / walk states' playback rate.
    ///   Fire (trigger), upper body layer: a quick hand raise and lower when the fireball is fired
    ///   (charging itself just walks).
    ///   Blink: while the Player has invincibility time (after hurt / spawn / a bounce; not the dash) the
    ///   character switches between normal and faded (Faded Alpha) every Blink Interval.
    /// Characters: the save profile's character (UISystem.CharacterSelectMenu) is shown and animated, the others are turned off.
    /// The Animator must not apply root motion: the PlayerMotor moves the Player.
    /// Put it on the Player root, next to the PlayerMotor.
    /// </summary>
    [RequireComponent(typeof(PlayerMotor))]
    public class PlayerAnimator : MonoBehaviour
    {
        [Tooltip(
            "The characters' Animators (a child of the Player), in the Character Select Menu's order."
        )]
        [SerializeField]
        private Animator[] characters;

        [Tooltip(
            "Player speed (m/s) at which the run plays at its normal rate. Usually the Motor's Move Speed."
        )]
        [SerializeField]
        [Min(0.1f)]
        private float walkAnimSpeed = 4.5f;

        [Tooltip(
            "Player speed (m/s) at which the charging walk plays at its normal rate. "
                + "Usually Move Speed x the Bow's Charge Move Multiplier."
        )]
        [SerializeField]
        [Min(0.1f)]
        private float chargeWalkAnimSpeed = 1.8f;

        [Tooltip("Seconds to smooth the Speed parameter (start / stop blend).")]
        [SerializeField]
        [Min(0f)]
        private float speedSmoothing = 0.08f;

        [Tooltip("Run playback rate limits (x = slowest, y = fastest), e.g. while dashing.")]
        [SerializeField]
        private Vector2 playbackRate = new(0.6f, 1.6f);

        [Header("Air")]
        [Tooltip("Vertical speed (m/s) of a jump's takeoff. Usually the Motor's Jump Velocity.")]
        [SerializeField]
        [Min(0.1f)]
        private float jumpSpeed = 7.5f;

        [Tooltip(
            "Part of the jump clip (normalized 0-1) where the feet are off the ground: x = takeoff, y = landing."
        )]
        [SerializeField]
        private Vector2 airWindow = new(0.25f, 0.75f);

        [Tooltip(
            "Seconds off the ground before the air pose starts (so steps and slopes don't trigger it). A jump starts it at once."
        )]
        [SerializeField]
        [Min(0f)]
        private float airDelay = 0.1f;

        [Header("Invincible Blink")]
        [Tooltip(
            "Seconds between faded and normal while invincible (hurt / spawn / bounce, not dash)."
        )]
        [SerializeField]
        [Min(0.01f)]
        private float blinkInterval = 0.08f;

        [Tooltip(
            "How see-through the character is in the faded half of the blink (0 = gone, 1 = normal)."
        )]
        [SerializeField]
        [Range(0f, 1f)]
        private float fadedAlpha = 0.35f;

        private Player player;
        private Animator animator; // the chosen character's Animator
        private Renderer[] characterRenderers = System.Array.Empty<Renderer>();
        private Material[][] normalMaterials = System.Array.Empty<Material[]>();
        private Material[][] fadedMaterials; // made on the first blink
        private readonly System.Collections.Generic.List<Material> fadedCopies = new(); // only the copies we made
        private bool blinkFaded;

        private static readonly int MoveRateId = Animator.StringToHash("MoveRate");
        private static readonly int FireId = Animator.StringToHash("Fire");
        private static readonly int SpeedId = Animator.StringToHash("Speed");
        private static readonly int ChargingId = Animator.StringToHash("Charging");
        private static readonly int AirborneId = Animator.StringToHash("Airborne");
        private static readonly int AirPhaseId = Animator.StringToHash("AirPhase");
        private PlayerMotor motor;
        private BowAbility bow; // none outside the Combat level: never charging
        private float airTime; // seconds since leaving the ground

        private void Awake()
        {
            motor = GetComponent<PlayerMotor>();
            bow = GetComponent<BowAbility>();
            player = GetComponent<Player>();
            if (characters == null || characters.Length == 0)
                throw new System.NullReferenceException("Player Animator has no characters");

            // clamped: a save may hold a character that was removed since
            int chosen = Mathf.Clamp(
                SaveSystem.Load(SaveSystem.SelectedProfile).character,
                0,
                characters.Length - 1
            );

            for (int i = 0; i < characters.Length; i++)
            {
                if (characters[i] == null)
                    throw new System.NullReferenceException(
                        "Player Animator has an empty character"
                    );

                characters[i].gameObject.SetActive(i == chosen);
            }

            animator = characters[chosen];
            animator.applyRootMotion = false;
            characterRenderers = animator.GetComponentsInChildren<Renderer>(true);
            normalMaterials = new Material[characterRenderers.Length][];
            for (int i = 0; i < characterRenderers.Length; i++)
            {
                normalMaterials[i] = characterRenderers[i].sharedMaterials;
            }
        }

        private void OnEnable() => PlayerEvents.ArrowFired += OnArrowFired;

        private void OnDisable()
        {
            PlayerEvents.ArrowFired -= OnArrowFired;
            SetBlinkFaded(false);
        }

        private void OnDestroy()
        {
            foreach (var copy in fadedCopies)
                if (copy != null)
                    Destroy(copy);
        }

        // Blinks between normal and faded while invincible, by swapping the renderers' materials, so it doesn't
        // fight the Orbit Camera's hide-when-close (that one uses forceRenderingOff / shadows-only).
        private void UpdateBlink()
        {
            bool blinking = player != null && !player.IsDead && player.HasInvincibleTime;
            SetBlinkFaded(blinking && Mathf.FloorToInt(Time.time / blinkInterval) % 2 == 1);
        }

        private void SetBlinkFaded(bool faded)
        {
            if (faded == blinkFaded)
                return;
            blinkFaded = faded;
            if (faded && fadedMaterials == null)
                BuildFadedMaterials();
            for (int i = 0; i < characterRenderers.Length; i++)
                if (characterRenderers[i] != null)
                    characterRenderers[i].sharedMaterials = faded
                        ? fadedMaterials[i]
                        : normalMaterials[i];
        }

        // See-through copies of the character's Unity Toon Shader materials: its "Trans Clipping" mode, where
        // alpha = clipping mask (white: 1) + Tweak Transparency. ZWrite stays on, so only the outer surface shows
        // (no hair seen through the head). Other shaders keep their own material.
        private void BuildFadedMaterials()
        {
            var copies = new System.Collections.Generic.Dictionary<Material, Material>();
            fadedMaterials = new Material[normalMaterials.Length][];
            for (int i = 0; i < normalMaterials.Length; i++)
            {
                var set = new Material[normalMaterials[i].Length];
                for (int j = 0; j < set.Length; j++)
                {
                    Material source = normalMaterials[i][j];
                    if (source == null || !source.HasProperty("_Tweak_transparency"))
                    {
                        set[j] = source;
                        continue;
                    }
                    if (!copies.TryGetValue(source, out Material copy))
                    {
                        copy = new Material(source) { name = source.name + " (faded)" };
                        copy.SetFloat("_TransparentEnabled", 1f);
                        copy.SetFloat("_ClippingMode", 2f); // Trans Clipping
                        copy.DisableKeyword("_IS_CLIPPING_OFF");
                        copy.DisableKeyword("_IS_CLIPPING_MODE");
                        copy.EnableKeyword("_IS_CLIPPING_TRANSMODE");
                        copy.DisableKeyword("_IS_TRANSCLIPPING_OFF"); // the Shading Grade Map variant's switch
                        copy.EnableKeyword("_IS_TRANSCLIPPING_ON");
                        copy.SetFloat("_ZWriteMode", 1f);
                        copy.SetFloat("_Tweak_transparency", fadedAlpha - 1f);
                        copy.SetOverrideTag("RenderType", "Transparent");
                        copy.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                        copies[source] = copy;
                        fadedCopies.Add(copy);
                    }
                    set[j] = copy;
                }
                fadedMaterials[i] = set;
            }
        }

        // a quick hand raise on the upper body layer
        private void OnArrowFired(Vector3 position, Vector3 direction)
        {
            if (bow != null && bow.isActiveAndEnabled)
                animator.SetTrigger(FireId);
        }

        private void Update()
        {
            UpdateBlink();

            // Own movement only: riding a moving platform without input plays idle, not run.
            Vector3 velocity = motor.OwnVelocity;
            bool charging = bow != null && bow.isActiveAndEnabled && bow.IsCharging;

            // ---- air ----
            airTime = motor.IsGrounded ? 0f : airTime + Time.deltaTime;
            bool jumped = !motor.IsGrounded && velocity.y > jumpSpeed * 0.5f; // going up fast: a jump, no delay
            bool airborne = jumped || airTime > airDelay;
            // up at jumpSpeed -> 0, top -> 0.5, down at jumpSpeed (or faster) -> 1
            float arc = Mathf.Clamp01((jumpSpeed - velocity.y) / (2f * jumpSpeed));
            animator.SetBool(AirborneId, airborne);
            animator.SetFloat(AirPhaseId, Mathf.Lerp(airWindow.x, airWindow.y, arc));

            // ---- ground ----
            Vector3 flat = velocity;
            flat.y = 0f;
            float ratio = flat.magnitude / (charging ? chargeWalkAnimSpeed : walkAnimSpeed);
            animator.SetBool(ChargingId, charging);
            animator.SetFloat(SpeedId, ratio, speedSmoothing, Time.deltaTime);

            // only the run / walk states are rate-scaled (their speed multiplier), so the air pose and the shoot
            // keep their own timing; standing still plays at the normal rate
            animator.speed = 1f;
            animator.SetFloat(
                MoveRateId,
                ratio > 0.05f ? Mathf.Clamp(ratio, playbackRate.x, playbackRate.y) : 1f
            );
        }
    }
}

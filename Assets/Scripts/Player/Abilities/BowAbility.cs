using UnityEngine;

namespace PlayerSystem
{
    /// <summary>
    /// Bow charge/fire (combat level only; add this component only there).
    /// While charging it adds a MovementModifier: slow move, no jump (and faces the camera's direction if
    /// Face Aim While Charging is on). Firing aims where the camera looks; the Player turns to it (Motor turn speed).
    /// Works in any state that AllowsAttack, so it is not a state itself.
    /// Raises ArrowsChanged / ChargeReady / ArrowFired on the global PlayerEvents.
    /// </summary>
    public class BowAbility : MonoBehaviour
    {
        [SerializeField]
        private int maxArrows = 5;

        [SerializeField]
        private int startArrows = 5; // given on every Spawn (respawn refills arrows)

        [SerializeField]
        private float chargeTime = 1f; // seconds to full charge

        [SerializeField]
        private float chargeDecayTime = 0.5f; // seconds to drain from full when not held

        [SerializeField]
        private float chargeMoveMultiplier = 0.4f;

        [Tooltip(
            "On: the Player faces the camera's direction the whole time it charges. "
                + "Off: it keeps facing where it walks, and only turns to the camera's direction when it fires."
        )]
        [SerializeField]
        private bool faceAimWhileCharging;

        [Tooltip(
            "Seconds the Player keeps facing the shot after firing, before turning back to where it walks."
        )]
        [SerializeField]
        [Min(0f)]
        private float shotFacingTime = 0.4f;

        [SerializeField]
        private Transform firePoint;

        [SerializeField]
        [Tooltip(
            "Projectile to shoot. Any prefab with an Arrow component: Prefabs/Combat/Arrow or Prefabs/Combat/Fireball."
        )]
        private Arrow arrowPrefab;

        [Header("Debug")]
        [SerializeField]
        private float debugChargeProgress;

        [SerializeField]
        private int debugArrows;

        private Player player;
        private readonly MovementModifier chargeModifier = new() { BlockJump = true };
        private readonly MovementModifier shotFacing = new(); // holds the facing of the last shot for a moment
        private bool modifierActive;
        private float shotFacingLeft; // > 0 while shotFacing is on the Motor
        private MagicCircle chargeCircle; // from arrowPrefab.ChargeCircle, null if it has none

        public int Arrows { get; private set; }
        public int MaxArrows => maxArrows;
        public float ChargeProgress { get; private set; } // 0 = empty, 1 = fully charged
        public bool IsCharging => modifierActive;

        private void Awake()
        {
            player = GetComponent<Player>();
            chargeModifier.SpeedMultiplier = chargeMoveMultiplier;
        }

        private void OnEnable() => LevelEvents.Collected += OnCollected;

        private void OnDisable()
        {
            LevelEvents.Collected -= OnCollected;
            ClearChargeCircle();
            // turned off mid-charge / right after a shot: don't leave the slow-down or the shot facing on the Motor
            if (player != null && player.Motor != null)
            {
                SetModifier(false);
                if (shotFacingLeft > 0f)
                    player.Motor.RemoveModifier(shotFacing);
            }
            shotFacingLeft = 0f;
            ChargeProgress = 0f;
        }

        private void OnCollected(Collectible collectible)
        {
            if (collectible.Type == CollectibleType.Arrow)
                AddArrows(pickupAmount > 0 ? pickupAmount : collectible.Amount);
        }

        // Inspector readout only.
        private void LateUpdate()
        {
            debugChargeProgress = ChargeProgress;
            debugArrows = Arrows;
        }

        // Called by Player every frame.
        internal void Tick(float dt, bool allowed)
        {
            var input = player.Input;
            // only on the ground: in the air (jumped / walked off a ledge) the charge drains as if let go
            bool wantsCharge = allowed && input.AttackHeld && Arrows > 0 && player.Motor.IsGrounded;

            if (shotFacingLeft > 0f)
            {
                shotFacingLeft -= dt;
                if (shotFacingLeft <= 0f)
                    player.Motor.RemoveModifier(shotFacing);
            }

            if (wantsCharge)
            {
                SetModifier(true);
                chargeModifier.FacingDirection = faceAimWhileCharging
                    ? input.CameraForwardFlat
                    : null;
                bool wasFull = ChargeProgress >= 1f;
                ChargeProgress = Mathf.Min(1f, ChargeProgress + dt / chargeTime);
                if (!wasFull && ChargeProgress >= 1f)
                    PlayerEvents.RaiseChargeReady(transform.position);
                UpdateChargeCircle(true);
                return;
            }

            // Released this frame with a full charge -> fire.
            if (modifierActive && input.AttackReleased && ChargeProgress >= 1f && allowed)
                Fire();

            SetModifier(false);
            ChargeProgress = Mathf.Max(0f, ChargeProgress - dt / chargeDecayTime);
            UpdateChargeCircle(false);
        }

        // Spawn the projectile's charge circle when charging starts, keep it in sync,
        // and remove it once the charge has drained back to 0 (it un-draws on the way).
        private void UpdateChargeCircle(bool charging)
        {
            if (chargeCircle == null)
            {
                if (!charging || arrowPrefab == null || arrowPrefab.ChargeCircle == null)
                    return;
                chargeCircle = Instantiate(arrowPrefab.ChargeCircle);
                chargeCircle.Begin(transform);
            }

            chargeCircle.SetProgress(ChargeProgress);
            if (!charging && ChargeProgress <= 0f)
                ClearChargeCircle();
        }

        private void ClearChargeCircle()
        {
            if (chargeCircle != null)
                Destroy(chargeCircle.gameObject);
            chargeCircle = null;
        }

        private void Fire()
        {
            // Aim where the camera looks (as before).
            Vector3 dir = player.Input.CameraForwardFlat;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f)
                dir = transform.forward;
            dir.y = 0f;
            dir.Normalize();
            // the body turns there at the Motor's turn speed (not a snap) and holds it for Shot Facing Time
            shotFacing.FacingDirection = dir;
            if (shotFacingLeft <= 0f && shotFacingTime > 0f)
                player.Motor.AddModifier(shotFacing);
            shotFacingLeft = shotFacingTime;

            // the shot leaves at once from where the fire point will be once the turn is done
            Vector3 pos = transform.position;
            if (firePoint != null)
                pos +=
                    Quaternion.LookRotation(dir)
                    * Quaternion.Inverse(transform.rotation)
                    * (firePoint.position - transform.position);
            if (arrowPrefab != null)
            {
                Arrow arrow = Instantiate(arrowPrefab, pos, Quaternion.LookRotation(dir));
                arrow.Launch(dir, gameObject);
            }

            // The circle flares and fades by itself.
            if (chargeCircle != null)
                chargeCircle.Release();
            chargeCircle = null;

            ChargeProgress = 0f;
            Arrows--;
            PlayerEvents.RaiseArrowsChanged(Arrows);
            PlayerEvents.RaiseArrowFired(pos, dir);
        }

        // Player.TakeHit: a hit empties the whole charge at once (the circle disappears).
        // Still holding the button afterwards starts a new charge from 0.
        public void CancelCharge()
        {
            ChargeProgress = 0f;
            ClearChargeCircle();
        }

        // Difficulty (Player.UseEasyStats): the max, also given on every Spawn.
        public void SetMaxArrows(int max)
        {
            maxArrows = Mathf.Max(1, max);
            startArrows = maxArrows;
        }

        // Difficulty (Player.UseEasyStats): Fireballs a Fireball Charge pickup gives, instead of its own Amount.
        public void SetPickupAmount(int amount) => pickupAmount = Mathf.Max(1, amount);

        private int pickupAmount; // > 0: replaces the pickup's own Amount

        public void AddArrows(int amount)
        {
            Arrows = Mathf.Min(maxArrows, Arrows + amount);
            PlayerEvents.RaiseArrowsChanged(Arrows);
        }

        public void ResetBow()
        {
            SetModifier(false);
            if (shotFacingLeft > 0f)
                player.Motor.RemoveModifier(shotFacing);
            shotFacingLeft = 0f;
            ChargeProgress = 0f;
            ClearChargeCircle();
            Arrows = Mathf.Min(startArrows, maxArrows);
            PlayerEvents.RaiseArrowsChanged(Arrows);
        }

        private void SetModifier(bool active)
        {
            if (active == modifierActive)
                return;
            modifierActive = active;
            if (active)
                player.Motor.AddModifier(chargeModifier);
            else
                player.Motor.RemoveModifier(chargeModifier);
        }
    }
}

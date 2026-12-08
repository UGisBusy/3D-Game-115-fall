using UnityEngine;

namespace PlayerSystem
{
    /// <summary>
    /// Facade of the Player. Owns HP, invincibility, spawn/reset, the state machine, and wires the pieces together.
    /// Other systems talk to the Player only through this class (TakeHit, Heal, Kill, Spawn); gameplay events go through the static PlayerEvents.
    /// Difficulty: in Easy (GameDifficulty, chosen on Level Select) Awake swaps in the Easy Mode stats:
    /// max HP here, move speed and jump (PlayerMotor), dash cooldown (DashAbility), Fireballs (BowAbility),
    /// and what Heart and Fireball Charge pickups give (all HP / all Fireballs by default).
    /// </summary>
    [RequireComponent(typeof(Rigidbody), typeof(PlayerMotor), typeof(PlayerInputReader))]
    [RequireComponent(typeof(DashAbility))]
    public class Player : MonoBehaviour, IDamageable
    {
        [Header("Health")]
        [SerializeField]
        private int maxHp = 3;

        [SerializeField]
        private float hurtInvincibleTime = 1f;

        [SerializeField]
        private float spawnInvincibleTime = 2f;

        [Header("Easy Mode")]
        [Tooltip(
            "Used instead of the normal stats (here, PlayerMotor, DashAbility, BowAbility) when the difficulty is Easy."
        )]
        [SerializeField]
        private EasyStats easyStats = new();

        [System.Serializable]
        private class EasyStats
        {
            [Tooltip("Normal: Max Hp above (3). The HUD shows up to 5 hearts.")]
            [Min(1)]
            public int maxHp = 5;

            [Tooltip("Normal: PlayerMotor's Move Speed (4.5).")]
            [Min(0f)]
            public float moveSpeed = 5.5f;

            [Tooltip("Normal: PlayerMotor's Jump Velocity (7.5).")]
            [Min(0f)]
            public float jumpVelocity = 8.5f;

            [Tooltip("Normal: DashAbility's Cooldown (2).")]
            [Min(0f)]
            public float dashCooldown = 1f;

            [Tooltip(
                "Max and start Fireballs. Normal: BowAbility's Max Arrows (5). The HUD shows up to 8."
            )]
            [Min(1)]
            public int maxFireballs = 8;

            [Tooltip(
                "HP a Heart pickup heals (5 = all of Easy's Max Hp). Normal: the Heart's own Amount."
            )]
            [Min(1)]
            public int heartHeal = 5;

            [Tooltip(
                "Fireballs a Fireball Charge pickup gives (8 = all of Easy's Max Fireballs). Normal: the pickup's own Amount."
            )]
            [Min(1)]
            public int fireballPickup = 8;
        }

        private int heartHealOverride; // > 0 in Easy: replaces a Heart's own Amount

        [Header("Debug")]
        // "Spawn at the current position on Start. Turn off when a LevelManager spawns the Player."
        [SerializeField]
        private bool spawnOnStart = true;

        [SerializeField]
        private string currentStateName;

        // --- Components ---
        public PlayerMotor Motor { get; private set; }
        public PlayerInputReader Input { get; private set; }
        public DashAbility Dash { get; private set; }
        public BowAbility Bow { get; private set; } // optional, only in combat level
        public PlayerTransitions Transitions { get; } = new();

        // --- States ---
        public NormalState Normal { get; private set; }
        public DashState Dashing { get; private set; }
        public KnockbackState Knockback { get; private set; }
        public DeadState Dead { get; private set; }
        public PlayerState CurrentState => stateMachine.CurrentState as PlayerState;

        private StateMachine stateMachine;

        // --- Health state ---
        public int Hp { get; private set; }
        public int MaxHp => maxHp;
        public bool IsDead => CurrentState == Dead;
        public bool IsInvincible => invincibleTimer > 0f || CurrentState == Dashing;

        // Invincible for a while after being hurt, spawning or a bounce (not the dash's own invincibility).
        public bool HasInvincibleTime => invincibleTimer > 0f;

        private float invincibleTimer;

        private void Awake()
        {
            Motor = GetComponent<PlayerMotor>();
            Input = GetComponent<PlayerInputReader>();
            Dash = GetComponent<DashAbility>();
            Bow = GetComponent<BowAbility>();
            if (GameDifficulty.IsEasy)
                UseEasyStats();
            BuildStateMachine();
        }

        // Before anything spawns, so Spawn already fills HP and Fireballs to the Easy maximums.
        private void UseEasyStats()
        {
            maxHp = easyStats.maxHp;
            Motor.SetMoveSpeed(easyStats.moveSpeed);
            Motor.SetJumpVelocity(easyStats.jumpVelocity);
            Dash.SetCooldown(easyStats.dashCooldown);
            heartHealOverride = easyStats.heartHeal;
            if (Bow != null)
            {
                Bow.SetMaxArrows(easyStats.maxFireballs);
                Bow.SetPickupAmount(easyStats.fireballPickup);
            }
        }

        private void OnEnable()
        {
            LevelEvents.Collected += OnCollected;
            LevelEvents.QuickRespawnRequested += Kill; // dies at once, then respawns like any death
        }

        private void OnDisable()
        {
            LevelEvents.Collected -= OnCollected;
            LevelEvents.QuickRespawnRequested -= Kill;
        }

        private void OnCollected(Collectible collectible)
        {
            if (collectible.Type == CollectibleType.Heart)
                Heal(heartHealOverride > 0 ? heartHealOverride : collectible.Amount);
        }

        private void Start()
        {
            if (spawnOnStart)
                Spawn(transform.position, transform.rotation);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (invincibleTimer > 0f)
                invincibleTimer -= dt;

            stateMachine.Tick(dt);
            // a disabled Bow (e.g. turned off outside the Combat level) can't charge or fire
            if (Bow != null && Bow.isActiveAndEnabled)
            {
                PlayerState state = CurrentState;
                Bow.Tick(dt, state != null && state.AllowsAttack);
            }
        }

        /// <summary>
        /// Transitions (all event-driven through Links):
        ///   Normal    --DashRequested-->     Dashing
        ///   Normal    --KnockedBack-->       Knockback
        ///   Dashing   --DashFinished-->      Normal
        ///   Dashing   --KnockedBack-->       Knockback (Bounce, forced hits; ends the dash)
        ///   Knockback --KnockedBack-->       Knockback (re-hit restarts it)
        ///   Knockback --KnockbackFinished--> Normal
        ///   any alive --Died-->              Dead
        ///   Dead      leaves only through Spawn()
        /// </summary>
        private void BuildStateMachine()
        {
            Normal = new NormalState(this);
            Dashing = new DashState(this);
            Knockback = new KnockbackState(this);
            Dead = new DeadState(this);

            Normal.AddLink(new Link(Dashing, Transitions.DashRequestedWrapper));
            Normal.AddLink(new Link(Knockback, Transitions.KnockedBackWrapper));
            Normal.AddLink(new Link(Dead, Transitions.DiedWrapper));

            Dashing.AddLink(new Link(Normal, Transitions.DashFinishedWrapper));
            Dashing.AddLink(new Link(Knockback, Transitions.KnockedBackWrapper)); // Bounce, forced hits
            Dashing.AddLink(new Link(Dead, Transitions.DiedWrapper));

            Knockback.AddLink(new Link(Knockback, Transitions.KnockedBackWrapper));
            Knockback.AddLink(new Link(Normal, Transitions.KnockbackFinishedWrapper));
            Knockback.AddLink(new Link(Dead, Transitions.DiedWrapper));

            stateMachine = new StateMachine(state => currentStateName = state.Name);
        }

        // ---------------- Public API ----------------

        // Called by LevelManager (or on Start for testing). Resets everything and places the Player.
        public void Spawn(Vector3 position, Quaternion rotation)
        {
            stateMachine.EnterState(Normal);

            Hp = maxHp;
            PlayerEvents.RaiseHpChanged(Hp, maxHp);

            Motor.ResetMotor();
            Motor.Teleport(position, rotation);
            Dash.ResetCooldown();
            if (Bow != null)
                Bow.ResetBow();

            invincibleTimer = spawnInvincibleTime;
            PlayerEvents.RaiseSpawned();
        }

        // Damage + optional knockback
        public void TakeHit(HitInfo hit)
        {
            if (IsDead || (!hit.IsForced && IsInvincible))
                return;

            Hp = Mathf.Max(0, Hp - hit.Damage);
            PlayerEvents.RaiseHpChanged(Hp, maxHp);
            PlayerEvents.RaiseHurt(hit);
            if (Bow != null)
                Bow.CancelCharge(); // any hit resets the charge bar

            if (Hp == 0)
            {
                Kill();
                return;
            }

            invincibleTimer = hurtInvincibleTime;

            if (hit.KnockbackVelocity != Vector3.zero)
            {
                Knockback.Setup(hit.KnockbackVelocity, hit.KnockbackDuration);
                Transitions.RaiseKnockedBack();
            }
        }

        // Knockback without damage (e.g. bounced off a breaking shield). Works while dashing and ends the dash.
        // invincibleTime keeps nearby enemies from hitting right after the bounce.
        public void Bounce(Vector3 velocity, float duration, float invincibleTime = 0f)
        {
            if (IsDead)
                return;

            invincibleTimer = Mathf.Max(invincibleTimer, invincibleTime);
            Knockback.Setup(velocity, duration);
            Transitions.RaiseKnockedBack();
        }

        public void Heal(int amount)
        {
            if (IsDead)
                return;
            Hp = Mathf.Min(maxHp, Hp + amount);
            PlayerEvents.RaiseHpChanged(Hp, maxHp);
        }

        // Instant death
        public void Kill()
        {
            if (IsDead)
                return;
            Hp = 0;
            PlayerEvents.RaiseHpChanged(Hp, maxHp);
            Transitions.RaiseDied();
            PlayerEvents.RaiseDied();
        }
    }
}

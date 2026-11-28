using PlayerSystem;
using UnityEngine;

namespace EffectSystem
{
    /// <summary>
    /// Plays effects for the Combat level's events (CombatEvents, PlayerEvents.ArrowFired), so the Wave, Enemy and
    /// fireball code stay free of sound setup. Put it next to LevelEffects, which covers the Player and Collectibles.
    ///   A Wave starts / the last Wave is cleared -> an effect (the second one at the Star)
    ///   A group of Enemies appears              -> an effect at its spawn area
    ///   An Enemy dies                           -> an effect on it
    ///   Heavy slams / Charge rushes / Jump takes off, lands -> an effect on it
    ///   A shield absorbs a fireball / breaks    -> an effect on the shield
    ///   The Bow is charging                     -> a loop that rises in pitch with the charge
    ///   The charge is full / the Player fires / a fireball hits anything -> an effect there (the hit is the explosion)
    /// </summary>
    public class CombatEffects : MonoBehaviour
    {
        [Tooltip("Scales the volume of every effect below.")]
        [SerializeField]
        [Range(0f, 1f)]
        private float masterVolume = 1f;

        [Header("Waves")]
        [SerializeField]
        private Effect waveStarted;

        [SerializeField]
        private Effect allWavesCleared;

        [SerializeField]
        private Effect enemiesSpawned;

        [Header("Enemies")]
        [SerializeField]
        private Effect enemyDied;

        [Tooltip("Heavy Enemy: the slam lands.")]
        [SerializeField]
        private Effect heavySlam;

        [Tooltip("Charge Enemy: the rush begins.")]
        [SerializeField]
        private Effect chargeRush;

        [Tooltip("Jump Enemy: takes off.")]
        [SerializeField]
        private Effect enemyJump;

        [Tooltip("Jump Enemy: lands.")]
        [SerializeField]
        private Effect enemyLand;

        [SerializeField]
        private Effect shieldBlocked;

        [SerializeField]
        private Effect shieldBroken;

        [Header("Fireball")]
        [Tooltip("Loops while the Bow charges: rises in pitch with the charge, quieter once full.")]
        [SerializeField]
        private AudioClip chargingLoop;

        [SerializeField]
        [Range(0f, 1f)]
        private float chargingVolume = 0.4f;

        [Tooltip("Pitch at no charge (x) and at full charge (y).")]
        [SerializeField]
        private Vector2 chargingPitch = new(0.85f, 1.25f);

        [Tooltip("Share of Charging Volume kept while holding a full charge.")]
        [SerializeField]
        [Range(0f, 1f)]
        private float chargingFullVolume = 0.5f;

        [Tooltip("Seconds to fade the charging loop in or out.")]
        [SerializeField]
        private float chargingFade = 0.08f;

        [Tooltip("Plays the moment the charge is full (ready to fire).")]
        [SerializeField]
        private Effect chargeReady;

        [SerializeField]
        private Effect fired;

        [Tooltip("Plays wherever a fireball hits, Enemies included.")]
        [SerializeField]
        private Effect impact;

        private BowAbility bow;
        private AudioSource chargingSource;

        // ---------------- Charging loop ----------------

        private void Update()
        {
            if (chargingLoop == null)
                return;
            if (bow == null)
            {
                bow = FindFirstObjectByType<BowAbility>();
                if (bow == null)
                    return;
            }
            if (chargingSource == null)
                chargingSource = CreateChargingSource();

            // Paused (time frozen): the charge waits, so does its sound.
            bool charging = bow.isActiveAndEnabled && bow.IsCharging && Time.timeScale > 0f;
            float progress = bow.ChargeProgress;
            float target = 0f;
            if (charging)
                target = chargingVolume * masterVolume * (progress >= 1f ? chargingFullVolume : 1f);

            float step = Mathf.Max(0.01f, chargingVolume) / Mathf.Max(0.01f, chargingFade) * Time.unscaledDeltaTime;
            chargingSource.volume = Mathf.MoveTowards(chargingSource.volume, target, step);
            chargingSource.pitch = Mathf.Lerp(chargingPitch.x, chargingPitch.y, progress);

            if (target > 0f && !chargingSource.isPlaying)
                chargingSource.Play();
            else if (target == 0f && chargingSource.volume == 0f && chargingSource.isPlaying)
                chargingSource.Stop();
        }

        // 2D, so it sounds the same however the camera turns; it is always the Player's own charge.
        private AudioSource CreateChargingSource()
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.clip = chargingLoop;
            source.loop = true;
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.volume = 0f;
            return source;
        }

        // ---------------- Events ----------------

        private void OnEnable()
        {
            CombatEvents.WaveStarted += OnWaveStarted;
            CombatEvents.AllWavesCleared += OnAllWavesCleared;
            CombatEvents.EnemiesSpawned += OnEnemiesSpawned;
            CombatEvents.EnemyDied += OnEnemyDied;
            CombatEvents.HeavySlammed += OnHeavySlammed;
            CombatEvents.ChargeStarted += OnChargeStarted;
            CombatEvents.EnemyJumped += OnEnemyJumped;
            CombatEvents.EnemyLanded += OnEnemyLanded;
            CombatEvents.ShieldBlocked += OnShieldBlocked;
            CombatEvents.ShieldBroken += OnShieldBroken;
            CombatEvents.ProjectileImpact += OnProjectileImpact;
            PlayerEvents.ChargeReady += OnChargeReady;
            PlayerEvents.ArrowFired += OnArrowFired;
        }

        private void OnDisable()
        {
            CombatEvents.WaveStarted -= OnWaveStarted;
            CombatEvents.AllWavesCleared -= OnAllWavesCleared;
            CombatEvents.EnemiesSpawned -= OnEnemiesSpawned;
            CombatEvents.EnemyDied -= OnEnemyDied;
            CombatEvents.HeavySlammed -= OnHeavySlammed;
            CombatEvents.ChargeStarted -= OnChargeStarted;
            CombatEvents.EnemyJumped -= OnEnemyJumped;
            CombatEvents.EnemyLanded -= OnEnemyLanded;
            CombatEvents.ShieldBlocked -= OnShieldBlocked;
            CombatEvents.ShieldBroken -= OnShieldBroken;
            CombatEvents.ProjectileImpact -= OnProjectileImpact;
            PlayerEvents.ChargeReady -= OnChargeReady;
            PlayerEvents.ArrowFired -= OnArrowFired;
        }

        private void OnWaveStarted(int index, int total) => waveStarted.Play(transform.position, masterVolume);

        private void OnAllWavesCleared(Vector3 at) => allWavesCleared.Play(at, masterVolume);

        private void OnEnemiesSpawned(Vector3 at) => enemiesSpawned.Play(at, masterVolume);

        private void OnEnemyDied(Vector3 at) => enemyDied.Play(at, masterVolume);

        private void OnHeavySlammed(Vector3 at) => heavySlam.Play(at, masterVolume);

        private void OnChargeStarted(Vector3 at) => chargeRush.Play(at, masterVolume);

        private void OnEnemyJumped(Vector3 at) => enemyJump.Play(at, masterVolume);

        private void OnEnemyLanded(Vector3 at) => enemyLand.Play(at, masterVolume);

        private void OnShieldBlocked(Vector3 at) => shieldBlocked.Play(at, masterVolume);

        private void OnShieldBroken(Vector3 at) => shieldBroken.Play(at, masterVolume);

        private void OnProjectileImpact(Vector3 at) => impact.Play(at, masterVolume);

        private void OnChargeReady(Vector3 at) => chargeReady.Play(at, masterVolume);

        private void OnArrowFired(Vector3 position, Vector3 direction) => fired.Play(position, masterVolume);
    }
}

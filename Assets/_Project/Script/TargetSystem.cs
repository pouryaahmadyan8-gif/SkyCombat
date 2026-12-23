using System.Collections.Generic;
using UnityEngine;

// TargetSystem مسئول انتخاب هدف، مدیریت زمان قفل مسلسل و موشک، و تخصیص متوازن موشک‌هاست.
// هیچ منطق شلیک یا رسم مستقیم HUD در این کلاس نیست؛ خروجی‌ها را در اختیار تسلیحات و HUD قرار می‌دهد.
public class TargetSystem : MonoBehaviour
{
    public enum LockState
    {
        None,
        Locking,
        Locked
    }

    [System.Serializable]
    public struct MissileTargetAssignment
    {
        public EnemyAircraft target;
        public int assignedMissiles;
        public float lockProgress;   // مقدار بین ۰ تا ۱
        public bool isLocked;

        public MissileTargetAssignment(EnemyAircraft target, int assignedMissiles, float lockProgress, bool isLocked)
        {
            this.target = target;
            this.assignedMissiles = assignedMissiles;
            this.lockProgress = lockProgress;
            this.isLocked = isLocked;
        }
    }

    [Header("References")]
    [SerializeField] private Transform aircraftTransform;      // بدنهٔ هواپیمای بازیکن؛ در صورت خالی بودن از همین آبجکت خوانده می‌شود
    [SerializeField] private Transform aimReferenceTransform;    // ترجیحاً دوربین سوم‌شخص برای هم‌راستایی با دید؛ اگر خالی باشد از aircraftTransform استفاده می‌شود

    [Header("Machine Gun Lock Settings")]
    [SerializeField, Min(1f)] private float gunMaxRange = 800f;
    [SerializeField, Range(1f, 90f)] private float gunMaxAngle = 12f;
    [SerializeField, Min(0.05f)] private float gunLockDuration = 0.6f;
    [SerializeField, Min(0f)] private float gunUnlockDecayRate = 1.8f; // نرخ کاهش پیشرفت قفل در ثانیه وقتی هدف خارج شود

    [Header("Missile Lock Settings")]
    [SerializeField, Min(1f)] private float missileMaxRange = 2500f;
    [SerializeField, Range(1f, 90f)] private float missileMaxAngle = 38f; // در بازهٔ ۳۵ تا ۴۰ درجه
    [SerializeField, Min(0.05f)] private float missileLockDuration = 1.5f;
    [SerializeField, Min(0f)] private float missileUnlockDecayRate = 1.5f;
    [SerializeField, Min(1)] private int maxMissileCapacity = 8;
    [SerializeField, Min(1)] private int maxSimultaneousMissileTargets = 4;

    private readonly List<EnemyAircraft> validGunCandidates = new List<EnemyAircraft>(32);
    private readonly List<EnemyAircraft> validMissileCandidates = new List<EnemyAircraft>(32);
    private readonly List<MissileTargetAssignment> missileAssignments = new List<MissileTargetAssignment>(8);

    // نگهداری پیشرفت قفل تک‌تک دشمنان برای موشک تا جابه‌جایی یا قفل هم‌زمان نرم باشد
    private readonly Dictionary<EnemyAircraft, float> missileLockTimers = new Dictionary<EnemyAircraft, float>(32);
    private readonly List<EnemyAircraft> staleKeysBuffer = new List<EnemyAircraft>(32);

    private EnemyAircraft currentGunTarget;
    private float gunLockTimer;
    private int availableMissiles;

    // --- خروجی‌های عمومی برای MachineGun، MissileLauncher و HUD ---
    public EnemyAircraft GunTarget => currentGunTarget;
    public LockState GunLockState
    {
        get
        {
            if (currentGunTarget == null || !currentGunTarget.IsAlive) return LockState.None;
            return gunLockTimer >= gunLockDuration ? LockState.Locked : LockState.Locking;
        }
    }
    public float GunLockProgress => gunLockDuration > 0f ? Mathf.Clamp01(gunLockTimer / gunLockDuration) : 1f;
    public bool IsGunLocked => GunLockState == LockState.Locked;

    public IReadOnlyList<MissileTargetAssignment> MissileAssignments => missileAssignments;
    public int AvailableMissiles => availableMissiles;

    public bool HasAnyMissileLock
    {
        get
        {
            for (int i = 0; i < missileAssignments.Count; i++)
            {
                if (missileAssignments[i].isLocked) return true;
            }
            return false;
        }
    }

    public EnemyAircraft PrimaryMissileTarget
    {
        get
        {
            for (int i = 0; i < missileAssignments.Count; i++)
            {
                if (missileAssignments[i].isLocked && missileAssignments[i].target != null && missileAssignments[i].target.IsAlive)
                    return missileAssignments[i].target;
            }
            for (int i = 0; i < missileAssignments.Count; i++)
            {
                if (missileAssignments[i].target != null && missileAssignments[i].target.IsAlive)
                    return missileAssignments[i].target;
            }
            return null;
        }
    }

    private void OnValidate()
    {
        if (aircraftTransform == null) aircraftTransform = transform;
        if (availableMissiles > maxMissileCapacity) availableMissiles = maxMissileCapacity;
    }

    private void Awake()
    {
        if (aircraftTransform == null) aircraftTransform = transform;
        availableMissiles = maxMissileCapacity;
    }

    private void OnEnable()
    {
        ResetLocks();
    }

    public void ResetLocks()
    {
        currentGunTarget = null;
        gunLockTimer = 0f;
        missileLockTimers.Clear();
        missileAssignments.Clear();
        validGunCandidates.Clear();
        validMissileCandidates.Clear();
    }

    // متد کمکی برای MissileLauncher وقتی موشکی شلیک یا مجدداً شارژ می‌شود
    public void SetAvailableMissiles(int count)
    {
        availableMissiles = Mathf.Clamp(count, 0, maxMissileCapacity);
    }

    public void ConsumeMissiles(int count)
    {
        if (count <= 0) return;
        availableMissiles = Mathf.Max(0, availableMissiles - count);
    }

    public void ReloadMissiles()
    {
        availableMissiles = maxMissileCapacity;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        Transform refTransform = GetAimReference();
        if (refTransform == null) return;

        CollectCandidates(refTransform, out EnemyAircraft bestGunCandidate);
        UpdateGunLock(dt, bestGunCandidate);
        UpdateMissileLocksAndAllocations(dt);
    }

    private Transform GetAimReference()
    {
        if (aimReferenceTransform != null) return aimReferenceTransform;
        if (Camera.main != null)
        {
            aimReferenceTransform = Camera.main.transform;
            return aimReferenceTransform;
        }
        return aircraftTransform;
    }

    private void CollectCandidates(Transform refTransform, out EnemyAircraft bestGunCandidate)
    {
        validGunCandidates.Clear();
        validMissileCandidates.Clear();

        bestGunCandidate = null;
        float bestGunScore = float.MaxValue;

        Vector3 origin = refTransform.position;
        Vector3 forward = refTransform.forward;

        float gunSqrRange = gunMaxRange * gunMaxRange;
        float missileSqrRange = missileMaxRange * missileMaxRange;

        IReadOnlyList<EnemyAircraft> enemies = EnemyRegistry.Enemies;
        for (int i = 0; i < enemies.Count; i++)
        {
            EnemyAircraft enemy = enemies[i];
            if (enemy == null || !enemy.IsAlive) continue;

            Vector3 toTarget = enemy.AimPosition - origin;
            float sqrDist = toTarget.sqrMagnitude;
            if (sqrDist <= 0.0001f) continue;

            float dist = Mathf.Sqrt(sqrDist);
            Vector3 dir = toTarget / dist;
            float angle = Vector3.Angle(forward, dir);

            // بررسی محدودهٔ مسلسل (برد ۸۰۰ متر، زاویه ۱۲ درجه)
            if (sqrDist <= gunSqrRange && angle <= gunMaxAngle)
            {
                validGunCandidates.Add(enemy);

                // امتیاز ترکیبی ساده: زاویهٔ کمتر در اولویت است، و در زاویه‌های نزدیک فاصله نقش دارد
                float score = angle + (dist / gunMaxRange) * 3f;
                if (score < bestGunScore)
                {
                    bestGunScore = score;
                    bestGunCandidate = enemy;
                }
            }

            // بررسی محدودهٔ موشک (برد ۲۵۰۰ متر، زاویه ۳۵ تا ۴۰ درجه)
            if (sqrDist <= missileSqrRange && angle <= missileMaxAngle)
            {
                validMissileCandidates.Add(enemy);
            }
        }
    }

    private void UpdateGunLock(float dt, EnemyAircraft bestGunCandidate)
    {
        // اگر هدف فعلی معتبر نیست یا دیگر کاندید معتبر مسلسل نیست
        bool currentStillValid = currentGunTarget != null &&
                                 currentGunTarget.IsAlive &&
                                 validGunCandidates.Contains(currentGunTarget);

        if (!currentStillValid)
        {
            // کاهش تدریجی تایمر قفل فعلی
            gunLockTimer = Mathf.Max(0f, gunLockTimer - gunUnlockDecayRate * gunLockDuration * dt);

            if (gunLockTimer <= 0.001f)
            {
                gunLockTimer = 0f;
                currentGunTarget = bestGunCandidate;
            }
            else if (bestGunCandidate != null && bestGunCandidate != currentGunTarget)
            {
                // اگر هدف قبلی خارج شده و هدف جدیدی وارد محدودهٔ ۱۲ درجه شده، سوییچ به هدف جدید با پیشرفت باقی‌مانده
                currentGunTarget = bestGunCandidate;
            }
            return;
        }

        // اگر هدف بهتری (زاویه بسیار بهتر) پیدا شد و هنوز قفل کامل نشده، به سمت بهترین کاندید حرکت کن
        if (bestGunCandidate != null && bestGunCandidate != currentGunTarget && gunLockTimer < gunLockDuration * 0.5f)
        {
            currentGunTarget = bestGunCandidate;
        }

        gunLockTimer = Mathf.Min(gunLockDuration, gunLockTimer + dt);
    }

    private void UpdateMissileLocksAndAllocations(float dt)
    {
        missileAssignments.Clear();

        // ۱. به‌روزرسانی تایمر قفل برای دشمنان داخل محدودهٔ موشک
        for (int i = 0; i < validMissileCandidates.Count; i++)
        {
            EnemyAircraft enemy = validMissileCandidates[i];
            missileLockTimers.TryGetValue(enemy, out float timer);
            timer = Mathf.Min(missileLockDuration, timer + dt);
            missileLockTimers[enemy] = timer;
        }

        // ۲. کاهش یا حذف تایمر دشمنانی که دیگر در محدودهٔ موشک نیستند یا مرده‌اند
        staleKeysBuffer.Clear();
        foreach (KeyValuePair<EnemyAircraft, float> kvp in missileLockTimers)
        {
            EnemyAircraft enemy = kvp.Key;
            bool stillInRange = enemy != null && enemy.IsAlive && validMissileCandidates.Contains(enemy);
            if (!stillInRange)
            {
                float updated = kvp.Value - missileUnlockDecayRate * missileLockDuration * dt;
                if (updated <= 0f || enemy == null || !enemy.IsAlive)
                {
                    staleKeysBuffer.Add(enemy);
                }
                else
                {
                    missileLockTimers[enemy] = updated;
                }
            }
        }

        for (int i = 0; i < staleKeysBuffer.Count; i++)
        {
            missileLockTimers.Remove(staleKeysBuffer[i]);
        }

        // ۳. انتخاب اهداف فعال برای تخصیص متوازن موشک
        int activeTargetCount = Mathf.Min(validMissileCandidates.Count, maxSimultaneousMissileTargets);
        if (activeTargetCount <= 0 || availableMissiles <= 0) return;

        // تخصیص متوازن (Round-Robin) بین اهداف معتبر
        int[] counts = new int[activeTargetCount];
        for (int m = 0; m < availableMissiles; m++)
        {
            int targetIndex = m % activeTargetCount;
            counts[targetIndex]++;
        }

        for (int i = 0; i < activeTargetCount; i++)
        {
            EnemyAircraft enemy = validMissileCandidates[i];
            missileLockTimers.TryGetValue(enemy, out float timer);
            float progress = missileLockDuration > 0f ? Mathf.Clamp01(timer / missileLockDuration) : 1f;
            bool locked = timer >= missileLockDuration;

            missileAssignments.Add(new MissileTargetAssignment(
                target: enemy,
                assignedMissiles: counts[i],
                lockProgress: progress,
                isLocked: locked
            ));
        }
    }
}
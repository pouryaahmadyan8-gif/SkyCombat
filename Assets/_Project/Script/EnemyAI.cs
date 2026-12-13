using UnityEngine;             // هستهٔ Unity

// نسخهٔ سوم EnemyAI: حرکت (Patrol و Pursue) با پرواز روان روی Terrain ناهموار.
// EnemyAI مثل یک خلبان است: می‌بیند، تصمیم می‌گیرد، «دسته» را حرکت می‌دهد (SetInput). بدنهٔ هواپیما کار EnemyFlight است.
[RequireComponent(typeof(EnemyFlight))]
[RequireComponent(typeof(EnemyAircraft))]
public class EnemyAI : MonoBehaviour
{
    private enum State { Patrol, Pursue }                  // حالت‌های فعلی؛ Attack و Evade بعداً اضافه می‌شوند

    [Header("Target")]
    [SerializeField] private Transform target;             // هدف تعقیب (بازیکن). اگر خالی باشد یک بار پیدا می‌شود

    [Header("Detection")]
    [SerializeField] private float detectRange = 1500f;    // فاصله‌ای که دشمن بازیکن را می‌بیند
    [SerializeField] private float loseRange = 1900f;      // فاصله‌ای که تعقیب را رها می‌کند؛ بزرگ‌تر از detectRange تا نوسان نکند (Hysteresis)
    [SerializeField] private float decisionInterval = 0.2f; // هر چند ثانیه یک بار «حالت» ارزیابی شود؛ فرمان‌دهی هر فریم است

    [Header("Patrol")]
    [SerializeField] private Transform[] waypoints;        // نقاط گشت؛ اگر خالی باشد دشمن دایره می‌زند
    [SerializeField] private float waypointReachDistance = 80f; // فاصلهٔ «رسیدن» به نقطه
    [SerializeField, Range(-1f, 1f)] private float orbitInput = 0.4f; // بدون Waypoint: فرمان ثابت افقی، یعنی دایره

    [Header("Steering")]
    [SerializeField] private float fullDeflectionAngle = 30f; // خطای جهت ≥ این مقدار یعنی دسته تا انتها
    [SerializeField] private float minElevationDistance = 120f; // کمترین فاصلهٔ افقی در محاسبهٔ زاویهٔ ارتفاع؛ جلوی پرش Pitch در فاصلهٔ نزدیک را می‌گیرد
    [SerializeField] private float verticalSmoothing = 3f; // نرم‌سازی فرمان عمودی نهایی (بیشتر = سریع‌تر، کمتر = نرم‌تر)

    [Header("Speed")]
    [SerializeField] private float patrolSpeed = 35f;      // سرعت گشت
    [SerializeField] private float pursuitSpeed = 60f;     // سرعت تعقیب؛ کمتر از حداکثر بازیکن (۱۰۰) تا بازیکن با گاز کامل بتواند فرار کند

    [Header("Terrain")]
    [SerializeField] private float cruiseHeightAboveGround = 250f; // ارتفاع گشت نسبت به زمین
    [SerializeField] private float altitudeResponseTime = 4f;      // چند ثانیه طول بکشد تا خطای ارتفاع اصلاح شود؛ بزرگ‌تر = نرم‌تر
    [SerializeField] private float altitudeHoldMaxPitch = 15f;     // بیشترین زاویهٔ Pitch برای ارتفاع‌گیری عادی (درجه)؛ حرکت‌های شدید فقط برای ایمنی است
    [SerializeField] private float minGroundClearance = 60f;       // کمترین فاصلهٔ مطلوب از زمین
    [SerializeField] private float terrainBlendRange = 100f;       // در این بازه بالای حد ایمن، فرمان «بالا» تدریجی از ۰ تا ۱ می‌رسد
    [SerializeField] private float terrainLookAheadTime = 4f;      // چند ثانیه جلوتر را برای کوه بررسی کند (فاصله = سرعت × این عدد)
    [SerializeField] private float groundRiseRate = 4f;            // سرعت دنبال کردن زمین وقتی بالا می‌رود (سریع، تا زود بالا بکشد)
    [SerializeField] private float groundFallRate = 0.4f;          // سرعت دنبال کردن زمین وقتی پایین می‌آید (آرام، تا مدام پایین‌بالا نشود)

    private EnemyFlight flight;                            // بدنه
    private EnemyAircraft aircraft;                        // هویت (برای IsAlive)
    private Terrain terrain;                               // زمین صحنه؛ یک بار کش می‌شود
    private State state = State.Patrol;                    // حالت فعلی
    private float decisionTimer;                           // زمان‌سنج تصمیم‌گیری
    private int waypointIndex;                             // نقطهٔ فعلی گشت
    private Vector3 steerPoint;                            // آخرین نقطه‌ای که به سمتش فرمان می‌دهیم (برای Gizmo)
    private float rawGround;                               // بیشینهٔ ارتفاع زمین در پنجرهٔ جلوی دماغه (خام؛ برای ایمنی)
    private float smoothGround;                            // همان، فیلترشده (برای ارتفاع‌گیری روان)
    private float smoothVertical;                          // فرمان عمودی فیلترشده

    private void Awake()
    {
        flight = GetComponent<EnemyFlight>();              // کش کردن
        aircraft = GetComponent<EnemyAircraft>();          // کش کردن
    }

    private void OnEnable()
    {
        state = State.Patrol;                              // هر بار فعال شدن از گشت شروع می‌کنیم
        waypointIndex = 0;                                 // از اولین نقطه
        decisionTimer = Random.value * decisionInterval;   // تصادفی تا همهٔ دشمنان در یک فریم تصمیم نگیرند
        steerPoint = transform.position + transform.forward * 100f; // مقدار اولیهٔ بی‌خطر
        terrain = Terrain.activeTerrain;                   // زمین فعال صحنه؛ اگر Terrain نباشد null می‌ماند و ارتفاع زمین صفر فرض می‌شود

        rawGround = SampleGroundWindow();                  // نمونهٔ اولیه
        smoothGround = rawGround;                          // فیلتر از همین مقدار شروع می‌شود، تا در فریم اول پرش نکند
        smoothVertical = 0f;                               // فرمان عمودی اولیه

        if (target == null)                                // هدف دستی تعیین نشده
        {
            FlightController player = FindFirstObjectByType<FlightController>(); // یک بار جستجو (نه در Update)
            if (player != null) target = player.transform; // اگر پیدا شد، ذخیره
        }
    }

    private static float Blend(float rate, float dt)       // ضریب نرم‌سازی مستقل از فریم‌ریت
    {
        return 1f - Mathf.Exp(-rate * dt);                 // در ۶۰ FPS تقریباً rate*dt
    }

    private void Update()
    {
        if (!aircraft.IsAlive) return;                     // مرده‌ها فرمان نمی‌دهند

        float dt = Time.deltaTime;                         // زمان فریم

        decisionTimer -= dt;                               // کم کردن زمان
        if (decisionTimer <= 0f)                           // وقت تصمیم‌گیری
        {
            decisionTimer = decisionInterval;              // شروع دوباره
            EvaluateState();                               // انتخاب حالت
        }

        UpdateGroundSampling(dt);                          // به‌روزرسانی ارتفاع مرجع زمین

        float horizontal;                                  // خروجی فرمان افقی
        float vertical;                                    // خروجی فرمان عمودی

        if (state == State.Pursue && target != null)       // حالت تعقیب
        {
            steerPoint = target.position;                  // مستقیم به سمت بازیکن (Pure Pursuit)
            Steer(steerPoint, out horizontal, out vertical); // محاسبهٔ فرمان
        }
        else if (waypoints != null && waypoints.Length > 0) // حالت گشت با نقطه
        {
            Transform wp = waypoints[waypointIndex];       // نقطهٔ فعلی
            steerPoint = wp.position;                      // نقطهٔ هدف فرمان
            Steer(steerPoint, out horizontal, out vertical); // محاسبهٔ فرمان

            Vector3 flat = wp.position - transform.position; // فاصلهٔ افقی تا نقطه
            flat.y = 0f;                                   // ارتفاع در «رسیدن» مهم نیست
            if (flat.sqrMagnitude < waypointReachDistance * waypointReachDistance) // sqrMagnitude: بدون ریشهٔ دوم
                waypointIndex = (waypointIndex + 1) % waypoints.Length; // نقطهٔ بعدی؛ باقیمانده چرخهٔ بی‌پایان می‌سازد
        }
        else                                               // گشت بدون نقطه: دایره
        {
            horizontal = orbitInput;                       // فرمان افقی ثابت = مسیر دایره‌ای
            vertical = AltitudeHold();                     // فقط ارتفاع را نسبت به زمین نگه می‌دارد
            steerPoint = transform.position + transform.forward * 100f; // فقط برای Gizmo
        }

        // --- ایمنی در برابر زمین: ترکیب پیوسته، نه کلید روشن و خاموش ---
        float margin = transform.position.y - (rawGround + minGroundClearance); // چقدر بالاتر از حد ایمن هستیم (منفی = زیر حد)
        float urgency = Mathf.Clamp01(1f - margin / Mathf.Max(terrainBlendRange, 1f)); // ۰ = دور از خطر، ۱ = در حد ایمن یا زیر آن
        vertical = Mathf.Lerp(vertical, 1f, urgency);      // هرچه خطر بیشتر، فرمان به «کامل بالا» نزدیک‌تر؛ بدون پرش

        smoothVertical = Mathf.Lerp(smoothVertical, vertical, Blend(verticalSmoothing, dt)); // نرم کردن فرمان نهایی

        flight.SetTargetSpeed(state == State.Pursue ? pursuitSpeed : patrolSpeed); // گاز: در تعقیب تندتر، در گشت آرام‌تر
        flight.SetInput(horizontal, smoothVertical);       // فرمان نهایی به بدنه
    }

    private void EvaluateState()                           // انتخاب Patrol یا Pursue
    {
        if (target == null) { state = State.Patrol; return; } // بدون هدف همیشه گشت

        float sqrDist = (target.position - transform.position).sqrMagnitude; // مربع فاصله

        if (state == State.Patrol && sqrDist < detectRange * detectRange)      // دیدن بازیکن
            state = State.Pursue;                          // شروع تعقیب
        else if (state == State.Pursue && sqrDist > loseRange * loseRange)     // دور شدن زیاد
            state = State.Patrol;                          // ترک تعقیب
    }

    private void Steer(Vector3 point, out float horizontal, out float vertical) // تبدیل «نقطه» به «فرمان دسته»
    {
        Vector3 toPoint = point - transform.position;      // بردار از دشمن تا نقطه

        Vector3 flatForward = transform.forward;           // جلوی دماغه
        flatForward.y = 0f;                                // حذف بالا و پایین
        Vector3 flatTo = toPoint;                          // جهت نقطه
        flatTo.y = 0f;                                     // حذف بالا و پایین

        float yawError = 0f;                               // اگر بردارها نامعتبر بودند، خطا صفر
        if (flatForward.sqrMagnitude > 0.0001f && flatTo.sqrMagnitude > 0.0001f) // جلوگیری از زاویهٔ بی‌معنی با بردار صفر
            yawError = Vector3.SignedAngle(flatForward, flatTo, Vector3.up); // مثبت = نقطه سمت راست

        horizontal = Mathf.Clamp(yawError / fullDeflectionAngle, -1f, 1f); // کنترل تناسبی: خطای کم = ملایم، خطای زیاد = تا انتها

        float flatDistance = Mathf.Max(flatTo.magnitude, minElevationDistance); // حداقل فاصله، تا در نزدیکی هدف زاویه نپرد
        float elevation = Mathf.Atan2(toPoint.y, flatDistance) * Mathf.Rad2Deg; // زاویهٔ بالا یا پایین

        vertical = Mathf.Clamp(elevation / flight.MaxPitch, -1f, 1f); // مدل پرواز زاویه را مستقیم از ورودی می‌سازد (ورودی × MaxPitch)
    }

    private float AltitudeHold()                           // نگه داشتن ارتفاع گشت نسبت به زمین
    {
        float distance = Mathf.Max(flight.Speed * altitudeResponseTime, 50f); // فاصله = سرعت × زمان پاسخ؛ در هر سرعتی ثابت‌ترین رفتار
        float desiredY = smoothGround + cruiseHeightAboveGround; // ارتفاع دلخواه از زمین «فیلترشده»
        float dy = desiredY - transform.position.y;        // اختلاف تا ارتفاع دلخواه
        float elevation = Mathf.Atan2(dy, distance) * Mathf.Rad2Deg; // زاویهٔ لازم
        elevation = Mathf.Clamp(elevation, -altitudeHoldMaxPitch, altitudeHoldMaxPitch); // محدود به حرکت ملایم
        return elevation / flight.MaxPitch;                // تبدیل به فرمان
    }

    private void UpdateGroundSampling(float dt)            // به‌روزرسانی ارتفاع مرجع زمین، هر فریم
    {
        rawGround = SampleGroundWindow();                  // نمونهٔ خام (برای ایمنی)
        float rate = rawGround > smoothGround ? groundRiseRate : groundFallRate; // بالا رفتن: سریع، پایین آمدن: آرام
        smoothGround = Mathf.Lerp(smoothGround, rawGround, Blend(rate, dt)); // فیلتر نامتقارن
    }

    private float SampleGroundWindow()                     // بیشینهٔ ارتفاع زمین در ۴ نقطه از زیر هواپیما تا جلو
    {
        Vector3 pos = transform.position;                  // موقعیت
        Vector3 fwd = FlatForward();                       // جهت افقی جلو
        float lookDist = (flight != null ? flight.Speed : patrolSpeed) * terrainLookAheadTime; // فاصلهٔ بررسی؛ flight ممکن است هنوز مقداردهی نشده باشد

        float highest = GroundHeightAt(pos);               // نقطهٔ ۰: زیر هواپیما
        for (int i = 1; i <= 3; i++)                       // نقاط ۱ تا ۳: یک‌سوم، دوسوم و انتها
            highest = Mathf.Max(highest, GroundHeightAt(pos + fwd * (lookDist * i / 3f))); // قله‌های باریک بین نقاط را هم می‌گیرد
        return highest;                                    // بلندترین نقطه
    }

    private Vector3 FlatForward()                          // جهت افقی جلوی دماغه (یکه)
    {
        Vector3 f = transform.forward;                     // جلوی دماغه
        f.y = 0f;                                          // حذف بالا و پایین
        return f.sqrMagnitude > 0.0001f ? f.normalized : Vector3.forward; // اگر مستقیم بالا یا پایین بود، جهت پیش‌فرض
    }

    private float GroundHeightAt(Vector3 worldPos)         // ارتفاع جهانی زمین در یک نقطه
    {
        if (terrain == null) return 0f;                    // بدون Terrain: زمین صفر
        return terrain.SampleHeight(worldPos) + terrain.transform.position.y; // SampleHeight نسبت به مبدأ Terrain است؛ بدون Raycast و فیزیک
    }

    private void OnDrawGizmosSelected()                    // فقط وقتی دشمن در Scene انتخاب شده
    {
        Gizmos.color = state == State.Pursue ? Color.red : Color.yellow; // قرمز تعقیب، زرد گشت
        Gizmos.DrawLine(transform.position, steerPoint);   // خط تا نقطهٔ فرمان
        Gizmos.DrawWireSphere(steerPoint, 10f);            // کره روی نقطه

        if (!Application.isPlaying) return;                // مقادیر زیر فقط در Play معنا دارند
        Vector3 p = transform.position;                    // موقعیت
        Gizmos.color = Color.cyan;                         // فیروزه‌ای: ارتفاع دلخواه (فیلترشده)
        Gizmos.DrawWireSphere(new Vector3(p.x, smoothGround + cruiseHeightAboveGround, p.z), 8f);
        Gizmos.color = Color.magenta;                      // سرخابی: حد ایمن (خام)
        Gizmos.DrawWireSphere(new Vector3(p.x, rawGround + minGroundClearance, p.z), 8f);
    }
}
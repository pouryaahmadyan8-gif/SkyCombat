using UnityEngine; // تنها namespace لازم؛ Random عمداً UnityEngine.Random است

// ============================================================================
// AdvancedFighterCamera — معماری Spring-Arm حرفه‌ای
// اصل طلایی: «ورودی‌ها را نرم کن، pose نهایی را دقیق حساب کن»
// transform هرگز به‌عنوان منبع حالت خوانده نمی‌شود → کل کلاس باگ‌های انباشت/نشت حذف است
// پیش‌نیاز: حرکت جنگنده در Update/FixedUpdate؛ این اسکریپت روی خودِ Camera
// ============================================================================
public class AdvancedFighterCamera : MonoBehaviour
{
    [Header("Target & Framing")]
    public Transform target;              // ترنسفورم جنگنده؛ تعویض در زمان اجرا خودکار تشخیص داده و Snap می‌شود
    public Rigidbody targetBody;          // (اختیاری) ریجیدبادی جنگنده؛ منبع دقیق سرعت و شتاب
    public Vector3 offset = new Vector3(0f, 3.2f, -11f); // بازو در فضای چارچوب: جهت + طول پایه
    public float lookAheadDistance = 12f; // نقطه‌ی نگاه جلوتر از بدنه (جنگنده پایین‌تر از مرکز کادر می‌نشیند)
    [Range(0f, 1f)]
    public float velocityLeadWeight = 0.3f; // سهم جهت سرعت واقعی در نقطه‌ی نگاه؛ در دریفت/استریف، دوربین به سمت حرکت می‌نگرد
    public Transform interestPoint;       // (اختیاری) دشمن قفل‌شده؛ برای قاب‌بندی مشترک جنگنده+هدف
    [Range(0f, 1f)]
    public float interestWeight = 0.5f;   // وزن نگاه به سمت interestPoint (0 = فقط جنگنده، 1 = فقط دشمن)

    [Header("Roll")]
    [Range(0f, 1f)]
    public float rollInfluence = 0.65f;   // سهم bank جنگنده در افق دوربین (0 = افق ثابت، 1 = رول کامل)

    [Header("Follow Smoothing")]
    public float pivotSmoothTime = 0.08f; // زمان فنر میرای بحرانیِ لنگر (SmoothDamp) — کوچک‌تر = چسبنده‌تر
    public float frameSharpness = 5f;     // سرعت چرخش بازو پشت سر جنگنده — کوچک‌تر = swing بیشتر در مانور (حس سرعت)
    public float aimSmoothTime = 0.1f;    // نرم‌سازی نقطه‌ی نگاه — جیتر فیزیک را می‌گیرد بدون اینکه چرخش را «دوبار اسموت» کند

    [Header("Speed & Dynamics")]
    public bool useDynamicFOV = true;         // خاموش شود، FOV نرم به baseFOV برمی‌گردد
    public bool useForwardSpeedForFOV = true; // true = فقط مؤلفه‌ی سرعت رو به جلو
    public float speedFilterSharpness = 6f;   // فیلتر پایین‌گذر سرعت (ضد پامپ فیزیک)
    public float maxSpeedForFOV = 120f;       // سرعتی که در آن افکت‌های سرعت (FOV و طول بازو) به حداکثر می‌رسند
    public float baseFOV = 60f;               // زاویه‌ی دید عادی
    public float maxFOV = 78f;                // زاویه‌ی دید در سرعت بالا
    public float fovSharpness = 6f;           // سرعت تغییر نرم FOV
    public float maxArmScale = 1.35f;         // در سرعت حداکثر، بازو تا این ضریب بلندتر می‌شود (dolly-back سینمایی)
    public float armScaleSharpness = 3f;      // سرعت تغییر طول بازو با سرعت

    [Header("G-Force Sway")]
    public float gSwayAmount = 0.02f; // دوربین خلافِ شتاب جابه‌جا می‌شود (حس G)؛ 0 = خاموش
    public float maxSway = 1.2f;      // سقف جابه‌جایی sway بر حسب واحد — ضد پرتاب‌شدن در شتاب‌های عجیب

    [Header("Spring-Arm Collision")]
    public LayerMask collisionMask = 0;  // 0 = خاموش (هزینه‌ی صفر)؛ فقط لایه‌ی محیط/موانع را بده، لایه‌ی جنگنده را نده
    public float collisionRadius = 0.3f; // شعاع کره‌ی محافظ اطراف دوربین
    public float collisionSkin = 0.05f;  // فاصله‌ی ایمنی از سطح برخورد (ضد chattering)
    public float minArmLength = 0.6f;    // حداقل طول بازو؛ دوربین هرگز داخل لنگر نمی‌رود
    public float armRecoverTime = 0.3f;  // زمان برگشت نرم بازو بعد از رفع مانع (ورود فوری است، خروج نرم)

    [Header("Trauma Shake")]
    public float traumaDecay = 1.6f;     // سرعت زوال trauma در ثانیه؛ بزرگ‌تر = لرزش‌های کوتاه‌تر
    public float shakeFrequency = 14f;   // فرکانس نویز لرزش؛ مستقل از FPS
    public float maxShakeAngle = 2.5f;   // حداکثر لرزش زاویه‌ای (درجه) در trauma = 1 — لرزش چرخشی مؤثرتر از موقعیتی است
    public float maxShakeOffset = 0.12f; // حداکثر لرزش موقعیتی (واحد) در trauma = 1

    // ---- حالت داخلی (هیچ‌کدام از transform خوانده نمی‌شوند) ----
    private Camera cam;                       // کش دوربین همین آبجکت
    private float baseArmLength;              // طول پایه‌ی بازو = |offset| (کش‌شده)
    private Vector3 offsetDir;                // جهت بازو در فضای چارچوب (کش‌شده)
    private Vector3 pivot, pivotVel;          // لنگر فنری + سرعت فنر (حالت SmoothDamp)
    private Quaternion smoothedFrame;         // چارچوب رول‌کنترل‌شده‌ی نرم — جهت بازو و مرجع افق
    private Vector3 smoothedInterest, interestVel; // نقطه‌ی نگاه نرم + سرعت فنر آن
    private Vector3 smoothedWorldVel, prevSmoothedVel; // سرعت نرم جهانی و نمونه‌ی قبلی (برای lead/FOV/شتاب)
    private Vector3 smoothedAccelLocal;       // شتاب نرم در فضای چارچوب (برای sway)
    private float smoothedArmScale = 1f;      // ضریب طول بازو بر اساس سرعت
    private float currentArmLength, armLenVel; // طول واقعی بازو پس از برخورد + سرعت فنر بازیابی
    private float trauma;                     // 0..1 — منبع واحد همه‌ی لرزش‌ها (جمع‌پذیر)
    private float shakeNoiseTime;             // زمان نویزلرزش؛ با dt جلو می‌رود
    private float[] seeds;                    // بذرهای ثابت ۶ کانال نویز (یک‌بار در Awake ساخته می‌شود)
    private float currentSpeed;               // سرعت فیلترشده‌ی نهایی
    private Transform cachedTarget;           // هدف قبلی برای تشخیص تعویض
    private Vector3 lastTargetPos;            // نمونه‌ی قبلی موضع (fallback سرعت‌سنجی)
    private bool hasLastPos, frameInitialized, snapRequested; // پرچم‌های اعتبار نمونه / مقداردهی اولیه / درخواست Snap

    private void Awake()
    {
        cam = GetComponent<Camera>(); // گرفتن و کش دوربین
        if (cam == null) Debug.LogWarning("[AdvancedFighterCamera] روی این آبجکت Camera نیست؛ FOV غیرفعال است.", this); // هشدار صریح به‌جای شکست خاموش
        CacheOffset(); // طول و جهت بازو را کش کن
        seeds = new float[6]; // تنها allocation کل اسکریپت — یک‌بار، این‌جا
        for (int i = 0; i < 6; i++) seeds[i] = Random.value * 100f; // بذر غیرصحیح و مستقل برای هر کانال نویز
        smoothedFrame = Quaternion.identity; // مقدار اولیه‌ی معتبر؛ فریم اول Snap آن را اصلاح می‌کند
    }

    private void LateUpdate()
    {
        if (target == null) return; // هدف نابود شده؛ چون transform منبع حالت نیست، هیچ پاک‌سازی لازم نیست
        float dt = Time.deltaTime; // دلتای این فریم
        if (dt <= 0f) return; // Pause (timeScale = 0)؛ همه‌چیز سازگار فریز بماند

        bool snap = !frameInitialized || cachedTarget != target || snapRequested; // فریم اول / تعویض هدف / درخواست Snap؟
        if (snap)
        {
            cachedTarget = target;              // هدف جدید ثبت
            snapRequested = false;              // درخواست مصرف شد
            frameInitialized = true;            // از حالا مقداردهی شده‌ایم
            hasLastPos = false;                 // سرعت‌سنج fallback ریست
            trauma = 0f;                        // لرزش کهنه پاک
            smoothedAccelLocal = Vector3.zero;  // شتاب کهنه پاک (ضد spike در Snap)
            smoothedArmScale = 1f;              // طول بازو از پایه شروع
            pivotVel = interestVel = Vector3.zero; // سرعت فنرها صفر (ضد پرش فنر)
            armLenVel = 0f;                     // فنر بازیابی بازو هم صفر
        }

        // ۱) چارچوب هدف: رول کواترنیونی، بدون اویلر، بدون فلیپ در پیچ عمودی
        Vector3 upHint = Mathf.Abs(Vector3.Dot(target.forward, Vector3.up)) > 0.999f ? target.up : Vector3.up; // گارد پرواز عمودی
        Quaternion frame = Quaternion.Slerp(Quaternion.LookRotation(target.forward, upHint), target.rotation, rollInfluence); // forward مشترک → اختلاف فقط رول → bank دقیقاً k برابر
        smoothedFrame = snap ? frame : Quaternion.Slerp(smoothedFrame, frame, 1f - Mathf.Exp(-frameSharpness * dt)); // تأخیر عمدیِ بازو: در مانور swing می‌دهد (حس سرعت)

        // ۲) سرعت نرم + شتاب نرم (تغذیه‌ی lead ،FOV ،بازو و sway)
        UpdateMotion(dt, snap);

        // ۳) لنگر فنری: فنر میرای بحرانی با حالت سرعت — بدون overshoot
        pivot = snap ? target.position : Vector3.SmoothDamp(pivot, target.position, ref pivotVel, pivotSmoothTime, Mathf.Infinity, dt);

        // ۴) بازوی دینامیک: طول بر اساس سرعت + sway خلاف شتاب
        float speedT = Mathf.Clamp01(currentSpeed / Mathf.Max(0.01f, maxSpeedForFOV)); // نسبت سرعت [0,1]
        smoothedArmScale = snap ? 1f : Mathf.Lerp(smoothedArmScale, Mathf.Lerp(1f, maxArmScale, speedT), 1f - Mathf.Exp(-armScaleSharpness * dt)); // dolly-back نرم
        Vector3 swayLocal = Vector3.ClampMagnitude(-smoothedAccelLocal * gSwayAmount, maxSway); // خلاف شتاب، سقف‌دار
        Vector3 armWorld = smoothedFrame * (offsetDir * (baseArmLength * smoothedArmScale) + swayLocal); // بازو در فضای دنیا (sway داخل بازو تا برخورد آن را هم ببیند)
        float desiredLen = armWorld.magnitude; // طول مطلوب این فریم
        Vector3 armDir = desiredLen > 0.001f ? armWorld / desiredLen : smoothedFrame * Vector3.back; // جهت بازو با fallback دژنره

        // ۵) برخورد بازو: ورود فوری (ضد کلیپ)، خروج نرم (استاندارد Spring Arm)
        float allowed = desiredLen; // بدون مانع، طول کامل مجاز است
        if (collisionMask.value != 0 && desiredLen > 0.001f &&
            Physics.SphereCast(pivot, collisionRadius, armDir, out RaycastHit hit, desiredLen + collisionRadius, collisionMask, QueryTriggerInteraction.Ignore)) // تنها کوئری فیزیک فریم؛ تریگرها نادیده
        {
            allowed = Mathf.Max(hit.distance - collisionSkin, minArmLength); // بازو تا سطح مانع (منهای پوست) فشرده می‌شود
        }
        if (snap || allowed < currentArmLength) { currentArmLength = allowed; armLenVel = 0f; } // فشردگی فوری — دوربین هرگز داخل دیوار نمی‌رود
        else currentArmLength = Mathf.SmoothDamp(currentArmLength, allowed, ref armLenVel, armRecoverTime, Mathf.Infinity, dt); // بازیابی نرم — بدون pop
        Vector3 finalPos = pivot + armDir * currentArmLength; // موقعیت نهایی پایه (قبل از لرزش)

        // ۶) قاب‌بندی: نقطه‌ی علاقه را نرم کن، چرخش را دقیق بساز (بدون هیچ Slerp روی چرخش)
        Vector3 leadDir = target.forward; // پیش‌فرض: جلوی بدنه
        if (smoothedWorldVel.magnitude > 1f) // در حرکت معنادار، جهت سرعت واقعی هم سهم بگیرد
        {
            Vector3 velDir = smoothedWorldVel.normalized; // جهت حرکت واقعی
            if (Vector3.Dot(velDir, target.forward) > -0.95f) // گارد حرکت تقریباً معکوس (Slerp صدوهشتاد درجه مبهم است)
                leadDir = Vector3.Slerp(target.forward, velDir, velocityLeadWeight); // ترکیب نرم جهت بدنه و حرکت
        }
        Vector3 interestTarget = target.position + leadDir * lookAheadDistance; // نقطه‌ی نگاه پایه: جلوتر از بدنه
        if (interestPoint != null) interestTarget = Vector3.Lerp(interestTarget, interestPoint.position, interestWeight); // قاب‌بندی مشترک با دشمن قفل‌شده
        smoothedInterest = snap ? interestTarget : Vector3.SmoothDamp(smoothedInterest, interestTarget, ref interestVel, aimSmoothTime, Mathf.Infinity, dt); // نرمیِ نگاه از این‌جا می‌آید، نه از Slerp چرخش

        Vector3 lookDir = smoothedInterest - finalPos; // جهت نگاه از موقعیت نهاییِ واقعی (بعد از برخورد)
        Quaternion aimRot = smoothedFrame; // fallback در حالت دژنره
        if (lookDir.sqrMagnitude > 0.0001f) // گارد جهت صفر
        {
            Vector3 up = smoothedFrame * Vector3.up; // افق سازگار با رول کنترل‌شده
            if (Mathf.Abs(Vector3.Dot(lookDir.normalized, up)) > 0.999f) up = smoothedFrame * Vector3.forward; // گارد موازی‌شدن جهت و up
            aimRot = Quaternion.LookRotation(lookDir, up); // چرخش دقیق — نرمی قبلاً در ورودی اعمال شده
        }

        // ۷) لرزش Trauma: یک عدد، منحنی درجه‌دو، نویز Perlin — استاندارد GDC
        trauma = Mathf.Max(0f, trauma - traumaDecay * dt); // زوال خطی سراسری
        float shake = trauma * trauma; // شدت مؤثر = trauma² — افت طبیعی و خوش‌حس
        shakeNoiseTime += dt * shakeFrequency; // زمان نویز با dt → رفتار یکسان در 30 و 120 فریم
        Vector3 shakeAng = new Vector3(Noise(seeds[0]), Noise(seeds[1]), Noise(seeds[2]) * 1.5f) * (maxShakeAngle * shake); // لرزش زاویه‌ای؛ roll کمی قوی‌تر (حس سینمایی)
        Vector3 shakePos = new Vector3(Noise(seeds[3]), Noise(seeds[4]), Noise(seeds[5])) * (maxShakeOffset * shake); // لرزش موقعیتی ظریف

        // ۸) اعمال نهایی: تنها جایی که transform نوشته می‌شود
        transform.rotation = aimRot * Quaternion.Euler(shakeAng); // لرزش چرخشی در فضای محلی دوربین
        transform.position = finalPos + aimRot * shakePos; // لرزش موقعیتی در فضای محلی؛ هرگز وارد حالت نمی‌شود

        // ۹) FOV دینامیک (یا برگشت نرم به base)
        if (cam != null)
        {
            float fovT = useDynamicFOV ? speedT : 0f; // فیچر خاموش → هدف baseFOV، نه قفل روی مقدار آخر
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, Mathf.Lerp(baseFOV, maxFOV, fovT), 1f - Mathf.Exp(-fovSharpness * dt)); // تغییر نرم مستقل از FPS
        }
    }

    // سرعت و شتاب: منبع ریجیدبادی اگر هست؛ وگرنه جابه‌جایی با گارد و سقف ضد تله‌پورت
    private void UpdateMotion(float dt, bool snap)
    {
        Vector3 rawVel; // سرعت خام این فریم
        if (targetBody != null) // منبع معتبر فیزیک
        {
#if UNITY_6000_0_OR_NEWER
            rawVel = targetBody.linearVelocity; // یونیتی ۶: نام جدید
#else
            rawVel = targetBody.velocity; // نسخه‌های قدیمی‌تر
#endif
            lastTargetPos = target.position; // نمونه‌ی fallback تازه بماند
            hasLastPos = true;               // نمونه معتبر است
        }
        else // fallback: از جابه‌جایی
        {
            if (!hasLastPos) { lastTargetPos = target.position; hasLastPos = true; } // اولین نمونه = موضع فعلی، نه مبدأ دنیا
            rawVel = (target.position - lastTargetPos) / dt; // سرعت متوسط فریم
            lastTargetPos = target.position; // ذخیره برای فریم بعد
            rawVel = Vector3.ClampMagnitude(rawVel, maxSpeedForFOV * 2f); // سقف ضد تله‌پورت/ریسپاون
        }
        if (snap) { smoothedWorldVel = rawVel; prevSmoothedVel = rawVel; } // در Snap، فنرها با مقدار واقعی پر شوند (ضد spike شتاب)
        else smoothedWorldVel = Vector3.Lerp(smoothedWorldVel, rawVel, 1f - Mathf.Exp(-speedFilterSharpness * dt)); // فیلتر پایین‌گذر مستقل از FPS

        currentSpeed = useForwardSpeedForFOV ? Mathf.Max(0f, Vector3.Dot(smoothedWorldVel, target.forward)) : smoothedWorldVel.magnitude; // سرعت مؤثر برای افکت‌ها

        Vector3 accelWorld = (smoothedWorldVel - prevSmoothedVel) / dt; // شتاب تقریبی از سرعتِ نرم (نه خام — ضد نویز)
        prevSmoothedVel = smoothedWorldVel; // نمونه‌ی قبلی برای فریم بعد
        Vector3 accelLocal = Quaternion.Inverse(smoothedFrame) * accelWorld; // شتاب در فضای چارچوب (چپ/راست/بالا/جلو)
        smoothedAccelLocal = Vector3.Lerp(smoothedAccelLocal, Vector3.ClampMagnitude(accelLocal, 80f), 1f - Mathf.Exp(-3f * dt)); // نرم + سقف ۸۰؛ ثابت‌ها عمداً محافظه‌کارانه‌اند
    }

    // نویز نرم حول صفر در بازه‌ی تقریبی [-1,1] برای کانال لرزش
    private float Noise(float seed) => Mathf.PerlinNoise(shakeNoiseTime, seed) * 2f - 1f;

    // API جدید لرزش: مقدار trauma اضافه کن (جمع‌پذیر، سقف ۱) — شلیک ~0.1، برخورد ~0.35، انفجار ~0.7
    public void AddTrauma(float amount)
    {
        trauma = Mathf.Clamp01(trauma + Mathf.Max(0f, amount)); // جمع با سقف؛ ورودی منفی بی‌اثر
    }

    // سازگاری با کد قبلی: intensity به trauma نگاشت می‌شود؛ duration در مدل trauma معنای مستقیم ندارد (زوال سراسری است)
    public void TriggerShake(float intensity, float duration)
    {
        AddTrauma(intensity); // عمداً duration نادیده — مدل trauma جایگزین جفت شدت/مدت شده
    }

    // نشاندن فوری دوربین؛ بعد از اسپاون/ریسپاون/تله‌پورت صدا بزن
    public void SnapToTarget()
    {
        snapRequested = true; // LateUpdate بعدی همه‌ی فنرها را فوری می‌نشاند
        trauma = 0f;          // لرزش کهنه پاک
    }

    // کش طول و جهت بازو با گارد offset صفر
    private void CacheOffset()
    {
        if (offset.sqrMagnitude < 0.01f) offset = new Vector3(0f, 3.2f, -11f); // offset تقریباً صفر → پیش‌فرض معقول
        baseArmLength = offset.magnitude; // طول پایه
        offsetDir = offset / baseArmLength; // جهت واحد
    }

    // سخت‌سازی ورودی‌ها — فقط در ادیتور؛ از کد مقدار معتبر بده
    private void OnValidate()
    {
        pivotSmoothTime = Mathf.Max(0.001f, pivotSmoothTime);       // SmoothDamp باید زمان مثبت داشته باشد
        frameSharpness = Mathf.Max(0.01f, frameSharpness);          // صفر = بازو هرگز نمی‌چرخد
        aimSmoothTime = Mathf.Max(0.001f, aimSmoothTime);           // زمان مثبت
        speedFilterSharpness = Mathf.Max(0.01f, speedFilterSharpness); // فیلتر معتبر
        maxSpeedForFOV = Mathf.Max(0.01f, maxSpeedForFOV);          // ضد تقسیم بر صفر
        fovSharpness = Mathf.Max(0.01f, fovSharpness);              // معتبر
        maxArmScale = Mathf.Max(1f, maxArmScale);                   // بازو در سرعت بالا فقط بلندتر می‌شود، نه کوتاه‌تر
        armScaleSharpness = Mathf.Max(0.01f, armScaleSharpness);    // معتبر
        gSwayAmount = Mathf.Max(0f, gSwayAmount);                   // منفی بی‌معنا
        maxSway = Mathf.Max(0f, maxSway);                           // منفی بی‌معنا
        collisionRadius = Mathf.Max(0.01f, collisionRadius);        // کره باید شعاع داشته باشد
        collisionSkin = Mathf.Max(0f, collisionSkin);               // منفی بی‌معنا
        minArmLength = Mathf.Max(0.1f, minArmLength);               // ضد صفر شدن بازو
        armRecoverTime = Mathf.Max(0.001f, armRecoverTime);         // زمان مثبت
        traumaDecay = Mathf.Max(0.1f, traumaDecay);                 // صفر = لرزش ابدی
        shakeFrequency = Mathf.Max(0.1f, shakeFrequency);           // مثبت
        maxShakeAngle = Mathf.Max(0f, maxShakeAngle);               // منفی بی‌معنا
        maxShakeOffset = Mathf.Max(0f, maxShakeOffset);             // منفی بی‌معنا
        lookAheadDistance = Mathf.Max(0f, lookAheadDistance);       // منفی بی‌معنا
        baseFOV = Mathf.Clamp(baseFOV, 1f, 179f);                   // محدوده‌ی مجاز یونیتی
        maxFOV = Mathf.Clamp(maxFOV, baseFOV, 179f);                // max نباید کمتر از base باشد
        CacheOffset(); // با هر تغییر offset در اینسپکتور، کش تازه شود
    }
}
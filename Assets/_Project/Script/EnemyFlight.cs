using UnityEngine;             // هستهٔ Unity

// EnemyFlight همان «مدل پرواز» FlightController بازیکن (نسخهٔ جدید با سرعت متغیر و چرخش وابسته به سرعت) است.
// تفاوت: به‌جای لمس صفحه، فرمان‌ها را EnemyAI می‌دهد: SetInput (دسته) و SetTargetSpeed (گاز).
public class EnemyFlight : MonoBehaviour
{
    [Header("Speed")]
    [SerializeField] private float startSpeed = 35f;       // سرعت اولیه هنگام فعال شدن
    [SerializeField] private float minSpeed = 20f;         // کمترین سرعت؛ همان عدد بازیکن، چون روی فرمول چرخش اثر دارد
    [SerializeField] private float maxSpeed = 100f;        // بیشترین سرعت بدنه؛ همان عدد بازیکن. محدودیت سرعت دشمن را EnemyAI تعیین می‌کند، نه بدنه
    [SerializeField] private float acceleration = 12f;     // شتاب؛ کمی کمتر از بازیکن (۱۵)
    [SerializeField] private float deceleration = 18f;     // کاهش سرعت؛ کمی کمتر از بازیکن (۲۰)

    [Header("Turning")]
    [SerializeField] private float maxTurnRate = 85f;      // حداکثر چرخش افقی (درجه بر ثانیه)؛ کمی کمتر از بازیکن (۹۰)
    [SerializeField, Range(0f, 1f)] private float minTurnMultiplier = 0.35f; // ضریب چرخش در کمترین سرعت؛ همان عدد بازیکن
    [SerializeField] private float maxBankAngle = 65f;     // حداکثر کج شدن بال‌ها؛ همان عدد بازیکن
    [SerializeField] private float rollSmoothness = 5f;    // سرعت رسیدن به زاویهٔ Roll

    [Header("Pitch")]
    [SerializeField] private float maxPitch = 30f;         // حداکثر زاویهٔ دماغه
    [SerializeField] private float pitchSmoothness = 5f;   // سرعت رسیدن به زاویهٔ Pitch

    [Header("Input Smoothing")]
    [SerializeField] private float inputSmoothness = 8f;   // همان عدد ۸ بازیکن

    private float currentYaw;                              // زاویهٔ فعلی چرخش افقی
    private float currentPitch;                            // زاویهٔ فعلی بالا و پایین
    private float currentRoll;                             // زاویهٔ فعلی کج شدن
    private float smoothHorizontal;                        // ورودی افقی نرم‌شده
    private float currentSpeed;                            // سرعت فعلی
    private float targetSpeed;                             // سرعتی که AI می‌خواهد
    private float inputHorizontal;                         // آخرین ورودی افقی خام
    private float inputVertical;                           // آخرین ورودی عمودی خام

    public float Speed => currentSpeed;                    // سرعت فعلی؛ فقط خواندنی (AI برای فاصلهٔ بررسی کوه استفاده می‌کند)
    public float MinSpeed => minSpeed;                     // برای اینکه AI سرعت‌های بیرون از بازه نخواهد
    public float MaxSpeed => maxSpeed;                     // همان
    public float MaxPitch => maxPitch;                     // AI برای تبدیل «زاویهٔ دلخواه» به «ورودی» لازم دارد

    private void OnValidate()                              // هنگام تغییر مقدارها در Inspector
    {
        minSpeed = Mathf.Max(0f, minSpeed);                // منفی نشود
        maxSpeed = Mathf.Max(maxSpeed, minSpeed + 1f);     // همیشه بزرگ‌تر از minSpeed، تا InverseLerp و بازه خراب نشود
        startSpeed = Mathf.Clamp(startSpeed, minSpeed, maxSpeed); // سرعت اولیه داخل بازه
    }

    private void OnEnable()                                // هر بار فعال شدن (Pool هم درست کار کند)
    {
        currentYaw = transform.eulerAngles.y;              // جهت فعلی را شروع می‌گیریم
        currentPitch = 0f;                                 // افقی
        currentRoll = 0f;                                  // بدون کج شدن
        smoothHorizontal = 0f;                             // ورودی نرم‌شده صفر
        inputHorizontal = 0f;                              // ورودی خام صفر
        inputVertical = 0f;                                // ورودی خام صفر
        currentSpeed = Mathf.Clamp(startSpeed, minSpeed, maxSpeed); // سرعت اولیه
        targetSpeed = currentSpeed;                        // در ابتدا همان را نگه می‌دارد
    }

    public void SetInput(float horizontal, float vertical) // فرمان دسته از AI
    {
        inputHorizontal = Mathf.Clamp(horizontal, -1f, 1f); // محدود کردن
        inputVertical = Mathf.Clamp(vertical, -1f, 1f);    // محدود کردن
    }

    public void SetTargetSpeed(float value)                // فرمان گاز از AI (به‌جای ۱- تا ۱، مستقیم «سرعت دلخواه»)
    {
        targetSpeed = Mathf.Clamp(value, minSpeed, maxSpeed); // داخل بازهٔ ممکن
    }

    private static float Blend(float rate, float dt)       // ضریب نرم‌سازی مستقل از فریم‌ریت
    {
        return 1f - Mathf.Exp(-rate * dt);                 // در ۶۰ FPS تقریباً rate*dt (مثل Lerp بازیکن)
    }

    private void Update()
    {
        float dt = Time.deltaTime;                         // زمان فریم

        // --- سرعت: مثل UpdateSpeed بازیکن، با MoveTowards ---
        float rate = targetSpeed > currentSpeed ? acceleration : deceleration; // شتاب یا کاهش
        currentSpeed = Mathf.MoveTowards(currentSpeed, targetSpeed, rate * dt); // نزدیک شدن خطی به سرعت دلخواه
        currentSpeed = Mathf.Clamp(currentSpeed, minSpeed, maxSpeed);           // ایمنی

        // --- ضریب چرخش وابسته به سرعت: همان فرمول بازیکن ---
        float speedFactor = Mathf.InverseLerp(minSpeed, maxSpeed, currentSpeed); // ۰ در کمترین سرعت، ۱ در بیشترین
        float turnMultiplier = Mathf.Lerp(minTurnMultiplier, 1f, speedFactor);   // از minTurnMultiplier تا ۱

        smoothHorizontal = Mathf.Lerp(smoothHorizontal, inputHorizontal, Blend(inputSmoothness, dt)); // نرم کردن ورودی افقی
        currentYaw += smoothHorizontal * maxTurnRate * turnMultiplier * dt;      // چرخش افقی، با ضریب سرعت

        float targetPitch = -inputVertical * maxPitch;     // ورودی مثبت = دماغه بالا (زاویهٔ X منفی)
        currentPitch = Mathf.Lerp(currentPitch, targetPitch, Blend(pitchSmoothness, dt)); // رسیدن نرم

        float targetRoll = -smoothHorizontal * maxBankAngle; // پیچیدن به راست = بال راست پایین
        currentRoll = Mathf.Lerp(currentRoll, targetRoll, Blend(rollSmoothness, dt)); // رسیدن نرم

        transform.rotation = Quaternion.Euler(currentPitch, currentYaw, currentRoll); // اعمال جهت
        transform.position += transform.forward * currentSpeed * dt; // حرکت با سرعت فعلی
    }
}
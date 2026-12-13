using UnityEngine;             // هستهٔ Unity

// EnemyAircraft «هویت» دشمن است: خودش را ثبت می‌کند، سرعتش را اعلام می‌کند و به مرگ واکنش نشان می‌دهد.
// هوش مصنوعی (حرکت و تصمیم) اینجا نیست؛ آن در EnemyAI می‌آید.
[RequireComponent(typeof(Health))]                         // Unity خودش Health را اضافه می‌کند و اجازهٔ حذفش را نمی‌دهد
public class EnemyAircraft : MonoBehaviour
{
    [Header("Identity")]
    [SerializeField] private string displayName = "Enemy"; // نام برای HUD

    [Header("Targeting")]
    [SerializeField] private Transform aimPoint;           // نقطهٔ هدف‌گیری (مرکز بدنه)؛ اگر خالی باشد از pivot استفاده می‌شود

    private Health health;                                 // کش کردن کامپوننت تا هر بار GetComponent نزنیم
    private Vector3 lastPosition;                          // موقعیت فریم قبل برای محاسبهٔ سرعت

    public string DisplayName => displayName;              // خواندنی برای بیرون
    public Health Health => health;                        // دسترسی به Health (HUD نوار سلامت دشمن)
    public bool IsAlive => health != null && !health.IsDead; // زنده است؟ (شرط health != null برای حالت‌های خاص قبل از Awake)
    public Vector3 AimPosition => aimPoint != null ? aimPoint.position : transform.position; // جایی که گلوله و موشک باید به آن هدف بگیرند
    public Vector3 Velocity { get; private set; }          // سرعت جهانی (متر بر ثانیه)؛ برای پیش‌بینی جلوی هدف در مسلسل

    private void Awake()                                   // یک بار در ساخت آبجکت
    {
        health = GetComponent<Health>();                   // RequireComponent تضمین می‌کند وجود دارد
    }

    private void OnEnable()                                // هر بار فعال شدن
    {
        lastPosition = transform.position;                 // بدون این خط، بعد از جابه‌جایی (Spawn یا Pool) یک فریم سرعت عظیم اشتباه محاسبه می‌شد
        Velocity = Vector3.zero;                           // سرعت قدیمی را پاک می‌کنیم
        health.Died += HandleDied;                         // گوش دادن به مرگ
        EnemyRegistry.Register(this);                      // ثبت در رجیستری؛ از این لحظه TargetSystem می‌تواند ببیندش
    }

    private void OnDisable()                               // هر بار غیرفعال یا نابود شدن
    {
        health.Died -= HandleDied;                         // قطع گوش دادن، وگرنه نشتی رویداد داریم
        EnemyRegistry.Unregister(this);                    // حذف از رجیستری؛ اگر قبلاً حذف شده باشد بی‌اثر است
    }

    private void LateUpdate()                              // بعد از همهٔ Update ها، یعنی بعد از حرکت دشمن در این فریم
    {
        float dt = Time.deltaTime;                         // زمان فریم
        if (dt <= 0f) return;                              // بازی Pause است (timeScale = 0): تقسیم بر صفر نکنیم

        Vector3 current = transform.position;              // موقعیت فعلی
        Velocity = (current - lastPosition) / dt;          // سرعت = جابه‌جایی ÷ زمان؛ برای Rigidbody و حرکت با Transform هر دو کار می‌کند
        lastPosition = current;                            // ذخیره برای فریم بعد
    }

    private void HandleDied(Health source)                 // وقتی Health مرگ را اعلام کرد
    {
        EnemyRegistry.ReportKilled(this);                  // اعلام «کشته شد» (فرق با «حذف شد»: مأموریت فقط کشته‌شدن‌ها را می‌شمارد)
        gameObject.SetActive(false);                       // موقت: غیرفعال. بعداً اینجا انفجار و بازگشت به Pool می‌آید
    }
}
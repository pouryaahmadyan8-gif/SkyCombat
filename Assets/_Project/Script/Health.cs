using System;                  // برای نوع Action که در تعریف event ها لازم است
using UnityEngine;             // هستهٔ Unity: MonoBehaviour، Mathf، GameObject و ...

// Health فقط «عدد سلامتی» را نگه می‌دارد و رویدادها را اعلام می‌کند.
// تصمیم اینکه بعد از مرگ چه اتفاقی بیفتد (انفجار، غیرفعال شدن، پایان بازی) با Health نیست؛
// آن کار مالک آبجکت است (مثلاً EnemyAircraft). این یعنی «هر سیستم یک مسئولیت».
public class Health : MonoBehaviour
{
    [Header("Settings")]                                   // عنوان گروه در Inspector
    [SerializeField, Min(1f)] private float maxHealth = 1500f; // حداکثر سلامتی؛ Min(1) جلوی مقدار صفر یا منفی را در Inspector می‌گیرد
    [SerializeField] private bool invulnerable = false;    // اگر true باشد آسیب نمی‌بیند (برای تست یا مراحل آموزشی)

    private float currentHealth;                           // سلامتی فعلی؛ private تا فقط از طریق متدها تغییر کند
    private bool isDead;                                   // آیا مرده است؟ برای جلوگیری از مرگ چندباره

    public float MaxHealth => maxHealth;                   // خواندنی برای بیرون (HUD و ...)
    public float CurrentHealth => currentHealth;           // سلامتی فعلی برای بیرون
    public float Normalized => maxHealth > 0f ? currentHealth / maxHealth : 0f; // عدد ۰ تا ۱ برای نوار سلامت؛ شرط، تقسیم بر صفر را رد می‌کند
    public bool IsDead => isDead;                          // وضعیت مرگ برای بیرون
    public GameObject LastInstigator { get; private set; } // آخرین کسی که آسیب زد؛ بعداً برای امتیاز و «کشتن توسط بازیکن» لازم می‌شود

    public event Action<float, float> HealthChanged;       // (سلامتی فعلی، حداکثر) هر بار که عدد عوض شد
    public event Action<Health> Died;                      // فقط یک بار، لحظهٔ مرگ

    private void OnEnable()                                // هر بار که آبجکت فعال شود (شروع بازی یا برگشت از Pool)
    {
        ResetHealth();                                     // سلامتی را کامل می‌کند؛ همین باعث می‌شود Object Pooling بدون کد اضافه کار کند
    }

    public void ResetHealth()                              // بازگرداندن به حالت اولیه
    {
        currentHealth = maxHealth;                         // پر کردن سلامتی
        isDead = false;                                    // زنده کردن
        LastInstigator = null;                             // پاک کردن حافظهٔ آسیب‌زننده‌ی قبلی
        HealthChanged?.Invoke(currentHealth, maxHealth);   // اعلام تغییر؛ علامت ? یعنی اگر کسی گوش نمی‌دهد خطا نده
    }

    public void TakeDamage(float amount, GameObject instigator = null) // دریافت آسیب؛ instigator اختیاری است
    {
        if (isDead || invulnerable) return;                // مرده یا شکست‌ناپذیر: هیچ کاری نکن (گلوله‌ی دوم روی هدف مرده اثری ندارد)
        if (float.IsNaN(amount) || amount <= 0f) return;   // آسیب نامعتبر یا منفی نباید سلامتی را زیاد کند یا خراب کند

        LastInstigator = instigator;                       // ثبت اینکه چه کسی آسیب زد
        currentHealth = Mathf.Max(0f, currentHealth - amount); // کم کردن؛ Max جلوی منفی شدن را می‌گیرد
        HealthChanged?.Invoke(currentHealth, maxHealth);   // اعلام تغییر

        if (currentHealth <= 0f) Die();                    // اگر به صفر رسید، مرگ
    }

    public void Heal(float amount)                         // ترمیم (برای آیتم تعمیر در آینده)
    {
        if (isDead) return;                                // مرده‌ها با Heal زنده نمی‌شوند؛ برای آن ResetHealth هست
        if (float.IsNaN(amount) || amount <= 0f) return;   // مقدار نامعتبر

        currentHealth = Mathf.Min(maxHealth, currentHealth + amount); // اضافه کردن، با سقف maxHealth
        HealthChanged?.Invoke(currentHealth, maxHealth);   // اعلام تغییر
    }

    public void Kill(GameObject instigator = null)         // کشتن فوری (برخورد با زمین، تست و ...)
    {
        if (isDead) return;                                // قبلاً مرده
        LastInstigator = instigator;                       // ثبت آسیب‌زننده
        currentHealth = 0f;                                // صفر کردن
        HealthChanged?.Invoke(currentHealth, maxHealth);   // اعلام تغییر
        Die();                                             // مرگ
    }

    private void Die()                                     // فقط داخل همین کلاس صدا زده می‌شود
    {
        isDead = true;                                     // اول پرچم مرگ، تا اگر در Died کسی دوباره آسیب زد، دوباره Die اجرا نشود
        Died?.Invoke(this);                                // اعلام مرگ به همه (EnemyAircraft، MissionManager و ...)
    }

    // --- ابزارهای تست داخل Editor: روی کامپوننت راست‌کلیک کنید ---
    [ContextMenu("Debug: Take 25 Damage")]                 // آیتم منو در Inspector
    private void DebugDamage() => TakeDamage(25f, gameObject); // ۲۵ آسیب تست

    [ContextMenu("Debug: Kill")]                           // آیتم منو در Inspector
    private void DebugKill() => Kill(gameObject);          // کشتن تست
}
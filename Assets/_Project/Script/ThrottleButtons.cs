using UnityEngine;             // هستهٔ Unity

// ThrottleButtons «هماهنگ‌کنندهٔ» دو دکمه است: وضعیت نگه‌داشتن هر دکمه را جمع می‌کند و یک عدد گاز (۱-، ۰ یا ۱) به FlightController می‌دهد.
// چرا هماهنگ‌کننده؟ اگر هر دکمه مستقیم SetThrottle صدا می‌زد، رها کردن یکی در حالی که دیگری نگه داشته شده گاز را صفر می‌کرد (باگ).
public class ThrottleButtons : MonoBehaviour
{
    [SerializeField] private FlightController flight;      // هواپیمای بازیکن؛ در Inspector کشیده می‌شود

    private bool increaseHeld;                             // آیا دکمهٔ «افزایش سرعت» نگه داشته شده؟
    private bool decreaseHeld;                             // آیا دکمهٔ «کاهش سرعت» نگه داشته شده؟

    public void SetIncreaseHeld(bool held)                 // دکمهٔ افزایش صدا می‌زند
    {
        increaseHeld = held;                               // ذخیرهٔ وضعیت
        Apply();                                           // محاسبه و ارسال گاز
    }

    public void SetDecreaseHeld(bool held)                 // دکمهٔ کاهش صدا می‌زند
    {
        decreaseHeld = held;                               // ذخیرهٔ وضعیت
        Apply();                                           // محاسبه و ارسال گاز
    }

    private void Apply()                                   // تبدیل دو وضعیت به یک عدد گاز
    {
        if (flight == null) return;                        // هواپیما تعیین نشده یا نابود شده: خطا نده

        float throttle = 0f;                               // پیش‌فرض: بدون تغییر سرعت (FlightController سرعت را نگه می‌دارد)
        if (increaseHeld) throttle += 1f;                  // افزایش: +۱
        if (decreaseHeld) throttle -= 1f;                  // کاهش: ۱-؛ اگر هر دو نگه داشته شوند، مجموع صفر می‌شود

        flight.SetThrottle(throttle);                      // ارسال به FlightController (همان تابعی که از قبل داشت)
    }

    private void OnDisable()                               // اگر UI وسط نگه داشتن غیرفعال شد (Pause، مرگ، تغییر صحنه)
    {
        increaseHeld = false;                              // دکمه‌ها را رها‌شده فرض کن
        decreaseHeld = false;                              // همین‌طور
        Apply();                                           // گاز صفر، تا سرعت برای همیشه تغییر نکند
    }
}
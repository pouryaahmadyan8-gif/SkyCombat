using UnityEngine;                 // هستهٔ Unity
using UnityEngine.EventSystems;    // رابط‌های IPointerDownHandler و IPointerUpHandler

// این اسکریپت روی هر دو دکمه گذاشته می‌شود. فقط «فشرده شد» و «رها شد» را به ThrottleButtons می‌گوید.
// چرا Button معمولی نه؟ onClick فقط هنگام رها کردن اجرا می‌شود؛ ما «نگه داشتن» می‌خواهیم.
public class ThrottleHoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
{
    public enum Direction { Increase, Decrease }           // نوع دکمه

    [SerializeField] private ThrottleButtons throttle;     // هماهنگ‌کننده
    [SerializeField] private Direction direction = Direction.Increase; // این دکمه افزایش است یا کاهش

    private bool held;                                     // آیا الان نگه داشته شده؟

    public void OnPointerDown(PointerEventData eventData)  // انگشت روی دکمه آمد
    {
        if (held) return;                                  // لمس دوم روی همین دکمه را نادیده بگیر
        SetHeld(true);                                     // نگه داشته شد
    }

    public void OnPointerUp(PointerEventData eventData)    // انگشت رها شد (حتی اگر بیرون از دکمه رها شود، Unity این رویداد را به دکمه‌ای که فشرده شده می‌فرستد)
    {
        if (!held) return;                                 // رها کردن بدون فشردن قبلی
        SetHeld(false);                                    // رها شد
    }

    private void OnDisable()                               // دکمه وسط نگه داشتن غیرفعال شد
    {
        if (held) SetHeld(false);                          // رویداد رها شدن نمی‌رسد، پس خودمان رها می‌کنیم؛ وگرنه گاز گیر می‌کند
    }

    private void SetHeld(bool value)                       // ثبت و گزارش وضعیت
    {
        held = value;                                      // ذخیره
        if (throttle == null) return;                      // هماهنگ‌کننده تعیین نشده

        if (direction == Direction.Increase)               // دکمهٔ افزایش
            throttle.SetIncreaseHeld(value);               // گزارش
        else                                               // دکمهٔ کاهش
            throttle.SetDecreaseHeld(value);               // گزارش
    }
}
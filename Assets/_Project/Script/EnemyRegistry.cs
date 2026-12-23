using System;                          // برای Action
using System.Collections.Generic;      // برای List و IReadOnlyList
using UnityEngine;                     // برای RuntimeInitializeOnLoadMethod

// رجیستری ثابت (static) از دشمنان فعال.
// چرا static و نه MonoBehaviour؟ نیازی به آبجکت در صحنه ندارد، Find ندارد و ترتیب اجرای Awake ها مهم نیست.
// هزینه‌اش: وضعیت سراسری است؛ برای بازی تک‌نفره اشکالی ندارد.
public static class EnemyRegistry
{
    private static readonly List<EnemyAircraft> enemies = new List<EnemyAircraft>(64); // ظرفیت اولیه ۶۴ تا در حین بازی Resize و GC نداشته باشیم

    public static IReadOnlyList<EnemyAircraft> Enemies => enemies; // نمای فقط‌خواندنی برای TargetSystem
    public static int Count => enemies.Count;                      // تعداد دشمنان فعال

    public static event Action<EnemyAircraft> EnemyAdded;          // دشمنی ثبت شد
    public static event Action<EnemyAircraft> EnemyRemoved;        // دشمنی از لیست خارج شد (به هر دلیل)
    public static event Action<EnemyAircraft> EnemyKilled;         // دشمنی کشته شد (فقط مرگ، برای MissionManager)

    // اگر Enter Play Mode Options را با «Domain Reload غیرفعال» بزنید، متغیرهای static بین دو Play پاک نمی‌شوند.
    // این متد قبل از شروع هر Play همه‌چیز را صفر می‌کند.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        enemies.Clear();               // پاک کردن لیست
        EnemyAdded = null;             // حذف مشترک‌های قدیمی
        EnemyRemoved = null;           // حذف مشترک‌های قدیمی
        EnemyKilled = null;            // حذف مشترک‌های قدیمی
    }

    public static void Register(EnemyAircraft enemy)               // ثبت دشمن
    {
        if (enemy == null) return;                                 // ورودی نامعتبر
        if (enemies.Contains(enemy)) return;                       // جلوگیری از ثبت دوباره (O(n) ولی n کوچک است)
        enemies.Add(enemy);                                        // اضافه به لیست
        EnemyAdded?.Invoke(enemy);                                 // اعلام
    }

    public static void Unregister(EnemyAircraft enemy)             // حذف بی‌صدا
    {
        if (enemy == null) return;                                 // ورودی نامعتبر
        if (enemies.Remove(enemy))                                 // Remove وقتی true می‌دهد که واقعاً حذف شده باشد
            EnemyRemoved?.Invoke(enemy);                           // فقط در این صورت اعلام کن؛ حذف تکراری رویداد تکراری نمی‌سازد
    }

    public static void ReportKilled(EnemyAircraft enemy)           // اعلام کشته شدن
    {
        if (enemy == null) return;                                 // ورودی نامعتبر
        Unregister(enemy);                                         // اول از لیست حذف می‌شود، پس هنگام دریافت EnemyKilled شمارش Count درست است
        EnemyKilled?.Invoke(enemy);                                // بعد اعلام کشته شدن
    }
}
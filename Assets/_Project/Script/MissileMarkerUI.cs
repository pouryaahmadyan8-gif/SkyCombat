using TMPro;
using UnityEngine;
using UnityEngine.UI;

// نمایشگر تکی هر هدف موشک روی HUD (لوزی قرمز کوچک + تعداد موشک تخصیص‌یافته).
public class MissileMarkerUI : MonoBehaviour
{
    [SerializeField] private RectTransform diamondRect;
    [SerializeField] private Image diamondImage;
    [SerializeField] private TMP_Text countText; // اختیاری؛ اگر خالی باشد نادیده گرفته می‌شود
    [SerializeField] private float lockingScale = 0.85f;
    [SerializeField] private float lockedScale = 1.15f;

    public RectTransform RectTransform { get; private set; }

    private void Awake()
    {
        RectTransform = GetComponent<RectTransform>();
        if (diamondRect == null)
            diamondRect = RectTransform;
    }

    public void SetVisualState(Color color, bool isLocked, float progress, int missileCount)
    {
        if (diamondImage != null)
            diamondImage.color = color;

        if (diamondRect != null)
        {
            float s = isLocked ? lockedScale : Mathf.Lerp(lockingScale, 1f, progress);
            diamondRect.localScale = Vector3.one * s;
        }

        if (countText != null)
        {
            if (missileCount > 0)
            {
                countText.gameObject.SetActive(true);
                countText.text = missileCount.ToString();
            }
            else
            {
                countText.gameObject.SetActive(false);
            }
        }
    }
}
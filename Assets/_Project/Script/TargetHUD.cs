using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// TargetHUD فقط وظیفهٔ نمایش وضعیت قفل مسلسل و موشک را بر اساس خروجی TargetSystem دارد.
// هیچ منطق هدف‌گیری یا تخصیص موشک در این اسکریپت وجود ندارد.
public class TargetHUD : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private TargetSystem targetSystem;
    [SerializeField] private Camera worldCamera;
    [SerializeField] private RectTransform hudCanvasRect;

    [Header("Gun Fixed Zone Circle (Static on Screen)")]
    [SerializeField] private RectTransform gunZoneCircle;          // دایرهٔ بزرگ غیرمتحرک روی صفحه
    [SerializeField] private Image gunZoneCircleImage;
    [SerializeField] private bool showZoneOnlyWhenTargetInRange = true; // اگر true باشد فقط وقتی هدف در محدودهٔ مسلسل است ظاهر می‌شود
    [SerializeField] private Color gunZoneIdleOrLockingColor = new Color(1f, 0.85f, 0.1f, 0.45f);
    [SerializeField] private Color gunZoneLockedColor = new Color(0.15f, 1f, 0.35f, 0.7f);

    [Header("Gun Target Circle (Tracks Target)")]
    [SerializeField] private RectTransform gunTargetCircle;        // دایرهٔ کوچک که روی هدف قرار می‌گیرد
    [SerializeField] private Image gunTargetCircleImage;
    [SerializeField] private Image gunLockFillImage;             // اختیاری: نمایش پیشرفت ۰ تا ۱ قفل مسلسل
    [SerializeField] private bool useLeadPositionForGunCircle = false; // اختیاری: پیش‌بینی جلوی هدف برای مسلسل
    [SerializeField, Min(1f)] private float bulletSpeedForLead = 450f;
    [SerializeField] private Color gunLockingColor = new Color(1f, 0.85f, 0.1f, 0.9f);
    [SerializeField] private Color gunLockedColor = new Color(0.15f, 1f, 0.35f, 1f);
    [SerializeField] private float gunLockingScale = 1.2f;
    [SerializeField] private float gunLockedScale = 0.95f;

    [Header("Missile Reticles (Small Red Diamonds)")]
    [SerializeField] private MissileMarkerUI missileMarkerPrefab;
    [SerializeField] private Transform missileMarkersContainer;
    [SerializeField] private Color missileLockingColor = new Color(1f, 0.35f, 0.35f, 0.8f);
    [SerializeField] private Color missileLockedColor = new Color(1f, 0.05f, 0.05f, 1f);
    [SerializeField, Min(1)] private int initialPoolSize = 8;

    private readonly List<MissileMarkerUI> markerPool = new List<MissileMarkerUI>(16);

    private void Awake()
    {
        if (worldCamera == null)
            worldCamera = Camera.main;

        if (hudCanvasRect == null && missileMarkersContainer != null)
            hudCanvasRect = missileMarkersContainer.GetComponentInParent<Canvas>()?.GetComponent<RectTransform>();

        if (gunZoneCircle != null)
            gunZoneCircle.gameObject.SetActive(false);

        if (gunTargetCircle != null)
            gunTargetCircle.gameObject.SetActive(false);

        InitializeMarkerPool();
    }

    private void InitializeMarkerPool()
    {
        if (missileMarkerPrefab == null || missileMarkersContainer == null) return;

        int targetCount = Mathf.Max(initialPoolSize, 1);
        for (int i = markerPool.Count; i < targetCount; i++)
        {
            MissileMarkerUI instance = Instantiate(missileMarkerPrefab, missileMarkersContainer);
            instance.gameObject.SetActive(false);
            markerPool.Add(instance);
        }
    }

    private void LateUpdate()
    {
        if (targetSystem == null) return;

        if (worldCamera == null)
            worldCamera = Camera.main;

        if (worldCamera == null) return;

        UpdateGunIndicators();
        UpdateMissileReticles();
    }

    private void UpdateGunIndicators()
    {
        EnemyAircraft gunTarget = targetSystem.GunTarget;
        TargetSystem.LockState state = targetSystem.GunLockState;
        bool hasValidTarget = gunTarget != null && gunTarget.IsAlive && state != TargetSystem.LockState.None;
        bool isLocked = state == TargetSystem.LockState.Locked;
        float progress = targetSystem.GunLockProgress;

        // ۱. دایرهٔ بزرگ غیرمتحرک روی صفحه (موقعیتش در UI دست‌نخورده می‌ماند)
        if (gunZoneCircle != null)
        {
            bool shouldShowZone = showZoneOnlyWhenTargetInRange ? hasValidTarget : true;
            gunZoneCircle.gameObject.SetActive(shouldShowZone);

            if (shouldShowZone && gunZoneCircleImage != null)
            {
                gunZoneCircleImage.color = isLocked ? gunZoneLockedColor : gunZoneIdleOrLockingColor;
            }
        }

        // ۲. دایرهٔ کوچک روی هدف
        if (gunTargetCircle != null)
        {
            if (!hasValidTarget)
            {
                gunTargetCircle.gameObject.SetActive(false);
                return;
            }

            Vector3 worldAimPos = GetGunWorldPoint(gunTarget);
            if (!TryWorldToCanvasPosition(worldAimPos, out Vector2 anchoredPos))
            {
                gunTargetCircle.gameObject.SetActive(false);
                return;
            }

            gunTargetCircle.gameObject.SetActive(true);
            gunTargetCircle.anchoredPosition = anchoredPos;

            if (gunTargetCircleImage != null)
                gunTargetCircleImage.color = isLocked ? gunLockedColor : gunLockingColor;

            if (gunLockFillImage != null)
                gunLockFillImage.fillAmount = progress;

            float targetScale = isLocked ? gunLockedScale : Mathf.Lerp(gunLockingScale, gunLockedScale, progress);
            gunTargetCircle.localScale = Vector3.one * targetScale;
        }
    }

    private Vector3 GetGunWorldPoint(EnemyAircraft gunTarget)
    {
        Vector3 basePos = gunTarget.AimPosition;
        if (!useLeadPositionForGunCircle || bulletSpeedForLead <= 1f)
            return basePos;

        float dist = Vector3.Distance(worldCamera.transform.position, basePos);
        float travelTime = dist / bulletSpeedForLead;
        return basePos + gunTarget.Velocity * travelTime;
    }

    private void UpdateMissileReticles()
    {
        if (missileMarkerPrefab == null || missileMarkersContainer == null) return;

        IReadOnlyList<TargetSystem.MissileTargetAssignment> assignments = targetSystem.MissileAssignments;
        int activeMarkerIndex = 0;

        for (int i = 0; i < assignments.Count; i++)
        {
            TargetSystem.MissileTargetAssignment assignment = assignments[i];
            if (assignment.target == null || !assignment.target.IsAlive) continue;

            if (!TryWorldToCanvasPosition(assignment.target.AimPosition, out Vector2 anchoredPos))
                continue;

            MissileMarkerUI marker = GetOrCreateMarker(activeMarkerIndex);
            activeMarkerIndex++;

            marker.gameObject.SetActive(true);
            marker.RectTransform.anchoredPosition = anchoredPos;

            Color c = assignment.isLocked ? missileLockedColor : missileLockingColor;
            marker.SetVisualState(
                color: c,
                isLocked: assignment.isLocked,
                progress: assignment.lockProgress,
                missileCount: assignment.assignedMissiles
            );
        }

        for (int i = activeMarkerIndex; i < markerPool.Count; i++)
        {
            if (markerPool[i].gameObject.activeSelf)
                markerPool[i].gameObject.SetActive(false);
        }
    }

    private MissileMarkerUI GetOrCreateMarker(int index)
    {
        while (index >= markerPool.Count)
        {
            MissileMarkerUI created = Instantiate(missileMarkerPrefab, missileMarkersContainer);
            created.gameObject.SetActive(false);
            markerPool.Add(created);
        }
        return markerPool[index];
    }

    private bool TryWorldToCanvasPosition(Vector3 worldPos, out Vector2 anchoredPos)
    {
        anchoredPos = Vector2.zero;

        Vector3 screenPoint = worldCamera.WorldToScreenPoint(worldPos);
        if (screenPoint.z <= 0f) return false;

        if (hudCanvasRect == null)
        {
            anchoredPos = new Vector2(screenPoint.x, screenPoint.y);
            return true;
        }

        Canvas parentCanvas = hudCanvasRect.GetComponent<Canvas>();
        Camera uiCam = (parentCanvas != null && parentCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
            ? parentCanvas.worldCamera
            : null;

        return RectTransformUtility.ScreenPointToLocalPointInRectangle(
            hudCanvasRect,
            new Vector2(screenPoint.x, screenPoint.y),
            uiCam,
            out anchoredPos
        );
    }
}
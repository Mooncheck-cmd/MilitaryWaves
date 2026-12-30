using UnityEngine;
using UnityEngine.UI;

public sealed class MainMenuCameraPass : MonoBehaviour
{
    private enum Phase
    {
        Approaching,
        FadingOut,
        FadingIn
    }

    private const float FadePeakAlpha = 1f;
    private const float FadeDuration = 0.8f;
    private const float FadeStartDistance = 7f;
    private const float PanzerGroundY = -0.9f;
    private static readonly float[] TankYawCorrections = { 0f, 0f, 90f, 0f, 90f };

    private Transform cameraTransform;
    private MainMenuTankMotion tankMotion;
    private GameObject[] tankPrefabs;
    private Vector3 cameraStartPosition;
    private Quaternion cameraStartRotation;
    private Vector3 cameraFadeStartPosition;
    private Quaternion cameraFadeStartRotation;
    private Vector3 tankStartPosition;
    private Quaternion tankStartRotation;
    private Vector3 tankStartScale;
    private Vector3 tankBoundsCenterOffset;
    private Vector3 referenceBoundsCenter;
    private float initialSeparation;
    private float overflightHeight;
    private float cameraSpeed;
    private float tankSpeed;
    private float tankEndZ;
    private float referenceEndCenterZ;
    private float referenceFootprintSize;
    private float referenceGroundLevel;
    private float phaseTime;
    private Image fadeImage;
    private Phase phase;
    private int nextTankIndex = 1;

    public void Initialize(MainMenuTankMotion targetTank, float approachSpeed, GameObject[] availableTanks)
    {
        tankMotion = targetTank;
        tankPrefabs = availableTanks;
        cameraTransform = transform;
        cameraStartPosition = cameraTransform.position;
        cameraStartRotation = cameraTransform.rotation;
        tankStartPosition = tankMotion.transform.position;
        tankStartRotation = tankMotion.transform.rotation;
        tankStartScale = tankMotion.transform.localScale;
        tankSpeed = tankMotion.Speed;
        tankEndZ = tankMotion.EndZ;
        referenceGroundLevel = tankMotion.GroundY;
        cameraSpeed = Mathf.Max(0.1f, approachSpeed);

        UpdateTankBounds();
        referenceBoundsCenter = tankMotion.transform.position + tankBoundsCenterOffset;
        var referenceRenderers = tankMotion.GetComponentsInChildren<Renderer>();
        if (referenceRenderers.Length > 0)
        {
            var referenceBounds = GetBounds(referenceRenderers);
            referenceBoundsCenter = referenceBounds.center;
            referenceFootprintSize = Mathf.Max(referenceBounds.size.x, referenceBounds.size.z);
            referenceGroundLevel = referenceBounds.min.y;
        }

        referenceEndCenterZ = tankEndZ + tankBoundsCenterOffset.z;
        initialSeparation = Mathf.Max(
            1f,
            tankStartPosition.z + tankBoundsCenterOffset.z - cameraStartPosition.z);

        ValidateTankPrefabs();
        CreateFadeOverlay();
    }

    private void Update()
    {
        if (phase == Phase.Approaching)
        {
            cameraTransform.position += Vector3.forward * (cameraSpeed * Time.deltaTime);
            var tankCenterZ = tankMotion.transform.position.z + tankBoundsCenterOffset.z;
            var separation = tankCenterZ - cameraTransform.position.z;
            var approachProgress = Mathf.Clamp01(1f - separation / initialSeparation);
            var easedProgress = approachProgress * approachProgress * (3f - 2f * approachProgress);
            var cameraPosition = cameraTransform.position;
            cameraPosition.y = Mathf.Lerp(cameraStartPosition.y, overflightHeight, easedProgress);
            cameraTransform.position = cameraPosition;
            cameraTransform.LookAt(tankMotion.transform.position + tankBoundsCenterOffset);

            if (tankCenterZ - cameraTransform.position.z <= FadeStartDistance)
            {
                tankMotion.enabled = false;
                cameraFadeStartPosition = cameraTransform.position;
                cameraFadeStartRotation = cameraTransform.rotation;
                phase = Phase.FadingOut;
                phaseTime = 0f;
            }

            return;
        }

        phaseTime += Time.deltaTime;
        var progress = Mathf.Clamp01(phaseTime / FadeDuration);
        if (phase == Phase.FadingOut)
        {
            var easedProgress = progress * progress * (3f - 2f * progress);
            cameraTransform.position = Vector3.Lerp(cameraFadeStartPosition, cameraStartPosition, easedProgress);
            cameraTransform.rotation = Quaternion.Slerp(cameraFadeStartRotation, cameraStartRotation, easedProgress);
            SetFadeAlpha(Mathf.Lerp(0f, FadePeakAlpha, progress));
            if (progress >= 1f)
            {
                cameraTransform.SetPositionAndRotation(cameraStartPosition, cameraStartRotation);
                SwapTank();
                phase = Phase.FadingIn;
                phaseTime = 0f;
            }

            return;
        }

        SetFadeAlpha(Mathf.Lerp(FadePeakAlpha, 0f, progress));
        if (progress >= 1f)
        {
            SetFadeAlpha(0f);
            tankMotion.enabled = true;
            phase = Phase.Approaching;
        }
    }

    private void SwapTank()
    {
        if (tankPrefabs == null || tankPrefabs.Length == 0)
        {
            tankMotion.transform.position = tankStartPosition;
            return;
        }

        var prefabIndex = nextTankIndex;
        var prefab = tankPrefabs[prefabIndex];
        if (prefab == null)
        {
            Debug.LogError($"Alternate tank prefab at index {prefabIndex} is missing.");
            tankMotion.transform.position = tankStartPosition;
            return;
        }

        nextTankIndex = (nextTankIndex + 1) % tankPrefabs.Length;

        var tankObject = Instantiate(prefab);
        var yawCorrection = prefabIndex < TankYawCorrections.Length
            ? TankYawCorrections[prefabIndex]
            : 0f;
        tankObject.transform.SetPositionAndRotation(
            tankStartPosition,
            Quaternion.AngleAxis(yawCorrection, Vector3.up) * tankStartRotation);
        tankObject.transform.localScale = tankStartScale;

        var renderers = tankObject.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
        {
            Debug.LogError($"Alternate tank prefab '{prefab.name}' has no renderers to size or align.");
            Destroy(tankObject);
            tankMotion.transform.position = tankStartPosition;
            return;
        }

        var bounds = GetBounds(renderers);
        var footprintSize = Mathf.Max(bounds.size.x, bounds.size.z);
        if (referenceFootprintSize > 0f && footprintSize > 0f)
        {
            tankObject.transform.localScale *= referenceFootprintSize / footprintSize;
            bounds = GetBounds(renderers);
        }

        var verticalAdjustment = prefabIndex == 3
            ? PanzerGroundY - tankObject.transform.position.y
            : referenceGroundLevel - bounds.min.y;
        tankObject.transform.position += new Vector3(
            referenceBoundsCenter.x - bounds.center.x,
            verticalAdjustment,
            referenceBoundsCenter.z - bounds.center.z);
        bounds = GetBounds(renderers);
        tankBoundsCenterOffset = bounds.center - tankObject.transform.position;

        var replacementMotion = tankObject.GetComponent<MainMenuTankMotion>();
        if (replacementMotion == null)
        {
            replacementMotion = tankObject.AddComponent<MainMenuTankMotion>();
        }

        tankStartPosition = tankObject.transform.position;
        tankEndZ = referenceEndCenterZ - tankBoundsCenterOffset.z;
        replacementMotion.Configure(tankSpeed, tankStartPosition.z, tankEndZ, tankStartPosition.y);
        replacementMotion.enabled = false;

        var previousTank = tankMotion;
        tankMotion = replacementMotion;
        Destroy(previousTank.gameObject);
    }

    private void UpdateTankBounds()
    {
        var renderers = tankMotion.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
        {
            tankBoundsCenterOffset = Vector3.up;
            overflightHeight = tankStartPosition.y + 5f;
            return;
        }

        var bounds = GetBounds(renderers);
        tankBoundsCenterOffset = bounds.center - tankMotion.transform.position;
        overflightHeight = bounds.max.y + 3f;
    }

    private static Bounds GetBounds(Renderer[] renderers)
    {
        var bounds = renderers[0].bounds;
        for (var index = 1; index < renderers.Length; index++)
        {
            bounds.Encapsulate(renderers[index].bounds);
        }

        return bounds;
    }

    private void ValidateTankPrefabs()
    {
        if (tankPrefabs == null || tankPrefabs.Length == 0)
        {
            Debug.LogError("No alternate tank prefabs are assigned to the main menu.");
            return;
        }

        for (var index = 0; index < tankPrefabs.Length; index++)
        {
            if (tankPrefabs[index] == null)
            {
                Debug.LogError($"Alternate tank prefab at index {index} is missing.");
            }
        }
    }

    private void CreateFadeOverlay()
    {
        var canvasObject = new GameObject("Cinematic Fade Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);

        var imageObject = new GameObject("Fade", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        imageObject.transform.SetParent(canvasObject.transform, false);
        var rect = imageObject.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        fadeImage = imageObject.GetComponent<Image>();
        fadeImage.color = new Color(0f, 0f, 0f, 0f);
        fadeImage.raycastTarget = false;
    }

    private void SetFadeAlpha(float alpha)
    {
        var color = fadeImage.color;
        color.a = alpha;
        fadeImage.color = color;
    }
}

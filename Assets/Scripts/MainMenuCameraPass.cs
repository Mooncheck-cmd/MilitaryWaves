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

    private const float FadePeakAlpha = 0.48f;
    private const float FadeDuration = 0.24f;

    private Transform cameraTransform;
    private MainMenuTankMotion tankMotion;
    private GameObject[] tankPrefabs;
    private Vector3 cameraStartPosition;
    private Quaternion cameraStartRotation;
    private Vector3 tankStartPosition;
    private Quaternion tankStartRotation;
    private Vector3 tankStartScale;
    private Vector3 tankBoundsCenterOffset;
    private float initialSeparation;
    private float overflightHeight;
    private float cameraSpeed;
    private float tankSpeed;
    private float tankEndZ;
    private float tankGroundY;
    private float phaseTime;
    private Image fadeImage;
    private Phase phase;
    private int nextTankIndex;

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
        tankGroundY = tankMotion.GroundY;
        cameraSpeed = Mathf.Max(0.1f, approachSpeed);
        initialSeparation = Mathf.Max(1f, tankStartPosition.z - cameraStartPosition.z);

        UpdateTankBounds();
        ValidateTankPrefabs();

        CreateFadeOverlay();
    }

    private void Update()
    {
        if (phase == Phase.Approaching)
        {
            cameraTransform.position += Vector3.forward * (cameraSpeed * Time.deltaTime);
            var separation = tankMotion.transform.position.z - cameraTransform.position.z;
            var approachProgress = Mathf.Clamp01(1f - separation / initialSeparation);
            var easedProgress = approachProgress * approachProgress * (3f - 2f * approachProgress);
            var cameraPosition = cameraTransform.position;
            cameraPosition.y = Mathf.Lerp(cameraStartPosition.y, overflightHeight, easedProgress);
            cameraTransform.position = cameraPosition;
            cameraTransform.LookAt(tankMotion.transform.position + tankBoundsCenterOffset);

            if (cameraTransform.position.z >= tankMotion.transform.position.z)
            {
                tankMotion.enabled = false;
                phase = Phase.FadingOut;
                phaseTime = 0f;
            }

            return;
        }

        phaseTime += Time.deltaTime;
        var progress = Mathf.Clamp01(phaseTime / FadeDuration);
        if (phase == Phase.FadingOut)
        {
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

        var prefab = tankPrefabs[nextTankIndex];
        if (prefab == null)
        {
            Debug.LogError($"Alternate tank prefab at index {nextTankIndex} is missing.");
            tankMotion.transform.position = tankStartPosition;
            return;
        }

        nextTankIndex = (nextTankIndex + 1) % tankPrefabs.Length;

        var tankObject = Instantiate(prefab);
        tankObject.transform.SetPositionAndRotation(tankStartPosition, tankStartRotation);
        tankObject.transform.localScale = tankStartScale;

        var replacementMotion = tankObject.GetComponent<MainMenuTankMotion>();
        if (replacementMotion == null)
        {
            replacementMotion = tankObject.AddComponent<MainMenuTankMotion>();
        }

        replacementMotion.Configure(tankSpeed, tankStartPosition.z, tankEndZ, tankGroundY);
        replacementMotion.enabled = false;

        var previousTank = tankMotion;
        tankMotion = replacementMotion;

        var renderers = tankObject.GetComponentsInChildren<Renderer>();
        if (renderers.Length > 0)
        {
            var bounds = GetBounds(renderers);
            tankObject.transform.position += new Vector3(
                tankStartPosition.x - bounds.center.x,
                tankGroundY - bounds.min.y,
                tankStartPosition.z - bounds.center.z);
            tankStartPosition = tankObject.transform.position;
        }

        UpdateTankBounds();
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

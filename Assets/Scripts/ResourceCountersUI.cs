using UnityEngine;
using UnityEngine.UI;

public sealed class ResourceCountersUI : MonoBehaviour
{
    [SerializeField] private GoldStorage goldStorage;
    [SerializeField] private UnitStorage unitStorage;
    [SerializeField] private Text goldValueText;
    [SerializeField] private Text unitValueText;

    private PlayerCameraBinding cameraBinding;
    private PlayerProfileData playerProfile;
    private PlayerDataManager playerDataManager;
    private Camera uiCamera;
    private bool initialized;
    private bool subscribed;

    private void Start()
    {
        cameraBinding = GetComponent<PlayerCameraBinding>();
        if (cameraBinding != null)
        {
            uiCamera = GetComponent<Camera>();
            playerDataManager = PlayerDataManager.Instance;
            playerProfile = cameraBinding.Profile;
            if (uiCamera == null || playerDataManager == null || playerProfile == null)
            {
                Debug.LogError("Player resource counters require a bound player camera and PlayerDataManager.", this);
                enabled = false;
                return;
            }
        }
        else
        {
            if (goldStorage == null)
            {
                goldStorage = GetComponent<GoldStorage>();
            }

            if (unitStorage == null)
            {
                unitStorage = GetComponent<UnitStorage>();
            }
        }

        if (goldValueText == null || unitValueText == null)
        {
            CreateDefaultPanel(uiCamera);
        }

        if (playerProfile == null && (goldStorage == null || unitStorage == null))
        {
            Debug.LogError("ResourceCountersUI requires both storage components and both counter Text fields.", this);
            enabled = false;
            return;
        }

        initialized = true;
        SubscribeToChanges();
        RefreshCounters();
    }

    private void OnEnable()
    {
        SubscribeToChanges();
    }

    private void OnDisable()
    {
        if (!subscribed)
        {
            return;
        }

        if (playerProfile != null)
        {
            playerDataManager.PlayerProfileChanged -= OnPlayerProfileChanged;
        }
        else
        {
            goldStorage.GoldChanged -= UpdateGold;
            unitStorage.UnitsChanged -= UpdateUnits;
        }

        subscribed = false;
    }

    private void SubscribeToChanges()
    {
        if (!initialized || subscribed)
        {
            return;
        }

        if (playerProfile != null)
        {
            playerDataManager.PlayerProfileChanged += OnPlayerProfileChanged;
        }
        else
        {
            goldStorage.GoldChanged += UpdateGold;
            unitStorage.UnitsChanged += UpdateUnits;
        }

        subscribed = true;
    }

    private void OnPlayerProfileChanged(PlayerProfileData changedProfile)
    {
        if (changedProfile != null && changedProfile.PlayerNumber == playerProfile.PlayerNumber)
        {
            RefreshCounters();
        }
    }

    private void RefreshCounters()
    {
        if (playerProfile != null)
        {
            UpdateGold(playerProfile.Money);
            unitValueText.text = $"{playerProfile.Units}/{playerProfile.MaximumUnits}";
            return;
        }

        UpdateGold(goldStorage.CurrentGold);
        UpdateUnits(unitStorage.CurrentUnits);
    }

    private void UpdateGold(int amount)
    {
        goldValueText.text = amount.ToString("N0");
    }

    private void UpdateUnits(int amount)
    {
        unitValueText.text = $"{amount}/{unitStorage.MaxUnits}";
    }

    private void CreateDefaultPanel(Camera targetCamera)
    {
        var canvasObject = new GameObject(
            "Resource HUD Canvas",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster));

        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = targetCamera == null ? RenderMode.ScreenSpaceOverlay : RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = targetCamera;
        canvas.planeDistance = 1f;
        canvas.sortingOrder = 10;

        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        var panelObject = new GameObject(
            "Resource Panel",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image));
        panelObject.transform.SetParent(canvasObject.transform, false);

        var panelRect = panelObject.GetComponent<RectTransform>();
        panelRect.anchorMin = new Vector2(1, 0);
        panelRect.anchorMax = new Vector2(1, 0);
        panelRect.pivot = new Vector2(1, 0);
        panelRect.sizeDelta = new Vector2(210, 100);
        panelRect.anchoredPosition = new Vector2(-24, 24);

        var panelImage = panelObject.GetComponent<Image>();
        panelImage.color = new Color(0.055f, 0.075f, 0.1f, 0.92f);
        panelImage.raycastTarget = false;

        CreateIcon(
            "Gold Icon",
            "gold",
            panelObject.transform,
            new Vector2(12, -8),
            new Vector2(40, 40),
            false);

        goldValueText = CreateText(
            "Gold Counter",
            "0",
            panelObject.transform,
            new Vector2(68, -12),
            new Vector2(124, 38),
            22,
            FontStyle.Normal);

        CreateIcon(
            "Units Icon",
            "units",
            panelObject.transform,
            new Vector2(14, -54),
            new Vector2(42, 38),
            true);

        unitValueText = CreateText(
            "Unit Counter",
            "0",
            panelObject.transform,
            new Vector2(68, -54),
            new Vector2(124, 38),
            22,
            FontStyle.Normal);
    }

    private void CreateIcon(
        string objectName,
        string resourceName,
        Transform parent,
        Vector2 position,
        Vector2 size,
        bool preserveAspect)
    {
        var texture = Resources.Load<Texture2D>($"Icons/{resourceName}");
        if (texture == null)
        {
            Debug.LogError($"Missing resource icon: Assets/Resources/Icons/{resourceName}.png", this);
            return;
        }

        var iconObject = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image));
        iconObject.transform.SetParent(parent, false);

        var iconRect = iconObject.GetComponent<RectTransform>();
        iconRect.anchorMin = new Vector2(0, 1);
        iconRect.anchorMax = new Vector2(0, 1);
        iconRect.pivot = new Vector2(0, 1);
        iconRect.anchoredPosition = position;
        iconRect.sizeDelta = size;

        var image = iconObject.GetComponent<Image>();
        image.sprite = Sprite.Create(
            texture,
            new Rect(0, 0, texture.width, texture.height),
            new Vector2(0.5f, 0.5f));
        image.preserveAspect = preserveAspect;
        image.raycastTarget = false;
    }

    private static Text CreateText(
        string objectName,
        string initialText,
        Transform parent,
        Vector2 position,
        Vector2 size,
        int fontSize,
        FontStyle fontStyle)
    {
        var textObject = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Text));
        textObject.transform.SetParent(parent, false);

        var textRect = textObject.GetComponent<RectTransform>();
        textRect.anchorMin = new Vector2(0, 1);
        textRect.anchorMax = new Vector2(0, 1);
        textRect.pivot = new Vector2(0, 1);
        textRect.anchoredPosition = position;
        textRect.sizeDelta = size;

        var text = textObject.GetComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = fontSize;
        text.fontStyle = fontStyle;
        text.color = Color.white;
        text.alignment = TextAnchor.MiddleLeft;
        text.raycastTarget = false;
        text.text = initialText;
        return text;
    }
}

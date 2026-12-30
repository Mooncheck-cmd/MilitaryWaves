using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class MainMenuController : MonoBehaviour
{
    [SerializeField] private GameObject[] additionalTankPrefabs;

    private const string GameSceneName = "TestMap";
    private static readonly Color PanelColor = new Color(0.035f, 0.055f, 0.075f, 0.92f);
    private static readonly Color ButtonColor = new Color(0.09f, 0.14f, 0.18f, 0.97f);
    private static readonly Color AccentColor = new Color(0.88f, 0.61f, 0.23f, 1f);

    private Canvas canvas;
    private GameObject settingsPanel;
    private GameObject messagePanel;
    private GameObject lanPanel;
    private InputField hostAddressInput;
    private Text messageText;
    private Text lanStatusText;
    private LanNetworkSession lanNetworkSession;

    private void OnDestroy()
    {
        if (lanNetworkSession != null)
        {
            lanNetworkSession.StatusChanged -= OnLanStatusChanged;
        }
    }

    private void Start()
    {
        BuildInterface();

        var mainCamera = Camera.main;
        var tankMotion = FindFirstObjectByType<MainMenuTankMotion>();
        if (mainCamera == null || tankMotion == null)
        {
            Debug.LogError("The main menu camera or IS-2 motion component was not found.");
            return;
        }

        var cameraPass = mainCamera.GetComponent<MainMenuCameraPass>();
        if (cameraPass == null)
        {
            cameraPass = mainCamera.gameObject.AddComponent<MainMenuCameraPass>();
        }

        cameraPass.Initialize(tankMotion, 1.2f, additionalTankPrefabs);
    }

    private void BuildInterface()
    {
        if (EventSystem.current == null)
        {
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        }

        var canvasObject = new GameObject(
            "Main Menu Canvas",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster));
        canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20;

        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        CreatePanel("Menu Backplate", canvas.transform, new Vector2(0, 0), new Vector2(500, 870), PanelColor, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(24, 0));
        CreatePanel("Menu Accent Line", canvas.transform, new Vector2(0, 0), new Vector2(7, 870), AccentColor, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0));

        CreateText("Game Title", "Military Waves", canvas.transform, new Vector2(36, -86), new Vector2(440, 82), 48, FontStyle.Bold, TextAnchor.MiddleLeft);
        CreateText("Menu Subtitle", "КОМАНДУЙ. УДЕРЖИВАЙ. ПОБЕЖДАЙ.", canvas.transform, new Vector2(38, -154), new Vector2(410, 38), 15, FontStyle.Bold, TextAnchor.MiddleLeft, new Color(0.72f, 0.78f, 0.8f, 1f));

        var buttonLabels = new[] { "Одиночная игра", "Сетевая игра", "Настройки", "Выход" };
        var buttonY = new[] { -340f, -438f, -536f, -634f };
        for (var index = 0; index < buttonLabels.Length; index++)
        {
            var capturedIndex = index;
            CreateButton(buttonLabels[index], canvas.transform, new Vector2(40, buttonY[index]), () => OnMenuButton(capturedIndex));
        }

        CreateText("Version", "MILITARY WAVES  •  FIELD COMMAND", canvas.transform, new Vector2(38, -790), new Vector2(420, 32), 13, FontStyle.Normal, TextAnchor.MiddleLeft, new Color(0.58f, 0.65f, 0.68f, 1f));
        CreateSettingsPanel();
        CreateMessagePanel();
        CreateLanPanel();
    }

    private void OnMenuButton(int buttonIndex)
    {
        switch (buttonIndex)
        {
            case 0:
                LanNetworkSession.Instance?.Shutdown();
                PlayerDataManager.Instance?.SetSinglePlayerPresent(0);
                SceneManager.LoadScene(GameSceneName);
                break;
            case 1:
                lanPanel.SetActive(true);
                break;
            case 2:
                settingsPanel.SetActive(true);
                break;
            case 3:
                Application.Quit();
                break;
        }
    }

    private void CreateLanPanel()
    {
        lanPanel = CreatePanel("LAN Panel", canvas.transform, Vector2.zero, new Vector2(560, 540), PanelColor, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero).gameObject;
        lanPanel.GetComponent<Image>().raycastTarget = true;
        CreateText("LAN Title", "Сетевая игра по локальной сети", lanPanel.transform, new Vector2(28, -24), new Vector2(500, 60), 30, FontStyle.Bold, TextAnchor.MiddleCenter);
        CreateText("Host Address Label", "IPv4-адрес хоста", lanPanel.transform, new Vector2(40, -100), new Vector2(460, 32), 19, FontStyle.Normal, TextAnchor.MiddleLeft);

        var inputObject = new GameObject("Host IPv4 Input", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(InputField));
        inputObject.transform.SetParent(lanPanel.transform, false);
        var inputRect = inputObject.GetComponent<RectTransform>();
        SetRect(inputRect, new Vector2(40, -136), new Vector2(480, 54), new Vector2(0, 1), new Vector2(0, 1));
        var inputImage = inputObject.GetComponent<Image>();
        inputImage.color = ButtonColor;
        hostAddressInput = inputObject.GetComponent<InputField>();
        hostAddressInput.targetGraphic = inputImage;
        hostAddressInput.lineType = InputField.LineType.SingleLine;
        hostAddressInput.contentType = InputField.ContentType.Standard;

        var inputText = CreateText("Host IPv4 Text", string.Empty, inputObject.transform, new Vector2(12, -4), new Vector2(456, 46), 21, FontStyle.Normal, TextAnchor.MiddleLeft);
        inputText.raycastTarget = true;
        hostAddressInput.textComponent = inputText;
        var placeholder = CreateText("Host IPv4 Placeholder", "Например, 192.168.1.10", inputObject.transform, new Vector2(12, -4), new Vector2(456, 46), 19, FontStyle.Italic, TextAnchor.MiddleLeft, new Color(0.65f, 0.7f, 0.72f, 1f));
        hostAddressInput.placeholder = placeholder;
        hostAddressInput.text = "127.0.0.1";

        lanStatusText = CreateText("LAN Status", string.Empty, lanPanel.transform, new Vector2(40, -202), new Vector2(480, 44), 16, FontStyle.Normal, TextAnchor.MiddleCenter);
        CreateButton("Запустить Host", lanPanel.transform, new Vector2(40, -258), OnStartHost);
        CreateButton("Подключиться", lanPanel.transform, new Vector2(40, -338), OnJoinHost);
        CreateButton("Назад", lanPanel.transform, new Vector2(40, -418), () => lanPanel.SetActive(false));
        lanPanel.SetActive(false);
    }

    private void OnStartHost()
    {
        var session = GetLanNetworkSession();
        if (session.StartHost() && !session.LoadGameSceneAsHost())
        {
            session.Shutdown();
            lanStatusText.text = "Host запущен, но сцену загрузить не удалось.";
        }
    }

    private void OnJoinHost()
    {
        GetLanNetworkSession().StartClient(hostAddressInput.text.Trim());
    }

    private LanNetworkSession GetLanNetworkSession()
    {
        if (lanNetworkSession == null)
        {
            lanNetworkSession = LanNetworkSession.CreateOrGet();
            lanNetworkSession.StatusChanged += OnLanStatusChanged;
        }

        return lanNetworkSession;
    }

    private void OnLanStatusChanged(string status)
    {
        if (lanStatusText != null)
        {
            lanStatusText.text = status;
        }
    }

    private void CreateSettingsPanel()
    {
        settingsPanel = CreatePanel("Settings Panel", canvas.transform, new Vector2(0, 0), new Vector2(520, 390), PanelColor, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero).gameObject;
        settingsPanel.GetComponent<Image>().raycastTarget = true;
        CreateText("Settings Title", "Настройки", settingsPanel.transform, new Vector2(0, -40), new Vector2(460, 64), 38, FontStyle.Bold, TextAnchor.MiddleCenter);

        CreateText("Volume Label", "Громкость", settingsPanel.transform, new Vector2(40, -140), new Vector2(170, 38), 21, FontStyle.Normal, TextAnchor.MiddleLeft);
        var sliderObject = new GameObject("Volume Slider", typeof(RectTransform), typeof(Slider));
        sliderObject.transform.SetParent(settingsPanel.transform, false);
        SetRect(sliderObject.GetComponent<RectTransform>(), new Vector2(280, -159), new Vector2(240, 24), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
        var slider = sliderObject.GetComponent<Slider>();
        slider.minValue = 0;
        slider.maxValue = 1;
        slider.value = AudioListener.volume;
        CreatePanel("Background", sliderObject.transform, Vector2.zero, new Vector2(240, 8), new Color(0.22f, 0.28f, 0.31f, 1f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero);
        var fillArea = new GameObject("Fill Area", typeof(RectTransform));
        fillArea.transform.SetParent(sliderObject.transform, false);
        SetRect(fillArea.GetComponent<RectTransform>(), new Vector2(0, 0), new Vector2(220, 14), new Vector2(0, 0.5f), new Vector2(0, 0.5f));
        var fill = CreatePanel("Fill", fillArea.transform, Vector2.zero, new Vector2(220, 8), AccentColor, new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero);
        slider.fillRect = fill.GetComponent<RectTransform>();
        var handle = CreatePanel("Handle", sliderObject.transform, Vector2.zero, new Vector2(20, 28), Color.white, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero);
        slider.handleRect = handle.GetComponent<RectTransform>();
        slider.targetGraphic = handle.GetComponent<Image>();
        slider.onValueChanged.AddListener(value => AudioListener.volume = value);

        CreateButton("Полный экран", settingsPanel.transform, new Vector2(40, -220), () => Screen.fullScreen = !Screen.fullScreen);
        CreateButton("Назад", settingsPanel.transform, new Vector2(40, -300), () => settingsPanel.SetActive(false));
        settingsPanel.SetActive(false);
    }

    private void CreateMessagePanel()
    {
        var panel = CreatePanel("Message Panel", canvas.transform, new Vector2(0, 0), new Vector2(520, 260), PanelColor, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero);
        messagePanel = panel.gameObject;
        panel.GetComponent<Image>().raycastTarget = true;
        messageText = CreateText("Message", string.Empty, panel.transform, new Vector2(30, -30), new Vector2(460, 120), 24, FontStyle.Normal, TextAnchor.MiddleCenter);
        CreateButton("Понятно", panel.transform, new Vector2(40, -170), () => messagePanel.SetActive(false));
        messagePanel.SetActive(false);
    }

    private void ShowMessage(string value)
    {
        messageText.text = value;
        messagePanel.SetActive(true);
    }

    private void CreateButton(string label, Transform parent, Vector2 position, UnityEngine.Events.UnityAction onClick)
    {
        var buttonObject = new GameObject(label, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        buttonObject.transform.SetParent(parent, false);
        var rect = buttonObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0, 1);
        rect.anchorMax = new Vector2(0, 1);
        rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = position;
        rect.sizeDelta = new Vector2(420, 70);

        var image = buttonObject.GetComponent<Image>();
        image.color = ButtonColor;
        var button = buttonObject.GetComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.ColorTint;
        var colors = button.colors;
        colors.normalColor = ButtonColor;
        colors.highlightedColor = new Color(0.18f, 0.25f, 0.28f, 1f);
        colors.pressedColor = AccentColor;
        colors.selectedColor = colors.highlightedColor;
        colors.fadeDuration = 0.12f;
        button.colors = colors;
        button.onClick.AddListener(onClick);

        CreateText(label + " Label", label, buttonObject.transform, new Vector2(24, 0), new Vector2(360, 70), 24, FontStyle.Bold, TextAnchor.MiddleLeft);
        CreateText(label + " Arrow", "›", buttonObject.transform, new Vector2(380, 0), new Vector2(28, 70), 28, FontStyle.Normal, TextAnchor.MiddleCenter, AccentColor);
    }

    private static RectTransform CreatePanel(
        string objectName,
        Transform parent,
        Vector2 position,
        Vector2 size,
        Color color,
        Vector2 anchorMin,
        Vector2 anchorMax,
        Vector2 pivot)
    {
        var panelObject = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        panelObject.transform.SetParent(parent, false);
        var rect = panelObject.GetComponent<RectTransform>();
        SetRect(rect, position, size, anchorMin, anchorMax, pivot);
        var image = panelObject.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return rect;
    }

    private static Text CreateText(
        string objectName,
        string value,
        Transform parent,
        Vector2 position,
        Vector2 size,
        int fontSize,
        FontStyle style,
        TextAnchor alignment,
        Color? color = null)
    {
        var textObject = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
        textObject.transform.SetParent(parent, false);
        var rect = textObject.GetComponent<RectTransform>();
        SetRect(rect, position, size, new Vector2(0, 1), new Vector2(0, 1));

        var text = textObject.GetComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = fontSize;
        text.fontStyle = style;
        text.color = color ?? Color.white;
        text.alignment = alignment;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.text = value;
        text.raycastTarget = false;
        return text;
    }

    private static void SetRect(
        RectTransform rect,
        Vector2 position,
        Vector2 size,
        Vector2 anchorMin,
        Vector2 anchorMax,
        Vector2? pivot = null)
    {
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot ?? new Vector2(0, 1);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }
}

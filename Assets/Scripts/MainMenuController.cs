using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class MainMenuController : MonoBehaviour
{
    [SerializeField] private GameObject[] additionalTankPrefabs;

    private const string GameSceneName = "TestMap";
    private const string MenuMusicResourcePath = "Audio/axl-rosenberg-aithrios_BxMdfFaT";
    private static readonly Vector2Int[] SupportedResolutions =
    {
        new Vector2Int(854, 480),
        new Vector2Int(1280, 720),
        new Vector2Int(1600, 900),
        new Vector2Int(1920, 1080)
    };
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
    private AudioSource menuMusic;
    private Button[] resolutionButtons;
    private int selectedResolutionIndex;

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
        StartMenuMusic();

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

        CreatePanel("Menu Backplate", canvas.transform, new Vector2(0, 0), new Vector2(620, 960), PanelColor, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(24, 0));
        CreatePanel("Menu Accent Line", canvas.transform, new Vector2(0, 0), new Vector2(7, 960), AccentColor, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0));

        CreateText("Game Title", "Last Stand TD", canvas.transform, new Vector2(44, -100), new Vector2(520, 92), 54, FontStyle.Bold, TextAnchor.MiddleLeft);

        var buttonLabels = new[] { "Одиночная игра", "Сетевая игра", "Настройки", "Выход" };
        var buttonY = new[] { -330f, -448f, -566f, -684f };
        for (var index = 0; index < buttonLabels.Length; index++)
        {
            var capturedIndex = index;
            CreateButton(buttonLabels[index], canvas.transform, new Vector2(40, buttonY[index]), () => OnMenuButton(capturedIndex), true);
        }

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
            {
                var showLanPanel = !lanPanel.activeSelf;
                settingsPanel.SetActive(false);
                lanPanel.SetActive(showLanPanel);
                break;
            }
            case 2:
            {
                var showSettingsPanel = !settingsPanel.activeSelf;
                lanPanel.SetActive(false);
                settingsPanel.SetActive(showSettingsPanel);
                break;
            }
            case 3:
                Application.Quit();
                break;
        }
    }

    private void CreateLanPanel()
    {
        lanPanel = CreatePanel("LAN Panel", canvas.transform, Vector2.zero, Vector2.zero, PanelColor, new Vector2(0.33f, 0), new Vector2(0.94f, 1), Vector2.zero).gameObject;
        var lanPanelRect = lanPanel.GetComponent<RectTransform>();
        lanPanelRect.offsetMin = Vector2.zero;
        lanPanelRect.offsetMax = Vector2.zero;
        lanPanel.GetComponent<Image>().raycastTarget = true;
        CreateText("LAN Title", "Сетевая игра по локальной сети", lanPanel.transform, new Vector2(0, -42), new Vector2(1040, 76), 42, FontStyle.Bold, TextAnchor.MiddleCenter);
        CreateText("Host Address Label", "IPv4-адрес хоста", lanPanel.transform, new Vector2(80, -150), new Vector2(960, 48), 26, FontStyle.Normal, TextAnchor.MiddleLeft);

        var inputObject = new GameObject("Host IPv4 Input", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(InputField));
        inputObject.transform.SetParent(lanPanel.transform, false);
        var inputRect = inputObject.GetComponent<RectTransform>();
        SetRect(inputRect, new Vector2(80, -205), new Vector2(960, 76), new Vector2(0, 1), new Vector2(0, 1));
        var inputImage = inputObject.GetComponent<Image>();
        inputImage.color = ButtonColor;
        hostAddressInput = inputObject.GetComponent<InputField>();
        hostAddressInput.targetGraphic = inputImage;
        hostAddressInput.lineType = InputField.LineType.SingleLine;
        hostAddressInput.contentType = InputField.ContentType.Standard;

        var inputText = CreateText("Host IPv4 Text", string.Empty, inputObject.transform, new Vector2(18, -4), new Vector2(920, 68), 28, FontStyle.Normal, TextAnchor.MiddleLeft);
        inputText.raycastTarget = true;
        hostAddressInput.textComponent = inputText;
        var placeholder = CreateText("Host IPv4 Placeholder", "Например, 192.168.1.10", inputObject.transform, new Vector2(18, -4), new Vector2(920, 68), 26, FontStyle.Italic, TextAnchor.MiddleLeft, new Color(0.65f, 0.7f, 0.72f, 1f));
        hostAddressInput.placeholder = placeholder;
        hostAddressInput.text = "127.0.0.1";

        lanStatusText = CreateText("LAN Status", string.Empty, lanPanel.transform, new Vector2(80, -310), new Vector2(960, 64), 22, FontStyle.Normal, TextAnchor.MiddleCenter);
        CreateButton("Запустить Host", lanPanel.transform, new Vector2(280, -400), OnStartHost, true);
        CreateButton("Подключиться", lanPanel.transform, new Vector2(280, -530), OnJoinHost, true);
        CreateButton("Назад", lanPanel.transform, new Vector2(280, -660), () => lanPanel.SetActive(false), true);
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
        settingsPanel = CreatePanel("Settings Panel", canvas.transform, Vector2.zero, Vector2.zero, PanelColor, new Vector2(0.33f, 0), new Vector2(0.94f, 1), Vector2.zero).gameObject;
        var settingsRect = settingsPanel.GetComponent<RectTransform>();
        settingsRect.offsetMin = Vector2.zero;
        settingsRect.offsetMax = Vector2.zero;
        settingsPanel.GetComponent<Image>().raycastTarget = true;
        CreateText("Settings Title", "Настройки", settingsPanel.transform, new Vector2(0, -35), new Vector2(1040, 76), 46, FontStyle.Bold, TextAnchor.MiddleCenter);

        CreateText("Resolution Label", "Разрешение экрана", settingsPanel.transform, new Vector2(80, -150), new Vector2(960, 48), 26, FontStyle.Normal, TextAnchor.MiddleLeft);
        CreateResolutionOptions();
        CreateText("Volume Label", "Громкость", settingsPanel.transform, new Vector2(80, -480), new Vector2(960, 48), 26, FontStyle.Normal, TextAnchor.MiddleLeft);
        CreateVolumeSlider();
        CreateButton("Полный экран", settingsPanel.transform, new Vector2(280, -650), () => Screen.fullScreen = !Screen.fullScreen, true);
        CreateButton("Назад", settingsPanel.transform, new Vector2(280, -770), () => settingsPanel.SetActive(false), true);
        settingsPanel.SetActive(false);
    }

    private void CreateResolutionOptions()
    {
        var currentIndex = 0;
        for (var index = 0; index < SupportedResolutions.Length; index++)
        {
            if (Screen.width == SupportedResolutions[index].x && Screen.height == SupportedResolutions[index].y)
            {
                currentIndex = index;
                break;
            }
        }

        var savedIndex = PlayerPrefs.GetInt("MenuResolutionIndex", currentIndex);
        if (savedIndex >= 0 && savedIndex < SupportedResolutions.Length)
        {
            currentIndex = savedIndex;
        }

        selectedResolutionIndex = currentIndex;
        resolutionButtons = new Button[SupportedResolutions.Length];
        for (var index = 0; index < SupportedResolutions.Length; index++)
        {
            var resolution = SupportedResolutions[index];
            var optionObject = new GameObject(
                $"Resolution {resolution.x}x{resolution.y}",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image),
                typeof(Button));
            optionObject.transform.SetParent(settingsPanel.transform, false);
            SetRect(optionObject.GetComponent<RectTransform>(), new Vector2(80, -200 - index * 64), new Vector2(960, 56), new Vector2(0, 1), new Vector2(0, 1));

            var image = optionObject.GetComponent<Image>();
            image.color = index == currentIndex ? new Color(0.14f, 0.2f, 0.24f, 1f) : ButtonColor;
            var button = optionObject.GetComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.ColorTint;
            var colors = button.colors;
            colors.normalColor = image.color;
            colors.highlightedColor = new Color(0.2f, 0.28f, 0.32f, 1f);
            colors.pressedColor = AccentColor;
            button.colors = colors;

            CreateText(
                $"Resolution Label {resolution.x}x{resolution.y}",
                $"{resolution.x} × {resolution.y}",
                optionObject.transform,
                new Vector2(18, -2),
                new Vector2(920, 52),
                28,
                FontStyle.Normal,
                TextAnchor.MiddleLeft);

            var capturedIndex = index;
            button.onClick.AddListener(() => ApplyResolution(capturedIndex));
            resolutionButtons[index] = button;
        }

        ApplyResolution(currentIndex);
    }

    private void CreateVolumeSlider()
    {
        var sliderObject = new GameObject("Volume Slider", typeof(RectTransform), typeof(Slider), typeof(RectMask2D));
        sliderObject.transform.SetParent(settingsPanel.transform, false);
        SetRect(sliderObject.GetComponent<RectTransform>(), new Vector2(80, -535), new Vector2(960, 40), new Vector2(0, 1), new Vector2(0, 1));

        var slider = sliderObject.GetComponent<Slider>();
        slider.minValue = 0;
        slider.maxValue = 1;
        slider.direction = Slider.Direction.LeftToRight;
        slider.value = PlayerPrefs.GetFloat("MenuVolume", AudioListener.volume);

        var track = CreatePanel("Volume Track", sliderObject.transform, new Vector2(20, 0), new Vector2(920, 8), Color.black, new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero);
        track.GetComponent<Image>().raycastTarget = true;
        var fillAreaObject = new GameObject("Fill Area", typeof(RectTransform));
        fillAreaObject.transform.SetParent(sliderObject.transform, false);
        SetRect(fillAreaObject.GetComponent<RectTransform>(), new Vector2(20, 0), new Vector2(920, 16), new Vector2(0, 0.5f), new Vector2(0, 0.5f));
        var fill = CreatePanel("Fill", fillAreaObject.transform, Vector2.zero, new Vector2(920, 8), Color.black, new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero);
        slider.fillRect = fill.GetComponent<RectTransform>();
        var handleAreaObject = new GameObject("Handle Slide Area", typeof(RectTransform));
        handleAreaObject.transform.SetParent(sliderObject.transform, false);
        var handleArea = handleAreaObject.GetComponent<RectTransform>();
        handleArea.anchorMin = Vector2.zero;
        handleArea.anchorMax = Vector2.one;
        handleArea.offsetMin = new Vector2(20, 0);
        handleArea.offsetMax = new Vector2(-20, 0);
        var handle = CreatePanel("Handle", handleArea.transform, Vector2.zero, new Vector2(22, 30), Color.white, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero);
        var handleImage = handle.GetComponent<Image>();
        handleImage.color = Color.white;
        handleImage.raycastTarget = true;
        handle.SetAsLastSibling();
        slider.handleRect = handle.GetComponent<RectTransform>();
        slider.targetGraphic = handleImage;
        slider.onValueChanged.AddListener(value =>
        {
            AudioListener.volume = value;
            PlayerPrefs.SetFloat("MenuVolume", value);
        });
        AudioListener.volume = slider.value;
    }

    private void ApplyResolution(int resolutionIndex)
    {
        if (resolutionIndex < 0 || resolutionIndex >= SupportedResolutions.Length)
        {
            Debug.LogError($"Unsupported resolution option index: {resolutionIndex}.");
            return;
        }

        var resolution = SupportedResolutions[resolutionIndex];
        selectedResolutionIndex = resolutionIndex;
        if (resolutionButtons != null)
        {
            for (var index = 0; index < resolutionButtons.Length; index++)
            {
                var button = resolutionButtons[index];
                var optionColor = index == selectedResolutionIndex
                    ? new Color(0.14f, 0.2f, 0.24f, 1f)
                    : ButtonColor;
                button.GetComponent<Image>().color = optionColor;
                var colors = button.colors;
                colors.normalColor = optionColor;
                button.colors = colors;
            }
        }

        var fullScreenMode = Screen.fullScreenMode == FullScreenMode.Windowed
            ? FullScreenMode.Windowed
            : FullScreenMode.ExclusiveFullScreen;
        Screen.SetResolution(resolution.x, resolution.y, fullScreenMode);
        PlayerPrefs.SetInt("MenuResolutionIndex", resolutionIndex);
        PlayerPrefs.Save();
    }

    private void StartMenuMusic()
    {
        var clip = Resources.Load<AudioClip>(MenuMusicResourcePath);
        if (clip == null)
        {
            Debug.LogError($"Could not load original main menu music at Resources/{MenuMusicResourcePath}.");
            return;
        }

        var musicObject = new GameObject("Main Menu Music");
        musicObject.transform.SetParent(transform, false);
        menuMusic = musicObject.AddComponent<AudioSource>();
        menuMusic.clip = clip;
        menuMusic.loop = true;
        menuMusic.playOnAwake = false;
        menuMusic.spatialBlend = 0f;
        menuMusic.volume = 1f;
        menuMusic.Play();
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

    private void CreateButton(string label, Transform parent, Vector2 position, UnityEngine.Events.UnityAction onClick, bool large = false)
    {
        var buttonObject = new GameObject(label, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        buttonObject.transform.SetParent(parent, false);
        var rect = buttonObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0, 1);
        rect.anchorMax = new Vector2(0, 1);
        rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = position;
        var buttonSize = large ? new Vector2(560, 92) : new Vector2(420, 70);
        rect.sizeDelta = buttonSize;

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

        var labelFontSize = large ? 30 : 24;
        var labelWidth = large ? 492 : 360;
        var labelHeight = large ? 92 : 70;
        var arrowX = large ? 512 : 380;
        CreateText(label + " Label", label, buttonObject.transform, new Vector2(24, 0), new Vector2(labelWidth, labelHeight), labelFontSize, FontStyle.Bold, TextAnchor.MiddleLeft);
        CreateText(label + " Arrow", "›", buttonObject.transform, new Vector2(arrowX, 0), new Vector2(28, labelHeight), large ? 32 : 28, FontStyle.Normal, TextAnchor.MiddleCenter, AccentColor);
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

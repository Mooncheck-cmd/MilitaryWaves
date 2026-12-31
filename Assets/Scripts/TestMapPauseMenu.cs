using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class TestMapPauseMenu : MonoBehaviour
{
    private const string GameSceneName = "TestMap";
    private const string MainMenuSceneName = "MainMenu";
    private const string BackgroundMusicResourcePath = "Audio/TestMapBackground";
    private static readonly Vector2Int[] SupportedResolutions =
    {
        new Vector2Int(854, 480),
        new Vector2Int(1280, 720),
        new Vector2Int(1600, 900),
        new Vector2Int(1920, 1080)
    };

    private static readonly Color PanelColor = new Color(0f, 0f, 0f, 0.98f);
    private static readonly Color ButtonColor = new Color(0.13f, 0.13f, 0.13f, 1f);
    private static readonly Color HighlightColor = new Color(0.34f, 0.34f, 0.34f, 1f);

    private Canvas canvas;
    private GameObject pausePanel;
    private GameObject settingsPanel;
    private Slider volumeSlider;
    private AudioSource backgroundMusic;
    private Button[] resolutionButtons;
    private int selectedResolutionIndex;
    private bool isPaused;
    private float previousTimeScale = 1f;
    private bool previousAudioPaused;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterSceneListener()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != GameSceneName || FindFirstObjectByType<TestMapPauseMenu>() != null)
        {
            return;
        }

        new GameObject("TestMap Pause Menu").AddComponent<TestMapPauseMenu>();
    }

    private void Awake()
    {
        BuildInterface();
        StartBackgroundMusic();
    }

    private void StartBackgroundMusic()
    {
        var clip = Resources.Load<AudioClip>(BackgroundMusicResourcePath);
        if (clip == null)
        {
            Debug.LogError($"Could not load TestMap background music at Resources/{BackgroundMusicResourcePath}.");
            return;
        }

        backgroundMusic = gameObject.AddComponent<AudioSource>();
        backgroundMusic.clip = clip;
        backgroundMusic.loop = true;
        backgroundMusic.playOnAwake = false;
        backgroundMusic.spatialBlend = 0f;
        backgroundMusic.volume = 1f;
        backgroundMusic.Play();
    }

    private void Update()
    {
        if (Keyboard.current == null || !Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            return;
        }

        if (!isPaused)
        {
            SetPaused(true);
            return;
        }

        if (settingsPanel.activeSelf)
        {
            ShowPausePanel();
            return;
        }

        SetPaused(false);
    }

    private void OnDestroy()
    {
        if (isPaused)
        {
            Time.timeScale = previousTimeScale;
            AudioListener.pause = previousAudioPaused;
        }

    }

    private void BuildInterface()
    {
        EnsureEventSystem();

        var canvasObject = new GameObject(
            "Pause Menu Canvas",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster));
        canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 200;

        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var backdrop = CreatePanel("Pause Backdrop", canvas.transform, Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.8f), Vector2.zero, Vector2.one, Vector2.zero);
        backdrop.GetComponent<Image>().raycastTarget = true;
        pausePanel = CreatePanel("Pause Options", canvas.transform, Vector2.zero, new Vector2(760f, 650f), PanelColor, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f)).gameObject;
        pausePanel.GetComponent<Image>().raycastTarget = true;
        CreateText("Pause Title", "Пауза", pausePanel.transform, new Vector2(0f, -44f), new Vector2(680f, 72f), 44, TextAnchor.MiddleCenter);
        CreateButton(pausePanel.transform, "Продолжить", new Vector2(110f, -160f), () => SetPaused(false));
        CreateButton(pausePanel.transform, "Настройки", new Vector2(110f, -270f), ShowSettingsPanel);
        CreateButton(pausePanel.transform, "В главное меню", new Vector2(110f, -380f), ReturnToMainMenu);

        settingsPanel = CreatePanel("Pause Settings", canvas.transform, Vector2.zero, new Vector2(900f, 900f), PanelColor, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f)).gameObject;
        CreateText("Settings Title", "Настройки", settingsPanel.transform, new Vector2(0f, -36f), new Vector2(820f, 70f), 42, TextAnchor.MiddleCenter);
        CreateText("Resolution Label", "Разрешение экрана", settingsPanel.transform, new Vector2(70f, -130f), new Vector2(760f, 42f), 26, TextAnchor.MiddleLeft);
        CreateResolutionButtons();
        CreateText("Volume Label", "Громкость", settingsPanel.transform, new Vector2(70f, -480f), new Vector2(760f, 42f), 26, TextAnchor.MiddleLeft);
        CreateVolumeSlider();
        CreateButton(settingsPanel.transform, "Полный экран", new Vector2(150f, -650f), ToggleFullscreen);
        CreateButton(settingsPanel.transform, "Назад", new Vector2(150f, -760f), ShowPausePanel);

        canvasObject.SetActive(false);
    }

    private void EnsureEventSystem()
    {
        var eventSystem = EventSystem.current;
        if (eventSystem == null)
        {
            var eventSystemObject = new GameObject("Pause Menu Event System", typeof(EventSystem), typeof(InputSystemUIInputModule));
            eventSystem = eventSystemObject.GetComponent<EventSystem>();
        }
        else if (eventSystem.GetComponent<InputSystemUIInputModule>() == null)
        {
            eventSystem.gameObject.AddComponent<InputSystemUIInputModule>();
        }
    }

    private void SetPaused(bool paused)
    {
        if (isPaused == paused)
        {
            return;
        }

        if (paused)
        {
            previousTimeScale = Time.timeScale;
            previousAudioPaused = AudioListener.pause;
            Time.timeScale = 0f;
            AudioListener.pause = true;
            settingsPanel.SetActive(false);
            pausePanel.SetActive(true);
            canvas.gameObject.SetActive(true);
            isPaused = true;
            return;
        }

        Time.timeScale = previousTimeScale;
        AudioListener.pause = previousAudioPaused;
        canvas.gameObject.SetActive(false);
        isPaused = false;
    }

    private void ShowSettingsPanel()
    {
        pausePanel.SetActive(false);
        settingsPanel.SetActive(true);
    }

    private void ShowPausePanel()
    {
        settingsPanel.SetActive(false);
        pausePanel.SetActive(true);
    }

    private void ReturnToMainMenu()
    {
        SetPaused(false);
        SceneManager.LoadScene(MainMenuSceneName);
    }

    private void CreateResolutionButtons()
    {
        selectedResolutionIndex = PlayerPrefs.GetInt("MenuResolutionIndex", 0);
        if (selectedResolutionIndex < 0 || selectedResolutionIndex >= SupportedResolutions.Length)
        {
            selectedResolutionIndex = 0;
        }

        resolutionButtons = new Button[SupportedResolutions.Length];
        for (var index = 0; index < SupportedResolutions.Length; index++)
        {
            var resolution = SupportedResolutions[index];
            var capturedIndex = index;
            var button = CreateButton(
                settingsPanel.transform,
                $"{resolution.x} × {resolution.y}",
                new Vector2(70f, -185f - index * 64f),
                () => ApplyResolution(capturedIndex),
                new Vector2(760f, 56f),
                26);
            resolutionButtons[index] = button;
        }

        UpdateResolutionButtonColors();
    }

    private void ApplyResolution(int resolutionIndex)
    {
        if (resolutionIndex < 0 || resolutionIndex >= SupportedResolutions.Length)
        {
            Debug.LogError($"Unsupported resolution option index: {resolutionIndex}.");
            return;
        }

        selectedResolutionIndex = resolutionIndex;
        var resolution = SupportedResolutions[resolutionIndex];
        var mode = Screen.fullScreenMode == FullScreenMode.Windowed
            ? FullScreenMode.Windowed
            : FullScreenMode.ExclusiveFullScreen;
        Screen.SetResolution(resolution.x, resolution.y, mode);
        PlayerPrefs.SetInt("MenuResolutionIndex", resolutionIndex);
        PlayerPrefs.Save();
        UpdateResolutionButtonColors();
    }

    private void UpdateResolutionButtonColors()
    {
        if (resolutionButtons == null)
        {
            return;
        }

        for (var index = 0; index < resolutionButtons.Length; index++)
        {
            var color = index == selectedResolutionIndex ? HighlightColor : ButtonColor;
            var image = resolutionButtons[index].GetComponent<Image>();
            image.color = color;
            var colors = resolutionButtons[index].colors;
            colors.normalColor = color;
            resolutionButtons[index].colors = colors;
        }
    }

    private void CreateVolumeSlider()
    {
        var sliderObject = new GameObject("Volume Slider", typeof(RectTransform), typeof(Slider), typeof(RectMask2D));
        sliderObject.transform.SetParent(settingsPanel.transform, false);
        SetRect(sliderObject.GetComponent<RectTransform>(), new Vector2(70f, -530f), new Vector2(760f, 40f), new Vector2(0f, 1f), new Vector2(0f, 1f));

        volumeSlider = sliderObject.GetComponent<Slider>();
        volumeSlider.minValue = 0f;
        volumeSlider.maxValue = 1f;
        volumeSlider.direction = Slider.Direction.LeftToRight;
        volumeSlider.value = PlayerPrefs.GetFloat("MenuVolume", AudioListener.volume);

        CreatePanel("Volume Track", sliderObject.transform, new Vector2(20f, 0f), new Vector2(720f, 8f), Color.black, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero).GetComponent<Image>().raycastTarget = true;
        var fillArea = new GameObject("Fill Area", typeof(RectTransform));
        fillArea.transform.SetParent(sliderObject.transform, false);
        SetRect(fillArea.GetComponent<RectTransform>(), new Vector2(20f, 0f), new Vector2(720f, 16f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f));
        var fill = CreatePanel("Fill", fillArea.transform, Vector2.zero, new Vector2(720f, 8f), Color.white, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero);
        volumeSlider.fillRect = fill;

        var handleAreaObject = new GameObject("Handle Slide Area", typeof(RectTransform));
        handleAreaObject.transform.SetParent(sliderObject.transform, false);
        var handleArea = handleAreaObject.GetComponent<RectTransform>();
        handleArea.anchorMin = Vector2.zero;
        handleArea.anchorMax = Vector2.one;
        handleArea.offsetMin = new Vector2(20f, 0f);
        handleArea.offsetMax = new Vector2(-20f, 0f);
        var handle = CreatePanel("Handle", handleArea.transform, Vector2.zero, new Vector2(24f, 32f), Color.white, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero);
        var handleImage = handle.GetComponent<Image>();
        handleImage.raycastTarget = true;
        volumeSlider.handleRect = handle;
        volumeSlider.targetGraphic = handleImage;
        volumeSlider.onValueChanged.AddListener(value =>
        {
            AudioListener.volume = value;
            PlayerPrefs.SetFloat("MenuVolume", value);
            PlayerPrefs.Save();
        });
        AudioListener.volume = volumeSlider.value;
    }

    private void ToggleFullscreen()
    {
        Screen.fullScreen = !Screen.fullScreen;
    }

    private Button CreateButton(
        Transform parent,
        string label,
        Vector2 position,
        UnityEngine.Events.UnityAction onClick,
        Vector2? size = null,
        int fontSize = 30)
    {
        var buttonObject = new GameObject(label, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        buttonObject.transform.SetParent(parent, false);
        SetRect(buttonObject.GetComponent<RectTransform>(), position, size ?? new Vector2(540f, 82f), new Vector2(0f, 1f), new Vector2(0f, 1f));

        var image = buttonObject.GetComponent<Image>();
        image.color = ButtonColor;
        var button = buttonObject.GetComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.ColorTint;
        var colors = button.colors;
        colors.normalColor = ButtonColor;
        colors.highlightedColor = HighlightColor;
        colors.selectedColor = HighlightColor;
        colors.pressedColor = Color.white;
        button.colors = colors;
        button.onClick.AddListener(onClick);

        CreateText(label + " Label", label, buttonObject.transform, new Vector2(28f, -2f), new Vector2((size ?? new Vector2(540f, 82f)).x - 56f, (size ?? new Vector2(540f, 82f)).y), fontSize, TextAnchor.MiddleLeft);
        return button;
    }

    private RectTransform CreatePanel(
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

    private Text CreateText(
        string objectName,
        string value,
        Transform parent,
        Vector2 position,
        Vector2 size,
        int fontSize,
        TextAnchor alignment)
    {
        var textObject = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
        textObject.transform.SetParent(parent, false);
        SetRect(textObject.GetComponent<RectTransform>(), position, size, new Vector2(0f, 1f), new Vector2(0f, 1f));

        var text = textObject.GetComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = fontSize;
        text.fontStyle = FontStyle.Bold;
        text.color = Color.white;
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
        rect.pivot = pivot ?? new Vector2(0f, 1f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }
}

using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
public sealed class PlayerMinerController : MonoBehaviour
{
    private const float PurchasePanelIdleAlpha = 0.2f;

    [Tooltip("Assign up to six MinerProducer components for this camera. Empty slots are filled from miners nearest this player's base.")]
    [SerializeField] private MinerProducer[] miners = new MinerProducer[PlayerDataManager.MaximumMiners];
    [SerializeField, Range(0f, 1f)] private float sellRefundRatio = 0.5f;

    private readonly Text[] incomeTexts = new Text[PlayerDataManager.MaximumMiners];
    private readonly float[] incomeTimers = new float[PlayerDataManager.MaximumMiners];

    private Camera ownerCamera;
    private PlayerCameraBinding cameraBinding;
    private PlayerProfileData profile;
    private Canvas uiCanvas;
    private RectTransform canvasRect;
    private RectTransform purchasePanel;
    private CanvasGroup purchasePanelCanvasGroup;
    private Text purchaseText;
    private Button purchaseButton;
    private RectTransform detailsPanel;
    private Text detailsText;
    private Button upgradeButton;
    private Text upgradeButtonText;
    private Button sellButton;
    private int selectedMinerIndex = -1;

    private void Start()
    {
        ownerCamera = GetComponent<Camera>();
        cameraBinding = GetComponent<PlayerCameraBinding>();
        profile = cameraBinding != null ? cameraBinding.Profile : null;
        if (profile == null || PlayerDataManager.Instance == null)
        {
            DisableAssignedMiners();
            Debug.LogError($"Player miner controller on '{name}' has no player camera binding.", this);
            enabled = false;
            return;
        }

        NormalizeMinerArray();
        FillUnassignedMiners();
        SynchronizeMiners();
        CreateInterface();
        PlayerDataManager.Instance.PlayerProfileChanged += OnPlayerProfileChanged;
        RefreshInterface();
    }

    private void Update()
    {
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame &&
            (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject()))
        {
            SelectMinerAtPointer(Mouse.current.position.ReadValue());
        }

        UpdateWorldAnchoredPanels();
        UpdateIncomePopups();
    }

    private void OnDestroy()
    {
        if (PlayerDataManager.Instance != null)
        {
            PlayerDataManager.Instance.PlayerProfileChanged -= OnPlayerProfileChanged;
        }

        if (uiCanvas != null)
        {
            Destroy(uiCanvas.gameObject);
        }
    }

    public bool CollectIncome(int minerIndex, int amount)
    {
        return profile != null && profile.IsPresent &&
            minerIndex >= 0 && minerIndex < miners.Length &&
            miners[minerIndex] != null && cameraBinding.AddMoney(amount);
    }

    public void ShowIncome(MinerProducer miner, int amount)
    {
        var index = FindMinerIndex(miner);
        if (index < 0 || incomeTexts[index] == null)
        {
            return;
        }

        incomeTexts[index].text = $"+{amount:N0}";
        incomeTimers[index] = 2f;
        incomeTexts[index].color = Color.white;
    }

    private void NormalizeMinerArray()
    {
        if (miners == null)
        {
            miners = new MinerProducer[PlayerDataManager.MaximumMiners];
        }

        if (miners.Length != PlayerDataManager.MaximumMiners)
        {
            var resized = new MinerProducer[PlayerDataManager.MaximumMiners];
            System.Array.Copy(miners, resized, Mathf.Min(miners.Length, resized.Length));
            miners = resized;
        }
    }

    private void SynchronizeMiners()
    {
        for (var index = 0; index < miners.Length; index++)
        {
            if (miners[index] != null)
            {
                miners[index].ConfigureOwner(
                    this,
                    index,
                    profile.IsPresent
                        ? PlayerDataManager.Instance.GetMinerLevel(profile.PlayerNumber, index)
                        : 0);
            }
        }
    }

    private void FillUnassignedMiners()
    {
        if (cameraBinding.BaseSpawnPoint == null)
        {
            Debug.LogWarning($"Player {profile.PlayerNumber + 1} has no base spawn; miner slots could not be auto-assigned.", this);
            return;
        }

        var assignedMiners = new System.Collections.Generic.HashSet<MinerProducer>();
        foreach (var controller in FindObjectsByType<PlayerMinerController>(FindObjectsSortMode.None))
        {
            if (controller.miners == null)
            {
                continue;
            }

            foreach (var assignedMiner in controller.miners)
            {
                if (assignedMiner != null)
                {
                    assignedMiners.Add(assignedMiner);
                }
            }
        }

        var candidates = FindObjectsByType<MinerProducer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (var slot = 0; slot < miners.Length; slot++)
        {
            if (miners[slot] != null)
            {
                continue;
            }

            MinerProducer nearestMiner = null;
            var nearestDistance = float.MaxValue;
            foreach (var candidate in candidates)
            {
                if (candidate == null || assignedMiners.Contains(candidate))
                {
                    continue;
                }

                var distance = (candidate.transform.position - cameraBinding.BaseSpawnPoint.position).sqrMagnitude;
                if (distance < nearestDistance)
                {
                    nearestMiner = candidate;
                    nearestDistance = distance;
                }
            }

            if (nearestMiner == null)
            {
                Debug.LogWarning($"No unassigned MinerProducer remains for player {profile.PlayerNumber + 1}, slot {slot + 1}.", this);
                break;
            }

            miners[slot] = nearestMiner;
            assignedMiners.Add(nearestMiner);
        }
    }

    private void DisableAssignedMiners()
    {
        if (miners == null)
        {
            return;
        }

        foreach (var miner in miners)
        {
            if (miner != null)
            {
                miner.SetLevel(0);
            }
        }
    }

    private void OnPlayerProfileChanged(PlayerProfileData changedProfile)
    {
        if (changedProfile.PlayerNumber != profile.PlayerNumber)
        {
            return;
        }

        SynchronizeMiners();
        RefreshInterface();
    }

    private void CreateInterface()
    {
        if (EventSystem.current == null)
        {
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        }

        var canvasObject = new GameObject(
            $"Player {profile.PlayerNumber + 1} Miner UI",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster));
        uiCanvas = canvasObject.GetComponent<Canvas>();
        uiCanvas.renderMode = RenderMode.ScreenSpaceCamera;
        uiCanvas.worldCamera = ownerCamera;
        uiCanvas.planeDistance = Mathf.Max(ownerCamera.nearClipPlane + 0.1f, 1f);
        uiCanvas.sortingOrder = 20;
        canvasRect = canvasObject.GetComponent<RectTransform>();

        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        CreatePurchasePanel();
        CreateDetailsPanel();
        for (var index = 0; index < incomeTexts.Length; index++)
        {
            incomeTexts[index] = CreateText($"Miner {index + 1} Income", string.Empty, canvasRect, Vector2.zero, new Vector2(160, 42), 26, FontStyle.Bold);
            incomeTexts[index].alignment = TextAnchor.MiddleCenter;
            incomeTexts[index].color = new Color(1f, 0.9f, 0.4f, 0f);
        }
    }

    private void CreatePurchasePanel()
    {
        purchasePanel = CreatePanel("Next Miner Purchase", canvasRect, new Vector2(188, 84), new Vector2(250, 118));
        purchasePanelCanvasGroup = purchasePanel.gameObject.AddComponent<CanvasGroup>();
        purchasePanelCanvasGroup.alpha = PurchasePanelIdleAlpha;
        purchaseText = CreateText("Miner Purchase Text", string.Empty, purchasePanel, new Vector2(0, 20), new Vector2(168, 42), 15, FontStyle.Bold);
        purchaseText.alignment = TextAnchor.MiddleCenter;
        purchaseButton = CreateButton("Buy Miner", "Купить", purchasePanel, new Vector2(0, -23), new Vector2(150, 28), TryPurchaseNextMiner);
        purchaseButton.GetComponentInChildren<Text>().fontSize = 14;
        purchasePanel.gameObject.SetActive(false);
    }

    private void CreateDetailsPanel()
    {
        detailsPanel = CreatePanel("Selected Miner Details", canvasRect, new Vector2(250, 158), new Vector2(285, 230));
        detailsText = CreateText("Miner Details Text", string.Empty, detailsPanel, new Vector2(0, 40), new Vector2(226, 64), 15, FontStyle.Bold);
        upgradeButton = CreateButton("Upgrade Miner", "Улучшить", detailsPanel, new Vector2(0, -13), new Vector2(216, 32), UpgradeSelectedMiner);
        upgradeButtonText = upgradeButton.GetComponentInChildren<Text>();
        sellButton = CreateButton("Sell Miner", "Продать", detailsPanel, new Vector2(0, -51), new Vector2(216, 28), SellSelectedMiner);
        detailsPanel.gameObject.SetActive(false);
    }

    private RectTransform CreatePanel(string objectName, Transform parent, Vector2 size, Vector2 position)
    {
        var panelObject = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        panelObject.transform.SetParent(parent, false);
        var rect = panelObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;
        rect.anchoredPosition = position;

        var image = panelObject.GetComponent<Image>();
        image.color = new Color(0.035f, 0.055f, 0.075f, 0.94f);
        image.raycastTarget = true;
        return rect;
    }

    private Text CreateText(string objectName, string value, Transform parent, Vector2 position, Vector2 size, int fontSize, FontStyle fontStyle)
    {
        var textObject = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
        textObject.transform.SetParent(parent, false);
        var rect = textObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;
        rect.anchoredPosition = position;

        var text = textObject.GetComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = fontSize;
        text.fontStyle = fontStyle;
        text.color = Color.white;
        text.alignment = TextAnchor.MiddleLeft;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        text.text = value;
        return text;
    }

    private Button CreateButton(string objectName, string label, Transform parent, Vector2 position, Vector2 size, UnityEngine.Events.UnityAction action)
    {
        var buttonObject = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        buttonObject.transform.SetParent(parent, false);
        var rect = buttonObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;
        rect.anchoredPosition = position;

        var image = buttonObject.GetComponent<Image>();
        image.color = new Color(0.035f, 0.055f, 0.075f, 0.94f);
        var button = buttonObject.GetComponent<Button>();
        button.targetGraphic = image;
        var colors = button.colors;
        colors.normalColor = image.color;
        colors.highlightedColor = new Color(0.08f, 0.1f, 0.12f, 0.94f);
        colors.pressedColor = new Color(0.02f, 0.035f, 0.05f, 0.94f);
        colors.selectedColor = colors.highlightedColor;
        colors.disabledColor = new Color(0.035f, 0.055f, 0.075f, 0.6f);
        button.colors = colors;
        button.onClick.AddListener(action);
        CreateText(label, label, buttonObject.transform, Vector2.zero, size, 18, FontStyle.Bold).alignment = TextAnchor.MiddleCenter;
        return button;
    }

    private void RefreshInterface()
    {
        if (!profile.IsPresent)
        {
            selectedMinerIndex = -1;
            purchasePanel.gameObject.SetActive(false);
            detailsPanel.gameObject.SetActive(false);
            return;
        }

        var nextIndex = FindNextUnownedMiner();
        if (nextIndex < 0)
        {
            purchasePanel.gameObject.SetActive(false);
        }
        else
        {
            var miner = miners[nextIndex];
            var price = miner.PurchasePrice;
            purchaseText.text = $"Добытчик {nextIndex + 1}\nЦена: {price:N0}";
            purchaseButton.interactable = profile.Money >= price;
            purchasePanel.gameObject.SetActive(true);
        }

        if (!IsValidOwnedMiner(selectedMinerIndex))
        {
            selectedMinerIndex = -1;
            detailsPanel.gameObject.SetActive(false);
            return;
        }

        var selected = miners[selectedMinerIndex];
        detailsText.text = $"{selected.DisplayName}\nУровень: {selected.Level}/{PlayerDataManager.MaximumMinerLevel}\nЗолота в минуту: {selected.IncomePerMinute:N0}";
        upgradeButton.interactable = selected.Level < PlayerDataManager.MaximumMinerLevel && profile.Money >= selected.UpgradePrice;
        upgradeButtonText.text = selected.Level < PlayerDataManager.MaximumMinerLevel
            ? $"Улучшить — {selected.UpgradePrice:N0}"
            : "Максимальный уровень";
        detailsPanel.gameObject.SetActive(true);
    }

    private void UpdateWorldAnchoredPanels()
    {
        var nextIndex = FindNextUnownedMiner();
        if (nextIndex >= 0)
        {
            PositionPanel(purchasePanel, miners[nextIndex].transform.position + Vector3.up * 2f, Vector2.up * 90f);
        }

        UpdatePurchasePanelTransparency();

        if (IsValidOwnedMiner(selectedMinerIndex))
        {
            var bounds = GetMinerBounds(miners[selectedMinerIndex]);
            PositionPanel(detailsPanel, bounds.center, new Vector2(190f, 0f));
        }
    }

    private void PositionPanel(RectTransform panel, Vector3 worldPosition, Vector2 screenOffset)
    {
        if (panel == null)
        {
            return;
        }

        var screenPosition = ownerCamera.WorldToScreenPoint(worldPosition);
        if (screenPosition.z <= 0f)
        {
            panel.gameObject.SetActive(false);
            return;
        }

        panel.gameObject.SetActive(true);
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                canvasRect,
                (Vector2)screenPosition + screenOffset,
                ownerCamera,
                out var localPosition))
        {
            return;
        }

        var halfSize = panel.rect.size * 0.5f;
        localPosition.x = Mathf.Clamp(localPosition.x, -canvasRect.rect.width * 0.5f + halfSize.x, canvasRect.rect.width * 0.5f - halfSize.x);
        localPosition.y = Mathf.Clamp(localPosition.y, -canvasRect.rect.height * 0.5f + halfSize.y, canvasRect.rect.height * 0.5f - halfSize.y);
        panel.anchoredPosition = localPosition;
    }

    private void UpdatePurchasePanelTransparency()
    {
        if (purchasePanelCanvasGroup == null || !purchasePanel.gameObject.activeInHierarchy)
        {
            return;
        }

        var isHovered = Mouse.current != null &&
            RectTransformUtility.RectangleContainsScreenPoint(
                purchasePanel,
                Mouse.current.position.ReadValue(),
                ownerCamera);
        purchasePanelCanvasGroup.alpha = isHovered ? 1f : PurchasePanelIdleAlpha;
    }

    private void UpdateIncomePopups()
    {
        for (var index = 0; index < incomeTexts.Length; index++)
        {
            if (incomeTimers[index] <= 0f || miners[index] == null)
            {
                continue;
            }

            incomeTimers[index] -= Time.deltaTime;
            var text = incomeTexts[index];
            var screenPosition = ownerCamera.WorldToScreenPoint(GetMinerBounds(miners[index]).max + Vector3.up * 0.4f);
            if (screenPosition.z > 0f && RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPosition, ownerCamera, out var localPosition))
            {
                ((RectTransform)text.transform).anchoredPosition = localPosition;
                var color = text.color;
                color.a = Mathf.Clamp01(incomeTimers[index]);
                text.color = color;
            }
            else
            {
                var color = text.color;
                color.a = 0f;
                text.color = color;
            }
        }
    }

    private void SelectMinerAtPointer(Vector2 screenPosition)
    {
        if (!ownerCamera.pixelRect.Contains(screenPosition))
        {
            return;
        }

        var ray = ownerCamera.ScreenPointToRay(screenPosition);
        var closestDistance = float.PositiveInfinity;
        var closestIndex = -1;
        for (var index = 0; index < miners.Length; index++)
        {
            if (!IsValidOwnedMiner(index))
            {
                continue;
            }

            foreach (var renderer in miners[index].GetComponentsInChildren<Renderer>())
            {
                if (renderer.bounds.IntersectRay(ray, out var distance) && distance < closestDistance)
                {
                    closestDistance = distance;
                    closestIndex = index;
                }
            }
        }

        selectedMinerIndex = closestIndex;
        RefreshInterface();
    }

    private void TryPurchaseNextMiner()
    {
        var index = FindNextUnownedMiner();
        if (index < 0)
        {
            return;
        }

        var miner = miners[index];
        if (PlayerDataManager.Instance.TryUpdateMiner(profile.PlayerNumber, index, -miner.PurchasePrice, 1))
        {
            selectedMinerIndex = index;
            RefreshInterface();
        }
    }

    private void UpgradeSelectedMiner()
    {
        if (!IsValidOwnedMiner(selectedMinerIndex))
        {
            return;
        }

        var miner = miners[selectedMinerIndex];
        if (miner.Level >= PlayerDataManager.MaximumMinerLevel)
        {
            return;
        }

        PlayerDataManager.Instance.TryUpdateMiner(
            profile.PlayerNumber,
            selectedMinerIndex,
            -miner.UpgradePrice,
            miner.Level + 1);
    }

    private void SellSelectedMiner()
    {
        if (!IsValidOwnedMiner(selectedMinerIndex))
        {
            return;
        }

        var miner = miners[selectedMinerIndex];
        var totalPaid = miner.PurchasePrice + miner.UpgradePrice * (miner.Level - 1);
        var refund = Mathf.RoundToInt(totalPaid * sellRefundRatio);
        if (PlayerDataManager.Instance.TryUpdateMiner(profile.PlayerNumber, selectedMinerIndex, refund, 0))
        {
            selectedMinerIndex = -1;
            RefreshInterface();
        }
    }

    private int FindNextUnownedMiner()
    {
        for (var index = 0; index < miners.Length; index++)
        {
            if (miners[index] != null && PlayerDataManager.Instance.GetMinerLevel(profile.PlayerNumber, index) == 0)
            {
                return index;
            }
        }

        return -1;
    }

    private bool IsValidOwnedMiner(int index)
    {
        return index >= 0 && index < miners.Length && miners[index] != null &&
            PlayerDataManager.Instance.GetMinerLevel(profile.PlayerNumber, index) > 0;
    }

    private int FindMinerIndex(MinerProducer miner)
    {
        for (var index = 0; index < miners.Length; index++)
        {
            if (miners[index] == miner)
            {
                return index;
            }
        }

        return -1;
    }

    private static Bounds GetMinerBounds(MinerProducer miner)
    {
        var renderers = miner.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
        {
            return new Bounds(miner.transform.position, Vector3.one);
        }

        var bounds = renderers[0].bounds;
        for (var index = 1; index < renderers.Length; index++)
        {
            bounds.Encapsulate(renderers[index].bounds);
        }

        return bounds;
    }
}

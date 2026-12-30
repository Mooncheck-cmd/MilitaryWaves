using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public sealed class ExpandableSlotsUI : MonoBehaviour
{
    private const int SlotCount = 3;
    private const int ExtraCellCount = 4;
    private const float SlotLeft = 18f;
    private const float SlotSize = 72f;
    private const float SlotGap = 6f;
    private const float ToggleWidth = 39f;
    private static readonly string[] SlotIconResources = { "infantry", "tank", "artillery" };
    private static readonly Color InactiveCellBackground = new Color(0f, 0f, 0f, 0.6f);
    private static readonly Color ActiveCellBackground = new Color(0f, 0f, 0f, 0.2f);

    private SlotVisual[] slots;
    private int openSlotIndex = -1;
    private Transform canvasTransform;
    private Camera uiCamera;

    private sealed class SlotVisual
    {
        public RectTransform MainCell;
        public Image MainIcon;
        public Image MainOverlay;
        public Outline MainOutline;
        public RectTransform Toggle;
        public Text ToggleLabel;
        public RectTransform[] ExtraCells;
    }

    private void Awake()
    {
        uiCamera = GetComponent<Camera>();
        CreateCanvas(uiCamera);
        slots = new SlotVisual[SlotCount];

        for (var index = 0; index < SlotCount; index++)
        {
            var yPosition = (SlotCount - 1) * 46.5f - index * 93f;
            slots[index] = CreateSlot(index, yPosition);
        }

        RefreshSlots();
    }

    private void Update()
    {
        if (!TryGetPointerDown(out var pointerPosition))
        {
            return;
        }

        var clickedSlotIndex = FindClickedSlotControl(pointerPosition);
        if (clickedSlotIndex >= 0)
        {
            SetOpenSlot(openSlotIndex == clickedSlotIndex ? -1 : clickedSlotIndex);
            return;
        }

        if (openSlotIndex >= 0 && IsInsideOpenCells(pointerPosition))
        {
            return;
        }

        SetOpenSlot(-1);
    }

    public RectTransform GetCell(int slotIndex, int cellIndex)
    {
        if (slots == null)
        {
            throw new InvalidOperationException("Slot cells are not initialized until the scene starts.");
        }

        if (slotIndex < 0 || slotIndex >= slots.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(slotIndex));
        }

        if (cellIndex < 0 || cellIndex >= slots[slotIndex].ExtraCells.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(cellIndex));
        }

        return slots[slotIndex].ExtraCells[cellIndex];
    }

    private void CreateCanvas(Camera targetCamera)
    {
        var canvasObject = new GameObject(
            "Expandable Slots Canvas",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster));

        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = targetCamera == null ? RenderMode.ScreenSpaceOverlay : RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = targetCamera;
        canvas.planeDistance = 1f;
        canvas.sortingOrder = 5;

        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        canvasTransform = canvasObject.transform;
    }

    private SlotVisual CreateSlot(int slotIndex, float yPosition)
    {
        var visual = new SlotVisual
        {
            MainCell = CreateCell(
                $"Slot {slotIndex + 1}",
                canvasTransform,
                SlotLeft,
                yPosition,
                SlotSize,
                SlotSize,
                out var outline),
            MainOutline = outline,
            ExtraCells = new RectTransform[ExtraCellCount]
        };
        visual.MainCell.GetComponent<Image>().color = Color.clear;
        visual.MainIcon = CreateIcon($"Slot {slotIndex + 1} Icon", SlotIconResources[slotIndex], visual.MainCell);
        if (visual.MainIcon != null)
        {
            var iconRect = visual.MainIcon.rectTransform;
            iconRect.anchorMin = new Vector2(0.5f, 0.5f);
            iconRect.anchorMax = new Vector2(0.5f, 0.5f);
            iconRect.pivot = new Vector2(0.5f, 0.5f);
            iconRect.anchoredPosition = Vector2.zero;
            iconRect.sizeDelta = new Vector2(SlotSize - 8f, SlotSize - 8f);
        }
        visual.MainOverlay = CreateOverlay($"Slot {slotIndex + 1} Overlay", visual.MainCell);

        visual.Toggle = CreateCell(
            $"Slot {slotIndex + 1} Toggle",
            canvasTransform,
            SlotLeft + SlotSize + SlotGap,
            yPosition,
            ToggleWidth,
            SlotSize,
            out _);
        visual.ToggleLabel = CreateText(
            $"Slot {slotIndex + 1} Arrow",
            ">",
            visual.Toggle,
            new Vector2(0, 0),
            new Vector2(ToggleWidth, SlotSize));

        for (var cellIndex = 0; cellIndex < ExtraCellCount; cellIndex++)
        {
            var cellLeft = SlotLeft + SlotSize + SlotGap + cellIndex * (SlotSize + SlotGap);
            visual.ExtraCells[cellIndex] = CreateCell(
                $"Slot {slotIndex + 1} Cell {cellIndex + 1}",
                canvasTransform,
                cellLeft,
                yPosition,
                SlotSize,
                SlotSize,
                out _);
            visual.ExtraCells[cellIndex].gameObject.SetActive(false);
        }

        return visual;
    }

    private static Image CreateOverlay(string objectName, Transform parent)
    {
        var overlayObject = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image));
        overlayObject.transform.SetParent(parent, false);

        var rect = overlayObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(SlotSize - 8f, SlotSize - 8f);

        var image = overlayObject.GetComponent<Image>();
        image.color = InactiveCellBackground;
        image.raycastTarget = false;
        return image;
    }

    private Image CreateIcon(string objectName, string resourceName, Transform parent)
    {
        var texture = Resources.Load<Texture2D>($"Icons/{resourceName}");
        if (texture == null)
        {
            Debug.LogError($"Missing slot icon: Assets/Resources/Icons/{resourceName}.png", this);
            return null;
        }

        var iconObject = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image));
        iconObject.transform.SetParent(parent, false);

        var image = iconObject.GetComponent<Image>();
        image.sprite = Sprite.Create(
            texture,
            new Rect(0, 0, texture.width, texture.height),
            new Vector2(0.5f, 0.5f));
        image.preserveAspect = true;
        image.raycastTarget = false;
        return image;
    }

    private static RectTransform CreateCell(
        string objectName,
        Transform parent,
        float xPosition,
        float yPosition,
        float width,
        float height,
        out Outline outline)
    {
        var cellObject = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image),
            typeof(Outline));
        cellObject.transform.SetParent(parent, false);

        var rect = cellObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0, 0.5f);
        rect.anchorMax = new Vector2(0, 0.5f);
        rect.pivot = new Vector2(0, 0.5f);
        rect.anchoredPosition = new Vector2(xPosition, yPosition);
        rect.sizeDelta = new Vector2(width, height);

        var image = cellObject.GetComponent<Image>();
        image.color = new Color(0.055f, 0.075f, 0.1f, 0.96f);
        image.raycastTarget = false;

        outline = cellObject.GetComponent<Outline>();
        outline.effectColor = new Color(0.78f, 0.82f, 0.88f, 1f);
        outline.effectDistance = new Vector2(3, -3);
        outline.useGraphicAlpha = false;

        return rect;
    }

    private static Text CreateText(string objectName, string initialText, RectTransform parent, Vector2 position, Vector2 size)
    {
        var textObject = new GameObject(
            objectName,
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Text));
        textObject.transform.SetParent(parent, false);

        var rect = textObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;

        var text = textObject.GetComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = 39;
        text.fontStyle = FontStyle.Bold;
        text.color = new Color(0.95f, 0.72f, 0.25f, 1f);
        text.alignment = TextAnchor.MiddleCenter;
        text.raycastTarget = false;
        text.text = initialText;
        return text;
    }

    private void SetOpenSlot(int slotIndex)
    {
        openSlotIndex = slotIndex;
        RefreshSlots();
    }

    private void RefreshSlots()
    {
        for (var slotIndex = 0; slotIndex < slots.Length; slotIndex++)
        {
            var isOpen = slotIndex == openSlotIndex;
            var visual = slots[slotIndex];
            visual.MainOverlay.color = isOpen ? ActiveCellBackground : InactiveCellBackground;
            visual.MainOutline.effectColor = isOpen
                ? new Color(0.95f, 0.72f, 0.25f, 1f)
                : new Color(0.78f, 0.82f, 0.88f, 1f);
            visual.Toggle.anchoredPosition = new Vector2(
                isOpen
                    ? SlotLeft + SlotSize + SlotGap + ExtraCellCount * (SlotSize + SlotGap)
                    : SlotLeft + SlotSize + SlotGap,
                visual.MainCell.anchoredPosition.y);
            visual.ToggleLabel.text = isOpen ? "<" : ">";

            foreach (var cell in visual.ExtraCells)
            {
                cell.gameObject.SetActive(isOpen);
            }
        }
    }

    private int FindClickedSlotControl(Vector2 pointerPosition)
    {
        for (var slotIndex = 0; slotIndex < slots.Length; slotIndex++)
        {
            var visual = slots[slotIndex];
            if (ContainsPointer(visual.MainCell, pointerPosition) || ContainsPointer(visual.Toggle, pointerPosition))
            {
                return slotIndex;
            }
        }

        return -1;
    }

    private bool IsInsideOpenCells(Vector2 pointerPosition)
    {
        foreach (var cell in slots[openSlotIndex].ExtraCells)
        {
            if (ContainsPointer(cell, pointerPosition))
            {
                return true;
            }
        }

        return false;
    }

    private bool ContainsPointer(RectTransform rect, Vector2 pointerPosition)
    {
        return RectTransformUtility.RectangleContainsScreenPoint(rect, pointerPosition, uiCamera);
    }

    private static bool TryGetPointerDown(out Vector2 pointerPosition)
    {
        if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame)
        {
            pointerPosition = Touchscreen.current.primaryTouch.position.ReadValue();
            return true;
        }

        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
        {
            pointerPosition = Mouse.current.position.ReadValue();
            return true;
        }

        pointerPosition = default;
        return false;
    }
}

using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Runtime record of a customizable mobile HUD control (position & scale).
/// </summary>
public class MobileHudElement
{
    public string Id;
    public string DisplayName;
    public RectTransform Rect;
    public Vector2 DefaultAnchoredPos;
    public float DefaultScale = 1f;
    internal Vector2 EditStartPos;
    internal float EditStartScale = 1f;
}

/// <summary>
/// Persists customized mobile HUD button positions and sizes in PlayerPrefs.
/// </summary>
public static class MobileHudLayoutStore
{
    private const string LayoutKey = "Mobile_HudLayout_v1";
    public const float MinScale = 0.60f;
    public const float MaxScale = 1.80f;

    [Serializable]
    private class Entry
    {
        public string id;
        public float x;
        public float y;
        public float scale = 1f;
    }

    [Serializable]
    private class Wrapper
    {
        public List<Entry> entries = new List<Entry>();
    }

    public static void ApplySavedLayout(RectTransform rootRect, IReadOnlyList<MobileHudElement> elements)
    {
        if (elements == null || elements.Count == 0) return;

        string json = PlayerPrefs.GetString(LayoutKey, string.Empty);
        if (string.IsNullOrEmpty(json))
        {
            ResetToDefaults(elements);
            return;
        }

        Wrapper wrapper;
        try
        {
            wrapper = JsonUtility.FromJson<Wrapper>(json);
        }
        catch
        {
            ResetToDefaults(elements);
            return;
        }

        if (wrapper == null || wrapper.entries == null)
        {
            ResetToDefaults(elements);
            return;
        }

        for (int i = 0; i < elements.Count; i++)
        {
            MobileHudElement el = elements[i];
            if (el?.Rect == null) continue;

            Entry match = null;
            for (int j = 0; j < wrapper.entries.Count; j++)
            {
                if (wrapper.entries[j] != null && wrapper.entries[j].id == el.Id)
                {
                    match = wrapper.entries[j];
                    break;
                }
            }

            if (match != null)
            {
                float s = Mathf.Clamp(match.scale, MinScale, MaxScale);
                el.Rect.localScale = new Vector3(s, s, 1f);
                el.Rect.anchoredPosition = ClampAnchoredPosition(rootRect, el.Rect, new Vector2(match.x, match.y));
            }
            else
            {
                el.Rect.localScale = new Vector3(el.DefaultScale, el.DefaultScale, 1f);
                el.Rect.anchoredPosition = el.DefaultAnchoredPos;
            }
        }
    }

    public static void SaveLayout(IReadOnlyList<MobileHudElement> elements)
    {
        if (elements == null) return;
        Wrapper wrapper = new Wrapper();
        for (int i = 0; i < elements.Count; i++)
        {
            MobileHudElement el = elements[i];
            if (el?.Rect == null) continue;
            wrapper.entries.Add(new Entry
            {
                id = el.Id,
                x = el.Rect.anchoredPosition.x,
                y = el.Rect.anchoredPosition.y,
                scale = Mathf.Clamp(el.Rect.localScale.x, MinScale, MaxScale)
            });
        }
        PlayerPrefs.SetString(LayoutKey, JsonUtility.ToJson(wrapper));
        PlayerPrefs.Save();
    }

    public static void ClearSavedLayout(IReadOnlyList<MobileHudElement> elements)
    {
        PlayerPrefs.DeleteKey(LayoutKey);
        PlayerPrefs.Save();
        ResetToDefaults(elements);
    }

    public static void ResetToDefaults(IReadOnlyList<MobileHudElement> elements)
    {
        if (elements == null) return;
        for (int i = 0; i < elements.Count; i++)
        {
            MobileHudElement el = elements[i];
            if (el?.Rect == null) continue;
            el.Rect.localScale = new Vector3(el.DefaultScale, el.DefaultScale, 1f);
            el.Rect.anchoredPosition = el.DefaultAnchoredPos;
        }
    }

    public static Vector2 ClampAnchoredPosition(RectTransform rootRect, RectTransform targetRect, Vector2 desiredPos)
    {
        if (rootRect == null || targetRect == null) return desiredPos;

        Rect r = rootRect.rect;
        if (r.width <= 1f || r.height <= 1f) return desiredPos;

        Vector2 anchor = (targetRect.anchorMin + targetRect.anchorMax) * 0.5f;
        Vector2 anchorInRoot = new Vector2(
            Mathf.Lerp(r.xMin, r.xMax, anchor.x),
            Mathf.Lerp(r.yMin, r.yMax, anchor.y));

        Vector2 scaledSize = new Vector2(
            targetRect.rect.width * Mathf.Abs(targetRect.localScale.x),
            targetRect.rect.height * Mathf.Abs(targetRect.localScale.y));

        const float pad = 8f;
        float leftOffset = -targetRect.pivot.x * scaledSize.x;
        float rightOffset = (1f - targetRect.pivot.x) * scaledSize.x;
        float bottomOffset = -targetRect.pivot.y * scaledSize.y;
        float topOffset = (1f - targetRect.pivot.y) * scaledSize.y;

        float minPivotX = r.xMin + pad - leftOffset;
        float maxPivotX = r.xMax - pad - rightOffset;
        float minPivotY = r.yMin + pad - bottomOffset;
        float maxPivotY = r.yMax - pad - topOffset;

        Vector2 pivotInRoot = anchorInRoot + desiredPos;
        pivotInRoot.x = minPivotX <= maxPivotX ? Mathf.Clamp(pivotInRoot.x, minPivotX, maxPivotX) : (r.xMin + r.xMax) * 0.5f;
        pivotInRoot.y = minPivotY <= maxPivotY ? Mathf.Clamp(pivotInRoot.y, minPivotY, maxPivotY) : (r.yMin + r.yMax) * 0.5f;

        return pivotInRoot - anchorInRoot;
    }
}

/// <summary>
/// Interactive drag-and-resize overlay for MobileHUDUI controls.
/// Allows tapping any mobile button/stick/slider to select and resize it, or dragging to reposition it.
/// </summary>
public class MobileHudCustomizer : MonoBehaviour
{
    private RectTransform _rootRect;
    private IReadOnlyList<MobileHudElement> _elements;
    private Action _onClosed;

    private readonly List<MobileHudDragHandle> _handles = new List<MobileHudDragHandle>();
    private MobileHudElement _selected;
    private bool _dockedBottom;

    private RectTransform _toolbarRect;
    private TMP_Text _selectedLabel;
    private UnityEngine.UI.Slider _sizeSlider;
    private TMP_Text _sizeValLabel;
    private TMP_Text _dockBtnLabel;

    private static Sprite _solidSprite;

    public bool IsEditing { get; private set; }

    public void BeginEdit(RectTransform rootRect, IReadOnlyList<MobileHudElement> elements, Action onClosed)
    {
        if (rootRect == null || elements == null || elements.Count == 0)
        {
            onClosed?.Invoke();
            return;
        }

        _rootRect = rootRect;
        _elements = elements;
        _onClosed = onClosed;
        IsEditing = true;

        // Snapshot current positions & scales for Cancel
        for (int i = 0; i < _elements.Count; i++)
        {
            MobileHudElement el = _elements[i];
            if (el?.Rect == null) continue;
            el.EditStartPos = el.Rect.anchoredPosition;
            el.EditStartScale = el.Rect.localScale.x;
        }

        CreateDragHandles();
        EnsureToolbar();
        _toolbarRect.gameObject.SetActive(true);
        _toolbarRect.SetAsLastSibling();

        SelectElement(_elements[0]);
    }

    public void CancelAndClose()
    {
        if (!IsEditing) return;

        if (_elements != null)
        {
            for (int i = 0; i < _elements.Count; i++)
            {
                MobileHudElement el = _elements[i];
                if (el?.Rect == null) continue;
                el.Rect.anchoredPosition = el.EditStartPos;
                el.Rect.localScale = new Vector3(el.EditStartScale, el.EditStartScale, 1f);
            }
        }

        FinishClose();
    }

    public void SaveAndClose()
    {
        if (!IsEditing) return;
        MobileHudLayoutStore.SaveLayout(_elements);
        FinishClose();
    }

    private void FinishClose()
    {
        IsEditing = false;
        ClearDragHandles();
        if (_toolbarRect != null)
        {
            _toolbarRect.gameObject.SetActive(false);
        }
        Action cb = _onClosed;
        _onClosed = null;
        cb?.Invoke();
    }

    private void CreateDragHandles()
    {
        ClearDragHandles();
        for (int i = 0; i < _elements.Count; i++)
        {
            MobileHudElement el = _elements[i];
            if (el?.Rect == null) continue;

            GameObject handleGo = new GameObject("HudEditHandle", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(MobileHudDragHandle));
            handleGo.transform.SetParent(el.Rect, false);
            RectTransform hRect = handleGo.GetComponent<RectTransform>();
            hRect.anchorMin = Vector2.zero;
            hRect.anchorMax = Vector2.one;
            hRect.offsetMin = new Vector2(-4f, -4f);
            hRect.offsetMax = new Vector2(4f, 4f);
            hRect.SetAsLastSibling();

            UnityEngine.UI.Image fill = handleGo.GetComponent<UnityEngine.UI.Image>();
            fill.sprite = GetSolidSprite();
            fill.color = new Color(0.25f, 0.85f, 1f, 0.14f);
            fill.raycastTarget = true;

            MobileHudDragHandle dragHandle = handleGo.GetComponent<MobileHudDragHandle>();
            dragHandle.Initialize(this, _rootRect, el, fill);
            _handles.Add(dragHandle);
        }
    }

    private void ClearDragHandles()
    {
        for (int i = 0; i < _handles.Count; i++)
        {
            if (_handles[i] != null)
            {
                Destroy(_handles[i].gameObject);
            }
        }
        _handles.Clear();
    }

    internal void SelectElement(MobileHudElement element)
    {
        _selected = element;

        for (int i = 0; i < _handles.Count; i++)
        {
            if (_handles[i] != null)
            {
                _handles[i].SetSelected(_handles[i].Element == element);
            }
        }

        if (_selectedLabel != null)
        {
            _selectedLabel.text = element != null ? element.DisplayName : "NONE";
        }

        if (_sizeSlider != null && element?.Rect != null)
        {
            float scale = Mathf.Clamp(element.Rect.localScale.x, MobileHudLayoutStore.MinScale, MobileHudLayoutStore.MaxScale);
            _sizeSlider.SetValueWithoutNotify(Mathf.InverseLerp(MobileHudLayoutStore.MinScale, MobileHudLayoutStore.MaxScale, scale));
            UpdateSizeLabel(scale);
        }
    }

    private void OnSizeSliderChanged(float normalized)
    {
        if (_selected?.Rect == null) return;
        float scale = Mathf.Lerp(MobileHudLayoutStore.MinScale, MobileHudLayoutStore.MaxScale, normalized);
        _selected.Rect.localScale = new Vector3(scale, scale, 1f);
        _selected.Rect.anchoredPosition = MobileHudLayoutStore.ClampAnchoredPosition(_rootRect, _selected.Rect, _selected.Rect.anchoredPosition);
        UpdateSizeLabel(scale);
    }

    private void UpdateSizeLabel(float scale)
    {
        if (_sizeValLabel != null)
        {
            _sizeValLabel.text = $"{Mathf.RoundToInt(scale * 100f)}%";
        }
    }

    private void ResetSelected()
    {
        if (_selected?.Rect == null) return;
        _selected.Rect.localScale = new Vector3(_selected.DefaultScale, _selected.DefaultScale, 1f);
        _selected.Rect.anchoredPosition = _selected.DefaultAnchoredPos;
        SelectElement(_selected);
    }

    private void ResetAll()
    {
        MobileHudLayoutStore.ResetToDefaults(_elements);
        if (_selected != null) SelectElement(_selected);
    }

    private void ToggleDockPosition()
    {
        _dockedBottom = !_dockedBottom;
        ApplyToolbarDock();
    }

    private void ApplyToolbarDock()
    {
        if (_toolbarRect == null) return;
        if (_dockedBottom)
        {
            _toolbarRect.anchorMin = new Vector2(0.5f, 0f);
            _toolbarRect.anchorMax = new Vector2(0.5f, 0f);
            _toolbarRect.pivot = new Vector2(0.5f, 0f);
            _toolbarRect.anchoredPosition = new Vector2(0f, 16f);
        }
        else
        {
            _toolbarRect.anchorMin = new Vector2(0.5f, 1f);
            _toolbarRect.anchorMax = new Vector2(0.5f, 1f);
            _toolbarRect.pivot = new Vector2(0.5f, 1f);
            _toolbarRect.anchoredPosition = new Vector2(0f, -16f);
        }

        if (_dockBtnLabel != null)
        {
            _dockBtnLabel.text = _dockedBottom ? "MOVE TOP" : "MOVE BOT";
        }
    }

    private void EnsureToolbar()
    {
        if (_toolbarRect != null) return;

        GameObject barGo = new GameObject("HudCustomizerToolbar", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        barGo.transform.SetParent(_rootRect, false);
        _toolbarRect = barGo.GetComponent<RectTransform>();
        _toolbarRect.sizeDelta = new Vector2(680f, 122f);
        UnityEngine.UI.Image barBg = barGo.GetComponent<UnityEngine.UI.Image>();
        barBg.sprite = GetSolidSprite();
        barBg.color = new Color(0.04f, 0.08f, 0.14f, 0.94f);
        barBg.raycastTarget = true;

        ApplyToolbarDock();

        // Top row: Title + Selected name + Move Dock button
        TMP_Text title = CreateText(_toolbarRect, "Title", "EDIT ANDROID HUD", 17f, FontStyles.Bold,
            new Vector2(0f, 1f), new Vector2(18f, -22f), new Vector2(200f, 28f),
            TextAlignmentOptions.MidlineLeft, new Color(0.45f, 0.92f, 1f, 1f));
        title.rectTransform.pivot = new Vector2(0f, 0.5f);

        _selectedLabel = CreateText(_toolbarRect, "SelectedName", "FIRE BUTTON", 16f, FontStyles.Bold,
            new Vector2(0.5f, 1f), new Vector2(10f, -22f), new Vector2(240f, 28f),
            TextAlignmentOptions.Center, new Color(1f, 0.86f, 0.3f, 1f));

        CreateBarButton(_toolbarRect, "DockToggleBtn", "MOVE BOT", new Vector2(1f, 1f), new Vector2(-68f, -24f), new Vector2(108f, 30f),
            new Color(0.16f, 0.24f, 0.36f, 0.96f), ToggleDockPosition, out _dockBtnLabel);

        // Middle row: Size slider
        TMP_Text sizeTitle = CreateText(_toolbarRect, "SizeLbl", "SIZE", 14f, FontStyles.Bold,
            new Vector2(0f, 0.5f), new Vector2(18f, 4f), new Vector2(54f, 26f),
            TextAlignmentOptions.MidlineLeft, Color.white);
        sizeTitle.rectTransform.pivot = new Vector2(0f, 0.5f);

        BuildSizeSlider(_toolbarRect);

        _sizeValLabel = CreateText(_toolbarRect, "SizeVal", "100%", 14f, FontStyles.Bold,
            new Vector2(0f, 0.5f), new Vector2(360f, 4f), new Vector2(64f, 26f),
            TextAlignmentOptions.MidlineLeft, new Color(0.55f, 0.92f, 1f, 1f));
        _sizeValLabel.rectTransform.pivot = new Vector2(0f, 0.5f);

        TMP_Text hint = CreateText(_toolbarRect, "Hint", "DRAG ANY CONTROL TO MOVE", 12f, FontStyles.Normal,
            new Vector2(1f, 0.5f), new Vector2(-18f, 4f), new Vector2(230f, 24f),
            TextAlignmentOptions.MidlineRight, new Color(0.76f, 0.86f, 0.96f, 0.85f));
        hint.rectTransform.pivot = new Vector2(1f, 0.5f);

        // Bottom row: Reset Selected, Reset All, Cancel, Save
        CreateBarButton(_toolbarRect, "ResetSelBtn", "RESET ITEM", new Vector2(0f, 0f), new Vector2(82f, 26f), new Vector2(128f, 34f),
            new Color(0.20f, 0.26f, 0.36f, 0.96f), ResetSelected, out _);

        CreateBarButton(_toolbarRect, "ResetAllBtn", "RESET ALL", new Vector2(0f, 0f), new Vector2(222f, 26f), new Vector2(128f, 34f),
            new Color(0.34f, 0.16f, 0.18f, 0.96f), ResetAll, out _);

        CreateBarButton(_toolbarRect, "CancelBtn", "CANCEL", new Vector2(1f, 0f), new Vector2(-206f, 26f), new Vector2(122f, 34f),
            new Color(0.22f, 0.26f, 0.34f, 0.96f), CancelAndClose, out _);

        CreateBarButton(_toolbarRect, "SaveBtn", "SAVE", new Vector2(1f, 0f), new Vector2(-74f, 26f), new Vector2(122f, 34f),
            new Color(0.12f, 0.58f, 0.84f, 0.98f), SaveAndClose, out _);

        barGo.SetActive(false);
    }

    private void BuildSizeSlider(RectTransform parent)
    {
        GameObject sliderGo = new GameObject("SizeSlider", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Slider));
        sliderGo.transform.SetParent(parent, false);
        RectTransform sRect = sliderGo.GetComponent<RectTransform>();
        sRect.anchorMin = new Vector2(0f, 0.5f);
        sRect.anchorMax = new Vector2(0f, 0.5f);
        sRect.pivot = new Vector2(0f, 0.5f);
        sRect.anchoredPosition = new Vector2(74f, 4f);
        sRect.sizeDelta = new Vector2(272f, 32f);

        UnityEngine.UI.Image hitImg = sliderGo.GetComponent<UnityEngine.UI.Image>();
        hitImg.sprite = GetSolidSprite();
        hitImg.color = new Color(1f, 1f, 1f, 0f);
        hitImg.raycastTarget = true;

        GameObject bgGo = new GameObject("Bg", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        bgGo.transform.SetParent(sRect, false);
        RectTransform bgRect = bgGo.GetComponent<RectTransform>();
        bgRect.anchorMin = new Vector2(0f, 0.5f);
        bgRect.anchorMax = new Vector2(1f, 0.5f);
        bgRect.offsetMin = new Vector2(0f, -5f);
        bgRect.offsetMax = new Vector2(0f, 5f);
        UnityEngine.UI.Image bgImg = bgGo.GetComponent<UnityEngine.UI.Image>();
        bgImg.sprite = GetSolidSprite();
        bgImg.color = new Color(0.16f, 0.24f, 0.34f, 1f);
        bgImg.raycastTarget = false;

        GameObject fillGo = new GameObject("Fill", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        fillGo.transform.SetParent(bgRect, false);
        RectTransform fillRect = fillGo.GetComponent<RectTransform>();
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.offsetMin = Vector2.zero;
        fillRect.offsetMax = Vector2.zero;
        UnityEngine.UI.Image fillImg = fillGo.GetComponent<UnityEngine.UI.Image>();
        fillImg.sprite = GetSolidSprite();
        fillImg.color = new Color(0.28f, 0.85f, 1f, 1f);
        fillImg.raycastTarget = false;

        GameObject handleArea = new GameObject("HandleSlideArea", typeof(RectTransform));
        handleArea.transform.SetParent(sRect, false);
        RectTransform haRect = handleArea.GetComponent<RectTransform>();
        haRect.anchorMin = Vector2.zero;
        haRect.anchorMax = Vector2.one;
        haRect.offsetMin = new Vector2(10f, 5f);
        haRect.offsetMax = new Vector2(-10f, -5f);

        GameObject handleGo = new GameObject("Handle", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        handleGo.transform.SetParent(haRect, false);
        RectTransform hRect = handleGo.GetComponent<RectTransform>();
        hRect.sizeDelta = new Vector2(16f, 0f);
        UnityEngine.UI.Image hImg = handleGo.GetComponent<UnityEngine.UI.Image>();
        hImg.sprite = GetSolidSprite();
        hImg.color = Color.white;
        hImg.raycastTarget = true;

        _sizeSlider = sliderGo.GetComponent<UnityEngine.UI.Slider>();
        _sizeSlider.minValue = 0f;
        _sizeSlider.maxValue = 1f;
        _sizeSlider.fillRect = fillRect;
        _sizeSlider.handleRect = hRect;
        _sizeSlider.targetGraphic = hImg;
        _sizeSlider.navigation = new Navigation { mode = Navigation.Mode.None };
        _sizeSlider.onValueChanged.AddListener(OnSizeSliderChanged);
    }

    private static void CreateBarButton(
        RectTransform parent,
        string name,
        string label,
        Vector2 anchor,
        Vector2 pos,
        Vector2 size,
        Color color,
        Action onClick,
        out TMP_Text labelComp)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button));
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = pos;
        rect.sizeDelta = size;

        UnityEngine.UI.Image bg = go.GetComponent<UnityEngine.UI.Image>();
        bg.sprite = GetSolidSprite();
        bg.color = color;
        bg.raycastTarget = true;

        UnityEngine.UI.Button btn = go.GetComponent<UnityEngine.UI.Button>();
        btn.targetGraphic = bg;
        btn.navigation = new Navigation { mode = Navigation.Mode.None };
        btn.onClick.AddListener(() => onClick?.Invoke());

        labelComp = CreateText(rect, "Label", label, 12.5f, FontStyles.Bold, new Vector2(0.5f, 0.5f), Vector2.zero, size, TextAlignmentOptions.Center, Color.white);
    }

    private static TMP_Text CreateText(
        RectTransform parent,
        string name,
        string text,
        float fontSize,
        FontStyles style,
        Vector2 anchor,
        Vector2 pos,
        Vector2 size,
        TextAlignmentOptions align,
        Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = pos;
        rect.sizeDelta = size;
        TMP_Text tmp = go.GetComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.fontStyle = style;
        tmp.alignment = align;
        tmp.color = color;
        tmp.raycastTarget = false;
        return tmp;
    }

    internal static Sprite GetSolidSprite()
    {
        if (_solidSprite != null) return _solidSprite;
        Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        Color[] pixels = { Color.white, Color.white, Color.white, Color.white };
        tex.SetPixels(pixels);
        tex.Apply();
        _solidSprite = Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f));
        return _solidSprite;
    }
}

/// <summary>
/// Per-control overlay in HUD Edit Mode: captures pointer/touch drag to reposition and tap to select.
/// </summary>
public class MobileHudDragHandle : MonoBehaviour, IPointerDownHandler, IBeginDragHandler, IDragHandler
{
    private MobileHudCustomizer _customizer;
    private RectTransform _rootRect;
    private UnityEngine.UI.Image _fillImage;
    private readonly UnityEngine.UI.Image[] _borders = new UnityEngine.UI.Image[4];

    private Vector2 _dragStartPointerLocal;
    private Vector2 _dragStartAnchoredPos;

    public MobileHudElement Element { get; private set; }

    public void Initialize(MobileHudCustomizer customizer, RectTransform rootRect, MobileHudElement element, UnityEngine.UI.Image fillImage)
    {
        _customizer = customizer;
        _rootRect = rootRect;
        Element = element;
        _fillImage = fillImage;

        BuildBorder();
        SetSelected(false);
    }

    private void BuildBorder()
    {
        RectTransform rect = GetComponent<RectTransform>();
        Sprite solid = MobileHudCustomizer.GetSolidSprite();
        const float thickness = 2.5f;

        _borders[0] = CreateEdge(rect, "Top", solid, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -thickness), Vector2.zero);
        _borders[1] = CreateEdge(rect, "Bottom", solid, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, thickness));
        _borders[2] = CreateEdge(rect, "Left", solid, new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(thickness, 0f));
        _borders[3] = CreateEdge(rect, "Right", solid, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-thickness, 0f), Vector2.zero);
    }

    private static UnityEngine.UI.Image CreateEdge(RectTransform parent, string name, Sprite sprite, Vector2 min, Vector2 max, Vector2 offsetMin, Vector2 offsetMax)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image));
        go.transform.SetParent(parent, false);
        RectTransform r = go.GetComponent<RectTransform>();
        r.anchorMin = min;
        r.anchorMax = max;
        r.offsetMin = offsetMin;
        r.offsetMax = offsetMax;
        UnityEngine.UI.Image img = go.GetComponent<UnityEngine.UI.Image>();
        img.sprite = sprite;
        img.raycastTarget = false;
        return img;
    }

    public void SetSelected(bool selected)
    {
        if (_fillImage != null)
        {
            _fillImage.color = selected
                ? new Color(1f, 0.82f, 0.25f, 0.24f)
                : new Color(0.25f, 0.85f, 1f, 0.12f);
        }

        Color borderCol = selected
            ? new Color(1f, 0.84f, 0.22f, 0.98f)
            : new Color(0.35f, 0.92f, 1f, 0.78f);
        for (int i = 0; i < _borders.Length; i++)
        {
            if (_borders[i] != null) _borders[i].color = borderCol;
        }
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        _customizer?.SelectElement(Element);
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        _customizer?.SelectElement(Element);
        if (_rootRect == null || Element?.Rect == null) return;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(_rootRect, eventData.position, eventData.pressEventCamera, out _dragStartPointerLocal);
        _dragStartAnchoredPos = Element.Rect.anchoredPosition;
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (_rootRect == null || Element?.Rect == null) return;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_rootRect, eventData.position, eventData.pressEventCamera, out Vector2 currentLocal))
        {
            return;
        }

        Vector2 desired = _dragStartAnchoredPos + (currentLocal - _dragStartPointerLocal);
        Element.Rect.anchoredPosition = MobileHudLayoutStore.ClampAnchoredPosition(_rootRect, Element.Rect, desired);
    }
}

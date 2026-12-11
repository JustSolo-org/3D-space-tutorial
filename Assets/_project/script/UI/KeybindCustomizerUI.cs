using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Runtime interactive keybinding customizer for Windows / Desktop controls.
/// Uses Unity Input System PerformInteractiveRebinding and persists overrides via DesktopKeybindStore.
/// </summary>
public class KeybindCustomizerUI : MonoBehaviour
{
    private GameObject _panel;
    private InputActionAsset _workingAsset;
    private InputActionRebindingExtensions.RebindingOperation _activeRebind;
    private readonly List<TMP_Text> _bindingLabels = new List<TMP_Text>();
    private readonly List<Button> _bindingButtons = new List<Button>();
    private TMP_Text _statusText;
    private Action _onClosed;
    private int _rebindingSlotIndex = -1;

    private static Sprite _solidSprite;

    public bool IsOpen => _panel != null && _panel.activeSelf;
    public bool IsRebinding => _activeRebind != null;

    public void Open(RectTransform parent, InputActionAsset sourceAsset, Action onClosed)
    {
        _onClosed = onClosed;
        EnsureWorkingAsset(sourceAsset);
        EnsurePanel(parent);
        DesktopKeybindStore.ApplyOverrides(_workingAsset);
        RefreshLabels();
        if (_statusText != null) _statusText.text = "Click any binding to rebind (Esc cancels)";
        _panel.SetActive(true);
    }

    public void Close()
    {
        CancelActiveRebind();
        if (_panel != null) _panel.SetActive(false);
        Action cb = _onClosed;
        _onClosed = null;
        cb?.Invoke();
    }

    private void OnDestroy()
    {
        CancelActiveRebind();
        InputActionHelper.DestroyClone(ref _workingAsset);
    }

    private void EnsureWorkingAsset(InputActionAsset sourceAsset)
    {
        if (_workingAsset != null) return;
        if (sourceAsset == null)
        {
            var desktopMove = FindAnyObjectByType<DesktopMovementControls>();
            if (desktopMove != null) sourceAsset = desktopMove.InputActionsAsset;
        }
        _workingAsset = InputActionHelper.CloneAsset(sourceAsset);
    }

    private void EnsurePanel(RectTransform parent)
    {
        if (_panel != null) return;

        _panel = new GameObject("KeybindCustomizerPanel", typeof(RectTransform), typeof(Image));
        _panel.transform.SetParent(parent, false);
        RectTransform panelRect = _panel.GetComponent<RectTransform>();
        panelRect.anchorMin = new Vector2(0.5f, 0.5f);
        panelRect.anchorMax = new Vector2(0.5f, 0.5f);
        panelRect.pivot = new Vector2(0.5f, 0.5f);
        panelRect.sizeDelta = new Vector2(680f, 540f);
        Image bg = _panel.GetComponent<Image>();
        bg.sprite = GetSolidSprite();
        bg.color = new Color(0.05f, 0.08f, 0.14f, 0.96f);

        CreateText(panelRect, "Title", "KEYBINDINGS (WINDOWS)", 26f, FontStyles.Bold,
            new Vector2(0.5f, 1f), new Vector2(0f, -26f), new Vector2(560f, 36f),
            TextAlignmentOptions.Center, new Color(0.55f, 0.92f, 1f, 1f));

        _statusText = CreateText(panelRect, "Status", "Click any binding to rebind (Esc cancels)", 13f, FontStyles.Normal,
            new Vector2(0.5f, 1f), new Vector2(0f, -56f), new Vector2(580f, 22f),
            TextAlignmentOptions.Center, new Color(0.75f, 0.85f, 0.95f, 0.85f));

        float startY = -98f;
        float rowStep = 40f;
        _bindingLabels.Clear();
        _bindingButtons.Clear();

        for (int i = 0; i < DesktopKeybindStore.Slots.Length; i++)
        {
            int slotIndex = i;
            var slot = DesktopKeybindStore.Slots[i];
            float y = startY - (i * rowStep);

            CreateText(panelRect, $"Label_{i}", slot.DisplayName.ToUpperInvariant(), 14f, FontStyles.Bold,
                new Vector2(0.5f, 1f), new Vector2(-130f, y), new Vector2(260f, 32f),
                TextAlignmentOptions.MidlineLeft, new Color(0.85f, 0.93f, 1f, 0.95f));

            Button btn = CreateButton(panelRect, $"BindBtn_{i}", slot.FallbackLabel,
                new Vector2(0.5f, 1f), new Vector2(130f, y), new Vector2(230f, 32f),
                new Color(0.12f, 0.22f, 0.34f, 0.94f), () => BeginRebind(slotIndex), out TMP_Text btnLabel);

            _bindingButtons.Add(btn);
            _bindingLabels.Add(btnLabel);
        }

        CreateButton(panelRect, "ResetBtn", "RESET DEFAULTS",
            new Vector2(0.5f, 0f), new Vector2(-120f, 36f), new Vector2(200f, 44f),
            new Color(0.32f, 0.16f, 0.18f, 0.92f), ResetDefaults, out _);

        CreateButton(panelRect, "DoneBtn", "DONE",
            new Vector2(0.5f, 0f), new Vector2(120f, 36f), new Vector2(200f, 44f),
            new Color(0.14f, 0.48f, 0.72f, 0.96f), Close, out _);

        _panel.SetActive(false);
    }

    private void BeginRebind(int slotIndex)
    {
        if (_workingAsset == null || slotIndex < 0 || slotIndex >= DesktopKeybindStore.Slots.Length) return;
        CancelActiveRebind();

        var slot = DesktopKeybindStore.Slots[slotIndex];
        InputAction action = _workingAsset.FindAction(slot.ActionPath, throwIfNotFound: false);
        int bindingIndex = DesktopKeybindStore.FindBindingIndex(action, slot.CompositePartName);
        if (action == null || bindingIndex < 0)
        {
            if (_statusText != null) _statusText.text = $"Could not locate binding for {slot.DisplayName}";
            return;
        }

        _rebindingSlotIndex = slotIndex;
        SetAllButtonsInteractable(false);
        if (slotIndex < _bindingLabels.Count && _bindingLabels[slotIndex] != null)
        {
            _bindingLabels[slotIndex].text = "PRESS KEY...";
        }
        if (_statusText != null) _statusText.text = $"Press a key or mouse button for {slot.DisplayName} (Esc cancels)";

        bool wasEnabled = action.enabled;
        if (wasEnabled) action.Disable();

        _activeRebind = action.PerformInteractiveRebinding(bindingIndex)
            .WithControlsExcluding("<Pointer>/position")
            .WithControlsExcluding("<Pointer>/delta")
            .WithControlsExcluding("<Mouse>/scroll")
            .WithCancelingThrough("<Keyboard>/escape")
            .OnMatchWaitForAnother(0.1f)
            .OnComplete(op =>
            {
                op.Dispose();
                _activeRebind = null;
                _rebindingSlotIndex = -1;
                if (wasEnabled) action.Enable();
                DesktopKeybindStore.SaveOverrides(_workingAsset);
                SetAllButtonsInteractable(true);
                RefreshLabels();
                if (_statusText != null) _statusText.text = $"Updated {slot.DisplayName}";
            })
            .OnCancel(op =>
            {
                op.Dispose();
                _activeRebind = null;
                _rebindingSlotIndex = -1;
                if (wasEnabled) action.Enable();
                SetAllButtonsInteractable(true);
                RefreshLabels();
                if (_statusText != null) _statusText.text = "Rebind cancelled";
            });

        _activeRebind.Start();
    }

    private void CancelActiveRebind()
    {
        if (_activeRebind != null)
        {
            _activeRebind.Cancel();
            _activeRebind.Dispose();
            _activeRebind = null;
        }
        _rebindingSlotIndex = -1;
        SetAllButtonsInteractable(true);
    }

    private void ResetDefaults()
    {
        CancelActiveRebind();
        DesktopKeybindStore.ResetToDefaults(_workingAsset);
        RefreshLabels();
        if (_statusText != null) _statusText.text = "Restored default Windows keybindings";
    }

    private void RefreshLabels()
    {
        for (int i = 0; i < DesktopKeybindStore.Slots.Length && i < _bindingLabels.Count; i++)
        {
            if (_bindingLabels[i] == null) continue;
            _bindingLabels[i].text = i == _rebindingSlotIndex
                ? "PRESS KEY..."
                : DesktopKeybindStore.GetDisplayString(_workingAsset, DesktopKeybindStore.Slots[i]);
        }
    }

    private void SetAllButtonsInteractable(bool interactable)
    {
        foreach (Button btn in _bindingButtons)
        {
            if (btn != null) btn.interactable = interactable;
        }
    }

    private static TMP_Text CreateText(RectTransform parent, string name, string text, float size, FontStyles style,
        Vector2 anchor, Vector2 pos, Vector2 sizeDelta, TextAlignmentOptions align, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = sizeDelta;
        var tmp = go.GetComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = size;
        tmp.fontStyle = style;
        tmp.alignment = align;
        tmp.color = color;
        return tmp;
    }

    private static Button CreateButton(RectTransform parent, string name, string label,
        Vector2 anchor, Vector2 pos, Vector2 sizeDelta, Color bgColor, Action onClick, out TMP_Text labelTmp)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = sizeDelta;

        var img = go.GetComponent<Image>();
        img.sprite = GetSolidSprite();
        img.color = bgColor;

        var btn = go.GetComponent<Button>();
        btn.targetGraphic = img;
        btn.onClick.AddListener(() => onClick?.Invoke());

        labelTmp = CreateText(rt, "Label", label, 14f, FontStyles.Bold,
            new Vector2(0.5f, 0.5f), Vector2.zero, sizeDelta, TextAlignmentOptions.Center, Color.white);
        return btn;
    }

    private static Sprite GetSolidSprite()
    {
        if (_solidSprite != null) return _solidSprite;
        Texture2D tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        tex.SetPixel(0, 0, Color.white);
        tex.Apply();
        _solidSprite = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f));
        return _solidSprite;
    }
}

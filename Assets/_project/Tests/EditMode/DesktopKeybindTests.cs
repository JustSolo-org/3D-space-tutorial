using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;

public class DesktopKeybindTests
{
    private const string PrefsKey = "DKB_BindingOverrides_v1";
    private string _savedOverrides;
    private bool _hadOverrides;
    private InputActionAsset _testAsset;

    [SetUp]
    public void SetUp()
    {
        _hadOverrides = PlayerPrefs.HasKey(PrefsKey);
        _savedOverrides = PlayerPrefs.GetString(PrefsKey, string.Empty);
        PlayerPrefs.DeleteKey(PrefsKey);

        _testAsset = ScriptableObject.CreateInstance<InputActionAsset>();
        var map = _testAsset.AddActionMap("Ship");

        var thrust = map.AddAction("Thrust", InputActionType.Value);
        thrust.AddCompositeBinding("1DAxis")
            .With("Positive", "<Keyboard>/w")
            .With("Negative", "<Keyboard>/s");

        var boost = map.AddAction("Boost", InputActionType.Button, "<Keyboard>/leftShift");
        boost.AddBinding("<Gamepad>/leftStickPress");
    }

    [TearDown]
    public void TearDown()
    {
        if (_testAsset != null)
        {
            Object.DestroyImmediate(_testAsset);
        }

        if (_hadOverrides)
        {
            PlayerPrefs.SetString(PrefsKey, _savedOverrides);
        }
        else
        {
            PlayerPrefs.DeleteKey(PrefsKey);
        }
        PlayerPrefs.Save();
    }

    [Test]
    public void FindBindingIndex_ResolvesCompositePartsAndKeyboardBinding()
    {
        InputAction thrust = _testAsset.FindAction("Ship/Thrust");
        InputAction boost = _testAsset.FindAction("Ship/Boost");

        int upIdx = DesktopKeybindStore.FindBindingIndex(thrust, "positive");
        int downIdx = DesktopKeybindStore.FindBindingIndex(thrust, "negative");
        int boostIdx = DesktopKeybindStore.FindBindingIndex(boost, null);

        Assert.That(upIdx, Is.GreaterThanOrEqualTo(0));
        Assert.That(downIdx, Is.GreaterThanOrEqualTo(0));
        Assert.That(upIdx, Is.Not.EqualTo(downIdx));
        Assert.That(thrust.bindings[upIdx].effectivePath, Is.EqualTo("<Keyboard>/w"));
        Assert.That(thrust.bindings[downIdx].effectivePath, Is.EqualTo("<Keyboard>/s"));
        Assert.That(boostIdx, Is.EqualTo(0));
        Assert.That(boost.bindings[boostIdx].effectivePath, Is.EqualTo("<Keyboard>/leftShift"));
    }

    [Test]
    public void SaveAndResetOverrides_PersistsAndClearsBindings()
    {
        InputAction boost = _testAsset.FindAction("Ship/Boost");
        int boostIdx = DesktopKeybindStore.FindBindingIndex(boost, null);
        boost.ApplyBindingOverride(boostIdx, "<Keyboard>/space");

        DesktopKeybindStore.SaveOverrides(_testAsset);
        Assert.That(DesktopKeybindStore.HasSavedOverrides, Is.True);

        // Apply onto a clean asset
        var fresh = Object.Instantiate(_testAsset);
        fresh.RemoveAllBindingOverrides();
        DesktopKeybindStore.ApplyOverrides(fresh);

        InputAction freshBoost = fresh.FindAction("Ship/Boost");
        Assert.That(freshBoost.bindings[0].effectivePath, Is.EqualTo("<Keyboard>/space"));

        DesktopKeybindStore.ResetToDefaults(fresh);
        Assert.That(DesktopKeybindStore.HasSavedOverrides, Is.False);
        Assert.That(freshBoost.bindings[0].effectivePath, Is.EqualTo("<Keyboard>/leftShift"));

        Object.DestroyImmediate(fresh);
    }

    [Test]
    public void Slots_AllHaveDisplayNamesAndActionPaths()
    {
        Assert.That(DesktopKeybindStore.Slots.Length, Is.EqualTo(9));
        foreach (var slot in DesktopKeybindStore.Slots)
        {
            Assert.That(slot.DisplayName, Is.Not.Null.And.Not.Empty);
            Assert.That(slot.ActionPath, Is.Not.Null.And.Not.Empty);
            Assert.That(slot.FallbackLabel, Is.Not.Null.And.Not.Empty);
        }
    }
}

/// <summary>
/// Mobile HUD weapon firing strategy driven by on-screen Fire and Missile buttons.
/// </summary>
public class MobileWeaponControls : WeaponControlsBase
{
    private bool _primaryHeld;
    private bool _secondaryHeld;
    private bool _secondaryPulse;

    public override bool PrimaryFired => _primaryHeld;
    public override bool SecondaryFired
    {
        get
        {
            if (_secondaryHeld) return true;
            if (_secondaryPulse)
            {
                _secondaryPulse = false;
                return true;
            }
            return false;
        }
    }

    public void SetPrimaryHeld(bool held)
    {
        _primaryHeld = held;
    }

    public void SetSecondaryHeld(bool held)
    {
        _secondaryHeld = held;
    }

    public void TriggerSecondaryPulse()
    {
        _secondaryPulse = true;
    }
}

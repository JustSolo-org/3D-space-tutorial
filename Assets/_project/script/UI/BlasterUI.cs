using UnityEngine;
using UnityEngine.UI;

public class BlasterUI : MonoBehaviour
{
    [SerializeField] private Blaster[] _blasters;
    [SerializeField] private Image[] _blasterBars, _coolDownBars;

    private void LateUpdate()
    {
        if (_blasters == null) return;
        for (int i = 0; i < _blasters.Length; ++i)
        {
            if (_blasters[i] == null) continue;
            if (_blasterBars != null && i < _blasterBars.Length && _blasterBars[i] != null)
            {
                _blasterBars[i].fillAmount = Mathf.Lerp(
                    _blasterBars[i].fillAmount,
                    _blasters[i].CapacitorChargePercentage,
                    10f * Time.deltaTime);
            }
            if (_coolDownBars != null && i < _coolDownBars.Length && _coolDownBars[i] != null)
            {
                _coolDownBars[i].fillAmount = Mathf.Lerp(
                    _coolDownBars[i].fillAmount,
                    _blasters[i].CoolDownPercent,
                    10f * Time.deltaTime);
            }
        }
    }
}
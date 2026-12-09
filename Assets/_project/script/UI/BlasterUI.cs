using System.Linq;
using UnityEngine;
using UnityEngine.UI;

public class BlasterUI : MonoBehaviour
{
    [SerializeField] private Blaster[] _blasters;
    [SerializeField] private Image[] _blasterBars, _coolDownBars, _heatRings;
    [SerializeField] private Color _coolHeatColor = new Color(0.35f, 0.9f, 1f, 0.85f);
    [SerializeField] private Color _warmHeatColor = new Color(1f, 0.65f, 0.1f, 0.95f);
    [SerializeField] private Color _jammedHeatColor = new Color(1f, 0.15f, 0.15f, 1f);

    public float MaxHeatPercent { get; private set; }
    public bool AnyBlasterJammed { get; private set; }

    private void OnEnable()
    {
        PlayerShipRegistry.OnShipSwapped += RebindToActiveShip;
        RebindToActiveShip();
    }

    private void OnDisable()
    {
        PlayerShipRegistry.OnShipSwapped -= RebindToActiveShip;
    }

    private void RebindToActiveShip()
    {
        if (PlayerShipRegistry.ActiveTelemetry is ShipControl sc && sc.Blasters != null && sc.Blasters.Count > 0)
        {
            _blasters = sc.Blasters.Where(b => b != null).ToArray();
        }
    }

    private void LateUpdate()
    {
        if (GameManager.IsGameplayBlocked) return;
        if (_blasters == null) return;

        float maxHeat = 0f;
        bool anyJammed = false;

        for (int i = 0; i < _blasters.Length; ++i)
        {
            Blaster blaster = _blasters[i];
            if (blaster == null) continue;

            maxHeat = Mathf.Max(maxHeat, blaster.HeatPercent);
            if (blaster.IsJammed) anyJammed = true;

            if (_blasterBars != null && i < _blasterBars.Length && _blasterBars[i] != null)
            {
                _blasterBars[i].fillAmount = Mathf.Lerp(
                    _blasterBars[i].fillAmount,
                    blaster.CapacitorChargePercentage,
                    10f * Time.deltaTime);
            }

            if (_coolDownBars != null && i < _coolDownBars.Length && _coolDownBars[i] != null)
            {
                _coolDownBars[i].fillAmount = Mathf.Lerp(
                    _coolDownBars[i].fillAmount,
                    blaster.CoolDownPercent,
                    10f * Time.deltaTime);
            }

            if (_heatRings != null && i < _heatRings.Length && _heatRings[i] != null)
            {
                Image ring = _heatRings[i];
                ring.fillAmount = Mathf.Lerp(ring.fillAmount, blaster.HeatPercent, 14f * Time.deltaTime);
                ring.color = EvaluateHeatColor(blaster.HeatPercent, blaster.IsJammed);
            }
        }

        MaxHeatPercent = maxHeat;
        AnyBlasterJammed = anyJammed;
    }

    public Color EvaluateHeatColor(float heat, bool jammed)
    {
        if (jammed)
        {
            float pulse = 0.55f + (0.45f * Mathf.Sin(Time.unscaledTime * 16f));
            Color c = _jammedHeatColor;
            c.a *= pulse;
            return c;
        }

        return heat < 0.6f
            ? Color.Lerp(_coolHeatColor, _warmHeatColor, heat / 0.6f)
            : Color.Lerp(_warmHeatColor, _jammedHeatColor, (heat - 0.6f) / 0.4f);
    }
}
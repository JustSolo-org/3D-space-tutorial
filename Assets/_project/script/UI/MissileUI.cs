using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class MissileUI : MonoBehaviour
{
    [SerializeField] MissileLauncher[] _missileLaunchers;
    [SerializeField] Transform[] _missileAmmo;

    [SerializeField] GameObject _missileDisplayPrefab;
    [SerializeField] GameObject _reloadedDisplay;
    [SerializeField] Image _reloadingBar;
    [SerializeField] TMP_Text _reloadsRemaining;

    void OnEnable()
    {
        PlayerShipRegistry.OnShipSwapped += RebindToActiveShip;
        RebindToActiveShip();
    }

    void OnDisable()
    {
        PlayerShipRegistry.OnShipSwapped -= RebindToActiveShip;
        UnsubscribeLaunchers();
    }

    private void RebindToActiveShip()
    {
        UnsubscribeLaunchers();
        if (PlayerShipRegistry.ActiveTelemetry is ShipControl sc && sc.MissileLaunchers != null && sc.MissileLaunchers.Count > 0)
        {
            _missileLaunchers = sc.MissileLaunchers.Where(m => m != null).ToArray();
        }
        SubscribeLaunchers();
        UpdateMissileDisplay();
        OnReloadCompleted();
    }

    private void SubscribeLaunchers()
    {
        if (_missileLaunchers == null || _missileLaunchers.Length == 0) return;
        foreach (var launcher in _missileLaunchers)
        {
            if (launcher == null) continue;
            launcher.MissileFired.AddListener(UpdateMissileDisplay);
            launcher.MissilesReloaded.AddListener(OnReloadCompleted);
        }
    }

    private void UnsubscribeLaunchers()
    {
        if (_missileLaunchers == null) return;
        foreach (var launcher in _missileLaunchers)
        {
            if (launcher == null) continue;
            launcher.MissileFired.RemoveListener(UpdateMissileDisplay);
            launcher.MissilesReloaded.RemoveListener(OnReloadCompleted);
        }
    }

    void LateUpdate()
    {
        if (GameManager.IsGameplayBlocked) return;
        if (_missileLaunchers == null || _missileLaunchers.Length == 0 || _missileLaunchers[0] == null) return;
        if (!_missileLaunchers[0].Reloading)
        {
            if (_reloadedDisplay == null || !_reloadedDisplay.activeSelf) return;
            if (_reloadingBar != null) _reloadingBar.fillAmount = 0;
            _reloadedDisplay.SetActive(false);
            return;
        }

        if (_reloadingBar != null)
        {
            _reloadingBar.fillAmount = Mathf.Lerp(_reloadingBar.fillAmount,
                _missileLaunchers[0].ReloadPercent, 10f * Time.deltaTime);
        }

        if (_reloadedDisplay != null && !_reloadedDisplay.activeSelf)
        {
            _reloadedDisplay.SetActive(true);
        }
    }

    void UpdateMissileDisplay()
    {
        if (_missileAmmo == null || _missileLaunchers == null) return;
        int count = Mathf.Min(_missileAmmo.Length, _missileLaunchers.Length);
        for (int i = 0; i < count; ++i)
        {
            if (_missileAmmo[i] == null || _missileLaunchers[i] == null) continue;
            while (_missileAmmo[i].childCount < _missileLaunchers[i].MissileCapacity)
            {
                Instantiate(_missileDisplayPrefab, _missileAmmo[i]);
            }

            for (int m = 0; m < _missileAmmo[i].childCount; ++m)
            {
                _missileAmmo[i].GetChild(m).gameObject.SetActive(m < _missileLaunchers[i].Missiles);
            }
        }
    }

    void OnReloadCompleted()
    {
        UpdateMissileDisplay();
        if (_reloadsRemaining != null && _missileLaunchers != null && _missileLaunchers.Length > 0 && _missileLaunchers[0] != null)
        {
            _reloadsRemaining.text = $"Reloads: {_missileLaunchers[0].Reloads}";
        }
    }

}
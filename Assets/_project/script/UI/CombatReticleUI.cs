using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// War Thunder-inspired gun-bore crosshair, barrel heat/jam ring, hit markers, and auto-fire indicator.
/// Auto-builds procedural UI elements when placed on a Canvas if references are not pre-wired.
/// </summary>
public class CombatReticleUI : MonoBehaviour
{
    [SerializeField] private RectTransform _reticleRoot;
    [SerializeField] private RectTransform _borePipperRoot;
    [SerializeField] private Image _heatRingImage;
    [SerializeField] private RectTransform _hitMarkerRoot;
    [SerializeField] private TMP_Text _statusLabel;
    [SerializeField] private TMP_Text _autoFireLabel;

    [SerializeField] private float _boreSmoothSpeed = 24f;
    [SerializeField] private float _hitDisplayDuration = 0.22f;
    [SerializeField] private float _killDisplayDuration = 1.15f;

    private ShipControl _playerShip;
    private Blaster[] _playerBlasters;
    private MobileMovementControls _mobileControls;
    private Camera _mainCamera;
    private Canvas _canvas;
    private RectTransform _canvasRect;
    private Image[] _hitTickImages;
    private float _hitTimer;
    private float _hitMaxDuration;
    private bool _isKillMarker;
    private AudioSource _uiAudio;
    private AudioClip _hitClickClip;
    private AudioClip _killChimeClip;

    private bool _mobileControlsSearched;

    private static Sprite _ringSprite;
    private static Sprite _solidSprite;

    public void Initialize(Canvas canvas, Transform playerTransform = null)
    {
        _canvas = canvas;
        _canvasRect = canvas != null ? canvas.GetComponent<RectTransform>() : null;
        if (playerTransform != null)
        {
            BindPlayer(playerTransform);
        }

        EnsureAudio();
        EnsureVisualHierarchy();
    }

    private void Awake()
    {
        if (_canvas == null) _canvas = GetComponentInParent<Canvas>();
        if (_canvas != null) _canvasRect = _canvas.GetComponent<RectTransform>();
        EnsureAudio();
        EnsureVisualHierarchy();
    }

    private void OnEnable()
    {
        Projectile.PlayerHitTarget += OnPlayerHitTarget;
        Missile.PlayerHitTarget += OnPlayerHitTarget;
    }

    private void OnDisable()
    {
        Projectile.PlayerHitTarget -= OnPlayerHitTarget;
        Missile.PlayerHitTarget -= OnPlayerHitTarget;
    }

    private void LateUpdate()
    {
        bool hideHud = GameManager.IsGameplayBlocked;
        if (_reticleRoot != null && _reticleRoot.gameObject.activeSelf == hideHud)
        {
            _reticleRoot.gameObject.SetActive(!hideHud);
        }
        if (hideHud)
        {
            if (_borePipperRoot != null && _borePipperRoot.gameObject.activeSelf) _borePipperRoot.gameObject.SetActive(false);
            if (_hitMarkerRoot != null && _hitMarkerRoot.gameObject.activeSelf) _hitMarkerRoot.gameObject.SetActive(false);
            if (_autoFireLabel != null && _autoFireLabel.enabled) _autoFireLabel.enabled = false;
            return;
        }

        ResolvePlayer();
        if (_mainCamera == null) _mainCamera = Camera.main;

        UpdateReticlePosition();
        UpdateHeatRing();
        UpdateHitMarker();
        UpdateAutoFireLabel();
    }

    private void ResolvePlayer()
    {
        if (_playerShip != null && _playerShip.gameObject.activeInHierarchy) return;
        Transform playerTf = PlayerShipRegistry.PlayerTransform;
        if (playerTf != null)
        {
            BindPlayer(playerTf);
        }
    }

    private void BindPlayer(Transform playerTransform)
    {
        _playerShip = playerTransform.GetComponent<ShipControl>();
        _playerBlasters = playerTransform.GetComponentsInChildren<Blaster>(true);
        if (_mobileControls == null && !_mobileControlsSearched)
        {
            _mobileControlsSearched = true;
            _mobileControls = FindAnyObjectByType<MobileMovementControls>();
        }
    }

    private void UpdateReticlePosition()
    {
        if (_reticleRoot == null) return;

        Vector3 screenCenter = new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, 0f);
        bool isCockpit = CameraManager.Instance != null && CameraManager.Instance.IsCockpitCameraActive;

        if (isCockpit)
        {
            // Cockpit camera is pitched down ~11 deg toward the dashboard/radar, so project the ship's
            // fixed forward bore point out through the clear cockpit canopy above the dashboard.
            if (_playerShip != null && _mainCamera != null)
            {
                Vector3 projected = _mainCamera.WorldToScreenPoint(_playerShip.PrimaryConvergencePoint);
                if (projected.z > 0.1f)
                {
                    projected.z = 0f;
                    _reticleRoot.position = projected;
                }
                else
                {
                    _reticleRoot.position = screenCenter;
                }
            }
            else
            {
                _reticleRoot.position = screenCenter;
            }

            if (_borePipperRoot != null && _borePipperRoot.gameObject.activeSelf)
            {
                _borePipperRoot.gameObject.SetActive(false);
            }
            return;
        }

        // Follow / 3rd-Person Mode:
        // On mobile (Pointer Aim + Instructor), move the aim reticle to the virtual pointer aim position;
        // on desktop/gamepad, keep it fixed at screen center. The gold bore pipper shows actual ship bore.
        if (_mobileControls == null && !_mobileControlsSearched)
        {
            _mobileControlsSearched = true;
            _mobileControls = FindAnyObjectByType<MobileMovementControls>();
        }

        bool usePointerAim = _mobileControls != null && _mobileControls.isActiveAndEnabled &&
                             MobileControlSettings.IsMobileInputActive;

        if (usePointerAim)
        {
            Vector2 aimScreen = _mobileControls.AimScreenPosition;
            _reticleRoot.position = new Vector3(aimScreen.x, aimScreen.y, 0f);
        }
        else if (_playerShip != null && _mainCamera != null)
        {
            // Project true gun-bore convergence point so the reticle responds dynamically to turns & camera lag
            Vector3 projected = _mainCamera.WorldToScreenPoint(_playerShip.PrimaryConvergencePoint);
            if (projected.z > 0.1f)
            {
                projected.z = 0f;
                _reticleRoot.position = Vector3.Lerp(_reticleRoot.position, projected, _boreSmoothSpeed * Time.unscaledDeltaTime);
            }
            else
            {
                _reticleRoot.position = screenCenter;
            }
        }
        else
        {
            _reticleRoot.position = screenCenter;
        }

        if (_borePipperRoot == null) return;

        if (!usePointerAim)
        {
            if (_borePipperRoot.gameObject.activeSelf) _borePipperRoot.gameObject.SetActive(false);
            return;
        }
        if (_playerShip == null || _mainCamera == null)
        {
            if (_borePipperRoot.gameObject.activeSelf) _borePipperRoot.gameObject.SetActive(false);
            return;
        }

        Vector3 boreProjected = _mainCamera.WorldToScreenPoint(_playerShip.PrimaryConvergencePoint);
        if (boreProjected.z <= 0.1f)
        {
            if (_borePipperRoot.gameObject.activeSelf) _borePipperRoot.gameObject.SetActive(false);
            return;
        }

        boreProjected.z = 0f;
        if (!_borePipperRoot.gameObject.activeSelf)
        {
            _borePipperRoot.gameObject.SetActive(true);
            _borePipperRoot.position = boreProjected;
            return;
        }

        _borePipperRoot.position = Vector3.Lerp(_borePipperRoot.position, boreProjected, _boreSmoothSpeed * Time.unscaledDeltaTime);
    }

    private void UpdateHeatRing()
    {
        if (_heatRingImage == null) return;

        float maxHeat = 0f;
        bool jammed = false;
        if (_playerBlasters != null)
        {
            for (int i = 0; i < _playerBlasters.Length; i++)
            {
                Blaster blaster = _playerBlasters[i];
                if (blaster == null) continue;
                if (blaster.HeatPercent > maxHeat) maxHeat = blaster.HeatPercent;
                if (blaster.IsJammed) jammed = true;
            }
        }

        _heatRingImage.fillAmount = Mathf.Lerp(_heatRingImage.fillAmount, maxHeat, 16f * Time.unscaledDeltaTime);

        if (jammed)
        {
            float pulse = 0.55f + (0.45f * Mathf.Sin(Time.unscaledTime * 16f));
            _heatRingImage.color = new Color(1f, 0.15f, 0.15f, pulse);
            if (_statusLabel != null && _hitTimer <= 0f)
            {
                _statusLabel.text = "OVERHEATED";
                _statusLabel.color = new Color(1f, 0.2f, 0.2f, pulse);
                _statusLabel.enabled = true;
            }
        }
        else
        {
            Color cool = new Color(0.45f, 0.92f, 1f, 0.78f);
            Color warm = new Color(1f, 0.68f, 0.12f, 0.92f);
            Color hot = new Color(1f, 0.18f, 0.18f, 1f);
            Color c = maxHeat < 0.6f
                ? Color.Lerp(cool, warm, maxHeat / 0.6f)
                : Color.Lerp(warm, hot, (maxHeat - 0.6f) / 0.4f);
            c.a *= Mathf.Clamp01(maxHeat * 4f);
            _heatRingImage.color = c;

            if (_statusLabel != null && _hitTimer <= 0f)
            {
                _statusLabel.enabled = false;
            }
        }
    }

    private void UpdateHitMarker()
    {
        if (_hitMarkerRoot == null) return;

        if (_hitTimer <= 0f)
        {
            if (_hitMarkerRoot.gameObject.activeSelf) _hitMarkerRoot.gameObject.SetActive(false);
            return;
        }

        _hitTimer = Mathf.Max(0f, _hitTimer - Time.unscaledDeltaTime);
        float t = _hitMaxDuration > 0f ? _hitTimer / _hitMaxDuration : 0f;

        Color baseColor = _isKillMarker ? new Color(1f, 0.22f, 0.18f, t) : new Color(1f, 0.95f, 0.65f, t);
        if (_hitTickImages != null)
        {
            for (int i = 0; i < _hitTickImages.Length; i++)
            {
                if (_hitTickImages[i] != null) _hitTickImages[i].color = baseColor;
            }
        }

        float punch = _isKillMarker ? Mathf.Lerp(1.35f, 1f, 1f - t) : Mathf.Lerp(1.15f, 0.95f, 1f - t);
        _hitMarkerRoot.localScale = Vector3.one * punch;

        if (_statusLabel != null)
        {
            _statusLabel.enabled = true;
            _statusLabel.text = _isKillMarker ? "TARGET DESTROYED" : "HIT";
            _statusLabel.color = baseColor;
        }
    }

    private void UpdateAutoFireLabel()
    {
        if (_autoFireLabel == null) return;
        bool active = _playerShip != null && _playerShip.AutoFireEnabled;
        _autoFireLabel.enabled = active;
    }

    private void OnPlayerHitTarget(bool destroyed)
    {
        // Keep kill feedback visible even if another non-lethal hit lands immediately after.
        if (_isKillMarker && _hitTimer > 0.25f && !destroyed) return;

        _isKillMarker = destroyed;
        _hitMaxDuration = destroyed ? _killDisplayDuration : _hitDisplayDuration;
        _hitTimer = _hitMaxDuration;

        if (_hitMarkerRoot != null)
        {
            _hitMarkerRoot.gameObject.SetActive(true);
        }

        if (_uiAudio != null)
        {
            AudioClip clip = destroyed ? _killChimeClip : _hitClickClip;
            if (clip != null) _uiAudio.PlayOneShot(clip, destroyed ? 0.45f : 0.35f);
        }
    }

    private void EnsureAudio()
    {
        if (_uiAudio == null)
        {
            _uiAudio = GetComponent<AudioSource>();
            if (_uiAudio == null) _uiAudio = gameObject.AddComponent<AudioSource>();
            _uiAudio.playOnAwake = false;
            _uiAudio.spatialBlend = 0f;
        }

        if (_hitClickClip == null) _hitClickClip = CreateToneClip("HitTick", 1350f, 900f, 0.045f);
        if (_killChimeClip == null) _killChimeClip = CreateToneClip("KillConfirm", 740f, 1180f, 0.14f);
    }

    private void EnsureVisualHierarchy()
    {
        if (_reticleRoot != null) return;

        Sprite solid = GetSolidSprite();
        Sprite ring = GetRingSprite();

        GameObject rootGo = new GameObject("GunBoreCrosshair", typeof(RectTransform));
        rootGo.transform.SetParent(transform, false);
        _reticleRoot = rootGo.GetComponent<RectTransform>();
        _reticleRoot.sizeDelta = new Vector2(96f, 96f);
        _reticleRoot.position = new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, 0f);

        // Center bore dot
        CreateTick(_reticleRoot, "CenterDot", solid, Vector2.zero, new Vector2(4f, 4f), 0f, new Color(1f, 1f, 1f, 0.9f));

        // 4 subtle bore crosshair ticks
        Color boreColor = new Color(0.85f, 0.96f, 1f, 0.8f);
        CreateTick(_reticleRoot, "TickTop", solid, new Vector2(0f, 15f), new Vector2(2f, 9f), 0f, boreColor);
        CreateTick(_reticleRoot, "TickBottom", solid, new Vector2(0f, -15f), new Vector2(2f, 9f), 0f, boreColor);
        CreateTick(_reticleRoot, "TickLeft", solid, new Vector2(-15f, 0f), new Vector2(9f, 2f), 0f, boreColor);
        CreateTick(_reticleRoot, "TickRight", solid, new Vector2(15f, 0f), new Vector2(9f, 2f), 0f, boreColor);

        // Radial barrel heat / jam ring
        GameObject ringGo = new GameObject("BarrelHeatRing", typeof(RectTransform), typeof(Image));
        ringGo.transform.SetParent(_reticleRoot, false);
        RectTransform ringRect = ringGo.GetComponent<RectTransform>();
        ringRect.sizeDelta = new Vector2(64f, 64f);
        _heatRingImage = ringGo.GetComponent<Image>();
        _heatRingImage.sprite = ring;
        _heatRingImage.type = Image.Type.Filled;
        _heatRingImage.fillMethod = Image.FillMethod.Radial360;
        _heatRingImage.fillOrigin = (int)Image.Origin360.Top;
        _heatRingImage.fillClockwise = true;
        _heatRingImage.fillAmount = 0f;
        _heatRingImage.raycastTarget = false;
        _heatRingImage.color = new Color(0.45f, 0.92f, 1f, 0f);

        // Diagonal X hit-marker ticks
        GameObject hitGo = new GameObject("HitMarker", typeof(RectTransform));
        hitGo.transform.SetParent(_reticleRoot, false);
        _hitMarkerRoot = hitGo.GetComponent<RectTransform>();
        _hitMarkerRoot.sizeDelta = new Vector2(64f, 64f);
        _hitTickImages = new Image[4];
        _hitTickImages[0] = CreateTick(_hitMarkerRoot, "HitNE", solid, new Vector2(14f, 14f), new Vector2(12f, 2.5f), 45f, Color.white);
        _hitTickImages[1] = CreateTick(_hitMarkerRoot, "HitNW", solid, new Vector2(-14f, 14f), new Vector2(12f, 2.5f), -45f, Color.white);
        _hitTickImages[2] = CreateTick(_hitMarkerRoot, "HitSE", solid, new Vector2(14f, -14f), new Vector2(12f, 2.5f), -45f, Color.white);
        _hitTickImages[3] = CreateTick(_hitMarkerRoot, "HitSW", solid, new Vector2(-14f, -14f), new Vector2(12f, 2.5f), 45f, Color.white);
        hitGo.SetActive(false);

        // Status label ("HIT" / "TARGET DESTROYED" / "OVERHEATED")
        GameObject statusGo = new GameObject("ReticleStatusLabel", typeof(RectTransform), typeof(TextMeshProUGUI));
        statusGo.transform.SetParent(_reticleRoot, false);
        RectTransform statusRect = statusGo.GetComponent<RectTransform>();
        statusRect.anchoredPosition = new Vector2(0f, -48f);
        statusRect.sizeDelta = new Vector2(300f, 32f);
        _statusLabel = statusGo.GetComponent<TextMeshProUGUI>();
        _statusLabel.fontSize = 18f;
        _statusLabel.fontStyle = FontStyles.Bold;
        _statusLabel.alignment = TextAlignmentOptions.Center;
        _statusLabel.raycastTarget = false;
        _statusLabel.enabled = false;

        // Auto-fire badge
        GameObject autoGo = new GameObject("AutoFireLabel", typeof(RectTransform), typeof(TextMeshProUGUI));
        autoGo.transform.SetParent(_reticleRoot, false);
        RectTransform autoRect = autoGo.GetComponent<RectTransform>();
        autoRect.anchoredPosition = new Vector2(0f, 44f);
        autoRect.sizeDelta = new Vector2(180f, 24f);
        _autoFireLabel = autoGo.GetComponent<TextMeshProUGUI>();
        _autoFireLabel.text = "AUTO-FIRE";
        _autoFireLabel.fontSize = 13f;
        _autoFireLabel.color = new Color(0.45f, 1f, 0.55f, 0.9f);
        _autoFireLabel.alignment = TextAlignmentOptions.Center;
        _autoFireLabel.raycastTarget = false;
        _autoFireLabel.enabled = false;

        // Secondary 3rd-person Gun Bore Pipper (shown only in Follow Camera mode)
        GameObject boreGo = new GameObject("FollowGunBorePipper", typeof(RectTransform));
        boreGo.transform.SetParent(transform, false);
        _borePipperRoot = boreGo.GetComponent<RectTransform>();
        _borePipperRoot.sizeDelta = new Vector2(36f, 36f);
        _borePipperRoot.position = new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, 0f);

        GameObject boreRingGo = new GameObject("BoreRing", typeof(RectTransform), typeof(Image));
        boreRingGo.transform.SetParent(_borePipperRoot, false);
        RectTransform boreRingRect = boreRingGo.GetComponent<RectTransform>();
        boreRingRect.sizeDelta = new Vector2(26f, 26f);
        Image boreRingImg = boreRingGo.GetComponent<Image>();
        boreRingImg.sprite = ring;
        boreRingImg.color = new Color(1f, 0.92f, 0.45f, 0.72f);
        boreRingImg.raycastTarget = false;

        CreateTick(_borePipperRoot, "BoreCenter", solid, Vector2.zero, new Vector2(3f, 3f), 0f, new Color(1f, 0.92f, 0.45f, 0.9f));
        boreGo.SetActive(false);
    }

    private static Image CreateTick(RectTransform parent, string name, Sprite sprite, Vector2 pos, Vector2 size, float angleDeg, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchoredPosition = pos;
        rect.sizeDelta = size;
        rect.localRotation = Quaternion.Euler(0f, 0f, angleDeg);
        Image img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private static Sprite GetSolidSprite()
    {
        if (_solidSprite != null) return _solidSprite;
        Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        Color[] pixels = { Color.white, Color.white, Color.white, Color.white };
        tex.SetPixels(pixels);
        tex.Apply();
        _solidSprite = Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f));
        return _solidSprite;
    }

    private static Sprite GetRingSprite()
    {
        if (_ringSprite != null) return _ringSprite;
        const int size = 64;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        float center = (size - 1) * 0.5f;
        float outerR = size * 0.47f;
        float innerR = size * 0.38f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x - center;
                float dy = y - center;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float outerAlpha = Mathf.Clamp01(outerR - dist + 0.5f);
                float innerAlpha = Mathf.Clamp01(dist - innerR + 0.5f);
                float alpha = Mathf.Min(outerAlpha, innerAlpha);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }
        tex.Apply();
        _ringSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        return _ringSprite;
    }

    private static AudioClip CreateToneClip(string name, float startFreq, float endFreq, float duration)
    {
        const int sampleRate = 22050;
        int sampleCount = Mathf.Max(1, Mathf.RoundToInt(sampleRate * duration));
        float[] samples = new float[sampleCount];
        float phase = 0f;
        for (int i = 0; i < sampleCount; i++)
        {
            float t = i / (float)sampleCount;
            float freq = Mathf.Lerp(startFreq, endFreq, t);
            float envelope = Mathf.Sin(t * Mathf.PI);
            phase += 2f * Mathf.PI * freq / sampleRate;
            samples[i] = Mathf.Sin(phase) * envelope * 0.5f;
        }
        AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }
}

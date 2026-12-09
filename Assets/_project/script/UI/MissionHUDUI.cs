using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Displays the active mission objective banner and the Mission Complete / Failed results overlay with 1-3 Stars.
/// </summary>
public class MissionHUDUI : MonoBehaviour
{
    private RectTransform _bannerRoot;
    private TMP_Text _objectiveLabel;

    private GameObject _resultOverlay;
    private TMP_Text _resultHeader;
    private TMP_Text _resultTitle;
    private TMP_Text _resultStats;
    private Image[] _starImages;
    private GameObject _nextMissionBtn;
    private int _lastMissionNumber;

    private static Sprite _solidSprite;

    public void Initialize()
    {
        EnsureVisuals();
        SubscribeEvents(true);
        RefreshObjective();
    }

    private void OnEnable()
    {
        SubscribeEvents(true);
    }

    private void OnDisable()
    {
        SubscribeEvents(false);
    }

    private void SubscribeEvents(bool subscribe)
    {
        if (MissionManager.Instance == null) return;
        MissionManager.Instance.MissionStarted -= OnMissionStarted;
        MissionManager.Instance.MissionProgressUpdated -= RefreshObjective;
        MissionManager.Instance.MissionFinished -= OnMissionFinished;

        if (subscribe)
        {
            MissionManager.Instance.MissionStarted += OnMissionStarted;
            MissionManager.Instance.MissionProgressUpdated += RefreshObjective;
            MissionManager.Instance.MissionFinished += OnMissionFinished;
        }
    }

    private void LateUpdate()
    {
        if (_bannerRoot == null) return;
        bool showBanner = MissionManager.Instance != null &&
                          MissionManager.Instance.IsMissionActive &&
                          (GameManager.Instance == null || !GameManager.Instance.IsInStartMenu);
        if (_bannerRoot.gameObject.activeSelf != showBanner)
        {
            _bannerRoot.gameObject.SetActive(showBanner);
        }
    }

    private void OnMissionStarted(MissionDefinition def)
    {
        if (_resultOverlay != null) _resultOverlay.SetActive(false);
        RefreshObjective();
    }

    private void RefreshObjective()
    {
        if (_objectiveLabel == null || MissionManager.Instance == null) return;
        _objectiveLabel.text = MissionManager.Instance.GetObjectiveHudText();
    }

    private void OnMissionFinished(MissionResult result)
    {
        EnsureVisuals();
        if (UIManager.Instance != null) UIManager.Instance.HideTargetIndicators();
        transform.SetAsLastSibling();
        _lastMissionNumber = result.MissionNumber;
        _resultOverlay.SetActive(true);

        MissionDefinition def = MissionCatalog.Get(result.MissionNumber);
        _resultHeader.text = result.Victory ? "MISSION COMPLETE" : "MISSION FAILED";
        _resultHeader.color = result.Victory ? new Color(0.42f, 0.95f, 1f, 1f) : new Color(1f, 0.28f, 0.24f, 1f);
        _resultTitle.text = $"MISSION {result.MissionNumber}: {def.Title.ToUpperInvariant()}";

        int hullPct = Mathf.RoundToInt(result.HullPercent * 100f);
        _resultStats.text = $"{result.SummaryLine}\nTIME: {MissionManager.FormatTime(result.ElapsedSeconds)}   |   KILLS: {result.Kills}   |   HULL: {hullPct}%";

        Sprite filled = Resources.Load<Sprite>("UI/Menu_StarFilled");
        Sprite empty = Resources.Load<Sprite>("UI/Menu_StarEmpty");
        for (int i = 0; i < 3; i++)
        {
            bool earned = result.Victory && i < result.Stars;
            _starImages[i].sprite = earned ? (filled != null ? filled : GetSolidSprite()) : (empty != null ? empty : GetSolidSprite());
            _starImages[i].color = earned ? new Color(1f, 0.84f, 0.22f, 1f) : new Color(0.45f, 0.55f, 0.68f, 0.45f);
        }

        if (_nextMissionBtn != null)
        {
            _nextMissionBtn.SetActive(result.Victory && result.MissionNumber < MissionCatalog.Count);
        }
    }

    private void EnsureVisuals()
    {
        if (_bannerRoot != null) return;

        // Top-center compact objective banner
        GameObject bannerGo = new GameObject("MissionObjectiveBanner", typeof(RectTransform), typeof(Image));
        bannerGo.transform.SetParent(transform, false);
        _bannerRoot = bannerGo.GetComponent<RectTransform>();
        _bannerRoot.anchorMin = new Vector2(0.5f, 1f);
        _bannerRoot.anchorMax = new Vector2(0.5f, 1f);
        _bannerRoot.pivot = new Vector2(0.5f, 1f);
        _bannerRoot.anchoredPosition = new Vector2(0f, -64f);
        _bannerRoot.sizeDelta = new Vector2(560f, 34f);

        Image bannerBg = bannerGo.GetComponent<Image>();
        bannerBg.sprite = GetSolidSprite();
        bannerBg.color = new Color(0.04f, 0.09f, 0.16f, 0.72f);
        bannerBg.raycastTarget = false;

        Sprite missionIcon = Resources.Load<Sprite>("UI/Menu_MissionIcon");
        if (missionIcon != null)
        {
            GameObject icGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            icGo.transform.SetParent(_bannerRoot, false);
            RectTransform icRect = icGo.GetComponent<RectTransform>();
            icRect.anchorMin = new Vector2(0f, 0.5f);
            icRect.anchorMax = new Vector2(0f, 0.5f);
            icRect.pivot = new Vector2(0.5f, 0.5f);
            icRect.anchoredPosition = new Vector2(18f, 0f);
            icRect.sizeDelta = new Vector2(20f, 20f);
            Image icImg = icGo.GetComponent<Image>();
            icImg.sprite = missionIcon;
            icImg.color = new Color(0.45f, 0.92f, 1f, 0.95f);
            icImg.raycastTarget = false;
        }

        _objectiveLabel = CreateText(_bannerRoot, "ObjectiveText", "MISSION", 14f, FontStyles.Bold,
            new Vector2(0.5f, 0.5f), new Vector2(12f, 0f), new Vector2(520f, 30f), TextAlignmentOptions.Center, Color.white);
        _objectiveLabel.textWrappingMode = TextWrappingModes.NoWrap;
        _objectiveLabel.overflowMode = TextOverflowModes.Ellipsis;
        _bannerRoot.gameObject.SetActive(false);

        // Results Overlay
        _resultOverlay = new GameObject("MissionResultOverlay", typeof(RectTransform), typeof(Image));
        _resultOverlay.transform.SetParent(transform, false);
        RectTransform ovRect = _resultOverlay.GetComponent<RectTransform>();
        ovRect.anchorMin = Vector2.zero;
        ovRect.anchorMax = Vector2.one;
        ovRect.offsetMin = Vector2.zero;
        ovRect.offsetMax = Vector2.zero;
        Image ovBg = _resultOverlay.GetComponent<Image>();
        ovBg.sprite = GetSolidSprite();
        ovBg.color = new Color(0.02f, 0.04f, 0.08f, 0.82f);

        GameObject cardGo = new GameObject("ResultCard", typeof(RectTransform), typeof(Image));
        cardGo.transform.SetParent(ovRect, false);
        RectTransform cardRect = cardGo.GetComponent<RectTransform>();
        cardRect.anchorMin = new Vector2(0.5f, 0.5f);
        cardRect.anchorMax = new Vector2(0.5f, 0.5f);
        cardRect.pivot = new Vector2(0.5f, 0.5f);
        cardRect.sizeDelta = new Vector2(540f, 390f);
        Image cardBg = cardGo.GetComponent<Image>();
        cardBg.sprite = GetSolidSprite();
        cardBg.color = new Color(0.06f, 0.1f, 0.17f, 0.96f);

        _resultHeader = CreateText(cardRect, "Header", "MISSION COMPLETE", 30f, FontStyles.Bold,
            new Vector2(0.5f, 1f), new Vector2(0f, -38f), new Vector2(480f, 44f), TextAlignmentOptions.Center, Color.cyan);
        _resultTitle = CreateText(cardRect, "Title", "MISSION 1", 18f, FontStyles.Bold,
            new Vector2(0.5f, 1f), new Vector2(0f, -76f), new Vector2(480f, 30f), TextAlignmentOptions.Center, Color.white);

        _starImages = new Image[3];
        for (int i = 0; i < 3; i++)
        {
            GameObject starGo = new GameObject($"Star_{i}", typeof(RectTransform), typeof(Image));
            starGo.transform.SetParent(cardRect, false);
            RectTransform sRect = starGo.GetComponent<RectTransform>();
            sRect.anchorMin = new Vector2(0.5f, 1f);
            sRect.anchorMax = new Vector2(0.5f, 1f);
            sRect.pivot = new Vector2(0.5f, 0.5f);
            sRect.anchoredPosition = new Vector2((i - 1) * 68f, -138f);
            sRect.sizeDelta = new Vector2(54f, 54f);
            _starImages[i] = starGo.GetComponent<Image>();
            _starImages[i].preserveAspect = true;
            _starImages[i].raycastTarget = false;
        }

        _resultStats = CreateText(cardRect, "Stats", "", 16f, FontStyles.Normal,
            new Vector2(0.5f, 0.5f), new Vector2(0f, -24f), new Vector2(480f, 70f), TextAlignmentOptions.Center, new Color(0.85f, 0.92f, 1f, 0.95f));

        _nextMissionBtn = CreateButton(cardRect, "NextBtn", "NEXT MISSION", new Vector2(0.5f, 0f), new Vector2(150f, 48f), new Vector2(165f, 48f),
            new Color(0.14f, 0.55f, 0.78f, 0.95f), () =>
            {
                CampaignProgress.PendingMissionNumber = Mathf.Min(MissionCatalog.Count, _lastMissionNumber + 1);
                ReloadCurrentScene();
            });

        CreateButton(cardRect, "RetryBtn", "RETRY", new Vector2(0.5f, 0f), new Vector2(0f, 48f), new Vector2(125f, 48f),
            new Color(0.2f, 0.28f, 0.4f, 0.95f), () =>
            {
                CampaignProgress.PendingMissionNumber = _lastMissionNumber;
                ReloadCurrentScene();
            });

        CreateButton(cardRect, "MenuBtn", "MENU", new Vector2(0.5f, 0f), new Vector2(-150f, 48f), new Vector2(125f, 48f),
            new Color(0.3f, 0.16f, 0.2f, 0.95f), () =>
            {
                CampaignProgress.PendingMissionNumber = 0;
                Time.timeScale = 1f;
                SceneManager.LoadScene(0);
            });

        _resultOverlay.SetActive(false);
    }

    private static void ReloadCurrentScene()
    {
        Time.timeScale = 1f;
        // Never use GetActiveScene().buildIndex because SetActiveScene switches to additive Mission_XX scenes.
        if (SceneUtility.GetBuildIndexByScenePath("Assets/_project/Scenes/Main.unity") >= 0)
        {
            SceneManager.LoadScene("Main");
            return;
        }
        SceneManager.LoadScene(SceneManager.sceneCountInBuildSettings > 1 ? 1 : 0);
    }

    private static GameObject CreateButton(RectTransform parent, string name, string label, Vector2 anchor, Vector2 pos, Vector2 size, Color color, System.Action onClick)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = pos;
        rect.sizeDelta = size;
        Image img = go.GetComponent<Image>();
        img.sprite = GetSolidSprite();
        img.color = color;
        Button btn = go.GetComponent<Button>();
        btn.targetGraphic = img;
        btn.onClick.AddListener(() => onClick?.Invoke());
        CreateText(rect, "Label", label, 15f, FontStyles.Bold, new Vector2(0.5f, 0.5f), Vector2.zero, size, TextAlignmentOptions.Center, Color.white);
        return go;
    }

    private static TMP_Text CreateText(RectTransform parent, string name, string text, float size, FontStyles style, Vector2 anchor, Vector2 pos, Vector2 boxSize, TextAlignmentOptions align, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = pos;
        rect.sizeDelta = boxSize;
        TMP_Text tmp = go.GetComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = size;
        tmp.fontStyle = style;
        tmp.alignment = align;
        tmp.color = color;
        tmp.raycastTarget = false;
        return tmp;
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
}

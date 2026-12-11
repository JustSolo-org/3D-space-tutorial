using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class CampaignProgressTests
{
    private const string KeyHighestUnlocked = "CMP_HighestUnlocked";
    private const string KeyMissionStarsPrefix = "CMP_Stars_";

    private bool _hadHighestKey;
    private int _savedHighest;
    private readonly Dictionary<int, int?> _savedStars = new Dictionary<int, int?>();

    [SetUp]
    public void SetUp()
    {
        _hadHighestKey = PlayerPrefs.HasKey(KeyHighestUnlocked);
        _savedHighest = PlayerPrefs.GetInt(KeyHighestUnlocked, 1);
        _savedStars.Clear();

        for (int i = 1; i <= MissionCatalog.Count; i++)
        {
            string key = KeyMissionStarsPrefix + i;
            _savedStars[i] = PlayerPrefs.HasKey(key) ? PlayerPrefs.GetInt(key) : (int?)null;
            PlayerPrefs.DeleteKey(key);
        }
        PlayerPrefs.DeleteKey(KeyHighestUnlocked);
    }

    [TearDown]
    public void TearDown()
    {
        if (_hadHighestKey)
        {
            PlayerPrefs.SetInt(KeyHighestUnlocked, _savedHighest);
        }
        else
        {
            PlayerPrefs.DeleteKey(KeyHighestUnlocked);
        }

        foreach (var kvp in _savedStars)
        {
            string key = KeyMissionStarsPrefix + kvp.Key;
            if (kvp.Value.HasValue)
            {
                PlayerPrefs.SetInt(key, kvp.Value.Value);
            }
            else
            {
                PlayerPrefs.DeleteKey(key);
            }
        }
        PlayerPrefs.Save();
    }

    [Test]
    public void InitialProgress_OnlyMission1IsUnlocked()
    {
        Assert.That(CampaignProgress.HighestUnlockedMission, Is.EqualTo(1));
        Assert.That(CampaignProgress.IsUnlocked(1), Is.True);
        Assert.That(CampaignProgress.IsUnlocked(2), Is.False);
        Assert.That(CampaignProgress.IsUnlocked(11), Is.False);
        Assert.That(CampaignProgress.IsUnlocked(12), Is.False);
    }

    [Test]
    public void RecordVictory_UnlocksNextMission_AndKeepsHighestStarRating()
    {
        CampaignProgress.RecordVictory(1, 3);

        Assert.That(CampaignProgress.HighestUnlockedMission, Is.EqualTo(2));
        Assert.That(CampaignProgress.IsUnlocked(2), Is.True);
        Assert.That(CampaignProgress.GetStars(1), Is.EqualTo(3));

        // Lower subsequent score must not overwrite 3 stars.
        CampaignProgress.RecordVictory(1, 1);
        Assert.That(CampaignProgress.GetStars(1), Is.EqualTo(3));
    }

    [Test]
    public void MissionCatalog_Has12Missions_WithValidScenesAndWaves()
    {
        Assert.That(MissionCatalog.All.Count, Is.EqualTo(12));
        for (int i = 1; i <= MissionCatalog.Count; i++)
        {
            MissionDefinition def = MissionCatalog.Get(i);
            Assert.That(def.MissionNumber, Is.EqualTo(i));
            Assert.That(def.SceneName, Is.Not.Null.And.Not.Empty);
            Assert.That(def.Waves, Is.Not.Null.And.Not.Empty);
        }
    }
}

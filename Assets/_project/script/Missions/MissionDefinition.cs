using System;
using System.Collections.Generic;
using UnityEngine;

public enum MissionObjectiveType
{
    EliminateWaves,
    SurviveTimer,
    ClearTargetsAndEnemies,
    BossShowdown,
    DefendStructure,
    EscortConvoy
}

[Serializable]
public class MissionWave
{
    public string Label;
    public int EnemyCount;
    public int MaxSimultaneous;
    public float HealthScale = 1f;
    public float ShieldScale = 1f;
    public float MinSpawnRange = 550f;
    public float MaxSpawnRange = 1400f;
    public bool IsBoss;
}

[Serializable]
public class MissionDefinition
{
    public int MissionNumber;
    public string ActLabel;
    public string Title;
    public string Briefing;
    public string SceneName;
    public MissionObjectiveType ObjectiveType;
    public float TimeLimitSeconds;   // 0 = no fail timer
    public float SurviveSeconds;     // For SurviveTimer
    public int TargetAsteroidsCount; // For ClearTargetsAndEnemies
    public int ExtraAsteroidsToSpawn;
    public float ParTimeSeconds;
    public int BonusKillsRequired;
    public List<MissionWave> Waves = new List<MissionWave>();

    public int TotalEnemyCount
    {
        get
        {
            int sum = 0;
            if (Waves == null) return 0;
            for (int i = 0; i < Waves.Count; i++)
            {
                sum += Mathf.Max(0, Waves[i].EnemyCount);
            }
            return sum;
        }
    }
}

public struct MissionResult
{
    public int MissionNumber;
    public bool Victory;
    public int Stars;
    public float ElapsedSeconds;
    public int Kills;
    public float HullPercent;
    public string SummaryLine;
}

public static class CampaignProgress
{
    private const string KeyHighestUnlocked = "CMP_HighestUnlocked";
    private const string KeyMissionStarsPrefix = "CMP_Stars_";

    /// <summary>
    /// Set before reloading the scene to auto-launch a specific mission (1..10). 0 = open Start Menu.
    /// </summary>
    public static int PendingMissionNumber { get; set; }

    public static int HighestUnlockedMission
    {
        get => Mathf.Clamp(PlayerPrefs.GetInt(KeyHighestUnlocked, 1), 1, MissionCatalog.Count);
        set
        {
            int clamped = Mathf.Clamp(value, 1, MissionCatalog.Count);
            if (clamped > HighestUnlockedMission)
            {
                PlayerPrefs.SetInt(KeyHighestUnlocked, clamped);
                PlayerPrefs.Save();
            }
        }
    }

    public static bool IsUnlocked(int missionNumber)
    {
        return missionNumber <= 1 || missionNumber >= 11 || missionNumber <= HighestUnlockedMission;
    }

    public static int GetStars(int missionNumber)
    {
        return Mathf.Clamp(PlayerPrefs.GetInt(KeyMissionStarsPrefix + missionNumber, 0), 0, 3);
    }

    public static void RecordVictory(int missionNumber, int stars)
    {
        int prev = GetStars(missionNumber);
        if (stars > prev)
        {
            PlayerPrefs.SetInt(KeyMissionStarsPrefix + missionNumber, Mathf.Clamp(stars, 1, 3));
        }

        if (missionNumber < MissionCatalog.Count)
        {
            HighestUnlockedMission = missionNumber + 1;
        }
        PlayerPrefs.Save();
    }

    public static int TotalStarsEarned
    {
        get
        {
            int total = 0;
            for (int i = 1; i <= MissionCatalog.Count; i++)
            {
                total += GetStars(i);
            }
            return total;
        }
    }
}

public static class MissionCatalog
{
    public const int Count = 12;
    private static List<MissionDefinition> _missions;

    public static IReadOnlyList<MissionDefinition> All => _missions ??= BuildCatalog();

    public static MissionDefinition Get(int missionNumber)
    {
        int idx = Mathf.Clamp(missionNumber - 1, 0, All.Count - 1);
        return All[idx];
    }

    private static List<MissionDefinition> BuildCatalog()
    {
        return new List<MissionDefinition>
        {
            // ACT I — Flight School & Border Patrol
            new MissionDefinition
            {
                MissionNumber = 1,
                ActLabel = "ACT I",
                Title = "First Sortie",
                Briefing = "Destroy 2 Scout Fighters. Practice pointer aim, WEP boost, and blaster heat control.",
                SceneName = "Mission_01",
                ObjectiveType = MissionObjectiveType.EliminateWaves,
                ParTimeSeconds = 120f,
                Waves = new List<MissionWave>
                {
                    new MissionWave { Label = "Scout Patrol", EnemyCount = 2, MaxSimultaneous = 1, HealthScale = 0.75f, ShieldScale = 0.7f, MinSpawnRange = 480f, MaxSpawnRange = 950f }
                }
            },
            new MissionDefinition
            {
                MissionNumber = 2,
                ActLabel = "ACT I",
                Title = "Missile Lock",
                Briefing = "Destroy 3 Enemy Fighters at long range. Use Zoom and hold targets in your seeker cone for 0.8s.",
                SceneName = "Mission_02",
                ObjectiveType = MissionObjectiveType.EliminateWaves,
                ParTimeSeconds = 150f,
                Waves = new List<MissionWave>
                {
                    new MissionWave { Label = "Long-Range Contacts", EnemyCount = 3, MaxSimultaneous = 1, HealthScale = 0.9f, ShieldScale = 0.9f, MinSpawnRange = 800f, MaxSpawnRange = 1400f }
                }
            },
            new MissionDefinition
            {
                MissionNumber = 3,
                ActLabel = "ACT I",
                Title = "Debris Field",
                Briefing = "Clear 3 Fighters inside a dense asteroid belt. Use Roll to bank cleanly around rocks.",
                SceneName = "Mission_03",
                ObjectiveType = MissionObjectiveType.EliminateWaves,
                ExtraAsteroidsToSpawn = 14,
                ParTimeSeconds = 165f,
                Waves = new List<MissionWave>
                {
                    new MissionWave { Label = "Belt Raiders", EnemyCount = 3, MaxSimultaneous = 2, HealthScale = 1f, ShieldScale = 1f, MinSpawnRange = 550f, MaxSpawnRange = 1150f }
                }
            },

            // ACT II — Sector Defense & Escalation
            new MissionDefinition
            {
                MissionNumber = 4,
                ActLabel = "ACT II",
                Title = "Two-Ship Intercept",
                Briefing = "Eliminate 2 waves of 2 simultaneous Fighters. Watch your corner radar for flanking passes.",
                SceneName = "Mission_04",
                ObjectiveType = MissionObjectiveType.EliminateWaves,
                ParTimeSeconds = 180f,
                Waves = new List<MissionWave>
                {
                    new MissionWave { Label = "Wave 1: Wing Pair", EnemyCount = 2, MaxSimultaneous = 2, HealthScale = 1f, ShieldScale = 1f, MinSpawnRange = 650f, MaxSpawnRange = 1300f },
                    new MissionWave { Label = "Wave 2: Intercept Pair", EnemyCount = 2, MaxSimultaneous = 2, HealthScale = 1.1f, ShieldScale = 1.1f, MinSpawnRange = 650f, MaxSpawnRange = 1300f }
                }
            },
            new MissionDefinition
            {
                MissionNumber = 5,
                ActLabel = "ACT II",
                Title = "Hold the Line",
                Briefing = "Survive 90 seconds against continuous enemy reinforcements. Score 4+ kills for 3 stars.",
                SceneName = "Mission_05",
                ObjectiveType = MissionObjectiveType.SurviveTimer,
                SurviveSeconds = 90f,
                BonusKillsRequired = 4,
                ParTimeSeconds = 90f,
                Waves = new List<MissionWave>
                {
                    new MissionWave { Label = "Relentless Assault", EnemyCount = 99, MaxSimultaneous = 2, HealthScale = 1f, ShieldScale = 1f, MinSpawnRange = 550f, MaxSpawnRange = 1200f }
                }
            },
            new MissionDefinition
            {
                MissionNumber = 6,
                ActLabel = "ACT II",
                Title = "Shatter Zone",
                Briefing = "Destroy 6 marked Target Asteroids while fending off 3 ambush Fighters.",
                SceneName = "Mission_06",
                ObjectiveType = MissionObjectiveType.ClearTargetsAndEnemies,
                TargetAsteroidsCount = 6,
                ExtraAsteroidsToSpawn = 10,
                ParTimeSeconds = 210f,
                Waves = new List<MissionWave>
                {
                    new MissionWave { Label = "Ambush Flight", EnemyCount = 3, MaxSimultaneous = 2, HealthScale = 1.1f, ShieldScale = 1f, MinSpawnRange = 600f, MaxSpawnRange = 1250f }
                }
            },
            new MissionDefinition
            {
                MissionNumber = 7,
                ActLabel = "ACT II",
                Title = "Heavy Interceptor",
                Briefing = "Destroy 1 Armored Interceptor (2.5x hull & shields) and its 2 Escort Fighters.",
                SceneName = "Mission_07",
                ObjectiveType = MissionObjectiveType.EliminateWaves,
                ParTimeSeconds = 210f,
                Waves = new List<MissionWave>
                {
                    new MissionWave { Label = "Escort Screen", EnemyCount = 2, MaxSimultaneous = 2, HealthScale = 1.1f, ShieldScale = 1.1f, MinSpawnRange = 650f, MaxSpawnRange = 1300f },
                    new MissionWave { Label = "Armored Interceptor", EnemyCount = 1, MaxSimultaneous = 1, HealthScale = 2.5f, ShieldScale = 2.5f, MinSpawnRange = 750f, MaxSpawnRange = 1350f, IsBoss = true }
                }
            },

            // ACT III — Strike Force & Final Showdown
            new MissionDefinition
            {
                MissionNumber = 8,
                ActLabel = "ACT III",
                Title = "Furball",
                Briefing = "Eliminate 6 Fighters across 2 heavy waves (up to 3 simultaneous attackers).",
                SceneName = "Mission_08",
                ObjectiveType = MissionObjectiveType.EliminateWaves,
                ParTimeSeconds = 220f,
                Waves = new List<MissionWave>
                {
                    new MissionWave { Label = "Wave 1: Vanguard", EnemyCount = 3, MaxSimultaneous = 2, HealthScale = 1.2f, ShieldScale = 1.2f, MinSpawnRange = 600f, MaxSpawnRange = 1300f },
                    new MissionWave { Label = "Wave 2: Furball", EnemyCount = 3, MaxSimultaneous = 3, HealthScale = 1.25f, ShieldScale = 1.25f, MinSpawnRange = 600f, MaxSpawnRange = 1350f }
                }
            },
            new MissionDefinition
            {
                MissionNumber = 9,
                ActLabel = "ACT III",
                Title = "Blackout Gauntlet",
                Briefing = "Defeat 4 Veteran Fighters within 3:00. High-speed engagement under strict time pressure.",
                SceneName = "Mission_09",
                ObjectiveType = MissionObjectiveType.EliminateWaves,
                TimeLimitSeconds = 180f,
                ParTimeSeconds = 140f,
                Waves = new List<MissionWave>
                {
                    new MissionWave { Label = "Veteran Flight", EnemyCount = 4, MaxSimultaneous = 2, HealthScale = 1.5f, ShieldScale = 1.5f, MinSpawnRange = 550f, MaxSpawnRange = 1150f }
                }
            },
            new MissionDefinition
            {
                MissionNumber = 10,
                ActLabel = "ACT III",
                Title = "Operation Starfall",
                Briefing = "3-Stage Finale: Break the Escort Screen, defeat Veteran Guards, and destroy the Command Gunship.",
                SceneName = "Mission_10",
                ObjectiveType = MissionObjectiveType.BossShowdown,
                ParTimeSeconds = 300f,
                Waves = new List<MissionWave>
                {
                    new MissionWave { Label = "Stage 1: Escort Screen", EnemyCount = 3, MaxSimultaneous = 2, HealthScale = 1.2f, ShieldScale = 1.2f, MinSpawnRange = 650f, MaxSpawnRange = 1300f },
                    new MissionWave { Label = "Stage 2: Veteran Guard", EnemyCount = 2, MaxSimultaneous = 2, HealthScale = 1.5f, ShieldScale = 1.5f, MinSpawnRange = 650f, MaxSpawnRange = 1300f },
                    new MissionWave { Label = "Stage 3: Command Gunship", EnemyCount = 1, MaxSimultaneous = 1, HealthScale = 4.0f, ShieldScale = 4.0f, MinSpawnRange = 800f, MaxSpawnRange = 1350f, IsBoss = true }
                }
            },

            // ACT IV — Deep Orbit Defense & Escort
            new MissionDefinition
            {
                MissionNumber = 11,
                ActLabel = "ACT IV",
                Title = "Orbital Bastion",
                Briefing = "Defend Orbital Hub Alpha from 3 Raider strike waves. Keep the space station shields & core intact!",
                SceneName = "Mission_11",
                ObjectiveType = MissionObjectiveType.DefendStructure,
                ParTimeSeconds = 260f,
                Waves = new List<MissionWave>
                {
                    new MissionWave { Label = "Wave 1: Vanguard", EnemyCount = 3, MaxSimultaneous = 2, HealthScale = 1.0f, ShieldScale = 1.0f, MinSpawnRange = 650f, MaxSpawnRange = 1100f },
                    new MissionWave { Label = "Wave 2: Heavy Raiders", EnemyCount = 4, MaxSimultaneous = 3, HealthScale = 1.25f, ShieldScale = 1.2f, MinSpawnRange = 700f, MaxSpawnRange = 1200f },
                    new MissionWave { Label = "Wave 3: Strike Leader", EnemyCount = 3, MaxSimultaneous = 3, HealthScale = 1.6f, ShieldScale = 1.6f, MinSpawnRange = 750f, MaxSpawnRange = 1300f, IsBoss = true }
                }
            },
            new MissionDefinition
            {
                MissionNumber = 12,
                ActLabel = "ACT IV",
                Title = "Iron Lifeline",
                Briefing = "Escort HMS Aegis Freighter through the Warp Gate Megastructure while intercepting Raider ambushes!",
                SceneName = "Mission_12",
                ObjectiveType = MissionObjectiveType.EscortConvoy,
                ParTimeSeconds = 240f,
                Waves = new List<MissionWave>
                {
                    new MissionWave { Label = "Ambush 1: Flankers", EnemyCount = 3, MaxSimultaneous = 2, HealthScale = 1.0f, ShieldScale = 1.0f, MinSpawnRange = 600f, MaxSpawnRange = 1050f },
                    new MissionWave { Label = "Ambush 2: Gate Siege", EnemyCount = 4, MaxSimultaneous = 3, HealthScale = 1.3f, ShieldScale = 1.25f, MinSpawnRange = 650f, MaxSpawnRange = 1150f },
                    new MissionWave { Label = "Ambush 3: Final Intercept", EnemyCount = 3, MaxSimultaneous = 3, HealthScale = 1.5f, ShieldScale = 1.5f, MinSpawnRange = 700f, MaxSpawnRange = 1200f }
                }
            }
        };
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace EndlessCrowd
{
    /// <summary>
    /// Three missions at a time, saved in PlayerPrefs. Each run's summary advances them; a finished mission pays
    /// coins and is replaced by a new one with a different goal. Targets step up every few completed missions.
    /// </summary>
    public sealed class MissionBoard
    {
        public const int Slots = 3;
        const string SlotKey = "EndlessCrowd.Mission.";
        const string DoneKey = "EndlessCrowd.MissionsDone";

        public struct Mission
        {
            public int Template, Tier, Progress, Target;
            public MissionGoal Goal;
            public bool Valid => Target > 0;
        }

        readonly MetaTuning meta;
        readonly Mission[] slots = new Mission[Slots];
        readonly List<string> completed = new(Slots);

        public MissionBoard(MetaTuning meta)
        {
            this.meta = meta;
            for (int i = 0; i < Slots; i++)
            {
                slots[i] = Load(i);
                if (!slots[i].Valid) Assign(i);
            }
        }

        public Mission this[int slot] => slots[slot];
        /// <summary>Labels of the missions completed by the last evaluated run.</summary>
        public IReadOnlyList<string> Completed => completed;

        public int Evaluate(in RunSummary run)
        {
            completed.Clear();
            int reward = 0;
            for (int i = 0; i < Slots; i++)
            {
                var m = slots[i];
                m.Progress = m.Goal switch
                {
                    MissionGoal.RunDistance => Mathf.Max(m.Progress, run.Meters),
                    MissionGoal.CoinsInRun => Mathf.Max(m.Progress, run.Coins),
                    MissionGoal.TripChain => Mathf.Max(m.Progress, run.BestChain),
                    MissionGoal.TripTotal => m.Progress + run.Trips,
                    MissionGoal.DodgeTotal => m.Progress + run.Dodges,
                    MissionGoal.PowerupTotal => m.Progress + run.Powerups,
                    MissionGoal.CoinsTotal => m.Progress + run.Coins,
                    _ => m.Progress,
                };
                if (m.Progress >= m.Target)
                {
                    int pay = meta.MissionReward(m.Tier);
                    reward += pay;
                    completed.Add($"{Label(m)}  +{pay}");
                    PlayerPrefs.SetInt(DoneKey, PlayerPrefs.GetInt(DoneKey) + 1);
                    Assign(i);
                }
                else
                {
                    slots[i] = m;
                    Save(i);
                }
            }
            PlayerPrefs.Save();
            return reward;
        }

        public static string Label(in Mission m) => m.Goal switch
        {
            MissionGoal.RunDistance when m.Target == Track.CanyonStart => $"Reach the canyon ({m.Target} m)",
            MissionGoal.RunDistance when m.Target == Track.OrchardStart => $"Reach the orchard ({m.Target} m)",
            MissionGoal.RunDistance => $"Run {m.Target} m in one run",
            MissionGoal.CoinsInRun => $"Collect {m.Target} coins in one run",
            MissionGoal.TripChain => $"Trip {m.Target} chasers in a row",
            MissionGoal.TripTotal => $"Trip {m.Target} chasers",
            MissionGoal.DodgeTotal => $"Dodge {m.Target} dives",
            MissionGoal.PowerupTotal => $"Grab {m.Target} power-ups",
            MissionGoal.CoinsTotal => $"Collect {m.Target} coins",
            _ => "",
        };

        /// <summary>Shows progress only where it adds up across runs; one-run goals show the best so far.</summary>
        public static string ProgressText(in Mission m) => $"{Mathf.Min(m.Progress, m.Target)}/{m.Target}";

        void Assign(int slot)
        {
            int tier = PlayerPrefs.GetInt(DoneKey) / Mathf.Max(1, meta.MissionsPerTier);
            // A goal not already on the board.
            int pick = Random.Range(0, meta.Missions.Length);
            for (int tries = 0; tries < meta.Missions.Length && OnBoard(pick, slot); tries++)
                pick = (pick + 1) % meta.Missions.Length;
            var template = meta.Missions[pick];
            int t = Mathf.Min(tier, template.Targets.Length - 1);
            slots[slot] = new Mission { Template = pick, Tier = t, Goal = template.Goal, Target = template.Targets[t], Progress = 0 };
            Save(slot);
        }

        bool OnBoard(int template, int except)
        {
            for (int i = 0; i < Slots; i++)
                if (i != except && slots[i].Valid && slots[i].Template == template) return true;
            return false;
        }

        Mission Load(int slot)
        {
            string raw = PlayerPrefs.GetString(SlotKey + slot);
            var parts = raw.Split(',');
            if (parts.Length != 3 || !int.TryParse(parts[0], out int template) || !int.TryParse(parts[1], out int tier)
                || !int.TryParse(parts[2], out int progress) || template < 0 || template >= meta.Missions.Length)
                return default;
            var t = meta.Missions[template];
            tier = Mathf.Clamp(tier, 0, t.Targets.Length - 1);
            return new Mission { Template = template, Tier = tier, Goal = t.Goal, Target = t.Targets[tier], Progress = progress };
        }

        void Save(int slot)
        {
            var m = slots[slot];
            PlayerPrefs.SetString(SlotKey + slot, $"{m.Template},{m.Tier},{m.Progress}");
        }
    }
}

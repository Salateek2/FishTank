using System;
using System.Collections.Generic;

namespace FishTank
{
    public enum MissionKind
    {
        EatFish,
        EatSchoolers,
        EatPuffer,
        ReachCombo,
        StartFrenzy,
        FrenzyGiants,
        DodgeLunges,
        CollectTreasure,
        DiscoverZones,
        LevelUp
    }

    /// <summary>Bonus handed out by chests and finished missions.</summary>
    public enum PowerUp { Shield, Magnet, Rush }

    public class Mission
    {
        public MissionKind kind;
        public string title;
        public int goal;
        public int progress;
        public int points;
        public PowerUp reward;

        public bool Done => progress >= goal;
        public float Progress01 => goal > 0 ? Math.Min(1f, progress / (float)goal) : 1f;
    }

    /// <summary>
    /// Three short goals at a time. The game reports what the player does; a finished mission pays
    /// out and is replaced by a new, slightly harder one.
    /// </summary>
    public class Missions
    {
        public const int Slots = 3;

        public readonly Mission[] Active = new Mission[Slots];
        public int Completed { get; private set; }

        readonly Func<MissionKind, bool> available;
        readonly Action<Mission> onCompleted;
        readonly Random random = new Random();

        /// <param name="available">Whether a kind of mission can be done right now (e.g. treasure is left).</param>
        /// <param name="onCompleted">Called once for each mission as it is finished.</param>
        public Missions(Func<MissionKind, bool> available, Action<Mission> onCompleted)
        {
            this.available = available;
            this.onCompleted = onCompleted;
            for (int i = 0; i < Slots; i++) Active[i] = Create();
        }

        /// <summary>Something countable happened, e.g. a fish was eaten.</summary>
        public void Report(MissionKind kind, int amount = 1)
        {
            for (int i = 0; i < Slots; i++)
            {
                Mission m = Active[i];
                if (m == null || m.kind != kind || m.Done) continue;
                m.progress = Math.Min(m.goal, m.progress + amount);
                if (m.Done) Finish(i);
            }
        }

        /// <summary>For goals that are a level to reach rather than a count, e.g. the combo multiplier.</summary>
        public void ReportBest(MissionKind kind, int value)
        {
            for (int i = 0; i < Slots; i++)
            {
                Mission m = Active[i];
                if (m == null || m.kind != kind || m.Done) continue;
                m.progress = Math.Min(m.goal, Math.Max(m.progress, value));
                if (m.Done) Finish(i);
            }
        }

        void Finish(int slot)
        {
            Mission done = Active[slot];
            Completed++;
            Active[slot] = Create(done.kind);
            onCompleted?.Invoke(done);
        }

        Mission Create(MissionKind? justDone = null)
        {
            // Any kind that is possible right now, is not already on the list and was not just done.
            var choices = new List<MissionKind>();
            foreach (MissionKind kind in Enum.GetValues(typeof(MissionKind)))
            {
                if (justDone.HasValue && justDone.Value == kind) continue;
                if (IsActive(kind) || !available(kind)) continue;
                choices.Add(kind);
            }

            MissionKind pick = choices.Count > 0 ? choices[random.Next(choices.Count)] : MissionKind.EatFish;
            return Build(pick, Completed / Slots);
        }

        bool IsActive(MissionKind kind)
        {
            foreach (Mission m in Active)
                if (m != null && m.kind == kind && !m.Done) return true;
            return false;
        }

        // "tier" goes up by one for every three missions finished, and the goals grow with it.
        Mission Build(MissionKind kind, int tier)
        {
            var m = new Mission { kind = kind, reward = (PowerUp)random.Next(3) };
            switch (kind)
            {
                case MissionKind.EatFish:
                    m.goal = Math.Min(30, 10 + 5 * tier);
                    m.title = "Eat " + m.goal + " fish";
                    m.points = 150;
                    break;
                case MissionKind.EatSchoolers:
                    m.goal = Math.Min(15, 5 + 2 * tier);
                    m.title = "Eat " + m.goal + " fish from a school";
                    m.points = 200;
                    break;
                case MissionKind.EatPuffer:
                    m.goal = tier >= 2 ? 2 : 1;
                    m.title = m.goal > 1 ? "Catch " + m.goal + " puffers off guard" : "Catch a puffer off guard";
                    m.points = 300;
                    break;
                case MissionKind.ReachCombo:
                    m.goal = Math.Min(8, 4 + tier);
                    m.title = "Reach a x" + m.goal + " combo";
                    m.points = 200;
                    break;
                case MissionKind.StartFrenzy:
                    m.goal = 1;
                    m.title = "Start a feeding frenzy";
                    m.points = 250;
                    break;
                case MissionKind.FrenzyGiants:
                    m.goal = Math.Min(6, 2 + tier);
                    m.title = "Eat " + m.goal + " bigger fish in a frenzy";
                    m.points = 400;
                    break;
                case MissionKind.DodgeLunges:
                    m.goal = Math.Min(6, 2 + tier);
                    m.title = "Dodge " + m.goal + " lunges";
                    m.points = 250;
                    break;
                case MissionKind.CollectTreasure:
                    m.goal = 3;
                    m.title = "Collect 3 treasures";
                    m.points = 200;
                    break;
                case MissionKind.DiscoverZones:
                    m.goal = 1;
                    m.title = "Discover a new zone";
                    m.points = 200;
                    break;
                default:
                    m.goal = 1;
                    m.title = "Grow to the next level";
                    m.points = 300;
                    break;
            }

            m.points += 50 * tier;
            return m;
        }
    }
}

using System.Collections.Generic;
using Football.Core.Domain;
using Football.Core.MatchCore;

namespace Football.Game
{
    /// <summary>Lectura del banco durante la pausa. Las propuestas nunca modifican el partido.</summary>
    internal static class CoachChoices
    {
        internal struct Option
        {
            internal MatchPlayer Player;
            internal int Bench;
            internal bool Pending;
        }

        // Solo puestos naturales o cercanos según la misma escala que usa el armado del once.
        private static readonly int Compatible = TeamBuilder.Penalty(Position.CenterBack, Position.DefensiveMidfielder);

        internal static List<Option> Get(MatchEngine engine, int limit)
        {
            TeamState team = engine.Teams[0];
            RulesConfig rules = engine.Config.Rules;
            var choices = new List<Option>(limit);
            var available = new List<MatchPlayer>();
            foreach (MatchPlayer p in team.Players)
            {
                if (p.SentOff) continue;
                int incoming = engine.PendingBench(0, p.Index);
                if (incoming >= 0)
                {
                    choices.Add(new Option { Player = p, Bench = incoming, Pending = true });
                }
                else if (!p.IsKeeper || p.Injured)
                {
                    available.Add(p);
                }
            }

            // Los pedidos del usuario siempre se pueden deshacer, aunque no queden cupos.
            int room = engine.SubstitutionsLeft(0);
            if (!engine.InHalfTimeBreak && engine.WindowsLeft(0) <= 0 && choices.Count == 0) room = 0;
            available.Sort((a, b) =>
            {
                int order = Priority(a, rules).CompareTo(Priority(b, rules));
                if (order == 0) order = a.Stamina.CompareTo(b.Stamina);
                return order != 0 ? order : a.Index.CompareTo(b.Index);
            });
            var reserved = new HashSet<int>();
            foreach (MatchPlayer p in available)
            {
                if (choices.Count >= limit) break;
                bool rest = p.Injured || p.Yellows > 0 || p.Stamina < rules.AiSubstitutionStamina ||
                    (engine.Minute >= rules.AiRotationMinute && p.MinuteOn < rules.AiRotationMinute);
                int bench = rest && room > 0 ? Replacement(engine, p, reserved) : -1;
                if (bench >= 0)
                {
                    reserved.Add(bench);
                    room--;
                }
                choices.Add(new Option { Player = p, Bench = bench });
            }
            return choices;
        }

        private static int Priority(MatchPlayer p, RulesConfig rules) =>
            p.Injured ? 0 : p.Stamina < rules.AiSubstitutionStamina ? 1 : p.Yellows > 0 ? 2 : 3;

        private static int Replacement(MatchEngine engine, MatchPlayer p, HashSet<int> reserved)
        {
            TeamState team = engine.Teams[0];
            int best = -1, bestPenalty = int.MaxValue;
            float bestScore = float.MinValue;
            for (int i = 0; i < team.Bench.Length; i++)
            {
                if (team.BenchUsed[i] || reserved.Contains(i)) continue;
                PlayerMatchView incoming = team.Bench[i];
                int penalty = TeamBuilder.Penalty(incoming.Role, p.Role);
                if (penalty > Compatible || penalty > bestPenalty) continue;
                float stamina = MatchPlayer.StartStamina(engine.Config.Player, incoming.Fitness);
                if (!p.Injured && (stamina < p.Stamina || (p.Yellows == 0 && stamina == p.Stamina))) continue;
                float score = RosterFactory.DisplayRating(incoming.Attributes, incoming.Role) * stamina;
                if (penalty < bestPenalty || score > bestScore)
                {
                    best = i;
                    bestScore = score;
                    bestPenalty = penalty;
                }
            }
            return best;
        }

        internal static string Advice(MatchEngine engine)
        {
            TeamState own = engine.Teams[0], other = engine.Teams[1];
            TeamStats a = own.Stats, b = other.Stats;
            int margin = a.Goals - b.Goals + engine.AggregateLead;
            foreach (MatchPlayer p in own.Players)
            {
                if (p.Injured && !p.SentOff && !engine.IsPendingOut(0, p.Index))
                    return string.Format(Locale.Get("dt.injury"), PlayerLabels.Surname(p.Name));
            }
            if (margin < 0 && engine.Minute >= engine.Config.Rules.AiChaseMinute) return Locale.Get("dt.chase");
            if (margin > 0 && engine.Minute >= engine.Config.Rules.AiProtectMinute) return Locale.Get("dt.protect");
            if (a.Reds > b.Reds) return Locale.Get("dt.red");
            if (a.Shots + b.Shots == 0) return Locale.Get("dt.start");
            if (b.ShotsOnTarget > a.ShotsOnTarget && b.Xg > a.Xg) return Locale.Get("dt.block");
            if (a.PossessionTicks > b.PossessionTicks && a.Shots <= b.Shots) return Locale.Get("dt.direct");
            if (a.Shots > 0 && a.ShotsOnTarget == 0) return Locale.Get("dt.aim");
            return Locale.Get(a.Xg > b.Xg ? "dt.create" : "dt.short");
        }
    }
}

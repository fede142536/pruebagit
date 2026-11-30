using System;
using System.Collections.Generic;
using System.Linq;
using Football.Core.Common;
using Football.Core.Data;
using Football.Core.Domain;
using Football.Core.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.MatchCore
{
    /// <summary>Sondeo de coherencia: juega muchos partidos IA contra IA (con banco) y cuenta violaciones de invariantes.</summary>
    public class AuditProbeTests
    {
        private static MatchEngine NewAiMatch(ulong seed)
        {
            var config = new MatchConfig();
            TeamDefinition Team(string name) => new TeamDefinition
            {
                Name = name, Formation = "4-3-3", Style = "Balanced",
                Players = SubstitutionTests.Positions.Select((p, i) => new PlayerDefinition { Name = name + i, Position = p, Rating = 60 + (i * 7 + (int)seed) % 15 }).ToArray()
            };

            TeamDefinition a = Team("A"), b = Team("B");
            MatchTeamSetup home = TeamBuilder.Build(a, config, new SeededRandom(seed), SquadSelection.Auto(a, Formations.F433));
            MatchTeamSetup away = TeamBuilder.Build(b, config, new SeededRandom(seed + 1), SquadSelection.Auto(b, Formations.F433));
            return new MatchEngine(config, new SeededRandom(seed + 2), home, away);
        }

        [Test, Explicit("sondeo de auditoría")]
        public void ShotEndings()
        {
            var t = typeof(MatchEngine);
            var live = t.GetField("_shotLive", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var counted = t.GetField("_shotOnTargetCounted", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var kinds = new SortedDictionary<string, int>();
            void Add(string k) { kinds[k] = kinds.TryGetValue(k, out int n) ? n + 1 : 1; }
            int shots = 0;
            for (ulong seed = 1; seed <= 80; seed++)
            {
                MatchEngine e = NewAiMatch(seed);
                bool wasLive = false, wasOt = false;
                int goals = 0, saves = 0, guard = 0;
                MatchPlayer shooter = null;
                while (!e.IsFinished && guard++ < 400000)
                {
                    e.Tick();
                    bool isLive = (bool)live.GetValue(e);
                    bool ot = (bool)counted.GetValue(e);
                    if (isLive && !wasLive) { shots++; }
                    if (wasLive && !isLive)
                    {
                        int g = e.Teams[0].Stats.Goals + e.Teams[1].Stats.Goals, sv = e.Teams[0].Stats.Saves + e.Teams[1].Stats.Saves;
                        string prefix = wasOt ? "A PUERTA → " : "fuera → ";
                        if (g != goals) Add(prefix + "gol");
                        else if (sv != saves) Add(prefix + "parada");
                        else if (e.Owner != null && e.Owner.IsKeeper) Add(prefix + "arquero con balón sin parada");
                        else if (e.Owner != null) Add(prefix + "balón para jugador de campo");
                        else Add(prefix + "balón suelto/saque (" + e.Phase + ")");
                        goals = g; saves = sv;
                    }
                    wasLive = isLive; wasOt = ot;
                }
            }

            TestContext.Out.WriteLine("remates: " + shots);
            foreach (var kv in kinds) TestContext.Out.WriteLine($"  {kv.Key}: {kv.Value}");
        }

        [Test, Explicit("sondeo de auditoría")]
        public void EventCounts()
        {
            var totals = new Dictionary<MatchEventType, int>();
            long playing = 0, setPiece = 0, goalPause = 0, other = 0;
            double added = 0;
            int n = 80;
            for (ulong seed = 1; seed <= (ulong)n; seed++)
            {
                MatchEngine e = NewAiMatch(seed);
                int guard = 0;
                while (!e.IsFinished && guard++ < 400000)
                {
                    e.Tick();
                    if (e.Phase == MatchPhase.Playing) playing++; else if (e.Phase == MatchPhase.SetPiece) setPiece++; else if (e.Phase == MatchPhase.GoalPause) goalPause++; else other++;
                }

                for (int i = 0; i < e.Events.Count; i++) { MatchEventType k = e.Events[i].Type; totals[k] = totals.TryGetValue(k, out int c) ? c + 1 : 1; }
                added += e.FirstHalfAdded + e.SecondHalfAdded;
            }

            foreach (var kv in totals.OrderBy(k => k.Key.ToString())) TestContext.Out.WriteLine($"  {kv.Key}: {kv.Value / (double)n:F2} por partido");
            double total = playing + setPiece + goalPause + other;
            TestContext.Out.WriteLine($"  balón en juego {100.0 * playing / total:F0}% · pelota parada {100.0 * setPiece / total:F0}% · pausa de gol {100.0 * goalPause / total:F0}% · otras {100.0 * other / total:F0}%; tiempo agregado medio {added / n:F1} min");
        }

        [Test, Explicit("sondeo de auditoría")]
        public void Probe()
        {
            var v = new SortedDictionary<string, int>();
            void Hit(string k) { v[k] = v.TryGetValue(k, out int n) ? n + 1 : 1; }
            int matches = 120, subsTotal = 0;
            var subsHist = new int[8];
            double endMinuteSum = 0, stopSum = 0;
            for (ulong seed = 1; seed <= (ulong)matches; seed++)
            {
                MatchEngine e = NewAiMatch(seed);
                int guard = 0;
                int stuckBall = 0, stuckOwner = 0, outsideBall = 0;
                Vec2 lastBall = Vec2.Zero;
                MatchPlayer lastOwner = null;
                int ownerTicks = 0;
                int prevHalf = 1;
                while (!e.IsFinished && guard++ < 400000)
                {
                    e.Tick();
                    if (e.Phase == MatchPhase.Playing)
                    {
                        if (e.Owner == null && new Vec2(e.Ball.Vel.X, e.Ball.Vel.Y).Length < 0.05f && e.Ball.Pos.Z < 0.3f) { stuckBall++; } else { stuckBall = 0; }
                        if (stuckBall > 60 * 6) { Hit("balón parado sin dueño >6 s en juego"); stuckBall = 0; }
                        if (e.Owner == lastOwner && e.Owner != null) { ownerTicks++; } else { ownerTicks = 0; lastOwner = e.Owner; }
                        if (ownerTicks > 60 * 20) { Hit("mismo dueño del balón >20 s"); ownerTicks = 0; }
                        if (Math.Abs(e.Ball.Pos.X) > 53.5f || Math.Abs(e.Ball.Pos.Y) > 35f) { outsideBall++; }
                        if (outsideBall > 30) { Hit("balón fuera del campo en juego >0,5 s"); outsideBall = 0; }
                    }

                    if (e.Half != prevHalf) { prevHalf = e.Half; }
                }

                if (!e.IsFinished) { Hit("partido sin terminar"); }
                // goles
                int goalEvents0 = e.Events.CountOf(MatchEventType.Goal, 0), goalEvents1 = e.Events.CountOf(MatchEventType.Goal, 1);
                if (goalEvents0 != e.Teams[0].Stats.Goals || goalEvents1 != e.Teams[1].Stats.Goals) { Hit("goles de eventos != marcador"); }
                MatchReport r = e.BuildReport();
                for (int t = 0; t < 2; t++)
                {
                    TeamStats s = e.Teams[t].Stats;
                    TeamReport tr = r.Teams[t];
                    if (s.ShotsOnTarget > s.Shots) Hit("a puerta > tiros");
                    if (s.Goals > s.ShotsOnTarget + 1 + e.Events.CountOf(MatchEventType.Penalty, t)) Hit("goles > a puerta (+penal)");
                    if (s.PassesCompleted > s.Passes) Hit("pases ok > pases");
                    if (s.TacklesWon > s.Tackles) Hit("entradas ganadas > entradas");
                    if (s.Yellows + s.Reds > s.Fouls + 3) Hit("tarjetas > faltas+3");
                    int playerGoals = tr.Players.Sum(p => p.Stats.Goals);
                    int ownGoalsByOpp = r.Teams[1 - t].Players.Sum(p => p.Stats.OwnGoals);
                    if (playerGoals + ownGoalsByOpp != tr.Goals) Hit("goles por jugador != goles del equipo");
                    if (tr.Players.Sum(p => p.Stats.Assists) > tr.Goals) Hit("asistencias > goles");
                    if (tr.Players.Sum(p => p.Stats.Saves) > e.Teams[1 - t].Stats.ShotsOnTarget) Hit("paradas > tiros a puerta rivales");
                    float minutes = tr.Players.Sum(p => p.Minutes);
                    float expected = 11f * e.PlayedMinute;
                    if (minutes < expected * 0.85f || minutes > expected * 1.02f) { Hit("minutos jugados != 11 x duración"); if (v["minutos jugados != 11 x duración"] < 6) TestContext.Out.WriteLine($"   minutos {minutes:F0} esperado {expected:F0} equipo {t} reds {tr.Players.Sum(p => p.Stats.Reds)} partido min {e.Minute:F1}"); }
                    int started = tr.Players.Count(p => p.Started);
                    if (started != 11) Hit("titulares != 11");
                    int subsIn = tr.Players.Count(p => !p.Started && p.Minutes > 0.01f);
                    subsHist[Math.Min(7, subsIn)]++;
                    subsTotal += subsIn;
                    if (subsIn > 5) Hit("más de 5 cambios");
                    foreach (PlayerReport p in tr.Players)
                    {
                        if (p.Stats.Yellows >= 2 && p.Stats.Reds == 0) Hit("2 amarillas sin expulsión");
                        if (p.Stats.Reds > 0 && p.Minutes > e.Minute + 0.01f) Hit("expulsado con más minutos que el partido");
                        if (p.StaminaLeft < 0f || p.StaminaLeft > 1.0001f) Hit("resistencia fuera de 0..1");
                    }
                }

                float possession = e.Teams[0].Stats.PossessionTicks + e.Teams[1].Stats.PossessionTicks;
                if (possession <= 0) Hit("sin posesión registrada");
                int offsides = e.Events.CountOf(MatchEventType.Offside);
                // eventos de jugador expulsado
                var sentOffAt = new Dictionary<(int, int), float>();
                for (int i = 0; i < e.Events.Count; i++)
                {
                    MatchEvent ev = e.Events[i];
                    if (ev.Type == MatchEventType.RedCard) sentOffAt[(ev.Team, ev.PlayerIndex)] = ev.Minute;
                }
                for (int i = 0; i < e.Events.Count; i++)
                {
                    MatchEvent ev = e.Events[i];
                    if (ev.PlayerIndex >= 0 && sentOffAt.TryGetValue((ev.Team, ev.PlayerIndex), out float m) && ev.Minute > m + 0.2f
                        && (ev.Type == MatchEventType.Shot || ev.Type == MatchEventType.Goal || ev.Type == MatchEventType.Foul || ev.Type == MatchEventType.ThrowIn || ev.Type == MatchEventType.Corner || ev.Type == MatchEventType.GoalKick || ev.Type == MatchEventType.FreeKick))
                    {
                        Hit("evento de jugador ya expulsado: " + ev.Type);
                    }
                }


                // Secuencias de eventos.
                int firstKickoff = -1, secondKickoff = -1, pendingGoalTeam = -1, pendingOffside = -1, halves = 0;
                float lastMinute = -1f;
                for (int i = 0; i < e.Events.Count; i++)
                {
                    MatchEvent ev = e.Events[i];
                    if (ev.Type == MatchEventType.KickOff)
                    {
                        if (pendingGoalTeam >= 0 && ev.Team != 1 - pendingGoalTeam) Hit("saque del medio tras gol lo hace el equipo equivocado");
                        pendingGoalTeam = -1;
                        if (firstKickoff < 0) firstKickoff = ev.Team; else if (halves == 1 && secondKickoff < 0) secondKickoff = ev.Team;
                    }
                    if (ev.Type == MatchEventType.Goal) pendingGoalTeam = ev.Team;
                    if (ev.Type == MatchEventType.HalfTime) { halves++; pendingGoalTeam = -1; lastMinute = -1f; }
                    if (ev.Type == MatchEventType.Offside) pendingOffside = ev.Team;
                    else if (pendingOffside >= 0 && ev.Type == MatchEventType.FreeKick)
                    {
                        if (ev.Team == pendingOffside) Hit("tiro libre por fuera de juego a favor del equipo en offside");
                        pendingOffside = -1;
                    }
                    if (ev.Type == MatchEventType.Penalty && !(Math.Abs(ev.X) > 40f && Math.Abs(ev.Y) < 3f)) Hit("penal fuera del punto penal: " + ev.X.ToString("F1") + "," + ev.Y.ToString("F1"));
                    if (ev.Minute + 0.001f < lastMinute && ev.Type != MatchEventType.HalfTime) { Hit("eventos con minuto que retrocede"); if (v["eventos con minuto que retrocede"] < 6) TestContext.Out.WriteLine($"   seed {seed} i={i} {ev.Type} min {ev.Minute:F2} half {ev.Half} prev {lastMinute:F2} (evento previo {e.Events[i - 1].Type} half {e.Events[i - 1].Half})"); }
                    lastMinute = Math.Max(lastMinute, ev.Minute);
                }
                if (firstKickoff >= 0 && secondKickoff >= 0 && firstKickoff == secondKickoff) Hit("el mismo equipo saca del medio en las dos partes");
                if (e.Events.CountOf(MatchEventType.Foul) < e.Events.CountOf(MatchEventType.YellowCard) + e.Events.CountOf(MatchEventType.RedCard) - 4) Hit("más tarjetas que faltas");
                int shotEvents = e.Events.CountOf(MatchEventType.Shot);
                if (shotEvents < e.Teams[0].Stats.Shots + e.Teams[1].Stats.Shots - 2) Hit("tiros de stats > eventos de tiro");

                endMinuteSum += e.Minute;
                if (e.Minute < 90f) Hit("terminó antes del minuto 90");
            }

            TestContext.Out.WriteLine($"partidos {matches}; cambios por equipo {subsTotal / (2.0 * matches):F2}; histograma cambios (0..7+): {string.Join(" ", subsHist)}; minuto final medio {endMinuteSum / matches:F1}");
            foreach (var kv in v) TestContext.Out.WriteLine($"  VIOLACIÓN {kv.Key}: {kv.Value}");
            if (v.Count == 0) TestContext.Out.WriteLine("  sin violaciones");
        }
    }
}

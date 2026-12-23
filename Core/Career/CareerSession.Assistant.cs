using System;
using System.Collections.Generic;
using System.Linq;
using Football.Core.Domain;
using Football.Core.Management;

namespace Football.Core.Career
{
    // Asistente técnico: mira el plantel y el próximo partido y propone, por orden de importancia, lo que conviene atender (descansar a un jugador en riesgo, renovar a una
    // figura, subir a un juvenil, cubrir una línea corta…). No decide nada: solo aconseja. Los textos son claves «assistant.*» con los datos como argumentos.
    public sealed partial class CareerSession
    {
        private AssistantConfig AssistantCfg => _cfg.Career.Assistant;

        /// <summary>Consejos del asistente, los más importantes primero (hasta <see cref="AssistantConfig.MaxTips"/>).</summary>
        public List<Insight> AssistantAdvice()
        {
            AssistantConfig ac = AssistantCfg;
            var tips = new List<Insight>();
            void Add(int priority, string key, params string[] args) => tips.Add(new Insight { Key = "assistant." + key, Args = args, Priority = priority });
            string Names(IEnumerable<Player> ps) => string.Join(", ", ps.Take(3).Select(p => (p.FirstName.Length > 0 ? p.FirstName.Substring(0, 1) + ". " : string.Empty) + p.LastName));

            List<Player> roster = FullRoster(Data.UserClubId).Where(p => !IsInReserve(p.Id)).ToList();
            List<Player> key = roster.OrderByDescending(p => PlayerRatings.Overall(p.Attributes, p.Position)).ThenBy(p => p.Id).Take(ac.KeyPlayers).ToList();
            List<Player> healthy = roster.Where(p => Data.Conditions[p.Id].Available).ToList();

            if (InvestmentPressure >= _cfg.Career.Investment.BoardLevel)
            {
                Add(60, "invest", FormatMoney(Math.Max(0L, ExpectedInvestment() - InvestedLastYear())));
            }

            // Líneas cortas: contando solo a los que están disponibles.
            if (healthy.Count(p => p.Position == Position.Goalkeeper) < ac.MinGoalkeepers)
            {
                Add(95, "thin_gk", Num(healthy.Count(p => p.Position == Position.Goalkeeper)));
            }

            PitchLine[] lines = { PitchLine.Defence, PitchLine.Midfield, PitchLine.Attack };
            for (int i = 0; i < lines.Length; i++)
            {
                int have = healthy.Count(p => PlayerRatings.LineOf(p.Position) == lines[i]);
                if (have < ac.MinPerLine[i])
                {
                    Add(90, "thin_line", "line." + lines[i].ToString().ToLowerInvariant(), Num(have));
                }
            }

            // Titulares con riesgo alto de lesión.
            HashSet<int> starters = new HashSet<int>(UserLineup().Starters.Select(p => p.Id));
            List<Player> risky = MedicalReport().Where(r => r.Level == RiskLevel.High && r.InjuryDays <= 0 && starters.Contains(r.PlayerId)).Select(r => Data.Players[r.PlayerId]).ToList();
            if (risky.Count > 0)
            {
                Add(88, "rest", Names(risky));
            }

            // Figuras descontentas.
            List<Player> unhappy = key.Where(p => Data.Conditions[p.Id].Morale < ac.UnhappyMorale).ToList();
            if (unhappy.Count > 0)
            {
                Add(85, "unhappy", Names(unhappy));
            }

            // Figuras lesionadas o sancionadas.
            List<Player> out2 = key.Where(p => !Data.Conditions[p.Id].Available).ToList();
            if (out2.Count > 0)
            {
                Add(80, "key_out", Names(out2), Num(out2.Count));
            }

            // Figuras con el contrato por vencer.
            List<Player> expiring = key.Where(p => p.Contract != null && (p.Contract.ExpiresOn - Data.Today).TotalDays is double d && d > 0 && d <= ac.RenewDays).ToList();
            if (expiring.Count > 0)
            {
                Add(70, "renew", Names(expiring));
            }

            // Juveniles de la reserva que ya rinden como el plantel principal.
            if (key.Count > 0)
            {
                float bar = roster.Select(p => PlayerRatings.Overall(p.Attributes, p.Position)).OrderByDescending(v => v).ElementAtOrDefault(Math.Min(roster.Count - 1, ac.PromoteRank));
                List<Player> ready = ReserveSquad(Data.UserClubId).Where(p => p.AgeOn(Data.Today) >= _cfg.Career.MinFirstTeamAge && PlayerRatings.Overall(p.Attributes, p.Position) >= bar)
                    .OrderByDescending(p => PlayerRatings.Overall(p.Attributes, p.Position)).ToList();
                if (ready.Count > 0)
                {
                    Add(50, "promote", Names(ready));
                }
            }

            // Sueldos al límite del presupuesto.
            long budget = Data.Finances[Data.UserClubId].WeeklyWageBudget;
            if (budget > 0 && WeeklyWages(Data.UserClubId) >= budget * (double)ac.WageShare)
            {
                Add(60, "wages", Num((int)Math.Round(100.0 * WeeklyWages(Data.UserClubId) / budget)));
            }

            // Objetivos críticos o importantes en riesgo.
            ObjectiveCheck atRisk = ObjectiveChecks().Where(c => c.Status == ObjectiveStatus.AtRisk && c.Objective.Priority <= ObjectivePriority.High).OrderBy(c => c.Objective.Priority).FirstOrDefault();
            if (atRisk != null)
            {
                Add(65, "objective", "objective." + (int)atRisk.Objective.Category, Num((int)Math.Round(atRisk.Progress * 100f)));
            }

            // El próximo rival.
            int next = NextOpponentId();
            if (next != 0)
            {
                RivalryLevel rivalry = RivalryBetween(Data.UserClubId, next);
                if (rivalry != RivalryLevel.None)
                {
                    HeadToHead h2h = HeadToHeadWith(next);
                    Add(75, "derby", Data.Club(next).Name, "rivalry.level." + (int)rivalry, h2h.Won + "-" + h2h.Drawn + "-" + h2h.Lost);
                }

                RivalReport rr = RivalReportFor(next);
                if (rr.WeakestLine.Length > 0 && rr.StrongestLineValue - rr.WeakestLineValue >= ac.RivalGap)
                {
                    Add(40, "rival_weak", rr.Name, rr.WeakestLine);
                }
            }

            if (tips.Count == 0)
            {
                Add(0, "all_good");
            }

            return tips.OrderByDescending(t => t.Priority).ThenBy(t => t.Key, StringComparer.Ordinal).Take(ac.MaxTips).ToList();
        }
    }
}

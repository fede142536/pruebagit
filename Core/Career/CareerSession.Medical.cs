using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Football.Core.Domain;
using Football.Core.MatchCore;

namespace Football.Core.Career
{
    /// <summary>Nivel de riesgo de lesión de un jugador.</summary>
    public enum RiskLevel
    {
        /// <summary>Bajo.</summary>
        Low,
        /// <summary>Medio.</summary>
        Medium,
        /// <summary>Alto.</summary>
        High
    }

    /// <summary>Qué pasó al intentar apurar la recuperación de un lesionado.</summary>
    public enum RushResult
    {
        /// <summary>Se apuró: vuelve antes, con riesgo de recaída.</summary>
        Done,
        /// <summary>No es del plantel del usuario.</summary>
        NotYours,
        /// <summary>No está lesionado.</summary>
        NotInjured,
        /// <summary>Le quedan muy pocos días: no vale la pena.</summary>
        TooLate,
        /// <summary>Ya se lo apuró antes y todavía está en riesgo.</summary>
        AlreadyRushed
    }

    /// <summary>Fila del informe médico de un jugador.</summary>
    public sealed class MedicalRow
    {
        /// <summary>Jugador.</summary>
        public int PlayerId;
        /// <summary>Estado físico (0–1).</summary>
        public float Fitness;
        /// <summary>Carga de partidos de las últimas semanas (minutos con enfriamiento).</summary>
        public float Load;
        /// <summary>Riesgo de lesión (0–1).</summary>
        public float Risk;
        /// <summary>Nivel de riesgo.</summary>
        public RiskLevel Level;
        /// <summary>Días de baja que le quedan (0 si está sano).</summary>
        public int InjuryDays;
        /// <summary>Está sancionado.</summary>
        public bool Suspended;
        /// <summary>Días que le quedan convocado a la selección.</summary>
        public int AwayDays;
        /// <summary>Volvió antes de tiempo y todavía puede recaer.</summary>
        public bool Rushed;
    }

    // Cuerpo médico: la carga de partidos de cada jugador (minutos con enfriamiento semanal, guardada en OperationsState.Blobs["load"]), su riesgo de lesión y la
    // posibilidad de apurar una recuperación a costa de una posible recaída (Blobs["rushed"]).
    public sealed partial class CareerSession
    {
        /// <summary>Si el jugador está apercibido: puede jugar, pero con otra amarilla se pierde un partido.</summary>
        /// <param name="playerId">Jugador del plantel.</param>
        /// <returns>Verdadero si le falta una sola amarilla para la sanción.</returns>
        public bool IsOneYellowAway(int playerId) =>
            Data.Conditions.TryGetValue(playerId, out PlayerCondition c) && c.Available && c.AccumulatedYellows == _cfg.Management.YellowLimit - 1;

        private const string LoadKey = "load", RushedKey = "rushed";
        private readonly Dictionary<int, (float Load, float PrevMinutes)> _loads = new Dictionary<int, (float, float)>();
        private readonly Dictionary<int, DateTime> _rushed = new Dictionary<int, DateTime>();

        private void SyncMedical()
        {
            Data.Ops.Blobs[LoadKey] = string.Join(";", _loads.OrderBy(k => k.Key).Select(k => k.Key.ToString(Inv) + "|" + k.Value.Load.ToString("R", Inv) + "|" + k.Value.PrevMinutes.ToString("R", Inv)));
            Data.Ops.Blobs[RushedKey] = string.Join(";", _rushed.OrderBy(k => k.Key).Select(k => k.Key.ToString(Inv) + "|" + k.Value.Ticks.ToString(Inv)));
        }

        private void RestoreMedical()
        {
            _loads.Clear();
            _rushed.Clear();
            foreach (string[] f in Records(LoadKey, 3))
            {
                _loads[int.Parse(f[0], Inv)] = (float.Parse(f[1], Inv), float.Parse(f[2], Inv));
            }

            foreach (string[] f in Records(RushedKey, 2))
            {
                _rushed[int.Parse(f[0], Inv)] = new DateTime(long.Parse(f[1], Inv));
            }
        }

        /// <summary>Cada semana: la carga de cada jugador se enfría y suma los minutos jugados desde la semana anterior.</summary>
        private void UpdateLoads()
        {
            MedicalConfig mc = _cfg.Career.Medical;
            foreach (Player p in FullRoster(Data.UserClubId))
            {
                float minutes = Data.Conditions[p.Id].SeasonMinutes;
                if (!_loads.TryGetValue(p.Id, out (float Load, float PrevMinutes) old))
                {
                    old = (0f, minutes); // recién llegado: los minutos de su club anterior no son carga de este
                }

                float played = Math.Max(0f, minutes - old.PrevMinutes); // al cambiar de temporada los minutos vuelven a cero: no suman
                _loads[p.Id] = (old.Load * mc.LoadDecay + played, minutes);
            }

            foreach (int id in _rushed.Where(k => (Data.Today - k.Value).TotalDays > mc.RushWindowDays).Select(k => k.Key).ToList())
            {
                _rushed.Remove(id);
            }

            SyncMedical();
        }

        /// <summary>Riesgo de lesión de un jugador del usuario (0–1): cansancio, carga de partidos reciente, edad y haber vuelto antes de tiempo.</summary>
        /// <param name="p">Jugador.</param>
        public float InjuryRiskOf(Player p)
        {
            MedicalConfig mc = _cfg.Career.Medical;
            PlayerCondition cond = Data.Conditions[p.Id];
            _loads.TryGetValue(p.Id, out (float Load, float PrevMinutes) l);
            float load = Common.MathUtil.Clamp01((l.Load - mc.LoadFree) / Math.Max(1f, mc.LoadHigh - mc.LoadFree));
            float age = Common.MathUtil.Clamp01((p.AgeOn(Data.Today) - mc.AgeRiskFrom) / Math.Max(1f, mc.AgeRiskSpan));
            float risk = mc.FitnessWeight * (1f - cond.Fitness) + mc.LoadWeight * load + mc.AgeWeight * age + (_rushed.ContainsKey(p.Id) ? mc.RushedRisk : 0f);
            return Common.MathUtil.Clamp01(risk);
        }

        /// <summary>Informe médico del plantel del usuario: de mayor a menor riesgo (los lesionados, primero).</summary>
        public List<MedicalRow> MedicalReport()
        {
            MedicalConfig mc = _cfg.Career.Medical;
            var rows = new List<MedicalRow>();
            foreach (Player p in FullRoster(Data.UserClubId))
            {
                PlayerCondition cond = Data.Conditions[p.Id];
                float risk = InjuryRiskOf(p);
                _loads.TryGetValue(p.Id, out (float Load, float PrevMinutes) l);
                rows.Add(new MedicalRow
                {
                    PlayerId = p.Id, Fitness = cond.Fitness, Load = l.Load, Risk = risk, InjuryDays = Math.Max(0, cond.InjuryDays), Suspended = cond.SuspendedMatches > 0, AwayDays = Math.Max(0, cond.AwayDays),
                    Rushed = _rushed.ContainsKey(p.Id), Level = risk >= mc.HighRisk ? RiskLevel.High : risk >= mc.MediumRisk ? RiskLevel.Medium : RiskLevel.Low
                });
            }

            return rows.OrderByDescending(r => r.InjuryDays > 0).ThenByDescending(r => r.Risk).ThenBy(r => r.PlayerId).ToList();
        }

        /// <summary>Apura la recuperación de un lesionado: vuelve en la mitad del tiempo, pero puede recaer en el primer partido que juegue.</summary>
        /// <param name="playerId">Jugador.</param>
        public RushResult RushRecovery(int playerId)
        {
            MedicalConfig mc = _cfg.Career.Medical;
            Player p = FullRoster(Data.UserClubId).FirstOrDefault(x => x.Id == playerId);
            if (p == null)
            {
                return RushResult.NotYours;
            }

            PlayerCondition cond = Data.Conditions[playerId];
            if (cond.InjuryDays <= 0)
            {
                return RushResult.NotInjured;
            }

            if (_rushed.ContainsKey(playerId))
            {
                return RushResult.AlreadyRushed;
            }

            if (cond.InjuryDays < mc.RushMinDays)
            {
                return RushResult.TooLate;
            }

            cond.InjuryDays = Math.Max(1, (int)Math.Ceiling(cond.InjuryDays * mc.RushKeptShare));
            _rushed[playerId] = Data.Today;
            SyncMedical();
            return RushResult.Done;
        }

        internal void TestCheckRelapses(Fixture f, MatchReport report) => CheckRelapses(f, report);

        /// <summary>Tras un partido del usuario, quien jugó apurado puede recaer (más si el fisioterapeuta es malo); la ventana de riesgo se cierra al jugar.</summary>
        private void CheckRelapses(Fixture f, MatchReport report)
        {
            if (_rushed.Count == 0)
            {
                return;
            }

            MedicalConfig mc = _cfg.Career.Medical;
            int side = f.HomeClubId == Data.UserClubId ? 0 : 1;
            StaffMember physio = Data.Staff.Find(s => s.ClubId == Data.UserClubId && s.Role == StaffRole.Physio);
            float chance = Common.MathUtil.Clamp01(mc.RelapseChance * (1f - (physio?.Ability ?? _cfg.Career.StaffAbilityPivot) * mc.PhysioRelapseSaving));
            Common.IRandom rng = _dayRng.Fork("recaida" + f.Id);
            foreach (PlayerReport pr in report.Teams[side].Players.Where(x => x.Minutes > 0f && _rushed.ContainsKey(x.PlayerId)).ToList())
            {
                _rushed.Remove(pr.PlayerId);
                if (rng.NextFloat() < chance)
                {
                    Data.Conditions[pr.PlayerId].InjuryDays = rng.NextInt(mc.RelapseDays[0], mc.RelapseDays[1] + 1);
                    _inbox.Post("news.relapse", pr.PlayerId.ToString(Inv), Data.Conditions[pr.PlayerId].InjuryDays.ToString(Inv));
                }
            }

            SyncMedical();
        }
    }
}

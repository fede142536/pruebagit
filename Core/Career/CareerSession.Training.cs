using System;
using System.Collections.Generic;
using System.Linq;
using Football.Core.Domain;
using Football.Core.Management;

namespace Football.Core.Career
{
    // Entrenamiento del club del usuario: enfoque e intensidad de la semana y entrenamientos individuales. El plan se guarda como texto en
    // OperationsState.Blobs ("training") y viaja por los dos formatos de guardado sin cambiar su esquema.
    public sealed partial class CareerSession
    {
        private const string TrainingKey = "training";
        private TrainingPlan _training = new TrainingPlan();
        private readonly List<AttributeId> _gained = new List<AttributeId>();

        /// <summary>Plan de entrenamiento vigente.</summary>
        public TrainingPlan Training => _training;

        /// <summary>Parámetros del entrenamiento (para mostrar cuánto rinde la puesta a punto).</summary>
        public TrainingConfig TrainingSettings => _cfg.Career.Training;

        /// <summary>Cambia el enfoque y la intensidad del entrenamiento (rige desde la próxima semana).</summary>
        /// <param name="focus">Enfoque.</param>
        /// <param name="intensity">Intensidad.</param>
        public void SetTraining(TrainingFocus focus, TrainingIntensity intensity)
        {
            _training.Focus = focus;
            _training.Intensity = intensity;
            SyncTraining();
        }

        /// <summary>Por qué no se pudo poner un entrenamiento individual.</summary>
        public enum IndividualResult
        {
            /// <summary>Hecho.</summary>
            Done,
            /// <summary>No es del plantel del usuario.</summary>
            NotYours,
            /// <summary>Es demasiado veterano para mejorar entrenando.</summary>
            TooOld,
            /// <summary>Ya no quedan lugares para entrenamientos individuales.</summary>
            NoSlots
        }

        /// <summary>Cuántos jugadores pueden tener entrenamiento individual a la vez.</summary>
        public int IndividualSlots => _cfg.Career.Training.IndividualSlots;

        /// <summary>Pone (o cambia) el entrenamiento individual de un jugador en un atributo.</summary>
        /// <param name="playerId">Jugador del plantel del usuario.</param>
        /// <param name="attribute">Atributo en que trabaja.</param>
        public IndividualResult SetIndividualTraining(int playerId, AttributeId attribute)
        {
            Player p = FullRoster(Data.UserClubId).FirstOrDefault(x => x.Id == playerId);
            if (p == null)
            {
                return IndividualResult.NotYours;
            }

            if (p.AgeOn(Data.Today) > _cfg.Career.Training.IndividualMaxAge)
            {
                return IndividualResult.TooOld;
            }

            if (!_training.Individual.ContainsKey(playerId) && _training.Individual.Count >= _cfg.Career.Training.IndividualSlots)
            {
                return IndividualResult.NoSlots;
            }

            _training.Individual[playerId] = new IndividualTraining { Attribute = attribute, Progress = _training.Individual.TryGetValue(playerId, out IndividualTraining old) && old.Attribute == attribute ? old.Progress : 0f };
            SyncTraining();
            return IndividualResult.Done;
        }

        /// <summary>Quita el entrenamiento individual de un jugador.</summary>
        /// <param name="playerId">Jugador.</param>
        public void ClearIndividualTraining(int playerId)
        {
            if (_training.Individual.Remove(playerId))
            {
                SyncTraining();
            }
        }

        /// <summary>Pone el mismo entrenamiento individual a varios jugadores de una vez (selección desde una lista).</summary>
        /// <param name="playerIds">Jugadores elegidos.</param>
        /// <param name="attribute">Atributo común; si es null, cada uno conserva el suyo o toma el que más le falta.</param>
        /// <returns>Cuántos quedaron asignados y cuántos se rechazaron (sin lugar, veteranos o ajenos).</returns>
        public (int Assigned, int Rejected) SetIndividualTrainingMany(IEnumerable<int> playerIds, AttributeId? attribute = null)
        {
            int done = 0, rejected = 0;
            foreach (int id in playerIds.Distinct())
            {
                Player p = FullRoster(Data.UserClubId).FirstOrDefault(x => x.Id == id);
                AttributeId chosen = attribute ?? (_training.Individual.TryGetValue(id, out IndividualTraining old) ? old.Attribute : p == null ? AttributeId.Passing : WeakestTrainingAttribute(p));
                if (SetIndividualTraining(id, chosen) == IndividualResult.Done)
                {
                    done++;
                }
                else
                {
                    rejected++;
                }
            }

            return (done, rejected);
        }

        /// <summary>Completa los lugares libres con los jugadores de más margen de mejora (jóvenes, sanos y sin entrenamiento) y el atributo que más les falta.</summary>
        /// <returns>Cuántos jugadores se agregaron.</returns>
        public int SuggestIndividualTraining()
        {
            int free = _cfg.Career.Training.IndividualSlots - _training.Individual.Count;
            var picks = TrainingCandidates()
                .Where(p => !_training.Individual.ContainsKey(p.Id) && Data.Conditions[p.Id].InjuryDays <= 0 && !AtTrainingCeiling(p, WeakestTrainingAttribute(p)))
                .Take(Math.Max(0, free)).Select(p => p.Id).ToList();
            return SetIndividualTrainingMany(picks).Assigned;
        }

        /// <summary>Quita todos los entrenamientos individuales.</summary>
        public void ClearAllIndividualTraining()
        {
            if (_training.Individual.Count > 0)
            {
                _training.Individual.Clear();
                SyncTraining();
            }
        }

        private AttributeId WeakestTrainingAttribute(Player p) => TrainingAttributes(p).OrderBy(a => p.Attributes[a]).ThenBy(a => (int)a).First();

        /// <summary>Lo que hace el plan vigente: multiplicador de progreso y de recuperación, y probabilidad semanal de lesión de cada jugador.</summary>
        public (float Growth, float Recovery, float Injury) TrainingEffects()
        {
            TrainingConfig cfg = _cfg.Career.Training;
            return (_training.GrowthScale(cfg) * FacilityGrowth() * CoachingGrowth(false), _training.RecoveryScale(cfg) * StaffRecovery, _training.InjuryChance(cfg) * ProjectInjuryFactor() * PreSeasonRisk * StaffInjuryChance);
        }

        /// <summary>Lo que dejó el entrenamiento en un jugador del plantel.</summary>
        public sealed class TrainingResult
        {
            /// <summary>Jugador.</summary>
            public Player Player;
            /// <summary>Atributos que subieron en la última semana (uno por punto).</summary>
            public readonly List<AttributeId> Week = new List<AttributeId>();
            /// <summary>Puntos de atributo ganados en la temporada.</summary>
            public int Season;
            /// <summary>Cambio de su media desde que empezó la temporada.</summary>
            public int RatingChange;
        }

        /// <summary>Informe del entrenamiento: primero los que mejoraron en la última semana (los de primera antes que la reserva) y después los que más mejoraron en la temporada.</summary>
        public List<TrainingResult> TrainingReport()
        {
            var rows = new Dictionary<int, TrainingResult>();
            TrainingResult Row(int id)
            {
                if (!rows.TryGetValue(id, out TrainingResult row) && Data.Players.TryGetValue(id, out Player p) && p.ClubId == Data.UserClubId)
                {
                    int start = Data.Conditions[id].SeasonStartRating;
                    rows[id] = row = new TrainingResult { Player = p, RatingChange = start > 0 ? (int)Math.Round(PlayerRatings.Overall(p.Attributes, p.Position)) - start : 0 };
                }

                return row;
            }

            foreach (TrainingGain g in _training.LastGains)
            {
                Row(g.PlayerId)?.Week.Add(g.Attribute);
            }

            foreach (KeyValuePair<int, int> g in _training.SeasonGains)
            {
                TrainingResult row = Row(g.Key);
                if (row != null)
                {
                    row.Season = g.Value;
                }
            }

            return rows.Values.OrderByDescending(r => r.Week.Count > 0).ThenBy(r => Data.Conditions[r.Player.Id].InReserve).ThenByDescending(r => r.Week.Count)
                .ThenByDescending(r => r.Season).ThenBy(r => r.Player.Id).ToList();
        }

        /// <summary>Jugadores del plantel que pueden tener entrenamiento individual: los de primera antes que la reserva, los jóvenes primero y, entre ellos, los que más margen de mejora tienen.</summary>
        public List<Player> TrainingCandidates()
        {
            int max = _cfg.Career.Training.IndividualMaxAge;
            return FullRoster(Data.UserClubId).Where(p => p.AgeOn(Data.Today) <= max)
                .OrderBy(p => Data.Conditions[p.Id].InReserve).ThenBy(p => p.AgeOn(Data.Today)).ThenByDescending(p => p.Potential - PlayerRatings.Overall(p.Attributes, p.Position)).ThenBy(p => p.Id).ToList();
        }

        /// <summary>Atributos en que tiene sentido entrenar a un jugador: los de su línea y los físicos.</summary>
        /// <param name="p">Jugador.</param>
        public List<AttributeId> TrainingAttributes(Player p)
        {
            var list = new List<AttributeId>(PlayerRatings.KeyAttributes(PlayerRatings.LineOf(p.Position)));
            foreach (AttributeId id in TrainingPlan.PoolOf(TrainingFocus.Physical))
            {
                if (!list.Contains(id))
                {
                    list.Add(id);
                }
            }

            return list;
        }

        private void SyncTraining() => Data.Ops.Blobs[TrainingKey] = _training.Encode();

        private void RestoreTraining() => _training = TrainingPlan.Decode(Data.Ops.Blobs.TryGetValue(TrainingKey, out string text) ? text : string.Empty);

        private int AgeToday(int playerId) => Data.Players.TryGetValue(playerId, out Player p) ? p.AgeOn(Data.Today) : _cfg.Management.VeteranAge;

        /// <summary>Recupera el estado físico de un día: el plantel del usuario según su plan, el resto de los clubes de la forma normal.</summary>
        private void RestAllSquads()
        {
            var mine = new HashSet<int>(FullRoster(Data.UserClubId).Select(p => p.Id));
            HashSet<int> tired = JustBack(out float scale);
            _applier.RestDay(Data.Conditions.Values.Where(c => !mine.Contains(c.PlayerId) && !tired.Contains(c.PlayerId)), 1f, AgeToday);
            _applier.RestDay(Data.Conditions.Values.Where(c => !mine.Contains(c.PlayerId) && tired.Contains(c.PlayerId)), scale, AgeToday);
            _applier.RestDay(Data.Conditions.Values.Where(c => mine.Contains(c.PlayerId)), _training.RecoveryScale(_cfg.Career.Training) * StaffRecovery * (_slowDays.ContainsKey(Data.UserClubId) ? scale : 1f), AgeToday);
        }

        /// <summary>Semana de entrenamiento del plantel del usuario: moral, lesiones de entrenamiento y progreso de los entrenamientos individuales.</summary>
        internal void TrainingWeek()
        {
            UpdateLoads();
            if (OnHoliday)
            {
                _training.LastInjuries = 0;
                SyncTraining();
                return; // de vacaciones no se entrena
            }

            MentoringWeek();
            TrainingConfig cfg = _cfg.Career.Training;
            Common.IRandom rng = _dayRng.Fork("entrenamiento" + Data.Today.Ticks);
            int medical = Data.Facilities[Data.UserClubId][FacilityKind.Medical].Level;
            float saving = (1f - _cfg.Management.MedicalLevelSaving * (Math.Max(1, medical) - 1)) * StaffInjuryLength;
            float chance = _training.InjuryChance(cfg) * ProjectInjuryFactor() * PreSeasonRisk * StaffInjuryChance;
            _training.LastInjuries = 0;
            _training.DrillWeek(cfg);
            float morale = cfg.WeeklyMorale[(int)_training.IntensityNow];
            foreach (Player p in FullRoster(Data.UserClubId))
            {
                PlayerCondition cond = Data.Conditions[p.Id];
                cond.Morale = Common.MathUtil.Clamp(cond.Morale + morale + StaffMoraleLift(cond.Morale), 0f, 100f);
                if (cond.InjuryDays <= 0 && cond.AwayDays <= 0 && rng.NextFloat() < chance)
                {
                    cond.InjuryDays = Math.Max(1, (int)Math.Ceiling(rng.NextInt(cfg.InjuryDays[0], cfg.InjuryDays[1] + 1) * saving));
                    _training.LastInjuries++;
                    _inbox.Post("news.training_out", p.Id.ToString(Inv), cond.InjuryDays.ToString(Inv)); // una sola noticia por lesión, con los días
                }

                Work(p, cond, rng);
            }

            foreach (int playerId in _training.Individual.Keys.ToList())
            {
                Player p = FullRoster(Data.UserClubId).FirstOrDefault(x => x.Id == playerId);
                if (p == null)
                {
                    _training.Individual.Remove(playerId); // se fue del club: el entrenamiento se cancela solo
                    continue;
                }

                IndividualTraining t = _training.Individual[playerId];
                int age = p.AgeOn(Data.Today);
                PlayerCondition cond = Data.Conditions[p.Id];
                if (age > cfg.IndividualMaxAge || cond.InjuryDays > 0)
                {
                    continue; // lesionado o ya veterano: no progresa esta semana
                }

                float byAge = Math.Max(cfg.IndividualMinShare, 1f - Math.Max(0, age - cfg.IndividualSlowAge) * cfg.IndividualAgeDrop);
                if (AtTrainingCeiling(p, t.Attribute))
                {
                    t.Progress = 0f; // llegó a su techo: la pantalla lo avisa en vez de dar vueltas sin sumar nada
                    continue;
                }

                t.Progress += cfg.IndividualPointsPerWeek * byAge * cfg.GrowthScale[(int)_training.IntensityNow] * FacilityGrowth() * CoachingGrowth(p.Position == Position.Goalkeeper);
                while (t.Progress >= 1f)
                {
                    t.Progress -= 1f;
                    p.Attributes[t.Attribute] = Math.Min(AttributeScale.Max, p.Attributes[t.Attribute] + 1);
                    _training.Record(p.Id, t.Attribute);
                    _inbox.Post("news.training_gain", p.Id.ToString(Inv), "attr." + t.Attribute);
                }
            }

            PostTrainingWeek();
            SyncTraining();
        }

        /// <summary>El jugador ya no puede subir ese atributo entrenando: está al máximo o su media llegó a su techo.</summary>
        /// <param name="p">Jugador.</param>
        /// <param name="attribute">Atributo.</param>
        public bool AtTrainingCeiling(Player p, AttributeId attribute) => p.Attributes[attribute] >= AttributeScale.Max
            || PlayerRatings.Overall(p.Attributes, p.Position) >= p.Potential + _cfg.Career.Training.IndividualCeiling;

        /// <summary>Trabajo de la semana de un jugador: a cualquier edad (hasta que deja de rendir) suma en lo que se enfoca el plantel.</summary>
        private void Work(Player p, PlayerCondition cond, Common.IRandom rng)
        {
            TrainingConfig cfg = _cfg.Career.Training;
            int tier = Array.FindIndex(cfg.WorkAges, limit => p.AgeOn(Data.Today) <= limit);
            if (tier < 0 || cond.InjuryDays > 0 || cond.AwayDays > 0)
            {
                return;
            }

            // Se sortea la mejora en vez de acumularla: si no, todos subirían juntos cada ocho semanas y entre medio no se vería nada.
            if (rng.NextFloat() >= cfg.WorkPointsPerWeek * cfg.WorkShare[tier] * _training.GrowthScale(cfg) * FacilityGrowth() * CoachingGrowth(p.Position == Position.Goalkeeper))
            {
                return;
            }

            _gained.Clear();
            YouthDevelopment.Apply(p, cond, 1f, rng, cfg.WorkCeiling, TrainingPlan.PoolFor(_training.FocusNow, p.Position), 1f, _gained);
            RecordGains(p);
        }

        private void RecordGains(Player p)
        {
            foreach (AttributeId id in _gained)
            {
                _training.Record(p.Id, id);
            }
        }

        /// <summary>Un solo aviso por semana con lo que mejoró el plantel; se nombra al de más media.</summary>
        private void PostTrainingWeek()
        {
            _training.LastGains.RemoveAll(g => !Data.Players.ContainsKey(g.PlayerId));
            if (_training.LastGains.Count == 0)
            {
                return;
            }

            TrainingGain best = _training.LastGains.OrderByDescending(g => PlayerRatings.Overall(Data.Players[g.PlayerId].Attributes, Data.Players[g.PlayerId].Position))
                .ThenBy(g => g.PlayerId).First();
            _inbox.Post("news.training_week", _training.LastGains.Count.ToString(Inv), best.PlayerId.ToString(Inv), "attr." + best.Attribute);
        }
    }
}

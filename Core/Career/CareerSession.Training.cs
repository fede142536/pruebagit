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

        /// <summary>Plan de entrenamiento vigente.</summary>
        public TrainingPlan Training => _training;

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

        /// <summary>Lo que hace el plan vigente: multiplicador de progreso y de recuperación, y probabilidad semanal de lesión de cada jugador.</summary>
        public (float Growth, float Recovery, float Injury) TrainingEffects()
        {
            TrainingConfig cfg = _cfg.Career.Training;
            return (_training.GrowthScale(cfg), _training.RecoveryScale(cfg), _training.InjuryChance(cfg));
        }

        /// <summary>Jugadores del plantel que pueden tener entrenamiento individual: los jóvenes primero y, entre ellos, los que más margen de mejora tienen.</summary>
        public List<Player> TrainingCandidates()
        {
            int max = _cfg.Career.Training.IndividualMaxAge;
            return FullRoster(Data.UserClubId).Where(p => p.AgeOn(Data.Today) <= max)
                .OrderBy(p => p.AgeOn(Data.Today)).ThenByDescending(p => p.Potential - PlayerRatings.Overall(p.Attributes, p.Position)).ThenBy(p => p.Id).ToList();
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

        /// <summary>Recupera el estado físico de un día: el plantel del usuario según su plan, el resto de los clubes de la forma normal.</summary>
        private void RestAllSquads()
        {
            var mine = new HashSet<int>(FullRoster(Data.UserClubId).Select(p => p.Id));
            _applier.RestDay(Data.Conditions.Values.Where(c => !mine.Contains(c.PlayerId)));
            _applier.RestDay(Data.Conditions.Values.Where(c => mine.Contains(c.PlayerId)), _training.RecoveryScale(_cfg.Career.Training));
        }

        /// <summary>Semana de entrenamiento del plantel del usuario: moral, lesiones de entrenamiento y progreso de los entrenamientos individuales.</summary>
        internal void TrainingWeek()
        {
            UpdateLoads();
            MentoringWeek();
            TrainingConfig cfg = _cfg.Career.Training;
            Common.IRandom rng = _dayRng.Fork("entrenamiento" + Data.Today.Ticks);
            int medical = Data.Facilities[Data.UserClubId][FacilityKind.Medical].Level;
            float saving = 1f - _cfg.Management.MedicalLevelSaving * (Math.Max(1, medical) - 1);
            float chance = _training.InjuryChance(cfg);
            float morale = cfg.WeeklyMorale[(int)_training.Intensity];
            foreach (Player p in FullRoster(Data.UserClubId))
            {
                PlayerCondition cond = Data.Conditions[p.Id];
                cond.Morale = Common.MathUtil.Clamp(cond.Morale + morale, 0f, 100f);
                if (cond.InjuryDays <= 0 && cond.AwayDays <= 0 && rng.NextFloat() < chance)
                {
                    cond.InjuryDays = Math.Max(1, (int)Math.Ceiling(rng.NextInt(cfg.InjuryDays[0], cfg.InjuryDays[1] + 1) * saving));
                    _bus.Publish(new PlayerInjured { PlayerId = p.Id, Days = cond.InjuryDays });
                    _inbox.Post("news.training_injury", p.Id.ToString(Inv));
                }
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
                t.Progress += cfg.IndividualPointsPerWeek * byAge * cfg.GrowthScale[(int)_training.Intensity];
                while (t.Progress >= 1f)
                {
                    t.Progress -= 1f;
                    if (p.Attributes[t.Attribute] < AttributeScale.Max && PlayerRatings.Overall(p.Attributes, p.Position) < p.Potential + cfg.IndividualCeiling)
                    {
                        p.Attributes[t.Attribute] = p.Attributes[t.Attribute] + 1;
                        _inbox.Post("news.training_gain", p.Id.ToString(Inv), "attr." + t.Attribute);
                    }
                }
            }

            SyncTraining();
        }
    }
}

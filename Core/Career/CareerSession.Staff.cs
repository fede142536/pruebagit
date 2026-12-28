using System;
using System.Collections.Generic;
using System.Linq;
using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.Career
{
    /// <summary>Cuerpo técnico del club del usuario (vive en <c>career.json</c>). Todo lo que aporta es neutro con la capacidad media (<see cref="CareerConfig.StaffAbilityPivot"/>).</summary>
    [Serializable]
    public sealed class StaffConfig
    {
        /// <summary>Con el puesto vacío, el club rinde como con alguien de esta capacidad.</summary>
        public int VacantAbility = 4;
        /// <summary>Candidatos por puesto y cada cuántos días se renueva la lista.</summary>
        public int CandidatesPerRole = 3, PoolRefreshDays = 60;
        /// <summary>Reputación por cada punto de capacidad que suben los candidatos sobre la media, y cuánto varían entre sí.</summary>
        public float ReputationPerAbility = 10f, CandidateSpread = 2.5f;
        /// <summary>Cuánto más caro es cada punto de capacidad por encima de la media, y cuánto varía el sueldo de un candidato a otro (fracción).</summary>
        public float EliteWagePerPoint = 0.1f, WageSpread = 0.15f;
        /// <summary>Semanas de sueldo que se pagan al despedir.</summary>
        public int SeveranceWeeks = 12;
        /// <summary>Desde qué capacidad el plantel siente que echen a alguien, y puntos de ánimo que pierde.</summary>
        public int RespectedAbility = 13;
        /// <summary>Puntos de ánimo que pierde el plantel cuando se va alguien respetado.</summary>
        public float FireMorale = 3f;
        /// <summary>Duración de un curso (semanas) y su precio en semanas de sueldo.</summary>
        public int CourseWeeks = 8, CourseCostWeeks = 10;
        /// <summary>Puntos de capacidad que todavía puede aprender alguien (mínimo y máximo).</summary>
        public int[] RoomToLearn = { 1, 5 };
        /// <summary>Ayudante y entrenador de arqueros: progreso extra de sus jugadores por punto de capacidad sobre la media.</summary>
        public float GrowthPerPoint = 0.025f;
        /// <summary>Preparador físico: recuperación de energía de más y lesiones de entrenamiento de menos por punto.</summary>
        public float RecoveryPerPoint = 0.02f, InjuryChancePerPoint = 0.03f;
        /// <summary>Médico: cuánto más cortas son las lesiones por punto.</summary>
        public float InjuryLengthPerPoint = 0.025f;
        /// <summary>Psicólogo: ánimo al que lleva a los que están por debajo, y qué parte de lo que les falta recuperan por semana con cada punto de capacidad.</summary>
        public float MoraleTarget = 60f, MoralePerPoint = 0.01f;
    }

    /// <summary>Resultado de una gestión con el cuerpo técnico.</summary>
    public enum StaffResult
    {
        /// <summary>Hecho.</summary>
        Done,
        /// <summary>La persona ya no está disponible.</summary>
        NotFound,
        /// <summary>El sueldo no entra en el tope de sueldos.</summary>
        OverWageBudget,
        /// <summary>No hay plata en la caja para pagarlo.</summary>
        NoCash,
        /// <summary>Ya está haciendo un curso.</summary>
        AlreadyStudying,
        /// <summary>Ya aprendió todo lo que podía.</summary>
        AtCeiling
    }

    // Cuerpo técnico del club del usuario: quién ocupa cada puesto, candidatos para contratar, despidos, cursos y lo que cada uno le aporta al plantel.
    // Los clubes de la computadora siguen con lo de siempre (técnico, ojeador, médico y DT de juveniles) y capacidad media en lo demás.
    public sealed partial class CareerSession
    {
        /// <summary>Puestos del cuerpo técnico que maneja el usuario, en el orden en que se muestran.</summary>
        public static readonly StaffRole[] ManagedRoles =
        {
            StaffRole.AssistantCoach, StaffRole.GoalkeeperCoach, StaffRole.FitnessCoach, StaffRole.Physio, StaffRole.Psychologist, StaffRole.YouthCoach, StaffRole.Scout
        };

        // Con lo que arranca cualquier club: el psicólogo es un puesto a cubrir.
        private static readonly StaffRole[] BasicRoles =
        {
            StaffRole.AssistantCoach, StaffRole.GoalkeeperCoach, StaffRole.FitnessCoach, StaffRole.Physio, StaffRole.YouthCoach, StaffRole.Scout
        };

        private const string StaffKey = "staff", StaffPoolKey = "staff_pool";
        private const int MaxAbility = 20;

        private sealed class StaffRecord
        {
            public int Ceiling;
            public DateTime CourseEnd; // MinValue = no está en un curso
        }

        private readonly Dictionary<int, StaffRecord> _staffRecords = new Dictionary<int, StaffRecord>();
        private DateTime _staffPoolDate = DateTime.MinValue;
        private int _staffClub; // club para el que ya se armó el cuerpo técnico básico: un puesto que el usuario dejó vacío no se vuelve a llenar solo

        private StaffConfig StaffCfg => _cfg.Career.Staff;

        /// <summary>Quién ocupa un puesto en el club del usuario (null = vacío).</summary>
        /// <param name="role">Puesto.</param>
        public StaffMember StaffIn(StaffRole role) => HasClub ? Data.Staff.Find(s => s.ClubId == Data.UserClubId && s.Role == role) : null;

        /// <summary>Capacidad con la que rinde un puesto del club del usuario (1–20).</summary>
        /// <param name="role">Puesto.</param>
        public int StaffAbility(StaffRole role) => StaffIn(role)?.Ability ?? StaffCfg.VacantAbility;

        /// <summary>Candidatos para un puesto, del mejor al peor.</summary>
        /// <param name="role">Puesto.</param>
        public List<StaffMember> StaffCandidates(StaffRole role) => Data.Staff.Where(s => !s.ClubId.HasValue && s.Role == role)
            .OrderByDescending(s => s.Ability).ThenBy(s => s.WeeklyWage).ThenBy(s => s.Id).ToList();

        /// <summary>Días que faltan para que se renueve la lista de candidatos.</summary>
        public int StaffPoolDaysLeft => Math.Max(0, StaffCfg.PoolRefreshDays - (int)(Data.Today - _staffPoolDate).TotalDays);

        /// <summary>Sueldo semanal de una capacidad: los mejores cobran más que en proporción.</summary>
        /// <param name="ability">Capacidad (1–20).</param>
        public long StaffWageFor(int ability) =>
            (long)(ability * _cfg.Career.StaffWagePerAbility * (1.0 + Math.Max(0, ability - _cfg.Career.StaffAbilityPivot) * (double)StaffCfg.EliteWagePerPoint));

        /// <summary>Sueldos por semana del cuerpo técnico del usuario (sin los reclutadores).</summary>
        public long StaffWages => HasClub ? Data.Staff.Where(s => s.ClubId == Data.UserClubId).Sum(s => s.WeeklyWage) : 0L;

        /// <summary>Lo que cuesta despedir a alguien.</summary>
        /// <param name="s">Integrante del cuerpo técnico.</param>
        public long SeveranceOf(StaffMember s) => s.WeeklyWage * StaffCfg.SeveranceWeeks;

        /// <summary>Lo que cuesta un curso.</summary>
        /// <param name="s">Integrante del cuerpo técnico.</param>
        public long CourseCostOf(StaffMember s) => s.WeeklyWage * StaffCfg.CourseCostWeeks;

        /// <summary>Hasta qué capacidad puede llegar con cursos.</summary>
        /// <param name="s">Integrante del cuerpo técnico.</param>
        public int CeilingOf(StaffMember s) => Math.Max(s.Ability, RecordOf(s).Ceiling);

        /// <summary>Semanas que le faltan del curso (0 = no está en ninguno).</summary>
        /// <param name="s">Integrante del cuerpo técnico.</param>
        public int CourseWeeksLeft(StaffMember s) => (int)Math.Ceiling(Math.Max(0.0, (RecordOf(s).CourseEnd - Data.Today).TotalDays) / DaysPerWeek);

        /// <summary>Lo que cobrará por semana al terminar el curso.</summary>
        /// <param name="s">Integrante del cuerpo técnico.</param>
        public long WageAfterCourse(StaffMember s) => (long)(s.WeeklyWage * (double)StaffWageFor(Math.Min(MaxAbility, s.Ability + 1)) / Math.Max(1L, StaffWageFor(s.Ability)));

        /// <summary>
        /// Contrata a un candidato. Si el puesto está ocupado, primero se le paga la indemnización al que estaba.
        /// </summary>
        /// <param name="staffId">Candidato.</param>
        public StaffResult HireStaff(int staffId)
        {
            StaffMember candidate = Data.Staff.Find(s => s.Id == staffId && !s.ClubId.HasValue && s.Role != StaffRole.Manager);
            if (candidate == null || !HasClub)
            {
                return StaffResult.NotFound;
            }

            StaffMember current = StaffIn(candidate.Role);
            if (candidate.WeeklyWage - (current?.WeeklyWage ?? 0L) > FreeWages)
            {
                return StaffResult.OverWageBudget;
            }

            if (current != null)
            {
                StaffResult fired = FireStaff(current.Id);
                if (fired != StaffResult.Done)
                {
                    return fired;
                }
            }

            candidate.ClubId = Data.UserClubId;
            return StaffResult.Done;
        }

        /// <summary>Despide a un integrante del cuerpo técnico: cobra la indemnización y, si era de los buenos, al plantel le cae mal.</summary>
        /// <param name="staffId">Integrante.</param>
        public StaffResult FireStaff(int staffId)
        {
            StaffMember s = HasClub ? Data.Staff.Find(x => x.Id == staffId && x.ClubId == Data.UserClubId) : null;
            if (s == null)
            {
                return StaffResult.NotFound;
            }

            ClubFinances money = Data.Finances[Data.UserClubId];
            long cost = SeveranceOf(s);
            if (money.Cash < cost)
            {
                return StaffResult.NoCash;
            }

            money.Record(Data.Today, FinanceCategory.Wages, -cost);
            if (IsRespected(s))
            {
                foreach (Player p in Squad(Data.UserClubId))
                {
                    Moral(p.Id, -StaffCfg.FireMorale);
                }
            }

            Data.Staff.Remove(s);
            _staffRecords.Remove(s.Id);
            return StaffResult.Done;
        }

        /// <summary>El plantel lo quiere: si lo echan, baja el ánimo.</summary>
        /// <param name="s">Integrante del cuerpo técnico.</param>
        public bool IsRespected(StaffMember s) => s.Ability >= StaffCfg.RespectedAbility;

        /// <summary>Manda a alguien a un curso: sigue trabajando y al terminar suma un punto de capacidad (y cobra más).</summary>
        /// <param name="staffId">Integrante.</param>
        public StaffResult TrainStaff(int staffId)
        {
            StaffMember s = HasClub ? Data.Staff.Find(x => x.Id == staffId && x.ClubId == Data.UserClubId) : null;
            if (s == null)
            {
                return StaffResult.NotFound;
            }

            if (CourseWeeksLeft(s) > 0)
            {
                return StaffResult.AlreadyStudying;
            }

            if (s.Ability >= CeilingOf(s))
            {
                return StaffResult.AtCeiling;
            }

            ClubFinances money = Data.Finances[Data.UserClubId];
            long cost = CourseCostOf(s);
            if (money.Cash < cost)
            {
                return StaffResult.NoCash;
            }

            if (WageAfterCourse(s) - s.WeeklyWage > FreeWages)
            {
                return StaffResult.OverWageBudget;
            }

            money.Record(Data.Today, FinanceCategory.Operations, -cost);
            RecordOf(s).CourseEnd = Data.Today.AddDays(StaffCfg.CourseWeeks * DaysPerWeek);
            return StaffResult.Done;
        }

        // ---- Lo que aportan ----

        /// <summary>Capacidad media: de ahí para arriba el puesto suma y de ahí para abajo resta.</summary>
        public int StaffPivot => _cfg.Career.StaffAbilityPivot;

        /// <summary>Semanas que dura un curso.</summary>
        public int CourseWeeks => StaffCfg.CourseWeeks;

        private float Points(StaffRole role) => StaffAbility(role) - _cfg.Career.StaffAbilityPivot;

        /// <summary>Multiplicador del progreso de los jugadores por quien los entrena: el ayudante a los de campo y el entrenador de arqueros a los suyos.</summary>
        /// <param name="keeper">Arqueros.</param>
        public float CoachingGrowth(bool keeper) => HasClub ? 1f + StaffCfg.GrowthPerPoint * Points(keeper ? StaffRole.GoalkeeperCoach : StaffRole.AssistantCoach) : 1f;

        /// <summary>Multiplicador de la energía que se recupera cada día (preparador físico).</summary>
        public float StaffRecovery => HasClub ? 1f + StaffCfg.RecoveryPerPoint * Points(StaffRole.FitnessCoach) : 1f;

        /// <summary>Multiplicador de la posibilidad de lesionarse entrenando (preparador físico).</summary>
        public float StaffInjuryChance => HasClub ? Math.Max(0f, 1f - StaffCfg.InjuryChancePerPoint * Points(StaffRole.FitnessCoach)) : 1f;

        /// <summary>Multiplicador de los días que dura una lesión (médico).</summary>
        public float StaffInjuryLength => HasClub ? Math.Max(0.1f, 1f - StaffCfg.InjuryLengthPerPoint * Points(StaffRole.Physio)) : 1f;

        /// <summary>Ánimo que le devuelve el psicólogo en una semana a un jugador caído.</summary>
        /// <param name="morale">Ánimo del jugador (0–100).</param>
        public float StaffMoraleLift(float morale)
        {
            StaffMember s = StaffIn(StaffRole.Psychologist);
            return s == null || morale >= StaffCfg.MoraleTarget ? 0f : (StaffCfg.MoraleTarget - morale) * StaffCfg.MoralePerPoint * s.Ability;
        }

        /// <summary>
        /// Lo que aporta un puesto con cierta capacidad, en números para mostrar. Los de campo, arqueros y juveniles: cambio del progreso (%). Preparador:
        /// cambio de la recuperación y de las lesiones entrenando (%). Médico: cambio de la duración de las lesiones y de las recaídas (%). Psicólogo: parte de
        /// lo que le falta de ánimo que recupera por semana un jugador caído (%). Ojeador: semanas para un informe completo.
        /// </summary>
        /// <param name="role">Puesto.</param>
        /// <param name="ability">Capacidad; 0 = puesto vacío.</param>
        public (int First, int Second) StaffEffect(StaffRole role, int ability)
        {
            StaffConfig c = StaffCfg;
            int used = ability > 0 ? ability : c.VacantAbility, pivot = _cfg.Career.StaffAbilityPivot;
            float over = used - pivot;
            int Percent(float x) => (int)Math.Round(x * 100f);
            switch (role)
            {
                case StaffRole.FitnessCoach: return (Percent(c.RecoveryPerPoint * over), Percent(-c.InjuryChancePerPoint * over));
                case StaffRole.Physio:
                    float saving = _cfg.Career.Medical.PhysioRelapseSaving;
                    return (Percent(-c.InjuryLengthPerPoint * over), Percent((1f - used * saving) / (1f - pivot * saving) - 1f));
                case StaffRole.Psychologist: return (ability > 0 ? Percent(c.MoralePerPoint * ability) : 0, 0);
                case StaffRole.YouthCoach:
                    return (Percent(Football.Core.Management.YouthDevelopment.CoachFactor(DevSettings(), used) / Football.Core.Management.YouthDevelopment.CoachFactor(DevSettings(), pivot) - 1f), 0);
                case StaffRole.Scout: return ((int)Math.Ceiling(_scouting.DaysToKnow(used) / DaysPerWeek), 0);
                default: return (Percent(c.GrowthPerPoint * over), 0);
            }
        }

        private int YouthCoachAbility(int clubId) => HasClub && clubId == Data.UserClubId ? StaffAbility(StaffRole.YouthCoach)
            : Data.Staff.Find(s => s.ClubId == clubId && s.Role == StaffRole.YouthCoach)?.Ability ?? _cfg.Career.StaffAbilityPivot;

        // ---- Semana, candidatos y armado inicial ----

        /// <summary>Cada lunes: terminan los cursos y se renuevan los candidatos.</summary>
        internal void StaffWeek()
        {
            foreach (StaffMember s in Data.Staff.Where(s => s.ClubId == Data.UserClubId).ToList())
            {
                StaffRecord r = RecordOf(s);
                if (r.CourseEnd == DateTime.MinValue || r.CourseEnd > Data.Today)
                {
                    continue;
                }

                long wage = WageAfterCourse(s);
                r.CourseEnd = DateTime.MinValue;
                s.Ability = Math.Min(MaxAbility, s.Ability + 1);
                s.WeeklyWage = wage;
                _inbox.Post("news.staff_course", s.Name, Num(s.Ability));
            }

            if (StaffPoolDaysLeft == 0)
            {
                RefreshStaffPool();
            }
        }

        /// <summary>Completa el cuerpo técnico básico la primera vez que el usuario dirige un club (o al cargar una partida de antes) y suma sus sueldos al tope.</summary>
        private void EnsureStaff()
        {
            if (Data.TournamentOnly || !HasClub || _staffClub == Data.UserClubId)
            {
                return;
            }

            _staffClub = Data.UserClubId;
            ClubFinances money = Data.Finances[_staffClub];
            IRandom rng = new SeededRandom(Mix(_staffClub)).Fork("cuerpo-tecnico");
            foreach (StaffRole role in BasicRoles.Where(r => StaffIn(r) == null))
            {
                int ability = Clamp(MeanAbility(money.Reputation) + rng.NextInt(-2, 3), 1, MaxAbility);
                StaffMember s = NewStaff(role, ability, ability * _cfg.Career.StaffWagePerAbility, rng);
                s.ClubId = _staffClub;
                money.WeeklyWageBudget += s.WeeklyWage; // puestos que antes no existían: no le comen lugar al plantel
            }

            RefreshStaffPool();
        }

        private int MeanAbility(int reputation) => _cfg.Career.StaffAbilityPivot + (int)((reputation - 50) / StaffCfg.ReputationPerAbility);

        private void RefreshStaffPool()
        {
            foreach (StaffMember gone in Data.Staff.Where(s => !s.ClubId.HasValue && s.Role != StaffRole.Manager).ToList())
            {
                Data.Staff.Remove(gone);
                _staffRecords.Remove(gone.Id);
            }

            _staffPoolDate = Data.Today;
            IRandom rng = new SeededRandom(Mix(Data.Today.Ticks / TimeSpan.TicksPerDay)).Fork("candidatos-staff");
            int mean = MeanAbility(Data.Finances[Data.UserClubId].Reputation);
            foreach (StaffRole role in ManagedRoles)
            {
                for (int i = 0; i < StaffCfg.CandidatesPerRole; i++)
                {
                    int ability = Clamp((int)Math.Round(rng.NextGaussian(mean, StaffCfg.CandidateSpread)), 1, MaxAbility);
                    NewStaff(role, ability, (long)(StaffWageFor(ability) * (1.0 + StaffCfg.WageSpread * (2.0 * rng.NextFloat() - 1.0))), rng);
                }
            }
        }

        private StaffMember NewStaff(StaffRole role, int ability, long wage, IRandom rng)
        {
            int id = Math.Max(Data.Staff.Count == 0 ? 1 : Data.Staff.Max(s => s.Id) + 1, _history.NextStaffId);
            _history.NextStaffId = id + 1; // un solo generador: los técnicos que salen de los retiros no repiten este identificador
            var used = new HashSet<string>(Data.Staff.Select(s => s.Name));
            string name = null;
            for (int i = 0; i < 8 && (name == null || used.Contains(name)); i++)
            {
                name = RecruiterFirstNames[rng.NextInt(0, RecruiterFirstNames.Length)] + " " + RecruiterLastNames[rng.NextInt(0, RecruiterLastNames.Length)];
            }

            var made = new StaffMember { Id = id, Role = role, Ability = ability, WeeklyWage = wage, Name = name };
            Data.Staff.Add(made);
            RecordOf(made);
            return made;
        }

        // Lo que puede aprender alguien queda fijo desde que se lo conoce (sale de su identificador: igual en una partida cargada).
        private StaffRecord RecordOf(StaffMember s)
        {
            if (!_staffRecords.TryGetValue(s.Id, out StaffRecord r))
            {
                int[] room = StaffCfg.RoomToLearn;
                r = new StaffRecord { Ceiling = Math.Min(MaxAbility, s.Ability + new SeededRandom(Mix(s.Id)).Fork("techo-staff").NextInt(room[0], room[1] + 1)) };
                _staffRecords[s.Id] = r;
            }

            return r;
        }

        private void SyncStaff()
        {
            Data.Ops.Blobs[StaffKey] = string.Join(";", _staffRecords.OrderBy(r => r.Key).Where(r => Data.Staff.Any(s => s.Id == r.Key))
                .Select(r => string.Join("|", r.Key.ToString(Inv), r.Value.Ceiling.ToString(Inv), r.Value.CourseEnd.Ticks.ToString(Inv))));
            Data.Ops.Blobs[StaffPoolKey] = _staffPoolDate.Ticks.ToString(Inv) + "|" + _staffClub.ToString(Inv);
        }

        private void RestoreStaff()
        {
            _staffRecords.Clear();
            _staffPoolDate = DateTime.MinValue;
            _staffClub = 0;
            foreach (string[] f in Records(StaffKey, 3))
            {
                _staffRecords[int.Parse(f[0], Inv)] = new StaffRecord { Ceiling = int.Parse(f[1], Inv), CourseEnd = new DateTime(long.Parse(f[2], Inv)) };
            }

            foreach (string[] f in Records(StaffPoolKey, 2))
            {
                _staffPoolDate = new DateTime(long.Parse(f[0], Inv));
                _staffClub = int.Parse(f[1], Inv);
            }
        }
    }
}

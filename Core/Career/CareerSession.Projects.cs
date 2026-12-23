using System;
using System.Collections.Generic;
using System.Linq;
using Football.Core.Domain;
using Football.Core.Management;

namespace Football.Core.Career
{
    /// <summary>Proyectos grandes del club: varias etapas, uno por vez.</summary>
    public enum ClubProjectKind
    {
        /// <summary>Complejo de inferiores: mejores juveniles en cada camada.</summary>
        YouthComplex,
        /// <summary>Centro de alto rendimiento: el plantel crece más y se lesiona menos al entrenar.</summary>
        PerformanceCentre,
        /// <summary>Nueva bandeja del estadio: más lugares.</summary>
        StadiumTier,
        /// <summary>Museo y marca: ingresos fijos todos los meses y más prestigio.</summary>
        Museum
    }

    /// <summary>Qué pasó al pedir un proyecto.</summary>
    public enum ProjectResult
    {
        /// <summary>Empezó la primera etapa.</summary>
        Ok,
        /// <summary>Ya hay otro proyecto en marcha.</summary>
        Busy,
        /// <summary>Ese proyecto ya está terminado.</summary>
        Finished,
        /// <summary>No alcanza la caja para la primera etapa.</summary>
        NoMoney
    }

    /// <summary>Avance de un proyecto de un club (se guarda con la partida).</summary>
    public sealed class ClubProject
    {
        /// <summary>Club.</summary>
        public int ClubId;
        /// <summary>Proyecto.</summary>
        public ClubProjectKind Kind;
        /// <summary>Etapas terminadas (cada una ya da su beneficio).</summary>
        public int StagesDone;
        /// <summary>Semanas que le quedan a la etapa en obra (0 si espera dinero o ya terminó).</summary>
        public int WeeksLeft;
    }

    // Proyectos plurianuales y presión por invertir. Cada etapa se paga al empezar y da su parte del beneficio al terminar; si no alcanza la caja, la obra espera.
    // La directiva y los hinchas se quejan de a poco cuando la caja crece y no se invierte: baja la relación con los socios y la popularidad, pero nunca hasta el despido.
    // Estado en OperationsState.Blobs: "projects" ("club|proyecto|etapas|semanas;…") e "invest" ("club|meses|presión").
    public sealed partial class CareerSession
    {
        private const string ProjectsKey = "projects", InvestKey = "invest";
        private List<ClubProject> _projects;

        private ProjectConfig ProjectCfg => _cfg.Career.Projects;

        private InvestmentConfig InvestCfg => _cfg.Career.Investment;

        private List<ClubProject> Projects
        {
            get
            {
                if (_projects == null)
                {
                    _projects = new List<ClubProject>();
                    foreach (string[] f in Records(ProjectsKey, 4))
                    {
                        _projects.Add(new ClubProject
                        {
                            ClubId = int.Parse(f[0], Inv), Kind = (ClubProjectKind)int.Parse(f[1], Inv), StagesDone = int.Parse(f[2], Inv), WeeksLeft = int.Parse(f[3], Inv)
                        });
                    }
                }

                return _projects;
            }
        }

        private void SyncProjects() => Data.Ops.Blobs[ProjectsKey] =
            string.Join(";", Projects.Select(p => p.ClubId.ToString(Inv) + "|" + ((int)p.Kind).ToString(Inv) + "|" + p.StagesDone.ToString(Inv) + "|" + p.WeeksLeft.ToString(Inv)));

        /// <summary>Avance de un proyecto del club del usuario (null si nunca empezó).</summary>
        /// <param name="kind">Proyecto.</param>
        public ClubProject ProjectOf(ClubProjectKind kind) => Projects.Find(p => p.ClubId == Data.UserClubId && p.Kind == kind);

        /// <summary>Proyecto del usuario sin terminar (null si no hay): en obra o esperando dinero para la próxima etapa.</summary>
        public ClubProject ActiveProject => Projects.Find(p => p.ClubId == Data.UserClubId && p.StagesDone < ProjectCfg.Stages[(int)p.Kind]);

        /// <summary>Costo de una etapa.</summary>
        /// <param name="kind">Proyecto.</param>
        public long ProjectStageCost(ClubProjectKind kind) => ProjectCfg.StageCost[(int)kind];

        /// <summary>Etapas y semanas de cada una.</summary>
        /// <param name="kind">Proyecto.</param>
        public (int Stages, int WeeksPerStage) ProjectPlan(ClubProjectKind kind) => (ProjectCfg.Stages[(int)kind], ProjectCfg.StageWeeks[(int)kind]);

        /// <summary>Fecha estimada en que termina un proyecto en obra, si nunca falta plata para la etapa siguiente (null si no está en obra).</summary>
        /// <param name="kind">Proyecto.</param>
        public DateTime? ProjectEnd(ClubProjectKind kind)
        {
            ClubProject p = ProjectOf(kind);
            if (p == null || p.WeeksLeft == 0)
            {
                return null;
            }

            int after = ProjectCfg.Stages[(int)kind] - p.StagesDone - 1;
            return Data.Today.AddDays(DaysPerWeek * (p.WeeksLeft + after * ProjectCfg.StageWeeks[(int)kind]));
        }

        /// <summary>Empieza un proyecto: paga la primera etapa.</summary>
        /// <param name="kind">Proyecto.</param>
        public ProjectResult StartProject(ClubProjectKind kind)
        {
            if (ProjectOf(kind) is ClubProject old && old.StagesDone >= ProjectCfg.Stages[(int)kind])
            {
                return ProjectResult.Finished;
            }

            if (ActiveProject != null)
            {
                return ProjectResult.Busy;
            }

            var project = new ClubProject { ClubId = Data.UserClubId, Kind = kind };
            if (!PayStage(project))
            {
                return ProjectResult.NoMoney;
            }

            Projects.Add(project);
            SyncProjects();
            return ProjectResult.Ok;
        }

        private bool PayStage(ClubProject p)
        {
            ClubFinances f = Data.Finances[p.ClubId];
            long cost = ProjectStageCost(p.Kind);
            if (f.Cash < cost)
            {
                return false;
            }

            f.Record(Data.Today, FinanceCategory.Construction, -cost);
            p.WeeksLeft = ProjectCfg.StageWeeks[(int)p.Kind];
            return true;
        }

        private void ProjectsWeek()
        {
            ClubProject p = Data.TournamentOnly ? null : ActiveProject;
            if (p == null)
            {
                return;
            }

            if (p.WeeksLeft == 0)
            {
                PayStage(p); // esperaba dinero: retoma en cuanto alcanza
            }
            else if (--p.WeeksLeft == 0)
            {
                p.StagesDone++;
                int total = ProjectCfg.Stages[(int)p.Kind];
                ApplyStage(p.Kind);
                string name = "project.name." + ((int)p.Kind).ToString(Inv);
                if (p.StagesDone >= total)
                {
                    _inbox.Post("news.project_done", name);
                }
                else
                {
                    _inbox.Post("news.project_stage", name, Num(p.StagesDone), Num(total));
                    if (!PayStage(p))
                    {
                        _inbox.Post("news.project_waiting", name, FormatMoney(ProjectStageCost(p.Kind)));
                    }
                }
            }

            SyncProjects();
        }

        private void ApplyStage(ClubProjectKind kind)
        {
            if (kind == ClubProjectKind.StadiumTier)
            {
                UserStadium.Capacity += ProjectCfg.SeatsPerStage;
            }
            else if (kind == ClubProjectKind.Museum)
            {
                ClubFinances f = Data.Finances[Data.UserClubId];
                f.Reputation = Math.Min(MaxReputation, f.Reputation + ProjectCfg.ReputationPerStage);
            }
        }

        private int StagesOf(int clubId, ClubProjectKind kind) => Projects.Find(p => p.ClubId == clubId && p.Kind == kind)?.StagesDone ?? 0;

        /// <summary>Potencial medio que suma el complejo de inferiores a cada camada del club.</summary>
        internal float YouthProjectBonus(int clubId) => StagesOf(clubId, ClubProjectKind.YouthComplex) * ProjectCfg.YouthPotentialPerStage;

        /// <summary>Crecimiento del plantel del usuario por el predio de entrenamiento y el centro de alto rendimiento (1 = sin mejoras).</summary>
        public float FacilityGrowth() =>
            1f + (Data.Facilities[Data.UserClubId][FacilityKind.TrainingGround].Level - 1) * ProjectCfg.GrowthPerTrainingLevel
               + StagesOf(Data.UserClubId, ClubProjectKind.PerformanceCentre) * ProjectCfg.GrowthPerStage;

        private float ProjectInjuryFactor() => Math.Max(0f, 1f - StagesOf(Data.UserClubId, ClubProjectKind.PerformanceCentre) * ProjectCfg.InjuryCutPerStage);

        private void ProjectsMonth(DateTime date)
        {
            long income = StagesOf(Data.UserClubId, ClubProjectKind.Museum) * ProjectCfg.MuseumMonthlyIncome;
            if (income > 0)
            {
                Data.Finances[Data.UserClubId].Record(date, FinanceCategory.Merchandise, income);
            }
        }

        // ------------------------------------------------------------------ presión por invertir

        private (int Months, float Pressure) Invest
        {
            get
            {
                string[] f = Records(InvestKey, 3).FirstOrDefault();
                return f != null && f[0] == Data.UserClubId.ToString(Inv) ? (int.Parse(f[1], Inv), float.Parse(f[2], Inv)) : (0, 0f);
            }
            set => Data.Ops.Blobs[InvestKey] = Data.UserClubId.ToString(Inv) + "|" + value.Months.ToString(Inv) + "|" + value.Pressure.ToString("0.##", Inv);
        }

        /// <summary>Presión de la directiva y de los hinchas para que se invierta la caja (0 a 100).</summary>
        public float InvestmentPressure => Invest.Pressure;

        /// <summary>Lo que se invirtió en los últimos doce meses: fichajes y obras.</summary>
        public long InvestedLastYear()
        {
            DateTime from = Data.Today.AddYears(-1);
            return -Data.Finances[Data.UserClubId].Ledger
                .Where(e => e.Date > from && e.Amount < 0 && (e.Category == FinanceCategory.Transfers || e.Category == FinanceCategory.Construction)).Sum(e => e.Amount);
        }

        /// <summary>Lo que se espera que invierta el club en un año: una parte de lo que sobra por encima de la reserva razonable (0 si no sobra).</summary>
        public long ExpectedInvestment()
        {
            ClubFinances f = Data.Finances[Data.UserClubId];
            double spare = f.Cash - f.CurrentIncome(Data.Today.AddYears(-1)) * (double)InvestCfg.CushionShare;
            return spare <= 0 ? 0L : (long)(spare * InvestCfg.ExpectedShare);
        }

        /// <summary>Revisión mensual: sube o baja la presión, avisa al cruzar cada nivel y cobra el malestar.</summary>
        /// <returns>Verdadero si hay dinero parado (la directiva no premia que la caja siga creciendo).</returns>
        private bool InvestmentMonth()
        {
            InvestmentConfig c = InvestCfg;
            (int months, float before) = Invest;
            months++;
            long expected = ExpectedInvestment(), invested = InvestedLastYear();
            bool idle = months > c.GraceMonths && invested < expected;
            float after = idle ? Math.Min(100f, before + c.PressurePerMonth * (1f - (float)((double)invested / expected))) : Math.Max(0f, before - c.ReliefPerMonth);
            Invest = (months, after);
            bool Crossed(float level) => before < level && after >= level;
            if (Crossed(c.BoardLevel))
            {
                _inbox.Post("news.invest_board", FormatMoney(expected - invested));
            }

            if (Crossed(c.FansLevel))
            {
                _inbox.Post("news.invest_fans");
            }

            if (Crossed(c.UltimatumLevel))
            {
                _inbox.Post("news.invest_ultimatum");
            }

            if (before >= c.BoardLevel && after < c.BoardLevel)
            {
                _inbox.Post("news.invest_thanks");
            }

            if (idle && after >= c.FansLevel)
            {
                Data.Supporters.Relation = Math.Max(0f, Data.Supporters.Relation - c.FansRelationPerMonth);
            }

            if (idle && after >= c.UltimatumLevel && Data.Manager.Popularity > c.PopularityFloor)
            {
                Data.Manager.Popularity = Math.Max(c.PopularityFloor, Data.Manager.Popularity - c.PopularityPerMonth); // desgasta, pero esto solo nunca lleva al despido
            }

            return idle;
        }

        internal bool TestInvestmentMonth() => InvestmentMonth();

        internal void TestProjectsWeek() => ProjectsWeek();
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using Football.Core.Domain;
using Football.Core.Management;

namespace Football.Core.Career
{
    /// <summary>De dónde sale una obra del club.</summary>
    public enum ClubWorkArea
    {
        /// <summary>Remodelación del estadio (tribunas, estacionamiento, equipamiento, servicios, tienda o pintura).</summary>
        Stadium,
        /// <summary>Instalación del club (predio, cantera o departamento médico).</summary>
        Facility,
        /// <summary>Proyecto de varias etapas.</summary>
        Project
    }

    /// <summary>Una obra en marcha del club, venga de donde venga, con los mismos datos para todas.</summary>
    public sealed class ClubWork
    {
        /// <summary>De dónde sale.</summary>
        public ClubWorkArea Area;
        /// <summary>Qué se hace: <see cref="RemodelCategory"/>, <see cref="FacilityKind"/> o <see cref="ClubProjectKind"/>, según el área.</summary>
        public int Kind;
        /// <summary>Nivel al que se llega; en un proyecto, la etapa en obra (desde 1).</summary>
        public int Level;
        /// <summary>Etapas del proyecto (1 en las demás obras).</summary>
        public int Stages = 1;
        /// <summary>Lugares que suma, si es un plan de tribunas (0 en las demás obras).</summary>
        public int Seats;
        /// <summary>Lo que ya se pagó.</summary>
        public long Paid;
        /// <summary>Lo que cuesta completa.</summary>
        public long Total;
        /// <summary>Semanas que faltan para terminarla completa.</summary>
        public int WeeksLeft;
        /// <summary>Semanas que lleva en total.</summary>
        public int TotalWeeks;
        /// <summary>Está parada porque falta dinero para la etapa siguiente.</summary>
        public bool Waiting;
        /// <summary>Día en que termina (sin fecha si está parada).</summary>
        public DateTime? End;

        /// <summary>Avance de 0 a 1.</summary>
        public float Progress => TotalWeeks <= 0 ? 0f : Math.Max(0f, Math.Min(1f, 1f - (float)WeeksLeft / TotalWeeks));
    }

    // Todas las obras del club en una sola lista: las del estadio, las de las instalaciones y el proyecto en marcha.
    public sealed partial class CareerSession
    {
        private static readonly string[] FinishedWorkNews = { "news.stadium_work_done", "news.stands_built", "news.stadium_painted", "news.facility_upgraded", "news.project_stage", "news.project_done" };

        /// <summary>Obras en marcha del club del usuario: primero la que termina antes y al final las que esperan dinero.</summary>
        /// <returns>Lista nueva (vacía si no hay obras).</returns>
        public List<ClubWork> WorksInProgress()
        {
            var list = new List<ClubWork>();
            foreach (RemodelWork w in UserStadium.Works)
            {
                list.Add(new ClubWork
                {
                    Area = ClubWorkArea.Stadium, Kind = (int)w.Category, Level = w.Tier, Seats = w.Seats, Paid = w.Cost, Total = w.Cost, WeeksLeft = w.RemainingWeeks, TotalWeeks = w.TotalWeeks
                });
            }

            foreach (Facility f in Data.Facilities[Data.UserClubId].All)
            {
                if (f.WeeksToFinish > 0)
                {
                    long cost = Finance.UpgradeCost(f.Level + 1);
                    list.Add(new ClubWork
                    {
                        Area = ClubWorkArea.Facility, Kind = (int)f.Kind, Level = f.Level + 1, Paid = cost, Total = cost,
                        WeeksLeft = f.WeeksToFinish, TotalWeeks = Math.Max(f.WeeksToFinish, Finance.UpgradeWeeks(f.Level + 1))
                    });
                }
            }

            if (ActiveProject is ClubProject p)
            {
                (int stages, int weeks) = ProjectPlan(p.Kind);
                long stage = ProjectStageCost(p.Kind);
                bool waiting = p.WeeksLeft == 0;
                int unpaid = stages - p.StagesDone - (waiting ? 0 : 1);
                list.Add(new ClubWork
                {
                    Area = ClubWorkArea.Project, Kind = (int)p.Kind, Level = p.StagesDone + 1, Stages = stages, Paid = (stages - unpaid) * stage, Total = stages * stage,
                    WeeksLeft = p.WeeksLeft + unpaid * weeks, TotalWeeks = stages * weeks, Waiting = waiting
                });
            }

            foreach (ClubWork w in list)
            {
                w.End = w.Waiting ? (DateTime?)null : DayAfterWeeks(w.WeeksLeft);
            }

            return list.OrderBy(w => w.Waiting).ThenBy(w => w.WeeksLeft).ToList();
        }

        /// <summary>Avisos de obras terminadas que siguen en el buzón, del más nuevo al más viejo.</summary>
        /// <param name="max">Cuántos como mucho.</param>
        public List<NewsItem> FinishedWorks(int max) => Inbox.Items.Where(n => Array.IndexOf(FinishedWorkNews, n.Key) >= 0).Take(max).ToList();

        // Las semanas de obra se descuentan los lunes: el día en que se cumplen las que faltan.
        private DateTime DayAfterWeeks(int weeks) =>
            Data.Today.AddDays(DaysPerWeek * weeks - ((int)Data.Today.DayOfWeek + DaysPerWeek - 1) % DaysPerWeek);
    }
}

using System;
using Football.Core.Data;
using Football.Core.Domain;
using Football.Core.Management;
using UnityEngine;

namespace Football.Game
{
    /// <summary>
    /// Cómo se ve el estadio de un partido: cuánta gente hay (la ocupación que calcula el núcleo), cuántos anillos de
    /// tribuna tiene según su capacidad y si hay una obra de tribunas en curso (andamios). Lo usan el estadio 3D y la vista
    /// isométrica de la pantalla de remodelación, así los dos muestran lo mismo.
    /// </summary>
    public struct StadiumLook
    {
        /// <summary>Anillos de tribuna como máximo.</summary>
        public const int MaxTiers = 4;
        /// <summary>Con tantos anillos o más, la tribuna lleva techo.</summary>
        public const int RoofMinTiers = 2;
        /// <summary>Asientos que representa cada anillo.</summary>
        public const int SeatsPerTier = 20000;

        /// <summary>Ocupación (0–1).</summary>
        public float Attendance;
        /// <summary>Nombre del estadio (vacío si no se conoce, como en los amistosos).</summary>
        public string Name;
        /// <summary>Anillos de tribuna (1–4).</summary>
        public int Tiers;
        /// <summary>De quién es el estadio: con ese nombre se busca su estilo (<see cref="StadiumStyles"/>). Sin indicar, el estadio de siempre con <see cref="Tiers"/> anillos.</summary>
        public string Club;
        /// <summary>Capacidad (0 = la aproximada del club).</summary>
        public int Capacity;
        /// <summary>Hay una ampliación de tribunas en obra.</summary>
        public bool StandsWork;
        /// <summary>Bandejas construidas en la carrera (null = ninguna).</summary>
        public StandBuild Built;
        /// <summary>Pintura, colores y tribunas de pie (null = como nuevo y como siempre).</summary>
        public StandPaint Paint;
        /// <summary>Tribunas en obra: un bit por <see cref="StandSide"/> (0 = la de enfrente, si <see cref="StandsWork"/>).</summary>
        public int WorkSides;
        /// <summary>Clima del partido (oscurece la imagen, moja el césped y hace llover).</summary>
        public MatchWeather Weather;
        /// <summary>Árbitro, VAR, césped y altura (null = sin definir: los amistosos lo sortean).</summary>
        public MatchConditions Conditions;

        /// <summary>Se juega un clásico: papelitos, humo de colores y más banderas y trapos (<see cref="DerbyTuning"/>).</summary>
        public bool Derby;

        /// <summary>Desgaste del césped (0 a 1).</summary>
        public float Wear => Conditions?.PitchWear ?? 0f;

        /// <summary>Estadio lleno con todas las tribunas (amistosos y partidos fuera de la carrera).</summary>
        public static StadiumLook Full => new StadiumLook { Attendance = 1f, Tiers = MaxTiers };

        /// <summary>Anillos según la capacidad.</summary>
        public static int TiersFor(int capacity) => Mathf.Clamp(Mathf.CeilToInt(capacity / (float)SeatsPerTier), 1, MaxTiers);

        private static StadiumStyles _styles;

        /// <summary>Estilos de los estadios (<c>Resources/stadiums.json</c>); sin el archivo, cada club tiene uno que sale de su nombre.</summary>
        public static StadiumStyles Styles
        {
            get
            {
                if (_styles == null)
                {
                    TextAsset asset = Resources.Load<TextAsset>("stadiums");
                    try
                    {
                        _styles = asset != null ? JsonUtility.FromJson<StadiumStyles>(asset.text) : null;
                    }
                    catch (Exception e)
                    {
                        Debug.LogWarning("Football: no se pudieron leer los estadios: " + e.Message);
                    }

                    _styles = _styles ?? new StadiumStyles();
                }

                return _styles;
            }
        }

        /// <summary>Completa de quién es el estadio y cuánta gente entra, si quien armó el partido no lo dijo.</summary>
        /// <param name="host">Equipo dueño de casa.</param>
        public void Belong(TeamDefinition host)
        {
            if (host == null)
            {
                return;
            }

            if (string.IsNullOrEmpty(Club))
            {
                Club = host.Name;
            }

            if (Capacity <= 0 && Club == host.Name)
            {
                int known = host.Club?.Capacity ?? 0;
                Capacity = known > 0 ? known : Styles.Of(Club).Capacity;
            }

            if (string.IsNullOrEmpty(Name))
            {
                Name = host.Club?.Stadium;
            }
        }

        /// <summary>Aspecto del estadio de un partido guardado: los guardados antes de D-347 solo traen los anillos: la capacidad se deduce del club y, si no coincide (el estadio creció), de los anillos.</summary>
        /// <param name="host">Equipo dueño de casa.</param>
        public void Recall(TeamDefinition host)
        {
            int known = host?.Club?.Capacity ?? 0;
            if (!string.IsNullOrEmpty(Name) && !string.IsNullOrEmpty(host?.Club?.Stadium) && Name != host.Club.Stadium)
            {
                Club = Name; // la sede de un torneo de verano
                Capacity = Capacity > 0 ? Capacity : Tiers * SeatsPerTier;
            }
            else if (Capacity <= 0 && known > 0 && TiersFor(known) != Tiers && Tiers < MaxTiers)
            {
                Capacity = Tiers * SeatsPerTier;
            }
        }

        /// <summary>Aspecto de un estadio de la carrera con la ocupación esperada.</summary>
        public static StadiumLook From(StadiumState stadium, float attendance, MatchWeather weather = MatchWeather.Sunny) => new StadiumLook
        {
            Weather = weather,
            Name = stadium.Name,
            Attendance = Mathf.Clamp01(attendance),
            Tiers = TiersFor(stadium.ShapeCapacity),
            Capacity = stadium.ShapeCapacity,
            StandsWork = stadium.ActiveWork(RemodelCategory.Stands) != null || Changing(stadium) != 0,
            Built = stadium.Built,
            WorkSides = SidesOf(stadium.ActiveWork(RemodelCategory.Stands)?.Plan) | Changing(stadium),
            Paint = stadium.Paint.Clone()
        };

        private static int Changing(StadiumState stadium) => stadium.ActiveWork(RemodelCategory.Look)?.Changed ?? 0;

        private static int SidesOf(int[] plan)
        {
            int sides = 0;
            for (int i = 0; plan != null && i < plan.Length; i++)
            {
                sides |= plan[i] > 0 ? 1 << i : 0;
            }

            return sides;
        }
    }
}

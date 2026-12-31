using Football.Core.Common;
using System.Collections.Generic;
using System.Globalization;
using Football.Core.Domain;
using Football.Core.MatchCore;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Mapa de tiros y zonas de ataque del partido en pausa o terminado. Muestra solo los dos tramos de ataque: el rival a la izquierda y tu equipo a la derecha.
    /// El punto es más grande cuanto mejor era la ocasión, los goles llevan borde dorado y van encima de todo, y los desviados se ven apagados.
    /// </summary>
    public sealed class ShotMapView
    {
        private const int MaxDots = 80;
        private const float LineThickness = 3f, MinDot = 14f, MaxDot = 34f, XgForMaxDot = 0.5f, OffTargetMix = 0.45f, GoalRing = 10f, DarkRing = 4f;
        private const float DepthMeters = 41f, WidthMeters = 49f; // tramo de cancha que entra en cada panel; lo que quede afuera se dibuja en el borde
        private const float Gap = 20f, GoalDepth = 6f, SpotSize = 7f;
        private static readonly Color Grass = new Color(0.10f, 0.23f, 0.15f, 1f), Chalk = new Color(1f, 1f, 1f, 0.35f), Outline = new Color(0.03f, 0.06f, 0.05f, 1f);
        private static readonly Color Own = new Color(0.36f, 0.68f, 1f), Rival = new Color(0.95f, 0.42f, 0.36f);

        private readonly GameObject _root;
        private readonly Half[] _halves = new Half[2];
        private readonly Text[] _zones = new Text[2];
        private readonly List<ShotRecord> _order = new List<ShotRecord>(MaxDots);

        /// <summary>Crea el mapa.</summary>
        /// <param name="parent">Pantalla.</param>
        /// <param name="center">Centro del mapa.</param>
        /// <param name="size">Tamaño de los dos tramos juntos.</param>
        /// <param name="compact">En la pausa, las etiquetas entran entre las otras dos columnas.</param>
        public ShotMapView(Transform parent, Vector2 center, Vector2 size, bool compact = false)
        {
            Image root = UiKit.Panel(parent, "MapaTiros", UiKit.Reference * 0.5f, UiKit.Reference, Color.clear);
            _root = root.gameObject;
            Transform t = root.transform;
            float top = center.y + size.y * 0.5f;
            float labelWidth = size.x + (compact ? 50f : 100f);
            UiKit.Label(t, "Titulo", new Vector2(center.x, top + 57f), new Vector2(size.x, 36f), Locale.Get("result.shot_map"), 26, UiTheme.AccentText);
            UiKit.Label(t, "Leyenda", new Vector2(center.x, top + 20f), new Vector2(labelWidth, 32f), Locale.Get(compact ? "dt.legend" : "result.shot_legend"), 22, UiTheme.TextDim);
            var half = new Vector2((size.x - Gap) * 0.5f, size.y);
            float shift = (half.x + Gap) * 0.5f;
            _halves[0] = new Half(t, center + new Vector2(shift, 0f), half, true);
            _halves[1] = new Half(t, center - new Vector2(shift, 0f), half, false);
            for (int i = 0; i < _zones.Length; i++)
            {
                _zones[i] = UiKit.Label(t, "Zonas" + i, new Vector2(center.x, center.y - size.y * 0.5f - 30f - i * 42f), new Vector2(labelWidth, 40f), string.Empty, 24, i == 0 ? Own : Rival);
            }
        }

        /// <summary>Muestra el partido, u oculta el mapa si no hay informe.</summary>
        /// <param name="report">Informe del partido, o null.</param>
        /// <param name="pitch">Medidas de la cancha en la que se jugó.</param>
        public void Show(MatchReport report, PitchConfig pitch)
        {
            _root.SetActive(report != null);
            if (report == null)
            {
                return;
            }

            _order.Clear();
            foreach (ShotRecord shot in report.Shots)
            {
                if (shot.Located)
                {
                    _order.Add(shot);
                }
            }

            // Primero los puntos grandes y al final los goles: así ninguno queda tapado.
            _order.Sort((a, b) => a.Goal != b.Goal ? (a.Goal ? 1 : -1) : b.Xg.CompareTo(a.Xg));
            for (int t = 0; t < _halves.Length; t++)
            {
                _halves[t].Show(_order, t, pitch);
                _zones[t].text = ZoneText(report.Teams[t]);
            }
        }

        /// <summary>Tramo de ataque de un equipo.</summary>
        private sealed class Half
        {
            private readonly Vector2 _size;
            private readonly bool _right;
            private readonly Image[] _dots = new Image[MaxDots], _rings = new Image[MaxDots];
            private readonly Image[] _area, _goalArea;
            private readonly Image _goal, _spot;

            /// <summary>Crea el tramo.</summary>
            /// <param name="parent">Mapa.</param>
            /// <param name="center">Centro.</param>
            /// <param name="size">Tamaño.</param>
            /// <param name="right">Ataca hacia la derecha.</param>
            public Half(Transform parent, Vector2 center, Vector2 size, bool right)
            {
                _size = size;
                _right = right;
                Transform pitch = UiKit.Panel(parent, right ? "AtaquePropio" : "AtaqueRival", center, size, Grass).transform;
                Fit(Box(pitch), size.x, size.y);
                _area = Box(pitch);
                _goalArea = Box(pitch);
                _goal = UiKit.Panel(pitch, "Arco", Vector2.zero, Vector2.one, Color.white);
                _spot = UiKit.Panel(pitch, "PuntoPenal", Vector2.zero, new Vector2(SpotSize, SpotSize), Chalk, true);
                for (int i = 0; i < MaxDots; i++)
                {
                    _rings[i] = UiKit.Panel(pitch, "Borde" + i, Vector2.zero, Vector2.one, Outline, true);
                    _dots[i] = UiKit.Panel(pitch, "Tiro" + i, Vector2.zero, Vector2.one, Own, true);
                }
            }

            /// <summary>Dibuja los tiros de un equipo.</summary>
            /// <param name="shots">Todos los tiros, en el orden en que se dibujan.</param>
            /// <param name="team">Equipo de este tramo.</param>
            /// <param name="pitch">Medidas de la cancha.</param>
            public void Show(List<ShotRecord> shots, int team, PitchConfig pitch)
            {
                float depth = Mathf.Min(DepthMeters, pitch.Length * 0.5f), width = Mathf.Min(WidthMeters, pitch.Width);
                float sx = _size.x / depth, sy = _size.y / width;
                Fit(_area, pitch.PenaltyAreaDepth * sx, 2f * pitch.PenaltyAreaHalfWidth * sy);
                Fit(_goalArea, pitch.GoalAreaDepth * sx, 2f * pitch.GoalAreaHalfWidth * sy);
                _goal.rectTransform.anchoredPosition = At(-GoalDepth * 0.5f, _size.y * 0.5f);
                _goal.rectTransform.sizeDelta = new Vector2(GoalDepth, pitch.GoalWidth * sy);
                _spot.rectTransform.anchoredPosition = At(pitch.PenaltySpotDistance * sx, _size.y * 0.5f);
                int used = 0;
                for (int i = 0; i < shots.Count && used < MaxDots; i++)
                {
                    ShotRecord shot = shots[i];
                    if (shot.Team != team)
                    {
                        continue;
                    }

                    // Mirando hacia la derecha, la banda izquierda queda arriba; hacia la izquierda, abajo.
                    float side = (_right ? -shot.Side : shot.Side) * pitch.Width * 0.5f * sy;
                    Vector2 at = At(Mathf.Clamp((1f - shot.Along) * pitch.Length * sx, 0f, _size.x), Mathf.Clamp(_size.y * 0.5f + side, 0f, _size.y));
                    float dot = Mathf.Lerp(MinDot, MaxDot, shot.Xg / XgForMaxDot);
                    Color color = team == 0 ? Own : Rival;
                    Place(_rings[used], at, dot + (shot.Goal ? GoalRing : DarkRing), shot.Goal ? UiTheme.Gold : Outline);
                    Place(_dots[used], at, dot, shot.OnTarget || shot.Goal ? color : Color.Lerp(Grass, color, OffTargetMix));
                    used++;
                }

                for (int i = used; i < MaxDots; i++)
                {
                    _dots[i].gameObject.SetActive(false);
                    _rings[i].gameObject.SetActive(false);
                }
            }

            // Punto del tramo a una distancia de la línea de fondo.
            private Vector2 At(float fromGoalLine, float y) => new Vector2(_right ? _size.x - fromGoalLine : fromGoalLine, y);

            private static Image[] Box(Transform pitch)
            {
                var lines = new Image[4];
                for (int i = 0; i < lines.Length; i++)
                {
                    lines[i] = UiKit.Panel(pitch, "Linea", Vector2.zero, Vector2.one, Chalk);
                }

                return lines;
            }

            // Rectángulo apoyado en la línea de fondo y centrado en el arco (oculto si no tiene tamaño: el potrero no tiene área chica).
            private void Fit(Image[] lines, float depth, float width)
            {
                float mid = _size.y * 0.5f;
                Line(lines[0], At(depth * 0.5f, mid + width * 0.5f), new Vector2(depth, LineThickness), depth > 0f);
                Line(lines[1], At(depth * 0.5f, mid - width * 0.5f), new Vector2(depth, LineThickness), depth > 0f);
                Line(lines[2], At(0f, mid), new Vector2(LineThickness, width), depth > 0f);
                Line(lines[3], At(depth, mid), new Vector2(LineThickness, width), depth > 0f);
            }

            private static void Line(Image image, Vector2 at, Vector2 size, bool visible)
            {
                image.gameObject.SetActive(visible);
                image.rectTransform.anchoredPosition = at;
                image.rectTransform.sizeDelta = size;
            }

            private static void Place(Image image, Vector2 at, float size, Color color)
            {
                image.gameObject.SetActive(true);
                image.rectTransform.anchoredPosition = at;
                image.rectTransform.sizeDelta = new Vector2(size, size);
                image.color = color;
            }
        }

        private static string ZoneText(TeamReport team)
        {
            int[] z = team.AttackZones;
            float total = z == null ? 0f : z[0] + z[1] + z[2];
            return total <= 0f
                ? string.Format(Locale.Get("result.zones_none"), team.Name)
                : string.Format(NumberText.Format, Locale.Get("result.zones"), team.Name, Mathf.RoundToInt(100f * z[0] / total), Mathf.RoundToInt(100f * z[1] / total), Mathf.RoundToInt(100f * z[2] / total));
        }
    }
}

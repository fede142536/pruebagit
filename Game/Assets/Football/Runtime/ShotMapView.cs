using System.Globalization;
using Football.Core.Domain;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Mapa de tiros y zonas de ataque del partido que terminó. Tu equipo ataca siempre hacia la derecha y el rival hacia la izquierda; el punto es más
    /// grande cuanto mejor era la ocasión, los goles van en dorado y los desviados, apagados.
    /// </summary>
    public sealed class ShotMapView
    {
        private const int MaxDots = 80;
        private const float LineThickness = 3f, MinDot = 14f, MaxDot = 42f, XgForMaxDot = 0.5f, OffTargetAlpha = 0.4f, GoalRing = 8f;
        private const float AreaDepth = 0.157f, AreaWidth = 0.593f, CircleShare = 0.174f; // proporciones de una cancha de 105 × 68
        private static readonly Color Grass = new Color(0.10f, 0.23f, 0.15f, 0.95f), Chalk = new Color(1f, 1f, 1f, 0.35f);
        private static readonly Color Own = new Color(0.36f, 0.68f, 1f), Rival = new Color(0.95f, 0.42f, 0.36f);

        private readonly GameObject _root;
        private readonly RectTransform _pitch;
        private readonly Vector2 _size;
        private readonly Image[] _dots = new Image[MaxDots], _rings = new Image[MaxDots];
        private readonly Text[] _zones = new Text[2];

        /// <summary>Crea el mapa.</summary>
        /// <param name="parent">Pantalla.</param>
        /// <param name="center">Centro de la cancha dibujada.</param>
        /// <param name="size">Tamaño de la cancha dibujada.</param>
        public ShotMapView(Transform parent, Vector2 center, Vector2 size)
        {
            _size = size;
            Image root = UiKit.Panel(parent, "MapaTiros", UiKit.Reference * 0.5f, UiKit.Reference, Color.clear);
            _root = root.gameObject;
            Transform t = root.transform;
            UiKit.Label(t, "Titulo", new Vector2(center.x, center.y + size.y * 0.5f + 28f), new Vector2(size.x, 40f), Locale.Get("result.shot_map"), 24, UiTheme.AccentText);
            Image pitch = UiKit.Panel(t, "Cancha", center, size, Grass);
            _pitch = (RectTransform)pitch.transform;
            Vector2 mid = size * 0.5f;
            float d = size.x * CircleShare;
            UiKit.Panel(_pitch, "Circulo", mid, new Vector2(d, d), Chalk, true);
            UiKit.Panel(_pitch, "CirculoInterior", mid, new Vector2(d - 2f * LineThickness, d - 2f * LineThickness), new Color(Grass.r, Grass.g, Grass.b, 1f), true);
            UiKit.Panel(_pitch, "Medio", mid, new Vector2(LineThickness, size.y), Chalk);
            Box(mid, size);
            float depth = size.x * AreaDepth, width = size.y * AreaWidth;
            Box(new Vector2(depth * 0.5f, mid.y), new Vector2(depth, width));
            Box(new Vector2(size.x - depth * 0.5f, mid.y), new Vector2(depth, width));
            for (int i = 0; i < MaxDots; i++)
            {
                _rings[i] = UiKit.Panel(_pitch, "Gol" + i, mid, Vector2.one, UiTheme.Gold, true);
                _dots[i] = UiKit.Panel(_pitch, "Tiro" + i, mid, Vector2.one, Own, true);
            }

            for (int i = 0; i < _zones.Length; i++)
            {
                _zones[i] = UiKit.Label(t, "Zonas" + i, new Vector2(center.x, center.y - size.y * 0.5f - 30f - i * 42f), new Vector2(size.x + 160f, 40f), string.Empty, 24, i == 0 ? Own : Rival);
            }
        }

        private void Box(Vector2 center, Vector2 size)
        {
            float w = size.x * 0.5f, h = size.y * 0.5f;
            UiKit.Panel(_pitch, "Linea", center + new Vector2(0f, h), new Vector2(size.x, LineThickness), Chalk);
            UiKit.Panel(_pitch, "Linea", center - new Vector2(0f, h), new Vector2(size.x, LineThickness), Chalk);
            UiKit.Panel(_pitch, "Linea", center + new Vector2(w, 0f), new Vector2(LineThickness, size.y), Chalk);
            UiKit.Panel(_pitch, "Linea", center - new Vector2(w, 0f), new Vector2(LineThickness, size.y), Chalk);
        }

        /// <summary>Muestra el partido, u oculta el mapa si no hay informe.</summary>
        /// <param name="report">Informe del partido, o null.</param>
        public void Show(MatchReport report)
        {
            _root.SetActive(report != null);
            if (report == null)
            {
                return;
            }

            int used = 0;
            foreach (ShotRecord shot in report.Shots)
            {
                if (!shot.Located || used >= MaxDots)
                {
                    continue;
                }

                // Mirando hacia la derecha, la banda izquierda queda arriba; el rival mira al revés.
                bool own = shot.Team == 0;
                float x = own ? shot.Along : 1f - shot.Along, y = 0.5f - 0.5f * (own ? shot.Side : -shot.Side);
                var at = new Vector2(x * _size.x, y * _size.y);
                float dot = Mathf.Lerp(MinDot, MaxDot, shot.Xg / XgForMaxDot);
                Color color = own ? Own : Rival;
                color.a = shot.OnTarget || shot.Goal ? 1f : OffTargetAlpha;
                Place(_dots[used], at, dot, color, true);
                Place(_rings[used], at, dot + GoalRing, UiTheme.Gold, shot.Goal);
                used++;
            }

            for (int i = used; i < MaxDots; i++)
            {
                _dots[i].gameObject.SetActive(false);
                _rings[i].gameObject.SetActive(false);
            }

            for (int t = 0; t < _zones.Length; t++)
            {
                _zones[t].text = ZoneText(report.Teams[t]);
            }
        }

        private static void Place(Image image, Vector2 at, float size, Color color, bool visible)
        {
            image.gameObject.SetActive(visible);
            image.rectTransform.anchoredPosition = at;
            image.rectTransform.sizeDelta = new Vector2(size, size);
            image.color = color;
        }

        private static string ZoneText(TeamReport team)
        {
            int[] z = team.AttackZones;
            float total = z == null ? 0f : z[0] + z[1] + z[2];
            return total <= 0f
                ? string.Format(Locale.Get("result.zones_none"), team.Name)
                : string.Format(CultureInfo.InvariantCulture, Locale.Get("result.zones"), team.Name, Mathf.RoundToInt(100f * z[0] / total), Mathf.RoundToInt(100f * z[1] / total), Mathf.RoundToInt(100f * z[2] / total));
        }
    }
}

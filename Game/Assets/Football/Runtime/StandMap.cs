using Football.Core.Career;
using Football.Core.Data;
using Football.Core.Management;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Mapa del estadio visto desde arriba para elegir qué construir (D-347): la cancha y, alrededor, las cuatro bandejas posibles de cada tribuna. Las que ya están van con el color
    /// del club, las elegidas en dorado, las que están en obra en naranja y los lugares libres apagados. Tocar una tribuna le suma una bandeja (o un piso, donde hay platea y palcos); cuando no entra otra, las quita.
    /// </summary>
    public sealed class StandMap
    {
        private const int Trays = 4, BoxFront = 2; // donde hay palcos, la primera franja es la platea y la segunda el edificio que ya está
        private const float HalfLength = 145f, HalfWidth = 80f, Gap = 10f, Strip = 28f, Edge = 3f, TextHeight = 36f, SideText = 200f;
        private static readonly Color Grass = new Color(0.2f, 0.55f, 0.25f), Free = new Color(1f, 1f, 1f, 0.1f), Work = new Color(1f, 0.55f, 0.1f), Boxes = new Color(0.8f, 0.77f, 0.69f);
        private static readonly Color Line = new Color(1f, 1f, 1f, 0.75f);

        private readonly GameObject _root;
        private readonly Vector2 _center;
        private readonly Image[,] _edge = new Image[StandBuild.Sides, Trays], _strip = new Image[StandBuild.Sides, Trays];
        private readonly Text[,] _mark = new Text[StandBuild.Sides, Trays];
        private readonly Text[] _name = new Text[StandBuild.Sides], _count = new Text[StandBuild.Sides];

        /// <summary>Bandejas elegidas en cada tribuna, por <see cref="StandSide"/>.</summary>
        public readonly int[] Plan = new int[StandBuild.Sides];

        /// <summary>Hay algo elegido.</summary>
        public bool Any => Plan[0] + Plan[1] + Plan[2] + Plan[3] > 0;

        /// <summary>Crea el mapa.</summary>
        /// <param name="parent">Panel de la pantalla.</param>
        /// <param name="center">Centro de la cancha.</param>
        public StandMap(Transform parent, Vector2 center)
        {
            _center = center;
            _root = CareerPage.CreateGroup(parent, "MapaTribunas").gameObject;
            Transform p = _root.transform;
            for (int side = 0; side < StandBuild.Sides; side++)
            {
                for (int k = 0; k < Trays; k++)
                {
                    Rect r = Area((StandSide)side, k, k);
                    _edge[side, k] = UiKit.Panel(p, "Borde" + side + k, r.center, r.size - Vector2.one * Edge, Line);
                    _strip[side, k] = UiKit.Panel(p, "Bandeja" + side + k, r.center, r.size - Vector2.one * Edge * 2f, Free);
                    _mark[side, k] = UiKit.Label(p, "Signo" + side + k, r.center, new Vector2(Strip * 6f, Strip), string.Empty, 25, UiTheme.Text);
                }

                bool lateral = side < (int)StandSide.Left;
                float outer = Gap + Strip * Trays, sign = side == (int)StandSide.Far || side == (int)StandSide.Right ? 1f : -1f;
                Vector2 at = center + (lateral ? new Vector2(0f, sign * (HalfWidth + outer + TextHeight * 0.55f)) : new Vector2(sign * (HalfLength + outer + SideText * 0.5f + Gap), 0f));
                _name[side] = UiKit.Label(p, "Nombre" + side, lateral ? at + new Vector2(-SideText, 0f) : at + new Vector2(0f, TextHeight), new Vector2(lateral ? SideText * 2f : SideText, TextHeight * (lateral ? 1f : 2f)),
                    Locale.Get("stadium.side." + side), 25, UiTheme.TextDim, lateral ? TextAnchor.MiddleRight : TextAnchor.MiddleCenter);
                _name[side].horizontalOverflow = HorizontalWrapMode.Wrap;
                _count[side] = UiKit.Label(p, "Bandejas" + side, lateral ? at + new Vector2(SideText + Gap, 0f) : at + new Vector2(0f, -TextHeight * 0.6f), new Vector2(lateral ? SideText * 2f - Gap : SideText, TextHeight), string.Empty, 26,
                    UiTheme.Text, lateral ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter);
            }

            UiKit.Panel(p, "Cancha", center, new Vector2(HalfLength, HalfWidth) * 2f, Grass);
            UiKit.Panel(p, "Mitad", center, new Vector2(Edge, HalfWidth * 2f), Line);
            for (int end = -1; end <= 1; end += 2)
            {
                UiKit.Panel(p, "Area" + end, center + new Vector2(end * (HalfLength - Strip * 0.5f), 0f), new Vector2(Strip, HalfWidth), Line);
                UiKit.Panel(p, "AreaPasto" + end, center + new Vector2(end * (HalfLength - Strip * 0.5f + Edge * 0.5f), 0f), new Vector2(Strip - Edge, HalfWidth - Edge * 2f), Grass);
            }
        }

        // Rectángulo de una tribuna desde la bandeja «from» hasta «to»: cada bandeja es un poco más larga que la de adentro, así el dibujo cierra en las esquinas.
        private Rect Area(StandSide side, int from, int to)
        {
            float near = Gap + Strip * from, far = Gap + Strip * (to + 1);
            bool lateral = side == StandSide.Far || side == StandSide.Near;
            float sign = side == StandSide.Far || side == StandSide.Right ? 1f : -1f, half = (lateral ? HalfLength : HalfWidth) + Gap + Strip * to;
            float middle = sign * ((lateral ? HalfWidth : HalfLength) + (near + far) * 0.5f);
            Vector2 size = lateral ? new Vector2(half * 2f, far - near) : new Vector2(far - near, half * 2f), at = _center + (lateral ? new Vector2(0f, middle) : new Vector2(middle, 0f));
            return new Rect(at - size * 0.5f, size);
        }

        /// <summary>Muestra u oculta el mapa.</summary>
        public void SetVisible(bool visible) => _root.SetActive(visible);

        /// <summary>Borra lo elegido.</summary>
        public void Clear() => System.Array.Clear(Plan, 0, Plan.Length);

        /// <summary>Pinta el estado de cada bandeja.</summary>
        /// <param name="session">Carrera.</param>
        /// <param name="club">Color del club.</param>
        public void Refresh(CareerSession session, Color club)
        {
            int[] now = session.StandTrays(), work = session.UserStadium.ActiveWork(RemodelCategory.Stands)?.Plan;
            for (int side = 0; side < StandBuild.Sides; side++)
            {
                bool boxes = session.IsBoxStand((StandSide)side);
                int building = work != null ? work[side] : 0;
                int drawn = boxes ? now[side] - 1 + BoxFront : now[side];
                for (int k = 0; k < Trays; k++)
                {
                    bool exists = k < drawn, chosen = !exists && k < drawn + Plan[side], busy = !exists && k < drawn + building;
                    _strip[side, k].color = exists ? boxes && k > 0 ? Boxes : club : busy ? Work : chosen ? UiTheme.Gold : UiTheme.Panel;
                    _edge[side, k].color = exists || busy || chosen ? Line : Free;
                    bool next = !exists && !busy && !chosen && k == drawn + building + Plan[side];
                    _mark[side, k].text = next ? "+" : string.Empty;
                }

                _count[side].text = building > 0 ? CareerText.Format(boxes ? "stadium.boxes.work" : "stadium.trays.work", now[side], building)
                    : Plan[side] > 0 ? CareerText.Format(boxes ? "stadium.boxes.plan" : "stadium.trays.plan", now[side], Plan[side])
                    : boxes ? now[side] > 1 ? CareerText.Format("stadium.boxes.more", now[side] - 1) : Locale.Get("stadium.boxes") : Locale.Get("stadium.trays." + now[side]);
                _count[side].color = building > 0 ? Work : Plan[side] > 0 ? UiTheme.Gold : UiTheme.Text;
            }
        }

        /// <summary>Atiende un toque.</summary>
        /// <param name="p">Punto.</param>
        /// <param name="session">Carrera.</param>
        /// <param name="note">Qué avisar.</param>
        /// <returns>Verdadero si tocó una tribuna.</returns>
        public bool Tap(Vector2 p, CareerSession session, out string note)
        {
            note = string.Empty;
            for (int side = 0; side < StandBuild.Sides; side++)
            {
                if (!Area((StandSide)side, 0, Trays - 1).Contains(p) && !Near(_name[side], p) && !Near(_count[side], p))
                {
                    continue;
                }

                int now = session.StandTrays()[side], room = session.MostTraysOf((StandSide)side) - now;
                if (session.UserStadium.ActiveWork(RemodelCategory.Stands) != null)
                {
                    note = Locale.Get("stadium.result." + (int)RemodelResult.CategoryBusy);
                }
                else if (room <= 0)
                {
                    note = Locale.Get(session.IsBoxStand((StandSide)side) ? "stadium.boxes.full" : "stadium.trays.full");
                }
                else
                {
                    Plan[side] = Plan[side] >= room ? 0 : Plan[side] + 1;
                }

                return true;
            }

            return false;
        }

        private static bool Near(Text label, Vector2 p)
        {
            RectTransform r = label.rectTransform;
            return Mathf.Abs(p.x - r.anchoredPosition.x) <= r.sizeDelta.x * 0.5f && Mathf.Abs(p.y - r.anchoredPosition.y) <= r.sizeDelta.y * 0.5f;
        }
    }
}

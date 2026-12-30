using Football.Core.Career;
using Football.Core.Data;
using Football.Core.Management;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Mantenimiento del estadio (D-357): el estado de la pintura, los colores de las butacas, el segundo color y las paredes, y qué tribunas son de pie o con plateas.
    /// Lo elegido se ve en la vista del estadio antes de contratar la obra.
    /// </summary>
    public sealed class PaintPanel
    {
        private const int Rows = 3;
        private const float Left = 55f, SwatchLeft = 332f, SwatchStep = 50f, SwatchSize = 44f, FirstRow = 758f, RowStep = 82f, SideTop = 510f, SideStep = 74f, SideWidth = 460f, SideButton = 205f, Ring = 5f;
        private static readonly string[] Titles = { "stadium.paint.seats", "stadium.paint.accent", "stadium.paint.wall" };

        private readonly GameObject _root;
        private readonly Text _state;
        private readonly UiBar _bar;
        private readonly UiButton _renew;
        private readonly Text[] _chosen = new Text[Rows];
        private readonly Image[,] _ring, _swatch;
        private readonly Text[] _side = new Text[StandBuild.Sides];
        private readonly UiButton[] _kind = new UiButton[StandBuild.Sides];
        private readonly string[] _palette;
        private bool _repaint;

        /// <summary>Cómo tiene que quedar (null hasta que se dibuja por primera vez).</summary>
        public StandPaint Target { get; private set; }

        /// <summary>Hay algo elegido para contratar.</summary>
        public bool Any { get; private set; }

        /// <summary>Crea el panel.</summary>
        /// <param name="parent">Panel de la pantalla.</param>
        /// <param name="palette">Colores que se ofrecen.</param>
        public PaintPanel(Transform parent, string[] palette)
        {
            _palette = palette;
            _root = CareerPage.CreateGroup(parent, "Pintura").gameObject;
            Transform p = _root.transform;
            _state = UiKit.Label(p, "EstadoPintura", new Vector2(Left + 270f, 842f), new Vector2(540f, 36f), string.Empty, 26, UiTheme.Text, TextAnchor.MiddleLeft);
            _bar = new UiBar(p, "PinturaBarra", new Vector2(Left + 270f, 812f), new Vector2(540f, 14f));
            _renew = UiKit.Button(p, "Renovar", new Vector2(805f, 830f), new Vector2(320f, 58f), Locale.Get("stadium.paint.renew"), 25, UiTheme.Button);
            _ring = new Image[Rows, palette.Length];
            _swatch = new Image[Rows, palette.Length];
            for (int row = 0; row < Rows; row++)
            {
                float y = FirstRow - row * RowStep;
                UiKit.Label(p, "PinturaTitulo" + row, new Vector2(Left + 135f, y + 17f), new Vector2(270f, 34f), Locale.Get(Titles[row]), 25, UiTheme.Accent, TextAnchor.MiddleLeft);
                _chosen[row] = UiKit.Label(p, "PinturaElegida" + row, new Vector2(Left + 135f, y - 17f), new Vector2(270f, 34f), string.Empty, 25, UiTheme.TextDim, TextAnchor.MiddleLeft);
                for (int i = 0; i < palette.Length; i++)
                {
                    var at = new Vector2(SwatchLeft + SwatchSize * 0.5f + i * SwatchStep, y);
                    _ring[row, i] = UiKit.Panel(p, "Marco" + row + "-" + i, at, Vector2.one * (SwatchSize + Ring), UiTheme.Panel);
                    _swatch[row, i] = UiKit.Panel(p, "Color" + row + "-" + i, at, Vector2.one * (SwatchSize - Ring), Color.white);
                }
            }

            for (int side = 0; side < StandBuild.Sides; side++)
            {
                float x = Left + side % 2 * SideWidth, y = SideTop - side / 2 * SideStep;
                _side[side] = UiKit.Label(p, "Sector" + side, new Vector2(x + 115f, y), new Vector2(225f, 64f), Locale.Get("stadium.side." + side), 25, UiTheme.TextDim, TextAnchor.MiddleLeft);
                _side[side].horizontalOverflow = HorizontalWrapMode.Wrap;
                _kind[side] = UiKit.Button(p, "Tipo" + side, new Vector2(x + 232f + SideButton * 0.5f, y), new Vector2(SideButton, 60f), string.Empty, 25, UiTheme.Button);
            }
        }

        /// <summary>Muestra u oculta el panel.</summary>
        public void SetVisible(bool visible) => _root.SetActive(visible);

        /// <summary>Vuelve a lo que hay hoy.</summary>
        public void Clear()
        {
            Target = null;
            _repaint = false;
            Any = false;
        }

        /// <summary>Empieza desde lo que hay hoy, si todavía no se tocó nada.</summary>
        public void Begin(CareerSession session)
        {
            if (Target == null)
            {
                Target = session.UserPaint.Clone();
                Target.Standing = session.UserStanding;
            }

            Any = _repaint || !Target.SameColors(session.UserPaint) || Target.Standing != session.UserStanding;
        }

        /// <summary>El color de una fila tal como se va a ver.</summary>
        /// <param name="style">Estilo del estadio.</param>
        /// <param name="kit">Colores del club.</param>
        /// <param name="row">0 butacas, 1 segundo color, 2 paredes.</param>
        /// <param name="value">Lo elegido.</param>
        public static Color ColorOf(StadiumStyle style, KitColors kit, int row, string value)
        {
            string[] seats = style.Seats;
            Color own = row == 2 ? MatchView.Paint(style.Wall, kit, Color.gray)
                : row == 0 ? seats != null && seats.Length > 0 ? MatchView.Paint(seats[0], kit, kit.Shirt) : kit.Shirt
                : seats != null && seats.Length > 1 ? MatchView.Paint(seats[1], kit, kit.Secondary) : kit.Secondary;
            return MatchView.Paint(value, kit, own);
        }

        private string Of(int row) => row == 0 ? Target.Seats : row == 1 ? Target.Accent : Target.Wall;

        /// <summary>Pinta el panel.</summary>
        /// <param name="session">Carrera.</param>
        /// <param name="kit">Colores del club.</param>
        public void Refresh(CareerSession session, KitColors kit)
        {
            Begin(session);
            RemodelWork work = session.UserStadium.ActiveWork(RemodelCategory.Look);
            float upkeep = session.UserPaint.Upkeep, worn = session.WornPaint;
            Color tint = upkeep < worn ? UiTheme.Danger : upkeep < (1f + worn) * 0.5f ? UiTheme.Amber : UiTheme.PriorityLow;
            _state.text = CareerText.Format("stadium.paint.state", Locale.Get(upkeep < worn ? "stadium.paint.bad" : upkeep < (1f + worn) * 0.5f ? "stadium.paint.fair" : "stadium.paint.good"), CareerText.Percent(upkeep));
            _state.color = tint;
            _bar.Set(upkeep, tint);
            _renew.SetVisible(work == null);
            _renew.Background.color = _repaint || Any ? UiTheme.Selected : UiTheme.AccentDark;
            StandPaint shown = work?.Paint ?? Target;
            for (int row = 0; row < Rows; row++)
            {
                string value = row == 0 ? shown.Seats : row == 1 ? shown.Accent : shown.Wall;
                int at = Mathf.Max(0, System.Array.IndexOf(_palette, value));
                _chosen[row].text = Locale.Get("stadium.paint.color." + at);
                for (int i = 0; i < _palette.Length; i++)
                {
                    _swatch[row, i].color = ColorOf(session.UserStadiumStyle, kit, row, _palette[i]);
                    _ring[row, i].color = i == at ? UiTheme.Gold : UiTheme.Panel;
                }
            }

            int standing = shown.Standing == StandPaint.AsBuilt ? StandPaint.StandingOf(session.UserStadiumStyle, null) : shown.Standing;
            for (int side = 0; side < StandBuild.Sides; side++)
            {
                bool boxes = session.IsBoxStand((StandSide)side), terrace = !boxes && (standing & 1 << side) != 0, changed = ((standing ^ session.UserStanding) & 1 << side) != 0 && !boxes;
                _kind[side].Label.text = Locale.Get(boxes ? "stadium.boxes" : terrace ? "stadium.paint.standing" : "stadium.paint.seated");
                _kind[side].Background.color = boxes ? UiTheme.Panel : changed ? UiTheme.Selected : UiTheme.Button;
            }
        }

        /// <summary>Atiende un toque.</summary>
        /// <param name="p">Punto.</param>
        /// <param name="session">Carrera.</param>
        /// <param name="note">Qué avisar.</param>
        /// <returns>Verdadero si tocó algo del panel.</returns>
        public bool Tap(Vector2 p, CareerSession session, out string note)
        {
            note = string.Empty;
            Begin(session);
            int row = -1, color = -1, side = -1;
            for (int r = 0; r < Rows; r++)
            {
                int i = Mathf.FloorToInt((p.x - SwatchLeft + (SwatchStep - SwatchSize) * 0.5f) / SwatchStep);
                if (Mathf.Abs(p.y - FirstRow + r * RowStep) <= RowStep * 0.45f && i >= 0 && i < _palette.Length)
                {
                    row = r;
                    color = i;
                }
            }

            for (int i = 0; i < StandBuild.Sides; i++)
            {
                side = _kind[i].Contains(p) ? i : side;
            }

            bool renew = _renew.Contains(p);
            if (row < 0 && side < 0 && !renew)
            {
                return false;
            }

            if (session.UserStadium.ActiveWork(RemodelCategory.Look) != null)
            {
                note = Locale.Get("stadium.result." + (int)RemodelResult.CategoryBusy);
            }
            else if (row >= 0)
            {
                string value = _palette[color];
                Target.Seats = row == 0 ? value : Target.Seats;
                Target.Accent = row == 1 ? value : Target.Accent;
                Target.Wall = row == 2 ? value : Target.Wall;
            }
            else if (side >= 0)
            {
                if (session.IsBoxStand((StandSide)side))
                {
                    note = Locale.Get("stadium.paint.boxes");
                }
                else
                {
                    Target.Standing ^= 1 << side;
                }
            }
            else
            {
                bool any = Any;
                Clear(); // un segundo toque vuelve a como está
                _repaint = !any;
            }

            Begin(session);
            return true;
        }
    }
}

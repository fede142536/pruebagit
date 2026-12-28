using System.Collections.Generic;
using Football.Core.Career;
using Football.Core.Domain;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Cuerpo médico: estado físico, carga de partidos y riesgo de lesión de cada jugador del plantel, con los lesionados primero. Al tocar un lesionado se puede apurar
    /// su recuperación (vuelve en la mitad del tiempo pero puede recaer en el primer partido que juegue).
    /// </summary>
    public sealed class CareerMedicalScreen : CareerPage
    {
        private const int Rows = 12;
        private static readonly float[] Centres = { 330f, 640f, 780f, 930f, 1090f, 1260f };
        private static readonly float[] Widths = { 480f, 110f, 120f, 140f, 160f, 160f };
        private static readonly Color Low = new Color(0.45f, 0.86f, 0.55f), Medium = new Color(1f, 0.82f, 0.25f), High = new Color(0.88f, 0.41f, 0.35f);

        private readonly TextGrid _grid;
        private readonly UiButton _prev, _next, _back, _rush;
        private readonly Text _page, _detail, _result;
        private List<MedicalRow> _rows = new List<MedicalRow>();
        private int _offset, _selected = -1;

        /// <summary>Crea la pantalla (oculta).</summary>
        /// <param name="root">Área de diseño del contenedor.</param>
        /// <param name="host">Contenedor.</param>
        public CareerMedicalScreen(Transform root, ICareerHost host) : base(root, "CuerpoMedico", host)
        {
            Transform p = Panel;
            UiTheme.Frame(p, "Fondo", new Vector2(960f, 565f), new Vector2(1840f, 810f));
            UiTheme.Heading(p, "Titulo", new Vector2(430f, 926f), new Vector2(700f, 50f), Locale.Get("medical.title"), 34, UiTheme.Accent);
            _grid = new TextGrid(p, "Medico", new Vector2(80f, 868f), 56f, Centres, Widths, Rows + 1, 22);
            _prev = UiKit.Button(p, "Anterior", new Vector2(700f, 120f), new Vector2(110f, 56f), "<", 30, UiTheme.Button);
            _next = UiKit.Button(p, "Siguiente", new Vector2(1080f, 120f), new Vector2(110f, 56f), ">", 30, UiTheme.Button);
            _page = UiKit.Label(p, "Pagina", new Vector2(890f, 120f), new Vector2(240f, 56f), string.Empty, 25, UiTheme.TextDim);
            _back = UiKit.Button(p, "Volver", new Vector2(250f, 120f), new Vector2(240f, 64f), Locale.Get("career.back"), 28, UiTheme.AccentDark);
            UiKit.Label(p, "TituloDetalle", new Vector2(1600f, 885f), new Vector2(440f, 44f), Locale.Get("medical.selected"), 24, UiTheme.Gold);
            _detail = UiKit.Label(p, "Detalle", new Vector2(1600f, 700f), new Vector2(440f, 300f), Locale.Get("medical.pick"), 25, UiTheme.Text, TextAnchor.UpperLeft);
            _rush = UiKit.Button(p, "Apurar", new Vector2(1600f, 430f), new Vector2(440f, 84f), Locale.Get("medical.rush"), 26, UiTheme.AccentDark);
            _result = UiKit.Label(p, "Resultado", new Vector2(1600f, 330f), new Vector2(440f, 140f), string.Empty, 23, UiTheme.Warning, TextAnchor.UpperLeft);
        }

        /// <inheritdoc />
        public override void SetVisible(bool visible)
        {
            if (visible)
            {
                _offset = 0;
                _selected = -1;
                _result.text = string.Empty;
            }

            base.SetVisible(visible);
        }

        private static Color LevelColor(RiskLevel level) => level == RiskLevel.High ? High : level == RiskLevel.Medium ? Medium : Low;

        /// <inheritdoc />
        public override void Refresh()
        {
            if (Session == null)
            {
                return;
            }

            int keepId = _selected >= 0 && _selected < _rows.Count ? _rows[_selected].PlayerId : -1; // el informe se reordena: la selección sigue al jugador
            _rows = Session.MedicalReport();
            _selected = keepId < 0 ? -1 : _rows.FindIndex(x => x.PlayerId == keepId);
            _grid.Clear();
            _grid.SetRow(0, Locale.Get("medical.col.player"), Locale.Get("medical.col.pos"), Locale.Get("medical.col.fitness"), Locale.Get("medical.col.load"),
                Locale.Get("medical.col.risk"), Locale.Get("medical.col.out"));
            for (int k = 0; k < Rows && _offset + k < _rows.Count; k++)
            {
                MedicalRow m = _rows[_offset + k];
                Player p = Data.Players[m.PlayerId];
                int row = k + 1;
                _grid.SetRow(row, CareerText.Fit((p.FirstName.Length > 0 ? p.FirstName.Substring(0, 1) + ". " : string.Empty) + p.LastName, 22), Locale.Get("pos." + p.Position),
                    Mathf.RoundToInt(m.Fitness * 100f) + " %", Mathf.RoundToInt(m.Load) + " min", Locale.Get("medical.level." + (int)m.Level) + (m.Rushed ? " !" : string.Empty),
                    m.InjuryDays > 0 ? CareerText.Format("medical.days", m.InjuryDays) : m.AwayDays > 0 ? CareerText.Format("medical.away", m.AwayDays) : m.Suspended ? Locale.Get("medical.suspended") : "—");
                _grid.SetColor(row, 4, LevelColor(m.Level));
                _grid.SetColor(row, 5, m.InjuryDays > 0 ? High : UiTheme.TextDim);
                _grid.Highlight(row, _offset + k == _selected);
            }

            int pages = Mathf.Max(1, (_rows.Count + Rows - 1) / Rows);
            _page.text = pages > 1 ? CareerText.Format("career.page", _offset / Rows + 1, pages) : string.Empty;
            _prev.SetVisible(pages > 1);
            _next.SetVisible(pages > 1);
            RefreshDetail();
        }

        private void RefreshDetail()
        {
            _rush.SetVisible(false);
            if (_selected < 0 || _selected >= _rows.Count)
            {
                _detail.text = Locale.Get("medical.pick");
                return;
            }

            MedicalRow m = _rows[_selected];
            Player p = Data.Players[m.PlayerId];
            _detail.text = CareerText.Format("medical.detail", p.FirstName + " " + p.LastName, p.AgeOn(Data.Today), Mathf.RoundToInt(m.Fitness * 100f), Mathf.RoundToInt(m.Load),
                Mathf.RoundToInt(m.Risk * 100f), Locale.Get("medical.level." + (int)m.Level));
            _rush.SetVisible(m.InjuryDays > 0 && !m.Rushed);
        }

        /// <inheritdoc />
        public override void Tap(Vector2 p)
        {
            if (_back.Contains(p))
            {
                Host.Open(Host.TakeBack(CareerSection.Menu));
                return;
            }

            if (_prev.Root.activeSelf && _prev.Contains(p))
            {
                _offset = Mathf.Max(0, _offset - Rows);
            }
            else if (_next.Root.activeSelf && _next.Contains(p) && _offset + Rows < _rows.Count)
            {
                _offset += Rows;
            }
            else if (_rush.Root.activeSelf && _rush.Contains(p) && _selected >= 0)
            {
                RushResult result = Session.RushRecovery(_rows[_selected].PlayerId);
                _result.text = Locale.Get("medical.result." + (int)result);
            }
            else
            {
                int row = _grid.RowAt(p);
                if (row >= 1 && _offset + row - 1 < _rows.Count)
                {
                    _selected = _offset + row - 1;
                    _result.text = string.Empty;
                }
            }

            Refresh();
        }
    }
}

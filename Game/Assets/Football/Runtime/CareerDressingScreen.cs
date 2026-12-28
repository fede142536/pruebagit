using System.Collections.Generic;
using Football.Core.Career;
using Football.Core.Domain;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Vestuario: personalidad, peso, grupito y moral de cada jugador. Al elegir uno se ven con quién se lleva mejor y peor y, si es joven, se le puede asignar un mentor
    /// (un veterano profesional o líder acelera su progreso y le puede contagiar su rasgo; uno temperamental, también).
    /// </summary>
    public sealed class CareerDressingScreen : CareerPage
    {
        private const int Rows = 12;
        private static readonly float[] Centres = { 300f, 590f, 770f, 910f, 1030f };
        private static readonly float[] Widths = { 440f, 140f, 200f, 100f, 120f };
        private static readonly Color Good = new Color(0.45f, 0.86f, 0.55f), Mid = new Color(1f, 0.82f, 0.25f), Bad = new Color(0.88f, 0.41f, 0.35f);

        private readonly TextGrid _grid;
        private readonly UiButton _prev, _next, _back, _mentor, _clear;
        private readonly Text _page, _detail, _result;
        private List<DressingRow> _rows = new List<DressingRow>();
        private int _offset, _selected = -1;

        /// <summary>Crea la pantalla (oculta).</summary>
        /// <param name="root">Área de diseño del contenedor.</param>
        /// <param name="host">Contenedor.</param>
        public CareerDressingScreen(Transform root, ICareerHost host) : base(root, "Vestuario", host)
        {
            Transform p = Panel;
            UiTheme.Frame(p, "Fondo", new Vector2(960f, 565f), new Vector2(1840f, 810f));
            UiTheme.Heading(p, "Titulo", new Vector2(480f, 932f), new Vector2(700f, 50f), Locale.Get("dressing.title"), 34, UiTheme.Accent);
            _grid = new TextGrid(p, "Vestuario", new Vector2(80f, 868f), 56f, Centres, Widths, Rows + 1, 22);
            _prev = UiKit.Button(p, "Anterior", new Vector2(700f, 120f), new Vector2(110f, 56f), "<", 30, UiTheme.Button);
            _next = UiKit.Button(p, "Siguiente", new Vector2(1080f, 120f), new Vector2(110f, 56f), ">", 30, UiTheme.Button);
            _page = UiKit.Label(p, "Pagina", new Vector2(890f, 120f), new Vector2(240f, 56f), string.Empty, 25, UiTheme.TextDim);
            _back = UiKit.Button(p, "Volver", new Vector2(250f, 120f), new Vector2(240f, 64f), Locale.Get("career.back"), 28, UiTheme.AccentDark);
            _detail = UiKit.Label(p, "Detalle", new Vector2(1560f, 690f), new Vector2(520f, 440f), Locale.Get("dressing.pick"), 25, UiTheme.Text, TextAnchor.UpperLeft);
            _mentor = UiKit.Button(p, "Mentor", new Vector2(1500f, 400f), new Vector2(400f, 76f), string.Empty, 25, UiTheme.Button);
            _clear = UiKit.Button(p, "QuitarMentor", new Vector2(1760f, 400f), new Vector2(80f, 76f), "X", 26, UiTheme.Button);
            _result = UiKit.Label(p, "Resultado", new Vector2(1560f, 310f), new Vector2(520f, 100f), string.Empty, 23, UiTheme.Warning, TextAnchor.UpperLeft);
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

        private static string ShortName(Player p) => (p.FirstName.Length > 0 ? p.FirstName.Substring(0, 1) + ". " : string.Empty) + p.LastName;

        /// <inheritdoc />
        public override void Refresh()
        {
            if (Session == null)
            {
                return;
            }

            _rows = Session.DressingReport();
            _grid.Clear();
            _grid.SetRow(0, Locale.Get("dressing.col.player"), Locale.Get("dressing.col.trait"), Locale.Get("dressing.col.tier"), Locale.Get("dressing.col.group"), Locale.Get("dressing.col.morale"));
            for (int k = 0; k < Rows && _offset + k < _rows.Count; k++)
            {
                DressingRow r = _rows[_offset + k];
                Player p = Data.Players[r.PlayerId];
                int row = k + 1;
                _grid.SetRow(row, CareerText.Fit(ShortName(p), 22) + (r.Mentor != 0 ? " *" : string.Empty), Locale.Get("personality." + r.Trait), Locale.Get("dressing.tier." + (int)r.Tier),
                    r.Clique > 0 ? ((char)('A' + (r.Clique - 1) % 26)).ToString() : "—", Mathf.RoundToInt(r.Morale).ToString());
                _grid.SetColor(row, 4, r.Morale >= 60f ? Good : r.Morale >= 40f ? Mid : Bad);
                _grid.Highlight(row, _offset + k == _selected);
            }

            int pages = Mathf.Max(1, (_rows.Count + Rows - 1) / Rows);
            _page.text = pages > 1 ? CareerText.Format("career.page", _offset / Rows + 1, pages) : string.Empty;
            _prev.SetVisible(pages > 1);
            _next.SetVisible(pages > 1);
            RefreshDetail();
        }

        private static string Names(List<Player> list) => list.Count == 0 ? "—" : string.Join(", ", list.ConvertAll(ShortName));

        private void RefreshDetail()
        {
            _mentor.SetVisible(false);
            _clear.SetVisible(false);
            if (_selected < 0 || _selected >= _rows.Count)
            {
                _detail.text = Locale.Get("dressing.pick");
                return;
            }

            DressingRow r = _rows[_selected];
            Player p = Data.Players[r.PlayerId];
            (List<Player> friends, List<Player> rivals) = Session.RelationsOf(r.PlayerId, 3);
            string text = CareerText.Format("dressing.detail", p.FirstName + " " + p.LastName, p.AgeOn(Data.Today), Locale.Get("personality." + r.Trait), Names(friends), Names(rivals));
            List<int> proteges = Session.ProtegesOf(r.PlayerId);
            if (proteges.Count > 0)
            {
                text += "\n" + CareerText.Format("dressing.mentor_of", Names(proteges.ConvertAll(id => Data.Players[id])));
            }

            _detail.text = text;
            if (Session.CanBeProtege(r.PlayerId))
            {
                _mentor.SetVisible(true);
                _mentor.Label.text = r.Mentor == 0 ? Locale.Get("dressing.no_mentor") : CareerText.Format("dressing.mentor", ShortName(Data.Players[r.Mentor]));
                _clear.SetVisible(r.Mentor != 0);
            }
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
            else if (_selected >= 0 && _mentor.Root.activeSelf && _mentor.Contains(p))
            {
                NextMentor(_rows[_selected].PlayerId);
            }
            else if (_selected >= 0 && _clear.Root.activeSelf && _clear.Contains(p))
            {
                Session.SetMentor(_rows[_selected].PlayerId, 0);
                _result.text = string.Empty;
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

        // Pasa al siguiente candidato a mentor (los profesionales y líderes primero); después del último, vuelve al primero.
        private void NextMentor(int protegeId)
        {
            List<Player> candidates = Session.MentorCandidates(protegeId);
            if (candidates.Count == 0)
            {
                _result.text = Locale.Get("dressing.no_candidates");
                return;
            }

            int current = Session.MentorOf(protegeId);
            int at = candidates.FindIndex(c => c.Id == current);
            Player next = candidates[(at + 1) % candidates.Count];
            Session.SetMentor(protegeId, next.Id);
            _result.text = Locale.Get(next.Personality == PersonalityTrait.Temperamental ? "dressing.warn_bad" : "dressing.mentor_set");
        }
    }
}

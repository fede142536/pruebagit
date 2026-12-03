using System.Collections.Generic;
using Football.Core.Career;
using Football.Core.Domain;
using Football.Core.Management;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Precontratos: jugadores de otros clubes a quienes les queda poco contrato y se pueden firmar desde ya (llegan libres al cerrar la temporada). Cada uno muestra su
    /// representante (razonable, codicioso o leal), lo que cobra de comisión y prima y el sueldo que pide. Arriba avisa cuando se acerca el cierre de la ventana de pases.
    /// </summary>
    public sealed class CareerAgentsScreen : CareerPage
    {
        private const int Rows = 11;
        private static readonly float[] Centres = { 290f, 590f, 700f, 790f, 900f, 1040f, 1210f };
        private static readonly float[] Widths = { 400f, 190f, 80f, 80f, 130f, 140f, 190f };
        private static readonly Color Fair = new Color(0.91f, 0.937f, 0.914f), Greedy = new Color(0.88f, 0.41f, 0.35f), Loyal = new Color(0.45f, 0.86f, 0.55f);

        private readonly TextGrid _grid;
        private readonly UiButton _prev, _next, _back, _sign;
        private readonly Text _page, _detail, _result, _deadline, _slots;
        private List<Player> _targets = new List<Player>();
        private int _offset, _selected = -1;

        /// <summary>Crea la pantalla (oculta).</summary>
        /// <param name="root">Área de diseño del contenedor.</param>
        /// <param name="host">Contenedor.</param>
        public CareerAgentsScreen(Transform root, ICareerHost host) : base(root, "Agentes", host)
        {
            Transform p = Panel;
            UiTheme.Frame(p, "Fondo", new Vector2(960f, 565f), new Vector2(1840f, 810f));
            UiKit.Label(p, "Titulo", new Vector2(480f, 932f), new Vector2(700f, 50f), Locale.Get("agents.title"), 34, UiTheme.Accent, TextAnchor.MiddleLeft);
            _deadline = UiKit.Label(p, "Cierre", new Vector2(1350f, 932f), new Vector2(900f, 50f), string.Empty, 24, UiTheme.Warning);
            _grid = new TextGrid(p, "Objetivos", new Vector2(80f, 868f), 58f, Centres, Widths, Rows + 1, 21);
            _prev = UiKit.Button(p, "Anterior", new Vector2(700f, 120f), new Vector2(110f, 56f), "<", 30, UiTheme.Button);
            _next = UiKit.Button(p, "Siguiente", new Vector2(1080f, 120f), new Vector2(110f, 56f), ">", 30, UiTheme.Button);
            _page = UiKit.Label(p, "Pagina", new Vector2(890f, 120f), new Vector2(240f, 56f), string.Empty, 22, UiTheme.TextDim);
            _back = UiKit.Button(p, "Volver", new Vector2(250f, 120f), new Vector2(240f, 64f), Locale.Get("career.back"), 28, UiTheme.AccentDark);
            _slots = UiKit.Label(p, "Cupos", new Vector2(1640f, 850f), new Vector2(380f, 44f), string.Empty, 22, UiTheme.Gold);
            _detail = UiKit.Label(p, "Detalle", new Vector2(1640f, 690f), new Vector2(380f, 300f), Locale.Get("agents.pick"), 21, UiTheme.Text, TextAnchor.UpperLeft);
            _sign = UiKit.Button(p, "Firmar", new Vector2(1640f, 430f), new Vector2(380f, 84f), Locale.Get("agents.sign"), 24, UiTheme.AccentDark);
            _result = UiKit.Label(p, "Resultado", new Vector2(1640f, 320f), new Vector2(380f, 130f), string.Empty, 20, UiTheme.Warning, TextAnchor.UpperLeft);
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

        private static Color AgentColor(AgentKind k) => k == AgentKind.Greedy ? Greedy : k == AgentKind.Loyal ? Loyal : Fair;

        /// <inheritdoc />
        public override void Refresh()
        {
            if (Session == null)
            {
                return;
            }

            _targets = Session.PreContractTargets();
            _deadline.text = Session.IsDeadlineDay ? Locale.Get("agents.deadline") : string.Empty;
            _slots.text = CareerText.Format("agents.slots", Session.PreContracts.Count, Session.MaxPreContracts);
            _grid.Clear();
            _grid.SetRow(0, Locale.Get("agents.col.player"), Locale.Get("agents.col.club"), Locale.Get("medical.col.pos"), Locale.Get("agents.col.rating"), Locale.Get("agents.col.left"),
                Locale.Get("agents.col.agent"), Locale.Get("agents.col.cost"));
            for (int k = 0; k < Rows && _offset + k < _targets.Count; k++)
            {
                Player p = _targets[_offset + k];
                int row = k + 1;
                AgentKind kind = Session.AgentOf(p);
                long wage = Session.PreContractWage(p);
                _grid.SetRow(row, CareerText.Fit((p.FirstName.Length > 0 ? p.FirstName.Substring(0, 1) + ". " : string.Empty) + p.LastName, 20), CareerText.Fit(Data.Club(p.ClubId.Value).Name, 14),
                    Locale.Get("pos." + p.Position), Mathf.RoundToInt(PlayerRatings.Overall(p.Attributes, p.Position)).ToString(), CareerText.Format("agents.days", (int)(p.Contract.ExpiresOn - Data.Today).TotalDays),
                    Locale.Get("agent." + kind), CareerText.Money(Session.AgentCostOnContract(p, wage)));
                _grid.SetColor(row, 5, AgentColor(kind));
                _grid.Highlight(row, _offset + k == _selected);
            }

            int pages = Mathf.Max(1, (_targets.Count + Rows - 1) / Rows);
            _page.text = CareerText.Format("career.page", _offset / Rows + 1, pages);
            _prev.SetVisible(pages > 1);
            _next.SetVisible(pages > 1);
            RefreshDetail();
        }

        private void RefreshDetail()
        {
            _sign.SetVisible(false);
            if (_selected < 0 || _selected >= _targets.Count)
            {
                _detail.text = Locale.Get("agents.pick");
                return;
            }

            Player p = _targets[_selected];
            AgentKind kind = Session.AgentOf(p);
            long wage = Session.PreContractWage(p);
            _detail.text = CareerText.Format("agents.detail", p.FirstName + " " + p.LastName, p.AgeOn(Data.Today), Locale.Get("agent." + kind), CareerText.Money(wage),
                CareerText.Money(Session.AgentCostOnContract(p, wage)), Locale.Get("agent." + kind + ".desc"));
            _sign.SetVisible(!IsSigned(p.Id));
        }

        private bool IsSigned(int playerId)
        {
            foreach (PreContract pc in Session.PreContracts)
            {
                if (pc.PlayerId == playerId)
                {
                    return true;
                }
            }

            return false;
        }

        /// <inheritdoc />
        public override void Tap(Vector2 p)
        {
            if (_back.Contains(p))
            {
                Host.Open(CareerSection.Menu);
                return;
            }

            if (_prev.Root.activeSelf && _prev.Contains(p))
            {
                _offset = Mathf.Max(0, _offset - Rows);
            }
            else if (_next.Root.activeSelf && _next.Contains(p) && _offset + Rows < _targets.Count)
            {
                _offset += Rows;
            }
            else if (_sign.Root.activeSelf && _sign.Contains(p) && _selected >= 0)
            {
                PreContractResult result = Session.SignPreContract(_targets[_selected].Id);
                _result.text = Locale.Get("agents.result." + (int)result);
            }
            else
            {
                int row = _grid.RowAt(p);
                if (row >= 1 && _offset + row - 1 < _targets.Count)
                {
                    _selected = _offset + row - 1;
                    _result.text = string.Empty;
                }
            }

            Refresh();
        }
    }
}

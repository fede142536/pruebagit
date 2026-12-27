using Football.Core.Common;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Football.Core.Domain;
using Football.Core.Career;
using Football.Core.Management;
using Football.Core.MatchCore;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Formación y táctica del DT en el modo carrera, todo en una pantalla: la cancha y el dibujo están siempre a la vista y a la derecha hay cuatro solapas
    /// (once y banco, táctica, instrucciones y pateadores de penales). En la primera, a la izquierda la cancha con el once inicial en los puestos de la formación, en el centro los
    /// suplentes (hasta nueve) y a la derecha los jugadores no convocados. Se toca un jugador y después otro para intercambiarlos
    /// (titular con titular cambia los puestos; titular con suplente o con no convocado, el que juega; suplente con no convocado, el banco).
    /// Abierta desde el menú edita el once inicial, que vale para todos los partidos; abierta antes de jugar, un plan que vale solo para ese partido (D-285).
    /// Los lesionados y sancionados que se dejen en el once los reemplaza el partido. «AUTOMÁTICA» devuelve la elección a la computadora.
    /// </summary>
    public sealed class CareerLineupScreen : CareerPage
    {
        private const int MaxStarters = 11;
        private const int MaxBench = MatchPreparation.BenchSize;
        private const int ReserveRows = 9;
        private static readonly string[] FormationNames = Formations.All.Select(f => f.Name).ToArray();
        private static readonly Color Unavailable = new Color(0.45f, 0.14f, 0.12f, 1f);
        private static readonly Vector2 BoardScale = new Vector2(1f, 0.84f), BoardOffset = new Vector2(0f, 40f);
        private const float BoardSize = 0.84f, BoardRowStep = 54f; // hasta los botones de página

        private static readonly string[] StyleNames = { "Balanced", "Possession", "Counter Attack", "High Press", "Defensive" };
        private static readonly PlayerDuty[] FullbackDuties = { PlayerDuty.Auto, PlayerDuty.Defensive, PlayerDuty.WingBack };
        private static readonly PlayerDuty[] MidfieldDuties = { PlayerDuty.Auto, PlayerDuty.BallWinner, PlayerDuty.Playmaker, PlayerDuty.BoxToBox };
        private static readonly PlayerDuty[] StrikerDuties = { PlayerDuty.Auto, PlayerDuty.TargetMan, PlayerDuty.Runner };
        private static readonly float[] Tempos = { 0f, 0.25f, 0.5f, 0.75f, 1f };
        private static readonly float[] Focuses = { -1f, 0f, 1f };
        private static readonly float[] Wastes = { 0f, 0.5f, 1f };
        private static readonly string[] TacticKeys = { "career.defensive_formation", "career.style", "career.role.fullbacks", "career.role.midfield", "career.role.strikers" };

        private const int Options = 5, PenaltyRows = 8;
        private static readonly int[] Designated = { 5, 1, 1 }; // la tanda tiene cinco; en los tiros libres y los córners patea el primero que esté en la cancha
        private static readonly AttributeId[][] DutyAttributes =
        {
            new[] { AttributeId.Finishing, AttributeId.Composure }, new[] { AttributeId.Shooting, AttributeId.Crossing }, new[] { AttributeId.Crossing, AttributeId.Passing }
        };
        private const float PanelLeft = 1101f, PanelWidth = 738f, TabStep = 187f;
        private const float ScopeY = 188f, ScopeTextWide = 690f, ScopeTextNarrow = 424f;
        private static readonly float[] TakerWidths = { 54f, 324f, 80f, 90f, 90f, 100f };
        private static readonly float[] TakerCentres = CentresOf(PanelLeft, TakerWidths);

        private enum Group { Starter, Bench, Reserve }

        /// <summary>Solapas de la derecha.</summary>
        private enum Tab { Eleven, Tactics, Instructions, Penalties }

        private readonly LineupBoard _board;
        private FormationPicker _picker;
        private readonly UiButton _prev, _next, _takerUp, _takerDown, _takerFirst;
        private readonly UiButton[] _duties = new UiButton[MatchEngine.TakerDuties]; // en el orden de TakerDuty
        private readonly Text _takerHint;
        private TakerDuty _duty;
        private readonly UiButton[] _tabs = new UiButton[4], _option = new UiButton[Options];
        private readonly Text[] _optionName = new Text[Options], _optionHint = new Text[Options];
        private readonly Transform _optionPanel, _takerPanel;
        private readonly TextGrid _takers;
        private readonly UiButton[] _bench, _reserves;
        private readonly Text _mode, _page;
        private readonly List<int> _starterIds = new List<int>(), _benchIds = new List<int>(), _reserveIds = new List<int>();
        private Group _selectedGroup;
        private int _selectedIndex = -1;
        private int _reserveOffset, _takerOffset, _takerSelected = -1;
        private List<int> _takerOrder = new List<int>();
        private Tab _tab;
        private UserPlan _plan;
        private readonly UiButton _toBase;
        private readonly Image _scope;
        private readonly Text _scopeText;

        /// <summary>Se está por jugar: los cambios valen solo para el partido de hoy. Lo pide quien abre la pantalla y dura hasta que se cierra.</summary>
        public bool ForTheMatch { get; set; }

        /// <summary>Crea la pantalla (oculta).</summary>
        public CareerLineupScreen(Transform root, ICareerHost host) : base(root, "Alineacion", host)
        {
            Transform p = Panel;
            // Misma vista que la alineación del amistoso (cancha con fichas, suplentes y no convocados), ajustada al alto que deja la barra de la carrera.
            _board = new LineupBoard(p, MaxBench, ReserveRows, BoardScale, BoardOffset, BoardSize, true, BoardRowStep);
            _board.Title.text = Locale.Get("lineup.title_career");
            _board.Hint.text = Locale.Get("lineup.hint_career");
            _bench = _board.Bench;
            _reserves = _board.Reserves;
            _board.Auto.Label.text = Locale.Get("lineup.auto");
            _board.Done.Label.text = Locale.Get("career.back");
            _prev = UiKit.Button(p, "Anterior", new Vector2(1675f - 130f, 285f), new Vector2(110f, 56f), "<", 30, UiTheme.Button);
            _next = UiKit.Button(p, "Siguiente", new Vector2(1675f + 130f, 285f), new Vector2(110f, 56f), ">", 30, UiTheme.Button);
            _page = UiKit.Label(p, "Pagina", new Vector2(1675f, 285f), new Vector2(140f, 50f), string.Empty, 25, UiTheme.TextDim);
            _mode = UiKit.Label(p, "Modo", new Vector2(1265f, 285f), new Vector2(390f, 40f), string.Empty, 25, UiTheme.Amber);
            _scope = UiArt.Shape(UiKit.Panel(p, "Alcance", new Vector2(PanelLeft + PanelWidth * 0.5f, ScopeY), new Vector2(PanelWidth, 88f), UiTheme.Card), UiArt.Chamfer);
            _scopeText = UiKit.Label(p, "AlcanceTexto", Vector2.zero, new Vector2(ScopeTextWide, 80f), string.Empty, 24, UiTheme.Text, TextAnchor.MiddleLeft);
            _toBase = UiKit.Button(p, "VolverAlOnceInicial", new Vector2(PanelLeft + PanelWidth - 150f, ScopeY), new Vector2(276f, 68f), Locale.Get("lineup.to_base"), 24, UiTheme.Button);
            _board.BenchHeader.text = Locale.Get("lineup.bench").ToUpperInvariant();
            _board.ReservesHeader.text = Locale.Get("lineup.reserves").ToUpperInvariant();
            for (int i = 0; i < _tabs.Length; i++)
            {
                _tabs[i] = UiKit.Button(p, "Solapa" + i, new Vector2(PanelLeft + 89f + i * TabStep, 950f), new Vector2(178f, 54f), Locale.Get("lineup.tab" + i), 25, UiTheme.Button);
            }

            // Táctica e instrucciones comparten las mismas cinco filas: nombre, para qué sirve y un botón que recorre las opciones.
            _optionPanel = CreateGroup(p, "Opciones");
            for (int i = 0; i < Options; i++)
            {
                float y = 780f - i * 104f;
                _optionName[i] = UiKit.Label(_optionPanel, "Nombre" + i, new Vector2(PanelLeft + 210f, y + 20f), new Vector2(420f, 44f), string.Empty, 28, UiTheme.Text, TextAnchor.MiddleLeft);
                _optionHint[i] = UiKit.Label(_optionPanel, "Ayuda" + i, new Vector2(PanelLeft + 210f, y - 24f), new Vector2(420f, 48f), string.Empty, 22, UiTheme.TextDim, TextAnchor.UpperLeft);
                _option[i] = UiKit.Button(_optionPanel, "Opcion" + i, new Vector2(PanelLeft + PanelWidth - 145f, y), new Vector2(290f, 68f), string.Empty, 26, UiTheme.Button);
            }

            _takerPanel = CreateGroup(p, "Pateadores");
            for (int i = 0; i < _duties.Length; i++)
            {
                _duties[i] = UiKit.Button(_takerPanel, "Tarea" + i, new Vector2(PanelLeft + 121f + i * 248f, 820f), new Vector2(238f, 46f), Locale.Get("takers.duty" + i), 25, UiTheme.Button);
            }

            _takers = new TextGrid(_takerPanel, "Pateador", new Vector2(PanelLeft, 768f), 43f, TakerCentres, TakerWidths, PenaltyRows + 1, 21);
            _takerHint = UiKit.Label(_takerPanel, "AyudaPenales", new Vector2(PanelLeft + PanelWidth * 0.5f, 360f), new Vector2(PanelWidth, 84f), string.Empty, 22, UiTheme.TextDim, TextAnchor.MiddleLeft);
            _takerFirst = UiKit.Button(_takerPanel, "Primero", new Vector2(PanelLeft + 70f, 285f), new Vector2(140f, 56f), Locale.Get("takers.first"), 24, UiTheme.AccentDark);
            _takerUp = UiKit.Button(_takerPanel, "Subir", new Vector2(PanelLeft + 204f, 285f), new Vector2(112f, 56f), Locale.Get("penalties.up"), 24, UiTheme.AccentDark);
            _takerDown = UiKit.Button(_takerPanel, "Bajar", new Vector2(PanelLeft + 324f, 285f), new Vector2(112f, 56f), Locale.Get("penalties.down"), 24, UiTheme.AccentDark);
        }

        /// <summary>Crea la pantalla de las cinco formaciones (va por encima de la barra de la carrera).</summary>
        /// <param name="root">Área de diseño de la carrera.</param>
        public void CreatePicker(Transform root) => _picker = new FormationPicker(root);

        /// <summary>Están abiertas las cinco formaciones: nada más recibe toques.</summary>
        public bool ModalOpen => _picker.Visible;

        /// <summary>Cierra las cinco formaciones si están abiertas.</summary>
        /// <returns>Verdadero si estaban abiertas.</returns>
        public bool CloseModal()
        {
            bool open = _picker.Visible;
            _picker.Hide();
            return open;
        }

        private void ShowFormations()
        {
            int next = Session.NextOpponentId();
            string rival = next == 0 ? string.Empty : CareerText.Format("formation.rival", Data.Club(next).Name, Session.IdentityOf(next).Formation);
            _picker.Show(_plan.Tactics.Formation, f => Session.FormationRating(f.Name), rival);
        }

        private static float[] CentresOf(float left, float[] widths)
        {
            var centres = new float[widths.Length];
            for (int i = 0; i < widths.Length; i++)
            {
                centres[i] = left + widths[i] * 0.5f;
                left += widths[i];
            }

            return centres;
        }

        private void ShowTab(Tab tab)
        {
            _tab = tab;
            _selectedIndex = -1;
            _takerSelected = -1;
            _takerOffset = 0;
        }

        /// <inheritdoc />
        public override void SetVisible(bool visible)
        {
            if (!visible && Visible && Session != null)
            {
                Session.TidyMatchPlan(); // si no cambió nada, hoy sale el once inicial
                ForTheMatch = false;
            }

            if (visible)
            {
                _plan = ForTheMatch ? Session.OpenMatchPlan() : Session.BasePlan;
                _selectedIndex = -1;
                _reserveOffset = 0;
                ShowTab(Tab.Eleven);
                LoadFromSession();
            }

            base.SetVisible(visible);
        }

        /// <summary>Lee del núcleo la alineación del plan que se edita (la elegida o la automática).</summary>
        private void LoadFromSession()
        {
            MatchPreparation.Lineup l = Session.LineupOf(_plan);
            _starterIds.Clear();
            _benchIds.Clear();
            _reserveIds.Clear();
            _starterIds.AddRange(l.Starters.Select(x => x.Id));
            _benchIds.AddRange(l.Bench.Select(x => x.Id));
            var chosen = new HashSet<int>(_starterIds.Concat(_benchIds));
            _reserveIds.AddRange(Session.Squad(Data.UserClubId)
                .Where(x => !chosen.Contains(x.Id))
                .OrderByDescending(x => PlayerRatings.Overall(x.Attributes, x.Position)).Select(x => x.Id));
        }

        private Player PlayerOf(int id) => Data.Players[id];

        private string StatusTag(int id)
        {
            PlayerCondition c = Data.Conditions[id];
            return c.InjuryDays > 0 ? "  " + CareerText.Format("career.status.injured", c.InjuryDays)
                : c.SuspendedMatches > 0 ? "  " + CareerText.Format("career.status.banned", c.SuspendedMatches) : string.Empty;
        }

        private bool Available(int id) => Data.Conditions[id].Available;

        /// <inheritdoc />
        public override void Refresh()
        {
            if (Session == null || _starterIds.Count == 0)
            {
                return;
            }

            Formation formation = CareerSession.FormationOf(_plan);
            _board.Formation.text = formation.Name;
            Club club = Data.Club(Data.UserClubId);
            _board.Title.text = Locale.Get(_plan.OnlyForMatch ? "lineup.title_match" : "lineup.title_career") + " · " + club.Name.ToUpperInvariant();
            RefreshScope();
            Color kit = KitColors.From(TeamOf(club).Home).Shirt;
            float sum = 0f;
            _board.HideTokensFrom(_starterIds.Count);
            Vector2[] spots = _board.SlotPositions(formation.Slots);
            for (int i = 0; i < MaxStarters && i < _starterIds.Count; i++)
            {
                Player pl = PlayerOf(_starterIds[i]);
                FormationSlot slot = formation.Slots[i];
                int shown = Mathf.RoundToInt(RosterFactory.DisplayRating(pl.Attributes, slot.Role));
                sum += shown;
                bool selected = _selectedGroup == Group.Starter && _selectedIndex == i;
                bool offPosition = PlayerRatings.LineOf(pl.Position) != PlayerRatings.LineOf(slot.Role);
                // Ficha del color del club con número blanco o negro; selección, no disponible y fuera de posición, en el anillo.
                Color? ring = selected ? UiTheme.Accent : !Available(pl.Id) ? LineupBoard.UnavailableRing : offPosition ? LineupBoard.OffPositionRing : (Color?)null;
                _board.SetToken(i, spots[i], PlayerLabels.Code(slot.Role), PlayerLabels.Surname(pl.LastName), shown, kit, LineupBoard.ReadableOn(kit), ring, Data.Conditions[pl.Id].Fitness);
            }

            _board.Rating.text = CareerText.Format("lineup.rating", (sum / Mathf.Max(1, _starterIds.Count)).ToString("0.0", NumberText.Format));
            for (int i = 0; i < _tabs.Length; i++)
            {
                _tabs[i].Background.color = i == (int)_tab ? UiTheme.Selected : UiTheme.Button;
            }

            bool eleven = _tab == Tab.Eleven;
            _board.BenchHeader.gameObject.SetActive(eleven);
            _board.ReservesHeader.gameObject.SetActive(eleven);
            _mode.gameObject.SetActive(eleven);
            _optionPanel.gameObject.SetActive(_tab == Tab.Tactics || _tab == Tab.Instructions);
            _takerPanel.gameObject.SetActive(_tab == Tab.Penalties);
            _board.Auto.SetVisible(eleven || _tab == Tab.Penalties);
            switch (_tab)
            {
                case Tab.Eleven: RefreshEleven(); break;
                case Tab.Tactics: RefreshTactics(); break;
                case Tab.Instructions: RefreshInstructions(); break;
                default: RefreshTakers(); break;
            }

            if (!eleven)
            {
                foreach (UiButton row in _bench) { row.SetVisible(false); }
                foreach (UiButton row in _reserves) { row.SetVisible(false); }
            }
        }

        // Qué se está editando: el once inicial, que vale siempre, o la alineación de hoy, que no lo cambia.
        private void RefreshScope()
        {
            bool canReturn = _plan.OnlyForMatch && Session.MatchPlanDiffers;
            _toBase.SetVisible(canReturn);
            _scope.color = _plan.OnlyForMatch ? UiTheme.Selected : UiTheme.Card;
            _scopeText.color = _plan.OnlyForMatch ? UiTheme.Gold : UiTheme.Body;
            _scopeText.text = Locale.Get(_plan.OnlyForMatch ? "lineup.scope_match" : Session.MatchPlan != null ? "lineup.scope_base_today" : "lineup.scope_base");
            float width = canReturn ? ScopeTextNarrow : ScopeTextWide;
            _scopeText.rectTransform.sizeDelta = new Vector2(width, 80f);
            _scopeText.rectTransform.anchoredPosition = new Vector2(PanelLeft + 24f + width * 0.5f, ScopeY);
        }

        private void SetPages(int offset, int rows, int count)
        {
            int pages = Mathf.Max(1, (count + rows - 1) / rows);
            _page.text = count == 0 ? string.Empty : CareerText.Format("career.page", offset / rows + 1, pages);
            _prev.SetVisible(pages > 1);
            _next.SetVisible(pages > 1);
        }

        private void SetOption(int i, string name, string hint, string value, bool active)
        {
            _optionName[i].text = name;
            _optionHint[i].text = hint;
            _option[i].Label.text = value;
            _option[i].Background.color = active ? UiTheme.Selected : UiTheme.Button;
        }

        private void RefreshTactics()
        {
            SetPages(0, 1, 0);
            UserTactics t = _plan.Tactics;
            string[] values =
            {
                string.IsNullOrEmpty(t.DefensiveFormation) ? Locale.Get("career.same") : t.DefensiveFormation, Locale.Get("style." + t.Style),
                Locale.Get("career.duty." + (int)t.FullbackDuty), Locale.Get("career.duty." + (int)t.MidfieldDuty), Locale.Get("career.duty." + (int)t.StrikerDuty)
            };
            for (int i = 0; i < Options; i++)
            {
                SetOption(i, Locale.Get(TacticKeys[i]), Locale.Get(TacticKeys[i] + ".hint"), values[i], false);
            }
        }

        private void RefreshInstructions()
        {
            SetPages(0, 1, 0);
            TacticInstructions t = _plan.Instructions;
            string[] values =
            {
                Locale.Get("instr.tempo." + Nearest(Tempos, t.Tempo)), Locale.Get("instr.focus." + Nearest(Focuses, t.AttackFocus)), Locale.Get(t.CounterAttack ? "instr.on" : "instr.off"),
                Locale.Get(t.OffsideTrap ? "instr.on" : "instr.off"), Locale.Get("instr.waste." + Nearest(Wastes, t.TimeWasting))
            };
            for (int i = 0; i < Options; i++)
            {
                SetOption(i, Locale.Get("instr." + i), Locale.Get("instr." + i + ".hint"), values[i], (i == 2 && t.CounterAttack) || (i == 3 && t.OffsideTrap));
            }
        }

        private void RefreshTakers()
        {
            _takerOrder = Session.EffectiveTakers(_duty, _plan);
            for (int i = 0; i < _duties.Length; i++)
            {
                _duties[i].Background.color = i == (int)_duty ? UiTheme.Selected : UiTheme.Button;
            }

            _takerHint.text = Locale.Get("takers.hint" + (int)_duty);
            AttributeId[] shown = DutyAttributes[(int)_duty];
            _takerSelected = _takerSelected >= _takerOrder.Count ? -1 : _takerSelected;
            _takers.Clear();
            _takers.SetRow(0, "#", Locale.Get("career.col.name"), Locale.Get("career.col.pos"), Locale.Get("takers.col." + shown[0]), Locale.Get("takers.col." + shown[1]), Locale.Get("penalties.col.quality"));
            for (int k = 0; k < PenaltyRows && _takerOffset + k < _takerOrder.Count; k++)
            {
                int index = _takerOffset + k;
                Player pl = PlayerOf(_takerOrder[index]);
                _takers.SetRow(k + 1, CareerText.Num(index + 1), CareerText.Fit((pl.FirstName + " " + pl.LastName).Trim(), 22), PlayerLabels.Code(pl.Position),
                    CareerText.Num(pl.Attributes[shown[0]]), CareerText.Num(pl.Attributes[shown[1]]), CareerText.Num(Mathf.RoundToInt(CareerSession.TakerQuality(pl, _duty) * 100f)));
                _takers.SetColor(k + 1, 0, index < Designated[(int)_duty] ? StatusColors.Good : UiTheme.TextDim);
                _takers.Highlight(k + 1, index == _takerSelected);
            }

            SetPages(_takerOffset, PenaltyRows, _takerOrder.Count);
            _takerFirst.SetVisible(_takerSelected > 0);
            _takerUp.SetVisible(_takerSelected > 0);
            _takerDown.SetVisible(_takerSelected >= 0 && _takerSelected < _takerOrder.Count - 1);
        }

        private void RefreshEleven()
        {
            for (int i = 0; i < MaxBench; i++)
            {
                _bench[i].SetVisible(true);
                bool selected = _selectedGroup == Group.Bench && _selectedIndex == i;
                if (i < _benchIds.Count)
                {
                    Player pl = PlayerOf(_benchIds[i]);
                    _board.SetBench(i, PlayerLabels.Code(pl.Position), Name(pl) + StatusTag(pl.Id), CareerText.Num(Session.VisibleRating(pl)), Data.Conditions[pl.Id].Fitness);
                    _bench[i].Background.color = selected ? UiTheme.Selected : Available(pl.Id) ? UiTheme.Button : Unavailable;
                }
                else
                {
                    _board.SetBench(i, "—", string.Empty, string.Empty);
                    _bench[i].Background.color = UiTheme.Button;
                }
            }

            for (int i = 0; i < ReserveRows; i++)
            {
                int index = _reserveOffset + i;
                bool used = index < _reserveIds.Count;
                _reserves[i].SetVisible(used);
                if (!used)
                {
                    continue;
                }

                Player pl = PlayerOf(_reserveIds[index]);
                bool selected = _selectedGroup == Group.Reserve && _selectedIndex == index;
                _board.SetReserve(i, PlayerLabels.Code(pl.Position), Name(pl) + StatusTag(pl.Id), CareerText.Num(Session.VisibleRating(pl)), Data.Conditions[pl.Id].Fitness);
                _reserves[i].Background.color = selected ? UiTheme.Selected : Available(pl.Id) ? UiTheme.Button : Unavailable;
            }

            SetPages(_reserveOffset, ReserveRows, _reserveIds.Count);
            _mode.text = Locale.Get(_plan.HasCustomLineup ? "lineup.manual" : "lineup.automatic");
        }

        private static string Name(Player p) => string.IsNullOrEmpty(p.FirstName) ? p.LastName : p.FirstName[0] + ". " + p.LastName;

        /// <inheritdoc />
        public override void Tap(Vector2 p)
        {
            if (_picker.Visible)
            {
                Formation chosen = _picker.Tap(p);
                if (chosen != null)
                {
                    _plan.Tactics.Formation = chosen.Name;
                    _selectedIndex = -1;
                    LoadFromSession();
                    Refresh();
                }

                return;
            }

            if (_board.FormationButton.Contains(p))
            {
                ShowFormations();
                return;
            }

            if (_board.Done.Contains(p))
            {
                Host.Open(Host.TakeBack(CareerSection.Squad)); // desde la pantalla previa al partido vuelve a ella
                return;
            }

            if (_toBase.Root.activeSelf && _toBase.Contains(p))
            {
                Session.DropMatchPlan();
                _plan = Session.OpenMatchPlan();
                _selectedIndex = _takerSelected = -1;
                LoadFromSession();
                Host.SetStatus(Locale.Get("lineup.back_to_base"));
                Refresh();
                return;
            }

            for (int i = 0; i < _tabs.Length; i++)
            {
                if (_tabs[i].Contains(p))
                {
                    ShowTab((Tab)i);
                    Refresh();
                    return;
                }
            }

            if (_tab == Tab.Penalties && _board.Auto.Contains(p))
            {
                Session.SetTakers(_duty, new int[0], _plan);
                _takerSelected = -1;
                Host.SetStatus(Locale.Get("penalties.auto_done"));
                Refresh();
                return;
            }

            if (_tab == Tab.Eleven && _board.Auto.Contains(p))
            {
                Session.ClearUserLineup(_plan);
                _selectedIndex = -1;
                LoadFromSession();
                Host.SetStatus(Locale.Get("lineup.reset"));
                Refresh();
                return;
            }

            if (_board.FormationPrevious.Contains(p) || _board.FormationNext.Contains(p))
            {
                int at = System.Array.IndexOf(FormationNames, _plan.Tactics.Formation);
                int step = _board.FormationNext.Contains(p) ? 1 : -1;
                _plan.Tactics.Formation = FormationNames[((at < 0 ? 0 : at) + step + FormationNames.Length) % FormationNames.Length];
                _selectedIndex = -1;
                LoadFromSession();
            }
            else if (_tab == Tab.Tactics && OptionAt(p) >= 0)
            {
                CycleTactic(OptionAt(p));
            }
            else if (_tab == Tab.Instructions && OptionAt(p) >= 0)
            {
                CycleInstruction(OptionAt(p));
            }
            else if (_tab == Tab.Penalties && TapTakers(p))
            {
                // el toque era de la lista de pateadores
            }
            else if (_tab == Tab.Eleven && _prev.Contains(p))
            {
                _reserveOffset = Mathf.Max(0, _reserveOffset - ReserveRows);
            }
            else if (_tab == Tab.Eleven && _next.Contains(p) && _reserveOffset + ReserveRows < _reserveIds.Count)
            {
                _reserveOffset += ReserveRows;
            }
            else if (TryHit(p, out Group group, out int index))
            {
                Choose(group, index);
            }

            Refresh();
        }

        private int OptionAt(Vector2 p)
        {
            for (int i = 0; i < Options; i++)
            {
                if (_option[i].Contains(p))
                {
                    return i;
                }
            }

            return -1;
        }

        private static T Next<T>(T[] values, T current) => values[(System.Array.IndexOf(values, current) + 1) % values.Length];

        private static int Nearest(float[] values, float v)
        {
            int best = 0;
            for (int i = 1; i < values.Length; i++)
            {
                if (Mathf.Abs(values[i] - v) < Mathf.Abs(values[best] - v))
                {
                    best = i;
                }
            }

            return best;
        }

        private static float NextValue(float[] values, float v) => values[(Nearest(values, v) + 1) % values.Length];

        private void CycleTactic(int option)
        {
            UserTactics t = _plan.Tactics;
            switch (option)
            {
                case 0:
                    // Sin balón: «igual» y después cada dibujo (todos tienen once puestos).
                    int i = string.IsNullOrEmpty(t.DefensiveFormation) ? -1 : System.Array.IndexOf(FormationNames, t.DefensiveFormation);
                    t.DefensiveFormation = i + 1 >= FormationNames.Length ? string.Empty : FormationNames[i + 1];
                    break;
                case 1: t.Style = Next(StyleNames, t.Style); break;
                case 2: t.FullbackDuty = Next(FullbackDuties, t.FullbackDuty); break;
                case 3: t.MidfieldDuty = Next(MidfieldDuties, t.MidfieldDuty); break;
                default: t.StrikerDuty = Next(StrikerDuties, t.StrikerDuty); break;
            }
        }

        private void CycleInstruction(int option)
        {
            TacticInstructions t = _plan.Instructions;
            Session.SetInstructions(option == 0 ? NextValue(Tempos, t.Tempo) : t.Tempo, option == 1 ? NextValue(Focuses, t.AttackFocus) : t.AttackFocus,
                option == 2 ? !t.CounterAttack : t.CounterAttack, option == 3 ? !t.OffsideTrap : t.OffsideTrap, option == 4 ? NextValue(Wastes, t.TimeWasting) : t.TimeWasting, _plan);
        }

        private bool TapTakers(Vector2 p)
        {
            if (_prev.Contains(p)) { _takerOffset = Mathf.Max(0, _takerOffset - PenaltyRows); _takerSelected = -1; return true; }
            if (_next.Contains(p))
            {
                _takerOffset += _takerOffset + PenaltyRows < _takerOrder.Count ? PenaltyRows : 0;
                _takerSelected = -1;
                return true;
            }

            for (int i = 0; i < _duties.Length; i++)
            {
                if (_duties[i].Contains(p))
                {
                    _duty = (TakerDuty)i;
                    _takerSelected = -1;
                    _takerOffset = 0;
                    return true;
                }
            }

            for (int i = 0; i < _starterIds.Count; i++)
            {
                if (_board.Tokens[i].Circle.Contains(p)) // tocarlo en la cancha lo busca en la lista
                {
                    _takerSelected = _takerOrder.IndexOf(_starterIds[i]);
                    _takerOffset = Mathf.Max(0, _takerSelected) / PenaltyRows * PenaltyRows;
                    return true;
                }
            }

            if (_takerSelected > 0 && _takerFirst.Contains(p)) { MoveTaker(-_takerSelected); return true; }
            if (_takerSelected > 0 && _takerUp.Contains(p)) { MoveTaker(-1); return true; }
            if (_takerSelected >= 0 && _takerSelected < _takerOrder.Count - 1 && _takerDown.Contains(p)) { MoveTaker(1); return true; }
            int row = _takers.RowAt(p) - 1;
            if (row < 0 || _takerOffset + row >= _takerOrder.Count)
            {
                return false;
            }

            _takerSelected = _takerOffset + row;
            return true;
        }

        private void MoveTaker(int direction)
        {
            var order = new List<int>(_takerOrder);
            int other = _takerSelected + direction;
            int id = order[_takerSelected];
            order.RemoveAt(_takerSelected);
            order.Insert(other, id);
            Session.SetTakers(_duty, order, _plan); // queda guardado el orden completo: lo elegido deja de ser automático
            _takerSelected = other;
            _takerOffset = other / PenaltyRows * PenaltyRows; // la lista sigue al jugador si cambia de página
            Host.SetStatus(Locale.Get("penalties.saved"));
        }

        private bool TryHit(Vector2 p, out Group group, out int index)
        {
            for (int i = 0; i < _starterIds.Count; i++)
            {
                if (_board.Tokens[i].Circle.Contains(p))
                {
                    group = Group.Starter;
                    index = i;
                    return true;
                }
            }

            for (int i = 0; i < MaxBench && _tab == Tab.Eleven; i++)
            {
                if (_bench[i].Contains(p))
                {
                    group = Group.Bench;
                    index = i;
                    return true;
                }
            }

            for (int i = 0; i < ReserveRows && _tab == Tab.Eleven; i++)
            {
                if (_reserves[i].Contains(p))
                {
                    group = Group.Reserve;
                    index = _reserveOffset + i;
                    return true;
                }
            }

            group = Group.Starter;
            index = -1;
            return false;
        }

        private List<int> ListOf(Group g) => g == Group.Starter ? _starterIds : g == Group.Bench ? _benchIds : _reserveIds;

        private void Choose(Group group, int index)
        {
            // Un lugar vacío del banco solo recibe a un no convocado: lo suma al banco.
            if (group == Group.Bench && index >= _benchIds.Count)
            {
                if (_selectedIndex >= 0 && _selectedGroup == Group.Reserve && _benchIds.Count < MaxBench)
                {
                    int id = _reserveIds[_selectedIndex];
                    _reserveIds.RemoveAt(_selectedIndex);
                    _benchIds.Add(id);
                    _selectedIndex = -1;
                    Save();
                }

                return;
            }

            if (_selectedIndex < 0)
            {
                _selectedGroup = group;
                _selectedIndex = index;
                return;
            }

            if (_selectedGroup == group && _selectedIndex == index)
            {
                _selectedIndex = -1; // tocar otra vez el mismo suelta la selección
                return;
            }

            if (_selectedGroup == Group.Reserve && group == Group.Reserve)
            {
                _selectedIndex = index; // entre no convocados no hay nada que intercambiar: se cambia la selección
                return;
            }

            List<int> a = ListOf(_selectedGroup), b = ListOf(group);
            int temp = a[_selectedIndex];
            a[_selectedIndex] = b[index];
            b[index] = temp;
            _selectedIndex = -1;
            Save();
        }

        private void Save()
        {
            if (!Session.SetUserLineup(_starterIds, _benchIds, _plan))
            {
                bool foreign = Session.ForeignAmong(_starterIds.Concat(_benchIds)) > Session.MaxForeignersPerMatch;
                Host.SetStatus(Locale.Get(foreign ? "lineup.foreign_limit" : "lineup.invalid"));
                LoadFromSession();
                return;
            }

            bool injured = _starterIds.Any(id => !Available(id));
            Host.SetStatus(Locale.Get(injured ? "lineup.saved_injured" : _plan.OnlyForMatch ? "lineup.saved_match" : "lineup.saved"));
        }
    }
}

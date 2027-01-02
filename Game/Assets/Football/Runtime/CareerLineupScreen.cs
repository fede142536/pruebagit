using System;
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
    /// Formación y táctica del DT en el modo carrera, todo en una pantalla (<see cref="SquadSheet"/>, la misma que se abre durante el partido). En la primera
    /// solapa, en el centro los suplentes (hasta nueve) y a la derecha los jugadores no convocados. Se toca un jugador y después otro para intercambiarlos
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

        private enum Group { Starter, Bench, Reserve }

        private readonly SquadSheet _sheet;
        private readonly LineupBoard _board;
        private readonly UiButton _presetPrev, _presetNext, _presetSave, _presetLoad;
        private const float RestFitness = 0.79f;
        private readonly UiButton _rotationOpen, _rotationClose, _rotationApply;
        private readonly Transform _rotation;
        private readonly Text _rotationSchedule, _rotationCurrent, _rotationSelected, _rotationSelectedTitle;
        private int _presetSlot, _presetPointer = -1;
        private Vector2 _presetStart;
        private FormationPicker _picker;
        private readonly UiButton[] _bench, _reserves;
        private readonly List<int> _starterIds = new List<int>(), _benchIds = new List<int>(), _reserveIds = new List<int>();
        private Group _selectedGroup;
        private int _selectedIndex = -1;
        private int _reserveOffset;
        private UserPlan _plan;

        /// <summary>Se está por jugar: los cambios valen solo para el partido de hoy. Lo pide quien abre la pantalla y dura hasta que se cierra.</summary>
        public bool ForTheMatch { get; set; }

        /// <summary>Crea la pantalla (oculta).</summary>
        public CareerLineupScreen(Transform root, ICareerHost host) : base(root, "Alineacion", host)
        {
            _sheet = new SquadSheet(Panel, MaxBench, ReserveRows, Locale.Get("lineup.reserves"));
            _board = _sheet.Board;
            _bench = _board.Bench;
            _reserves = _board.Reserves;
            _presetPrev = UiKit.Button(Panel, "OnceAnterior", new Vector2(340, 70), new Vector2(70, 56), "<", 30, UiTheme.Button);
            _presetLoad = UiKit.Button(Panel, "AplicarOnce", new Vector2(540, 70), new Vector2(312, 56), "", 24, UiTheme.Button);
            _presetNext = UiKit.Button(Panel, "OnceSiguiente", new Vector2(742, 70), new Vector2(70, 56), ">", 30, UiTheme.Button);
            _presetSave = UiKit.Button(Panel, "GuardarOnce", new Vector2(894, 70), new Vector2(212, 56), Locale.Get("lineup.preset_save"), 23, UiTheme.AccentDark);
            _rotationOpen = UiKit.Button(Panel, "Rotation", new Vector2(1285, 70), new Vector2(340, 56), Locale.Get("lineup.rotation"), 24, UiTheme.AccentDark);
            _rotation = CreateGroup(Panel, "RotationPreview");
            UiKit.Panel(_rotation, "Sombra", new Vector2(960, 510), new Vector2(1920, 1020), new Color(0.02f, 0.045f, 0.07f, 0.89f));
            UiTheme.Frame(_rotation, "Marco", new Vector2(960, 510), new Vector2(1480, 760));
            UiTheme.Heading(_rotation, "Titulo", new Vector2(960, 826), new Vector2(1360, 54), Locale.Get("lineup.rotation"), 43, UiTheme.Text);
            _rotationSchedule = RotationText("Calendario", new Vector2(960, 698), new Vector2(1310, 146));
            UiKit.Panel(_rotation, "Divider", new Vector2(960, 600), new Vector2(1310, 3), UiTheme.Line);
            UiTheme.Heading(_rotation, "OnceActualTitulo", new Vector2(625, 552), new Vector2(620, 50), Locale.Get("lineup.rotation_current"), 30, UiTheme.Accent);
            _rotationSelectedTitle = UiTheme.Heading(_rotation, "OnceGuardadoTitulo", new Vector2(1295, 552), new Vector2(620, 50), string.Empty, 30, UiTheme.Accent);
            _rotationCurrent = RotationText("OnceActual", new Vector2(625, 375), new Vector2(620, 274));
            _rotationSelected = RotationText("OnceGuardado", new Vector2(1295, 375), new Vector2(620, 274));
            _rotationClose = UiKit.Button(_rotation, "CerrarRotacion", new Vector2(500, 184), new Vector2(330, 65), Locale.Get("career.back"), 26, UiTheme.Button);
            _rotationApply = UiKit.Button(_rotation, "AplicarRotacion", new Vector2(1410, 184), new Vector2(370, 65), string.Empty, 26, UiTheme.AccentDark);
            _rotation.gameObject.SetActive(false);
        }

        private Text RotationText(string name, Vector2 where, Vector2 size)
        {
            Text text = UiKit.Label(_rotation, name, where, size, string.Empty, 28, UiTheme.Text, TextAnchor.UpperLeft);
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            return text;
        }

        /// <summary>Crea la pantalla de las cinco formaciones (va por encima de la barra de la carrera).</summary>
        /// <param name="root">Área de diseño de la carrera.</param>
        public void CreatePicker(Transform root) => _picker = new FormationPicker(root, career: true);

        /// <summary>Están abiertas las cinco formaciones: nada más recibe toques.</summary>
        public bool ModalOpen => _picker.Visible || _rotation.gameObject.activeSelf;

        /// <summary>Cierra las cinco formaciones si están abiertas.</summary>
        /// <returns>Verdadero si estaban abiertas.</returns>
        public bool CloseModal()
        {
            bool open = ModalOpen;
            _picker.Hide();
            _rotation.gameObject.SetActive(false);
            return open;
        }

        private void ShowFormations()
        {
            int next = Session.NextOpponentId();
            string rival = next == 0 ? string.Empty : CareerText.Format("formation.rival", Data.Club(next).Name, Session.IdentityOf(next).Formation);
            _picker.Show(_plan.Tactics.Formation, f => Session.FormationRating(f.Name), rival, TeamOf(Data.Club(Data.UserClubId)), ForTheMatch ? Host.KitChoice : 0);
        }

        /// <inheritdoc />
        public override void SetVisible(bool visible)
        {
            if (!visible && Visible && Session != null)
            {
                _rotation.gameObject.SetActive(false);
                Session.TidyMatchPlan(); // si no cambió nada, hoy sale el once inicial
                ForTheMatch = false;
            }

            if (visible)
            {
                _plan = ForTheMatch ? Session.OpenMatchPlan() : Session.BasePlan;
                _selectedIndex = -1;
                _reserveOffset = 0;
                _sheet.ShowTab(SquadSheet.Tab.Eleven);
                _presetPointer = -1;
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
                : c.SuspendedMatches > 0 ? "  " + CareerText.Format("career.status.banned", c.SuspendedMatches)
                : Session.IsOneYellowAway(id) ? "  " + Locale.Get("career.status.booked") : string.Empty;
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
                _board.SetCard(i, Session.IsOneYellowAway(pl.Id) ? CardBadges.Yellow : (Color?)null); // apercibido: con otra amarilla se pierde un partido
            }

            _board.Rating.text = CareerText.Format("lineup.rating", (sum / Mathf.Max(1, _starterIds.Count)).ToString("0.0", NumberText.Format));
            if (_sheet.Current == SquadSheet.Tab.Eleven)
            {
                RefreshEleven();
            }

            _sheet.Refresh(Choices(), _sheet.Current == SquadSheet.Tab.SetPieces ? Takers() : null, null, true);
        }

        // Qué se está editando: el once inicial, que vale siempre, o la alineación de hoy, que no lo cambia.
        private void RefreshScope()
        {
            string text = Locale.Get(_plan.OnlyForMatch ? "lineup.scope_match" : Session.MatchPlan != null ? "lineup.scope_base_today" : "lineup.scope_base");
            _sheet.SetScope(text, _plan.OnlyForMatch, _plan.OnlyForMatch && Session.MatchPlanDiffers ? Locale.Get("lineup.to_base") : null);
        }

        private TacticChoices Choices()
        {
            UserTactics t = _plan.Tactics;
            TacticInstructions i = _plan.Instructions;
            return new TacticChoices
            {
                DefensiveFormation = t.DefensiveFormation, Style = t.Style, Fullbacks = t.FullbackDuty, Midfield = t.MidfieldDuty, Strikers = t.StrikerDuty,
                Tempo = i.Tempo, AttackFocus = i.AttackFocus, TimeWasting = i.TimeWasting, CounterAttack = i.CounterAttack, OffsideTrap = i.OffsideTrap,
                StyleCounters = Session.StyleCounters(t.Style), Corners = i.Corners, FreeKicks = i.FreeKicks, Marking = i.Marking
            };
        }

        private void Save(TacticChoices c)
        {
            UserTactics t = _plan.Tactics;
            t.DefensiveFormation = c.DefensiveFormation;
            t.Style = c.Style;
            t.FullbackDuty = c.Fullbacks;
            t.MidfieldDuty = c.Midfield;
            t.StrikerDuty = c.Strikers;
            Session.SetInstructions(c.Tempo, c.AttackFocus, c.CounterAttack, c.OffsideTrap, c.TimeWasting, _plan);
            Session.SetSetPieces(c.Corners, c.FreeKicks, c.Marking, _plan);
        }

        private List<TakerRow> Takers() => Session.EffectiveTakers(_sheet.Duty, _plan).ConvertAll(id =>
        {
            Player p = PlayerOf(id);
            return new TakerRow { Id = id, Name = (p.FirstName + " " + p.LastName).Trim(), Role = p.Position, Attributes = p.Attributes };
        });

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
                    _bench[i].Background.color = selected ? UiTheme.AccentDark : Available(pl.Id) ? UiTheme.Available : Unavailable;
                }
                else
                {
                    _board.SetBench(i, "—", string.Empty, string.Empty);
                    _bench[i].Background.color = UiTheme.Taken;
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
                _reserves[i].Background.color = selected ? UiTheme.AccentDark : Available(pl.Id) ? UiTheme.Available : Unavailable;
            }

            _sheet.SetPages(_reserveOffset, ReserveRows, _reserveIds.Count);
            UpdatePreset();
            _sheet.Mode.text = Locale.Get(_plan.HasCustomLineup ? "lineup.manual" : "lineup.automatic");
        }

        private static string Name(Player p) => string.IsNullOrEmpty(p.FirstName) ? p.LastName : p.FirstName[0] + ". " + p.LastName;

        private void CyclePreset(int direction)
        {
            _presetSlot = (_presetSlot + direction + CareerSession.LineupSlots) % CareerSession.LineupSlots;
            UpdatePreset();
        }

        private void UpdatePreset()
        {
            bool show = _sheet.Current == SquadSheet.Tab.Eleven;
            _presetPrev.SetVisible(show);
            _presetNext.SetVisible(show);
            _presetLoad.SetVisible(show);
            _presetSave.SetVisible(show);
            _rotationOpen.SetVisible(show);
            _presetLoad.Label.text = CareerText.Format(Session.HasLineupSlot(_presetSlot) ? "lineup.preset_use" : "lineup.preset_empty", _presetSlot + 1);
        }

        private void ShowRotation()
        {
            List<Fixture> schedule = Session.UserMatchSchedule(2);
            var dates = schedule.Select(f =>
            {
                bool home = f.HomeClubId == Data.UserClubId;
                Club rival = Data.Club(home ? f.AwayClubId : f.HomeClubId);
                return CareerText.Format(home ? "lineup.rotation_home" : "lineup.rotation_away", CareerText.Date(f.Date), rival?.Name ?? "—");
            }).ToList();

            if (schedule.Count == 2)
                dates.Add(CareerText.Format("lineup.rotation_gap", (int)(schedule[1].Date.Date - schedule[0].Date.Date).TotalDays));

            _rotationSchedule.text = dates.Count == 0 ? Locale.Get("career.no_match") : string.Join("\n", dates);
            _rotationCurrent.text = RestSummary(_starterIds);
            var saved = Session.PreviewLineupSlot(_presetSlot);
            _rotationSelectedTitle.text = CareerText.Format("lineup.rotation_slot", _presetSlot + 1);
            _rotationSelected.text = saved == null ? Locale.Get("lineup.rotation_empty") : RestSummary(saved.Starters.Select(p => p.Id));
            _rotationApply.SetVisible(saved != null);
            _rotationApply.Label.text = CareerText.Format("lineup.preset_use", _presetSlot + 1);
            _rotation.gameObject.SetActive(true);
        }

        private string RestSummary(IEnumerable<int> starters)
        {
            PlayerCondition[] conditions = starters.Where(Data.Conditions.ContainsKey).Select(id => Data.Conditions[id]).ToArray();
            var rest = conditions.Where(c => c.Available && c.Fitness < RestFitness).OrderBy(c => c.Fitness).ToList();
            var unavailable = conditions.Where(c => !c.Available).ToList();
            string average = conditions.Length == 0 ? "—" : CareerText.Percent((float)conditions.Average(c => c.Fitness));
            var lines = new List<string> { CareerText.Format("lineup.rotation_fitness", average) };
            if (rest.Count == 0)
                lines.Add(Locale.Get("lineup.rotation_ready"));
            else
            {
                lines.Add(CareerText.Format("lineup.rotation_rest", rest.Count));
                foreach (PlayerCondition condition in rest.Take(3))
                    lines.Add(Name(PlayerOf(condition.PlayerId)) + "  ·  " + CareerText.Percent(condition.Fitness));
            }
            if (unavailable.Count > 0)
                lines.Add(CareerText.Format("lineup.rotation_out", string.Join(", ", unavailable.Take(3).Select(c => Name(PlayerOf(c.PlayerId)))), unavailable.Count));
            return string.Join("\n", lines);
        }

        /// <summary>Desliza el selector de alineaciones para recorrer las ranuras.</summary>
        public void UpdateSwipe(PointerInput input, Func<Vector2, Vector2> local)
        {
            if (_sheet.Current != SquadSheet.Tab.Eleven) return;
            for (int i = 0; i < input.Count; i++)
            {
                PointerState pointer = input.Pointers[i];
                Vector2 p = local(pointer.Position);
                if (pointer.Phase == PointerPhase.Began && _presetLoad.Contains(p))
                {
                    _presetStart = p;
                    _presetPointer = pointer.Id;
                }
                else if (pointer.Id == _presetPointer && pointer.Phase == PointerPhase.Ended)
                {
                    _presetPointer = -1;
                    Vector2 delta = p - _presetStart;
                    if (Mathf.Abs(delta.x) > 85f && Mathf.Abs(delta.x) > Mathf.Abs(delta.y))
                        CyclePreset(delta.x < 0f ? 1 : -1);
                    else if (_presetLoad.Contains(p))
                        ApplyPreset();
                }
            }
        }

        private void ApplyPreset()
        {
            if (!Session.ApplyLineupSlot(_presetSlot, _plan)) return;
            _selectedIndex = -1;
            LoadFromSession();
            Host.SetStatus(CareerText.Format("lineup.preset_applied", _presetSlot + 1));
            Refresh();
        }

        /// <inheritdoc />
        public override void Tap(Vector2 p)
        {
            if (_rotation.gameObject.activeSelf)
            {
                if (_rotationApply.Contains(p))
                {
                    ApplyPreset();
                    _rotation.gameObject.SetActive(false);
                }
                else if (_rotationClose.Contains(p))
                    _rotation.gameObject.SetActive(false);
                return;
            }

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

            if (_rotationOpen.Contains(p))
            {
                ShowRotation();
                return;
            }

            if (_presetPrev.Contains(p)) { CyclePreset(-1); return; }
            if (_presetNext.Contains(p)) { CyclePreset(1); return; }
            if (_presetLoad.Contains(p)) return; // el fin del gesto diferencia un toque de un deslizamiento
            if (_presetSave.Contains(p))
            {
                Session.SaveLineupSlot(_presetSlot, _plan, _starterIds, _benchIds);
                UpdatePreset();
                Host.SetStatus(CareerText.Format("lineup.preset_saved", _presetSlot + 1));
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

            if (_sheet.ScopeAction.Contains(p))
            {
                Session.DropMatchPlan();
                _plan = Session.OpenMatchPlan();
                _selectedIndex = -1;
                LoadFromSession();
                Host.SetStatus(Locale.Get("lineup.back_to_base"));
                Refresh();
                return;
            }

            TacticChoices choices = Choices();
            SheetTouch touch = _sheet.Tap(p, choices);
            if (touch != SheetTouch.None)
            {
                _selectedIndex = -1;
                Apply(touch, choices);
                Refresh();
                return;
            }

            if (_sheet.Current == SquadSheet.Tab.Eleven && _board.Auto.Contains(p))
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
            else if (_sheet.Current == SquadSheet.Tab.Eleven && _sheet.PageAt(p) != 0)
            {
                int to = _reserveOffset + _sheet.PageAt(p) * ReserveRows;
                _reserveOffset = to < 0 || to >= _reserveIds.Count ? _reserveOffset : to;
            }
            else if (_sheet.Current == SquadSheet.Tab.SetPieces)
            {
                if (TryHit(p, out _, out int taker))
                {
                    _sheet.PointAtTaker(_starterIds[taker]); // tocarlo en la cancha lo busca en la lista
                }
            }
            else if (TryHit(p, out Group group, out int index))
            {
                Choose(group, index);
            }

            Refresh();
        }

        private void Apply(SheetTouch touch, TacticChoices choices)
        {
            if (touch == SheetTouch.AutoTakers)
            {
                Session.SetTakers(_sheet.Duty, new int[0], _plan);
                Host.SetStatus(Locale.Get("penalties.auto_done"));
            }
            else if (touch == SheetTouch.Takers)
            {
                Session.SetTakers(_sheet.Duty, _sheet.TakerIds, _plan); // queda guardado el orden completo: lo elegido deja de ser automático
                Host.SetStatus(Locale.Get("penalties.saved"));
            }
            else if (touch != SheetTouch.Shown)
            {
                Save(choices);
            }
        }

        private bool TryHit(Vector2 p, out Group group, out int index)
        {
            index = _board.TokenAt(p, _starterIds.Count);
            if (index >= 0)
            {
                group = Group.Starter;
                return true;
            }

            for (int i = 0; i < MaxBench && _sheet.Current == SquadSheet.Tab.Eleven; i++)
            {
                if (_bench[i].Contains(p))
                {
                    group = Group.Bench;
                    index = i;
                    return true;
                }
            }

            for (int i = 0; i < ReserveRows && _sheet.Current == SquadSheet.Tab.Eleven; i++)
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

using System.Collections.Generic;
using Football.Core.Common;
using Football.Core.Domain;
using Football.Core.MatchCore;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Pausa → PLANTEL Y TÁCTICA: la misma hoja del once inicial (<see cref="SquadSheet"/>) sobre el partido en juego. En la primera solapa se toca a uno del
    /// campo y después a otro para intercambiar los puestos, o a un suplente para hacer el cambio (entra en el próximo parón o al volver al partido); la segunda
    /// columna muestra los cambios de esta ventana, quién entra y quién sale: tocando uno se anula o se elige a otro (D-349). Las otras tres cambian en vivo el dibujo sin la pelota, el estilo, los roles, las instrucciones, las jugadas y los pateadores.
    /// Bloquea lo que el reglamento no permite. Todo el estado vive en el motor.
    /// </summary>
    public sealed class TacticsPanel
    {
        private const int MaxRows = 11, ChangeRows = 10;
        private const int MaxBench = SquadSelection.DefaultBenchSize;
        private const float HeadY = 1035f;
        private static readonly Color Pending = new Color(0.30f, 0.24f, 0.08f, 0.95f);

        private readonly GameObject _root;
        private readonly SquadSheet _sheet;
        private readonly LineupBoard _board;
        private readonly Text _score, _rival;
        private readonly FormationPicker _picker;
        private Color _kit = new Color(0.8f, 0.2f, 0.2f);
        private MatchEngine _engine;
        private MatchTape _tape;
        private string _message = string.Empty;
        private int _selected = -1;
        private int _changing = -1; // cambio de esta ventana elegido para corregirlo: lugar en el equipo del que sale
        private readonly int[] _changeRow = new int[ChangeRows]; // de quién es el cambio de cada fila
        private int _entering = -1; // suplente elegido antes que el que sale
        private readonly int[] _shown = new int[MaxBench]; // qué suplente va en cada fila: solo los que pueden entrar
        private int _shownCount;

        /// <summary>Se pidió volver al menú de pausa.</summary>
        public bool BackRequested { get; private set; }

        /// <summary>Está abierto.</summary>
        public bool Visible => _root.activeSelf;

        /// <summary>Crea el panel (oculto) dentro del menú de pausa.</summary>
        /// <param name="parent">Panel de la pausa.</param>
        public TacticsPanel(Transform parent)
        {
            Image back = UiKit.Panel(parent, "PlantelTactica", UiKit.Reference * 0.5f, UiKit.Reference, Color.clear);
            _root = back.gameObject;
            Transform t = back.transform;
            UiTheme.Background(t);
            UiTheme.Heading(t, "Titulo", new Vector2(603f, HeadY), new Vector2(1000f, 64f), Locale.Get("tac.title"), 46, UiTheme.Text);
            _score = UiKit.Label(t, "Marcador", new Vector2(1470f, HeadY + 18f), new Vector2(SquadSheet.PanelWidth, 44f), string.Empty, 32, UiTheme.Gold, TextAnchor.MiddleRight);
            _rival = UiKit.Label(t, "CambiosRival", new Vector2(1470f, HeadY - 22f), new Vector2(SquadSheet.PanelWidth, 34f), string.Empty, 25, UiTheme.TextDim, TextAnchor.MiddleRight);
            _sheet = new SquadSheet(t, MaxBench, ChangeRows, Locale.Get("tac.changes"));
            _sheet.Mode.rectTransform.anchoredPosition = new Vector2(SquadSheet.PanelLeft + SquadSheet.PanelWidth * 0.5f, _sheet.Mode.rectTransform.anchoredPosition.y); // acá no hay páginas: usa todo el ancho
            _sheet.Mode.rectTransform.sizeDelta = new Vector2(SquadSheet.PanelWidth, _sheet.Mode.rectTransform.sizeDelta.y);
            _board = _sheet.Board;
            _picker = new FormationPicker(t);
            _root.SetActive(false);
        }

        /// <summary>Abre el panel para el partido en curso (equipo 0, el de la persona).</summary>
        /// <param name="engine">Motor.</param>
        /// <param name="tape">Cinta por la que pasan las órdenes (así el partido se puede retomar).</param>
        /// <param name="kit">Color de la camiseta del equipo: las fichas de la cancha se pintan con él, como en el once inicial.</param>
        public void Show(MatchEngine engine, MatchTape tape, Color kit)
        {
            _tape = tape;
            _kit = kit;
            _engine = engine;
            _selected = _entering = _changing = -1;
            _message = string.Empty;
            BackRequested = false;
            _sheet.ShowTab(SquadSheet.Tab.Eleven);
            _root.SetActive(true);
            Refresh();
        }

        /// <summary>Cierra el panel.</summary>
        public void Hide()
        {
            _picker.Hide();
            _root.SetActive(false);
        }

        /// <summary>Ficha del jugador (de la cancha o del banco) que hay en un punto, o null.</summary>
        /// <param name="point">Punto en el área de diseño.</param>
        public PlayerCardInfo CardAt(Vector2 point)
        {
            if (_picker.Visible)
            {
                return null;
            }

            TeamState team = _engine.Teams[0];
            int onField = FieldAt(point);
            if (onField >= 0)
            {
                _selected = _entering = _changing = -1;
                Refresh();
                return PlayerCards.FromMatch(team.Players[onField]);
            }

            int onBench = BenchAt(point);
            return onBench < 0 ? null : PlayerCards.FromView(team.Bench[onBench]);
        }

        private int FieldAt(Vector2 point) => _board.TokenAt(point, Mathf.Min(_engine.Teams[0].Players.Length, MaxRows));

        private int BenchAt(Vector2 point)
        {
            for (int i = 0; _sheet.Current == SquadSheet.Tab.Eleven && i < _shownCount; i++)
            {
                if (_board.Bench[i].Contains(point))
                {
                    return _shown[i];
                }
            }

            return -1;
        }

        /// <summary>Procesa un toque (en coordenadas del área de diseño).</summary>
        /// <param name="point">Punto.</param>
        public void Tap(Vector2 point)
        {
            TeamState team = _engine.Teams[0];
            if (_picker.Visible)
            {
                Formation chosen = _picker.Tap(point);
                if (chosen != null && chosen != team.Formation)
                {
                    _tape.SetFormation(chosen);
                }

                Refresh();
                return;
            }

            if (_board.Done.Contains(point))
            {
                BackRequested = true;
                return;
            }

            if (_board.FormationButton.Contains(point) && team.Players.Length == Formations.F442.Slots.Length)
            {
                _picker.Show(team.Formation.Name, null, string.Format(Locale.Get("formation.rival"), _engine.Teams[1].Name, _engine.Teams[1].Formation.Name));
                return;
            }

            _message = string.Empty;
            if (_sheet.ScopeAction.Contains(point))
            {
                CancelChanges();
            }
            else if (_board.FormationPrevious.Contains(point) || _board.FormationNext.Contains(point))
            {
                CycleFormation(_board.FormationNext.Contains(point) ? 1 : -1);
            }
            else
            {
                TacticChoices choices = Choices();
                SheetTouch touch = _sheet.Tap(point, choices);
                if (touch == SheetTouch.None)
                {
                    TapPlayers(point);
                }
                else
                {
                    _entering = _changing = -1;
                    Apply(touch, choices);
                }
            }

            Refresh();
        }

        private void TapPlayers(Vector2 point)
        {
            TeamState team = _engine.Teams[0];
            int tapped = FieldAt(point), bench = BenchAt(point), change = ChangeAt(point);
            if (tapped >= 0 && _sheet.Current == SquadSheet.Tab.SetPieces)
            {
                _sheet.PointAtTaker(team.Players[tapped].PlayerId); // tocarlo en la cancha lo busca en la lista
            }
            else if (change >= 0 || tapped >= 0 && _selected < 0 && _entering < 0 && (_changing < 0 || _changing == tapped) && HasChange(tapped))
            {
                int touched = change >= 0 ? change : tapped;
                int next = _changing == touched ? -1 : touched;
                _selected = _entering = -1;
                _changing = next;
            }
            else if (_changing >= 0 && bench >= 0)
            {
                Substitute(_changing, bench); // entra otro por el mismo
            }
            else if (tapped >= 0 && _entering >= 0)
            {
                Substitute(tapped, _entering);
            }
            else if (tapped >= 0 && (_selected >= 0 || _changing >= 0) && _selected != tapped)
            {
                // Dos de la cancha siempre cambian de puesto, también si uno tiene un cambio pedido: el que entra jugará en el puesto nuevo (D-354).
                int first = _selected >= 0 ? _selected : _changing;
                bool done = _tape.SwapPositions(team.Players[first], team.Players[tapped]);
                _message = done ? string.Format(Locale.Get("tac.swapped"), SeenAs(first), SeenAs(tapped)) : Locale.Get("tac.keeperswap");
                _selected = _changing = -1;
            }
            else if (tapped >= 0)
            {
                _selected = _selected == tapped ? -1 : tapped;
            }
            else if (bench >= 0 && _selected >= 0)
            {
                Substitute(_selected, bench);
            }
            else if (bench >= 0 && _engine.SubstitutionsLeft(0) <= 0)
            {
                _message = Describe(SubstitutionResult.NoSubstitutionsLeft);
            }
            else if (bench >= 0)
            {
                _entering = _entering == bench ? -1 : bench;
            }
        }

        // El cambio se puede armar en cualquier orden: primero el que sale o primero el que entra.
        // Si el que sale ya tenía un cambio de esta ventana, el nuevo suplente toma el lugar del anterior.
        private void Substitute(int leaves, int enters)
        {
            if (HasChange(leaves))
            {
                _tape.CancelSubstitution(_engine.Teams[0].Players[leaves]);
            }

            MatchPlayer goes = _engine.Teams[0].Players[leaves];
            _message = string.Format(Describe(_tape.RequestSubstitution(goes, enters)), _engine.Teams[0].Bench[enters].Name, goes.Name);
            _selected = _entering = _changing = -1;
        }

        // Apellido que muestra la ficha: con un cambio pedido, el del que entra.
        private string SeenAs(int slot)
        {
            MatchPlayer p = _engine.Teams[0].Players[slot];
            return PlayerLabels.Surname((_engine.PendingIncoming(0, p.Index)?.Name) ?? p.Name);
        }

        private bool HasChange(int slot) => _engine.IsPendingOut(0, _engine.Teams[0].Players[slot].Index);

        /// <summary>Cambio de esta ventana que hay en un punto de la segunda columna (lugar en el equipo del que sale), o −1.</summary>
        private int ChangeAt(Vector2 point)
        {
            for (int i = 0; _sheet.Current == SquadSheet.Tab.Eleven && i < ChangeRows; i++)
            {
                if (_changeRow[i] >= 0 && _board.Reserves[i].Contains(point))
                {
                    return _changeRow[i];
                }
            }

            return -1;
        }

        // Con un cambio elegido anula solo ese; si no, todos los de esta ventana.
        private void CancelChanges()
        {
            if (_changing >= 0)
            {
                MatchPlayer stays = _engine.Teams[0].Players[_changing];
                _tape.CancelSubstitution(stays);
                _message = string.Format(Locale.Get("tac.cancelled_one"), stays.Name);
            }
            else
            {
                _tape.CancelSubstitutions();
                _message = Locale.Get("tac.cancelled");
            }

            _selected = _entering = _changing = -1;
        }

        private void Apply(SheetTouch touch, TacticChoices c)
        {
            switch (touch)
            {
                case SheetTouch.Shape:
                    _tape.SetDefensiveFormation(c.DefensiveFormation.Length == 0 ? null : Formations.Find(c.DefensiveFormation));
                    break;
                case SheetTouch.Idea: SetIdea(c); break;
                case SheetTouch.Plays: _tape.SetSetPieces(c.Corners, c.Marking, c.FreeKicks); break;
                case SheetTouch.Takers:
                    _tape.SetTakers(_sheet.Duty, _sheet.TakerIds.ToArray());
                    _message = Locale.Get("penalties.saved");
                    break;
                case SheetTouch.AutoTakers:
                    _tape.SetTakers(_sheet.Duty, null);
                    _message = Locale.Get("penalties.auto_done");
                    break;
                case SheetTouch.ManMark: CycleManMark(); break;
            }
        }

        private TacticChoices Choices()
        {
            TeamState team = _engine.Teams[0];
            TeamStyle s = team.BaseStyle;
            return new TacticChoices
            {
                Shapes = ShapesOf(team), DefensiveFormation = team.DefensiveFormation == null ? string.Empty : team.DefensiveFormation.Name, Style = s.Name,
                Fullbacks = s.FullbackDuty, Midfield = s.MidfieldDuty, Strikers = s.StrikerDuty, Tempo = s.Tempo, AttackFocus = s.AttackFocus, TimeWasting = s.TimeWasting,
                CounterAttack = s.CounterAttack, OffsideTrap = s.OffsideTrap, StyleCounters = Preset(s.Name).CounterAttack, Corners = team.Corners, FreeKicks = team.FreeKicks,
                Marking = team.Marking
            };
        }

        private static Formation[] ShapesOf(TeamState team) => team.Players.Length == Formations.Indoor3.Slots.Length ? Formations.Indoor : Formations.All;

        private TeamStyle Preset(string name) => TeamBuilder.ParseStyle(name, _engine.Config);

        private void SetIdea(TacticChoices c)
        {
            TeamStyle now = _engine.Teams[0].BaseStyle, next = now.Clone();
            if (c.Style != now.Name)
            {
                // Estilo nuevo: los roles y el contraataque que venían con el anterior pasan a ser los del nuevo; los que eligió la persona quedan.
                TeamStyle old = Preset(now.Name);
                next = Preset(c.Style).Clone();
                c.Fullbacks = now.FullbackDuty == old.FullbackDuty ? next.FullbackDuty : now.FullbackDuty;
                c.Midfield = now.MidfieldDuty == old.MidfieldDuty ? next.MidfieldDuty : now.MidfieldDuty;
                c.Strikers = now.StrikerDuty == old.StrikerDuty ? next.StrikerDuty : now.StrikerDuty;
                c.CounterAttack = next.CounterAttack || (now.CounterAttack && !old.CounterAttack);
            }

            next.FullbackDuty = c.Fullbacks;
            next.MidfieldDuty = c.Midfield;
            next.StrikerDuty = c.Strikers;
            next.Tempo = c.Tempo;
            next.AttackFocus = c.AttackFocus;
            next.CounterAttack = c.CounterAttack;
            next.OffsideTrap = c.OffsideTrap;
            next.TimeWasting = c.TimeWasting;
            _tape.SetStyle(next);
        }

        /// <summary>Marca personal del jugador elegido: pasa por los rivales de campo y vuelve a "sin marca".</summary>
        private void CycleManMark()
        {
            TeamState team = _engine.Teams[0], rivals = _engine.Teams[1];
            if (_selected < 0 || team.Players[_selected].IsKeeper)
            {
                _message = Locale.Get("tac.manmark.pick");
                return;
            }

            MatchPlayer marker = team.Players[_selected];
            int next = marker.ManMark == null ? 0 : System.Array.IndexOf(rivals.Players, marker.ManMark) + 1;
            while (next < rivals.Players.Length && (rivals.Players[next].IsKeeper || rivals.Players[next].SentOff))
            {
                next++;
            }

            _tape.SetManMark(marker, next < rivals.Players.Length ? rivals.Players[next] : null);
        }

        private void CycleFormation(int step)
        {
            TeamState team = _engine.Teams[0];
            Formation[] list = ShapesOf(team);
            int current = System.Array.IndexOf(list, team.Formation);
            _tape.SetFormation(list[((current < 0 ? 0 : current) + step + list.Length) % list.Length]);
        }

        private string Describe(SubstitutionResult r)
        {
            switch (r)
            {
                case SubstitutionResult.Accepted: return Locale.Get(_engine.Phase == MatchPhase.Playing ? "tac.sub.queued" : "tac.sub.done");
                case SubstitutionResult.NoSubstitutionsLeft: return string.Format(Locale.Get("tac.sub.nosubs"), _engine.Config.Rules.MaxSubstitutions);
                case SubstitutionResult.NoWindowsLeft: return Locale.Get("tac.sub.nowindows");
                case SubstitutionResult.PlayerUnavailable: return Locale.Get("tac.sub.unavailable");
                default: return Locale.Get("tac.sub.invalid");
            }
        }

        private void Refresh()
        {
            TeamState team = _engine.Teams[0];
            _board.Title.text = string.Format(Locale.Get("lineup.of"), team.Name.ToUpperInvariant());
            _board.Formation.text = team.Formation.Name;
            _score.text = string.Format(Locale.Get("tac.score"), team.Name, team.Stats.Goals, _engine.Teams[1].Stats.Goals, _engine.Teams[1].Name, (int)_engine.Minute);
            _rival.text = string.Format(Locale.Get("tac.rival_changes"), _engine.Teams[1].SubstitutionsUsed, _engine.Config.Rules.MaxSubstitutions, _engine.Teams[1].WindowsUsed, _engine.Config.Rules.MaxSubstitutionWindows);
            RefreshTokens(team);
            if (_sheet.Current == SquadSheet.Tab.Eleven)
            {
                RefreshBench(team);
                RefreshChanges(team);
                RulesConfig rules = _engine.Config.Rules;
                _sheet.Mode.text = _engine.InHalfTimeBreak
                    ? string.Format(Locale.Get("tac.left_half"), _engine.SubstitutionsLeft(0), rules.MaxSubstitutions)
                    : string.Format(Locale.Get("tac.left"), _engine.SubstitutionsLeft(0), rules.MaxSubstitutions, _engine.WindowsLeft(0), rules.MaxSubstitutionWindows);
                _sheet.SetPages(0, 1, 0);
            }

            MatchPlayer marked = _selected >= 0 ? team.Players[_selected].ManMark : null;
            _sheet.Refresh(Choices(), _sheet.Current == SquadSheet.Tab.SetPieces ? Takers() : null,
                marked != null ? marked.Number + " " + PlayerLabels.Surname(marked.Name) : Locale.Get("tac.manmark.none"), false);
            _board.ReservesHeader.gameObject.SetActive(_sheet.Current == SquadSheet.Tab.Eleven && _engine.PendingSubstitutions(0) > 0);
            string about = _message.Length > 0 ? _message : _selected >= 0 ? About(team.Players[_selected]) : _entering >= 0 ? AboutEntering(team.Bench[_entering]) : _changing >= 0 ? AboutChange(team.Players[_changing]) : Locale.Get("tac.help");
            _sheet.SetScope(about, _message.Length > 0 || _selected >= 0 || _entering >= 0 || _changing >= 0,
                _engine.PendingSubstitutions(0) > 0 ? Locale.Get(_changing >= 0 ? "tac.cancel_one" : "tac.cancel") : null);
        }

        // Número, nombre, puesto y energía del elegido, a quién marca y qué se puede hacer con él.
        private string About(MatchPlayer p) => string.Format(Locale.Get(p.ManMark != null ? "tac.about_mark" : "tac.about"), p.Number, p.Name, PlayerLabels.Code(p.Role),
            EnergyText.Percent(p.Stamina), p.ManMark == null ? string.Empty : PlayerLabels.Surname(p.ManMark.Name));

        private string AboutEntering(PlayerMatchView p) => string.Format(Locale.Get("tac.pickout"), p.Name, PlayerLabels.Code(p.Role),
            EnergyText.Percent(MatchPlayer.StartStamina(_engine.Config.Player, p.Fitness)));

        private string AboutChange(MatchPlayer leaves) => string.Format(Locale.Get("tac.about_change"), _engine.PendingIncoming(0, leaves.Index).Name, leaves.Name);

        private List<TakerRow> Takers() => _engine.TakerOrder(0, _sheet.Duty).ConvertAll(p =>
            new TakerRow { Id = p.PlayerId, Name = p.Name, Role = p.Role, Attributes = p.Attr });

        private void RefreshTokens(TeamState team)
        {
            int count = Mathf.Min(team.Players.Length, MaxRows);
            Vector2[] spots = _board.SlotPositions(team.Formation.Slots);
            Color ink = LineupBoard.ReadableOn(_kit);
            float sum = 0f;
            for (int i = 0; i < count; i++)
            {
                MatchPlayer p = team.Players[i];
                PlayerMatchView incoming = _engine.PendingIncoming(0, p.Index); // con un cambio pedido ya se ve al que entra, con el anillo de aviso
                int rating = Mathf.RoundToInt(RosterFactory.DisplayRating(incoming != null ? incoming.Attributes : p.Attr, p.Role));
                sum += rating;
                float energy = Mathf.Clamp01(incoming != null ? MatchPlayer.StartStamina(_engine.Config.Player, incoming.Fitness) : p.Stamina);
                Color? ring = i == _selected || i == _changing ? UiTheme.Accent : p.SentOff || p.Injured ? LineupBoard.UnavailableRing : incoming != null ? LineupBoard.OffPositionRing : _entering >= 0 ? UiTheme.PriorityLow : (Color?)null;
                _board.SetToken(i, spots[p.Spot], PlayerLabels.Code(p.Role), PlayerLabels.Surname(incoming != null ? incoming.Name : p.Name), rating, _kit, ink, ring, energy);
                _board.SetCard(i, p.SentOff ? CardBadges.Red : incoming == null && p.Yellows > 0 ? CardBadges.Yellow : (Color?)null);
            }

            _board.HideTokensFrom(count);
            _board.Rating.text = string.Format(Locale.Get("lineup.rating"), (sum / Mathf.Max(1, count)).ToString("0.0", NumberText.Format));
        }

        // Solo los que todavía pueden entrar: el que ya jugó no está, y el que está pedido pasa a la otra columna.
        private void RefreshBench(TeamState team)
        {
            _shownCount = 0;
            for (int i = 0; i < team.Bench.Length && _shownCount < MaxBench; i++)
            {
                if (!team.BenchUsed[i] && !_engine.IsPendingIn(0, i))
                {
                    _shown[_shownCount++] = i;
                }
            }

            bool changes = _engine.SubstitutionsLeft(0) > 0;
            for (int row = 0; row < MaxBench; row++)
            {
                _board.Bench[row].SetVisible(row < _shownCount);
                if (row < _shownCount)
                {
                    PlayerMatchView b = team.Bench[_shown[row]];
                    _board.SetBench(row, PlayerLabels.Code(b.Role), b.Name, Mathf.RoundToInt(RosterFactory.DisplayRating(b.Attributes, b.Role)).ToString(),
                        MatchPlayer.StartStamina(_engine.Config.Player, b.Fitness));
                    _board.Bench[row].Background.color = _shown[row] == _entering ? UiTheme.AccentDark : changes ? UiTheme.Available : UiTheme.Taken;
                }
            }
        }

        // La segunda columna: los cambios de esta ventana, que todavía se pueden corregir, en dos renglones, el que entra arriba y el que sale abajo.
        private void RefreshChanges(TeamState team)
        {
            int row = 0;
            for (int i = 0; i < team.Players.Length; i++)
            {
                PlayerMatchView incoming = _engine.PendingIncoming(0, team.Players[i].Index);
                if (incoming != null)
                {
                    row = Change(row, Locale.Get("tac.enters"), incoming.Name, team.Players[i].Name, i);
                }
            }

            for (; row < ChangeRows; row++)
            {
                _board.Reserves[row].SetVisible(false);
                _changeRow[row] = -1;
            }
        }

        private int Change(int row, string when, string enters, string leaves, int slot)
        {
            if (row + 1 >= ChangeRows)
            {
                return row;
            }

            _board.Reserves[row].SetVisible(true);
            _changeRow[row] = _changeRow[row + 1] = slot;
            _board.Reserves[row].Background.color = slot == _changing ? UiTheme.AccentDark : Pending;
            _board.SetReserve(row, when, enters, string.Empty);
            _board.Reserves[row + 1].SetVisible(true);
            _board.Reserves[row + 1].Background.color = slot == _changing ? UiTheme.AccentDark : UiTheme.Taken;
            _board.SetReserve(row + 1, Locale.Get("tac.leaves"), leaves, string.Empty);
            return row + 2;
        }
    }
}

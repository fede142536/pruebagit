using System.Collections.Generic;
using Football.Core.Career;
using Football.Core.Domain;
using Football.Core.MatchCore;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>Un jugador en la lista de pateadores.</summary>
    public struct TakerRow
    {
        /// <summary>Identificador.</summary>
        public int Id;
        /// <summary>Nombre.</summary>
        public string Name;
        /// <summary>Puesto.</summary>
        public Position Role;
        /// <summary>Atributos.</summary>
        public AttributeSet Attributes;
    }

    /// <summary>Qué hizo un toque en la <see cref="SquadSheet"/>.</summary>
    public enum SheetTouch
    {
        /// <summary>No era de la hoja: decide la pantalla.</summary>
        None,
        /// <summary>Cambió lo que se ve (solapa, página, pateador señalado): alcanza con dibujar de nuevo.</summary>
        Shown,
        /// <summary>Cambió el dibujo sin la pelota.</summary>
        Shape,
        /// <summary>Cambió el estilo, un rol o una instrucción.</summary>
        Idea,
        /// <summary>Cambió una jugada de pelota parada o la marca.</summary>
        Plays,
        /// <summary>Cambió el orden de los pateadores (<see cref="SquadSheet.TakerIds"/>).</summary>
        Takers,
        /// <summary>Los pateadores vuelven a ser automáticos.</summary>
        AutoTakers,
        /// <summary>Tocó la marca personal (solo en el partido).</summary>
        ManMark
    }

    /// <summary>
    /// La hoja del equipo: a la izquierda la cancha con las fichas y el dibujo, a la derecha cuatro solapas (once y banco, táctica, instrucciones y pelota
    /// parada) y abajo una franja que dice qué se está editando. Es la misma en el once inicial, en la alineación de hoy y en PLANTEL Y TÁCTICA durante el
    /// partido (D-301): antes el partido tenía otra cancha, otras fichas y otros botones para lo mismo. Solo dibuja y dice qué se tocó; cada pantalla pone los
    /// datos y guarda.
    /// </summary>
    public sealed class SquadSheet
    {
        /// <summary>Solapas de la derecha.</summary>
        public enum Tab
        {
            /// <summary>Suplentes y no convocados, o los cambios hechos durante el partido.</summary>
            Eleven,
            /// <summary>Dibujo sin la pelota, estilo y roles.</summary>
            Tactics,
            /// <summary>Instrucciones finas.</summary>
            Instructions,
            /// <summary>Jugadas y pateadores.</summary>
            SetPieces
        }

        /// <summary>Borde izquierdo y ancho del panel de la derecha.</summary>
        public const float PanelLeft = 1101f, PanelWidth = 738f;
        private const int Tabs = 4, Options = 6, TakerRows = 7;
        private const float TabStep = 187f, OptionTop = 785f, OptionStep = 99f;
        private const float ScopeY = 188f, ScopeTextWide = 690f, ScopeTextNarrow = 424f, PageY = 285f, PlayY = 414f;
        private const float BoardSize = 0.84f, BoardRowStep = 54f; // hasta los botones de página
        private static readonly Vector2 BoardScale = new Vector2(1f, 0.84f), BoardOffset = new Vector2(0f, 40f);
        private static readonly int[] Designated = { 5, 1, 1 }; // la tanda tiene cinco; en los tiros libres y los córners patea el primero que esté en la cancha
        private static readonly AttributeId[][] DutyAttributes =
        {
            new[] { AttributeId.Finishing, AttributeId.Composure }, new[] { AttributeId.Shooting, AttributeId.Crossing }, new[] { AttributeId.Crossing, AttributeId.Passing }
        };
        private static readonly float[] TakerWidths = { 54f, 324f, 80f, 90f, 90f, 100f };

        private readonly UiButton[] _tabs = new UiButton[Tabs], _option = new UiButton[Options], _duties = new UiButton[MatchEngine.TakerDuties];
        private readonly Text[] _optionName = new Text[Options], _optionHint = new Text[Options];
        private readonly Transform _optionPanel, _takerPanel;
        private readonly TextGrid _grid;
        private readonly Text _takerHint, _page, _scopeText;
        private readonly Image _scope;
        private readonly UiButton _prev, _next, _takerUp, _takerDown, _takerFirst, _play;
        private readonly List<TakerRow> _takers = new List<TakerRow>();
        private int _takerOffset, _takerSelected = -1;

        /// <summary>Cancha, fichas, dibujo, suplentes y segunda columna.</summary>
        public readonly LineupBoard Board;
        /// <summary>Renglón bajo los suplentes (alineación elegida o automática, cambios que quedan).</summary>
        public readonly Text Mode;
        /// <summary>Botón de la franja de abajo (volver al once inicial, anular los cambios pedidos).</summary>
        public readonly UiButton ScopeAction;

        /// <summary>Solapa abierta.</summary>
        public Tab Current { get; private set; }

        /// <summary>Pelota parada que se está viendo.</summary>
        public TakerDuty Duty { get; private set; }

        /// <summary>Pateadores en el orden que se ve.</summary>
        public List<int> TakerIds => _takers.ConvertAll(t => t.Id);

        /// <summary>Crea la hoja.</summary>
        /// <param name="p">Panel de la pantalla.</param>
        /// <param name="benchRows">Filas de suplentes.</param>
        /// <param name="secondRows">Filas de la segunda columna (no convocados o cambios).</param>
        /// <param name="secondHeader">Título de la segunda columna.</param>
        public SquadSheet(Transform p, int benchRows, int secondRows, string secondHeader)
        {
            Board = new LineupBoard(p, benchRows, secondRows, BoardScale, BoardOffset, BoardSize, true, BoardRowStep);
            Board.Hint.text = Locale.Get("lineup.hint_career");
            Board.Done.Label.text = Locale.Get("career.back");
            Board.BenchHeader.text = Locale.Get("lineup.bench").ToUpperInvariant();
            Board.ReservesHeader.text = secondHeader.ToUpperInvariant();
            _prev = UiKit.Button(p, "Anterior", new Vector2(1545f, PageY), new Vector2(110f, 56f), "<", 30, UiTheme.Button);
            _next = UiKit.Button(p, "Siguiente", new Vector2(1805f, PageY), new Vector2(110f, 56f), ">", 30, UiTheme.Button);
            _page = UiKit.Label(p, "Pagina", new Vector2(1675f, PageY), new Vector2(140f, 50f), string.Empty, 25, UiTheme.TextDim);
            Mode = UiKit.Label(p, "Modo", new Vector2(1265f, PageY), new Vector2(390f, 40f), string.Empty, 25, UiTheme.Amber);
            _scope = UiArt.Shape(UiKit.Panel(p, "Alcance", new Vector2(PanelLeft + PanelWidth * 0.5f, ScopeY), new Vector2(PanelWidth, 88f), UiTheme.Card), UiArt.Chamfer);
            _scopeText = UiKit.Label(p, "AlcanceTexto", Vector2.zero, new Vector2(ScopeTextWide, 80f), string.Empty, 24, UiTheme.Text, TextAnchor.MiddleLeft);
            ScopeAction = UiKit.Button(p, "AlcanceBoton", new Vector2(PanelLeft + PanelWidth - 150f, ScopeY), new Vector2(276f, 68f), string.Empty, 24, UiTheme.Button);
            for (int i = 0; i < Tabs; i++)
            {
                _tabs[i] = UiKit.Button(p, "Solapa" + i, new Vector2(PanelLeft + 89f + i * TabStep, 950f), new Vector2(178f, 54f), Locale.Get("lineup.tab" + i), 25, UiTheme.Button);
            }

            // Táctica e instrucciones comparten las mismas filas: nombre, para qué sirve y un botón que recorre las opciones.
            _optionPanel = CareerPage.CreateGroup(p, "Opciones");
            for (int i = 0; i < Options; i++)
            {
                float y = OptionTop - i * OptionStep;
                _optionName[i] = UiKit.Label(_optionPanel, "Nombre" + i, new Vector2(PanelLeft + 210f, y + 20f), new Vector2(420f, 44f), string.Empty, 28, UiTheme.Text, TextAnchor.MiddleLeft);
                _optionHint[i] = UiKit.Label(_optionPanel, "Ayuda" + i, new Vector2(PanelLeft + 210f, y - 24f), new Vector2(420f, 48f), string.Empty, 22, UiTheme.TextDim, TextAnchor.UpperLeft);
                _option[i] = UiKit.Button(_optionPanel, "Opcion" + i, new Vector2(PanelLeft + PanelWidth - 145f, y), new Vector2(290f, 68f), string.Empty, 26, UiTheme.Button);
            }

            _takerPanel = CareerPage.CreateGroup(p, "PelotaParada");
            for (int i = 0; i < _duties.Length; i++)
            {
                _duties[i] = UiKit.Button(_takerPanel, "Tarea" + i, new Vector2(PanelLeft + 121f + i * 248f, 820f), new Vector2(238f, 46f), Locale.Get("takers.duty" + i), 25, UiTheme.Button);
            }

            _grid = new TextGrid(_takerPanel, "Pateador", new Vector2(PanelLeft, 768f), 43f, CentresOf(PanelLeft, TakerWidths), TakerWidths, TakerRows + 1, 21);
            _play = UiKit.Button(_takerPanel, "Jugada", new Vector2(PanelLeft + PanelWidth * 0.5f, PlayY), new Vector2(PanelWidth, 52f), string.Empty, 25, UiTheme.Button);
            _takerHint = UiKit.Label(_takerPanel, "AyudaPateadores", new Vector2(PanelLeft + PanelWidth * 0.5f, 349f), new Vector2(PanelWidth, 72f), string.Empty, 22, UiTheme.TextDim, TextAnchor.MiddleLeft);
            _takerFirst = UiKit.Button(_takerPanel, "Primero", new Vector2(PanelLeft + 70f, PageY), new Vector2(140f, 56f), Locale.Get("takers.first"), 24, UiTheme.AccentDark);
            _takerUp = UiKit.Button(_takerPanel, "Subir", new Vector2(PanelLeft + 204f, PageY), new Vector2(112f, 56f), Locale.Get("penalties.up"), 24, UiTheme.AccentDark);
            _takerDown = UiKit.Button(_takerPanel, "Bajar", new Vector2(PanelLeft + 324f, PageY), new Vector2(112f, 56f), Locale.Get("penalties.down"), 24, UiTheme.AccentDark);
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

        /// <summary>Abre una solapa.</summary>
        /// <param name="tab">Solapa.</param>
        public void ShowTab(Tab tab)
        {
            Current = tab;
            ForgetTaker();
        }

        private void ForgetTaker()
        {
            _takerSelected = -1;
            _takerOffset = 0;
        }

        /// <summary>
        /// Muestra lo de la solapa abierta. En ONCE Y BANCO las filas las escribe la pantalla; en las demás se ocultan.
        /// </summary>
        /// <param name="choices">Lo elegido.</param>
        /// <param name="takers">Pateadores de <see cref="Duty"/> en orden (solo hacen falta en PELOTA PARADA).</param>
        /// <param name="manMark">Marca personal del jugador señalado, o null si acá no se elige.</param>
        /// <param name="canAuto">En ONCE Y BANCO hay un botón «automática».</param>
        public void Refresh(TacticChoices choices, IReadOnlyList<TakerRow> takers, string manMark, bool canAuto)
        {
            for (int i = 0; i < _tabs.Length; i++)
            {
                _tabs[i].Background.color = i == (int)Current ? UiTheme.Selected : UiTheme.Button;
            }

            bool eleven = Current == Tab.Eleven;
            Board.BenchHeader.gameObject.SetActive(eleven);
            Board.ReservesHeader.gameObject.SetActive(eleven);
            Mode.gameObject.SetActive(eleven);
            _optionPanel.gameObject.SetActive(Current == Tab.Tactics || Current == Tab.Instructions);
            _takerPanel.gameObject.SetActive(Current == Tab.SetPieces);
            Board.Auto.SetVisible((eleven && canAuto) || Current == Tab.SetPieces);
            if (!eleven)
            {
                foreach (UiButton row in Board.Bench) { row.SetVisible(false); }
                foreach (UiButton row in Board.Reserves) { row.SetVisible(false); }
                SetPages(0, 1, 0);
            }

            switch (Current)
            {
                case Tab.Tactics: RefreshTactics(choices, manMark); break;
                case Tab.Instructions: RefreshInstructions(choices); break;
                case Tab.SetPieces: RefreshTakers(choices, takers); break;
            }
        }

        private void RefreshTactics(TacticChoices t, string manMark)
        {
            for (int i = 0; i < Options; i++)
            {
                bool shared = i < TacticChoices.TacticRows, used = shared || (manMark != null && i == TacticChoices.TacticRows);
                ShowOption(i, used);
                if (shared)
                {
                    string name = t.TacticRow(i, out string hint, out string value);
                    SetOption(i, name, hint, value, false);
                }
                else if (used)
                {
                    SetOption(i, Locale.Get("tac.manmark"), Locale.Get("tac.manmark.hint"), manMark, false);
                }
            }
        }

        private void RefreshInstructions(TacticChoices t)
        {
            for (int i = 0; i < Options; i++)
            {
                ShowOption(i, i < TacticChoices.InstructionRows);
                string name = t.InstructionRow(i, out string hint, out string value, out bool on);
                SetOption(i, name, hint, value, on);
            }
        }

        private void ShowOption(int i, bool used)
        {
            _option[i].SetVisible(used);
            _optionName[i].gameObject.SetActive(used);
            _optionHint[i].gameObject.SetActive(used);
        }

        private void SetOption(int i, string name, string hint, string value, bool active)
        {
            _optionName[i].text = name;
            _optionHint[i].text = hint;
            _option[i].Label.text = value;
            _option[i].Background.color = active ? UiTheme.Selected : UiTheme.Button;
        }

        private void RefreshTakers(TacticChoices t, IReadOnlyList<TakerRow> takers)
        {
            _takers.Clear();
            _takers.AddRange(takers);
            for (int i = 0; i < _duties.Length; i++)
            {
                _duties[i].Background.color = i == (int)Duty ? UiTheme.Selected : UiTheme.Button;
            }

            string play = t.PlayOf(Duty);
            _play.SetVisible(play.Length > 0);
            _play.Label.text = string.Format(Locale.Get("takers.play"), play);
            _takerHint.text = Locale.Get("takers.hint" + (int)Duty);
            AttributeId[] shown = DutyAttributes[(int)Duty];
            _takerSelected = _takerSelected >= _takers.Count ? -1 : _takerSelected;
            _grid.Clear();
            _grid.SetRow(0, "#", Locale.Get("career.col.name"), Locale.Get("career.col.pos"), Locale.Get("takers.col." + shown[0]), Locale.Get("takers.col." + shown[1]), Locale.Get("penalties.col.quality"));
            for (int k = 0; k < TakerRows && _takerOffset + k < _takers.Count; k++)
            {
                int index = _takerOffset + k;
                TakerRow row = _takers[index];
                _grid.SetRow(k + 1, CareerText.Num(index + 1), CareerText.Fit(row.Name, 22), PlayerLabels.Code(row.Role),
                    CareerText.Num(row.Attributes[shown[0]]), CareerText.Num(row.Attributes[shown[1]]), CareerText.Num(Mathf.RoundToInt(CareerSession.TakerQuality(row.Attributes, Duty) * 100f)));
                _grid.SetColor(k + 1, 0, index < Designated[(int)Duty] ? StatusColors.Good : UiTheme.TextDim);
                _grid.Highlight(k + 1, index == _takerSelected);
            }

            SetPages(_takerOffset, TakerRows, _takers.Count);
            _takerFirst.SetVisible(_takerSelected > 0);
            _takerUp.SetVisible(_takerSelected > 0);
            _takerDown.SetVisible(_takerSelected >= 0 && _takerSelected < _takers.Count - 1);
        }

        /// <summary>Muestra en qué página se está.</summary>
        /// <param name="offset">Primera fila.</param>
        /// <param name="rows">Filas por página.</param>
        /// <param name="count">Cuántas hay en total.</param>
        public void SetPages(int offset, int rows, int count)
        {
            int pages = Mathf.Max(1, (count + rows - 1) / rows);
            _page.text = count <= rows ? string.Empty : string.Format(Locale.Get("career.page"), offset / rows + 1, pages);
            _prev.SetVisible(pages > 1);
            _next.SetVisible(pages > 1);
        }

        /// <summary>Página pedida con las flechas: −1 la anterior, +1 la siguiente, 0 ninguna.</summary>
        /// <param name="p">Punto en el área de diseño.</param>
        public int PageAt(Vector2 p) => _prev.Contains(p) ? -1 : _next.Contains(p) ? 1 : 0;

        /// <summary>Escribe la franja de abajo.</summary>
        /// <param name="text">Qué se está editando, o el aviso del momento.</param>
        /// <param name="strong">Resaltada.</param>
        /// <param name="action">Texto del botón de la franja, o null si no hay.</param>
        public void SetScope(string text, bool strong, string action)
        {
            ScopeAction.SetVisible(action != null);
            ScopeAction.Label.text = action ?? string.Empty;
            _scope.color = strong ? UiTheme.Selected : UiTheme.Card;
            _scopeText.color = strong ? UiTheme.Gold : UiTheme.Body;
            _scopeText.text = text;
            float width = action != null ? ScopeTextNarrow : ScopeTextWide;
            _scopeText.rectTransform.sizeDelta = new Vector2(width, 80f);
            _scopeText.rectTransform.anchoredPosition = new Vector2(PanelLeft + 24f + width * 0.5f, ScopeY);
        }

        /// <summary>Señala en la lista de pateadores a un jugador tocado en la cancha.</summary>
        /// <param name="id">Jugador.</param>
        public void PointAtTaker(int id)
        {
            _takerSelected = _takers.FindIndex(t => t.Id == id);
            _takerOffset = Mathf.Max(0, _takerSelected) / TakerRows * TakerRows;
        }

        /// <summary>Procesa un toque en las solapas o en lo que muestran. Lo de la cancha y el banco lo resuelve la pantalla.</summary>
        /// <param name="p">Punto en el área de diseño.</param>
        /// <param name="t">Lo elegido: se cambia acá.</param>
        public SheetTouch Tap(Vector2 p, TacticChoices t)
        {
            for (int i = 0; i < _tabs.Length; i++)
            {
                if (_tabs[i].Contains(p))
                {
                    ShowTab((Tab)i);
                    return SheetTouch.Shown;
                }
            }

            switch (Current)
            {
                case Tab.Tactics:
                case Tab.Instructions: return TapOption(p, t);
                case Tab.SetPieces: return TapTakers(p, t);
                default: return SheetTouch.None;
            }
        }

        private SheetTouch TapOption(Vector2 p, TacticChoices t)
        {
            int row = System.Array.FindIndex(_option, o => o.Contains(p));
            if (row < 0)
            {
                return SheetTouch.None;
            }

            if (Current == Tab.Instructions)
            {
                t.NextInstruction(row);
                return row == TacticChoices.InstructionRows - 1 ? SheetTouch.Plays : SheetTouch.Idea;
            }

            if (row >= TacticChoices.TacticRows)
            {
                return SheetTouch.ManMark;
            }

            t.NextTactic(row);
            return row == 0 ? SheetTouch.Shape : SheetTouch.Idea;
        }

        private SheetTouch TapTakers(Vector2 p, TacticChoices t)
        {
            if (Board.Auto.Contains(p))
            {
                _takerSelected = -1;
                return SheetTouch.AutoTakers;
            }

            int page = PageAt(p);
            if (page != 0)
            {
                int to = _takerOffset + page * TakerRows;
                _takerOffset = to < 0 || to >= _takers.Count ? _takerOffset : to;
                _takerSelected = -1;
                return SheetTouch.Shown;
            }

            for (int i = 0; i < _duties.Length; i++)
            {
                if (_duties[i].Contains(p))
                {
                    Duty = (TakerDuty)i;
                    ForgetTaker();
                    return SheetTouch.Shown;
                }
            }

            if (_play.Contains(p))
            {
                t.NextPlay(Duty);
                return SheetTouch.Plays;
            }

            int move = _takerFirst.Contains(p) ? -_takerSelected : _takerUp.Contains(p) ? -1 : _takerDown.Contains(p) ? 1 : 0;
            if (move != 0)
            {
                TakerRow moved = _takers[_takerSelected];
                _takers.RemoveAt(_takerSelected);
                _takerSelected += move;
                _takers.Insert(_takerSelected, moved);
                _takerOffset = _takerSelected / TakerRows * TakerRows; // la lista sigue al jugador si cambia de página
                return SheetTouch.Takers;
            }

            int row = _grid.RowAt(p) - 1;
            if (row < 0 || _takerOffset + row >= _takers.Count)
            {
                return SheetTouch.None;
            }

            _takerSelected = _takerOffset + row;
            return SheetTouch.Shown;
        }
    }
}

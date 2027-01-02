using Football.Core.Common;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>Formato de números y textos de las pantallas de carrera (montos, porcentajes y textos con argumentos).</summary>
    public static class CareerText
    {
        /// <summary>Recorta un nombre largo con «…» para que entre en su columna; el nombre completo siempre que entre.</summary>
        /// <param name="name">Texto.</param>
        /// <param name="max">Máximo de letras.</param>
        public static string Fit(string name, int max) => name.Length <= max ? name : name.Substring(0, max - 1) + "…";

        /// <summary>Fecha completa («01/07/2027»).</summary>
        public static string Date(System.DateTime day) => day.ToString("dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>Fecha sin el año («01/07»).</summary>
        public static string ShortDate(System.DateTime day) => day.ToString("dd/MM", System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>Libro de pases, en dos líneas: hasta cuándo está abierto o cuándo abre.</summary>
        /// <param name="session">Partida.</param>
        public static string TransferWindow(Football.Core.Career.CareerSession session) => session.TransferWindowOpen
            ? Format("career.window_open", ShortDate(session.TransferWindowEnd)) : Format("career.window_closed", ShortDate(session.NextTransferDate));

        /// <summary>Cómo va el ojeo de un jugador, en una línea: cuándo llega el informe o cuánto se lo conoce.</summary>
        /// <param name="session">Partida.</param>
        /// <param name="playerId">Jugador.</param>
        public static string Scouting(Football.Core.Career.CareerSession session, int playerId)
        {
            (int days, float knowledge) = session.ScoutingOf(playerId);
            return days >= 0 ? Format("scouting.on_the_way", days) : knowledge > 0f ? Format("scouting.known", Percent(knowledge)) : Locale.Get("scouting.none");
        }

        /// <summary>Resultado de un trato (con la fecha en que se hace si quedó acordado).</summary>
        /// <param name="session">Partida.</param>
        /// <param name="outcome">Resultado.</param>
        public static string Outcome(Football.Core.Career.CareerSession session, Football.Core.Career.DealOutcome outcome) =>
            Format("transfers.outcome." + outcome.ToString().ToLowerInvariant(), Date(session.NextTransferDate));

        private const long Million = 1_000_000;
        private const long Thousand = 1_000;

        private static string _currency = Football.Core.Career.CareerMoney.Dollars;
        private static long _pesosPerDollar = new Football.Core.Career.CareerConfig().PesosPerDollar;

        /// <summary>Moneda con la que se muestra el dinero (la de la carrera abierta).</summary>
        /// <param name="currency">«USD» o «ARS».</param>
        /// <param name="pesosPerDollar">Pesos que vale un dólar.</param>
        public static void UseCurrency(string currency, long pesosPerDollar)
        {
            _currency = currency;
            _pesosPerDollar = pesosPerDollar < 1L ? 1L : pesosPerDollar;
        }

        /// <summary>Monto corto en la moneda de la carrera («US$1,2 M», «US$250 K» o «$25 M»).</summary>
        public static string Money(long amount) => Football.Core.Career.CareerMoney.Compact(amount, _currency, _pesosPerDollar);

        /// <summary>Monto con signo en la moneda de la carrera («+US$3 M» o «-US$1 M»).</summary>
        public static string SignedMoney(long amount) => (amount >= 0 ? "+" : "-") + Money(System.Math.Abs(amount));

        /// <summary>Precio exacto (entradas) en la moneda de la carrera.</summary>
        public static string Price(long amount) => Football.Core.Career.CareerMoney.Price(amount, _currency, _pesosPerDollar);

        /// <summary>Cantidad entera con separador de miles.</summary>
        public static string Count(int value) => value.ToString("N0", NumberText.Format);

        /// <summary>Entero con separador de miles y su signo.</summary>
        /// <param name="value">Valor.</param>
        public static string Signed(int value) => (value >= 0 ? "+" : "-") + Count(Mathf.Abs(value));

        /// <summary>Entero sin separadores.</summary>
        public static string Num(int value) => value.ToString(CultureInfo.InvariantCulture);

        /// <summary>Proporción (0–1) como porcentaje entero.</summary>
        public static string Percent(float share) => Mathf.RoundToInt(share * 100f).ToString(CultureInfo.InvariantCulture) + "%";

        /// <summary>Texto de la tabla de idioma con argumentos.</summary>
        public static string Format(string key, params object[] args) => string.Format(NumberText.Format, Locale.Get(key), args);

        /// <summary>Nombre de una ronda de la copa según cuántos cruces tiene (1 = final, 2 = semifinales, 4 = cuartos…).</summary>
        /// <param name="ties">Cruces de la ronda.</param>
        /// <param name="round">Número de ronda (desde 1).</param>
        public static string CupStage(int ties, int round)
        {
            if (ties == 1)
            {
                return Locale.Get("cup.stage.final");
            }

            switch (ties)
            {
                case 2: return Locale.Get("cup.stage.semis");
                case 4: return Locale.Get("cup.stage.quarters");
                case 8: return Locale.Get("cup.stage.r16");
                case 16: return Locale.Get("cup.stage.r32");
                case 32: return Locale.Get("cup.stage.r64");
                default: return Format("cup.stage.round", round);
            }
        }

        /// <summary>Cambio de media con signo («+2», «-1»); vacío si no cambió.</summary>
        /// <param name="change">Puntos que subió o bajó.</param>
        public static string Delta(int change) => change == 0 ? string.Empty : (change > 0 ? "+" : string.Empty) + change.ToString(CultureInfo.InvariantCulture);

        /// <summary>Resultado de un partido («2 - 1», con los penales si los hubo); «—» si no se jugó.</summary>
        public static string Score(Football.Core.Domain.Fixture f)
        {
            if (!f.IsPlayed)
            {
                return Locale.Get("calendar.pending");
            }

            string score = f.HomeGoals + " - " + f.AwayGoals;
            return f.HomePenalties.HasValue && f.AwayPenalties.HasValue ? score + " (" + f.HomePenalties + "-" + f.AwayPenalties + ")" : score;
        }

        /// <summary>Nombre de la copa y fase del partido, también antes del día de juego.</summary>
        public static string ContinentalRound(Football.Core.Career.CareerSession session, Football.Core.Domain.Fixture f, bool compact = false)
        {
            string[] parts = session.ContinentalTitle(f).Split('|');
            if (parts.Length < 3)
            {
                return string.Empty;
            }

            string leg = parts[1] == "group" ? parts[2] : Locale.Get(parts[2] == "1" ? "cont.leg.1" : "cont.leg.2");
            if (compact)
            {
                string cup = parts[0].StartsWith("Copa ") ? parts[0].Substring(5) : parts[0];
                string label = parts[1] == "final" ? Locale.Get("cont.stage.final") : Format("calendar.cont." + parts[1], leg);
                return cup + " · " + label;
            }

            return parts[0] + "  ·  " + (parts[1] == "final" ? Locale.Get("cont.stage.final") : CareerText.Format("cont.stage." + parts[1], leg));
        }

        /// <summary>Qué partido de pretemporada es: «Amistoso» o «Copa Mar del Plata · semifinal».</summary>
        /// <param name="session">Partida.</param>
        /// <param name="f">Partido de pretemporada.</param>
        public static string PreSeasonRound(Football.Core.Career.CareerSession session, Football.Core.Domain.Fixture f)
        {
            Football.Core.Career.PreSeasonMatch match = session.PreSeasonMatchOf(f);
            Football.Core.Career.PreSeasonCup cup = session.PreSeasonCupOf(match);
            if (cup == null)
            {
                return Locale.Get("pre.friendly");
            }

            string round = cup.Format == Football.Core.Career.PreSeasonFormat.Triangular ? Format("pre.round.day", match.Round)
                : Locale.Get(match.Final ? "pre.round.final" : match.Round == 1 ? "pre.round.semi" : "pre.round.third");
            return Locale.Get(cup.NameKey) + "  ·  " + round;
        }

        /// <summary>Miles como texto corto («57,2k»).</summary>
        public static string Thousands(int value) => (value / (float)Thousand).ToString("0.#", NumberText.Format) + "k";
    }

    /// <summary>Colores de estado compartidos (verde, amarillo, rojo).</summary>
    public static class StatusColors
    {
        /// <summary>Bien.</summary>
        public static readonly Color Good = UiTheme.Accent;
        /// <summary>Atención.</summary>
        public static readonly Color Fair = UiTheme.Amber;
        /// <summary>Mal.</summary>
        public static readonly Color Bad = UiTheme.Danger;

        private const float GoodFrom = 0.66f;
        private const float FairFrom = 0.33f;

        /// <summary>Color según una proporción (0–1): rojo, amarillo o verde.</summary>
        public static Color For(float share) => share >= GoodFrom ? Good : share >= FairFrom ? Fair : Bad;
    }

    /// <summary>Barra de progreso horizontal (fondo y relleno) que se llena de izquierda a derecha.</summary>
    public sealed class UiBar
    {
        private static readonly Color Track = new Color(0.118f, 0.173f, 0.290f); // azul apagado: se distingue del panel sin competir con el relleno
        private readonly Image _track, _fill;
        private readonly Vector2 _center, _size;

        /// <summary>Crea la barra vacía.</summary>
        /// <param name="parent">Padre.</param>
        /// <param name="name">Nombre del objeto.</param>
        /// <param name="center">Centro.</param>
        /// <param name="size">Tamaño total.</param>
        public UiBar(Transform parent, string name, Vector2 center, Vector2 size)
        {
            _center = center;
            _size = size;
            _track = UiKit.Panel(parent, name, center, size, Track);
            _fill = UiKit.Panel(parent, name + "Relleno", center, size, UiTheme.Accent);
            Set(0f, UiTheme.Accent);
        }

        /// <summary>Llena la barra.</summary>
        /// <param name="share">Proporción (0–1).</param>
        /// <param name="color">Color del relleno.</param>
        public void Set(float share, Color color)
        {
            float w = _size.x * Mathf.Clamp01(share);
            RectTransform rect = _fill.rectTransform;
            rect.sizeDelta = new Vector2(w, _size.y);
            rect.anchoredPosition = new Vector2(_center.x - _size.x * 0.5f + w * 0.5f, _center.y);
            _fill.color = color;
        }

        /// <summary>Muestra u oculta la barra.</summary>
        public void SetVisible(bool visible)
        {
            _track.gameObject.SetActive(visible);
            _fill.gameObject.SetActive(visible);
        }
    }

    /// <summary>Gráfico de anillo: porciones radiales sobre un círculo, con un agujero del color del panel.</summary>
    public sealed class DonutChart
    {
        private const float HoleShare = 0.58f;
        private readonly Image[] _slices;

        /// <summary>Crea el anillo con un número fijo de porciones.</summary>
        /// <param name="parent">Padre.</param>
        /// <param name="center">Centro.</param>
        /// <param name="diameter">Diámetro.</param>
        /// <param name="slices">Cantidad de porciones.</param>
        /// <param name="hole">Color del agujero (el del panel de fondo).</param>
        public DonutChart(Transform parent, Vector2 center, float diameter, int slices, Color hole)
        {
            _slices = new Image[slices];
            UiKit.Panel(parent, "AnilloFondo", center, new Vector2(diameter, diameter), new Color(1f, 1f, 1f, 0.08f), true);
            for (int i = 0; i < slices; i++)
            {
                Image slice = UiKit.Panel(parent, "Porcion" + i, center, new Vector2(diameter, diameter), Color.white, true);
                slice.type = Image.Type.Filled;
                slice.fillMethod = Image.FillMethod.Radial360;
                slice.fillOrigin = (int)Image.Origin360.Top;
                slice.fillClockwise = true;
                slice.fillAmount = 0f;
                _slices[i] = slice;
            }

            UiKit.Panel(parent, "AnilloAgujero", center, new Vector2(diameter * HoleShare, diameter * HoleShare), hole, true);
        }

        /// <summary>Reparte el anillo según los valores (los negativos o cero no ocupan lugar).</summary>
        /// <param name="values">Valor de cada porción.</param>
        /// <param name="colors">Color de cada porción.</param>
        public void Set(long[] values, Color[] colors)
        {
            double total = 0;
            for (int i = 0; i < _slices.Length && i < values.Length; i++)
            {
                total += System.Math.Max(0L, values[i]);
            }

            float start = 0f;
            for (int i = 0; i < _slices.Length; i++)
            {
                float share = total > 0 && i < values.Length ? (float)(System.Math.Max(0L, values[i]) / total) : 0f;
                Image slice = _slices[i];
                slice.color = colors[i % colors.Length];
                slice.fillAmount = share;
                slice.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -start * 360f);
                start += share;
            }
        }
    }

    /// <summary>Tabla de textos en filas y columnas (se crea una vez; después solo cambian los textos).</summary>
    public sealed class TextGrid
    {
        private const float ReadableShare = 0.52f;          // letra de las tablas según el alto de la fila: en el teléfono, más chica no se lee
        private const float ColumnGap = 10f;               // aire entre columnas: sin él, dos títulos largos se leen como uno
        private const int LargestBody = UiArt.TitleFrom - 1; // desde ahí la letra es la de los títulos, más angosta
        private readonly Text[,] _cells;
        private readonly Image[] _marks, _lines;
        private readonly float _top, _rowHeight, _left, _right;
        private readonly float[] _centres, _widths;
        private readonly int[] _visibleRows;
        private readonly Dictionary<int, List<(RectTransform Rect, float Offset)>> _accessories = new Dictionary<int, List<(RectTransform, float)>>();
        private readonly bool[] _populated;
        private readonly Transform _parent;
        private int _sortColumn = -1;
        private bool _descending, _dirty;
        /// <summary>Cuando la página conoce la colección completa, aplica el orden antes de paginar.</summary>
        public Action<int, bool> SortAll;
        private static readonly List<TextGrid> Tables = new List<TextGrid>();

        /// <summary>Crea la tabla vacía.</summary>
        /// <param name="parent">Padre.</param>
        /// <param name="name">Nombre de los objetos.</param>
        /// <param name="topLeft">Esquina de arriba a la izquierda (centro de la primera fila en Y).</param>
        /// <param name="rowHeight">Alto de cada fila.</param>
        /// <param name="columnCentres">Centro de cada columna.</param>
        /// <param name="widths">Ancho de cada columna.</param>
        /// <param name="rows">Filas (la primera es el encabezado).</param>
        /// <param name="fontSize">Tamaño de letra mínimo: si la fila da para más, se usa el que permite su alto (cada celda se achica sola si no entra).</param>
        public TextGrid(Transform parent, string name, Vector2 topLeft, float rowHeight, float[] columnCentres, float[] widths, int rows, int fontSize)
        {
            fontSize = Mathf.Max(fontSize, Mathf.Min(LargestBody, Mathf.RoundToInt(rowHeight * ReadableShare)));
            _parent = parent;
            _visibleRows = Enumerable.Range(0, rows).ToArray();
            _populated = new bool[rows];
            Tables.Add(this);
            _centres = columnCentres;
            _widths = widths;
            _cells = new Text[rows, columnCentres.Length];
            _marks = new Image[rows];
            _lines = new Image[rows];
            _top = topLeft.y;
            _rowHeight = rowHeight;
            _left = topLeft.x;
            _right = columnCentres[columnCentres.Length - 1] + widths[widths.Length - 1] * 0.5f;
            for (int r = 0; r < rows; r++)
            {
                float y = RowY(r);
                _lines[r] = UiKit.Panel(parent, name + "Linea" + r, new Vector2((_left + _right) * 0.5f, y + rowHeight * 0.5f), new Vector2(_right - _left, 1.5f),
                    new Color(UiTheme.Line.r, UiTheme.Line.g, UiTheme.Line.b, 0.6f)); // separador fino entre filas (tabla del diseño)
                _lines[r].gameObject.SetActive(false); // aparece al escribir la fila: una tabla vacía no deja rayas sueltas
                _marks[r] = UiKit.Panel(parent, name + "Fila" + r, new Vector2((_left + _right) * 0.5f, y), new Vector2(_right - _left, rowHeight - 4f),
                    new Color(UiTheme.Accent.r, UiTheme.Accent.g, UiTheme.Accent.b, 0.18f));
                _marks[r].gameObject.SetActive(false);
                for (int c = 0; c < columnCentres.Length; c++)
                {
                    _cells[r, c] = UiKit.Label(parent, name + r + "_" + c, new Vector2(columnCentres[c], y), new Vector2(widths[c] - ColumnGap, rowHeight),
                        string.Empty, fontSize, r == 0 ? UiTheme.AccentText : UiTheme.Text,
                        c == 1 || c == 0 && widths[c] > 200f ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter);
                    if (r == 0)
                    {
                        _cells[r, c].font = UiArt.Button; // los títulos, con la angosta: en columnas de 70 «Energía» quedaba ilegible
                    }
                }
            }
        }

        /// <summary>Columna tocada, o -1.</summary>
        /// <param name="p">Punto.</param>
        public int ColumnAt(Vector2 p)
        {
            for (int c = 0; c < _centres.Length; c++)
            {
                if (Mathf.Abs(p.x - _centres[c]) <= _widths[c] * 0.5f + 2f)
                {
                    return c;
                }
            }

            return -1;
        }

        /// <summary>Altura del centro de una fila.</summary>
        public float RowY(int row) => _top - row * _rowHeight;

        /// <summary>Borra todos los textos y marcas.</summary>
        public void Clear()
        {
            _dirty = true;
            Array.Clear(_populated, 0, _populated.Length);
            for (int r = 0; r < _cells.GetLength(0); r++)
            {
                _marks[r].gameObject.SetActive(false);
                _lines[r].gameObject.SetActive(false);
                for (int c = 0; c < _cells.GetLength(1); c++)
                {
                    _cells[r, c].text = string.Empty;
                    _cells[r, c].color = r == 0 ? UiTheme.AccentText : UiTheme.Text;
                }
            }
        }

        /// <summary>Cambia el texto de una sola celda.</summary>
        /// <param name="row">Fila (0 = encabezado).</param>
        /// <param name="column">Columna.</param>
        /// <param name="text">Texto.</param>
        public void SetCell(int row, int column, string text)
        {
            _dirty = true;
            _populated[row] |= !string.IsNullOrWhiteSpace(text);
            _cells[row, column].text = text;
        }

        /// <summary>Escribe una fila.</summary>
        public void SetRow(int row, params string[] values)
        {
            _dirty = _populated[row] = true;
            _lines[row].gameObject.SetActive(true);
            for (int c = 0; c < values.Length && c < _cells.GetLength(1); c++)
            {
                _cells[row, c].text = values[c];
            }
        }

        /// <summary>Cambia el color de una celda.</summary>
        public void SetColor(int row, int column, Color color) => _cells[row, column].color = color;

        /// <summary>Marca o desmarca una fila.</summary>
        public void Highlight(int row, bool on) => _marks[row].gameObject.SetActive(on);

        /// <summary>Alinea decoraciones de la fila, por ejemplo escudos, al cambiar el orden.</summary>
        public void Attach(int row, RectTransform rect)
        {
            if (!_accessories.TryGetValue(row, out var items))
            {
                items = new List<(RectTransform, float)>();
                _accessories.Add(row, items);
            }
            items.Add((rect, rect.anchoredPosition.y - RowY(row)));
        }

        /// <summary>Vuelve al orden que define la página.</summary>
        public void ResetSort()
        {
            _sortColumn = -1;
            _dirty = true;
        }

        /// <summary>Aplica el orden después de refrescar el contenido y antes del siguiente toque.</summary>
        public static void RefreshVisible(Transform owner)
        {
            Tables.RemoveAll(t => t._parent == null);
            foreach (TextGrid grid in Tables)
                if (grid._dirty && grid._parent.gameObject.activeInHierarchy && Under(grid._parent, owner)) grid.SortRows();
        }

        /// <summary>Invierte el orden al repetir un toque en el encabezado.</summary>
        public static bool TapVisibleHeader(Transform owner, Vector2 point, Func<Transform, Vector2, Vector2> local, TextGrid except)
        {
            for (int i = Tables.Count - 1; i >= 0; i--)
            {
                TextGrid grid = Tables[i];
                if (grid == except || grid._parent == null || !grid._parent.gameObject.activeInHierarchy || !Under(grid._parent, owner)) continue;
                Vector2 p = local(grid._parent, point);
                int col = grid.ColumnAt(p);
                if (col < 0 || grid.RowAt(p) != 0 || grid._populated.Length < 2 || !grid._populated[1] || string.IsNullOrWhiteSpace(grid._cells[0, col].text)) continue;
                grid._descending = grid._sortColumn != col || !grid._descending;
                grid._sortColumn = col;
                grid.SortAll?.Invoke(col, grid._descending);
                grid.SortRows();
                return true;
            }

            return false;
        }

        internal static bool Under(Transform node, Transform parent)
        {
            for (Transform t = node; t != null; t = t.parent)
                if (t == parent) return true;
            return false;
        }

        private void SortRows()
        {
            _dirty = false;
            var rows = Enumerable.Range(1, _visibleRows.Length - 1);
            if (_sortColumn >= 0 && SortAll == null)
            {
                var keys = rows.Select(row => (Row: row, Key: SortKey(_cells[row, _sortColumn].text))).ToArray();
                rows = keys.OrderBy(x => !_populated[x.Row] || string.IsNullOrWhiteSpace(x.Key.Text))
                    .ThenBy(x => x.Key, Comparer<(string Text, double? Number)>.Create((a, b) =>
                    {
                        int cmp = a.Number.HasValue && b.Number.HasValue ? a.Number.Value.CompareTo(b.Number.Value)
                            : a.Number.HasValue != b.Number.HasValue ? (a.Number.HasValue ? -1 : 1)
                            : StringComparer.CurrentCultureIgnoreCase.Compare(a.Text, b.Text);
                        return _descending ? -cmp : cmp;
                    })).Select(x => x.Row);
            }

            int position = 1;
            foreach (int row in rows)
            {
                _visibleRows[position] = row;
                float y = RowY(position++);
                Move(_marks[row].rectTransform, y);
                Move(_lines[row].rectTransform, y + _rowHeight * 0.5f);
                for (int c = 0; c < _centres.Length; c++) Move(_cells[row, c].rectTransform, y);
                if (_accessories.TryGetValue(row, out var items))
                    foreach (var item in items) Move(item.Rect, y + item.Offset);
            }

            for (int c = 0; c < _centres.Length; c++)
            {
                Text header = _cells[0, c];
                if (_sortColumn < 0) continue;
                string title = header.text.TrimEnd(' ', '▲', '▼');
                header.text = c == _sortColumn && title.Length > 0 ? title + (_descending ? " ▼" : " ▲") : title;
            }
        }

        private static void Move(RectTransform rect, float y) =>
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, y);

        private static readonly Regex Tags = new Regex("<[^>]+>");
        private static readonly Regex Number = new Regex(@"^\s*(?:US\$|\$|€)?\s*([+−-]?\d[\d.,]*)\s*([KMB%]?)", RegexOptions.IgnoreCase);

        private static (string Text, double? Number) SortKey(string value)
        {
            string text = Tags.Replace(value ?? "", "").Trim();
            if (DateTime.TryParseExact(text, new[] { "dd/MM/yyyy", "dd/MM" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime date))
                return (text, date.Ticks);
            Match match = Number.Match(text);
            if (match.Success && double.TryParse(match.Groups[1].Value.Replace('−', '-'), NumberStyles.Number, NumberText.Format, out double n))
            {
                switch (match.Groups[2].Value.ToUpperInvariant())
                {
                    case "K": n *= 1e3; break;
                    case "M": n *= 1e6; break;
                    case "B": n *= 1e9; break;
                }
                return (text, n);
            }
            return (text, null);
        }

        /// <summary>Fila tocada, o -1.</summary>
        public int RowAt(Vector2 p)
        {
            if (p.x < _left || p.x > _right)
            {
                return -1;
            }

            int row = Mathf.RoundToInt((_top - p.y) / _rowHeight);
            return row >= 0 && row < _cells.GetLength(0) && Mathf.Abs(RowY(row) - p.y) <= _rowHeight * 0.5f ? _visibleRows[row] : -1;
        }
    }
}

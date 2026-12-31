using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Tabla de posiciones entera a la vista: los clubes se reparten en dos mitades, una al lado de la otra, y el alto de las filas (y con él la letra) sale de cuántos son.
    /// Cada fila lleva puesto, escudo, club y números, y una franja a la izquierda con el color de su zona. Se arma una vez por cantidad de filas; después solo cambian los textos.
    /// </summary>
    public sealed class StandingsBoard
    {
        /// <summary>Hasta esta cantidad de clubes la tabla va en una sola mitad, centrada.</summary>
        public const int SingleBlock = 10;
        /// <summary>Letras de un nombre de club que entran en su columna.</summary>
        public const int NameLength = 23;

        private const float Top = 902f, Bottom = 76f, MaxRowHeight = 75f;
        private const float LeftX = 50f, RightX = 970f, CentreX = 510f, BlockWidth = 900f;
        private const float RankX = 42f, RankWidth = 62f, CrestX = 98f, ClubX = 124f, ClubWidth = 330f;
        private const float StripeWidth = 8f, CrestShare = 0.8f, MaxCrest = 46f;
        private const int SmallestLetter = 20;
        private static readonly float[] Numbers = { 66f, 52f, 52f, 52f, 52f, 56f, 56f, 60f };  // PTS, PJ, PG, PE, PP, GF, GC, DG
        private static readonly float[] AverageNumbers = { 120f, 120f, 206f };                  // puntos, partidos y promedio

        private readonly Transform _group;
        private readonly TextGrid[] _grids;
        private readonly ClubCrest[] _crests;
        private readonly Image[] _stripes;
        private readonly int _rows, _columns, _clubs;

        /// <summary>Crea la tabla (oculta).</summary>
        /// <param name="parent">Pantalla.</param>
        /// <param name="clubs">Cuántos clubes tiene.</param>
        /// <param name="averages">Verdadero para la de promedios, que tiene otras columnas.</param>
        /// <param name="top">Borde de arriba.</param>
        /// <param name="bottom">Borde de abajo.</param>
        public StandingsBoard(Transform parent, int clubs, bool averages, float top = Top, float bottom = Bottom)
        {
            _clubs = clubs;
            _group = CareerPage.CreateGroup(parent, "Tabla" + clubs + (averages ? "Promedios" : string.Empty));
            int blocks = clubs > SingleBlock ? 2 : 1;
            _rows = RowsPerBlock(clubs);
            float height = Mathf.Min(MaxRowHeight, (top - bottom) / (_rows + 1));
            float[] numbers = averages ? AverageNumbers : Numbers;
            _columns = numbers.Length + 2;
            _grids = new TextGrid[blocks];
            _crests = new ClubCrest[blocks * _rows];
            _stripes = new Image[blocks * _rows];
            for (int b = 0; b < blocks; b++)
            {
                float x = blocks == 1 ? CentreX : b == 0 ? LeftX : RightX;
                var centres = new float[_columns];
                var widths = new float[_columns];
                centres[0] = x + RankX;
                widths[0] = RankWidth;
                centres[1] = x + ClubX + ClubWidth * 0.5f;
                widths[1] = ClubWidth;
                float left = x + ClubX + ClubWidth;
                for (int c = 0; c < numbers.Length; c++)
                {
                    centres[c + 2] = left + numbers[c] * 0.5f;
                    widths[c + 2] = numbers[c];
                    left += numbers[c];
                }

                _grids[b] = new TextGrid(_group, "Mitad" + b, new Vector2(x, top - height * 0.5f), height, centres, widths, _rows + 1, SmallestLetter);
                for (int r = 0; r < _rows; r++)
                {
                    float y = _grids[b].RowY(r + 1);
                    _stripes[b * _rows + r] = UiKit.Panel(_group, "Zona" + b + "_" + r, new Vector2(x + StripeWidth * 0.5f, y), new Vector2(StripeWidth, height - 8f), Color.clear);
                    _crests[b * _rows + r] = new ClubCrest(_group, new Vector2(x + CrestX, y), Mathf.Min(MaxCrest, height * CrestShare));
                    _grids[b].Attach(r + 1, _stripes[b * _rows + r].rectTransform);
                    _grids[b].Attach(r + 1, _crests[b * _rows + r].Root);
                }
            }

            SetVisible(false);
        }

        /// <summary>Filas de cada mitad para una cantidad de clubes.</summary>
        /// <param name="clubs">Clubes.</param>
        public static int RowsPerBlock(int clubs) => Mathf.Max(1, clubs > SingleBlock ? (clubs + 1) / 2 : clubs);

        /// <summary>Muestra u oculta la tabla.</summary>
        /// <param name="visible">Verdadero para mostrarla.</param>
        public void SetVisible(bool visible) => _group.gameObject.SetActive(visible);

        /// <summary>Puesto del club tocado (0 = primero), o -1.</summary>
        /// <param name="p">Punto.</param>
        public int ClubAt(Vector2 p)
        {
            for (int b = 0; b < _grids.Length; b++)
            {
                int row = _grids[b].RowAt(p);
                if (row > 0)
                {
                    int index = b * _rows + row - 1;
                    return index < _clubs ? index : -1;
                }
            }

            return -1;
        }

        /// <summary>Borra las filas y escribe los encabezados.</summary>
        /// <param name="titles">Un título por columna.</param>
        public void Begin(params string[] titles)
        {
            foreach (TextGrid grid in _grids)
            {
                grid.Clear();
                grid.SetRow(0, titles);
            }

            for (int i = 0; i < _crests.Length; i++)
            {
                _crests[i].SetVisible(false);
                _stripes[i].color = Color.clear;
            }
        }

        /// <summary>Pone el nombre de cada mitad en el encabezado del club (las dos zonas de un torneo).</summary>
        /// <param name="left">Mitad izquierda.</param>
        /// <param name="right">Mitad derecha.</param>
        public void NameHalves(string left, string right)
        {
            _grids[0].SetCell(0, 1, left);
            _grids[_grids.Length - 1].SetCell(0, 1, right);
        }

        /// <summary>Escribe el club de un puesto.</summary>
        /// <param name="index">Puesto (0 = primero).</param>
        /// <param name="team">Club, para el escudo.</param>
        /// <param name="mine">Es el club del usuario.</param>
        /// <param name="zone">Color de la zona, o transparente si no tiene.</param>
        /// <param name="values">Un texto por columna.</param>
        public void SetClub(int index, Football.Core.Data.TeamDefinition team, bool mine, Color zone, params string[] values)
        {
            TextGrid grid = _grids[index / _rows];
            int row = index % _rows + 1;
            grid.SetRow(row, values);
            grid.Highlight(row, mine);
            grid.SetColor(row, 2, UiTheme.Gold);
            grid.SetColor(row, 0, zone.a > 0f ? zone : UiTheme.TextDim);
            _stripes[index].color = zone;
            _crests[index].SetVisible(true);
            _crests[index].Set(team);
        }
    }
}

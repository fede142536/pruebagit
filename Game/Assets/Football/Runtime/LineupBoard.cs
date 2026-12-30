using Football.Core.Domain;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Vista común de una alineación (la de la pantalla «Alineación» del amistoso): a la izquierda la cancha con los once titulares como fichas
    /// (puesto y media dentro, apellido abajo sobre una placa oscura), arriba a la derecha el dibujo con sus flechas y la media del equipo, y en dos columnas los
    /// suplentes y los no convocados. La usan la alineación del amistoso, la de la carrera y la presentación previa al partido, para que se vean
    /// igual en todo el juego. Solo dibuja: cada pantalla le pone los datos y decide qué hace cada toque.
    /// </summary>
    public sealed class LineupBoard
    {
        /// <summary>Una ficha de titular sobre la cancha.</summary>
        public sealed class Token
        {
            /// <summary>Anillo detrás del círculo: marca la selección y los avisos (no disponible, fuera de posición) sin cambiar el color del club.</summary>
            public Image Ring;
            /// <summary>Círculo tocable con la media.</summary>
            public UiButton Circle;
            /// <summary>Código del puesto, dentro de la ficha y sobre la media.</summary>
            public Text Role;
            /// <summary>Placa oscura detrás del apellido, para que se lea sobre el césped y las líneas.</summary>
            public Image Plate;
            /// <summary>Apellido, debajo de la ficha.</summary>
            public Text Name;
            /// <summary>Barra de energía bajo el apellido (fondo y relleno).</summary>
            public Image EnergyBack, EnergyFill;
            /// <summary>Placa y porcentaje de energía, arriba a la derecha de la ficha.</summary>
            public Image EnergyPlate;
            /// <summary>Porcentaje de energía.</summary>
            public Text Energy;
            /// <summary>Tarjeta del partido, arriba a la izquierda de la ficha.</summary>
            public Image Card;
        }

        /// <summary>Textos de una fila de jugador, en columnas: puesto, nombre y media.</summary>
        private struct RowTexts
        {
            public Text Role, Name, Rating, Energy;
        }

        private const float PitchCenterX = 540f, PitchCenterY = 470f, PitchWidth = 930f, PitchHeight = 860f;
        private const float BenchX = 1265f, ReserveX = 1675f, RowTop = 880f, RowStep = 56f, RowWidth = 396f, RowHeight = 50f, RowGap = 6f;
        private const float TokenSize = 100f, TitleWidth = 970f, TitleX = 103f;
        private const float KeeperMargin = 95f, AttackMargin = 90f, SideMargin = 90f; // de los puestos al borde de la cancha
        private const float CardWidth = 22f, CardHeight = 31f, CardAside = 0.46f, CardUp = 0.36f; // la tarjeta, sobre el borde de la ficha
        private const float NameMaxWidth = 146f, PlateHeight = 40f, PlatePadding = 20f; // el ancho no se escala: es lo que hay entre dos centrales
        private const int NameFont = 33, RoleFont = 23, RatingFont = 36, RowFont = 28; // letra ancha y grande: los nombres son lo que más se lee
        private const float RowRoleWidth = 66f, RowRatingWidth = 56f, RowEnergyWidth = 66f, RowPadding = 14f;
        private const float EnergyWidth = 118f, EnergyHeight = 9f, EnergyPlateWidth = 72f, EnergyPlateHeight = 32f; // energía de la ficha: barra bajo el nombre y porcentaje al costado
        private const int EnergyFont = 25;
        private const float TokenDrop = 16f; // el centro de la ficha con su nombre queda un poco más abajo que el del círculo
        private const float TokenRoomX = 172f, TokenRoomY = 136f; // lo que ocupa una ficha con el nombre abajo y la energía al costado
        private const int LongName = 15; // letras que entran en la fila con la letra ancha
        private const float SpreadShare = 0.3f;
        private const int SpreadPasses = 40;
        private static readonly Vector2[] s_push = new Vector2[11];
        private static readonly Color PlateColor = new Color(0.03f, 0.05f, 0.1f, 0.82f);

        private readonly Vector2 _scale, _offset;
        private readonly float _size, _rowStep;
        private readonly RowTexts[] _benchTexts, _reserveTexts;

        /// <summary>Fichas de los titulares.</summary>
        public readonly Token[] Tokens = new Token[11];
        private readonly Vector2[] _spots = new Vector2[11];
        /// <summary>Filas de suplentes.</summary>
        public readonly UiButton[] Bench;
        /// <summary>Filas de no convocados.</summary>
        public readonly UiButton[] Reserves;
        /// <summary>Título («ALINEACIÓN · CLUB»).</summary>
        public readonly Text Title;
        /// <summary>Ayuda bajo el título.</summary>
        public readonly Text Hint;
        /// <summary>Dibujo actual.</summary>
        public readonly Text Formation;
        /// <summary>El nombre del dibujo como botón: abre las cinco formaciones (<see cref="FormationPicker"/>).</summary>
        public readonly UiButton FormationButton;
        /// <summary>Media del once.</summary>
        public readonly Text Rating;
        /// <summary>Encabezado de la columna de no convocados.</summary>
        public readonly Text ReservesHeader;
        /// <summary>Encabezado de la columna de suplentes.</summary>
        public readonly Text BenchHeader;
        /// <summary>Flecha para el dibujo anterior.</summary>
        public readonly UiButton FormationPrevious;
        /// <summary>Flecha para el dibujo siguiente.</summary>
        public readonly UiButton FormationNext;
        /// <summary>Botón «Automática».</summary>
        public readonly UiButton Auto;
        /// <summary>Botón principal («Listo» o «Volver»).</summary>
        public readonly UiButton Done;

        /// <summary>Crea la vista.</summary>
        /// <param name="parent">Dónde se dibuja.</param>
        /// <param name="benchRows">Filas de suplentes.</param>
        /// <param name="reserveRows">Filas de no convocados.</param>
        /// <param name="positionScale">Escala de las posiciones (x, y) respecto del lienzo completo; (1, 1) ocupa toda la pantalla.</param>
        /// <param name="positionOffset">Desplazamiento de las posiciones, ya escaladas.</param>
        /// <param name="sizeScale">Escala de los tamaños de fichas, filas y letras.</param>
        /// <param name="withButtons">Dibuja los botones «Automática» y «Listo».</param>
        /// <param name="rowStep">Distancia entre filas en unidades del lienzo; 0 = la normal, a escala.</param>
        public LineupBoard(Transform parent, int benchRows, int reserveRows, Vector2 positionScale, Vector2 positionOffset, float sizeScale, bool withButtons, float rowStep = 0f)
        {
            _scale = positionScale;
            _offset = positionOffset;
            _size = sizeScale;
            _rowStep = rowStep > 0f ? rowStep : RowStep * positionScale.y;
            _benchTexts = new RowTexts[benchRows];
            _reserveTexts = new RowTexts[reserveRows];
            Bench = new UiButton[benchRows];
            Reserves = new UiButton[reserveRows];

            UiKit.Panel(parent, "AcentoAlineacion", At(new Vector2(TitleX, 1005f)) - Sz(14f, 0f), Sz(10f, 52f), UiTheme.Gold).rectTransform.localRotation = Quaternion.Euler(0f, 0f, -12f); // la marca de los demás títulos
            Title = UiKit.Label(parent, "TituloAlineacion", At(new Vector2(TitleX, 1005f)) + Sz(TitleWidth * 0.5f, 0f), Sz(TitleWidth, 80f), string.Empty, Font(54), UiTheme.Text, TextAnchor.MiddleLeft);
            Hint = UiKit.Label(parent, "AyudaAlineacion", At(new Vector2(PitchCenterX - PitchWidth * 0.5f, 943f)) + Sz(495f, 0f), Sz(990f, 40f), string.Empty, Font(26), UiTheme.TextDim, TextAnchor.MiddleLeft);
            BuildPitch(parent);

            FormationPrevious = UiKit.Button(parent, "FormacionAnterior", At(new Vector2(1180f, 1005f)), Sz(80f, 76f), "<", Font(40), UiTheme.Button);
            FormationButton = UiKit.Button(parent, "Formacion", At(new Vector2(1340f, 1005f)), Sz(220f, 76f), string.Empty, Font(42), withButtons ? UiTheme.AccentDark : Color.clear);
            Formation = FormationButton.Label;
            FormationNext = UiKit.Button(parent, "FormacionSiguiente", At(new Vector2(1500f, 1005f)), Sz(80f, 76f), ">", Font(40), UiTheme.Button);
            Rating = UiKit.Label(parent, "MediaEquipo", At(new Vector2(1740f, 1005f)), Sz(300f, 76f), string.Empty, Font(30), UiTheme.TextDim);

            BenchHeader = UiKit.Label(parent, "Suplentes", At(new Vector2(BenchX, 926f)), Sz(380f, 44f), Locale.Get("lineup.bench"), Font(30), UiTheme.AccentText);
            ReservesHeader = UiKit.Label(parent, "Reservas", At(new Vector2(ReserveX, 926f)), Sz(380f, 44f), Locale.Get("lineup.reserves"), Font(30), UiTheme.AccentText);
            foreach (Text label in new[] { Rating, BenchHeader, ReservesHeader })
            {
                label.font = UiArt.Body; // si no, la letra depende del tamaño y las pantallas grandes y chicas salen distintas
                UiKit.SetFontSize(label, Font(30));
            }

            for (int i = 0; i < benchRows; i++)
            {
                Bench[i] = Row("Suplente" + i, parent, BenchX, i, out _benchTexts[i]);
            }

            for (int i = 0; i < reserveRows; i++)
            {
                Reserves[i] = Row("Reserva" + i, parent, ReserveX, i, out _reserveTexts[i]);
            }

            for (int i = 0; i < Tokens.Length; i++)
            {
                var token = new Token();
                token.Ring = UiKit.Panel(parent, "AnilloTitular" + i, Vector2.zero, new Vector2((TokenSize + 2f * RingWidth) * _size, (TokenSize + 2f * RingWidth) * _size), Color.clear, true);
                token.Ring.gameObject.SetActive(false);
                token.Circle = UiKit.Button(parent, "Titular" + i, Vector2.zero, new Vector2(TokenSize * _size, TokenSize * _size), string.Empty, Font(RatingFont), Color.white, true);
                token.Role = UiKit.Label(parent, "Puesto" + i, Vector2.zero, new Vector2(80f * _size, 30f * _size), string.Empty, Font(RoleFont), UiTheme.Text);
                token.Role.font = UiArt.Button;
                token.Plate = UiKit.Panel(parent, "PlacaTitular" + i, Vector2.zero, new Vector2(NameMaxWidth, PlateHeight * _size), PlateColor);
                token.Name = UiKit.Label(parent, "NombreTitular" + i, Vector2.zero, new Vector2(NameMaxWidth - 6f, PlateHeight * _size), string.Empty, Font(NameFont), Color.white);
                token.Name.font = UiArt.Body; // la de títulos es angosta e inclinada: a este tamaño no se lee
                UiKit.SetFontSize(token.Name, Font(NameFont));
                token.EnergyBack = UiKit.Panel(parent, "EnergiaFondo" + i, Vector2.zero, new Vector2(EnergyWidth * _size, EnergyHeight * _size), PlateColor);
                token.EnergyFill = UiKit.Panel(parent, "EnergiaBarra" + i, Vector2.zero, new Vector2(EnergyWidth * _size, EnergyHeight * _size), UiTheme.Accent);
                token.EnergyFill.rectTransform.pivot = new Vector2(0f, 0.5f);
                token.EnergyPlate = UiKit.Panel(parent, "EnergiaPlaca" + i, Vector2.zero, new Vector2(EnergyPlateWidth * _size, EnergyPlateHeight * _size), PlateColor);
                token.Energy = UiKit.Label(parent, "Energia" + i, Vector2.zero, new Vector2(EnergyPlateWidth * _size, EnergyPlateHeight * _size), string.Empty, Font(EnergyFont), UiTheme.Accent);
                token.Energy.font = UiArt.Button;
                token.Card = UiKit.Panel(parent, "TarjetaTitular" + i, Vector2.zero, new Vector2(CardWidth * _size, CardHeight * _size), Color.white);
                token.Card.raycastTarget = false;
                token.Card.gameObject.SetActive(false);
                ShowEnergy(token, false);
                Tokens[i] = token;
            }

            if (withButtons)
            {
                Auto = UiKit.Button(parent, "Automatica", At(new Vector2(BenchX, 55f)), Sz(380f, 80f), Locale.Get("lineup.auto"), Font(32), UiTheme.Button);
                Done = UiKit.Button(parent, "Listo", At(new Vector2(ReserveX, 55f)), Sz(380f, 80f), Locale.Get("lineup.done"), Font(36), UiTheme.AccentDark);
            }
        }

        private Vector2 At(Vector2 p) => new Vector2(p.x * _scale.x, p.y * _scale.y) + _offset;

        private Vector2 Sz(float w, float h) => new Vector2(w * _size, h * _size);

        private int Font(int size) => Mathf.Max(10, Mathf.RoundToInt(size * _size));

        private UiButton Row(string name, Transform parent, float x, int index, out RowTexts texts)
        {
            float height = Mathf.Min(RowHeight, _rowStep - RowGap);
            UiButton row = UiKit.Button(parent, name, At(new Vector2(x, RowTop)) - new Vector2(0f, index * _rowStep), new Vector2(RowWidth, height), string.Empty, Font(24), UiTheme.Button);
            Transform t = row.Root.transform;
            float nameWidth = RowWidth - 2f * RowPadding - RowRoleWidth - RowRatingWidth - RowEnergyWidth, y = height * 0.5f;
            texts.Role = UiKit.Label(t, "Puesto", new Vector2(RowPadding + RowRoleWidth * 0.5f, y), new Vector2(RowRoleWidth, height), string.Empty, 24, UiTheme.AccentText, TextAnchor.MiddleLeft);
            texts.Name = UiKit.Label(t, "Nombre", new Vector2(RowPadding + RowRoleWidth + nameWidth * 0.5f, y), new Vector2(nameWidth, height), string.Empty, RowFont, Color.white, TextAnchor.MiddleLeft);
            texts.Rating = UiKit.Label(t, "Media", new Vector2(RowWidth - RowPadding - RowRatingWidth * 0.5f, y), new Vector2(RowRatingWidth, height), string.Empty, RowFont, Color.white, TextAnchor.MiddleRight);
            texts.Energy = UiKit.Label(t, "Energia", new Vector2(RowWidth - RowPadding - RowRatingWidth - RowEnergyWidth * 0.5f, y), new Vector2(RowEnergyWidth, height), string.Empty, EnergyFont, UiTheme.Accent);
            texts.Energy.font = UiArt.Button;
            texts.Rating.font = UiArt.Button;
            UiKit.SetFontSize(texts.Rating, Mathf.RoundToInt(RowFont * UiArt.NarrowScale));
            return row;
        }

        /// <summary>Escribe una fila de suplente.</summary>
        /// <param name="i">Fila.</param>
        /// <param name="role">Código del puesto.</param>
        /// <param name="name">Nombre (con su estado si no está disponible).</param>
        /// <param name="rating">Media ya escrita.</param>
        /// <param name="energy">Energía de 0 a 1 (null = no se muestra).</param>
        public void SetBench(int i, string role, string name, string rating, float? energy = null) => Write(_benchTexts[i], role, name, rating, energy);

        /// <summary>Escribe una fila de no convocado.</summary>
        /// <param name="i">Fila.</param>
        /// <param name="role">Código del puesto.</param>
        /// <param name="name">Nombre (con su estado si no está disponible).</param>
        /// <param name="rating">Media ya escrita.</param>
        /// <param name="energy">Energía de 0 a 1 (null = no se muestra).</param>
        public void SetReserve(int i, string role, string name, string rating, float? energy = null) => Write(_reserveTexts[i], role, name, rating, energy);

        private static void ShowEnergy(Token token, bool on)
        {
            token.EnergyBack.gameObject.SetActive(on);
            token.EnergyFill.gameObject.SetActive(on);
            token.EnergyPlate.gameObject.SetActive(on);
            token.Energy.gameObject.SetActive(on);
        }

        private static void Write(RowTexts row, string role, string name, string rating, float? energy)
        {
            row.Energy.text = energy.HasValue ? EnergyText.Percent(energy.Value) : string.Empty;
            row.Energy.color = EnergyText.ColorOf(energy ?? 1f);
            row.Role.text = role;
            row.Name.font = name.Length > LongName ? UiArt.Button : UiArt.Body; // el largo, con la angosta: así no se achica
            row.Name.text = name;
            row.Rating.text = rating;
        }

        private void BuildPitch(Transform parent)
        {
            var grass = new Color(0.1f, 0.36f, 0.16f, 0.95f);
            var line = new Color(1f, 1f, 1f, 0.35f);
            Vector2 center = At(new Vector2(PitchCenterX, PitchCenterY));
            Vector2 size = new Vector2(PitchWidth * _scale.x, PitchHeight * _scale.y);
            UiKit.Panel(parent, "Cancha", center, size, grass);
            UiKit.Panel(parent, "LineaMedia", center, new Vector2(size.x, 3f), line);
            UiKit.Panel(parent, "AreaPropia", center + new Vector2(0f, -size.y * 0.5f + 70f * _scale.y), new Vector2(380f * _scale.x, 3f), line);
            UiKit.Panel(parent, "AreaRival", center + new Vector2(0f, size.y * 0.5f - 70f * _scale.y), new Vector2(380f * _scale.x, 3f), line);
            UiKit.Label(parent, "Ataque", center + new Vector2(0f, size.y * 0.5f - 22f * _scale.y), new Vector2(400f, 30f), Locale.Get("lineup.attack"), Font(20), line);
        }

        /// <summary>Punto de la cancha de un puesto: avance 0–0,75 de la propia portería hacia arriba y lado positivo = izquierda del equipo.</summary>
        /// <param name="advance">Avance del puesto (<c>FormationSlot.X</c>).</param>
        /// <param name="side">Lado del puesto (<c>FormationSlot.Y</c>).</param>
        public Vector2 SlotPosition(float advance, float side)
        {
            float y = PitchCenterY - PitchHeight * 0.5f + KeeperMargin + Mathf.Clamp01(advance / 0.75f) * (PitchHeight - KeeperMargin - AttackMargin);
            float x = PitchCenterX - side * (PitchWidth * 0.5f - SideMargin);
            return At(new Vector2(x, y));
        }

        /// <summary>Puntos de todos los puestos de una formación, separados lo justo para que ninguna ficha tape el nombre o la energía de otra (la 3-5-2 tiene cinco en fila por el medio).</summary>
        /// <param name="slots">Puestos; el primero es el arquero. El arreglo que devuelve se reutiliza en la próxima llamada.</param>
        public Vector2[] SlotPositions(FormationSlot[] slots)
        {
            int count = Mathf.Min(slots.Length, _spots.Length);
            for (int i = 0; i < count; i++)
            {
                _spots[i] = SlotPosition(slots[i].X, slots[i].Y);
            }

            Spread(_spots, count, new Vector2(TokenRoomX, TokenRoomY) * _size, SlotPosition(1f, 0f).y);
            return _spots;
        }

        /// <summary>Aparta las fichas que se pisan, por el lado que menos haya que moverlas. La primera (el arquero) no se mueve.</summary>
        /// <param name="at">Centros de las fichas.</param>
        /// <param name="count">Cuántas se usan.</param>
        /// <param name="room">Ancho y alto que ocupa cada una con su nombre.</param>
        /// <param name="top">Lo más arriba que puede quedar una ficha.</param>
        public static void Spread(Vector2[] at, int count, Vector2 room, float top)
        {
            for (int pass = 0; pass < SpreadPasses; pass++)
            {
                for (int i = 0; i < count; i++)
                {
                    Vector2 push = Vector2.zero;
                    for (int j = 0; j < count; j++)
                    {
                        Vector2 d = at[i] - at[j];
                        float x = room.x - Mathf.Abs(d.x), y = room.y - Mathf.Abs(d.y);
                        if (j == i || x <= 0f || y <= 0f)
                        {
                            continue;
                        }

                        if (y <= x)
                        {
                            push.y += Mathf.Sign(d.y) * y * SpreadShare;
                        }
                        else
                        {
                            push.x += Mathf.Sign(d.x) * x * SpreadShare;
                        }
                    }

                    s_push[i] = i == 0 ? Vector2.zero : push;
                }

                for (int i = 0; i < count; i++) // todas a la vez: así los dos lados quedan iguales
                {
                    at[i] = new Vector2(at[i].x + s_push[i].x, Mathf.Min(top, at[i].y + s_push[i].y));
                }
            }
        }

        /// <summary>Pone una ficha de titular en su puesto con sus datos.</summary>
        /// <param name="i">Número de ficha (0–10).</param>
        /// <param name="position">Posición de la ficha (de <see cref="SlotPosition"/>).</param>
        /// <param name="role">Código del puesto.</param>
        /// <param name="name">Apellido.</param>
        /// <param name="rating">Media.</param>
        /// <param name="fill">Color de la ficha.</param>
        /// <param name="ratingColor">Color del número.</param>
        /// <param name="ring">Color del anillo (selección o aviso); null = sin anillo.</param>
        /// <param name="energy">Energía de 0 a 1 (null = no se muestra).</param>
        public void SetToken(int i, Vector2 position, string role, string name, int rating, Color fill, Color ratingColor, Color? ring = null, float? energy = null)
        {
            Token token = Tokens[i];
            token.Ring.gameObject.SetActive(ring.HasValue);
            if (ring.HasValue)
            {
                token.Ring.color = ring.Value;
                token.Ring.rectTransform.anchoredPosition = position;
            }

            token.Circle.SetVisible(true);
            token.Role.gameObject.SetActive(true);
            token.Plate.gameObject.SetActive(true);
            token.Name.gameObject.SetActive(true);
            token.Circle.Place(position, token.Circle.Size);
            token.Circle.Background.color = fill;
            token.Circle.Label.text = rating.ToString();
            token.Circle.Label.color = ratingColor;
            token.Circle.Label.rectTransform.anchoredPosition = token.Circle.Size * 0.5f + new Vector2(0f, -7f * _size);
            Place(token.Role, position + new Vector2(0f, 28f * _size));
            token.Role.text = role;
            token.Role.color = ratingColor;
            Vector2 below = position + new Vector2(0f, -56f * _size);
            Place(token.Name, below);
            token.Name.text = name;
            token.Plate.rectTransform.anchoredPosition = below;
            token.Plate.rectTransform.sizeDelta = new Vector2(Mathf.Min(NameMaxWidth, token.Name.preferredWidth + PlatePadding * _size), PlateHeight * _size);
            ShowEnergy(token, energy.HasValue);
            if (!energy.HasValue)
            {
                return;
            }

            Color tint = EnergyText.ColorOf(energy.Value);
            float width = Mathf.Max(EnergyWidth * _size, token.Plate.rectTransform.sizeDelta.x), height = EnergyHeight * _size;
            Vector2 bar = below - new Vector2(0f, (PlateHeight + EnergyHeight) * 0.5f * _size);
            token.EnergyBack.rectTransform.anchoredPosition = bar;
            token.EnergyBack.rectTransform.sizeDelta = new Vector2(width, height);
            token.EnergyFill.rectTransform.anchoredPosition = bar - new Vector2(width * 0.5f, 0f);
            token.EnergyFill.rectTransform.sizeDelta = new Vector2(width * Mathf.Clamp01(energy.Value), height);
            token.EnergyFill.color = tint;
            Vector2 corner = position + new Vector2(TokenSize * 0.5f + EnergyPlateWidth * 0.18f, TokenSize * 0.36f) * _size;
            token.EnergyPlate.rectTransform.anchoredPosition = corner;
            Place(token.Energy, corner);
            token.Energy.text = EnergyText.Percent(energy.Value);
            token.Energy.color = tint;
        }

        /// <summary>Oculta las fichas que sobran (formaciones de menos de once).</summary>
        /// <param name="used">Fichas en uso.</param>
        public void HideTokensFrom(int used)
        {
            for (int i = used; i < Tokens.Length; i++)
            {
                Tokens[i].Circle.SetVisible(false);
                Tokens[i].Ring.gameObject.SetActive(false);
                Tokens[i].Role.gameObject.SetActive(false);
                Tokens[i].Plate.gameObject.SetActive(false);
                Tokens[i].Name.gameObject.SetActive(false);
                Tokens[i].Card.gameObject.SetActive(false);
                ShowEnergy(Tokens[i], false);
            }
        }

        /// <summary>Titular que se tocó: la ficha más cercana al dedo dentro de lo que ocupa, contando el nombre de abajo (D-354). Con varias juntas gana la que está más cerca, no la primera.</summary>
        /// <param name="point">Punto en el área de diseño.</param>
        /// <param name="count">Fichas a la vista.</param>
        /// <returns>Lugar de la ficha, o −1 si no hay ninguna ahí.</returns>
        public int TokenAt(Vector2 point, int count)
        {
            int best = -1;
            float least = float.MaxValue;
            for (int i = 0; i < Mathf.Min(count, Tokens.Length); i++)
            {
                Vector2 d = point - Tokens[i].Circle.Center + new Vector2(0f, TokenDrop * _size);
                if (Mathf.Abs(d.x) <= TokenRoomX * 0.5f * _size && Mathf.Abs(d.y) <= TokenRoomY * 0.5f * _size && d.sqrMagnitude < least)
                {
                    least = d.sqrMagnitude;
                    best = i;
                }
            }

            return best;
        }

        /// <summary>Marca una ficha con la tarjeta que vio en el partido (después de <see cref="SetToken"/>).</summary>
        /// <param name="i">Número de ficha (0–10).</param>
        /// <param name="card">Color de la tarjeta; null = sin tarjeta.</param>
        public void SetCard(int i, Color? card)
        {
            Image image = Tokens[i].Card;
            image.gameObject.SetActive(card.HasValue);
            if (card.HasValue)
            {
                image.color = card.Value;
                image.rectTransform.anchoredPosition = Tokens[i].Circle.Center + new Vector2(-CardAside, CardUp) * (TokenSize * _size);
            }
        }

        /// <summary>Muestra u oculta todo el tablero (los textos y filas se ocultan con su panel padre).</summary>
        public static void Place(Text label, Vector2 position)
        {
            ((RectTransform)label.transform).anchoredPosition = position;
        }

        /// <summary>Color legible para el número de una ficha según el color de fondo.</summary>
        /// <param name="background">Color de la ficha.</param>
        public static Color ReadableOn(Color background)
        {
            // Blanco o casi negro, el que más contraste da (relación de contraste de la WCAG con la luminancia relativa del color).
            float luminance = 0.2126f * Linear(background.r) + 0.7152f * Linear(background.g) + 0.0722f * Linear(background.b);
            Color dark = new Color(0.05f, 0.05f, 0.07f);
            float darkLuminance = 0.2126f * Linear(dark.r) + 0.7152f * Linear(dark.g) + 0.0722f * Linear(dark.b);
            float againstWhite = 1.05f / (luminance + 0.05f);
            float againstDark = (luminance + 0.05f) / (darkLuminance + 0.05f);
            return againstDark >= againstWhite ? dark : Color.white;
        }

        private static float Linear(float c) => c <= 0.04045f ? c / 12.92f : Mathf.Pow((c + 0.055f) / 1.055f, 2.4f);

        /// <summary>Anillo de una ficha de un jugador fuera de su posición natural.</summary>
        public static readonly Color OffPositionRing = new Color(1f, 0.6f, 0.3f);
        /// <summary>Anillo de una ficha de un jugador no disponible (lesionado, suspendido, expulsado).</summary>
        public static readonly Color UnavailableRing = new Color(0.9f, 0.2f, 0.2f);
        private const float RingWidth = 6f;
    }
}

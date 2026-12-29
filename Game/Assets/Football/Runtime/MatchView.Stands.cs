using Football.Core.Data;
using Football.Core.Domain;
using UnityEngine;

namespace Football.Game
{
    /// <summary>
    /// Las tribunas del estadio de cada club (D-341): altura de cada costado, escalones más o menos empinados, techo, palcos, luces, estructura y colores según
    /// su estilo (<see cref="StadiumStyle"/>) y su capacidad.
    /// </summary>
    public sealed partial class MatchView
    {
        private const int ClassicRoofRows = 3, MinRoofRows = 3, MaxRoofRows = 8, BoxRows = 2, SecondBoxMinRows = 12, FirstBoxRow = 3, BoxLitEvery = 3;
        private const float RoofShare = 0.4f, WallTone = 0.72f, BoxExtra = 0.75f, BoxFrame = 0.16f, BoxInset = 0.12f, BoxPane = 4.5f;
        private static readonly Color BoxGlass = new Color(0.13f, 0.22f, 0.32f), BoxLit = new Color(0.62f, 0.5f, 0.3f), FrameColor = new Color(0.86f, 0.87f, 0.9f), CableColor = new Color(0.7f, 0.72f, 0.76f);
        private static readonly Color ClassicWall = new Color(0.16f, 0.17f, 0.2f), ClassicTrack = new Color(0.07f, 0.3f, 0.78f), ClassicCover = new Color(0.82f, 0.83f, 0.86f);

        private StadiumStyle _style = new StadiumStyle();
        private StandRows _rows = new StandRows(StepsPerTier, StepsPerTier, StepsPerTier, StepsPerTier, false);
        private StadiumRoof _roof;
        private bool _classic;
        private Color _wallColor = ClassicWall, _coverColor = ClassicCover, _trackColor = ClassicTrack;

        /// <summary>Medidas del estadio, para las pruebas: escalones de enfrente, cerca, izquierda y derecha, techo, entorno, triángulos de lo fijo, primer escalón de la bandeja alta y gente y triángulos del público.</summary>
        public string StadiumSummary => $"{_look.Club}|{_rows.Far}|{_rows.Near}|{_rows.Left}|{_rows.Right}|{_rows.Open}|{_roof}|{_style.Place}|{_staticTriangles}|{_rows.Upper}|{_crowdFans}|{_crowdTriangles}";

        private KitColors SeatKit => _hostKits != null ? _hostKits[0] : (_hostIsSecondTeam ? _awayKit : _homeKit);

        /// <summary>Decide cómo es el estadio de hoy antes de construirlo.</summary>
        /// <param name="kit">Camiseta titular del dueño de casa.</param>
        private void DressStadium(KitColors kit)
        {
            _classic = string.IsNullOrEmpty(_look.Club) || _pitch.Config.Walls;
            if (_classic)
            {
                // La cancha cerrada y la prueba de rendimiento conservan el estadio de siempre (así las mediciones se pueden comparar).
                int rows = Mathf.Clamp(_look.Tiers, 1, StadiumLook.MaxTiers) * StepsPerTier;
                _rows = new StandRows(rows, rows, rows, rows, false);
                _roof = _look.Tiers >= StadiumLook.RoofMinTiers ? StadiumRoof.All : StadiumRoof.None;
                return;
            }

            StadiumStyles styles = StadiumLook.Styles;
            _style = styles.Of(_look.Club);
            int capacity = _look.Capacity > 0 ? _look.Capacity : _style.Capacity;
            _rows = styles.Rows(_style, capacity);
            _roof = styles.IsSmall(capacity) ? StadiumRoof.None : _style.RoofKind;
            _wallColor = Paint(_style.Wall, kit, ClassicWall) * WallTone;
            _wallColor.a = 1f;
            _coverColor = Paint(_style.Cover, kit, ClassicCover);
            _trackColor = Paint(_style.Track, kit, ClassicTrack);
        }

        private static Color Paint(string value, KitColors kit, Color fallback) =>
            value == "Shirt" ? kit.Shirt : value == "Second" ? kit.Secondary : ColorUtility.TryParseHtmlString(value, out Color c) ? c : fallback;

        private int RowsOf(CrowdEnd stand) => stand == CrowdEnd.Left ? _rows.Left : stand == CrowdEnd.Right ? _rows.Right : _rows.Far;

        private bool Roofed(CrowdEnd stand) => _roof == StadiumRoof.All || _roof == (stand == CrowdEnd.Lateral ? StadiumRoof.Main : StadiumRoof.Ends);

        private static int Bands(int rows) => (rows + StepsPerTier - 1) / StepsPerTier;

        private int RoofRows(int rows) => _classic ? ClassicRoofRows : Mathf.Clamp(Mathf.RoundToInt(rows * RoofShare), MinRoofRows, MaxRoofRows);

        /// <summary>Los techos viejos se apoyan en columnas; los que cubren todo el estadio cuelgan de atrás.</summary>
        private bool RoofColumns => _classic || _roof != StadiumRoof.All;

        /// <summary>Primer escalón de una fila de palcos de la tribuna de enfrente (-1 si no tiene).</summary>
        private int BoxRow(int band)
        {
            if (_rows.HasUpper(_rows.Far))
            {
                return band > 0 || _style.Boxes < 2 ? -1 : Mathf.Max(FirstBoxRow, _rows.Upper / 2); // la primera fila de palcos va en el frente de la bandeja alta
            }

            int count = _rows.Far < SecondBoxMinRows ? Mathf.Min(1, _style.Boxes) : _style.Boxes;
            return _classic || band >= count || _rows.Far <= StepsPerTier + 1 ? -1 : Mathf.Max(FirstBoxRow, _rows.Far * (band + 1) / (count + 1) - 1);
        }

        private bool InBox(int row)
        {
            for (int band = 0; band < 2; band++)
            {
                int first = BoxRow(band);
                if (first >= 0 && row >= first && row < first + BoxRows)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Pieza de una tribuna: <paramref name="along"/> a lo largo, <paramref name="off"/> hacia afuera desde los carteles.</summary>
        private void StandShape(string name, CrowdEnd stand, Color color, float along, float y, float off, float length, float height, float depth)
        {
            float halfL = _pitch.HalfLength + (_pitch.Config.Walls ? 0f : BoardDistance), halfW = _pitch.HalfWidth + (_pitch.Config.Walls ? 0f : BoardDistance);
            if (stand == CrowdEnd.Lateral)
            {
                StaticShape(name, MeshKit.Box, color, new Vector3(along, y, halfW + off), new Vector3(length, height, depth));
                return;
            }

            float side = stand == CrowdEnd.Left ? -1f : 1f;
            StaticShape(name, MeshKit.Box, color, new Vector3(side * (halfL + off), y, along), new Vector3(depth, height, length));
        }

        /// <summary>Gradas con escalones en el lateral de enfrente y las dos cabeceras.</summary>
        private void BuildStands(float halfL, float halfW, Color[] tiers)
        {
            float lateralLen = 2f * halfL + LateralExtra, endLen = 2f * halfW + EndExtra;
            BuildStand(CrowdEnd.Lateral, lateralLen, 2f * halfL + CrowdLateralExtra, tiers);
            BuildStand(CrowdEnd.Left, endLen, 2f * halfW + CrowdEndExtra, tiers);
            BuildStand(CrowdEnd.Right, endLen, 2f * halfW + CrowdEndExtra, tiers);
            BuildRailings(halfL, halfW, lateralLen, endLen);
            if (CurvedStands && !_pitch.Config.Walls)
            {
                BuildCornerShapes(halfL, halfW, tiers, 1); // las esquinas del fondo; las de este lado van con la tribuna cercana
            }

            if (!_classic && _rows.Far > StepsPerTier)
            {
                BuildFrame(halfL, halfW, lateralLen);
            }
        }

        private void BuildStand(CrowdEnd stand, float length, float crowdLength, Color[] tiers)
        {
            int steps = RowsOf(stand);
            bool lateral = stand == CrowdEnd.Lateral;
            for (int k = 0; k < steps; k++)
            {
                float off = StepOffset(k), top = StepTop(k);
                Color c = tiers[k / StepsPerTier % tiers.Length];
                if (k % 2 == 1)
                {
                    c = Color.Lerp(c, Color.white, 0.07f); // franjas: se distinguen los escalones
                }

                StandShape("Escalon", stand, c, 0f, top * 0.5f, off, length, top, StepDepth);
                if (lateral && InBox(k))
                {
                    continue;
                }

                BuildSeatRow(stand, k, off, top, crowdLength);
                for (float a = -crowdLength * 0.5f + AisleSpacing; a < crowdLength * 0.5f - AisleWidth; a += AisleSpacing)
                {
                    StandShape("Pasillo", stand, AisleColor, a, top + 0.02f, off, AisleWidth, 0.04f, StepDepth);
                }
            }

            for (int band = 0; lateral && band < 2; band++)
            {
                BuildBoxes(BoxRow(band), crowdLength);
            }

            if (_rows.HasUpper(steps))
            {
                BuildBalcony(stand, length, crowdLength);
            }

            float wallOff = StandFront + steps * StepDepth + WallThickness * 0.5f;
            float wallHeight = StepTop(steps - 1) + WallExtraHeight;
            StandShape("Muro", stand, _wallColor, 0f, wallHeight * 0.5f, wallOff, length, wallHeight, WallThickness);
            BuildTierBands(stand, steps, length);
            if (GraphicsQuality.Level >= HighQualityLevel)
            {
                // Nervaduras en la cara de afuera del muro: la fachada deja de ser una pared lisa.
                float outside = wallOff + WallThickness * 0.5f + RibDepth * 0.5f, height = wallHeight * RibHeightShare;
                for (float a = -length * 0.5f + RibSpacing; a < length * 0.5f; a += RibSpacing)
                {
                    StandShape("Nervadura", stand, ColumnColor, a, height * 0.5f, outside, RibWidth, height, RibDepth);
                }
            }

            // Salidas de los pasillos en el muro del fondo (huecos oscuros).
            float vomitoryY = StepTop(steps - 1) + VomitoryHeight * 0.5f;
            for (float a = -crowdLength * 0.5f + AisleSpacing; a < crowdLength * 0.5f - AisleWidth; a += AisleSpacing)
            {
                StandShape("Salida", stand, VomitoryColor, a, vomitoryY, StandFront + steps * StepDepth, VomitoryWidth, VomitoryHeight, 0.1f);
            }

            if (Roofed(stand))
            {
                BuildRoof(stand, steps, length);
            }
        }

        private const float SeatThickness = 0.07f, SeatDepthShare = 0.55f, SeatBackShift = 0.18f, SeatTone = 0.78f;
        private const float RoofFasciaHeight = 0.8f, RoofFasciaThickness = 0.3f, RafterSpacing = 6f, RafterThickness = 0.22f, RafterDrop = 0.45f;
        private const float RibSpacing = 7f, RibWidth = 0.9f, RibDepth = 1.4f, RibHeightShare = 0.92f;
        private const int HighQualityLevel = 2;

        /// <summary>Color de los asientos de un sector: los del club local, alternados por sector y por piso (como las tribunas sectorizadas de las maquetas), algo apagados.</summary>
        private Color SeatColor(int tier, int sector)
        {
            KitColors kit = SeatKit;
            Color color = (sector + tier) % 2 == 0 ? kit.Shirt : kit.Secondary;
            return new Color(color.r * SeatTone, color.g * SeatTone, color.b * SeatTone, 1f);
        }

        /// <summary>
        /// Asientos de un escalón: una franja de color por sector entre pasillos, más angosta que el escalón (queda el hueco del apoyapiés). Con la tribuna vacía
        /// o entre el público se ven sectores de colores del club en vez de cemento gris liso.
        /// </summary>
        private void BuildSeatRow(CrowdEnd stand, int k, float off, float top, float crowdLength)
        {
            int sector = stand == CrowdEnd.Lateral ? 0 : 1;
            for (float a = -crowdLength * 0.5f; a < crowdLength * 0.5f - AisleWidth; a += AisleSpacing, sector++)
            {
                float width = Mathf.Min(AisleSpacing, crowdLength * 0.5f - a) - AisleWidth;
                if (width > 0f)
                {
                    StandShape("Asiento", stand, SeatColor(k / StepsPerTier, sector), a + AisleWidth * 0.5f + width * 0.5f, top + SeatThickness * 0.5f, off + StepDepth * SeatBackShift, width, SeatThickness, StepDepth * SeatDepthShare);
                }
            }
        }

        /// <summary>Fila de palcos vidriados: ocupa dos escalones de la tribuna de enfrente, con marcos claros y, de noche, la luz prendida.</summary>
        private void BuildBoxes(int first, float length)
        {
            if (first < 0)
            {
                return;
            }

            float front = StepOffset(first) - StepDepth * 0.5f + BoxInset, back = StepOffset(first + BoxRows - 1) + StepDepth * 0.5f;
            float bottom = StepTop(first - 1), top = StepTop(first + BoxRows - 1) + BoxExtra, middle = (front + back) * 0.5f;
            StandShape("Palco", CrowdEnd.Lateral, BoxGlass, 0f, (bottom + top) * 0.5f, middle, length, top - bottom, back - front);
            StandShape("Palco", CrowdEnd.Lateral, FrameColor, 0f, top, middle - BoxFrame, length, BoxFrame, back - front + BoxFrame * 2f);
            StandShape("Palco", CrowdEnd.Lateral, SeatKit.Shirt, 0f, bottom + BoxFrame, front, length, BoxFrame * 3f, BoxFrame);
            BuildPanes(bottom, top, front, length);
        }

        /// <summary>Marcos de los vidrios de una fila de palcos y, de noche, la luz de los que están ocupados.</summary>
        private void BuildPanes(float bottom, float top, float front, float length)
        {
            int pane = 0;
            for (float a = -length * 0.5f; a <= length * 0.5f + 0.01f; a += BoxPane)
            {
                StandShape("Palco", CrowdEnd.Lateral, FrameColor, a, (bottom + top) * 0.5f, front, BoxFrame, top - bottom, BoxFrame);
                if (_look.Weather == MatchWeather.Night && pane++ % BoxLitEvery != 0 && a + BoxPane <= length * 0.5f)
                {
                    StandShape("LuzPalco", CrowdEnd.Lateral, BoxLit, a + BoxPane * 0.5f, (bottom + top) * 0.5f + BoxFrame, front - 0.01f, BoxPane * 0.86f, (top - bottom) * 0.5f, 0.02f);
                }
            }
        }

        private const float BalconyReach = 1.15f, BalconySlab = 0.3f, BalconyRail = 1.05f, BalconyRailOver = 0.42f, BalconyRailThick = 0.14f, BalconyStripe = 0.26f, BalconyFace = 0.08f, BalconyLamp = 0.3f;
        private static readonly Color BalconyShade = new Color(0.1f, 0.105f, 0.125f);

        /// <summary>Escalones de la bandeja de abajo de una tribuna: todos, si tiene una sola.</summary>
        private int LowerRows(int rows) => _rows.HasUpper(rows) ? _rows.Upper : rows;

        /// <summary>Distancia (m) de los carteles al frente de la bandeja alta y altura de su piso.</summary>
        private float BalconyFront => StandFront + _rows.Upper * StepDepth;

        private float BalconyFloor => StepTop(_rows.Upper);

        private float BalconyLampOffset => BalconyFront - BalconyReach * 0.5f;

        private float BalconyLampHeight => BalconyFloor - BalconySlab - BalconyLamp * 0.5f;

        /// <summary>
        /// Frente de la bandeja alta (D-345): la losa que vuela sobre las últimas filas de abajo, el antepecho con los colores del club y, debajo, la pared en sombra o los
        /// palcos. Entrega cada pieza (nombre, color, altura, distancia a los carteles, alto y profundidad); quien llama la pone recta o en curva.
        /// </summary>
        /// <param name="boxes">La pared es de vidrio.</param>
        /// <param name="put">Recibe cada pieza.</param>
        private void Balcony(bool boxes, System.Action<string, Color, float, float, float, float> put)
        {
            float front = BalconyFront, floor = BalconyFloor, foot = StepTop(_rows.Upper - 1), under = floor - BalconySlab;
            KitColors kit = SeatKit;
            put("Bandeja", ColumnColor, floor - BalconySlab * 0.5f, front - BalconyReach * 0.5f, BalconySlab, BalconyReach);
            put("Bandeja", boxes ? BoxGlass : BalconyShade, (foot + under) * 0.5f, front - BalconyFace * 0.5f, under - foot, BalconyFace);
            float top = floor + BalconyRailOver;
            put("Faja", kit.Shirt, top - BalconyRail * 0.5f, front - BalconyReach, BalconyRail, BalconyRailThick);
            put("Faja", kit.Secondary, top - BalconyRail - BalconyStripe * 0.5f, front - BalconyReach, BalconyStripe, BalconyRailThick);
        }

        /// <summary>Frente recto de la bandeja alta de una tribuna: <see cref="Balcony"/> más luces debajo de la losa y, en la de enfrente, los palcos del club.</summary>
        private void BuildBalcony(CrowdEnd stand, float length, float crowdLength)
        {
            bool boxes = stand == CrowdEnd.Lateral && _style.Boxes > 0;
            Balcony(boxes, (name, color, y, off, height, depth) => StandShape(name, stand, color, 0f, y, off, length, height, depth));
            for (float a = -length * 0.5f + RoofLampSpacing * 0.5f; a < length * 0.5f; a += RoofLampSpacing)
            {
                StandShape("LuzTecho", stand, LampLight, a, BalconyLampHeight, BalconyLampOffset, BalconyLamp, BalconyLamp, BalconyLamp);
            }

            float bottom = StepTop(_rows.Upper - 1), top = BalconyFloor - BalconySlab, middle = (bottom + top) * 0.5f, face = BalconyFront - BalconyFace;
            if (boxes)
            {
                BuildPanes(bottom, top, face, length);
                return;
            }

            for (float a = -crowdLength * 0.5f + AisleSpacing; a < crowdLength * 0.5f - AisleWidth; a += AisleSpacing)
            {
                StandShape("Salida", stand, VomitoryColor, a, bottom + VomitoryHeight * 0.5f, face, VomitoryWidth, VomitoryHeight, BalconyFace);
            }
        }

        private const float TierBandHeight = 0.5f, TierBandThickness = 0.1f;

        /// <summary>Fajas con los colores del club en el frente de cada piso de la tribuna.</summary>
        private void BuildTierBands(CrowdEnd stand, int steps, float length)
        {
            KitColors kit = SeatKit;
            for (int k = 0; k < steps; k += StepsPerTier)
            {
                StandShape("Faja", stand, k / StepsPerTier % 2 == 0 ? kit.Shirt : kit.Secondary, 0f, StepTop(k) - TierBandHeight * 0.5f - 0.02f, StepOffset(k) - StepDepth * 0.5f - TierBandThickness * 0.5f, length, TierBandHeight, TierBandThickness);
            }
        }

        private const float VomitoryWidth = 2.4f, VomitoryHeight = 2.2f;
        private const float FenceHeight = 3.3f, FenceMiddle = 2.6f;
        private const float RailHeight = 1.9f, RailThickness = 0.06f, RailOffset = 0.35f, PostSpacing = 4f, PostHeight = 0.6f;
        private static readonly Color VomitoryColor = new Color(0.03f, 0.03f, 0.04f), RailColor = new Color(0.62f, 0.64f, 0.68f);

        /// <summary>Vallas metálicas entre los carteles y la primera fila; en los estadios que lo llevan, alambrado alto detrás de los arcos.</summary>
        private void BuildRailings(float halfL, float halfW, float lateralLen, float endLen)
        {
            if (CurvedStands)
            {
                // Con esquinas curvas las vallas rectas se encuentran en la esquina del campo y no se pasan (antes se cruzaban en X sobre la otra tribuna).
                lateralLen = 2f * halfL + 2f * RailOffset;
                endLen = 2f * halfW + 2f * RailOffset;
            }

            foreach (CrowdEnd stand in new[] { CrowdEnd.Lateral, CrowdEnd.Left, CrowdEnd.Right })
            {
                bool high = stand != CrowdEnd.Lateral && _style.Fence;
                float length = stand == CrowdEnd.Lateral ? lateralLen : endLen, post = high ? FenceHeight : PostHeight;
                StandShape("Valla", stand, RailColor, 0f, RailHeight, RailOffset, length, RailThickness, RailThickness);
                if (high)
                {
                    StandShape("Valla", stand, RailColor, 0f, FenceMiddle, RailOffset, length, RailThickness, RailThickness);
                    StandShape("Valla", stand, RailColor, 0f, FenceHeight, RailOffset, length, RailThickness, RailThickness);
                }

                for (float a = -length * 0.5f; a <= length * 0.5f + 0.01f; a += PostSpacing)
                {
                    StandShape("Valla", stand, RailColor, a, high ? post * 0.5f : RailHeight - post * 0.5f, RailOffset, RailThickness, post, RailThickness);
                }
            }
        }

        /// <summary>Techo sobre los últimos escalones de una tribuna: faja con los colores del club en el borde, luces y vigas.</summary>
        private void BuildRoof(CrowdEnd stand, int steps, float length)
        {
            float frontOff = StandFront + (steps - RoofRows(steps)) * StepDepth - RoofOverhang, backOff = StandFront + steps * StepDepth + WallThickness;
            float depth = backOff - frontOff, middle = (frontOff + backOff) * 0.5f, y = StepTop(steps - 1) + RoofClearance;
            StandShape("Techo", stand, _coverColor, 0f, y, middle, length, RoofThickness, depth);
            StandShape("Faja", stand, SeatKit.Shirt, 0f, y - RoofFasciaHeight * 0.5f + RoofThickness * 0.5f, frontOff, length, RoofFasciaHeight, RoofFasciaThickness);
            if (GraphicsQuality.Level >= HighQualityLevel)
            {
                for (float a = -length * 0.5f + RafterSpacing; a < length * 0.5f; a += RafterSpacing)
                {
                    StandShape("Cabio", stand, ColumnColor, a, y - RoofThickness * 0.5f - RafterDrop * 0.5f, middle, RafterThickness, RafterDrop, depth);
                }
            }

            for (float a = -length * 0.5f + RoofLampSpacing * 0.5f; a < length * 0.5f; a += RoofLampSpacing)
            {
                StandShape("LuzTecho", stand, LampLight, a, y - RoofThickness * 0.5f - RoofLampSize * 0.5f, frontOff, RoofLampSize, RoofLampSize, RoofLampSize);
            }

            for (float a = -length * 0.5f + RoofColumnSpacing; RoofColumns && a < length * 0.5f - 1f; a += RoofColumnSpacing)
            {
                StandShape("Columna", stand, ColumnColor, a, y * 0.5f, frontOff + 0.4f, 0.35f, y, 0.35f);
            }
        }

        private const float MastRise = 13f, MastThick = 0.7f, MastSpread = 0.36f, CableThick = 0.14f, ArchRise = 15f, ArchThick = 0.9f, ArchSpan = 0.94f, PillarWidth = 7f, PillarRise = 7f, PillarCorner = 0.78f, GirderHeight = 2f;
        private const float LoneTowerRise = 17f, LoneTowerWidth = 4.2f, LoneTowerPlace = 0.4f;
        private const int ArchParts = 18, CablesPerMast = 4, PillarRings = 5;

        /// <summary>Lo que se levanta por encima de la tribuna de enfrente y se reconoce de lejos: mástiles, arco, torres macizas o una torre sola.</summary>
        private void BuildFrame(float halfL, float halfW, float lateralLen)
        {
            int steps = _rows.Far;
            bool roofed = Roofed(CrowdEnd.Lateral);
            float back = halfW + StandFront + steps * StepDepth + WallThickness, front = roofed ? back - (RoofRows(steps) * StepDepth + RoofOverhang) : back;
            float top = StepTop(steps - 1) + (roofed ? RoofClearance : WallExtraHeight);
            switch (_style.FrameKind)
            {
                case StadiumFrame.Masts:
                    for (int i = 0; i < 4; i++)
                    {
                        float x = (i - 1.5f) * lateralLen * MastSpread * 0.75f;
                        var head = new Vector3(x, top + MastRise, back + 3f);
                        Beam("Mastil", new Vector3(x, 0f, back + 1f), head, MastThick, FrameColor);
                        for (int c = 0; c < CablesPerMast; c++)
                        {
                            Beam("Tensor", head, new Vector3(x + (c - (CablesPerMast - 1) * 0.5f) * lateralLen * 0.075f, top, front), CableThick, CableColor);
                        }
                    }

                    break;
                case StadiumFrame.Arch:
                    Vector3 last = default;
                    for (int i = 0; i <= ArchParts; i++)
                    {
                        float t = Mathf.PI * i / ArchParts;
                        var point = new Vector3(-Mathf.Cos(t) * lateralLen * 0.5f * ArchSpan, top + Mathf.Sin(t) * ArchRise, front + 0.5f);
                        if (i > 0)
                        {
                            Beam("Arco", last, point, ArchThick, FrameColor);
                            if (i < ArchParts)
                            {
                                Beam("Tensor", point, new Vector3(point.x, top, point.z), CableThick, CableColor);
                            }
                        }

                        last = point;
                    }

                    break;
                case StadiumFrame.Pillars:
                    float height = top + PillarRise, reach = _rows.Tallest * StepDepth * PillarCorner + PillarWidth * 0.5f;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        var foot = new Vector3(side * (halfL + reach), height * 0.5f, halfW + reach);
                        StaticShape("Torreon", MeshKit.Cylinder, _wallColor, foot, new Vector3(PillarWidth, height, PillarWidth));
                        for (int r = 1; r <= PillarRings; r++)
                        {
                            StaticShape("Torreon", MeshKit.Cylinder, Color.Lerp(_wallColor, Color.black, 0.35f), new Vector3(foot.x, height * r / (PillarRings + 1f), foot.z), new Vector3(PillarWidth * 1.04f, 0.5f, PillarWidth * 1.04f));
                        }
                    }

                    Beam("Viga", new Vector3(-halfL - reach, top + GirderHeight, back - 1f), new Vector3(halfL + reach, top + GirderHeight, back - 1f), GirderHeight, SeatKit.Shirt);
                    break;
                case StadiumFrame.Tower:
                    float place = lateralLen * 0.5f * LoneTowerPlace, tall = top + LoneTowerRise;
                    StaticShape("Torreon", MeshKit.Box, _wallColor, new Vector3(place, tall * 0.5f, back + LoneTowerWidth), new Vector3(LoneTowerWidth, tall, LoneTowerWidth));
                    StaticShape("Torreon", MeshKit.Box, FrameColor, new Vector3(place, tall + 0.4f, back + LoneTowerWidth), new Vector3(LoneTowerWidth * 1.5f, 0.8f, LoneTowerWidth * 1.5f));
                    StaticShape("Torreon", MeshKit.Box, SeatKit.Shirt, new Vector3(place, tall - 3f, back + LoneTowerWidth * 0.48f), new Vector3(LoneTowerWidth * 0.5f, 5f, 0.2f));
                    Beam("Mastil", new Vector3(place, tall, back + LoneTowerWidth), new Vector3(place, tall + 6f, back + LoneTowerWidth), 0.25f, FrameColor);
                    break;
            }
        }

        /// <summary>Viga recta entre dos puntos.</summary>
        private void Beam(string name, Vector3 from, Vector3 to, float thick, Color color)
        {
            Vector3 way = to - from;
            Vector3 up = Mathf.Abs(way.y) > 0.95f * way.magnitude ? Vector3.right : Vector3.up;
            StaticShape(name, MeshKit.Box, color, (from + to) * 0.5f, new Vector3(thick, thick, way.magnitude), Quaternion.LookRotation(way.normalized, up));
        }

        private const float MastLightHeight = 21f, MastLightPlace = 0.62f, SmallHead = 0.62f, RoofGlowDrop = 0.6f;
        private const int RoofGlows = 5;

        /// <summary>Las luces: cuatro torres en las esquinas, postes más bajos detrás de los laterales o las del borde del techo.</summary>
        private void BuildFloodlights(float halfL, float halfW, float standDepth)
        {
            StadiumLights lights = _classic ? StadiumLights.Towers : _style.LightKind;
            if (lights == StadiumLights.Roof && Roofed(CrowdEnd.Lateral))
            {
                float y = StepTop(_rows.Far - 1) + RoofClearance - RoofGlowDrop, z = halfW + StandFront + (_rows.Far - RoofRows(_rows.Far)) * StepDepth - RoofOverhang - GlowForward;
                for (int i = 0; i < RoofGlows; i++)
                {
                    var at = new Vector3((i - (RoofGlows - 1) * 0.5f) * 2f * halfL / RoofGlows, y, z);
                    AddGlow(at, Quaternion.LookRotation(Vector3.back, Vector3.up));
                }

                return;
            }

            bool poles = lights == StadiumLights.Masts;
            float tall = _classic ? TowerHeight : Mathf.Max(poles ? MastLightHeight : TowerHeight, StepTop(_rows.Tallest - 1) + 10f), size = poles ? SmallHead : 1f;
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    var foot = new Vector3(sx * (poles ? halfL * MastLightPlace : halfL + standDepth + TowerOutX), 0f, sz * (halfW + standDepth + TowerOutZ));
                    StaticShape("Torre", MeshKit.Box, ColumnColor, foot + new Vector3(0f, tall * 0.5f, 0f), new Vector3(TowerPole * size, tall, TowerPole * size));
                    Quaternion face = Quaternion.LookRotation(new Vector3(-foot.x, 0f, -foot.z).normalized, Vector3.up);
                    Vector3 head = foot + new Vector3(0f, tall + 1.2f * size, 0f);
                    StaticShape("Reflector", MeshKit.Box, LampFrame, head, new Vector3(6.4f, 3.4f, 0.5f) * size, face);
                    AddGlow(head + face * new Vector3(0f, 0f, GlowForward), face);
                    for (int row = 0; row < 3; row++)
                    {
                        for (int col = 0; col < 5; col++)
                        {
                            Vector3 local = new Vector3((col - 2) * 1.2f, (row - 1) * 1.0f, 0.3f) * size;
                            StaticShape("Lampara", MeshKit.Box, LampLight, head + face * local, new Vector3(0.85f, 0.7f, 0.12f) * size, face);
                        }
                    }
                }
            }
        }
    }
}

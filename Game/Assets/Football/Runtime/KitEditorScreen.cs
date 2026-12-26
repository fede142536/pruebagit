using Football.Core.Data;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Editor de la camiseta CASA de un club (estilo del manual): a la izquierda el jugador 3D con la equipación en vivo; a la derecha el selector segmentado de patrón (los seis del
    /// manual) y una fila de muestras cuadradas por prenda (camiseta, secundario, short y medias). ATRÁS descarta, RESTAURAR vuelve a la original del archivo de equipos y GUARDAR
    /// guarda la equipación (<see cref="KitStore"/>) y la deja aplicada a todos los modos. Sin lógica de juego.
    /// </summary>
    public sealed class KitEditorScreen : MenuScreenBase
    {
        private const int PatternColumns = 3;
        private const float PanelX = 1390f, PanelWidth = 940f, PatternTop = 825f, PatternRowStep = 73f, PatternStep = 302f;
        private const float SwatchSize = 52f, SwatchStep = 63f, SwatchBorder = 10f, SwatchRim = 4f;
        private const float RowTop = 583f, RowStep = 125f;
        private const int Rows = 4;
        private const int ShowroomIndex = 7;

        private readonly KitShowroom _showroom;
        private readonly UiButton[] _patterns = new UiButton[6];
        private readonly UiButton[,] _swatches = new UiButton[Rows, 14];
        private readonly Image[] _marks = new Image[Rows];
        private readonly UiButton _back, _save, _reset, _photos;
        private readonly GameObject _photoView;
        private readonly RawImage _photoHome, _photoAway;
        private readonly Text _photoHomeLabel, _photoAwayLabel, _photoMissing;
        private readonly Text _team;
        private TeamDefinition _target;
        private KitData _kit = KitData.Default();

        /// <summary>La pantalla pidió volver (guardando o no).</summary>
        public bool Done { get; private set; }

        /// <summary>Crea la pantalla (oculta).</summary>
        public KitEditorScreen(Transform parent, PointerInput pointers) : base(parent, pointers, "EditorEquipacionUI")
        {
            Title(Locale.Get("kit.title"), Locale.Get("kit.subtitle"));
            _team = UiKit.Label(Root, "Club", new Vector2(1390f, 940f), new Vector2(900f, 50f), string.Empty, 34, UiTheme.Text, TextAnchor.MiddleRight);
            UiTheme.Frame(Root, "MarcoJugador", new Vector2(480f, 520f), new Vector2(620f, 780f));
            _showroom = new KitShowroom(Root, new Vector2(480f, 520f), new Vector2(460f, 740f), ShowroomIndex, 160f);

            UiTheme.Frame(Root, "MarcoPatron", new Vector2(PanelX, 795f), new Vector2(PanelWidth, 230f));
            UiKit.Label(Root, "TituloPatron", new Vector2(PanelX, 880f), new Vector2(900f, 34f), Locale.Get("kit.pattern"), 24, UiTheme.TextDim);
            for (int i = 0; i < _patterns.Length; i++)
            {
                var center = new Vector2(PanelX + (i % PatternColumns - (PatternColumns - 1) * 0.5f) * PatternStep, PatternTop - (i / PatternColumns) * PatternRowStep);
                _patterns[i] = UiKit.Button(Root, "Patron" + i, center, new Vector2(286f, 60f), Locale.Get("kit.pattern." + i), 22, UiTheme.Button);
            }

            UiTheme.Frame(Root, "MarcoColores", new Vector2(PanelX, 395f), new Vector2(PanelWidth, 530f));
            string[] rowKeys = { "kit.row.shirt", "kit.row.secondary", "kit.row.shorts", "kit.row.socks" };
            for (int r = 0; r < Rows; r++)
            {
                float y = RowTop - r * RowStep;
                UiKit.Label(Root, "TituloFila" + r, new Vector2(PanelX, y + 50f), new Vector2(900f, 30f), Locale.Get(rowKeys[r]), 22, UiTheme.TextDim);
                _marks[r] = UiKit.Panel(Root, "Marca" + r, Vector2.zero, new Vector2(SwatchSize + SwatchBorder, SwatchSize + SwatchBorder), UiTheme.Accent, true);
                for (int c = 0; c < KitPalette.Swatches.Length; c++)
                {
                    ColorUtility.TryParseHtmlString(KitPalette.Swatches[c], out Color color);
                    var at = new Vector2(PanelX + (c - (KitPalette.Swatches.Length - 1) * 0.5f) * SwatchStep, y);
                    UiKit.Panel(Root, "Aro" + r + "_" + c, at, new Vector2(SwatchSize, SwatchSize), UiTheme.Line, true); // aro claro: el negro no se pierde en el fondo
                    _swatches[r, c] = UiKit.Button(Root, "Muestra" + r + "_" + c, at, new Vector2(SwatchSize - SwatchRim, SwatchSize - SwatchRim), string.Empty, 10, color, true);
                }
            }

            _back = UiKit.Button(Root, "Atras", new Vector2(220f, 60f), new Vector2(300f, 84f), Locale.Get("kit.back"), 36, UiTheme.Button);
            _reset = UiKit.Button(Root, "Restaurar", new Vector2(960f, 60f), new Vector2(420f, 84f), Locale.Get("kit.reset"), 30, UiTheme.Button);
            _save = UiKit.Button(Root, "Guardar", new Vector2(1680f, 60f), new Vector2(400f, 84f), Locale.Get("kit.save"), 38, UiTheme.AccentDark);
            _photos = UiKit.Button(Root, "CamisetaReal", new Vector2(560f, 60f), new Vector2(340f, 84f), Locale.Get("kit.real"), 26, UiTheme.Button);

            // Fotos de las camisetas reales (referencia): velo con las dos equipaciones; un toque lo cierra.
            _photoView = CareerPage.CreateGroup(Root, "FotosCamiseta").gameObject;
            Transform v = _photoView.transform;
            UiKit.Panel(v, "Velo", UiKit.Reference * 0.5f, UiKit.FullScreenSize, new Color(0f, 0f, 0f, 0.88f));
            _photoHome = NewPhoto(v, "FotoTitular", new Vector2(600f, 540f));
            _photoAway = NewPhoto(v, "FotoSuplente", new Vector2(1320f, 540f));
            _photoHomeLabel = UiKit.Label(v, "TextoTitular", new Vector2(600f, 130f), new Vector2(600f, 50f), Locale.Get("kit.real_home"), 32, UiTheme.Text);
            _photoAwayLabel = UiKit.Label(v, "TextoSuplente", new Vector2(1320f, 130f), new Vector2(600f, 50f), Locale.Get("kit.real_away"), 32, UiTheme.Text);
            _photoMissing = UiKit.Label(v, "SinFoto", new Vector2(960f, 540f), new Vector2(1200f, 60f), Locale.Get("kit.real_none"), 30, UiTheme.TextDim);
            UiKit.Label(v, "Cerrar", new Vector2(960f, 60f), new Vector2(1200f, 40f), Locale.Get("kit.real_close"), 24, UiTheme.TextDim);
            _photoView.SetActive(false);
        }

        private static RawImage NewPhoto(Transform parent, string name, Vector2 center)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(560f, 700f);
            rect.anchoredPosition = center;
            var image = go.AddComponent<RawImage>();
            image.raycastTarget = false;
            return image;
        }

        private void ShowPhotos()
        {
            Texture home = KitPhotoLibrary.Find(_target, false), away = KitPhotoLibrary.Find(_target, true);
            Place(_photoHome, _photoHomeLabel, home);
            Place(_photoAway, _photoAwayLabel, away);
            _photoMissing.gameObject.SetActive(home == null && away == null);
            _photoView.SetActive(true);
        }

        private static void Place(RawImage image, Text label, Texture texture)
        {
            image.gameObject.SetActive(texture != null);
            label.gameObject.SetActive(texture != null);
            if (texture == null)
            {
                return;
            }

            image.texture = texture;
            float aspect = texture.height > 0 ? (float)texture.width / texture.height : 1f;
            ((RectTransform)image.transform).sizeDelta = aspect >= 560f / 700f ? new Vector2(560f, 560f / aspect) : new Vector2(700f * aspect, 700f); // cabe en 560 × 700 sin deformarse
        }

        /// <summary>Abre el editor con la camiseta CASA de un club.</summary>
        /// <param name="team">Club a editar.</param>
        public void Show(TeamDefinition team)
        {
            _target = team;
            _kit = KitData.FromDefinition(team.Home);
            Done = false;
            base.Show();
            _showroom.SetVisible(true);
            _photoView.SetActive(false);
            _photos.SetVisible(true);
            Refresh();
        }

        /// <inheritdoc />
        public override void Hide()
        {
            base.Hide();
            _showroom?.SetVisible(false);
        }

        private string[] Colors => new[] { _kit.primaryColorHex, _kit.secondaryColorHex, _kit.shortsColorHex, _kit.socksColorHex };

        private void SetColor(int row, string hex)
        {
            switch (row)
            {
                case 0: _kit.primaryColorHex = hex; break;
                case 1: _kit.secondaryColorHex = hex; _kit.trimColorHex = hex; break;
                case 2: _kit.shortsColorHex = hex; break;
                default: _kit.socksColorHex = hex; break;
            }
        }

        private void Refresh()
        {
            _team.text = _target != null ? TeamCatalog.ScoreboardName(_target) : string.Empty;
            int pattern = (int)_kit.Pattern;
            for (int i = 0; i < _patterns.Length; i++)
            {
                bool on = i == pattern;
                _patterns[i].Background.color = on ? UiTheme.Selected : UiTheme.Button;
                _patterns[i].Label.color = on ? UiTheme.AccentText : UiTheme.Text;
            }

            string[] current = Colors;
            for (int r = 0; r < Rows; r++)
            {
                int match = System.Array.FindIndex(KitPalette.Swatches, s => string.Equals(s, current[r], System.StringComparison.OrdinalIgnoreCase));
                _marks[r].gameObject.SetActive(match >= 0);
                if (match >= 0)
                {
                    ((RectTransform)_marks[r].transform).anchoredPosition = _swatches[r, match].Center;
                }
            }

            KitColors edited = KitColors.From(_kit.ToDefinition());
            _showroom.SetKit(ChestCrests.Wear(edited, _target, edited)); // es la titular: el escudo dibujado cambia con sus colores
        }

        /// <summary>Procesa los toques y gira la vitrina; llamar una vez por fotograma.</summary>
        public void Update()
        {
            Done = false;
            _showroom.Update(Time.unscaledDeltaTime);
            if (_photoView.activeSelf)
            {
                if (BackKey || Taps(out Vector2[] _) > 0)
                {
                    _photoView.SetActive(false); // cualquier toque cierra las fotos
                }

                return;
            }

            if (BackKey)
            {
                Done = true;
                return;
            }

            int n = Taps(out Vector2[] taps);
            for (int t = 0; t < n; t++)
            {
                Vector2 p = taps[t];
                if (_back.Contains(p)) { Done = true; return; }
                if (_photos.Contains(p)) { ShowPhotos(); return; }
                if (_save.Contains(p))
                {
                    KitStore.Save(_target, _kit.ToDefinition());
                    Done = true;
                    return;
                }

                if (_reset.Contains(p))
                {
                    KitStore.Reset(_target);
                    _kit = KitData.FromDefinition(_target.Home);
                }

                for (int i = 0; i < _patterns.Length; i++)
                {
                    if (_patterns[i].Contains(p)) { _kit.patternId = KitPatterns.Names[i]; }
                }

                for (int r = 0; r < Rows; r++)
                {
                    for (int c = 0; c < KitPalette.Swatches.Length; c++)
                    {
                        if (_swatches[r, c].Contains(p)) { SetColor(r, KitPalette.Swatches[c]); }
                    }
                }

                Refresh();
            }
        }
    }
}

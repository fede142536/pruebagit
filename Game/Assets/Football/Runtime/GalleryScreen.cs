using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Football.Core.Data;
using Football.Core.Domain;

namespace Football.Game
{
    /// <summary>Qué pidió la galería en este fotograma.</summary>
    public enum GalleryAction
    {
        /// <summary>Nada.</summary>
        None,
        /// <summary>Volver al menú principal.</summary>
        Back,
        /// <summary>Abrir un partido de vista táctica con el estadio armado en <see cref="GalleryScreen.StadiumPreview"/>.</summary>
        ViewStadium
    }

    /// <summary>
    /// Galería de calidad: una sección para revisar cómo quedan las mejoras visuales sin jugar un partido. Siete pestañas: jugadores (3D, con peinado, rostro, piel, botines, vista y
    /// cuerpo de calidad alta o baja), escudos (todos los clubes; en naranja los que no tienen imagen), camisetas digitales (titular y suplente de cada club), estadios y público
    /// (arman un estadio con anillos, obra, clima y ocupación y lo abren en un partido de vista táctica), cuerpo técnico y árbitros (figuras 3D). Sin lógica de juego.
    /// </summary>
    public sealed class GalleryScreen : MenuScreenBase
    {
        private enum Tab { Players, Crests, Kits, Stadiums, Crowd, Staff, Referees }

        private sealed class Row
        {
            public UiButton Prev, Next;
            public Text Text;
            public Func<string> Describe;
            public Action<int> Step;
        }

        private sealed class CrestCell
        {
            public GameObject Root;
            public ClubCrest Crest;
            public Text Name, Source;
        }

        private sealed class KitCell
        {
            public GameObject Root;
            public KitPreview Home, Away;
            public Text Name;
        }

        private const int TabCount = 7;
        private const float TabY = 880f, TabW = 246f, TabH = 72f, TabStep = 258f, TabLeft = 135f;
        private const float RowTop = 790f, RowStep = 60f, RowH = 52f, ArrowW = 66f, LabelW = 430f, LeftX = 120f;
        private const int CrestCols = 8, CrestRows = 4, KitCols = 4, KitRows = 2;
        private const float CrestLeft = 150f, CrestStepX = 231f, CrestTop = 705f, CrestStepY = 160f, CrestSize = 96f;
        private const float KitLeft = 260f, KitStepX = 470f, KitTop = 620f, KitStepY = 290f, KitScale = 0.62f, KitSpread = 175f;
        private const float ShowroomX = 1400f, ShowroomY = 470f;
        private const float FrontHeading = -90f, BackHeading = 90f;      // grados del motor: de frente a la cámara y de espalda
        private const string SampleName = "Fernandez";
        private const int SampleNumber = 10;
        private static readonly float[] Attendances = { 0.1f, 0.4f, 0.7f, 1f };
        private static readonly Color Black = new Color(0.07f, 0.07f, 0.08f);
        private static readonly Color[] RefereeShirts =
        {
            new Color(0.07f, 0.07f, 0.08f), new Color(0.96f, 0.84f, 0.14f), new Color(0.84f, 0.12f, 0.14f), new Color(0.38f, 0.86f, 0.24f), new Color(0.14f, 0.4f, 0.86f)
        };

        private readonly GameObject[] _pages = new GameObject[TabCount];
        private readonly List<Row>[] _rows = new List<Row>[TabCount];
        private readonly UiButton[] _tabButtons = new UiButton[TabCount];
        private readonly UiButton _back, _pagePrev, _pageNext, _viewMatch;
        private readonly Text _pageLabel, _info, _note;
        private readonly KitShowroom _player, _staff, _referee;
        private readonly CrestCell[] _crestCells = new CrestCell[CrestCols * CrestRows];
        private readonly KitCell[] _kitCells = new KitCell[KitCols * KitRows];
        private readonly string[] _tabNames, _hairStyles, _facial, _boots, _views, _bodies, _outfits, _referees, _kitNames, _yesNo, _attendanceNames, _weather;
        private Tab _tab;
        private int _crestPage, _kitPage;

        // Estado de los selectores.
        private int _club, _hairStyle, _hairColor, _face, _facialHair, _skin, _boot, _view;
        private bool _away, _keeper, _highBody = true;
        private int _avatar, _staffClub, _staffView;
        private ManagerOutfit _outfit = ManagerOutfit.Suit;
        private int _refKit, _refView, _refFace;
        private int _tiers = StadiumLook.MaxTiers, _attendance = 3, _weatherIndex;
        private bool _work;
        private bool _built;
        private bool _originalHighBody;

        /// <summary>Acción pedida en este fotograma.</summary>
        public GalleryAction Action { get; private set; }

        /// <summary>Estadio armado en las pestañas Estadios y Público (para abrirlo en un partido).</summary>
        public StadiumLook StadiumPreview => new StadiumLook
        {
            Attendance = Attendances[_attendance], Tiers = _tiers, StandsWork = _work, Weather = (MatchWeather)_weatherIndex
        };

        /// <summary>Crea la galería.</summary>
        public GalleryScreen(Transform parent, PointerInput pointers) : base(parent, pointers, "GaleriaUI")
        {
            Title(Locale.Get("gal.title"), Locale.Get("gal.subtitle"));
            _tabNames = Locale.Many("gal.tab", TabCount);
            _hairStyles = Locale.Many("gal.hairstyle", MatchView.HairStyles);
            _facial = Locale.Many("gal.facial", 3);
            _boots = Locale.Many("gal.boots", MatchView.BootColors.Length);
            _views = Locale.Many("gal.view", 3);
            _bodies = Locale.Many("gal.body", 2);
            _outfits = Locale.Many("gal.outfit", 2);
            _referees = Locale.Many("gal.ref", RefereeShirts.Length);
            _kitNames = Locale.Many("gal.kit", 2);
            _yesNo = Locale.Many("gal.yesno", 2);
            _attendanceNames = Locale.Many("gal.attendance", Attendances.Length);
            _weather = Locale.Many("weather", 3);

            for (int i = 0; i < TabCount; i++)
            {
                _pages[i] = new GameObject("Pestana" + i, typeof(RectTransform));
                _pages[i].transform.SetParent(Root, false);
                var rect = (RectTransform)_pages[i].transform;
                rect.anchorMin = rect.anchorMax = Vector2.zero;
                rect.anchoredPosition = Vector2.zero;
                rect.sizeDelta = Vector2.zero;
                _rows[i] = new List<Row>();
                _tabButtons[i] = UiKit.Button(Root, "Tab" + i, new Vector2(TabLeft + i * TabStep, TabY), new Vector2(TabW, TabH), _tabNames[i], 28, UiTheme.Button);
            }

            _back = UiKit.Button(Root, "Atras", new Vector2(220f, 60f), new Vector2(300f, 84f), Locale.Get("common.back"), 36, UiTheme.Button);
            _pagePrev = UiKit.Button(Root, "PaginaAnterior", new Vector2(1520f, 60f), new Vector2(130f, 84f), "<", 44, UiTheme.Button);
            _pageNext = UiKit.Button(Root, "PaginaSiguiente", new Vector2(1820f, 60f), new Vector2(130f, 84f), ">", 44, UiTheme.Button);
            _pageLabel = UiKit.Label(Root, "Pagina", new Vector2(1670f, 60f), new Vector2(170f, 84f), string.Empty, 26, UiTheme.TextDim);
            _info = UiKit.Label(Root, "Info", new Vector2(960f, 800f), new Vector2(1760f, 60f), string.Empty, 28, UiTheme.Body);
            _note = UiKit.Label(Root, "Nota", new Vector2(ShowroomX, 130f), new Vector2(760f, 110f), string.Empty, 26, UiTheme.Warning);
            _viewMatch = UiKit.Button(Root, "VerPartido", new Vector2(ShowroomX, 330f), new Vector2(620f, 110f), Locale.Get("gal.viewmatch"), 40, UiTheme.Accent);
            _viewMatch.Label.color = UiTheme.OnAccent;

            _player = new KitShowroom(_pages[(int)Tab.Players].transform, new Vector2(ShowroomX, ShowroomY), new Vector2(520f, 700f), 10, FrontHeading);
            _staff = new KitShowroom(_pages[(int)Tab.Staff].transform, new Vector2(ShowroomX, ShowroomY), new Vector2(520f, 700f), 11, FrontHeading, true);
            _referee = new KitShowroom(_pages[(int)Tab.Referees].transform, new Vector2(ShowroomX, ShowroomY), new Vector2(520f, 700f), 12, FrontHeading, true);

            BuildPlayerRows();
            BuildStadiumRows();
            BuildStaffRows();
            BuildRefereeRows();
            BuildCrestCells();
            BuildKitCells();
        }

        // ---- armado de las pestañas ----

        private Row AddRow(Tab tab, Func<string> describe, Action<int> step)
        {
            int index = _rows[(int)tab].Count;
            float y = RowTop - index * RowStep;
            Transform page = _pages[(int)tab].transform;
            var row = new Row
            {
                Describe = describe,
                Step = step,
                Prev = UiKit.Button(page, "Anterior", new Vector2(LeftX, y), new Vector2(ArrowW, RowH), "<", 34, UiTheme.Button),
                Next = UiKit.Button(page, "Siguiente", new Vector2(LeftX + ArrowW + LabelW + 10f, y), new Vector2(ArrowW, RowH), ">", 34, UiTheme.Button),
                Text = UiKit.Label(page, "Valor", new Vector2(LeftX + ArrowW * 0.5f + LabelW * 0.5f + 5f, y), new Vector2(LabelW, RowH), string.Empty, 28, UiTheme.Text)
            };
            _rows[(int)tab].Add(row);
            return row;
        }

        private static int Wrap(int value, int count) => ((value % count) + count) % count;

        private string Format(string key, string value) => string.Format(Locale.Get(key), value);

        private void BuildPlayerRows()
        {
            TeamDefinition[] teams = TeamCatalog.AllTeams;
            AddRow(Tab.Players, () => Format("gal.row.club", TeamCatalog.ScoreboardName(teams[_club])), d => { _club = Wrap(_club + d, teams.Length); RebuildPlayer(); });
            AddRow(Tab.Players, () => Format("gal.row.kit", _kitNames[_away ? 1 : 0]), d => { _away = !_away; RebuildPlayer(); });
            AddRow(Tab.Players, () => Format("gal.row.hairstyle", _hairStyles[_hairStyle]), d => { _hairStyle = Wrap(_hairStyle + d, MatchView.HairStyles); RebuildPlayer(); });
            AddRow(Tab.Players, () => Format("gal.row.haircolor", (_hairColor + 1).ToString()), d => { _hairColor = Wrap(_hairColor + d, MatchView.HairColors.Length); RebuildPlayer(); });
            AddRow(Tab.Players, () => Format("gal.row.face", (_face + 1).ToString()), d => { _face = Wrap(_face + d, FaceAtlas.Variants); RebuildPlayer(); });
            AddRow(Tab.Players, () => Format("gal.row.facial", _facial[_facialHair]), d => { _facialHair = Wrap(_facialHair + d, 3); RebuildPlayer(); });
            AddRow(Tab.Players, () => Format("gal.row.skin", (_skin + 1).ToString()), d => { _skin = Wrap(_skin + d, MatchView.SkinTones.Length); RebuildPlayer(); });
            AddRow(Tab.Players, () => Format("gal.row.boots", _boots[_boot]), d => { _boot = Wrap(_boot + d, MatchView.BootColors.Length); RebuildPlayer(); });
            AddRow(Tab.Players, () => Format("gal.row.keeper", _yesNo[_keeper ? 1 : 0]), d => { _keeper = !_keeper; RebuildPlayer(); });
            AddRow(Tab.Players, () => Format("gal.row.view", _views[_view]), d => { _view = Wrap(_view + d, 3); ApplyView(_player, _view); });
            AddRow(Tab.Players, () => Format("gal.row.body", _bodies[_highBody ? 0 : 1]), d => { _highBody = !_highBody; SettingsCatalog.SetImportedBody(_highBody); RebuildAll(); });
        }

        private void BuildStadiumRows()
        {
            AddRow(Tab.Stadiums, () => Format("gal.row.tiers", _tiers.ToString()), d => _tiers = Mathf.Clamp(_tiers + d, 1, StadiumLook.MaxTiers));
            AddRow(Tab.Stadiums, () => Format("gal.row.work", _yesNo[_work ? 1 : 0]), d => _work = !_work);
            AddRow(Tab.Stadiums, () => Format("gal.row.weather", _weather[_weatherIndex]), d => _weatherIndex = Wrap(_weatherIndex + d, 3));
            AddRow(Tab.Crowd, () => Format("gal.row.attendance", _attendanceNames[_attendance]), d => _attendance = Wrap(_attendance + d, Attendances.Length));
            AddRow(Tab.Crowd, () => Format("gal.row.tiers", _tiers.ToString()), d => _tiers = Mathf.Clamp(_tiers + d, 1, StadiumLook.MaxTiers));
            AddRow(Tab.Crowd, () => Format("gal.row.weather", _weather[_weatherIndex]), d => _weatherIndex = Wrap(_weatherIndex + d, 3));
        }

        private void BuildStaffRows()
        {
            TeamDefinition[] teams = TeamCatalog.AllTeams;
            AddRow(Tab.Staff, () => Format("gal.row.avatar", (_avatar + 1).ToString()), d => { _avatar = Wrap(_avatar + d, ManagerLooks.Count); RebuildStaff(); });
            AddRow(Tab.Staff, () => Format("gal.row.outfit", _outfits[_outfit == ManagerOutfit.Suit ? 0 : 1]), d => { _outfit = _outfit == ManagerOutfit.Suit ? ManagerOutfit.Tracksuit : ManagerOutfit.Suit; RebuildStaff(); });
            AddRow(Tab.Staff, () => Format("gal.row.club", TeamCatalog.ScoreboardName(teams[_staffClub])), d => { _staffClub = Wrap(_staffClub + d, teams.Length); RebuildStaff(); });
            AddRow(Tab.Staff, () => Format("gal.row.view", _views[_staffView]), d => { _staffView = Wrap(_staffView + d, 3); ApplyView(_staff, _staffView); });
        }

        private void BuildRefereeRows()
        {
            AddRow(Tab.Referees, () => Format("gal.row.refkit", _referees[_refKit]), d => { _refKit = Wrap(_refKit + d, RefereeShirts.Length); RebuildReferee(); });
            AddRow(Tab.Referees, () => Format("gal.row.face", (_refFace + 1).ToString()), d => { _refFace = Wrap(_refFace + d, FaceAtlas.Variants); RebuildReferee(); });
            AddRow(Tab.Referees, () => Format("gal.row.view", _views[_refView]), d => { _refView = Wrap(_refView + d, 3); ApplyView(_referee, _refView); });
        }

        private void BuildCrestCells()
        {
            Transform page = _pages[(int)Tab.Crests].transform;
            for (int i = 0; i < _crestCells.Length; i++)
            {
                float x = CrestLeft + (i % CrestCols) * CrestStepX, y = CrestTop - (i / CrestCols) * CrestStepY;
                var root = new GameObject("Escudo" + i, typeof(RectTransform));
                root.transform.SetParent(page, false);
                var rect = (RectTransform)root.transform;
                rect.anchorMin = rect.anchorMax = Vector2.zero;
                rect.anchoredPosition = new Vector2(x, y);
                rect.sizeDelta = Vector2.zero;
                _crestCells[i] = new CrestCell
                {
                    Root = root,
                    Crest = new ClubCrest(root.transform, Vector2.zero, CrestSize),
                    Name = UiKit.Label(root.transform, "Nombre", new Vector2(0f, -CrestSize * 0.5f - 22f), new Vector2(CrestStepX - 10f, 34f), string.Empty, 24, UiTheme.Text),
                    Source = UiKit.Label(root.transform, "Origen", new Vector2(0f, -CrestSize * 0.5f - 52f), new Vector2(CrestStepX - 10f, 28f), string.Empty, 20, UiTheme.TextDim)
                };
            }
        }

        private void BuildKitCells()
        {
            Transform page = _pages[(int)Tab.Kits].transform;
            for (int i = 0; i < _kitCells.Length; i++)
            {
                float x = KitLeft + (i % KitCols) * KitStepX, y = KitTop - (i / KitCols) * KitStepY;
                var root = new GameObject("Camisetas" + i, typeof(RectTransform));
                root.transform.SetParent(page, false);
                var rect = (RectTransform)root.transform;
                rect.anchorMin = rect.anchorMax = Vector2.zero;
                rect.anchoredPosition = new Vector2(x, y);
                rect.sizeDelta = Vector2.zero;
                var scaled = new GameObject("Escala", typeof(RectTransform));
                scaled.transform.SetParent(root.transform, false);
                var scaledRect = (RectTransform)scaled.transform;
                scaledRect.anchorMin = scaledRect.anchorMax = Vector2.zero;
                scaledRect.anchoredPosition = Vector2.zero;
                scaledRect.sizeDelta = Vector2.zero;
                scaledRect.localScale = new Vector3(KitScale, KitScale, 1f);
                _kitCells[i] = new KitCell
                {
                    Root = root,
                    Home = new KitPreview(scaled.transform, new Vector2(-KitSpread, 0f)),
                    Away = new KitPreview(scaled.transform, new Vector2(KitSpread, 0f)),
                    Name = UiKit.Label(root.transform, "Nombre", new Vector2(0f, -150f), new Vector2(KitStepX - 20f, 40f), string.Empty, 26, UiTheme.Text)
                };
            }
        }

        // ---- contenido ----

        private void RebuildAll()
        {
            RebuildPlayer();
            RebuildStaff();
            RebuildReferee();
        }

        private void RebuildPlayer()
        {
            TeamDefinition team = TeamCatalog.AllTeams[_club];
            KitColors kit = KitColors.From(_away ? team.Away : team.Home);
            Color gloves = new Color(0.95f, 0.9f, 0.2f);
            if (_keeper)
            {
                Color gk = new Color(0.55f, 0.85f, 0.15f);
                kit = new KitColors { Shirt = gk, Secondary = gk, Shorts = Black, Socks = gk, Pattern = KitPattern.Solid };
            }

            PlayerNames.Reset();
            int slot = PlayerNames.Register(SampleName);
            PlayerNames.Publish();
            _player.SetLook(new PlayerLook
            {
                Shirt = kit.Shirt, Secondary = kit.Secondary, Pattern = kit.Pattern, Shorts = kit.Shorts, Socks = kit.Socks,
                Skin = MatchView.SkinTones[_skin], Hair = MatchView.HairColors[_hairColor], Boots = MatchView.BootColors[_boot],
                HairStyle = _hairStyle, FacialHair = _facialHair, FaceVariant = _face, Number = SampleNumber, NameSlot = slot,
                Crest = (int)kit.Pattern % PlayerAtlasData.CrestCount, Keeper = _keeper, Gloves = gloves
            });
            ApplyView(_player, _view);
        }

        private void RebuildStaff()
        {
            TeamDefinition team = TeamCatalog.AllTeams[_staffClub];
            PlayerLook look = ManagerLooks.Look(_avatar, _outfit, KitColors.From(team.Home));
            look.FaceVariant = _avatar % FaceAtlas.Variants;
            _staff.SetLook(look);
            ApplyView(_staff, _staffView);
        }

        private void RebuildReferee()
        {
            Color shirt = RefereeShirts[_refKit];
            bool dark = shirt.grayscale < 0.3f;
            Color trim = dark ? new Color(0.96f, 0.84f, 0.14f) : Black;
            PlayerNames.Reset();
            PlayerNames.Publish();
            _referee.SetLook(new PlayerLook
            {
                Shirt = shirt, Secondary = trim, Pattern = KitPattern.Solid, Shorts = Black, Socks = dark ? Black : shirt,
                Skin = MatchView.SkinTones[(_refFace * 2 + 1) % MatchView.SkinTones.Length], Hair = Black, Boots = Black, HairStyle = _refFace % 3, FaceVariant = _refFace
            });
            ApplyView(_referee, _refView);
        }

        private static void ApplyView(KitShowroom showroom, int view)
        {
            showroom.SetFixedHeading(view != 0, view == 1 ? FrontHeading : BackHeading);
        }

        private void SelectTab(Tab tab)
        {
            _tab = tab;
            for (int i = 0; i < TabCount; i++)
            {
                _pages[i].SetActive(i == (int)tab);
                _tabButtons[i].Background.color = i == (int)tab ? UiTheme.Selected : UiTheme.Button;
            }

            _player.SetVisible(tab == Tab.Players);
            _staff.SetVisible(tab == Tab.Staff);
            _referee.SetVisible(tab == Tab.Referees);
            if (!_built)
            {
                _built = true;
                RebuildAll();
            }

            bool grid = tab == Tab.Crests || tab == Tab.Kits;
            bool stadium = tab == Tab.Stadiums || tab == Tab.Crowd;
            _pagePrev.SetVisible(grid);
            _pageNext.SetVisible(grid);
            _pageLabel.gameObject.SetActive(grid);
            _viewMatch.SetVisible(stadium);
            _info.gameObject.SetActive(grid || stadium);
            _note.gameObject.SetActive(tab == Tab.Referees || tab == Tab.Staff || stadium);
            _note.text = tab == Tab.Referees ? Locale.Get("gal.note.referees") : tab == Tab.Staff ? Locale.Get("gal.note.staff") : stadium ? Locale.Get("gal.note.stadium") : string.Empty;
            if (tab == Tab.Crests)
            {
                FillCrests();
            }
            else if (tab == Tab.Kits)
            {
                FillKits();
            }
            else if (stadium)
            {
                _info.text = Locale.Get(tab == Tab.Stadiums ? "gal.info.stadiums" : "gal.info.crowd");
            }
        }

        private void FillCrests()
        {
            TeamDefinition[] all = TeamCatalog.AllTeams;
            int pages = Mathf.Max(1, Mathf.CeilToInt(all.Length / (float)_crestCells.Length));
            _crestPage = Wrap(_crestPage, pages);
            int real = 0;
            for (int i = 0; i < all.Length; i++)
            {
                if (CrestLibrary.Find(all[i]) != null)
                {
                    real++;
                }
            }

            for (int i = 0; i < _crestCells.Length; i++)
            {
                int index = _crestPage * _crestCells.Length + i;
                CrestCell cell = _crestCells[i];
                cell.Root.SetActive(index < all.Length);
                if (index >= all.Length)
                {
                    continue;
                }

                cell.Crest.Set(all[index]);
                bool hasImage = CrestLibrary.Find(all[index]) != null;
                cell.Name.text = TeamCatalog.ScoreboardName(all[index]);
                cell.Source.text = Locale.Get(hasImage ? "gal.crest.real" : "gal.crest.drawn");
                cell.Source.color = hasImage ? UiTheme.AccentText : UiTheme.Warning;
            }

            _info.text = string.Format(Locale.Get("gal.info.crests"), real, all.Length);
            _pageLabel.text = string.Format(Locale.Get("gal.page"), _crestPage + 1, pages);
        }

        private void FillKits()
        {
            TeamDefinition[] all = TeamCatalog.AllTeams;
            int pages = Mathf.Max(1, Mathf.CeilToInt(all.Length / (float)_kitCells.Length));
            _kitPage = Wrap(_kitPage, pages);
            for (int i = 0; i < _kitCells.Length; i++)
            {
                int index = _kitPage * _kitCells.Length + i;
                KitCell cell = _kitCells[i];
                cell.Root.SetActive(index < all.Length);
                if (index >= all.Length)
                {
                    continue;
                }

                TeamDefinition team = all[index];
                cell.Home.Set(KitColors.From(team.Home), team);
                cell.Away.Set(KitColors.From(team.Away), team);
                cell.Name.text = TeamCatalog.ScoreboardName(team);
            }

            _info.text = Locale.Get("gal.info.kits");
            _pageLabel.text = string.Format(Locale.Get("gal.page"), _kitPage + 1, pages);
        }

        private void RefreshRows()
        {
            foreach (Row row in _rows[(int)_tab])
            {
                row.Text.text = row.Describe();
            }
        }

        // ---- ciclo de vida ----

        /// <inheritdoc />
        public override void Show()
        {
            Action = GalleryAction.None;
            _highBody = _originalHighBody = HumanoidBody.Current != null;
            base.Show();
            _built = false;
            SelectTab(_tab);
            RefreshRows();
        }

        /// <inheritdoc />
        public override void Hide()
        {
            base.Hide();
            if (_highBody != _originalHighBody)
            {
                SettingsCatalog.SetImportedBody(_originalHighBody); // al salir, el cuerpo vuelve a ser el que corresponde a la calidad gráfica elegida
                _highBody = _originalHighBody;
            }

            _player.SetVisible(false);
            _staff.SetVisible(false);
            _referee.SetVisible(false);
        }

        /// <summary>Procesa los toques y gira las figuras 3D.</summary>
        /// <param name="deltaTime">Tiempo del fotograma (s).</param>
        public void Update(float deltaTime)
        {
            _player.Update(deltaTime);
            _staff.Update(deltaTime);
            _referee.Update(deltaTime);
            Action = BackKey ? GalleryAction.Back : GalleryAction.None;
            int n = Taps(out Vector2[] taps);
            for (int t = 0; t < n; t++)
            {
                Vector2 p = taps[t];
                if (_back.Contains(p))
                {
                    Action = GalleryAction.Back;
                    continue;
                }

                for (int i = 0; i < TabCount; i++)
                {
                    if (_tabButtons[i].Contains(p))
                    {
                        SelectTab((Tab)i);
                    }
                }

                if (_tab == Tab.Crests || _tab == Tab.Kits)
                {
                    int step = _pagePrev.Contains(p) ? -1 : _pageNext.Contains(p) ? 1 : 0;
                    if (step != 0)
                    {
                        if (_tab == Tab.Crests)
                        {
                            _crestPage += step;
                            FillCrests();
                        }
                        else
                        {
                            _kitPage += step;
                            FillKits();
                        }
                    }
                }

                if ((_tab == Tab.Stadiums || _tab == Tab.Crowd) && _viewMatch.Contains(p))
                {
                    Action = GalleryAction.ViewStadium;
                }

                foreach (Row row in _rows[(int)_tab])
                {
                    if (row.Prev.Contains(p))
                    {
                        row.Step(-1);
                    }
                    else if (row.Next.Contains(p))
                    {
                        row.Step(1);
                    }
                }
            }

            RefreshRows();
        }
    }
}

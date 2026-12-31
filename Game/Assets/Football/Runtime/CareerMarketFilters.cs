using System;
using System.Collections.Generic;
using System.Linq;
using Football.Core.Career;
using Football.Core.Domain;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Primera página del mercado: a quién se busca. Liga o copa, equipo, puesto, rango de edad, rango de media, nombre y si solo interesan los libres. Muestra al momento
    /// cuántos jugadores cumplen, el libro de pases y el cupo de extranjeros; la lista se abre recién cuando el usuario la pide (D-259).
    /// </summary>
    public sealed class CareerMarketFilters
    {
        /// <summary>Muestra el cuadro para elegir: título, opciones, la elegida y qué hacer con la nueva.</summary>
        public delegate void OpenPicker(string title, string[] options, int picked, Action<int> chosen);

        private const int LowestAge = 15, HighestAge = 45, LowestRating = 1, HighestRating = 99;
        private const int MaxNameLength = 20;
        private const float CaretBlinkSeconds = 0.5f;
        private const float LabelX = 165f, LabelWidth = 190f, FieldX = 735f, FieldWidth = 930f, FieldHeight = 80f;
        private static readonly (int Min, int Max)[] AgeRanges = { (LowestAge, HighestAge), (LowestAge, 20), (21, 25), (26, 30), (31, HighestAge) };
        private static readonly (int Min, int Max)[] RatingRanges = { (LowestRating, HighestRating), (LowestRating, 64), (65, 72), (73, 79), (80, HighestRating) };
        private static readonly Position[] Positions =
        {
            Position.Goalkeeper, Position.CenterBack, Position.LeftBack, Position.RightBack, Position.DefensiveMidfielder, Position.CentralMidfielder, Position.AttackingMidfielder,
            Position.LeftMidfielder, Position.RightMidfielder, Position.LeftWinger, Position.RightWinger, Position.Striker
        };

        private readonly GameObject _root;
        private readonly OpenPicker _pick;
        private readonly UiButton _league, _club, _position, _name, _nameClear, _free, _see, _reset, _shortlist, _transfers, _nationality, _availability;
        private readonly RangeRow _age, _rating;
        private readonly Text _count, _countLabel, _window, _quota, _quotaNote;
        private CareerSession _session;
        private TouchScreenKeyboard _keyboard;
        private bool _editing, _caretOn;
        private float _caretTimer;

        /// <summary>Lo que se busca.</summary>
        public MarketQuery Query { get; } = new MarketQuery();

        /// <summary>El usuario pidió ver los jugadores.</summary>
        public Action ResultsRequested;

        /// <summary>El usuario pidió la lista de ojeo.</summary>
        public Action ShortlistRequested;

        /// <summary>El usuario pidió los traspasos (ofertas, transferibles y préstamos).</summary>
        public Action TransfersRequested;

        /// <summary>Está a la vista.</summary>
        public bool Visible => _root.activeSelf;

        /// <summary>Crea la página (oculta).</summary>
        /// <param name="parent">Grupo del mercado.</param>
        /// <param name="pick">Abre el cuadro para elegir.</param>
        public CareerMarketFilters(Transform parent, OpenPicker pick)
        {
            _pick = pick;
            Transform p = CareerPage.CreateGroup(parent, "Filtros");
            _root = p.gameObject;
            UiTheme.Frame(p, "Fondo", new Vector2(640f, 510f), new Vector2(1180f, 930f));
            UiTheme.Heading(p, "Titulo", new Vector2(640f, 932f), new Vector2(1120f, 56f), Locale.Get("market.title"), 36, UiTheme.Accent);
            _league = Field(p, "Liga", 850f, "market.league");
            _club = Field(p, "Equipo", 758f, "market.club");
            _position = Field(p, "Puesto", 666f, "market.position");
            _age = new RangeRow(p, "Edad", 574f, "market.age", AgeRanges, LowestAge, HighestAge);
            _rating = new RangeRow(p, "Media", 404f, "market.rating", RatingRanges, LowestRating, HighestRating);
            _name = Field(p, "Nombre", 234f, "market.name");
            _name.Place(new Vector2(FieldX - 48f, 234f), new Vector2(FieldWidth - 96f, FieldHeight));
            _nameClear = UiKit.Button(p, "NombreBorrar", new Vector2(FieldX + FieldWidth * 0.5f - 40f, 234f), new Vector2(80f, FieldHeight), "X", 30, UiTheme.Button);
            _free = Field(p, "SoloLibres", 128f, "market.free");

            UiTheme.Frame(p, "Resumen", new Vector2(1560f, 510f), new Vector2(620f, 930f));
            _count = UiKit.Label(p, "Cuantos", new Vector2(1560f, 878f), new Vector2(560f, 116f), string.Empty, 96, UiTheme.Text);
            _countLabel = UiKit.Label(p, "CuantosTexto", new Vector2(1560f, 798f), new Vector2(560f, 44f), string.Empty, 27, UiTheme.TextDim);
            _see = UiKit.Button(p, "Ver", new Vector2(1560f, 700f), new Vector2(560f, 116f), Locale.Get("market.see"), 40, UiTheme.AccentDark);
            _reset = UiKit.Button(p, "Limpiar", new Vector2(1560f, 594f), new Vector2(560f, 72f), Locale.Get("market.reset"), 27, UiTheme.Button);
            _window = UiKit.Label(p, "Libro", new Vector2(1560f, 505f), new Vector2(560f, 76f), string.Empty, 27, UiTheme.Gold);
            _quota = UiKit.Label(p, "Cupo", new Vector2(1560f, 432f), new Vector2(560f, 44f), string.Empty, 28, UiTheme.Text);
            _quotaNote = UiKit.Label(p, "CupoAviso", new Vector2(1560f, 392f), new Vector2(540f, 40f), string.Empty, 24, UiTheme.TextDim);
            _nationality = UiKit.Button(p, "Nacionalidad", new Vector2(1560f, 348f), new Vector2(560f, 50f), "", 24, UiTheme.Button);
            _availability = UiKit.Button(p, "Disponibilidad", new Vector2(1560f, 288f), new Vector2(560f, 50f), "", 24, UiTheme.Button);
            _shortlist = UiKit.Button(p, "ListaDeOjeo", new Vector2(1560f, 232f), new Vector2(560f, 54f), string.Empty, 28, UiTheme.Button);
            _transfers = UiKit.Button(p, "Traspasos", new Vector2(1560f, 128f), new Vector2(560f, 80f), Locale.Get("transfers.open"), 28, UiTheme.Button);
            _root.SetActive(false);
        }

        private static UiButton Field(Transform p, string name, float y, string label)
        {
            UiKit.Label(p, name + "Titulo", new Vector2(LabelX, y), new Vector2(LabelWidth, FieldHeight), Locale.Get(label), 27, UiTheme.TextDim, TextAnchor.MiddleLeft);
            return UiKit.Button(p, name, new Vector2(FieldX, y), new Vector2(FieldWidth, FieldHeight), string.Empty, 32, UiTheme.Button);
        }

        /// <summary>La muestra con los filtros como estaban.</summary>
        /// <param name="session">Partida.</param>
        public void Show(CareerSession session)
        {
            _session = session;
            _root.SetActive(true);
            Refresh();
        }

        /// <summary>La oculta y deja de escribir.</summary>
        public void Hide()
        {
            StopEditing();
            _root.SetActive(false);
        }

        /// <summary>Vuelve a escribir los filtros y cuenta los jugadores que cumplen.</summary>
        public void Refresh()
        {
            bool free = Query.FreeAgentsOnly;
            _league.Label.text = free ? "—" : LeagueName(Query.League);
            _club.Label.text = free ? "—" : Query.ClubId == 0 ? Locale.Get("market.all_clubs") : _session.Data.Club(Query.ClubId)?.Name ?? string.Empty;
            _position.Label.text = Query.Position.HasValue ? PositionName(Query.Position.Value) : Locale.Get("market.all_positions");
            Mark(_league, !free && Query.League.Kind != MarketLeagueKind.All);
            Mark(_club, !free && Query.ClubId != 0);
            Mark(_position, Query.Position.HasValue);
            _age.Refresh(Query.MinAge, Query.MaxAge);
            _rating.Refresh(Query.MinRating, Query.MaxRating);
            _free.Label.text = Locale.Get(free ? "market.free_on" : "market.free_off");
            Mark(_free, free);
            _nationality.Label.text = Locale.Get("market.nation") + " · " + (string.IsNullOrEmpty(Query.Nationality) ? Locale.Get("market.nation_all") : Query.Nationality);
            _availability.Label.text = Locale.Get("market.availability") + " · " + Locale.Get("market.available." + Availability);
            Mark(_nationality, !string.IsNullOrEmpty(Query.Nationality));
            Mark(_availability, Availability != 0);
            RefreshName();
            int found = _session.Search(Query).Count;
            _count.text = CareerText.Count(found);
            _countLabel.text = Locale.Get(found == 1 ? "market.count_one" : "market.count");
            _see.SetVisible(found > 0);
            _window.text = CareerText.TransferWindow(_session);
            int foreigners = _session.ForeignCount(_session.Data.UserClubId);
            bool full = _session.HasForeignQuota && foreigners >= _session.MaxForeigners;
            _quota.text = _session.HasForeignQuota ? CareerText.Format("market.quota", foreigners, _session.MaxForeigners) : string.Empty;
            _quota.color = full ? UiTheme.Amber : UiTheme.Text;
            int extra = foreigners - _session.MaxForeigners + 1; // cuántos se tienen que ir para que entre uno
            _quotaNote.text = !full ? string.Empty : extra == 1 ? Locale.Get("market.quota_full") : CareerText.Format("market.quota_over", extra);
            _shortlist.Label.text = CareerText.Format("market.shortlist", _session.Shortlist.Count);
        }

        private void RefreshName()
        {
            bool empty = string.IsNullOrEmpty(Query.Name);
            _name.Label.text = empty && !_editing ? Locale.Get("market.name_any") : Query.Name + (_editing && _caretOn ? "|" : string.Empty);
            _name.Background.color = _editing || !empty ? UiTheme.Selected : UiTheme.Button;
            _nameClear.SetVisible(!empty);
        }

        private static void Mark(UiButton field, bool on) => field.Background.color = on ? UiTheme.Selected : UiTheme.Button;

        /// <summary>Lo que se busca, en una línea (para el encabezado de la lista).</summary>
        public string Summary()
        {
            var parts = new List<string>();
            if (Query.FreeAgentsOnly)
            {
                parts.Add(Locale.Get("market.free"));
            }
            else
            {
                parts.Add(Query.ClubId != 0 ? _session.Data.Club(Query.ClubId)?.Name ?? string.Empty : LeagueName(Query.League));
            }

            if (Query.Position.HasValue)
            {
                parts.Add(PositionName(Query.Position.Value));
            }

            if (Query.MinAge > LowestAge || Query.MaxAge < HighestAge)
            {
                parts.Add(CareerText.Format("market.ages", Query.MinAge, Query.MaxAge));
            }

            if (Query.MinRating > LowestRating || Query.MaxRating < HighestRating)
            {
                parts.Add(CareerText.Format("market.ratings", Query.MinRating, Query.MaxRating));
            }

            if (!string.IsNullOrEmpty(Query.Name))
            {
                parts.Add("«" + Query.Name + "»");
            }

            if (!string.IsNullOrEmpty(Query.Nationality)) parts.Add(Query.Nationality);
            if (Availability != 0) parts.Add(Locale.Get("market.available." + Availability));
            return string.Join("  ·  ", parts);
        }

        /// <summary>Nombre de una liga o copa.</summary>
        /// <param name="league">Liga.</param>
        public static string LeagueName(MarketLeague league) => league.Kind == MarketLeagueKind.Country
            ? CareerText.Format("market.league.Country", TeamCatalog.CountryLabel(league.Country)) : Locale.Get("market.league." + league.Kind);

        /// <summary>Nombre completo de un puesto.</summary>
        /// <param name="position">Puesto.</param>
        public static string PositionName(Position position) => Locale.Get("pos.name." + position);

        /// <summary>Atiende un toque.</summary>
        /// <param name="p">Punto, en las coordenadas del mercado.</param>
        public void Tap(Vector2 p)
        {
            if (_name.Contains(p))
            {
                StartEditing();
                RefreshName();
                return;
            }

            StopEditing();
            if (_see.Contains(p)) { ResultsRequested?.Invoke(); return; }
            if (_shortlist.Contains(p)) { ShortlistRequested?.Invoke(); return; }
            if (_transfers.Contains(p)) { TransfersRequested?.Invoke(); return; }
            if (_league.Contains(p)) { PickLeague(); return; }
            if (_club.Contains(p)) { PickClub(); return; }
            if (_position.Contains(p)) { PickPosition(); return; }
            if (_nationality.Contains(p)) { PickNationality(); return; }
            if (_availability.Contains(p))
            {
                _pick(Locale.Get("market.availability"), Enumerable.Range(0, 3).Select(i => Locale.Get("market.available." + i)).ToArray(), Availability, i =>
                {
                    Query.TransferableOnly = i == 1;
                    Query.LoanableOnly = i == 2;
                    if (i > 0) Query.FreeAgentsOnly = false;
                    Refresh();
                });
                return;
            }
            if (_nameClear.Contains(p)) { Query.Name = null; }
            else if (_free.Contains(p)) { Query.FreeAgentsOnly = !Query.FreeAgentsOnly; if (Query.FreeAgentsOnly) Query.TransferableOnly = Query.LoanableOnly = false; }
            else if (_reset.Contains(p)) { Reset(); }
            else if (!_age.Tap(p, ref Query.MinAge, ref Query.MaxAge) && !_rating.Tap(p, ref Query.MinRating, ref Query.MaxRating))
            {
                RefreshName();
                return;
            }

            Refresh();
        }

        private void Reset()
        {
            Query.League = default;
            Query.ClubId = 0;
            Query.Position = null;
            Query.MinAge = LowestAge;
            Query.MaxAge = HighestAge;
            Query.MinRating = LowestRating;
            Query.MaxRating = HighestRating;
            Query.Name = Query.Nationality = null;
            Query.FreeAgentsOnly = Query.TransferableOnly = Query.LoanableOnly = false;
        }

        /// <summary>Busca a todos los jugadores de un club, sin otros filtros.</summary>
        /// <param name="clubId">Club.</param>
        public void OnlyClub(int clubId)
        {
            Reset();
            Query.ClubId = clubId;
        }

        private int Availability => Query.TransferableOnly ? 1 : Query.LoanableOnly ? 2 : 0;

        private void PickNationality()
        {
            string[] nations = _session.MarketNationalities();
            string[] options = new[] { Locale.Get("market.nation_all") }.Concat(nations).ToArray();
            _pick(Locale.Get("market.nation"), options, Array.IndexOf(nations, Query.Nationality) + 1, i =>
            {
                Query.Nationality = i == 0 ? null : nations[i - 1];
                Refresh();
            });
        }

        private void PickLeague()
        {
            List<MarketLeague> leagues = _session.MarketLeagues();
            _pick(Locale.Get("market.pick_league"), leagues.Select(LeagueName).ToArray(), Query.FreeAgentsOnly ? -1 : leagues.IndexOf(Query.League), i =>
            {
                Query.League = leagues[i];
                Query.FreeAgentsOnly = false; // elegir una liga es buscar jugadores con club
                if (Query.ClubId != 0 && _session.MarketClubs(Query.League).All(c => c.Id != Query.ClubId))
                {
                    Query.ClubId = 0; // el equipo elegido no juega en esa liga
                }

                Refresh();
            });
        }

        private void PickClub()
        {
            List<Club> clubs = _session.MarketClubs(Query.League);
            var options = new List<string> { Locale.Get("market.all_clubs") };
            options.AddRange(clubs.Select(c => c.Name));
            _pick(CareerText.Format("market.pick_club", LeagueName(Query.League)), options.ToArray(), Query.FreeAgentsOnly ? -1 : clubs.FindIndex(c => c.Id == Query.ClubId) + 1, i =>
            {
                Query.ClubId = i == 0 ? 0 : clubs[i - 1].Id;
                Query.FreeAgentsOnly = false;
                Refresh();
            });
        }

        private void PickPosition()
        {
            var options = new List<string> { Locale.Get("market.all_positions") };
            options.AddRange(Positions.Select(PositionName));
            _pick(Locale.Get("market.pick_position"), options.ToArray(), Query.Position.HasValue ? Array.IndexOf(Positions, Query.Position.Value) + 1 : 0, i =>
            {
                Query.Position = i == 0 ? (Position?)null : Positions[i - 1];
                Refresh();
            });
        }

        private void StartEditing()
        {
            _editing = true;
            _caretTimer = 0f;
            _caretOn = true;
            if (TouchScreenKeyboard.isSupported)
            {
                _keyboard = TouchScreenKeyboard.Open(Query.Name ?? string.Empty, TouchScreenKeyboardType.Default, false, false, false, false, Locale.Get("market.name"));
            }
        }

        private void StopEditing()
        {
            _editing = false;
            _keyboard = null;
        }

        /// <summary>Escribe el nombre (teclado físico o en pantalla) y vuelve a contar en cada letra.</summary>
        /// <param name="deltaTime">Segundos del fotograma.</param>
        /// <param name="input">Entrada.</param>
        public void Tick(float deltaTime, PointerInput input)
        {
            if (!_editing || !Visible)
            {
                return;
            }

            string before = Query.Name ?? string.Empty, now = before;
            if (_keyboard != null)
            {
                string typed = _keyboard.text ?? string.Empty;
                now = typed.Length > MaxNameLength ? typed.Substring(0, MaxNameLength) : typed;
                if (_keyboard.status != TouchScreenKeyboard.Status.Visible)
                {
                    StopEditing();
                }
            }
            else
            {
                for (int i = 0; i < input.TypedCount && _editing; i++)
                {
                    char c = input.Typed[i];
                    if (c == '\b')
                    {
                        now = now.Length > 0 ? now.Substring(0, now.Length - 1) : now;
                    }
                    else if (c == '\n' || c == '\r')
                    {
                        StopEditing();
                    }
                    else if ((char.IsLetter(c) || c == ' ' || c == '-' || c == '\'' || c == '.') && now.Length < MaxNameLength)
                    {
                        now += c;
                    }
                }
            }

            _caretTimer += deltaTime;
            bool on = ((int)(_caretTimer / CaretBlinkSeconds) & 1) == 0;
            if (now != before)
            {
                Query.Name = now;
                _caretOn = on;
                Refresh();
            }
            else if (on != _caretOn || !_editing)
            {
                _caretOn = on;
                RefreshName();
            }
        }

        /// <summary>Un rango (edad o media): mínimo y máximo con sus botones y, debajo, los rangos más usados de un toque.</summary>
        private sealed class RangeRow
        {
            private const float ChipDrop = 82f, ChipWidth = 178f, ChipStep = 188f, StepSize = 88f;
            private readonly UiButton _minLess, _minMore, _maxLess, _maxMore;
            private readonly UiButton[] _chips;
            private readonly Text _min, _max;
            private readonly (int Min, int Max)[] _ranges;
            private readonly int _lowest, _highest;

            /// <summary>Crea la fila.</summary>
            public RangeRow(Transform p, string name, float y, string label, (int Min, int Max)[] ranges, int lowest, int highest)
            {
                _ranges = ranges;
                _lowest = lowest;
                _highest = highest;
                UiKit.Label(p, name + "Titulo", new Vector2(LabelX, y), new Vector2(LabelWidth, FieldHeight), Locale.Get(label), 27, UiTheme.TextDim, TextAnchor.MiddleLeft);
                _minLess = Step(p, name + "MinMenos", 314f, y, "-");
                _min = UiKit.Label(p, name + "Min", new Vector2(420f, y), new Vector2(110f, FieldHeight), string.Empty, 40, UiTheme.Text);
                _minMore = Step(p, name + "MinMas", 526f, y, "+");
                UiKit.Label(p, name + "Hasta", new Vector2(735f, y), new Vector2(180f, FieldHeight), Locale.Get("market.to"), 28, UiTheme.TextDim);
                _maxLess = Step(p, name + "MaxMenos", 944f, y, "-");
                _max = UiKit.Label(p, name + "Max", new Vector2(1050f, y), new Vector2(110f, FieldHeight), string.Empty, 40, UiTheme.Text);
                _maxMore = Step(p, name + "MaxMas", 1156f, y, "+");
                _chips = new UiButton[ranges.Length];
                for (int i = 0; i < ranges.Length; i++)
                {
                    string text = i == 0 ? Locale.Get("market.range_all") : ranges[i].Min == lowest ? CareerText.Format("market.range_upto", ranges[i].Max)
                        : ranges[i].Max == highest ? CareerText.Format("market.range_from", ranges[i].Min) : CareerText.Format("market.range", ranges[i].Min, ranges[i].Max);
                    _chips[i] = UiKit.Button(p, name + "Rango" + i, new Vector2(FieldX + (i - (ranges.Length - 1) * 0.5f) * ChipStep, y - ChipDrop), new Vector2(ChipWidth, 64f), text, 26, UiTheme.Button);
                }
            }

            private static UiButton Step(Transform p, string name, float x, float y, string text) =>
                UiKit.Button(p, name, new Vector2(x, y), new Vector2(StepSize, FieldHeight), text, 40, UiTheme.Button);

            /// <summary>Escribe los valores y marca el rango rápido que coincide.</summary>
            public void Refresh(int min, int max)
            {
                _min.text = CareerText.Num(min);
                _max.text = CareerText.Num(max);
                for (int i = 0; i < _chips.Length; i++)
                {
                    Mark(_chips[i], _ranges[i].Min == min && _ranges[i].Max == max);
                }
            }

            /// <summary>Cambia el rango si el toque fue en uno de sus botones.</summary>
            public bool Tap(Vector2 p, ref int min, ref int max)
            {
                if (_minLess.Contains(p)) { min = Mathf.Max(_lowest, min - 1); return true; }
                if (_minMore.Contains(p)) { min = Mathf.Min(max, min + 1); return true; }
                if (_maxLess.Contains(p)) { max = Mathf.Max(min, max - 1); return true; }
                if (_maxMore.Contains(p)) { max = Mathf.Min(_highest, max + 1); return true; }
                for (int i = 0; i < _chips.Length; i++)
                {
                    if (_chips[i].Contains(p))
                    {
                        (min, max) = _ranges[i];
                        return true;
                    }
                }

                return false;
            }
        }
    }
}

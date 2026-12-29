using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Menú de baldosas de cada pestaña de la carrera (PLANTILLA, TRASPASOS, OFICINA, TEMPORADA), al estilo de los menús de los juegos de fútbol de consola:
    /// cada baldosa abre una de las pantallas de siempre. La pestaña CENTRAL abre la central directamente. Una baldosa especial cambia la moneda de la carrera.
    /// </summary>
    public sealed class CareerTileMenu : CareerPage
    {
        /// <summary>Pestañas de la barra de arriba (la central es la 0 y no tiene menú).</summary>
        public const int TabCount = 5;

        private const float GridLeft = 136f, GridTop = 880f, TileWidth = 400f, TileHeight = 236f, TileGap = 16f;
        private const int Columns = 4, MaxTiles = 12;

        private struct Tile
        {
            public CareerSection Section;
            public bool IsCurrency;
            public string Key;
            public TileIconKind Icon;
        }

        // Qué baldosas tiene cada pestaña (con la carrera completa y en el torneo, que no tiene mercado ni oficina).
        private static readonly Tile[][] Tabs =
        {
            new Tile[0],
            new[]
            {
                new Tile { Section = CareerSection.Squad, Key = "squad", Icon = TileIconKind.Shirt }, new Tile { Section = CareerSection.Lineup, Key = "lineup", Icon = TileIconKind.Pitch },
                new Tile { Section = CareerSection.PlayerStats, Key = "stats", Icon = TileIconKind.Table },
                new Tile { Section = CareerSection.Contracts, Key = "contracts", Icon = TileIconKind.Document }, new Tile { Section = CareerSection.Reserve, Key = "reserve", Icon = TileIconKind.Person }, new Tile { Section = CareerSection.Recruiting, Key = "recruiting", Icon = TileIconKind.Magnifier },
                new Tile { Section = CareerSection.Training, Key = "training", Icon = TileIconKind.Gauge },
                new Tile { Section = CareerSection.Medical, Key = "medical", Icon = TileIconKind.Person },
                new Tile { Section = CareerSection.Dressing, Key = "dressing", Icon = TileIconKind.Person }, new Tile { Section = CareerSection.Staff, Key = "staff", Icon = TileIconKind.Person }, new Tile { Section = CareerSection.Assistant, Key = "assistant", Icon = TileIconKind.Briefcase }
            },
            new[]
            {
                new Tile { Section = CareerSection.Market, Key = "market", Icon = TileIconKind.Magnifier }, new Tile { Section = CareerSection.Transfers, Key = "transfers", Icon = TileIconKind.Arrows },
                new Tile { Section = CareerSection.Agents, Key = "agents", Icon = TileIconKind.Document }, new Tile { Section = CareerSection.Shortlist, Key = "shortlist", Icon = TileIconKind.Magnifier },
                new Tile { Section = CareerSection.TransferLog, Key = "transferlog", Icon = TileIconKind.Clock }
            },
            new[]
            {
                new Tile { Section = CareerSection.Office, Key = "office", Icon = TileIconKind.Briefcase }, new Tile { Section = CareerSection.Finance, Key = "finance", Icon = TileIconKind.Coin },
                new Tile { Section = CareerSection.Stadium, Key = "stadium", Icon = TileIconKind.Stadium }, new Tile { Section = CareerSection.Projects, Key = "projects", Icon = TileIconKind.Arrows }, new Tile { Section = CareerSection.Works, Key = "works", Icon = TileIconKind.Gauge }, new Tile { Section = CareerSection.CoachContract, Key = "coachcontract", Icon = TileIconKind.Document }, new Tile { Section = CareerSection.JobOffers, Key = "jobs", Icon = TileIconKind.Briefcase }, new Tile { Section = CareerSection.Notifications, Key = "notifications", Icon = TileIconKind.Bell },
                new Tile { Section = CareerSection.MatchOptions, Key = "matchoptions", Icon = TileIconKind.Gear }, new Tile { IsCurrency = true, Key = "currency", Icon = TileIconKind.Coin }
            },
            new[]
            {
                new Tile { Section = CareerSection.Matchday, Key = "matchday", Icon = TileIconKind.Pitch },
                new Tile { Section = CareerSection.PreSeason, Key = "preseason", Icon = TileIconKind.Trophy },
                new Tile { Section = CareerSection.Calendar, Key = "calendar", Icon = TileIconKind.Calendar }, new Tile { Section = CareerSection.History, Key = "history", Icon = TileIconKind.Clock }, new Tile { Section = CareerSection.Recap, Key = "recap", Icon = TileIconKind.Gauge },
                new Tile { Section = CareerSection.WorldLeagues, Key = "world", Icon = TileIconKind.Table },
                new Tile { Section = CareerSection.Hub, Key = "tables", Icon = TileIconKind.Table }
            }
        };

        private readonly TileGrid _grid;
        private readonly Text _title, _crumb;
        private int _tab = 1;
        private Tile[] _tiles = new Tile[0];

        /// <summary>Crea el menú (oculto).</summary>
        public CareerTileMenu(Transform root, ICareerHost host) : base(root, "MenuBaldosas", host)
        {
            _title = UiTheme.Heading(Panel, "Titulo", new Vector2(GridLeft + 400f, 945f), new Vector2(800f, 70f), string.Empty, 52, UiTheme.Text);
            _crumb = UiKit.Label(Panel, "Migas", new Vector2(1920f - GridLeft - 400f, 945f), new Vector2(800f, 40f), string.Empty, 24, UiTheme.TextDim, TextAnchor.MiddleRight);
            _grid = new TileGrid(Panel, "Baldosa", MaxTiles, Columns, new Vector2(GridLeft, GridTop), new Vector2(TileWidth, TileHeight), TileGap);
        }

        /// <summary>Pestaña cuyo menú se muestra (1 a 4).</summary>
        public int Tab => _tab;

        /// <summary>Elige la pestaña a mostrar.</summary>
        /// <param name="tab">Número de pestaña (1 plantilla, 2 traspasos, 3 oficina, 4 temporada).</param>
        public void SetTab(int tab)
        {
            _tab = Mathf.Clamp(tab, 1, TabCount - 1);
        }

        /// <inheritdoc />
        public override void Refresh()
        {
            if (Session == null)
            {
                return;
            }

            bool tournament = Data.TournamentOnly;
            var tiles = new List<Tile>();
            foreach (Tile t in Tabs[_tab])
            {
                // El torneo no tiene mercado, finanzas, contratos ni cantera: solo plantel, alineación, calendario, historial y tablas.
                bool careerOnly = t.Section == CareerSection.Contracts || t.Section == CareerSection.Reserve || t.Section == CareerSection.Recruiting || t.Section == CareerSection.Market
                                  || t.Section == CareerSection.Transfers || t.Section == CareerSection.Office || t.Section == CareerSection.Finance
                                  || t.Section == CareerSection.Stadium || t.Section == CareerSection.Notifications || t.IsCurrency
                                  || t.Section == CareerSection.Training || t.Section == CareerSection.JobOffers || t.Section == CareerSection.Medical || t.Section == CareerSection.Dressing || t.Section == CareerSection.Agents || t.Section == CareerSection.Shortlist || t.Section == CareerSection.TransferLog || t.Section == CareerSection.Assistant
                                  || t.Section == CareerSection.Projects || t.Section == CareerSection.Works || t.Section == CareerSection.Recap || t.Section == CareerSection.WorldLeagues || t.Section == CareerSection.PreSeason || t.Section == CareerSection.Staff || t.Section == CareerSection.CoachContract;
                if (!tournament || !careerOnly)
                {
                    tiles.Add(t);
                }
            }

            _tiles = tiles.ToArray();
            var specs = new List<TileSpec>(_tiles.Length);
            foreach (Tile t in _tiles)
            {
                specs.Add(new TileSpec
                {
                    Title = Locale.Get("career.menu." + t.Key),
                    Subtitle = Locale.Get("career.menu." + t.Key + ".desc"),
                    Badge = t.IsCurrency ? CurrencyLabel() : t.Section == CareerSection.Works ? WorksLabel() : t.Section == CareerSection.JobOffers ? OffersLabel() : t.Section == CareerSection.CoachContract ? ContractLabel()
                        : t.Section == CareerSection.PreSeason ? PreSeasonLabel() : string.Empty,
                    Icon = t.Icon,
                    Enabled = true,
                    Tint = UiTheme.MosaicColor(_tab + 1) // el mismo color que la pestaña de la barra
                });
            }

            _grid.SetTiles(specs);
            _title.text = Locale.Get("career.section." + _tab);
            _crumb.text = Locale.Get("career.menu.crumb");
        }

        // Cuántas obras hay en marcha (sin cartel si no hay ninguna).
        private string WorksLabel()
        {
            int count = Session.WorksInProgress().Count;
            return count > 0 ? CareerText.Format("works.badge", count) : string.Empty;
        }

        // Cuántos clubes esperan respuesta del DT.
        private string OffersLabel()
        {
            int count = Session.JobOffers.Count;
            return count == 0 ? string.Empty : count == 1 ? Locale.Get("jobs.badge_one") : CareerText.Format("jobs.badge", count);
        }

        // El club propuso un contrato y espera la firma.
        private string ContractLabel() => Session.Proposal != null ? Locale.Get("contract.badge") : string.Empty;

        // Cuántos torneos de verano esperan respuesta o, si no hay, que la pretemporada está en marcha.
        private string PreSeasonLabel()
        {
            int offers = Session.PreSeasonOffers().FindAll(c => Session.CanJoin(c) == Football.Core.Career.PreSeasonAnswer.Done).Count;
            return offers == 1 ? Locale.Get("pre.badge_one") : offers > 1 ? CareerText.Format("pre.badge", offers) : Session.PreSeasonActive ? Locale.Get("pre.badge_on") : string.Empty;
        }

        private string CurrencyLabel() => Session.Currency == Football.Core.Career.CareerMoney.Dollars ? Locale.Get("career.currency.usd") : Locale.Get("career.currency.ars");

        /// <inheritdoc />
        public override void Tap(Vector2 p)
        {
            int hit = _grid.Hit(p);
            if (hit < 0 || hit >= _tiles.Length)
            {
                return;
            }

            _grid.Select(hit);
            Tile t = _tiles[hit];
            if (t.IsCurrency)
            {
                Session.Currency = Session.Currency == Football.Core.Career.CareerMoney.Dollars ? Football.Core.Career.CareerMoney.Pesos : Football.Core.Career.CareerMoney.Dollars;
                CareerText.UseCurrency(Session.Currency, Session.PesosPerDollar);
                _grid.SetBadge(hit, CurrencyLabel());
                Host.SetStatus(Locale.Get("career.currency.changed"));
                return;
            }

            if (t.Section == CareerSection.CoachContract)
            {
                Host.OpenCoachContract(0, CareerSection.Menu);
                return;
            }

            Host.Open(t.Section);
        }
    }
}

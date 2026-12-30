using System;
using System.Globalization;
using Football.Core.Career;
using Football.Core.Domain;
using Football.Core.Management;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Finanzas y estadio, en cuatro pestañas. RESUMEN: ganancia neta, ingresos y gastos de la temporada, anillo de ingresos
    /// por rubro, valor del club y proyección de la caja al cierre. TRANSACCIONES: los últimos movimientos. PRESUPUESTO:
    /// cuánto se puede fichar y cuánto lugar queda para sueldos, y por qué; pases entre ambos, pedido a la directiva e instalaciones. ENTRADAS/ESTADIO: nivel de precio y
    /// ajuste fino con vista previa en vivo (rango ideal en verde, amarillo o rojo, ocupación y recaudación esperadas) y
    /// el acceso a la remodelación del estadio. Todo el cálculo lo hace <see cref="CareerSession"/>.
    /// </summary>
    public sealed class CareerFinanceScreen : CareerPage
    {
        private enum Tab { Summary, Transactions, Budget, Tickets }

        private const int TabCount = 4;
        private const int LedgerRows = 14;
        private const int LegendRows = 9;
        private const float PriceStepShare = 0.05f;
        private const float BudgetMoveShare = 0.1f;
        private static readonly FinanceCategory[] IncomeCategories =
        {
            FinanceCategory.Gate, FinanceCategory.Members, FinanceCategory.Television, FinanceCategory.Sponsors,
            FinanceCategory.Matchday, FinanceCategory.Merchandise, FinanceCategory.Prizes, FinanceCategory.Transfers, FinanceCategory.Friendlies
        };
        private static readonly Color[] SliceColors =
        {
            new Color(0.22f, 0.88f, 0.78f), new Color(0.3f, 0.6f, 0.95f), new Color(0.65f, 0.45f, 0.95f), new Color(1f, 0.82f, 0.25f),
            new Color(1f, 0.55f, 0.3f), new Color(0.95f, 0.4f, 0.6f), new Color(0.5f, 0.85f, 0.35f), new Color(0.75f, 0.78f, 0.85f),
            new Color(0.2f, 0.72f, 0.5f)
        };

        private readonly UiButton[] _tabs = new UiButton[TabCount];
        private readonly Transform[] _groups = new Transform[TabCount];
        private Tab _tab;
        private CareerConfig _config = new CareerConfig();

        // resumen
        private Text _net, _income, _expenses, _value, _projection;
        private DonutChart _donut;
        private readonly Text[] _legend = new Text[LegendRows];
        private readonly Image[] _legendColor = new Image[LegendRows];
        private readonly long[] _sliceValues = new long[LegendRows];

        // transacciones
        private TextGrid _ledger;

        // presupuesto
        private Text _spendable, _transferText, _freeWages, _wageInfo, _monthText;
        private UiBar _transferBar, _wageBar;
        private UiButton _toWages, _toTransfers, _ask, _toStaff;
        private readonly Text[] _facilityText = new Text[4];
        private readonly UiButton[] _upgrade = new UiButton[4];

        // entradas
        private readonly UiButton[] _levels = new UiButton[4];
        private UiButton _minus, _plus, _apply, _stadiumButton, _shop;
        private Text _price, _nextMatch, _importance, _range, _statusText, _attendance, _spectators, _revenue, _stadiumInfo;
        private Image _statusChip;
        private UiBar _attendanceBar;
        private long _chosenPrice;

        /// <summary>Crea la pantalla (oculta).</summary>
        public CareerFinanceScreen(Transform root, ICareerHost host) : base(root, "Finanzas", host)
        {
            for (int i = 0; i < TabCount; i++)
            {
                _tabs[i] = UiKit.Button(Panel, "Pestana" + i, new Vector2(250f + i * 345f, 950f), new Vector2(330f, 64f), Locale.Get("finance.tab." + i), 24, UiTheme.Button);
                _groups[i] = CreateGroup(Panel, "Grupo" + i);
            }

            BuildSummary(_groups[(int)Tab.Summary]);
            BuildLedger(_groups[(int)Tab.Transactions]);
            BuildBudget(_groups[(int)Tab.Budget]);
            BuildTickets(_groups[(int)Tab.Tickets]);
            Select(Tab.Summary);
        }

        /// <summary>Parámetros (precios de referencia de las entradas).</summary>
        public void Configure(CareerConfig config)
        {
            _config = config ?? new CareerConfig();
        }

        /// <summary>Abre directamente la pestaña de entradas (desde el pedido de los socios, por ejemplo).</summary>
        public void ShowTickets() => Select(Tab.Tickets);

        /// <summary>Abre directamente la pestaña de presupuesto, donde se amplían las instalaciones.</summary>
        public void ShowBudget() => Select(Tab.Budget);

        private void Select(Tab tab)
        {
            _tab = tab;
            for (int i = 0; i < TabCount; i++)
            {
                _groups[i].gameObject.SetActive(i == (int)tab);
                _tabs[i].Background.color = i == (int)tab ? UiTheme.Selected : UiTheme.Button;
            }

            _chosenPrice = 0;
        }

        /// <inheritdoc />
        public override void Refresh()
        {
            switch (_tab)
            {
                case Tab.Summary: RefreshSummary(); break;
                case Tab.Transactions: RefreshLedger(); break;
                case Tab.Budget: RefreshBudget(); break;
                default: RefreshTickets(); break;
            }
        }

        /// <inheritdoc />
        public override void Tap(Vector2 p)
        {
            for (int i = 0; i < TabCount; i++)
            {
                if (_tabs[i].Contains(p))
                {
                    Select((Tab)i);
                    Refresh();
                    return;
                }
            }

            switch (_tab)
            {
                case Tab.Summary when _shop.Contains(p): Host.OpenStadium(RemodelCategory.Shop, CareerSection.Finance); break;
                case Tab.Budget: TapBudget(p); break;
                case Tab.Tickets: TapTickets(p); break;
            }
        }

        // ------------------------------------------------------------------ resumen

        private void BuildSummary(Transform p)
        {
            string[] titles = { "finance.net", "finance.income", "finance.expenses" };
            Text[] values = new Text[3];
            for (int i = 0; i < 3; i++)
            {
                float x = 235f + i * 410f;
                UiTheme.Frame(p, "Tarjeta" + i, new Vector2(x, 800f), new Vector2(390f, 180f));
                UiKit.Label(p, "TarjetaTitulo" + i, new Vector2(x, 850f), new Vector2(360f, 40f), Locale.Get(titles[i]), 25, UiTheme.TextDim);
                values[i] = UiKit.Label(p, "TarjetaValor" + i, new Vector2(x, 785f), new Vector2(380f, 70f), string.Empty, 44, UiTheme.Text);
            }

            _net = values[0];
            _income = values[1];
            _expenses = values[2];

            UiTheme.Frame(p, "Valor", new Vector2(1575f, 846f), new Vector2(610f, 86f));
            _value = UiKit.Label(p, "ValorTexto", new Vector2(1575f, 846f), new Vector2(570f, 60f), string.Empty, 26, UiTheme.Text);
            UiTheme.Frame(p, "Proyeccion", new Vector2(1575f, 754f), new Vector2(610f, 86f));
            _projection = UiKit.Label(p, "ProyeccionTexto", new Vector2(1575f, 754f), new Vector2(570f, 60f), string.Empty, 24, UiTheme.Text);

            UiTheme.Frame(p, "Anillo", new Vector2(960f, 390f), new Vector2(1840f, 520f));
            UiKit.Label(p, "AnilloTitulo", new Vector2(520f, 615f), new Vector2(700f, 40f), Locale.Get("finance.income_split"), 24, UiTheme.Accent);
            _donut = new DonutChart(p, new Vector2(520f, 370f), 380f, LegendRows, UiTheme.Card);
            for (int i = 0; i < LegendRows; i++)
            {
                float y = 602f - i * 52f;
                _legendColor[i] = UiKit.Panel(p, "LeyendaColor" + i, new Vector2(1000f, y), new Vector2(30f, 30f), SliceColors[i]);
                _legend[i] = UiKit.Label(p, "Leyenda" + i, new Vector2(1380f, y), new Vector2(700f, 44f), string.Empty, 25, UiTheme.Text, TextAnchor.MiddleLeft);
            }

            float shopY = 602f - Array.IndexOf(IncomeCategories, FinanceCategory.Merchandise) * 52f;
            _shop = UiKit.Button(p, "Tienda", new Vector2(1700f, shopY), new Vector2(300f, 50f), string.Empty, 25, UiTheme.AccentDark);
        }

        private void RefreshSummary()
        {
            SeasonFinanceSummary s = Session.FinanceSummary();
            _net.text = CareerText.SignedMoney(s.Net);
            _net.color = s.Net >= 0 ? StatusColors.Good : StatusColors.Bad;
            _income.text = CareerText.Money(s.Income);
            _expenses.text = CareerText.Money(s.Expenses);
            _value.text = Locale.Get("career.club_value") + ": " + CareerText.Money(Session.InfoOf(Data.UserClubId).ClubValue);
            _projection.text = CareerText.Format("finance.projection", CareerText.Money(s.ProjectedCash));
            _projection.color = s.ProjectedCash >= 0 ? UiTheme.Text : StatusColors.Bad;
            DebtStage debt = Session.DebtOf(Data.UserClubId);
            if (debt != DebtStage.None)
            {
                _projection.text = CareerText.Format("finance.debt." + (int)debt, Session.WeeksToNextDebtStage()); // en rojo, lo que importa es lo que viene
                _projection.color = StatusColors.Bad;
            }

            long total = 0;
            for (int i = 0; i < LegendRows; i++)
            {
                _sliceValues[i] = Math.Max(0L, s.ByCategory[(int)IncomeCategories[i]]);
                total += _sliceValues[i];
            }

            _donut.Set(_sliceValues, SliceColors);
            for (int i = 0; i < LegendRows; i++)
            {
                _legend[i].text = Locale.Get("finance.category." + (int)IncomeCategories[i]) + "   " + CareerText.Money(_sliceValues[i])
                                  + (total > 0 ? "   (" + CareerText.Percent(_sliceValues[i] / (float)total) + ")" : string.Empty);
            }

            StadiumState stadium = Session.UserStadium;
            bool working = stadium.ActiveWork(RemodelCategory.Shop) != null;
            _shop.Label.text = Locale.Get(working ? "finance.shop.building" : stadium.ShopLevel == 0 ? "finance.shop.open" : "finance.shop.improve");
            _shop.Background.color = working ? UiTheme.Button : UiTheme.AccentDark;
        }

        // ------------------------------------------------------------------ transacciones

        private void BuildLedger(Transform p)
        {
            UiTheme.Frame(p, "Movimientos", new Vector2(960f, 520f), new Vector2(1500f, 820f));
            _ledger = new TextGrid(p, "Libro", new Vector2(260f, 880f), 52f, new[] { 360f, 560f, 1100f, 1530f }, new[] { 200f, 160f, 600f, 300f },
                LedgerRows + 1, 24);
        }

        private void RefreshLedger()
        {
            _ledger.Clear();
            _ledger.SetRow(0, Locale.Get("finance.col.date"), string.Empty, Locale.Get("finance.col.category"), Locale.Get("finance.col.amount"));
            var ledger = Data.Finances[Data.UserClubId].Ledger;
            int row = 1;
            for (int i = ledger.Count - 1; i >= 0 && row <= LedgerRows; i--, row++)
            {
                LedgerEntry e = ledger[i];
                _ledger.SetRow(row, e.Date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture), string.Empty,
                    Locale.Get("finance.category." + (int)e.Category), CareerText.SignedMoney(e.Amount));
                _ledger.SetColor(row, 3, e.Amount >= 0 ? StatusColors.Good : StatusColors.Bad);
            }
        }

        // ------------------------------------------------------------------ presupuesto

        private void BuildBudget(Transform p)
        {
            UiTheme.Frame(p, "Fichajes", new Vector2(480f, 720f), new Vector2(880f, 380f));
            UiKit.Label(p, "FichajesTitulo", new Vector2(480f, 874f), new Vector2(840f, 44f), Locale.Get("budget.transfers"), 28, UiTheme.Accent);
            _spendable = UiKit.Label(p, "ParaFichar", new Vector2(480f, 814f), new Vector2(840f, 66f), string.Empty, 42, UiTheme.Text);
            _transferBar = new UiBar(p, "FichajesBarra", new Vector2(480f, 762f), new Vector2(820f, 24f));
            _transferText = UiKit.Label(p, "FichajesTexto", new Vector2(480f, 672f), new Vector2(820f, 144f), string.Empty, 26, UiTheme.Body, TextAnchor.UpperLeft);
            _ask = UiKit.Button(p, "Ampliacion", new Vector2(480f, 566f), new Vector2(820f, 60f), string.Empty, 26, UiTheme.AccentDark);

            UiTheme.Frame(p, "Sueldos", new Vector2(1420f, 720f), new Vector2(920f, 380f));
            UiKit.Label(p, "SueldosTitulo", new Vector2(1420f, 874f), new Vector2(880f, 44f), Locale.Get("budget.wages"), 28, UiTheme.Accent);
            _freeWages = UiKit.Label(p, "SueldosLibres", new Vector2(1420f, 814f), new Vector2(880f, 66f), string.Empty, 42, UiTheme.Text);
            _wageBar = new UiBar(p, "SueldosBarra", new Vector2(1420f, 762f), new Vector2(860f, 24f));
            _wageInfo = UiKit.Label(p, "SueldosTexto", new Vector2(1420f, 672f), new Vector2(860f, 144f), string.Empty, 26, UiTheme.Body, TextAnchor.UpperLeft);
            _toStaff = UiKit.Button(p, "VerCuerpoTecnico", new Vector2(1420f, 566f), new Vector2(860f, 60f), Locale.Get("budget.staff"), 26, UiTheme.Button);

            UiTheme.Frame(p, "Mover", new Vector2(480f, 300f), new Vector2(880f, 420f));
            UiKit.Label(p, "MoverTitulo", new Vector2(480f, 478f), new Vector2(840f, 44f), Locale.Get("budget.move"), 28, UiTheme.Accent);
            _monthText = UiKit.Label(p, "Mes", new Vector2(480f, 372f), new Vector2(820f, 144f), string.Empty, 26, UiTheme.Body, TextAnchor.UpperLeft);
            _toWages = UiKit.Button(p, "ASueldos", new Vector2(480f, 246f), new Vector2(820f, 72f), string.Empty, 26, UiTheme.Button);
            _toTransfers = UiKit.Button(p, "AFichajes", new Vector2(480f, 158f), new Vector2(820f, 72f), string.Empty, 26, UiTheme.Button);

            UiTheme.Frame(p, "Obras", new Vector2(1420f, 300f), new Vector2(920f, 420f));
            UiKit.Label(p, "ObrasTitulo", new Vector2(1420f, 478f), new Vector2(880f, 44f), Locale.Get("career.facilities"), 28, UiTheme.Accent);
            for (int i = 0; i < 4; i++)
            {
                float y = 406f - i * 84f;
                _facilityText[i] = UiKit.Label(p, "Obra" + i, new Vector2(1240f, y), new Vector2(520f, 60f), string.Empty, 25, UiTheme.Text, TextAnchor.MiddleLeft);
                _upgrade[i] = UiKit.Button(p, "Ampliar" + i, new Vector2(1700f, y), new Vector2(320f, 64f), string.Empty, 23, UiTheme.Button);
            }
        }

        private long MoveAmount => (long)(Data.Finances[Data.UserClubId].TransferBudget * (double)BudgetMoveShare);

        private long MoveWage => Math.Max(0L, (long)(Session.FreeWages * (double)BudgetMoveShare));

        private void RefreshBudget()
        {
            BudgetView v = Session.Budget();
            // Fichajes: de dónde sale lo que se puede gastar hoy.
            _spendable.text = CareerText.Format("budget.spendable", CareerText.Money(v.Spendable));
            _transferBar.Set(v.Assigned > 0 ? v.Spendable / (float)v.Assigned : 0f, UiTheme.Accent);
            string transfers = CareerText.Format("budget.assigned", CareerText.Money(v.Assigned))
                               + "\n" + (v.Limit == BudgetLimit.Cash ? CareerText.Format("budget.limit_cash", CareerText.Money(v.Cash)) : Locale.Get("budget.limit_board"));
            string held = (v.Committed > 0 ? CareerText.Format("budget.reserved", CareerText.Money(v.Committed)) + " " : string.Empty)
                          + (v.Owed > 0 ? CareerText.Format("budget.owed", CareerText.Money(v.Owed)) : string.Empty);
            if (held.Length > 0)
            {
                transfers += "\n" + held;
            }

            _transferText.text = transfers + "\n" + CareerText.Format("budget.next_season", CareerText.Money(v.NextSeason));
            bool asked = Session.AskedForBudget;
            _ask.Label.text = Locale.Get(asked ? "budget.asked" : "budget.ask");
            _ask.Label.color = asked ? UiTheme.TextDim : UiTheme.Text;

            // Sueldos: el tope, en qué se va y qué lugar queda.
            long used = v.SquadWages + v.StaffWages + v.ComingWages;
            _freeWages.text = CareerText.Format("budget.free_wages", CareerText.Money(v.FreeWages));
            _wageBar.Set(v.WageCap > 0 ? used / (float)v.WageCap : 1f, used > v.WageCap ? StatusColors.Bad : UiTheme.Accent);
            _wageInfo.text = CareerText.Format("budget.cap", CareerText.Money(v.WageCap)) + "\n"
                             + CareerText.Format("budget.wages_split", CareerText.Money(v.SquadWages), CareerText.Money(v.StaffWages))
                             + (v.ComingWages > 0 ? "\n" + CareerText.Format("budget.coming", CareerText.Money(v.ComingWages)) : string.Empty) + "\n" + Locale.Get("budget.cap_note");

            _monthText.text = CareerText.Format("budget.cash", CareerText.Money(v.Cash)) + "\n" + Locale.Get("budget.cash_note") + "\n"
                              + CareerText.Format("budget.month", CareerText.Money(v.MonthIn), CareerText.Money(v.MonthOut), CareerText.SignedMoney(v.MonthIn - v.MonthOut))
                              + (v.DueToUs > 0 ? "\n" + CareerText.Format("budget.due_to_us", CareerText.Money(v.DueToUs)) : string.Empty);
            _toWages.Label.text = CareerText.Format("budget.to_wages", CareerText.Money(MoveAmount), CareerText.Money(Session.Finance.WagesFor(MoveAmount)));
            _toTransfers.Label.text = CareerText.Format("budget.to_transfers", CareerText.Money(MoveWage), CareerText.Money(Session.Finance.TransfersFor(MoveWage)));

            ClubFacilities facilities = Data.Facilities[Data.UserClubId];
            for (int i = 0; i < 4; i++)
            {
                Facility fac = facilities.All[i];
                _facilityText[i].text = Locale.Get("career.facility." + i) + "  ·  " + CareerText.Format("career.level", fac.Level)
                                        + (fac.WeeksToFinish > 0 ? "  ·  " + CareerText.Format("career.building", fac.WeeksToFinish) : string.Empty);
                bool top = fac.Level >= Session.Finance.MaxFacilityLevel;
                _upgrade[i].Label.text = top ? Locale.Get("career.upgrade_max") : CareerText.Format("career.upgrade", CareerText.Money(Session.Finance.UpgradeCost(fac.Level + 1)));
                if (i == (int)FacilityKind.Stadium)
                {
                    _facilityText[i].text = Locale.Get("career.facility.0") + "  ·  " + CareerText.Count(Session.UserStadium.Capacity);
                    _upgrade[i].Label.text = Locale.Get("career.remodel"); // el estadio se amplía en su pantalla
                }
            }
        }

        private void TapBudget(Vector2 p)
        {
            int club = Data.UserClubId;
            if (_toStaff.Contains(p))
            {
                Host.OpenFrom(CareerSection.Staff, CareerSection.Finance);
                return;
            }

            if (_ask.Contains(p))
            {
                BudgetAnswer answer = Session.AskForBudget(out long amount);
                Host.SetStatus(CareerText.Format("budget.answer." + answer, CareerText.Money(amount)));
            }
            else if (_toWages.Contains(p))
            {
                Host.SetStatus(Locale.Get(Session.Finance.MoveToWages(club, MoveAmount, Data.Today) ? "career.moved" : "career.move_failed"));
            }
            else if (_toTransfers.Contains(p))
            {
                Host.SetStatus(Locale.Get(MoveWage > 0 && Session.Finance.MoveToTransfers(club, MoveWage, Data.Today) ? "career.moved" : "career.move_failed"));
            }

            for (int i = 0; i < 4; i++)
            {
                if (!_upgrade[i].Contains(p))
                {
                    continue;
                }

                if (i == (int)FacilityKind.Stadium)
                {
                    Host.Open(CareerSection.Stadium);
                    return;
                }

                Host.SetStatus(Locale.Get(Session.Finance.StartUpgrade(club, (FacilityKind)i, Data.Today) ? "career.upgrade_started" : "career.upgrade_failed"));
            }

            RefreshBudget();
        }

        // ------------------------------------------------------------------ entradas y estadio

        private void BuildTickets(Transform p)
        {
            UiTheme.Frame(p, "Precio", new Vector2(560f, 520f), new Vector2(1060f, 820f));
            UiKit.Label(p, "PrecioTitulo", new Vector2(560f, 880f), new Vector2(1000f, 44f), Locale.Get("tickets.title"), 28, UiTheme.Accent);
            for (int i = 0; i < _levels.Length; i++)
            {
                _levels[i] = UiKit.Button(p, "Nivel" + i, new Vector2(170f + i * 260f, 800f), new Vector2(240f, 84f), string.Empty, 23, UiTheme.Button);
            }

            _minus = UiKit.Button(p, "Menos", new Vector2(250f, 680f), new Vector2(110f, 90f), "-", 48, UiTheme.Button);
            _price = UiKit.Label(p, "PrecioElegido", new Vector2(560f, 680f), new Vector2(460f, 90f), string.Empty, 52, UiTheme.Text);
            _plus = UiKit.Button(p, "Mas", new Vector2(870f, 680f), new Vector2(110f, 90f), "+", 48, UiTheme.Button);

            _nextMatch = UiKit.Label(p, "Proximo", new Vector2(560f, 590f), new Vector2(1000f, 40f), string.Empty, 24, UiTheme.Text);
            _importance = UiKit.Label(p, "Importancia", new Vector2(560f, 548f), new Vector2(1000f, 36f), string.Empty, 24, UiTheme.TextDim);
            _statusChip = UiKit.Panel(p, "Estado", new Vector2(560f, 480f), new Vector2(900f, 64f), StatusColors.Good);
            _range = UiKit.Label(p, "Rango", new Vector2(560f, 488f), new Vector2(880f, 36f), string.Empty, 24, Color.black);
            _statusText = UiKit.Label(p, "EstadoTexto", new Vector2(560f, 462f), new Vector2(880f, 28f), string.Empty, 22, Color.black);
            _attendance = UiKit.Label(p, "Ocupacion", new Vector2(560f, 395f), new Vector2(900f, 40f), string.Empty, 26, UiTheme.Text);
            _attendanceBar = new UiBar(p, "OcupacionBarra", new Vector2(560f, 350f), new Vector2(900f, 30f));
            _spectators = UiKit.Label(p, "Espectadores", new Vector2(560f, 295f), new Vector2(900f, 36f), string.Empty, 25, UiTheme.TextDim);
            _revenue = UiKit.Label(p, "Recaudacion", new Vector2(560f, 250f), new Vector2(900f, 40f), string.Empty, 26, UiTheme.Gold);
            _apply = UiKit.Button(p, "Aplicar", new Vector2(560f, 160f), new Vector2(560f, 84f), Locale.Get("tickets.apply"), 28, UiTheme.AccentDark);

            UiTheme.Frame(p, "EstadioResumen", new Vector2(1500f, 520f), new Vector2(760f, 820f));
            UiKit.Label(p, "EstadioTitulo", new Vector2(1500f, 880f), new Vector2(720f, 44f), Locale.Get("stadium.title"), 28, UiTheme.Accent);
            _stadiumInfo = UiKit.Label(p, "EstadioTexto", new Vector2(1500f, 560f), new Vector2(680f, 560f), string.Empty, 24, UiTheme.Text, TextAnchor.UpperLeft);
            _stadiumInfo.horizontalOverflow = HorizontalWrapMode.Wrap;
            _stadiumButton = UiKit.Button(p, "Remodelar", new Vector2(1500f, 160f), new Vector2(560f, 84f), Locale.Get("stadium.open"), 28, UiTheme.AccentDark);
        }

        private void RefreshTickets()
        {
            for (int i = 0; i < _levels.Length; i++)
            {
                long levelPrice = MatchAttendanceCalculator.PriceOf((TicketLevel)i, _config.Attendance);
                _levels[i].Label.text = Locale.Get("tickets.level." + i) + "\n" + CareerText.Price(levelPrice);
                _levels[i].Background.color = (int)Data.TicketLevel == i && Data.NextPriceOverride == 0 ? UiTheme.Selected : UiTheme.Button;
            }

            TicketPreview preview = Session.PreviewNextHome(_chosenPrice);
            if (_chosenPrice <= 0)
            {
                _chosenPrice = preview.Price > 0 ? preview.Price : MatchAttendanceCalculator.PriceOf(Data.TicketLevel, _config.Attendance);
            }

            _price.text = CareerText.Price(_chosenPrice);
            bool hasMatch = preview.Fixture != null;
            _statusChip.gameObject.SetActive(hasMatch);
            _attendanceBar.SetVisible(hasMatch);
            if (!hasMatch)
            {
                _nextMatch.text = Locale.Get("tickets.no_home_match");
                _importance.text = _range.text = _statusText.text = _attendance.text = _spectators.text = _revenue.text = string.Empty;
            }
            else
            {
                Fixture f = preview.Fixture;
                _nextMatch.text = CareerText.Format("tickets.next", Data.Club(f.AwayClubId).Name, f.Date.ToString("dd/MM", CultureInfo.InvariantCulture));
                _importance.text = Locale.Get("importance." + (int)preview.Importance);
                _range.text = CareerText.Format("tickets.range", CareerText.Price(preview.MinIdeal), CareerText.Price(preview.MaxIdeal));
                _statusText.text = Locale.Get("price.status." + (int)preview.Status);
                _statusChip.color = preview.Status == PriceStatus.Ideal ? StatusColors.Good : preview.Status == PriceStatus.Elevated ? StatusColors.Fair : StatusColors.Bad;
                _attendance.text = CareerText.Format("tickets.attendance", CareerText.Percent(preview.Expected.Ratio));
                _attendanceBar.Set(preview.Expected.Ratio, StatusColors.For(preview.Expected.Ratio));
                _spectators.text = CareerText.Format("tickets.spectators", CareerText.Count(preview.Expected.Spectators));
                _revenue.text = CareerText.Format("tickets.revenue", CareerText.Money(preview.Expected.Revenue));
            }

            StadiumState s = Session.UserStadium;
            string works = string.Empty;
            foreach (RemodelWork w in s.Works)
            {
                works += "\n" + Locale.Get("stadium.category." + (int)w.Category) + (w.Plan != null ? string.Empty : " " + CareerText.Num(w.Tier)) + ": "
                         + CareerText.Format("stadium.weeks_left", w.RemainingWeeks);
            }

            _stadiumInfo.text = s.Name + "\n" + CareerText.Format("career.capacity", CareerText.Count(s.Capacity)) + "\n"
                                + CareerText.Format("stadium.parking_spaces", CareerText.Count(s.ParkingSpaces)) + "\n"
                                + Locale.Get("stadium.pitch") + ": " + Locale.Get("pitch." + (int)s.Pitch) + "\n"
                                + CareerText.Format("stadium.levels", s.EquipmentLevel, s.ServicesLevel, s.ShopLevel)
                                + (works.Length > 0 ? "\n\n" + Locale.Get("stadium.in_progress") + works : string.Empty);
        }

        private void TapTickets(Vector2 p)
        {
            long step = (long)(_config.Attendance.ReferencePrice * (double)PriceStepShare);
            for (int i = 0; i < _levels.Length; i++)
            {
                if (_levels[i].Contains(p))
                {
                    Session.SetTicketLevel((TicketLevel)i);
                    _chosenPrice = MatchAttendanceCalculator.PriceOf((TicketLevel)i, _config.Attendance);
                    Host.SetStatus(CareerText.Format("tickets.level_set", Locale.Get("tickets.level." + i)));
                }
            }

            if (_minus.Contains(p)) { _chosenPrice = Math.Max(step, _chosenPrice - step); }
            else if (_plus.Contains(p)) { _chosenPrice += step; }
            else if (_apply.Contains(p))
            {
                Session.SetNextTicketPrice(_chosenPrice);
                Host.SetStatus(CareerText.Format("tickets.applied", CareerText.Price(_chosenPrice)));
            }
            else if (_stadiumButton.Contains(p))
            {
                Host.Open(CareerSection.Stadium);
                return;
            }

            RefreshTickets();
        }
    }
}

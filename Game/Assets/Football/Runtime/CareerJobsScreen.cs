using System.Linq;
using System.Collections.Generic;
using Football.Core.Career;
using Football.Core.Domain;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Mercado de técnicos: el contrato y el cartel del DT, las ofertas de otros clubes (se leen y se firman en la hoja del contrato) y los clubes que se
    /// quedaron sin técnico, a los que uno se puede postular. Desde acá se renuncia y, sin club, se dejan pasar los días hasta que llame alguno (D-283).
    /// </summary>
    public sealed class CareerJobsScreen : CareerPage
    {
        private const int Offers = 3, Vacant = 7, Figures = 4;
        private const float OfferTop = 652f, OfferStep = 196f, VacantTop = 712f, VacantStep = 76f;
        private const float OffersX = 645f, VacantX = 1575f, ListWidth = 610f, BottomY = 92f;
        private static readonly Color Better = new Color(0.149f, 0.478f, 0.310f); // verde de «mejor», con letra blanca encima
        private static readonly float[] FigureX = { 292f, 762f, 1232f, 1680f };

        private readonly Text[] _figure = new Text[Figures], _figureHint = new Text[Figures];
        private readonly GameObject[] _offer = new GameObject[Offers];
        private readonly ClubCrest[] _offerCrest = new ClubCrest[Offers];
        private readonly Text[] _offerName = new Text[Offers], _offerClub = new Text[Offers], _offerPay = new Text[Offers], _offerWhy = new Text[Offers];
        private readonly Image[] _clubTag = new Image[Offers], _payTag = new Image[Offers];
        private readonly UiButton[] _read = new UiButton[Offers], _decline = new UiButton[Offers];
        private readonly GameObject[] _vacancy = new GameObject[Vacant];
        private readonly ClubCrest[] _vacantCrest = new ClubCrest[Vacant];
        private readonly Text[] _vacantName = new Text[Vacant], _vacantInfo = new Text[Vacant], _vacantState = new Text[Vacant];
        private readonly UiButton[] _apply = new UiButton[Vacant];
        private readonly Text _offersTitle, _noOffers, _noVacant, _page;
        private readonly UiButton _previous, _next, _interest;
        private readonly CareerMarketFilters.OpenPicker _pick;
        private readonly UiButton[] _bottom = new UiButton[Figures];
        private readonly GameObject _ask;
        private readonly Text _askTitle, _askText;
        private readonly UiButton _askYes, _askNo;
        private List<CoachVacancy> _vacancies = new List<CoachVacancy>();
        private int _offset;

        /// <summary>Lo que hace cada botón de abajo según la situación del DT.</summary>
        private enum Step { None, Back, Contract, Resign, Tables, Inbox, Week, Wait, StayFree }

        private readonly Text _why; // por qué lo echaron
        private readonly Step[] _steps = new Step[Figures];

        /// <summary>Crea la pantalla (oculta).</summary>
        /// <param name="root">Área de diseño del contenedor.</param>
        /// <param name="host">Contenedor.</param>
        public CareerJobsScreen(Transform root, ICareerHost host, CareerMarketFilters.OpenPicker pick) : base(root, "OfertasTrabajo", host)
        {
            _pick = pick;
            Transform p = Panel;
            UiTheme.Frame(p, "Contrato", new Vector2(960f, 890f), new Vector2(1840f, 128f));
            for (int i = 0; i < Figures; i++)
            {
                UiKit.Label(p, "Rotulo" + i, new Vector2(FigureX[i], 930f), new Vector2(430f, 32f), Locale.Get("jobs.figure" + i), 22, UiTheme.TextDim, TextAnchor.MiddleLeft);
                _figure[i] = UiKit.Label(p, "Dato" + i, new Vector2(FigureX[i], 892f), new Vector2(430f, 46f), string.Empty, 34, UiTheme.Text, TextAnchor.MiddleLeft);
                _figureHint[i] = UiKit.Label(p, "Aclaracion" + i, new Vector2(FigureX[i], 853f), new Vector2(430f, 32f), string.Empty, 22, UiTheme.TextDim, TextAnchor.MiddleLeft);
            }

            UiTheme.Frame(p, "Ofertas", new Vector2(OffersX, 483f), new Vector2(1210f, 662f));
            _offersTitle = UiTheme.Heading(p, "TituloOfertas", new Vector2(OffersX, 782f), new Vector2(1140f, 44f), string.Empty, 30, UiTheme.Text);
            _noOffers = UiKit.Label(p, "SinOfertas", new Vector2(OffersX, 470f), new Vector2(1000f, 220f), string.Empty, 28, UiTheme.TextDim);
            for (int i = 0; i < Offers; i++)
            {
                BuildOffer(p, i);
            }

            UiTheme.Frame(p, "Vacantes", new Vector2(VacantX, 483f), new Vector2(ListWidth, 662f));
            UiTheme.Heading(p, "TituloVacantes", new Vector2(VacantX, 782f), new Vector2(ListWidth - 60f, 44f), Locale.Get("jobs.vacant_title"), 30, UiTheme.Text);
            _noVacant = UiKit.Label(p, "SinVacantes", new Vector2(VacantX, 470f), new Vector2(520f, 160f), Locale.Get("jobs.vacant_none"), 26, UiTheme.TextDim);
            for (int i = 0; i < Vacant; i++)
            {
                BuildVacancy(p, i);
            }

            _interest = UiKit.Button(p, "Interes", new Vector2(OffersX, 164f), new Vector2(710f, 48f), Locale.Get("jobs.interest"), 24, UiTheme.Button);
            _previous = UiKit.Button(p, "Anteriores", new Vector2(VacantX - 130f, 186f), new Vector2(110f, 48f), "<", 28, UiTheme.Button);
            _next = UiKit.Button(p, "Siguientes", new Vector2(VacantX + 130f, 186f), new Vector2(110f, 48f), ">", 28, UiTheme.Button);
            _page = UiKit.Label(p, "Pagina", new Vector2(VacantX, 186f), new Vector2(140f, 44f), string.Empty, 24, UiTheme.TextDim);
            for (int i = 0; i < _bottom.Length; i++)
            {
                _bottom[i] = UiKit.Button(p, "Abajo" + i, new Vector2(265f + i * 463.3f, BottomY), new Vector2(450f, 76f), string.Empty, 28, UiTheme.Button);
            }

            _why = UiKit.Label(p, "PorQue", new Vector2(1655f, BottomY), new Vector2(446f, 84f), string.Empty, 26, UiTheme.Danger);
            Transform ask = CreateGroup(root, "Pregunta"); // fuera de la pantalla: el velo tapa también la barra de arriba
            _ask = ask.gameObject;
            UiKit.Panel(ask, "Velo", UiKit.Reference * 0.5f, UiKit.FullScreenSize, new Color(0f, 0f, 0f, 0.78f));
            UiArt.Shape(UiKit.Panel(ask, "FondoTarjeta", new Vector2(960f, 540f), new Vector2(1180f, 480f), UiTheme.Card), UiArt.Chamfer); // opaco: el marco solo es translúcido
            UiTheme.FrameEdge(UiTheme.Frame(ask, "Tarjeta", new Vector2(960f, 540f), new Vector2(1180f, 480f))).color = UiTheme.Amber;
            _askTitle = UiKit.Label(ask, "Titulo", new Vector2(960f, 710f), new Vector2(1080f, 70f), string.Empty, 42, UiTheme.Text);
            _askText = UiKit.Label(ask, "Texto", new Vector2(960f, 555f), new Vector2(1060f, 200f), string.Empty, 28, UiTheme.Body);
            _askYes = UiKit.Button(ask, "Si", new Vector2(690f, 370f), new Vector2(480f, 84f), string.Empty, 30, UiTheme.AccentDark);
            _askNo = UiKit.Button(ask, "No", new Vector2(1230f, 370f), new Vector2(480f, 84f), Locale.Get("jobs.ask_no"), 30, UiTheme.Button);
            _ask.SetActive(false);
        }

        private void BuildOffer(Transform parent, int i)
        {
            Transform p = CreateGroup(parent, "Oferta" + i);
            _offer[i] = p.gameObject;
            float y = OfferTop - i * OfferStep;
            UiArt.Shape(UiKit.Panel(p, "Tarjeta", new Vector2(OffersX, y), new Vector2(1150f, 184f), UiTheme.Card), UiArt.Chamfer);
            _offerCrest[i] = new ClubCrest(p, new Vector2(148f, y), 128f);
            _offerName[i] = UiKit.Label(p, "Club", new Vector2(430f, y + 60f), new Vector2(400f, 48f), string.Empty, 34, UiTheme.Text, TextAnchor.MiddleLeft);
            _clubTag[i] = Tag(p, "MejorClub", new Vector2(738f, y + 60f), Locale.Get("jobs.tag_club"));
            _payTag[i] = Tag(p, "MejorSueldo", new Vector2(738f, y + 22f), Locale.Get("jobs.tag_pay"));
            _offerClub[i] = UiKit.Label(p, "Nivel", new Vector2(430f, y + 18f), new Vector2(400f, 36f), string.Empty, 24, UiTheme.Body, TextAnchor.MiddleLeft);
            _offerPay[i] = UiKit.Label(p, "Sueldo", new Vector2(535f, y - 22f), new Vector2(610f, 38f), string.Empty, 26, UiTheme.Gold, TextAnchor.MiddleLeft);
            _offerWhy[i] = UiKit.Label(p, "Motivo", new Vector2(535f, y - 62f), new Vector2(610f, 34f), string.Empty, 22, UiTheme.TextDim, TextAnchor.MiddleLeft);
            _read[i] = UiKit.Button(p, "VerContrato", new Vector2(1032f, y + 42f), new Vector2(350f, 76f), Locale.Get("jobs.read"), 28, UiTheme.AccentDark);
            _decline[i] = UiKit.Button(p, "Rechazar", new Vector2(1032f, y - 44f), new Vector2(350f, 68f), Locale.Get("jobs.decline"), 26, UiTheme.Button);
        }

        private static Image Tag(Transform parent, string name, Vector2 center, string text)
        {
            Image tag = UiArt.Shape(UiKit.Panel(parent, name, center, new Vector2(196f, 32f), Better), UiArt.Chamfer);
            UiKit.Label(tag.transform, "Texto", new Vector2(98f, 16f), new Vector2(184f, 28f), text, 20, Color.white);
            return tag;
        }

        private void BuildVacancy(Transform parent, int i)
        {
            Transform p = CreateGroup(parent, "Vacante" + i);
            _vacancy[i] = p.gameObject;
            float y = VacantTop - i * VacantStep;
            _vacantCrest[i] = new ClubCrest(p, new Vector2(1320f, y), 56f);
            _vacantName[i] = UiKit.Label(p, "Club", new Vector2(1483f, y + 15f), new Vector2(256f, 36f), string.Empty, 26, UiTheme.Text, TextAnchor.MiddleLeft);
            _vacantInfo[i] = UiKit.Label(p, "Dato", new Vector2(1483f, y - 18f), new Vector2(256f, 32f), string.Empty, 21, UiTheme.TextDim, TextAnchor.MiddleLeft);
            _apply[i] = UiKit.Button(p, "Postularme", new Vector2(1735f, y), new Vector2(250f, 62f), string.Empty, 24, UiTheme.AccentDark);
            _vacantState[i] = UiKit.Label(p, "Estado", new Vector2(1735f, y), new Vector2(250f, 60f), string.Empty, 22, UiTheme.TextDim);
        }

        /// <summary>Hay una pregunta abierta: nada más recibe toques.</summary>
        public bool ModalOpen => Visible && _ask.activeSelf;

        /// <summary>Cierra la pregunta abierta sin hacer nada.</summary>
        /// <returns>Verdadero si había una.</returns>
        public bool CloseModal()
        {
            bool open = ModalOpen;
            _ask.SetActive(false);
            return open;
        }

        /// <inheritdoc />
        public override void SetVisible(bool visible)
        {
            _offset = visible ? _offset : 0;
            _ask.SetActive(false);
            base.SetVisible(visible);
        }

        /// <inheritdoc />
        public override void Refresh()
        {
            if (Session == null)
            {
                return;
            }

            RefreshContract();
            RefreshOffers();
            RefreshVacancies();
            RefreshSteps();
        }

        private void RefreshContract()
        {
            ManagerContract c = Session.MyContract;
            bool free = !Session.HasClub;
            _figure[0].text = free ? Locale.Get("jobs.free") : Data.Club(Data.UserClubId).Name;
            _figureHint[0].text = free ? FreeSince()
                : Data.Manager.Sacked ? Locale.Get("jobs.sacked") : CareerText.Format("jobs.since", CareerText.Date(c.Since));
            _figureHint[0].color = Data.Manager.Sacked ? UiTheme.Danger : UiTheme.TextDim;
            _figure[1].text = free || Data.Manager.Sacked ? "—" : CareerText.Format("jobs.per_week", CareerText.Price(c.WeeklyWage));
            _figureHint[1].text = free || Data.Manager.Sacked ? Locale.Get("jobs.no_contract") : CareerText.Format("jobs.until", ContractText.Ends(c.End));
            _figure[2].text = CareerText.Num(Mathf.RoundToInt(Session.Prestige)) + " / 100";
            _figureHint[2].text = Locale.Get("jobs.prestige_hint");
            PerformanceLevel level = Session.PerformanceLevel;
            _figure[3].text = Locale.Get("jobs.performance." + level);
            _figure[3].color = level == PerformanceLevel.Above ? StatusColors.Good : level == PerformanceLevel.Below ? StatusColors.Bad : UiTheme.Text;
            _figureHint[3].text = Locale.Get("jobs.performance_hint." + level);
        }

        private string FreeSince()
        {
            int days = Session.DaysWithoutClub;
            return Session.LastClub == null ? string.Empty : CareerText.Format(days == 0 ? "jobs.free_today" : days == 1 ? "jobs.free_yesterday" : "jobs.free_since", Session.LastClub.Name, days);
        }

        private string Level(int clubId)
        {
            if (clubId < 0) return TeamCatalog.CountryLabel(Data.Club(clubId).Country);
            int place = Session.LeaguePlace(clubId);
            string division = Locale.Get(Data.Club(clubId).Division == 2 ? "jobs.second" : "jobs.first");
            return place > 0 ? CareerText.Format("jobs.place", place, division) : division;
        }

        private void RefreshOffers()
        {
            Club target = Data.Club(Session.JobInterest);
            _interest.Label.text = target == null ? Locale.Get("jobs.interest") : CareerText.Format("jobs.interest_pending", target.Name);
            _interest.SetVisible(!Data.Manager.Sacked);
            IReadOnlyList<JobOffer> offers = Session.JobOffers;
            _offersTitle.text = offers.Count == 0 ? Locale.Get("jobs.title") : CareerText.Format("jobs.title_count", offers.Count);
            _noOffers.gameObject.SetActive(offers.Count == 0);
            _noOffers.text = Locale.Get(Data.Manager.Sacked ? "jobs.none_sacked" : Session.HasClub ? "jobs.none" : "jobs.none_free");
            int own = Session.HasClub ? Data.UserClubId : Session.LastClub != null ? Session.LastClub.Id : 0;
            for (int i = 0; i < Offers; i++)
            {
                bool shown = i < offers.Count;
                _offer[i].SetActive(shown);
                if (!shown)
                {
                    continue;
                }

                JobOffer o = offers[i];
                Club club = Data.Club(o.ClubId);
                _offerCrest[i].Set(TeamOf(club));
                _offerName[i].text = club.Name;
                int reputation = Session.ReputationOf(club.Id);
                _offerClub[i].text = Level(club.Id) + "  ·  " + (own > 0
                    ? CareerText.Format("jobs.reputation_vs", Mathf.RoundToInt(Data.Finances[own].Reputation), reputation) : CareerText.Format("jobs.reputation", reputation));
                _offerPay[i].text = CareerText.Format(Session.HasClub ? "jobs.pay_vs" : "jobs.pay", CareerText.Price(o.WeeklyWage), CareerText.Price(Session.MyContract.WeeklyWage), ContractText.Length(Session.MonthsUntil(o.End)));
                _offerWhy[i].text = CareerText.Format("jobs.demands", ContractText.Demand(o.Demand).ToLowerInvariant()) + (o.Expires > Data.Today ? "  ·  " + CareerText.Format("jobs.waits", CareerText.ShortDate(o.Expires)) : string.Empty);
                _clubTag[i].gameObject.SetActive(Session.IsBetterClub(o));
                _payTag[i].gameObject.SetActive(Session.HasClub && Session.IsBetterPay(o));
            }
        }

        private void RefreshVacancies()
        {
            _vacancies = Session.Vacancies;
            if (_offset >= _vacancies.Count)
            {
                _offset = 0;
            }

            _noVacant.gameObject.SetActive(_vacancies.Count == 0);
            int pages = Mathf.Max(1, (_vacancies.Count + Vacant - 1) / Vacant);
            _page.text = pages > 1 ? CareerText.Format("career.page", _offset / Vacant + 1, pages) : string.Empty;
            _previous.SetVisible(pages > 1);
            _next.SetVisible(pages > 1);
            for (int i = 0; i < Vacant; i++)
            {
                bool shown = _offset + i < _vacancies.Count;
                _vacancy[i].SetActive(shown);
                if (!shown)
                {
                    continue;
                }

                CoachVacancy v = _vacancies[_offset + i];
                Club club = Data.Club(v.ClubId);
                _vacantCrest[i].Set(TeamOf(club));
                _vacantName[i].text = ClubLabel(club, 18);
                _vacantInfo[i].text = CareerText.Format("jobs.vacant_info", Session.ReputationOf(club.Id), CareerText.Price(Session.WageAt(club.Id)));
                bool can = Session.CanApply(club.Id), longShot = Session.OutlookOf(club.Id) == ApplyOutlook.LongShot;
                _apply[i].SetVisible(can);
                _apply[i].Label.text = Locale.Get(longShot ? "jobs.try" : "jobs.apply");
                _apply[i].Background.color = longShot ? UiTheme.Button : UiTheme.AccentDark;
                _vacantState[i].gameObject.SetActive(!can);
                _vacantState[i].text = can ? string.Empty : Locale.Get("jobs.state." + StateOf(v));
            }
        }

        private string StateOf(CoachVacancy v)
        {
            foreach (JobOffer o in Session.JobOffers)
            {
                if (o.ClubId == v.ClubId)
                {
                    return "wants";
                }
            }

            if (!Session.HasClub && Session.LastClub != null && Session.LastClub.Id == v.ClubId)
            {
                return "former";
            }

            return v.Closed ? v.Applied ? "closed" : "refused" : v.Applied ? "waiting" : Data.Manager.Sacked ? "sacked" : "reach";
        }

        private void RefreshSteps()
        {
            _why.gameObject.SetActive(Data.Manager.Sacked);
            if (Data.Manager.Sacked)
            {
                SetSteps(Step.StayFree, Step.Tables, Step.Inbox, Step.None);
                ClubDemand over = Session.SackedOver();
                _why.text = over == null ? Locale.Get("jobs.sacked_why.other") : CareerText.Format("jobs.sacked_why." + (int)over.Category, over.Place);
            }
            else if (Session.HasClub)
            {
                SetSteps(Step.Back, Step.Contract, Step.None, Session.CanResign ? Step.Resign : Step.None);
            }
            else
            {
                SetSteps(Step.Tables, Step.Inbox, Step.Week, Step.Wait);
            }
        }

        private void SetSteps(params Step[] steps)
        {
            for (int i = 0; i < _bottom.Length; i++)
            {
                _steps[i] = steps[i];
                _bottom[i].SetVisible(steps[i] != Step.None);
                if (steps[i] != Step.None)
                {
                    _bottom[i].Label.text = Locale.Get("jobs.step." + steps[i]);
                    _bottom[i].Background.color = steps[i] == Step.Resign ? UiTheme.Danger : steps[i] == Step.Wait || steps[i] == Step.StayFree ? UiTheme.AccentDark : UiTheme.Button;
                }
            }
        }

        private void PickInterest()
        {
            List<Club> clubs = Session.JobInterestClubs();
            string[] countries = clubs.Select(c => c.Country).Distinct().OrderBy(TeamCatalog.CountryLabel).ToArray();
            _pick(Locale.Get("jobs.country"), countries.Select(TeamCatalog.CountryLabel).ToArray(), -1, i =>
            {
                Club[] candidates = clubs.Where(c => c.Country == countries[i]).ToArray();
                _pick(Locale.Get("jobs.interest"), candidates.Select(c => c.Name).ToArray(), -1, j =>
                {
                    if (!Session.ExpressJobInterest(candidates[j].Id)) return;
                    Host.SetStatus(CareerText.Format("jobs.interest_pending", candidates[j].Name));
                    Refresh();
                    Host.Request(CareerAction.AutoSave);
                });
            });
        }

        /// <inheritdoc />
        public override void Tap(Vector2 p)
        {
            if (_ask.activeSelf)
            {
                TapQuestion(p);
                return;
            }

            if (_interest.Contains(p)) { PickInterest(); return; }

            for (int i = 0; i < Offers && i < Session.JobOffers.Count; i++)
            {
                if (TapOffer(Session.JobOffers[i], i, p))
                {
                    return;
                }
            }

            for (int i = 0; i < Vacant && _offset + i < _vacancies.Count; i++)
            {
                if (_apply[i].Root.activeSelf && _apply[i].Contains(p))
                {
                    int club = _vacancies[_offset + i].ClubId;
                    if (Session.ApplyForJob(club))
                    {
                        Done(CareerText.Format("jobs.applied", Data.Club(club).Name));
                    }

                    return;
                }
            }

            if (_previous.Root.activeSelf && (_previous.Contains(p) || _next.Contains(p)))
            {
                int pages = (_vacancies.Count + Vacant - 1) / Vacant, page = _offset / Vacant + (_next.Contains(p) ? 1 : pages - 1);
                _offset = page % pages * Vacant;
                Refresh();
                return;
            }

            for (int i = 0; i < _bottom.Length; i++)
            {
                if (_steps[i] != Step.None && _bottom[i].Contains(p))
                {
                    Do(_steps[i]);
                    return;
                }
            }
        }

        private bool TapOffer(JobOffer offer, int i, Vector2 p)
        {
            string club = Data.Club(offer.ClubId).Name;
            if (_read[i].Contains(p))
            {
                Host.OpenCoachContract(offer.ClubId, CareerSection.JobOffers);
                return true;
            }

            if (_decline[i].Contains(p))
            {
                Session.DeclineJob(offer.ClubId);
                Done(CareerText.Format("jobs.declined", club));
                return true;
            }

            return false;
        }

        private void Do(Step step)
        {
            switch (step)
            {
                case Step.Back:
                    Host.Open(Host.TakeBack(CareerSection.Hub));
                    break;
                case Step.Contract:
                    Host.OpenCoachContract(0, CareerSection.JobOffers);
                    break;
                case Step.Resign:
                    float cost = Session.ResignCost;
                    string club = Data.Club(Data.UserClubId).Name;
                    Ask(CareerText.Format("jobs.resign_title", club),
                        CareerText.Format("jobs.resign_text", club) + " " + (cost > 0f ? CareerText.Format("jobs.resign_cost", Mathf.RoundToInt(cost)) : Locale.Get("jobs.resign_free")),
                        Locale.Get("jobs.resign_yes"), UiTheme.Danger);
                    break;
                case Step.Tables:
                    Host.OpenFrom(CareerSection.Standings, CareerSection.JobOffers);
                    break;
                case Step.Inbox:
                    Host.OpenFrom(CareerSection.Inbox, CareerSection.JobOffers);
                    break;
                case Step.StayFree:
                    Session.StayWithoutClub();
                    Done(Locale.Get("jobs.now_free"));
                    break;
                default:
                    Wait(step == Step.Week ? 7 : 0);
                    break;
            }
        }

        private void Wait(int days)
        {
            SimulationSummary r = Session.WaitForOffer(days);
            Done(r.Stop == SimulationStop.JobOffer ? CareerText.Format("jobs.offer_came", Data.Club(Session.JobOffers[Session.JobOffers.Count - 1].ClubId).Name)
                : CareerText.Format("jobs.nobody_called", r.Days));
        }

        private void Ask(string title, string text, string yes, Color color)
        {
            _askTitle.text = title;
            _askText.text = text;
            _askYes.Label.text = yes;
            _askYes.Background.color = color;
            _ask.SetActive(true);
            _ask.transform.SetAsLastSibling();
        }

        private void TapQuestion(Vector2 p)
        {
            if (_askYes.Contains(p))
            {
                _ask.SetActive(false);
                if (Session.Resign())
                {
                    Done(Locale.Get("jobs.now_free"));
                }
            }
            else if (_askNo.Contains(p))
            {
                _ask.SetActive(false);
            }
        }

        private void Done(string status)
        {
            Host.Open(CareerSection.JobOffers); // redibuja también la barra: sin club solo queda el mercado de técnicos
            Host.SetStatus(status);
            Host.Request(CareerAction.AutoSave);
        }
    }
}

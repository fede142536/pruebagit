using System;
using System.Collections.Generic;
using Football.Core.Career;
using Football.Core.Domain;
using Football.Core.Management;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>Textos del contrato del DT (los usan la hoja del contrato y el mercado de técnicos).</summary>
    public static class ContractText
    {
        private const int YearMonths = 12, HalfFrom = 3, HalfTo = 9;

        /// <summary>Lo que exige el club: «Terminar entre los 7 primeros», «Ascender a Primera» o «No descender».</summary>
        /// <param name="demand">Exigencia.</param>
        public static string Demand(ClubDemand demand) => CareerText.Format("objective.target." + (int)demand.Category, demand.Place);

        /// <summary>Cuánto dura: «6 meses», «1 año», «1 año y medio», «2 años».</summary>
        /// <param name="months">Meses.</param>
        public static string Length(int months)
        {
            if (months < YearMonths)
            {
                return months == 1 ? Locale.Get("contract.month") : CareerText.Format("contract.months", months);
            }

            int years = months / YearMonths, rest = months % YearMonths;
            years += rest >= HalfTo ? 1 : 0;
            string text = years == 1 ? Locale.Get("contract.year") : CareerText.Format("contract.years", years);
            return rest >= HalfFrom && rest < HalfTo ? CareerText.Format("contract.half", text) : text;
        }

        /// <summary>Cuándo vence: «fines de junio de 2028».</summary>
        /// <param name="end">Fecha.</param>
        public static string Ends(DateTime end) => CareerText.Format(end.Month <= YearMonths / 2 ? "contract.ends_june" : "contract.ends_december", end.Year);
    }

    /// <summary>
    /// La hoja del contrato del DT, una sola para todo: la propuesta del club al empezar la carrera, la oferta de otro club, la renovación y el contrato vigente.
    /// A la izquierda, sueldo y duración; a la derecha, lo que el club exige para seguir en el cargo y lo demás que mira la directiva. Abajo se firma, se pide una
    /// mejora (una sola vez) o se rechaza (D-339).
    /// </summary>
    public sealed class CareerContractScreen : CareerPage
    {
        private const int Terms = 5, Others = 4, Asks = 3;
        private const float LeftX = 485f, RightX = 1410f, BottomY = 92f, AskY = 214f;
        private readonly ClubCrest _crest;
        private readonly Text _club, _level, _why, _demand, _later, _rule, _othersTitle, _note, _askTitle;
        private readonly Text[] _term = new Text[Terms], _value = new Text[Terms], _other = new Text[Others], _otherTarget = new Text[Others];
        private readonly UiButton[] _asks = new UiButton[Asks];
        private readonly UiButton _back, _refuse, _sign;
        private CareerConfig _config = new CareerConfig();
        private int _offerClub;   // 0: lo propio (la propuesta que espera o el contrato vigente)
        private int _armed;       // 1: el próximo toque firma y deja su club; 2: rechaza renovar

        /// <summary>Crea la pantalla (oculta).</summary>
        /// <param name="root">Área de diseño del contenedor.</param>
        /// <param name="host">Contenedor.</param>
        public CareerContractScreen(Transform root, ICareerHost host) : base(root, "ContratoDT", host)
        {
            Transform p = Panel;
            UiTheme.Frame(p, "Hoja", new Vector2(LeftX, 610f), new Vector2(890f, 690f));
            _crest = new ClubCrest(p, new Vector2(145f, 855f), 150f);
            _club = UiKit.Label(p, "Club", new Vector2(575f, 895f), new Vector2(670f, 58f), string.Empty, 42, UiTheme.Text, TextAnchor.MiddleLeft);
            _level = UiKit.Label(p, "Nivel", new Vector2(575f, 845f), new Vector2(670f, 40f), string.Empty, 26, UiTheme.TextDim, TextAnchor.MiddleLeft);
            _why = UiKit.Label(p, "Motivo", new Vector2(575f, 802f), new Vector2(670f, 40f), string.Empty, 26, UiTheme.Gold, TextAnchor.MiddleLeft);
            for (int i = 0; i < Terms; i++)
            {
                float y = 700f - i * 92f;
                UiKit.Panel(p, "Renglon" + i, new Vector2(LeftX, y + 46f), new Vector2(810f, 2f), UiTheme.Line);
                _term[i] = UiKit.Label(p, "Rotulo" + i, new Vector2(230f, y), new Vector2(300f, 44f), string.Empty, 26, UiTheme.TextDim, TextAnchor.MiddleLeft);
                _value[i] = UiKit.Label(p, "Dato" + i, new Vector2(630f, y), new Vector2(520f, 60f), string.Empty, 30, UiTheme.Text, TextAnchor.MiddleRight);
            }

            UiTheme.Frame(p, "Exigencias", new Vector2(RightX, 610f), new Vector2(930f, 690f));
            UiTheme.Heading(p, "TituloExigencia", new Vector2(RightX, 915f), new Vector2(860f, 48f), Locale.Get("contract.demands"), 32, UiTheme.Text);
            UiArt.Shape(UiKit.Panel(p, "FondoExcluyente", new Vector2(RightX, 770f), new Vector2(860f, 220f), UiTheme.Card), UiArt.Chamfer);
            UiKit.Panel(p, "BordeExcluyente", new Vector2(RightX - 424f, 770f), new Vector2(8f, 200f), UiTheme.Danger);
            UiKit.Label(p, "Excluyente", new Vector2(RightX + 10f, 850f), new Vector2(810f, 38f), Locale.Get("contract.required"), 26, UiTheme.Danger, TextAnchor.MiddleLeft);
            _demand = UiKit.Label(p, "Exigencia", new Vector2(RightX + 10f, 802f), new Vector2(810f, 54f), string.Empty, 38, UiTheme.Text, TextAnchor.MiddleLeft);
            _later = UiKit.Label(p, "Despues", new Vector2(RightX + 10f, 752f), new Vector2(810f, 38f), string.Empty, 26, UiTheme.Gold, TextAnchor.MiddleLeft);
            _rule = UiKit.Label(p, "Regla", new Vector2(RightX + 10f, 700f), new Vector2(810f, 66f), Locale.Get("contract.rule"), 25, UiTheme.Body, TextAnchor.MiddleLeft);
            _othersTitle = UiKit.Label(p, "TituloDemas", new Vector2(RightX, 622f), new Vector2(850f, 40f), Locale.Get("contract.others"), 27, UiTheme.Accent, TextAnchor.MiddleLeft);
            for (int i = 0; i < Others; i++)
            {
                float y = 572f - i * 52f;
                _other[i] = UiKit.Label(p, "Otro" + i, new Vector2(1145f, y), new Vector2(320f, 44f), string.Empty, 25, UiTheme.Text, TextAnchor.MiddleLeft);
                _otherTarget[i] = UiKit.Label(p, "Meta" + i, new Vector2(1575f, y), new Vector2(520f, 44f), string.Empty, 25, UiTheme.TextDim, TextAnchor.MiddleRight);
            }

            _note = UiKit.Label(p, "Aviso", new Vector2(RightX, 325f), new Vector2(850f, 80f), string.Empty, 25, UiTheme.TextDim, TextAnchor.MiddleLeft);
            _askTitle = UiKit.Label(p, "TituloPedir", new Vector2(310f, AskY), new Vector2(540f, 76f), string.Empty, 27, UiTheme.Text, TextAnchor.MiddleLeft);
            for (int i = 0; i < Asks; i++)
            {
                _asks[i] = UiKit.Button(p, "Pedir" + i, new Vector2(790f + i * 435f, AskY), new Vector2(420f, 76f), Locale.Get("contract.ask." + i), 28, UiTheme.Button);
            }

            _back = UiKit.Button(p, "Volver", new Vector2(230f, BottomY), new Vector2(380f, 86f), Locale.Get("career.back"), 30, UiTheme.Button);
            _refuse = UiKit.Button(p, "Rechazar", new Vector2(700f, BottomY), new Vector2(520f, 86f), string.Empty, 30, UiTheme.Button);
            _sign = UiKit.Button(p, "Firmar", new Vector2(1425f, BottomY), new Vector2(900f, 86f), string.Empty, 34, UiTheme.AccentDark);
        }

        /// <summary>Parámetros (textos de las metas y umbral de despido).</summary>
        /// <param name="config">Configuración de la carrera.</param>
        public void Configure(CareerConfig config) => _config = config ?? new CareerConfig();

        /// <summary>Elige qué contrato se lee.</summary>
        /// <param name="clubId">Club que hizo una oferta, o 0 para el propio.</param>
        public void Choose(int clubId) => _offerClub = clubId;

        /// <inheritdoc />
        public override void SetVisible(bool visible)
        {
            _armed = 0;
            base.SetVisible(visible);
        }

        // La propuesta que se está leyendo; null si es el contrato vigente.
        private JobOffer Offer => _offerClub != 0 ? Session.OfferOf(_offerClub) : Session.Proposal;

        private bool FromAnother(JobOffer o) => o != null && o.Reason != JobOfferReason.Renewal && o.Reason != JobOfferReason.Opening;

        // Firmar implica dejar el club que se dirige hoy.
        private bool Leaves(JobOffer o) => FromAnother(o) && Session.HasClub && !Data.Manager.Sacked;

        /// <inheritdoc />
        public override void Refresh()
        {
            JobOffer o = Session == null ? null : Offer;
            if (Session == null || (o == null && !Session.HasClub))
            {
                return;
            }

            ManagerContract mine = Session.MyContract;
            int clubId = o != null ? o.ClubId : Data.UserClubId;
            Club club = Data.Club(clubId);
            ClubDemand demand = o != null ? o.Demand : Session.DemandNow, later = o == null ? mine.Demand : o.Reason == JobOfferReason.Renewal || clubId < 0 ? demand : Session.LaterDemand(clubId, demand);
            _crest.Set(TeamOf(club));
            _club.text = club.Name;
            int place = Session.LeaguePlace(clubId);
            string division = clubId < 0 ? TeamCatalog.CountryLabel(club.Country) : Locale.Get(club.Division == 2 ? "jobs.second" : "jobs.first");
            _level.text = Locale.Get("career.tier." + (int)Session.TierOf(clubId)) + "  ·  " + (place > 0 ? CareerText.Format("jobs.place", place, division) : division);
            _why.text = o != null ? Locale.Get("jobs.reason." + o.Reason) + (o.Expires > Data.Today && o.Reason != JobOfferReason.Opening ? "  ·  " + CareerText.Format("contract.answer", CareerText.ShortDate(o.Expires)) : string.Empty)
                : mine.Leaving ? Locale.Get("contract.leaving") : CareerText.Format("jobs.since", CareerText.Date(mine.Since));
            ShowTerms(o, mine);
            ShowDemands(o, clubId, demand, later);
            ShowButtons(o);
        }

        private void ShowTerms(JobOffer o, ManagerContract mine)
        {
            DateTime end = o != null ? o.End : mine.End;
            bool renewal = o != null && o.Reason == JobOfferReason.Renewal, change = o != null && Session.HasClub && o.Reason != JobOfferReason.Opening;
            long wage = o != null ? o.WeeklyWage : mine.WeeklyWage;
            Term(0, "contract.wage", change && mine.WeeklyWage != wage ? CareerText.Price(mine.WeeklyWage) + " → " + CareerText.Price(wage) : CareerText.Price(wage));
            Term(1, o != null ? "contract.length" : "contract.left", renewal ? CareerText.Format("contract.more", ContractText.Length(Session.MonthsUntil(end) - Session.MonthsUntil(mine.End)))
                : ContractText.Length(Session.MonthsUntil(end)));
            Term(2, "contract.until", ContractText.Ends(end));
            Term(3, "contract.severance", Locale.Get("contract.severance_half"));
            Term(4, o != null ? "contract.standing" : "contract.performance", o != null
                ? CareerText.Format("contract.standing_vs", Mathf.RoundToInt(Session.Prestige), Session.ReputationOf(o.ClubId)) : Locale.Get("jobs.performance." + Session.PerformanceLevel));
        }

        private void Term(int i, string key, string value)
        {
            _term[i].text = Locale.Get(key);
            _value[i].text = value;
        }

        private void ShowDemands(JobOffer o, int clubId, ClubDemand demand, ClubDemand later)
        {
            _demand.text = ContractText.Demand(demand);
            BoardSnapshot now = o == null ? Session.BoardSnapshot() : default;
            List<BoardObjective> list = clubId < 0 ? new List<BoardObjective>() : Session.ObjectivesWith(clubId, demand);
            bool met = o == null && BoardExpectations.Progress(list[0], now) >= 1f;
            _later.text = !later.Same(demand) ? CareerText.Format("contract.later", ContractText.Demand(later).ToLowerInvariant())
                : o != null ? (o.Reason == JobOfferReason.Renewal ? Locale.Get("contract.from_next") : string.Empty) : BoardText.Current(list[0].Category, now) + (now.Position > 0 ? "  ·  " + Locale.Get(met ? "contract.met" : "contract.not_met") : string.Empty);
            _later.color = o != null || !later.Same(demand) || now.Position <= 0 ? UiTheme.Gold : met ? StatusColors.Good : StatusColors.Bad;
            for (int i = 0; i < Others; i++)
            {
                BoardObjective other = i + 1 < list.Count ? list[i + 1] : null;
                _other[i].text = other == null ? string.Empty : BoardText.Category(other.Category);
                _otherTarget[i].text = other == null ? string.Empty : BoardText.Target(other, _config);
            }

            _note.text = CareerText.Format("contract.note", Mathf.RoundToInt(_config.Board.FireThreshold));
        }

        private void ShowButtons(JobOffer o)
        {
            bool opening = o != null && o.Reason == JobOfferReason.Opening, renewal = o != null && o.Reason == JobOfferReason.Renewal;
            bool negotiate = o != null && o.ClubId > 0;
            _askTitle.gameObject.SetActive(negotiate);
            _askTitle.text = Locale.Get(o != null && o.Asked ? "contract.asked" : "contract.ask_title");
            for (int i = 0; i < Asks; i++)
            {
                _asks[i].SetVisible(negotiate);
                _asks[i].Label.color = Session.CanAsk(o, (ContractAsk)i) ? UiTheme.Text : UiTheme.TextMuted;
            }

            _back.SetVisible(!opening);
            _refuse.SetVisible(o != null && !opening);
            _refuse.Label.text = Locale.Get(renewal ? (_armed == 2 ? "contract.sure" : "contract.no_renewal") : "jobs.decline");
            _refuse.Background.color = _armed == 2 ? UiTheme.Danger : UiTheme.Button;
            _sign.Label.text = o == null ? Locale.Get("career.menu.jobs").ToUpperInvariant()
                : _armed == 1 ? CareerText.Format("contract.sign_leave", ClubLabel(Data.Club(Data.UserClubId), 20)) : Locale.Get("contract.sign");
            _sign.Background.color = _armed == 1 ? UiTheme.Danger : UiTheme.AccentDark;
        }

        /// <inheritdoc />
        public override void Tap(Vector2 p)
        {
            JobOffer o = Offer;
            if (_sign.Contains(p))
            {
                Sign(o);
            }
            else if (_back.Root.activeSelf && _back.Contains(p))
            {
                Host.Open(Host.TakeBack(CareerSection.Hub));
            }
            else if (_refuse.Root.activeSelf && _refuse.Contains(p))
            {
                Refuse(o);
            }
            else if (o != null)
            {
                for (int i = 0; i < Asks; i++)
                {
                    if (_asks[i].Contains(p))
                    {
                        Ask(o, (ContractAsk)i);
                        return;
                    }
                }
            }
        }

        private void Sign(JobOffer o)
        {
            if (o == null)
            {
                Host.OpenFrom(CareerSection.JobOffers, CareerSection.CoachContract);
                return;
            }

            if (Leaves(o) && _armed != 1)
            {
                _armed = 1; // dejar un club no se puede deshacer: pide un segundo toque
                Refresh();
                Host.SetStatus(CareerText.Format("contract.sign_warning", Data.Club(Data.UserClubId).Name));
                return;
            }

            if (o.ClubId < 0 && Host is CareerScreen screen)
            {
                screen.AcceptInternationalJob(o.ClubId);
                return;
            }

            bool another = FromAnother(o);
            string club = Data.Club(o.ClubId).Name;
            if (!(another ? Session.AcceptJob(o.ClubId) : Session.SignProposal()))
            {
                return;
            }

            _offerClub = 0;
            Host.Open(Session.Sponsors.NeedsChoice ? CareerSection.Sponsor : CareerSection.Hub);
            Host.SetStatus(CareerText.Format(another ? "jobs.accepted" : o.Reason == JobOfferReason.Renewal ? "contract.renewed" : "contract.signed", club));
            Host.Request(CareerAction.AutoSave);
        }

        private void Refuse(JobOffer o)
        {
            if (o == null)
            {
                return;
            }

            string club = Data.Club(o.ClubId).Name;
            if (FromAnother(o))
            {
                Session.DeclineJob(o.ClubId);
                _offerClub = 0;
                Host.Open(CareerSection.JobOffers);
                Host.SetStatus(CareerText.Format("jobs.declined", club));
                Host.Request(CareerAction.AutoSave);
                return;
            }

            if (_armed != 2)
            {
                _armed = 2;
                Refresh();
                Host.SetStatus(CareerText.Format("contract.leave_warning", ContractText.Ends(Session.MyContract.End)));
                return;
            }

            _armed = 0;
            Session.DeclineRenewal();
            Host.Open(Session.HasClub ? CareerSection.CoachContract : CareerSection.JobOffers);
            Host.SetStatus(CareerText.Format("contract.not_renewing", club));
            Host.Request(CareerAction.AutoSave);
        }

        private void Ask(JobOffer o, ContractAsk ask)
        {
            _armed = 0;
            string club = Data.Club(o.ClubId).Name;
            if (o.Asked)
            {
                Host.SetStatus(Locale.Get("jobs.asked_once"));
            }
            else if (!Session.CanAsk(o, ask))
            {
                Host.SetStatus(Locale.Get("contract.cannot_ease"));
            }
            else
            {
                bool yes = Session.AskForMore(o.ClubId, ask);
                Host.SetStatus(!yes ? CareerText.Format("contract.ask_no", club) : CareerText.Format("contract.ask_yes." + (int)ask, club,
                    ask == ContractAsk.Pay ? CareerText.Price(o.WeeklyWage) : ask == ContractAsk.Time ? ContractText.Ends(o.End) : ContractText.Demand(o.Demand).ToLowerInvariant()));
                Host.Request(CareerAction.AutoSave);
            }

            Refresh();
        }
    }
}

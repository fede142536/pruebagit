using Football.Core.Career;
using Football.Core.Common;
using Football.Core.Domain;
using Football.Core.Management;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// La previa del próximo partido oficial en una sola pantalla: quién dirige y cómo, si hay VAR, el clima y el estado de la cancha, y el viaje con las formas de hacerlo.
    /// Se abre desde la tarjeta del partido, desde las noticias del viaje y desde el menú de temporada. Sin lógica: pregunta y ordena a <see cref="CareerSession"/>.
    /// </summary>
    public sealed class CareerMatchdayScreen : CareerPage
    {
        private const int Plans = 3;
        private const float CardY = 465f, CardWidth = 600f, CardHeight = 660f, CardTop = 752f, TextWidth = 540f, RefereeX = 340f, PitchX = 960f, TripX = 1580f;
        private const float PlanTop = 505f, PlanStep = 116f, PlanHeight = 106f, WornFrom = 0.3f, BadFrom = 0.6f;

        private readonly ClubCrest _homeCrest, _awayCrest;
        private readonly Text _names, _when, _none;
        private readonly GameObject _cards;
        private readonly Text _referee, _style, _styleHow, _record, _var, _varHow, _weather, _venue, _wear, _wearHow, _trip, _tripHow;
        private readonly UiBar _wearBar;
        private readonly UiButton _back, _stadium;
        private readonly UiButton[] _plan = new UiButton[Plans];
        private readonly Text[] _planName = new Text[Plans], _planCost = new Text[Plans], _planEffect = new Text[Plans];
        private Fixture _match;

        /// <summary>Crea la pantalla (oculta).</summary>
        /// <param name="root">Área de diseño del contenedor.</param>
        /// <param name="host">Contenedor.</param>
        public CareerMatchdayScreen(Transform root, ICareerHost host) : base(root, "Previa", host)
        {
            Transform p = Panel;
            UiTheme.Frame(p, "Encabezado", new Vector2(960f, 890f), new Vector2(1840f, 140f));
            UiTheme.Heading(p, "Titulo", new Vector2(270f, 890f), new Vector2(400f, 64f), Locale.Get("matchday.title"), 48, UiTheme.Text);
            _homeCrest = new ClubCrest(p, new Vector2(560f, 890f), 100f);
            _awayCrest = new ClubCrest(p, new Vector2(1780f, 890f), 100f);
            _names = UiKit.Label(p, "Partido", new Vector2(1170f, 912f), new Vector2(1080f, 54f), string.Empty, 36, UiTheme.Text);
            _when = UiKit.Label(p, "Cuando", new Vector2(1170f, 862f), new Vector2(1080f, 40f), string.Empty, 27, UiTheme.Accent);
            _none = UiKit.Label(p, "SinPartido", new Vector2(960f, 480f), new Vector2(1200f, 100f), Locale.Get("career.no_match"), 34, UiTheme.TextDim);

            _cards = CreateGroup(p, "Tarjetas").gameObject;
            Transform c = _cards.transform;
            Card(c, "Arbitro", RefereeX, "matchday.referee", UiTheme.Gold);
            _referee = Line(c, "ArbitroNombre", RefereeX, 690f, 52f, 38, UiTheme.Text);
            _style = Line(c, "ArbitroEstilo", RefereeX, 640f, 42f, 30, UiTheme.Gold);
            _styleHow = Paragraph(c, "ArbitroComo", RefereeX, 555f, 120f);
            _record = Paragraph(c, "ArbitroHistorial", RefereeX, 435f, 100f);
            UiKit.Panel(c, "RayaVar", new Vector2(RefereeX, 370f), new Vector2(TextWidth, 3f), UiTheme.Line);
            _var = Line(c, "Var", RefereeX, 325f, 46f, 32, UiTheme.Accent);
            _varHow = Paragraph(c, "VarComo", RefereeX, 235f, 120f);

            Card(c, "Cancha", PitchX, "matchday.pitch", UiTheme.PriorityLow);
            _weather = Line(c, "Clima", PitchX, 690f, 52f, 36, UiTheme.Text);
            _venue = Line(c, "Estadio", PitchX, 640f, 42f, 28, UiTheme.TextDim);
            UiKit.Panel(c, "RayaCesped", new Vector2(PitchX, 598f), new Vector2(TextWidth, 3f), UiTheme.Line);
            _wear = Line(c, "Cesped", PitchX, 550f, 46f, 32, UiTheme.Text);
            _wearBar = new UiBar(c, "CespedBarra", new Vector2(PitchX, 506f), new Vector2(TextWidth, 22f));
            _wearHow = Paragraph(c, "CespedComo", PitchX, 400f, 160f);
            _stadium = UiKit.Button(c, "IrAlEstadio", new Vector2(PitchX, 220f), new Vector2(460f, 72f), Locale.Get("matchday.go_stadium"), 28, UiTheme.Button);

            Card(c, "Viaje", TripX, "matchday.trip", UiTheme.AccentStrong);
            _trip = Line(c, "Destino", TripX, 690f, 52f, 36, UiTheme.Text);
            _tripHow = Paragraph(c, "ViajeComo", TripX, 620f, 84f);
            for (int i = 0; i < Plans; i++)
            {
                float y = PlanTop - i * PlanStep;
                _plan[i] = UiKit.Button(c, "Plan" + i, new Vector2(TripX, y), new Vector2(TextWidth + 20f, PlanHeight), string.Empty, 10, UiTheme.Button);
                Transform b = _plan[i].Root.transform;
                _planName[i] = UiKit.Label(b, "Nombre", new Vector2(165f, PlanHeight - 32f), new Vector2(290f, 42f), Locale.Get("matchday.plan." + i), 29, UiTheme.Text, TextAnchor.MiddleLeft);
                _planCost[i] = UiKit.Label(b, "Costo", new Vector2(430f, PlanHeight - 32f), new Vector2(230f, 42f), string.Empty, 27, UiTheme.Gold, TextAnchor.MiddleRight);
                _planEffect[i] = UiKit.Label(b, "Efecto", new Vector2(282f, 30f), new Vector2(524f, 40f), string.Empty, 25, UiTheme.TextDim, TextAnchor.MiddleLeft);
            }

            _back = UiKit.Button(p, "Volver", new Vector2(160f, 85f), new Vector2(240f, 68f), Locale.Get("career.back"), 28, UiTheme.AccentDark);
        }

        private static void Card(Transform p, string name, float x, string title, Color color)
        {
            UiTheme.Frame(p, name + "Tarjeta", new Vector2(x, CardY), new Vector2(CardWidth, CardHeight));
            UiTheme.Heading(p, name + "Titulo", new Vector2(x, CardTop), new Vector2(TextWidth, 48f), Locale.Get(title), 34, color);
        }

        private static Text Line(Transform p, string name, float x, float y, float height, int size, Color color) =>
            UiKit.Label(p, name, new Vector2(x, y), new Vector2(TextWidth, height), string.Empty, size, color);

        private static Text Paragraph(Transform p, string name, float x, float y, float height)
        {
            Text t = UiKit.Label(p, name, new Vector2(x, y), new Vector2(TextWidth, height), string.Empty, 27, UiTheme.Body);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            return t;
        }

        /// <summary>«Bruno Vidal: deja jugar», para el renglón del partido en otras pantallas.</summary>
        /// <param name="session">Partida.</param>
        /// <param name="f">Partido.</param>
        public static string RefereeLine(CareerSession session, Fixture f)
        {
            RefereeProfile r = session.RefereeOf(f);
            return CareerText.Format("matchday.referee_line", r.Name, Locale.Get("referee.style." + (int)r.Style));
        }

        /// <inheritdoc />
        public override void Refresh()
        {
            if (Session == null)
            {
                return;
            }

            _match = Session.PendingUserFixture ?? Session.NextUserMatch();
            _cards.SetActive(_match != null);
            _none.gameObject.SetActive(_match == null);
            _homeCrest.SetVisible(_match != null);
            _awayCrest.SetVisible(_match != null);
            _names.text = _when.text = string.Empty;
            if (_match == null)
            {
                return;
            }

            Club home = Data.Club(_match.HomeClubId), away = Data.Club(_match.AwayClubId);
            _homeCrest.Set(TeamOf(home));
            _awayCrest.Set(TeamOf(away));
            _names.text = home.Name + "  vs  " + away.Name;
            UiKit.FitToBox(_names);
            int days = (int)(_match.Date.Date - Data.Today.Date).TotalDays;
            _when.text = CareerText.Date(_match.Date) + "  ·  " + (days <= 0 ? Locale.Get("career.today") : days == 1 ? Locale.Get("matchday.tomorrow") : CareerText.Format("matchday.in_days", days));
            MatchConditions conditions = Session.ConditionsOf(_match);
            RefreshReferee(conditions);
            RefreshPitch(conditions);
            RefreshTrip();
        }

        private void RefreshReferee(MatchConditions c)
        {
            _referee.text = c.Referee;
            _style.text = Locale.Get("referee.style." + (int)c.Style).ToUpperInvariant();
            string how = Locale.Get("matchday.style." + (int)c.Style);
            if (c.Style == RefereeStyle.Homer)
            {
                how += " " + Locale.Get(_match.HomeClubId == Data.UserClubId ? "matchday.homer.us" : "matchday.homer.them");
            }

            _styleHow.text = how;
            RefereeRecord r = Session.RefereeHistory(c.Referee);
            _record.text = r == null || r.Played == 0 ? Locale.Get("matchday.record.none")
                : CareerText.Format(r.Played == 1 ? "matchday.record.one" : "matchday.record", r.Played, r.Won, r.Drawn, r.Lost, r.Yellows, r.Reds);
            _var.text = Locale.Get(c.Var ? "matchday.var.yes" : "matchday.var.no");
            _var.color = c.Var ? UiTheme.Accent : UiTheme.TextDim;
            _varHow.text = Locale.Get(c.Var ? "matchday.var.yes.how" : "matchday.var.no.how");
        }

        private void RefreshPitch(MatchConditions c)
        {
            MatchForecast sky = Session.ForecastOf(_match);
            _weather.text = Locale.Get("weather." + (int)sky.Weather) + "  ·  " + CareerText.Num(sky.Temperature) + " °C";
            _venue.text = CareerController.VenueOf(Session, _match);
            UiKit.FitToBox(_venue);
            int state = StateOf(c.PitchWear);
            _wear.text = CareerText.Format("matchday.wear", Locale.Get("matchday.wear." + state), CareerText.Percent(c.PitchWear));
            Color tint = state == 0 ? UiTheme.PriorityLow : state == 1 ? UiTheme.Amber : UiTheme.Danger;
            _wear.color = tint;
            _wearBar.Set(1f - c.PitchWear, tint);
            bool mine = _match.HomeClubId == Data.UserClubId && !Data.TournamentOnly && !CareerSession.IsPreSeason(_match);
            _wearHow.text = Locale.Get("matchday.wear.how" + state) + (mine && Session.ReseedDaysLeft > 0 ? "\n" + CareerText.Format("stadium.reseeding", Session.ReseedDaysLeft)
                : mine && Session.PitchNeedsCare ? "\n" + CareerText.Format("matchday.reseed", CareerText.Money(Session.ReseedCost)) : string.Empty);
            _stadium.SetVisible(mine);
        }

        /// <summary>Estado del césped: 0 bueno, 1 gastado, 2 malo.</summary>
        /// <param name="wear">Desgaste (0 a 1).</param>
        public static int StateOf(float wear) => wear < WornFrom ? 0 : wear < BadFrom ? 1 : 2;

        private void RefreshTrip()
        {
            TripInfo trip = Session.TripOf(_match);
            for (int i = 0; i < Plans; i++)
            {
                _plan[i].SetVisible(trip != null);
            }

            if (trip == null)
            {
                bool home = _match.HomeClubId == Data.UserClubId;
                _trip.text = Locale.Get(home ? "matchday.trip.home" : "matchday.trip.near");
                _tripHow.text = Locale.Get(home ? "matchday.trip.home.how" : "matchday.trip.near.how");
                return;
            }

            _trip.text = trip.City;
            _tripHow.text = CareerText.Format(!trip.CanChange ? "matchday.trip.done" : trip.AltitudeDrain[0] > 0f ? "matchday.trip.altitude" : "matchday.trip.km", CareerText.Count(trip.Km), CareerText.Count(trip.Altitude));
            for (int i = 0; i < Plans; i++)
            {
                bool chosen = (int)trip.Plan == i;
                bool useful = i == 0 || trip.Loss[i] < trip.Loss[0] || trip.AltitudeDrain[i] < trip.AltitudeDrain[0];
                _plan[i].SetVisible(trip.CanChange ? useful : chosen); // ya viajaron: queda solo cómo lo hicieron
                _plan[i].Background.color = chosen ? UiTheme.Selected : UiTheme.Button;
                _planName[i].text = (chosen ? "✓ " : string.Empty) + Locale.Get("matchday.plan." + i);
                _planCost[i].text = trip.Cost[i] > 0 ? CareerText.Money(trip.Cost[i]) : Locale.Get("matchday.plan.free");
                string effect = CareerText.Format("matchday.effect.energy", (trip.Loss[i] * 100f).ToString("0.#", NumberText.Format) + "%");
                _planEffect[i].text = effect + (trip.AltitudeDrain[i] > 0f ? "  ·  " + CareerText.Format("matchday.effect.altitude", CareerText.Percent(trip.AltitudeDrain[i]))
                    : trip.SlowDays[i] > 0 ? "  ·  " + CareerText.Format(trip.SlowDays[i] == 1 ? "matchday.effect.day" : "matchday.effect.days", trip.SlowDays[i]) : string.Empty);
            }
        }

        /// <inheritdoc />
        public override void Tap(Vector2 p)
        {
            if (_back.Contains(p))
            {
                Host.Open(Host.TakeBack(CareerSection.Hub));
                return;
            }

            if (_match == null)
            {
                return;
            }

            if (_stadium.Root.activeSelf && _stadium.Contains(p))
            {
                Host.OpenFrom(CareerSection.Stadium, CareerSection.Matchday);
                return;
            }

            for (int i = 0; i < Plans; i++)
            {
                if (_plan[i].Root.activeSelf && _plan[i].Contains(p))
                {
                    TripInfo trip = Session.TripOf(_match);
                    bool done = Session.SetTripPlan((TripPlan)i);
                    Host.SetStatus(done ? CareerText.Format("matchday.plan.done", Locale.Get("matchday.plan." + i))
                        : Locale.Get(trip != null && !trip.CanChange ? "matchday.plan.late" : "matchday.plan.no_money"));
                    Refresh();
                    return;
                }
            }
        }
    }
}

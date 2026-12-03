using Football.Core.Career;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Ofertas de trabajo de otros clubes: llegan tras una buena temporada (el DT puede irse a un club más grande) o tras un despido (si no acepta ninguna, la carrera
    /// termina). Cada oferta muestra el club y su reputación; aceptar lo cambia de club con la popularidad de un recién llegado.
    /// </summary>
    public sealed class CareerJobsScreen : CareerPage
    {
        private const int Slots = 3;
        private readonly ClubCrest[] _crest = new ClubCrest[Slots];
        private readonly Text[] _name = new Text[Slots], _detail = new Text[Slots];
        private readonly UiButton[] _accept = new UiButton[Slots];
        private readonly UiButton _decline;
        private readonly Text _title, _empty;

        /// <summary>Crea la pantalla (oculta).</summary>
        /// <param name="root">Área de diseño del contenedor.</param>
        /// <param name="host">Contenedor.</param>
        public CareerJobsScreen(Transform root, ICareerHost host) : base(root, "OfertasTrabajo", host)
        {
            Transform p = Panel;
            UiTheme.Frame(p, "Fondo", new Vector2(960f, 565f), new Vector2(1840f, 810f));
            _title = UiKit.Label(p, "Titulo", new Vector2(960f, 910f), new Vector2(1600f, 60f), string.Empty, 36, UiTheme.Gold);
            _empty = UiKit.Label(p, "SinOfertas", new Vector2(960f, 560f), new Vector2(1400f, 60f), Locale.Get("jobs.none"), 28, UiTheme.TextDim);
            for (int i = 0; i < Slots; i++)
            {
                float y = 760f - i * 190f;
                _crest[i] = new ClubCrest(p, new Vector2(330f, y), 120f);
                _name[i] = UiKit.Label(p, "Club" + i, new Vector2(800f, y + 30f), new Vector2(700f, 50f), string.Empty, 34, UiTheme.Text, TextAnchor.MiddleLeft);
                _detail[i] = UiKit.Label(p, "Detalle" + i, new Vector2(800f, y - 30f), new Vector2(700f, 44f), string.Empty, 22, UiTheme.TextDim, TextAnchor.MiddleLeft);
                _accept[i] = UiKit.Button(p, "Aceptar" + i, new Vector2(1500f, y), new Vector2(340f, 84f), Locale.Get("jobs.accept"), 30, UiTheme.AccentDark);
            }

            _decline = UiKit.Button(p, "Rechazar", new Vector2(960f, 150f), new Vector2(620f, 76f), string.Empty, 26, UiTheme.Button);
        }

        /// <inheritdoc />
        public override void Refresh()
        {
            if (Session == null)
            {
                return;
            }

            CareerData d = Data;
            bool sacked = d.Manager.Sacked;
            _title.text = Locale.Get(sacked ? "jobs.title_sacked" : "jobs.title");
            _decline.Label.text = sacked ? Locale.Get("jobs.end_career") : CareerText.Format("jobs.stay", d.Club(d.UserClubId).Name);
            _empty.gameObject.SetActive(Session.JobOffers.Count == 0);
            for (int i = 0; i < Slots; i++)
            {
                bool shown = i < Session.JobOffers.Count;
                _crest[i].SetVisible(shown);
                _name[i].gameObject.SetActive(shown);
                _detail[i].gameObject.SetActive(shown);
                _accept[i].SetVisible(shown);
                if (!shown)
                {
                    continue;
                }

                Football.Core.Domain.Club club = d.Club(Session.JobOffers[i].ClubId);
                _crest[i].Set(TeamOf(club));
                _name[i].text = club.Name;
                float reputation = d.Finances[club.Id].Reputation;
                _detail[i].text = CareerText.Format("jobs.detail", Mathf.RoundToInt(reputation), CareerText.Money(d.Finances[club.Id].TransferBudget),
                    Locale.Get(Session.JobOffers[i].Reason == JobOfferReason.Sacked ? "jobs.reason_sacked" : "jobs.reason_poached"));
            }
        }

        /// <inheritdoc />
        public override void Tap(Vector2 p)
        {
            for (int i = 0; i < Slots && i < Session.JobOffers.Count; i++)
            {
                if (_accept[i].Contains(p))
                {
                    Session.AcceptJob(Session.JobOffers[i].ClubId);
                    Host.SetStatus(string.Empty);
                    Host.Open(CareerSection.Hub);
                    return;
                }
            }

            if (_decline.Contains(p))
            {
                if (Data.Manager.Sacked)
                {
                    Host.Request(CareerAction.EndCareer);
                }
                else
                {
                    Session.DeclineJobOffers();
                    Host.Open(CareerSection.Menu);
                }
            }
        }
    }
}

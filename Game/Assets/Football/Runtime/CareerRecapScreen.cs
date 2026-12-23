using Football.Core.Common;
using System.Collections.Generic;
using System.Globalization;
using Football.Core.Career;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Resumen de fin de temporada: se abre solo al terminar cada año y después queda en el menú de temporada. A la izquierda, los protagonistas (goleador, mejor jugador y
    /// mejor fichaje); a la derecha, la tabla con la temporada, la anterior y la diferencia. Con las flechas se repasan los años viejos.
    /// </summary>
    public sealed class CareerRecapScreen : CareerPage
    {
        private const int Rows = 11;
        private const int Heroes = 3;
        private const float RowStep = 56f;
        private readonly Text _title, _headline, _empty, _nowHead, _beforeHead;
        private readonly Text[] _heroTitle = new Text[Heroes], _hero = new Text[Heroes], _heroDetail = new Text[Heroes];
        private readonly Text[] _label = new Text[Rows], _now = new Text[Rows], _before = new Text[Rows], _change = new Text[Rows];
        private readonly UiButton _prev, _next, _continue;
        private readonly GameObject _body;
        private List<SeasonRecap> _recaps = new List<SeasonRecap>();
        private int _index;

        /// <summary>Crea la pantalla (oculta).</summary>
        /// <param name="root">Área de diseño del contenedor.</param>
        /// <param name="host">Contenedor.</param>
        public CareerRecapScreen(Transform root, ICareerHost host) : base(root, "ResumenTemporada", host)
        {
            Transform p = Panel;
            UiTheme.Frame(p, "Fondo", new Vector2(960f, 565f), new Vector2(1840f, 810f));
            _title = UiKit.Label(p, "Titulo", new Vector2(960f, 925f), new Vector2(1100f, 60f), string.Empty, 38, UiTheme.Gold);
            _headline = UiKit.Label(p, "Titular", new Vector2(960f, 870f), new Vector2(1500f, 44f), string.Empty, 26, UiTheme.Text);
            _empty = UiKit.Label(p, "SinTemporadas", new Vector2(960f, 560f), new Vector2(1500f, 60f), Locale.Get("recap.empty"), 28, UiTheme.TextDim);
            _body = CreateGroup(p, "Cuerpo").gameObject;
            Transform b = _body.transform;
            for (int i = 0; i < Heroes; i++)
            {
                float y = 720f - i * 190f;
                UiKit.Panel(b, "Protagonista" + i, new Vector2(370f, y), new Vector2(600f, 170f), UiTheme.Button);
                _heroTitle[i] = UiKit.Label(b, "ProtagonistaTitulo" + i, new Vector2(370f, y + 52f), new Vector2(560f, 36f), Locale.Get("recap.hero." + i), 22, UiTheme.TextDim);
                _hero[i] = UiKit.Label(b, "ProtagonistaNombre" + i, new Vector2(370f, y + 4f), new Vector2(560f, 50f), string.Empty, 32, UiTheme.Text);
                _heroDetail[i] = UiKit.Label(b, "ProtagonistaDetalle" + i, new Vector2(370f, y - 48f), new Vector2(560f, 36f), string.Empty, 22, UiTheme.Accent);
            }

            _nowHead = UiKit.Label(b, "Ahora", new Vector2(1270f, 805f), new Vector2(220f, 40f), string.Empty, 24, UiTheme.Accent);
            _beforeHead = UiKit.Label(b, "Antes", new Vector2(1490f, 805f), new Vector2(220f, 40f), string.Empty, 24, UiTheme.TextDim);
            UiKit.Label(b, "Cambio", new Vector2(1720f, 805f), new Vector2(220f, 40f), Locale.Get("recap.change"), 24, UiTheme.TextDim);
            for (int i = 0; i < Rows; i++)
            {
                float y = 752f - i * RowStep;
                _label[i] = UiKit.Label(b, "Fila" + i, new Vector2(930f, y), new Vector2(440f, 44f), Locale.Get("recap.row." + i), 24, UiTheme.TextDim, TextAnchor.MiddleLeft);
                _now[i] = UiKit.Label(b, "FilaAhora" + i, new Vector2(1270f, y), new Vector2(220f, 44f), string.Empty, 26, UiTheme.Text);
                _before[i] = UiKit.Label(b, "FilaAntes" + i, new Vector2(1490f, y), new Vector2(220f, 44f), string.Empty, 24, UiTheme.TextDim);
                _change[i] = UiKit.Label(b, "FilaCambio" + i, new Vector2(1720f, y), new Vector2(220f, 44f), string.Empty, 24, UiTheme.Text);
            }

            _prev = UiKit.Button(p, "Anterior", new Vector2(130f, 925f), new Vector2(110f, 64f), "<", 34, UiTheme.Button);
            _next = UiKit.Button(p, "Siguiente", new Vector2(1790f, 925f), new Vector2(110f, 64f), ">", 34, UiTheme.Button);
            _continue = UiKit.Button(p, "Continuar", new Vector2(960f, 120f), new Vector2(360f, 72f), Locale.Get("recap.continue"), 30, UiTheme.AccentDark);
        }

        /// <inheritdoc />
        public override void SetVisible(bool visible)
        {
            if (visible && Session != null)
            {
                _recaps = Session.Recaps();
                _index = _recaps.Count - 1;
            }

            base.SetVisible(visible);
        }

        /// <inheritdoc />
        public override void Refresh()
        {
            bool any = _recaps.Count > 0;
            _empty.gameObject.SetActive(!any);
            _body.SetActive(any);
            _prev.SetVisible(_index > 0);
            _next.SetVisible(_index < _recaps.Count - 1);
            if (!any)
            {
                _title.text = Locale.Get("recap.title_empty");
                _headline.text = string.Empty;
                return;
            }

            SeasonRecap r = _recaps[_index], b = _index > 0 ? _recaps[_index - 1] : null;
            _title.text = CareerText.Format("recap.title", r.Season, Data.Club(r.ClubId)?.Name ?? string.Empty);
            _headline.text = r.Titles > 0 ? CareerText.Format("recap.headline.titles", r.Titles)
                : b == null || b.ClubId != r.ClubId || b.Position == 0 || r.Position == 0 ? Locale.Get("recap.headline.first")
                : Locale.Get(r.Position < b.Position ? "recap.headline.better" : r.Position > b.Position ? "recap.headline.worse" : "recap.headline.same");
            Hero(0, r.Scorer, CareerText.Format("recap.goals", r.ScorerGoals));
            Hero(1, r.Best, CareerText.Format("recap.rating", Rating(r.BestRating)));
            Hero(2, r.Signing, CareerText.Format("recap.signing", CareerText.Money(r.SigningFee), Rating(r.SigningRating)));
            _nowHead.text = CareerText.Num(r.Season);
            _beforeHead.text = b != null ? CareerText.Num(b.Season) : string.Empty;

            Row(0, r.Position > 0 ? r.Position + "/" + r.Clubs : "-", b == null ? null : b.Position > 0 ? b.Position + "/" + b.Clubs : "-",
                b == null || b.Position == 0 || r.Position == 0 ? 0 : b.Position - r.Position, false);
            Row(1, r.Won + "-" + r.Drawn + "-" + r.Lost, b == null ? null : b.Won + "-" + b.Drawn + "-" + b.Lost, b == null ? 0 : r.Won - b.Won, false);
            Number(2, r.Points, b?.Points);
            Number(3, r.GoalsFor, b?.GoalsFor);
            Number(4, r.GoalsAgainst, b?.GoalsAgainst, true);
            Number(5, r.Titles, b?.Titles);
            Number(6, r.Popularity, b?.Popularity);
            Money(7, r.Income, b?.Income);
            Money(8, r.Invested, b?.Invested);
            Money(9, r.Net, b?.Net);
            Money(10, r.Cash, b?.Cash);
        }

        private void Hero(int i, string name, string detail)
        {
            bool has = !string.IsNullOrEmpty(name);
            _hero[i].text = has ? CareerText.Fit(name, 26) : "-";
            _heroDetail[i].text = has ? detail : string.Empty;
        }

        private static string Rating(float v) => v.ToString("0.0", NumberText.Format);

        private void Number(int i, int now, int? before, bool lowerIsBetter = false) =>
            Row(i, CareerText.Num(now), before.HasValue ? CareerText.Num(before.Value) : null, before.HasValue ? now - before.Value : 0, lowerIsBetter);

        private void Money(int i, long now, long? before)
        {
            string Show(long v) => v < 0 ? CareerText.SignedMoney(v) : CareerText.Money(v);
            Row(i, Show(now), before.HasValue ? Show(before.Value) : null, 0, false);
            long change = before.HasValue ? now - before.Value : 0L;
            _change[i].text = change == 0L ? string.Empty : CareerText.SignedMoney(change);
            _change[i].color = change >= 0L ? StatusColors.Good : StatusColors.Bad;
        }

        private void Row(int i, string now, string before, int change, bool lowerIsBetter)
        {
            _now[i].text = now;
            _before[i].text = before ?? string.Empty;
            _change[i].text = before == null ? string.Empty : change == 0 ? "=" : (change > 0 ? "+" : string.Empty) + CareerText.Num(change);
            _change[i].color = change == 0 ? UiTheme.TextDim : change > 0 != lowerIsBetter ? StatusColors.Good : StatusColors.Bad;
        }

        /// <inheritdoc />
        public override void Tap(Vector2 p)
        {
            if (_continue.Contains(p))
            {
                Host.Open(CareerSection.Hub); // si falta elegir sponsor, el contenedor pasa primero por ahí
            }
            else if (_prev.Contains(p) && _index > 0)
            {
                _index--;
                Refresh();
            }
            else if (_next.Contains(p) && _index < _recaps.Count - 1)
            {
                _index++;
                Refresh();
            }
        }
    }
}

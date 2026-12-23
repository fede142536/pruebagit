using System.Collections.Generic;
using System.Globalization;
using Football.Core.Career;
using Football.Core.Domain;
using Football.Core.Management;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Informes del cuerpo técnico: antes del partido, el informe del rival (momento, figuras, líneas fuerte y débil y qué conviene hacer); después, el análisis del último
    /// partido (números, comentarios y mapa de calor del equipo). Todo sale del núcleo: aquí solo se escriben textos y se pintan celdas.
    /// </summary>
    public sealed class CareerReportScreen : CareerPage
    {
        private const int Lines = 7, HeatColumns = TeamReport.HeatColumns, HeatRows = TeamReport.HeatRows;
        private const float HeatCell = 46f, HeatLeft = 1200f, HeatTop = 600f;
        private static readonly Color Won = new Color(0.45f, 0.86f, 0.55f), Drawn = new Color(1f, 0.82f, 0.25f), Lost = new Color(0.88f, 0.41f, 0.35f);

        private readonly UiButton[] _tabs = new UiButton[2];
        private readonly UiButton _back;
        private readonly ClubCrest _crest;
        private readonly Text _head, _sub, _form;
        private readonly Text[] _line = new Text[Lines], _advice = new Text[Lines];
        private readonly Text _adviceTitle, _heatTitle, _noHeat;
        private readonly Image[] _heat = new Image[HeatColumns * HeatRows];
        private int _tab;

        /// <summary>Crea la pantalla (oculta).</summary>
        /// <param name="root">Área de diseño del contenedor.</param>
        /// <param name="host">Contenedor.</param>
        public CareerReportScreen(Transform root, ICareerHost host) : base(root, "Informes", host)
        {
            Transform p = Panel;
            UiTheme.Frame(p, "Fondo", new Vector2(960f, 565f), new Vector2(1840f, 810f));
            for (int i = 0; i < _tabs.Length; i++)
            {
                _tabs[i] = UiKit.Button(p, "Solapa" + i, new Vector2(330f + i * 380f, 925f), new Vector2(360f, 60f), Locale.Get("report.tab." + i), 24, UiTheme.Button);
            }

            _crest = new ClubCrest(p, new Vector2(230f, 780f), 110f);
            _head = UiKit.Label(p, "Titulo", new Vector2(700f, 810f), new Vector2(800f, 56f), string.Empty, 36, UiTheme.Text, TextAnchor.MiddleLeft);
            _sub = UiKit.Label(p, "Subtitulo", new Vector2(700f, 755f), new Vector2(800f, 40f), string.Empty, 22, UiTheme.TextDim, TextAnchor.MiddleLeft);
            _form = UiKit.Label(p, "Forma", new Vector2(1500f, 790f), new Vector2(500f, 56f), string.Empty, 36, UiTheme.Text);
            for (int i = 0; i < Lines; i++)
            {
                _line[i] = UiKit.Label(p, "Linea" + i, new Vector2(660f, 690f - i * 62f), new Vector2(980f, 56f), string.Empty, 24, UiTheme.Text, TextAnchor.MiddleLeft);
            }

            _adviceTitle = UiKit.Label(p, "TituloConsejos", new Vector2(1380f, 690f), new Vector2(860f, 44f), string.Empty, 26, UiTheme.Gold, TextAnchor.MiddleLeft);
            for (int i = 0; i < Lines; i++)
            {
                _advice[i] = UiKit.Label(p, "Consejo" + i, new Vector2(1380f, 625f - i * 58f), new Vector2(860f, 54f), string.Empty, 22, UiTheme.Body, TextAnchor.MiddleLeft);
            }

            _heatTitle = UiKit.Label(p, "TituloCalor", new Vector2(HeatLeft + HeatColumns * HeatCell * 0.5f, HeatTop + 70f), new Vector2(600f, 40f), Locale.Get("report.heat"), 24, UiTheme.Gold);
            for (int i = 0; i < _heat.Length; i++)
            {
                int col = i % HeatColumns, row = i / HeatColumns;
                _heat[i] = UiKit.Panel(p, "Calor" + i, new Vector2(HeatLeft + (col + 0.5f) * HeatCell, HeatTop - (row + 0.5f) * HeatCell), new Vector2(HeatCell - 2f, HeatCell - 2f), Color.clear);
            }

            _noHeat = UiKit.Label(p, "SinCalor", new Vector2(HeatLeft + HeatColumns * HeatCell * 0.5f, HeatTop - HeatRows * HeatCell * 0.5f), new Vector2(560f, 90f), Locale.Get("report.no_heat"), 20, UiTheme.TextDim);
            _back = UiKit.Button(p, "Volver", new Vector2(250f, 120f), new Vector2(240f, 64f), Locale.Get("career.back"), 28, UiTheme.AccentDark);
        }

        /// <summary>Muestra una solapa al abrir (0 = rival, 1 = último partido).</summary>
        /// <param name="tab">Solapa.</param>
        public void ShowTab(int tab) => _tab = tab;

        /// <inheritdoc />
        public override void Refresh()
        {
            if (Session == null)
            {
                return;
            }

            for (int i = 0; i < _tabs.Length; i++)
            {
                _tabs[i].Background.color = i == _tab ? UiTheme.Selected : UiTheme.Button;
                _tabs[i].Label.color = i == _tab ? UiTheme.AccentStrong : UiTheme.TextDim;
            }

            if (_tab == 0)
            {
                ShowRival();
            }
            else
            {
                ShowMatch();
            }
        }

        private static void Place(Text t, Vector2 center, Vector2 size)
        {
            var r = t.rectTransform;
            r.anchoredPosition = center;
            r.sizeDelta = size;
        }

        // Rival: datos a la izquierda y consejos a la derecha. Último partido: los comentarios van debajo de los datos (a la izquierda) para no tapar el mapa de calor.
        private void Layout(bool matchTab)
        {
            for (int i = 0; i < Lines; i++)
            {
                Place(_line[i], new Vector2(matchTab ? 660f : 550f, 690f - i * 62f), new Vector2(matchTab ? 980f : 760f, 56f));
                Place(_advice[i], matchTab ? new Vector2(660f, 515f - i * 52f) : new Vector2(1380f, 625f - i * 58f), matchTab ? new Vector2(980f, 48f) : new Vector2(860f, 54f));
            }

            Place(_adviceTitle, matchTab ? new Vector2(660f, 570f) : new Vector2(1380f, 690f), matchTab ? new Vector2(980f, 44f) : new Vector2(860f, 44f));
        }

        private static string Num(float v, string f = "0.0") => v.ToString(f, CultureInfo.InvariantCulture);

        private void ClearAll()
        {
            for (int i = 0; i < Lines; i++)
            {
                _line[i].text = _advice[i].text = string.Empty;
            }

            for (int i = 0; i < _heat.Length; i++)
            {
                _heat[i].color = Color.clear;
            }

            _form.text = _head.text = _sub.text = string.Empty;
            _heatTitle.gameObject.SetActive(false);
            _noHeat.gameObject.SetActive(false);
        }

        private void ShowRival()
        {
            ClearAll();
            Layout(false);
            int id = Session.NextOpponentId();
            if (id == 0)
            {
                _crest.SetVisible(false);
                _head.text = Locale.Get("report.no_rival");
                return;
            }

            RivalReport r = Session.RivalReportFor(id);
            _crest.SetVisible(true);
            _crest.Set(TeamOf(Data.Club(id)));
            _head.text = r.Name;
            _sub.text = CareerText.Format("report.rival_sub", r.Position, r.Points, r.Played, Num(r.GoalsForAverage), Num(r.GoalsAgainstAverage));
            _form.text = FormText(r.Form);
            int n = 0;
            foreach (RivalPlayer k in r.KeyPlayers)
            {
                _line[n++].text = CareerText.Format("report.key_player", Locale.Get(k.Position), k.Name, k.Overall);
            }

            if (r.TopScorer != null)
            {
                _line[n++].text = CareerText.Format("report.top_scorer", r.TopScorer.Name, r.TopScorer.Goals);
            }

            if (r.TopAssister != null)
            {
                _line[n++].text = CareerText.Format("report.top_assister", r.TopAssister.Name, r.TopAssister.Assists);
            }

            if (r.StrongestLine.Length > 0)
            {
                _line[n++].text = CareerText.Format("report.lines", Locale.Get(r.StrongestLine), Mathf.RoundToInt(r.StrongestLineValue), Locale.Get(r.WeakestLine), Mathf.RoundToInt(r.WeakestLineValue));
            }

            if (r.Unavailable > 0 && n < Lines)
            {
                _line[n++].text = CareerText.Format("report.unavailable", r.Unavailable);
            }

            _adviceTitle.text = Locale.Get("report.advice");
            int a = 0;
            foreach (Insight advice in r.Advice)
            {
                if (a >= Lines)
                {
                    break;
                }

                _advice[a++].text = FormatInsight(advice, r);
            }

            if (a == 0)
            {
                _advice[0].text = Locale.Get("report.advice.none");
            }
        }

        private string FormatInsight(Insight i, RivalReport r)
        {
            string text = Locale.Get(i.Key);
            return i.Args.Length == 0 ? text : string.Format(CultureInfo.InvariantCulture, text, (object[])i.Args);
        }

        // «G E P»: cada letra con el color de su resultado (texto con etiquetas de color).
        private static string FormText(string form)
        {
            var sb = new System.Text.StringBuilder();
            foreach (char c in form)
            {
                Color col = c == 'G' ? Won : c == 'E' ? Drawn : Lost;
                sb.Append("<color=#").Append(ColorUtility.ToHtmlStringRGB(col)).Append('>').Append(c).Append("</color> ");
            }

            return sb.ToString();
        }

        private void ShowMatch()
        {
            ClearAll();
            Layout(true);
            MatchAnalysis a = Session.LastAnalysis;
            _crest.SetVisible(false);
            _adviceTitle.text = string.Empty;
            if (a == null)
            {
                _head.text = Locale.Get("report.no_match");
                return;
            }

            _head.text = CareerText.Format("report.match_head", a.Opponent, a.GoalsFor, a.GoalsAgainst);
            _sub.text = CareerText.Format("report.match_sub", Num(a.XgFor), Num(a.XgAgainst), Mathf.RoundToInt(a.Possession * 100f));
            _line[0].text = CareerText.Format("report.shots", a.Shots, a.ShotsOnTarget, a.ShotsAgainst);
            _line[1].text = CareerText.Format("report.passes", Mathf.RoundToInt(a.PassAccuracy * 100f));
            _adviceTitle.text = Locale.Get("report.comments");
            for (int i = 0; i < a.Insights.Count && i < Lines; i++)
            {
                Insight ins = a.Insights[i];
                string text = Locale.Get(ins.Key);
                _advice[i].text = ins.Args.Length == 0 ? text : string.Format(CultureInfo.InvariantCulture, text, (object[])ins.Args);
            }

            _heatTitle.gameObject.SetActive(true);
            if (a.Heat == null || a.Heat.Length != _heat.Length)
            {
                _noHeat.gameObject.SetActive(true);
                return;
            }

            int max = 1;
            foreach (int v in a.Heat)
            {
                max = Mathf.Max(max, v);
            }

            for (int i = 0; i < _heat.Length; i++)
            {
                // La fila 0 del mapa es la banda derecha mirando al arco rival: va abajo (la izquierda queda arriba).
                float t = a.Heat[(HeatRows - 1 - i / HeatColumns) * HeatColumns + i % HeatColumns] / (float)max;
                _heat[i].color = new Color(0.1f + 0.9f * t, 0.28f + 0.4f * (1f - Mathf.Abs(t - 0.5f) * 2f), 0.3f * (1f - t) + 0.1f, 0.25f + 0.7f * t);
            }
        }

        /// <inheritdoc />
        public override void Tap(Vector2 p)
        {
            if (_back.Contains(p))
            {
                Host.Open(CareerSection.Hub);
                return;
            }

            for (int i = 0; i < _tabs.Length; i++)
            {
                if (_tabs[i].Contains(p))
                {
                    _tab = i;
                    Refresh();
                    return;
                }
            }
        }
    }
}

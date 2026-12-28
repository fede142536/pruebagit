using System.Collections.Generic;
using Football.Core.Career;
using Football.Core.Management;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>Consejos del asistente técnico: lo más importante que conviene atender en el plantel y en el próximo partido, de mayor a menor importancia.</summary>
    public sealed class CareerAssistantScreen : CareerPage
    {
        private const int Lines = 6;
        private readonly Text[] _tips = new Text[Lines];
        private readonly Text[] _marks = new Text[Lines];
        private readonly UiButton[] _go = new UiButton[CareerSession.GuideSteps];
        private readonly UiButton _back, _hide;
        private readonly Text _title;
        private static readonly CareerSection[] StepSections = { CareerSection.Lineup, CareerSection.Training, CareerSection.Office, CareerSection.Market, CareerSection.Calendar };

        /// <summary>Crea la pantalla (oculta).</summary>
        /// <param name="root">Área de diseño del contenedor.</param>
        /// <param name="host">Contenedor.</param>
        public CareerAssistantScreen(Transform root, ICareerHost host) : base(root, "Asistente", host)
        {
            Transform p = Panel;
            UiTheme.Frame(p, "Fondo", new Vector2(960f, 565f), new Vector2(1840f, 810f));
            _title = UiTheme.Heading(p, "Titulo", new Vector2(570f, 920f), new Vector2(900f, 50f), Locale.Get("assistant.title"), 34, UiTheme.Accent);
            for (int i = 0; i < Lines; i++)
            {
                float y = 810f - i * 118f;
                _marks[i] = UiKit.Label(p, "Marca" + i, new Vector2(150f, y), new Vector2(60f, 90f), (i + 1).ToString(), 40, UiTheme.Gold);
                _tips[i] = UiKit.Label(p, "Consejo" + i, new Vector2(1010f, y), new Vector2(1560f, 100f), string.Empty, 26, UiTheme.Text, TextAnchor.MiddleLeft);
            }

            for (int i = 0; i < _go.Length; i++)
            {
                _go[i] = UiKit.Button(p, "Ir" + i, new Vector2(1740f, 810f - i * 118f), new Vector2(170f, 72f), string.Empty, 28, UiTheme.AccentDark);
            }

            _hide = UiKit.Button(p, "EsconderGuia", new Vector2(1640f, 120f), new Vector2(400f, 64f), Locale.Get("guide.hide"), 26, UiTheme.Button);
            _back = UiKit.Button(p, "Volver", new Vector2(250f, 120f), new Vector2(240f, 64f), Locale.Get("career.back"), 28, UiTheme.AccentDark);
        }

        private static string Arg(string a) => a.StartsWith("line.") || a.StartsWith("rivalry.level.") || a.StartsWith("objective.") ? Locale.Get(a) : a;

        /// <inheritdoc />
        public override void Refresh()
        {
            if (Session == null)
            {
                return;
            }

            bool guide = Session.GuideActive;
            _hide.SetVisible(guide);
            _title.text = Locale.Get(guide ? "guide.title" : "assistant.title");
            for (int i = 0; i < _go.Length; i++)
            {
                _go[i].SetVisible(guide);
            }

            if (guide)
            {
                ShowGuide();
                return;
            }

            List<Insight> tips = Session.AssistantAdvice();
            for (int i = 0; i < Lines; i++)
            {
                bool show = i < tips.Count;
                _marks[i].gameObject.SetActive(show);
                _tips[i].gameObject.SetActive(show);
                _marks[i].text = (i + 1).ToString();
                _tips[i].color = UiTheme.Text;
                if (show)
                {
                    object[] args = new object[tips[i].Args.Length];
                    for (int a = 0; a < args.Length; a++)
                    {
                        args[a] = Arg(tips[i].Args[a]);
                    }

                    _tips[i].text = CareerText.Format(tips[i].Key, args);
                }
            }
        }

        // Antes del debut manda el plan de la pretemporada: el paso del entrenamiento lleva ahí.
        private bool InPreSeason(int step) => step == (int)GuideStep.Training && Session.PreSeasonActive;

        /// <summary>Primer día de la carrera: cinco pasos con un botón para ir a cada pantalla; los hechos quedan tildados.</summary>
        private void ShowGuide()
        {
            for (int i = 0; i < Lines; i++)
            {
                bool step = i < CareerSession.GuideSteps, done = step && Session.GuideDone((GuideStep)i);
                _marks[i].gameObject.SetActive(step);
                _tips[i].gameObject.SetActive(true);
                _tips[i].text = Locale.Get(!step ? "guide.end" : InPreSeason(i) ? "guide.step.pre" : "guide.step." + i);
                _tips[i].color = done || !step ? UiTheme.TextDim : UiTheme.Text;
                if (step)
                {
                    _marks[i].text = (i + 1).ToString();
                    _go[i].Label.text = Locale.Get(done ? "guide.done" : "guide.go");
                    _go[i].Background.color = done ? UiTheme.Button : UiTheme.AccentDark;
                }
            }
        }

        /// <inheritdoc />
        public override void Tap(Vector2 p)
        {
            for (int i = 0; Session != null && Session.GuideActive && i < _go.Length; i++)
            {
                if (_go[i].Contains(p))
                {
                    Session.CompleteGuideStep((GuideStep)i);
                    Host.OpenFrom(InPreSeason(i) ? CareerSection.PreSeason : StepSections[i], CareerSection.Assistant); // atrás vuelve a la guía
                    return;
                }
            }

            if (_hide.Contains(p))
            {
                Session.HideGuide();
                Refresh();
                return;
            }

            if (_back.Contains(p))
            {
                Host.Open(Host.TakeBack(CareerSection.Menu));
            }
        }
    }
}

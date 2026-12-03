using System.Collections.Generic;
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
        private readonly UiButton _back;

        /// <summary>Crea la pantalla (oculta).</summary>
        /// <param name="root">Área de diseño del contenedor.</param>
        /// <param name="host">Contenedor.</param>
        public CareerAssistantScreen(Transform root, ICareerHost host) : base(root, "Asistente", host)
        {
            Transform p = Panel;
            UiTheme.Frame(p, "Fondo", new Vector2(960f, 565f), new Vector2(1840f, 810f));
            UiKit.Label(p, "Titulo", new Vector2(480f, 932f), new Vector2(900f, 50f), Locale.Get("assistant.title"), 34, UiTheme.Accent, TextAnchor.MiddleLeft);
            for (int i = 0; i < Lines; i++)
            {
                float y = 810f - i * 118f;
                _marks[i] = UiKit.Label(p, "Marca" + i, new Vector2(150f, y), new Vector2(60f, 90f), (i + 1).ToString(), 40, UiTheme.Gold);
                _tips[i] = UiKit.Label(p, "Consejo" + i, new Vector2(1010f, y), new Vector2(1560f, 100f), string.Empty, 26, UiTheme.Text, TextAnchor.MiddleLeft);
            }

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

            List<Insight> tips = Session.AssistantAdvice();
            for (int i = 0; i < Lines; i++)
            {
                bool show = i < tips.Count;
                _marks[i].gameObject.SetActive(show);
                _tips[i].gameObject.SetActive(show);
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

        /// <inheritdoc />
        public override void Tap(Vector2 p)
        {
            if (_back.Contains(p))
            {
                Host.Open(CareerSection.Menu);
            }
        }
    }
}

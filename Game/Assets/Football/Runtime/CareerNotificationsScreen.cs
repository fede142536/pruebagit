using Football.Core.Management;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Qué avisos del buzón se quieren recibir: un renglón por tema (plantel, fichajes, contratos, directiva, club y competiciones) con un botón que lo activa o lo
    /// apaga. Los temas apagados no dejan noticias ni avisos; el despido y el cierre de temporada llegan siempre.
    /// </summary>
    public sealed class CareerNotificationsScreen : CareerPage
    {
        private const float RowTop = 790f, RowStep = 100f, ToggleX = 1510f, ToggleWidth = 260f, RowHeight = 84f;
        private readonly UiButton[] _toggle = new UiButton[6];
        private readonly UiButton _back;
        private readonly IconView[] _bell = new IconView[6];
        private readonly Text _note;

        /// <summary>Crea la pantalla (oculta).</summary>
        public CareerNotificationsScreen(Transform root, ICareerHost host) : base(root, "Notificaciones", host)
        {
            Transform p = Panel;
            UiTheme.Frame(p, "Fondo", new Vector2(960f, 585f), new Vector2(1500f, 770f));
            UiTheme.Heading(p, "Titulo", new Vector2(910f, 922f), new Vector2(1300f, 60f), Locale.Get("career.menu.notifications").ToUpperInvariant(), 44, UiTheme.Accent);
            _note = UiKit.Label(p, "Nota", new Vector2(960f, 870f), new Vector2(1380f, 40f), Locale.Get("career.notif.note"), 25, UiTheme.TextDim, TextAnchor.MiddleLeft);
            for (int i = 0; i < _toggle.Length; i++)
            {
                float y = RowTop - i * RowStep;
                UiTheme.Frame(p, "Renglon" + i, new Vector2(960f, y), new Vector2(1400f, RowHeight));
                _bell[i] = new IconView(p, "Campana" + i, new Vector2(308f, y), 48f);
                UiKit.Label(p, "Tema" + i, new Vector2(615f, y + 16f), new Vector2(520f, 36f), Locale.Get("news.cat." + i), 28, UiTheme.Text, TextAnchor.MiddleLeft);
                UiKit.Label(p, "Detalle" + i, new Vector2(810f, y - 20f), new Vector2(910f, 32f), Locale.Get("news.cat." + i + ".desc"), 23, UiTheme.TextDim, TextAnchor.MiddleLeft);
                _toggle[i] = UiKit.Button(p, "Interruptor" + i, new Vector2(ToggleX, y), new Vector2(ToggleWidth, 60f), string.Empty, 24, UiTheme.Button);
            }

            _back = UiKit.Button(p, "Volver", new Vector2(330f, 130f), new Vector2(240f, 64f), Locale.Get("career.back"), 28, UiTheme.AccentDark);
        }

        /// <inheritdoc />
        public override void Refresh()
        {
            if (Session == null)
            {
                return;
            }

            for (int i = 0; i < _toggle.Length; i++)
            {
                bool on = Session.IsNewsEnabled((NewsCategory)i);
                _toggle[i].Label.text = Locale.Get(on ? "career.notif.on" : "career.notif.off");
                _toggle[i].Background.color = on ? UiTheme.AccentDark : UiTheme.Button;
                _bell[i].Set(TileIconKind.Bell, on ? UiTheme.AccentStrong : UiTheme.TextDim, UiTheme.Panel);
            }
        }

        /// <inheritdoc />
        public override void Tap(Vector2 p)
        {
            if (_back.Contains(p))
            {
                Host.Open(Host.TakeBack(CareerSection.Menu));
                return;
            }

            for (int i = 0; i < _toggle.Length; i++)
            {
                if (_toggle[i].Contains(p))
                {
                    Session.SetNewsEnabled((NewsCategory)i, !Session.IsNewsEnabled((NewsCategory)i));
                    Refresh();
                    return;
                }
            }
        }
    }
}

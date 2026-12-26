using System;
using Football.Core.Career;
using Football.Core.Domain;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Pregunta antes de rescindir un contrato: cuánto paga el club, cuánto ahorra por semana y a quién le cae mal (plantel, hinchas y dirigencia), con una barra
    /// para cada uno. Es modal: se libera al jugador, se cancela o, si no se puede, se explica por qué.
    /// </summary>
    public sealed class ReleaseDialog
    {
        private const int Sides = 3;
        private const float CenterX = 960f, CenterY = 560f, Width = 1180f, Height = 720f, BarX = 1190f, BarWidth = 420f, BarHeight = 20f, SideTop = 610f, SideStep = 84f;
        private const float WorstLoss = 20f; // pérdida (en puntos sobre 100) con la que la barra se ve llena
        private readonly GameObject _root;
        private readonly Text _title, _money, _reason;
        private readonly Text[] _loss = new Text[Sides];
        private readonly Text[] _side = new Text[Sides];
        private readonly UiBar[] _bar = new UiBar[Sides];
        private readonly UiButton _confirm, _cancel;
        private CareerSession _session;
        private int _playerId;

        /// <summary>Se liberó al jugador (con el texto para la línea de estado).</summary>
        public Action<string> Released;

        /// <summary>Está abierto.</summary>
        public bool Visible => _root.activeSelf;

        /// <summary>Crea el cuadro (oculto).</summary>
        /// <param name="parent">Área de diseño de la carrera.</param>
        public ReleaseDialog(Transform parent)
        {
            Transform p = CareerPage.CreateGroup(parent, "Rescision");
            _root = p.gameObject;
            UiKit.Panel(p, "Velo", UiKit.Reference * 0.5f, UiKit.FullScreenSize, new Color(0f, 0f, 0f, 0.78f));
            UiTheme.FrameEdge(UiTheme.Frame(p, "Tarjeta", new Vector2(CenterX, CenterY), new Vector2(Width, Height))).color = UiTheme.Danger;
            _title = UiKit.Label(p, "Titulo", new Vector2(CenterX, 855f), new Vector2(1080f, 70f), string.Empty, 44, UiTheme.Text);
            _money = UiKit.Label(p, "Plata", new Vector2(CenterX, 745f), new Vector2(1060f, 120f), string.Empty, 28, UiTheme.Gold);
            _money.horizontalOverflow = HorizontalWrapMode.Wrap;
            for (int i = 0; i < Sides; i++)
            {
                float y = SideTop - i * SideStep;
                _side[i] = UiKit.Label(p, "Quien" + i, new Vector2(590f, y), new Vector2(340f, 50f), Locale.Get("release.side." + i), 28, UiTheme.Text, TextAnchor.MiddleLeft);
                _bar[i] = new UiBar(p, "Barra" + i, new Vector2(BarX, y + 16f), new Vector2(BarWidth, BarHeight));
                _loss[i] = UiKit.Label(p, "Pierde" + i, new Vector2(BarX, y - 18f), new Vector2(BarWidth + 60f, 38f), string.Empty, 24, UiTheme.TextDim);
            }

            _reason = UiKit.Label(p, "Motivo", new Vector2(CenterX, 345f), new Vector2(1060f, 70f), string.Empty, 25, UiTheme.Amber);
            _reason.horizontalOverflow = HorizontalWrapMode.Wrap;
            _confirm = UiKit.Button(p, "Rescindir", new Vector2(690f, 260f), new Vector2(480f, 84f), Locale.Get("release.confirm"), 30, UiTheme.Danger);
            _cancel = UiKit.Button(p, "Cancelar", new Vector2(1230f, 260f), new Vector2(480f, 84f), Locale.Get("release.cancel"), 30, UiTheme.Button);
            _root.SetActive(false);
        }

        /// <summary>Pregunta por un jugador del plantel.</summary>
        /// <param name="session">Partida.</param>
        /// <param name="playerId">Jugador.</param>
        public void Show(CareerSession session, int playerId)
        {
            if (!session.Data.Players.TryGetValue(playerId, out Player p))
            {
                return;
            }

            _session = session;
            _playerId = playerId;
            ReleaseTerms t = session.ReleaseTermsFor(playerId);
            _title.text = CareerText.Format("release.title", (p.FirstName + " " + p.LastName).Trim());
            _money.text = CareerText.Format("release.money", CareerText.Money(t.Cost), CareerText.Money(t.WeeklySaving), t.SquadAfter);
            SetSide(0, t.Squad, t.Friends == 0 ? CareerText.Format("release.squad", Points(t.Squad)) : CareerText.Format(t.Friends == 1 ? "release.squad_friend" : "release.squad_friends", Points(t.Squad), t.Friends));
            SetSide(1, t.Fans, CareerText.Format("release.fans", Points(t.Fans)));
            SetSide(2, t.Board, CareerText.Format("release.board", Points(t.Board)));
            bool allowed = t.Check == ReleaseCheck.Allowed;
            _reason.text = Locale.Get(allowed ? "release.note" : "release.check." + t.Check);
            _reason.color = allowed ? UiTheme.TextDim : UiTheme.Amber;
            _confirm.SetVisible(allowed);
            _root.SetActive(true);
            _root.transform.SetAsLastSibling();
        }

        private static string Points(float value) => Mathf.Max(1, Mathf.RoundToInt(value)).ToString();

        private void SetSide(int i, float loss, string text)
        {
            float share = Mathf.Clamp01(loss / WorstLoss);
            _bar[i].Set(share, share >= 0.5f ? UiTheme.Danger : UiTheme.Amber);
            _loss[i].text = text;
        }

        /// <summary>Atiende un toque (siempre se lo queda: el cuadro es modal).</summary>
        /// <param name="p">Punto.</param>
        public void Tap(Vector2 p)
        {
            if (_confirm.Root.activeSelf && _confirm.Contains(p))
            {
                string name = _session.Data.Players[_playerId].LastName;
                ReleaseCheck done = _session.ReleasePlayer(_playerId);
                Hide();
                if (done == ReleaseCheck.Allowed)
                {
                    Released?.Invoke(CareerText.Format("release.done", name));
                }
            }
            else if (_cancel.Contains(p) || Mathf.Abs(p.x - CenterX) > Width * 0.5f || Mathf.Abs(p.y - CenterY) > Height * 0.5f)
            {
                Hide();
            }
        }

        /// <summary>Lo cierra sin hacer nada.</summary>
        public void Hide() => _root.SetActive(false);
    }
}

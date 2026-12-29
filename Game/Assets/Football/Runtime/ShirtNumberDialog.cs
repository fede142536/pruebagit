using System;
using Football.Core.Career;
using Football.Core.Domain;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Elige el dorsal de un jugador en una grilla del 1 al 99: los libres se ven claros y los ocupados apagados. Al tocar uno ocupado dice quién lo lleva y a qué
    /// número pasa. No cambia nada hasta confirmar, y solo se mueven el que elige y, si hace falta, el que lo tenía.
    /// </summary>
    public sealed class ShirtNumberDialog
    {
        private const int Columns = 11;
        private const float CenterX = 960f, CenterY = 545f, Width = 1320f, Height = 960f, CellWidth = 108f, CellHeight = 64f, StepX = 114f, StepY = 70f, Top = 878f, LegendY = 258f, LegendStep = 290f, LegendText = 240f;
        private readonly GameObject _root;
        private readonly Text _title, _note;
        private readonly UiButton[] _cell = new UiButton[CareerSession.MaxShirtNumber];
        private readonly bool[] _taken = new bool[CareerSession.MaxShirtNumber + 1];
        private readonly UiButton _confirm, _cancel;
        private CareerSession _session;
        private int _playerId, _picked;

        /// <summary>Se cambió el dorsal (con el texto para la línea de estado).</summary>
        public Action<string> Changed;

        /// <summary>Está abierto.</summary>
        public bool Visible => _root.activeSelf;

        /// <summary>Crea el cuadro (oculto).</summary>
        /// <param name="parent">Área de diseño de la carrera.</param>
        public ShirtNumberDialog(Transform parent)
        {
            Transform p = CareerPage.CreateGroup(parent, "Dorsal");
            _root = p.gameObject;
            UiKit.Panel(p, "Velo", UiKit.Reference * 0.5f, UiKit.FullScreenSize, new Color(0f, 0f, 0f, 0.78f));
            UiTheme.FrameEdge(UiTheme.Frame(p, "Tarjeta", new Vector2(CenterX, CenterY), new Vector2(Width, Height))).color = UiTheme.Accent;
            _title = UiKit.Label(p, "Titulo", new Vector2(CenterX, 965f), new Vector2(1240f, 64f), string.Empty, 38, UiTheme.Text);
            for (int i = 0; i < _cell.Length; i++)
            {
                var at = new Vector2(CenterX + (i % Columns - (Columns - 1) * 0.5f) * StepX, Top - i / Columns * StepY);
                _cell[i] = UiKit.Button(p, "Numero" + (i + 1), at, new Vector2(CellWidth, CellHeight), CareerText.Num(i + 1), 30, UiTheme.Button);
            }

            // Qué quiere decir cada color.
            Color[] colors = { UiTheme.Available, UiTheme.Taken, UiTheme.Gold, UiTheme.Accent };
            for (int i = 0; i < colors.Length; i++)
            {
                float x = CenterX + (i - (colors.Length - 1) * 0.5f) * LegendStep - LegendStep * 0.4f;
                UiKit.Panel(p, "Borde" + i, new Vector2(x, LegendY), new Vector2(34f, 30f), UiTheme.Line);
                UiKit.Panel(p, "Color" + i, new Vector2(x, LegendY), new Vector2(30f, 26f), colors[i]);
                UiKit.Label(p, "Leyenda" + i, new Vector2(x + 28f + LegendText * 0.5f, LegendY), new Vector2(LegendText, 40f), Locale.Get("shirt.legend" + i), 26, UiTheme.Text, TextAnchor.MiddleLeft);
            }

            _note = UiKit.Label(p, "Aviso", new Vector2(CenterX, 202f), new Vector2(1240f, 66f), string.Empty, 27, UiTheme.TextDim);
            _note.horizontalOverflow = HorizontalWrapMode.Wrap;
            _confirm = UiKit.Button(p, "Confirmar", new Vector2(690f, 125f), new Vector2(480f, 84f), string.Empty, 30, UiTheme.AccentDark);
            _cancel = UiKit.Button(p, "Cancelar", new Vector2(1230f, 125f), new Vector2(480f, 84f), Locale.Get("shirt.cancel"), 30, UiTheme.Button);
            _root.SetActive(false);
        }

        /// <summary>Muestra los números para un jugador del plantel.</summary>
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
            _picked = p.ShirtNumber;
            for (int n = 1; n < _taken.Length; n++)
            {
                _taken[n] = session.ShirtNumberHolder(n) != null;
            }

            _title.text = CareerText.Format("shirt.title", (p.FirstName + " " + p.LastName).Trim(), p.ShirtNumber);
            Refresh();
            _root.SetActive(true);
            _root.transform.SetAsLastSibling();
        }

        private void Refresh()
        {
            int own = _session.Data.Players[_playerId].ShirtNumber;
            for (int i = 0; i < _cell.Length; i++)
            {
                int n = i + 1;
                _cell[i].Background.color = n == own ? UiTheme.Gold : n == _picked ? UiTheme.Accent : _taken[n] ? UiTheme.Taken : UiTheme.Available;
                _cell[i].Label.color = n == own ? UiTheme.OnAccent : n != _picked && _taken[n] ? UiTheme.TextMuted : UiTheme.Text;
            }

            Player holder = _session.ShirtNumberHolder(_picked);
            bool changes = _picked != own;
            _note.text = !changes ? Locale.Get("shirt.pick")
                : holder == null ? CareerText.Format("shirt.free", _picked) : CareerText.Format("shirt.taken", _picked, holder.LastName, _session.NextFreeShirtNumber(_picked, _playerId));
            _note.color = changes && holder != null ? UiTheme.Amber : UiTheme.TextDim;
            _confirm.SetVisible(changes);
            _confirm.Label.text = CareerText.Format("shirt.confirm", _picked);
        }

        /// <summary>Atiende un toque (siempre se lo queda: el cuadro es modal).</summary>
        /// <param name="p">Punto.</param>
        public void Tap(Vector2 p)
        {
            for (int i = 0; i < _cell.Length; i++)
            {
                if (_cell[i].Contains(p))
                {
                    _picked = i + 1;
                    Refresh();
                    return;
                }
            }

            if (_confirm.Root.activeSelf && _confirm.Contains(p))
            {
                Player holder = _session.ShirtNumberHolder(_picked);
                bool done = _session.SetShirtNumber(_playerId, _picked);
                string name = _session.Data.Players[_playerId].LastName;
                Hide();
                if (done)
                {
                    Changed?.Invoke(holder == null ? CareerText.Format("shirt.done", name, _picked)
                        : CareerText.Format("shirt.done_moved", name, _picked, holder.LastName, holder.ShirtNumber));
                }
            }
            else if (_cancel.Contains(p) || Mathf.Abs(p.x - CenterX) > Width * 0.5f || Mathf.Abs(p.y - CenterY) > Height * 0.5f)
            {
                Hide();
            }
        }

        /// <summary>Lo cierra sin cambiar nada.</summary>
        public void Hide() => _root.SetActive(false);
    }
}

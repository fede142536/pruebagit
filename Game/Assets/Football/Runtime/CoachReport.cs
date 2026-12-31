using System.Collections.Generic;
using Football.Core.Common;
using Football.Core.Domain;
using Football.Core.MatchCore;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>Informe de la pausa. Se arma al pedirlo y solo se actualiza al tocar una orden o un cambio.</summary>
    internal sealed class CoachReport
    {
        private const int Metrics = 8, Rows = 3;
        private static readonly Color Rival = new Color(1f, 0.54f, 0.48f);
        private readonly GameObject _root;
        private readonly UiButton _back, _squad;
        private readonly UiButton[] _orders = new UiButton[5];
        private readonly Text _score, _advice, _remaining, _status, _ordersTitle;
        private readonly Comparison _comparison;
        private readonly Change[] _rows = new Change[Rows];
        private readonly ShotMapView _map;
        private List<CoachChoices.Option> _choices;

        internal bool Visible => _root.activeSelf;
        internal enum Action { Stay, Back, Squad }

        internal CoachReport(Transform parent, string[] orders)
        {
            _root = UiKit.Panel(parent, "InformeDT", UiKit.Reference * 0.5f, UiKit.Reference, UiTheme.Card).gameObject;
            Transform t = _root.transform;
            UiTheme.Heading(t, "Titulo", new Vector2(294f, 1001f), new Vector2(520f, 76f), Locale.Get("dt.title"), 50, UiTheme.Text);
            _score = Label(t, 1030, 999, 940, 66, 36, UiTheme.Text);
            _back = UiKit.Button(t, "Volver", new Vector2(1735f, 995f), new Vector2(292f, 90f), Locale.Get("mx.back"), 32, UiTheme.Accent);
            _back.Label.color = UiTheme.OnAccent;

            _comparison = new Comparison(t, false);
            UiTheme.Frame(t, "Remates", new Vector2(941f, 570f), new Vector2(740f, 720f));
            _map = new ShotMapView(t, new Vector2(941f, 636f), new Vector2(646f, 350f), true);
            UiKit.Panel(t, "Linea", new Vector2(941f, 350f), new Vector2(680f, 2f), UiTheme.Line);
            Label(t, 941, 320, 668, 40, 26, UiTheme.Gold).text = Locale.Get("dt.read");
            _advice = Label(t, 941, 263, 688, 78, 27, UiTheme.Text);

            UiTheme.Frame(t, "Banco", new Vector2(1610f, 570f), new Vector2(558f, 720f));
            UiTheme.Heading(t, "BancoTitulo", new Vector2(1610f, 882f), new Vector2(506f, 50f), Locale.Get("dt.bench"), 34, UiTheme.Text);
            _remaining = Label(t, 1610, 828, 514, 49, 24, UiTheme.AccentStrong);
            for (int i = 0; i < Rows; i++) _rows[i] = new Change(t, 727 - 141 * i);
            _status = Label(t, 1610, 347, 508, 60, 23, UiTheme.Gold);
            _squad = UiKit.Button(t, "VerPlantel", new Vector2(1610f, 266f), new Vector2(504f, 78f), Locale.Get("mx.squad"), 26, UiTheme.Selected);

            _ordersTitle = Label(t, 960, 163, 1780, 54, 27, UiTheme.AccentStrong);
            for (int i = 0; i < _orders.Length; i++)
                _orders[i] = UiKit.Button(t, "Orden" + i, new Vector2(220 + i * 370, 75), new Vector2(356, 94), orders[i + 1], 27, UiTheme.Button);
        }

        private static Text Label(Transform t, int x, int y, int w, int h, int size, Color color) =>
            UiKit.Label(t, "Dato", new Vector2(x, y), new Vector2(w, h), string.Empty, size, color);

        internal void Hide()
        {
            _root.SetActive(false);
            _choices = null;
        }

        internal void Show(MatchEngine engine, string aggregate)
        {
            _root.SetActive(true);
            TeamState own = engine.Teams[0], other = engine.Teams[1];
            TeamStats a = own.Stats, b = other.Stats;
            _score.text = string.Format(Locale.Get("tac.score"), own.Name, a.Goals, b.Goals, other.Name, (int)engine.Minute);
            if (aggregate != null) _score.text += "   ·   " + aggregate;
            _comparison.Show(own, other);
            _map.Show(engine.BuildReport(), engine.Config.Pitch);
            _advice.text = CoachChoices.Advice(engine);
            UpdateBench(engine);
            UpdateOrders(own);
        }

        private void UpdateOrders(TeamState own)
        {
            _ordersTitle.text = Locale.Get(own.Shout == TouchlineShout.None ? "dt.pick" : "dt.cancel");
            for (int i = 0; i < _orders.Length; i++)
            {
                bool selected = (int)own.Shout == i + 1;
                _orders[i].Background.color = selected ? UiTheme.PriorityLow : UiTheme.Button;
                _orders[i].Label.color = selected ? UiTheme.OnAccent : UiTheme.Text;
            }
        }

        private void UpdateBench(MatchEngine engine)
        {
            _choices = CoachChoices.Get(engine, Rows);
            _remaining.text = string.Format(Locale.Get(engine.InHalfTimeBreak ? "dt.half" : "dt.left"), engine.SubstitutionsLeft(0), engine.WindowsLeft(0));
            bool suggested = false;
            for (int i = 0; i < Rows; i++)
            {
                _rows[i].Show(engine, i < _choices.Count ? _choices[i] : default);
                if (i < _choices.Count && _choices[i].Bench >= 0) suggested = true;
            }
            int queued = engine.PendingSubstitutions(0);
            _status.text = queued > 0 ? string.Format(Locale.Get("dt.queued"), queued)
                : Locale.Get(suggested ? "dt.suggest" : "dt.watch");
        }

        internal Action Tap(Vector2 point, MatchEngine engine, MatchTape tape)
        {
            if (_back.Contains(point)) return Action.Back;
            if (_squad.Contains(point)) return Action.Squad;
            for (int i = 0; i < _orders.Length; i++)
            {
                if (!_orders[i].Contains(point)) continue;
                var order = (TouchlineShout)(i + 1);
                tape.Shout(engine.Teams[0].Shout == order ? TouchlineShout.None : order);
                UpdateOrders(engine.Teams[0]);
                return Action.Stay;
            }
            for (int i = 0; i < Rows && i < _choices.Count; i++)
            {
                if (!_rows[i].Button.Contains(point)) continue;
                CoachChoices.Option c = _choices[i];
                bool ok = c.Pending ? tape.CancelSubstitution(c.Player) : tape.RequestSubstitution(c.Player, c.Bench) == SubstitutionResult.Accepted;
                UpdateBench(engine);
                _advice.text = CoachChoices.Advice(engine);
                if (!ok) _status.text = Locale.Get("dt.refused");
                break;
            }
            return Action.Stay;
        }

        /// <summary>Las primeras cuatro métricas se ven directamente en la pausa cuando no hay charla.</summary>
        internal sealed class Comparison
        {
            private readonly GameObject _root;
            private readonly Text[] _clubs = new Text[2];
            private readonly Metric[] _metrics;

            internal Comparison(Transform parent, bool compact)
            {
                _root = UiKit.Panel(parent, "Comparacion", UiKit.Reference * 0.5f, UiKit.Reference, Color.clear).gameObject;
                Transform t = _root.transform;
                int x = compact ? 900 : 290, top = compact ? 780 : 876;
                UiTheme.Frame(t, "Datos", new Vector2(x, compact ? 613 : 570), new Vector2(520, compact ? 440 : 720));
                _clubs[0] = Label(t, x - 123, top, 224, 66, 29, UiTheme.AccentStrong);
                _clubs[1] = Label(t, x + 123, top, 224, 66, 29, Rival);
                _metrics = new Metric[compact ? 4 : Metrics];
                for (int i = 0; i < _metrics.Length; i++) _metrics[i] = new Metric(t, i, x, top - 81 - 76 * i);
                Hide();
            }

            internal void Hide() => _root.SetActive(false);

            internal void Show(TeamState own, TeamState other)
            {
                _root.SetActive(true);
                TeamStats a = own.Stats, b = other.Stats;
                _clubs[0].text = own.Name;
                _clubs[1].text = other.Name;
                int total = a.PossessionTicks + b.PossessionTicks;
                int share = total == 0 ? 0 : Mathf.RoundToInt(100f * a.PossessionTicks / total);
                _metrics[0].Show(share, total == 0 ? 0 : 100 - share, total == 0 ? "—" : share + "%", total == 0 ? "—" : (100 - share) + "%");
                _metrics[1].Show(a.Shots, b.Shots);
                _metrics[2].Show(a.ShotsOnTarget, b.ShotsOnTarget);
                _metrics[3].Show(a.Xg, b.Xg, a.Xg.ToString("0.00", NumberText.Format), b.Xg.ToString("0.00", NumberText.Format));
                if (_metrics.Length == 4) return;
                _metrics[4].Show(a.PassesCompleted, b.PassesCompleted);
                _metrics[5].Show(a.Recoveries, b.Recoveries);
                _metrics[6].Show(a.Saves, b.Saves);
                _metrics[7].Show(a.Fouls, b.Fouls);
            }
        }

        /// <summary>Comparación proporcional. Sin datos queda la línea neutra.</summary>
        private sealed class Metric
        {
            private const int Width = 460;
            private readonly Text _left, _right;
            private readonly Image _own, _other;
            internal Metric(Transform t, int index, int x, int y)
            {
                Label(t, x, y, 302, 48, 27, UiTheme.Text).text = Locale.Get("dt.stat." + index);
                _left = Label(t, x - 190, y, 88, 48, 29, UiTheme.AccentStrong);
                _right = Label(t, x + 190, y, 88, 48, 29, Rival);
                _other = UiKit.Panel(t, "Total", new Vector2(x, y - 30), new Vector2(Width, 8), Rival);
                _own = UiKit.Panel(t, "Propio", new Vector2(x, y - 30), new Vector2(Width, 8), UiTheme.Accent);
            }

            internal void Show(float a, float b, string left = null, string right = null)
            {
                _left.text = left ?? ((int)a).ToString();
                _right.text = right ?? ((int)b).ToString();
                _other.color = a + b > 0 ? Rival : UiTheme.Line;
                _own.gameObject.SetActive(a > 0);
                if (a <= 0) return;
                float w = Width * a / (a + b);
                _own.rectTransform.sizeDelta = new Vector2(w, 8);
                _own.rectTransform.anchoredPosition = new Vector2(_other.rectTransform.anchoredPosition.x + (w - Width) / 2, _other.rectTransform.anchoredPosition.y);
            }
        }

        /// <summary>Un jugador en cancha y, si hace falta, el reemplazo recomendado o pendiente.</summary>
        private sealed class Change
        {
            internal readonly UiButton Button;
            private readonly Text _name, _state, _next;
            private readonly Image _row;
            internal Change(Transform t, int y)
            {
                _row = UiKit.Panel(t, "Fila", new Vector2(1610, y), new Vector2(516, 130), UiTheme.Button);
                _name = Label(t, 1530, y + 39, 342, 41, 27, UiTheme.Text);
                _state = Label(t, 1530, y, 342, 37, 24, UiTheme.Body);
                _next = Label(t, 1530, y - 39, 342, 40, 24, UiTheme.PriorityLow);
                Button = UiKit.Button(t, "Cambio", new Vector2(1783, y), new Vector2(148, 106), string.Empty, 23, UiTheme.Selected);
            }

            internal void Show(MatchEngine engine, CoachChoices.Option option)
            {
                MatchPlayer p = option.Player;
                _row.gameObject.SetActive(p != null);
                _name.gameObject.SetActive(p != null);
                _state.gameObject.SetActive(p != null);
                _next.gameObject.SetActive(p != null);
                Button.SetVisible(p != null && option.Bench >= 0);
                if (p == null) return;
                _name.text = p.Number + "  " + PlayerLabels.Surname(p.Name) + " · " + PlayerLabels.Code(p.Role);
                bool tired = p.Stamina < engine.Config.Rules.AiSubstitutionStamina;
                string key = p.Injured ? "dt.hurt" : p.Yellows > 0 ? "dt.yellow" : tired ? "dt.tired" : "dt.energy";
                _state.text = Locale.Get(key) + " · " + EnergyText.Percent(p.Stamina);
                _state.color = p.Injured ? UiTheme.Danger : p.Yellows > 0 || tired ? UiTheme.Gold : EnergyText.ColorOf(p.Stamina);
                if (option.Bench < 0)
                {
                    _next.text = string.Format(Locale.Get("dt.work"), p.Stats.PassesCompleted, p.Stats.Recoveries);
                    _next.color = UiTheme.TextDim;
                    return;
                }
                PlayerMatchView sub = engine.Teams[0].Bench[option.Bench];
                string energy = EnergyText.Percent(MatchPlayer.StartStamina(engine.Config.Player, sub.Fitness));
                _next.text = "▲ " + PlayerLabels.Surname(sub.Name) + " · " + PlayerLabels.Code(sub.Role) + " " + energy;
                _next.color = UiTheme.PriorityLow;
                Button.Label.text = Locale.Get(option.Pending ? "dt.undo" : "dt.apply");
                Button.Label.color = option.Pending ? UiTheme.Gold : UiTheme.Text;
                Button.Background.color = option.Pending ? UiTheme.Selected : UiTheme.Available;
            }
        }
    }
}

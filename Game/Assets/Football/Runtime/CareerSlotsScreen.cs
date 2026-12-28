using Football.Core.Common;
using System;
using System.Globalization;
using Football.Core.Career;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Primera pantalla del Modo Carrera: las cinco ranuras de partida. Una ranura libre ofrece crear una carrera desde cero; una
    /// ocupada muestra club, DT, temporada y fecha, y permite continuarla o borrarla (el borrado pide un segundo toque).
    /// Solo muestra los resúmenes que le da el controlador y pide acciones: no lee archivos ni guarda nada.
    /// </summary>
    public sealed class CareerSlotsScreen : CareerPage
    {
        private const float RowHeight = 140f, RowStep = 158f, FirstRowY = 850f;
        private const float BadgeX = 260f, TextX = 700f, MainX = 1290f, DeleteX = 1610f, AloneX = 1540f;

        private readonly UiButton[] _main = new UiButton[CareerSlots.Count];
        private readonly UiButton[] _delete = new UiButton[CareerSlots.Count];
        private readonly Text[] _title = new Text[CareerSlots.Count];
        private readonly Text[] _detail = new Text[CareerSlots.Count];
        private readonly CareerSlotSummary[] _summaries = new CareerSlotSummary[CareerSlots.Count];
        private readonly UiButton _back;
        private int _armedDelete = -1;

        /// <summary>Crea la pantalla (oculta).</summary>
        public CareerSlotsScreen(Transform root, ICareerHost host) : base(root, "Ranuras", host)
        {
            Transform p = Panel;
            _back = UiKit.Button(p, "Volver", new Vector2(160f, 1020f), new Vector2(220f, 70f), Locale.Get("career.exit"), 28, UiTheme.Button);
            UiKit.Label(p, "Titulo", new Vector2(960f, 1010f), new Vector2(1000f, 80f), Locale.Get("slots.title"), 52, UiTheme.Text);
            UiKit.Label(p, "Ayuda", new Vector2(960f, 940f), new Vector2(1500f, 40f), Locale.Get("slots.hint"), 24, UiTheme.TextDim);
            for (int i = 0; i < CareerSlots.Count; i++)
            {
                float y = FirstRowY - 40f - i * RowStep;
                UiTheme.Frame(p, "Fila" + i, new Vector2(960f, y), new Vector2(1560f, RowHeight));
                UiKit.Label(p, "Numero" + i, new Vector2(BadgeX, y), new Vector2(160f, 100f), (i + 1).ToString(CultureInfo.InvariantCulture), 80, UiTheme.Accent);
                _title[i] = UiKit.Label(p, "Titulo" + i, new Vector2(TextX, y + 28f), new Vector2(760f, 56f), string.Empty, 38, UiTheme.Text, TextAnchor.MiddleLeft);
                _detail[i] = UiKit.Label(p, "Detalle" + i, new Vector2(TextX, y - 28f), new Vector2(760f, 44f), string.Empty, 24, UiTheme.TextDim, TextAnchor.MiddleLeft);
                _main[i] = UiKit.Button(p, "Principal" + i, new Vector2(MainX, y), new Vector2(380f, 90f), string.Empty, 32, UiTheme.AccentDark);
                _delete[i] = UiKit.Button(p, "Borrar" + i, new Vector2(DeleteX, y), new Vector2(240f, 90f), Locale.Get("slots.delete"), 26, UiTheme.Button);
            }
        }

        /// <summary>Carga los resúmenes de las cinco ranuras y desarma cualquier borrado a medias.</summary>
        /// <param name="summaries">Un resumen por ranura (en orden).</param>
        public void Set(CareerSlotSummary[] summaries)
        {
            for (int i = 0; i < CareerSlots.Count; i++)
            {
                _summaries[i] = summaries != null && i < summaries.Length ? summaries[i] : new CareerSlotSummary { Slot = i + 1 };
            }

            _armedDelete = -1;
            Refresh();
        }

        /// <inheritdoc />
        public override void Refresh()
        {
            for (int i = 0; i < CareerSlots.Count; i++)
            {
                CareerSlotSummary s = _summaries[i];
                if (s == null)
                {
                    continue;
                }

                bool filled = s.Exists;
                _delete[i].SetVisible(filled);
                _main[i].Place(new Vector2(filled ? MainX : AloneX, _main[i].Center.y), _main[i].Size); // sin BORRAR al lado, el botón ocupa el borde de la fila
                if (!filled)
                {
                    _title[i].text = Locale.Get("slots.empty");
                    _detail[i].text = Locale.Get("slots.empty_hint");
                    _main[i].Label.text = Locale.Get("slots.new");
                    _main[i].Background.color = UiTheme.AccentDark;
                }
                else if (s.Unreadable)
                {
                    _title[i].text = Locale.Get("slots.broken");
                    _detail[i].text = Locale.Get("slots.broken_hint");
                    _main[i].Label.text = Locale.Get("slots.continue");
                    _main[i].Background.color = UiTheme.Button;
                }
                else
                {
                    _title[i].text = s.ClubName.Length > 0 ? s.ClubName : Locale.Get("jobs.free");
                    _detail[i].text = string.Format(NumberText.Format, Locale.Get("slots.detail"), s.ManagerName, s.Season,
                        s.Today.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture));
                    _main[i].Label.text = Locale.Get("slots.continue");
                    _main[i].Background.color = UiTheme.AccentDark;
                }

                _delete[i].Label.text = Locale.Get(_armedDelete == i ? "slots.delete_confirm" : "slots.delete");
                _delete[i].Background.color = _armedDelete == i ? UiTheme.Danger : UiTheme.Button;
            }
        }

        /// <inheritdoc />
        public override void Tap(Vector2 p)
        {
            if (_back.Contains(p)) { Host.Request(CareerAction.Exit); return; }
            for (int i = 0; i < CareerSlots.Count; i++)
            {
                CareerSlotSummary s = _summaries[i];
                if (s == null)
                {
                    continue;
                }

                if (s.Exists && _delete[i].Contains(p))
                {
                    if (_armedDelete == i)
                    {
                        _armedDelete = -1;
                        Host.SelectSlot(s.Slot, CareerAction.DeleteSlot);
                    }
                    else
                    {
                        _armedDelete = i; // el primer toque solo arma el borrado; otro toque en cualquier lado lo desarma
                        Refresh();
                    }

                    return;
                }

                if (_main[i].Contains(p))
                {
                    _armedDelete = -1;
                    if (!s.Exists)
                    {
                        Host.SelectSlot(s.Slot, CareerAction.NewInSlot);
                    }
                    else if (s.Unreadable)
                    {
                        Host.SetStatus(Locale.Get("slots.broken_hint"));
                    }
                    else
                    {
                        Host.SelectSlot(s.Slot, CareerAction.LoadGame);
                    }

                    return;
                }
            }

            if (_armedDelete >= 0)
            {
                _armedDelete = -1;
                Refresh();
            }
        }
    }
}

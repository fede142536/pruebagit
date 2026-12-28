using System;
using System.Collections.Generic;
using System.Globalization;
using Football.Core.Career;
using Football.Core.Domain;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Reclutamiento de las divisiones inferiores. Tres solapas: reclutadores (contratar, despedir y enviar de viaje a una provincia por 3, 6, 9 o 12 meses),
    /// informes (candidatos de 15 a 17 años: se ficha a los que se quiera o se descartan) y pedidos de salida (juveniles de 18 que piden irse: ofrecerles contrato o dejarlos ir).
    /// Solo muestra el estado del núcleo y le envía órdenes; los números salen de <see cref="RecruitingConfig"/>.
    /// </summary>
    public sealed class CareerRecruitingScreen : CareerPage
    {
        private const int Rows = 9, ModeCount = 3, SortCount = 5;
        private const float SideX = 1690f, SideWidth = 340f;
        private static readonly float[] Centres = { 300f, 560f, 700f, 840f, 1010f, 1210f, 1400f };
        private static readonly float[] Widths = { 400f, 130f, 120f, 130f, 170f, 190f, 180f };
        private static readonly Color Good = new Color(0.45f, 0.86f, 0.55f), Warn = new Color(0.97f, 0.8f, 0.3f);

        private readonly TextGrid _grid;
        private readonly UiButton[] _modes = new UiButton[ModeCount];
        private readonly UiButton _prev, _next, _back, _action, _action2, _provincePrev, _provinceNext, _monthsButton, _send, _sort, _focusPrev, _focusNext;
        private readonly Text _page, _detail, _province, _focus, _sendInfo;
        private int _mode, _offset, _selected = -1, _provinceIndex, _monthsIndex, _sortMode, _focusIndex;
        private int _armedFire = -1; // reclutador que espera el segundo toque para ser despedido
        private List<Recruiter> _recruiters = new List<Recruiter>();
        private List<RecruitProspect> _prospects = new List<RecruitProspect>();
        private List<LeaveRequest> _requests = new List<LeaveRequest>();

        /// <summary>Crea la pantalla (oculta).</summary>
        /// <param name="root">Área de diseño del contenedor.</param>
        /// <param name="host">Contenedor.</param>
        public CareerRecruitingScreen(Transform root, ICareerHost host) : base(root, "Reclutamiento", host)
        {
            Transform p = Panel;
            UiTheme.Frame(p, "Fondo", new Vector2(960f, 565f), new Vector2(1840f, 810f));
            UiTheme.Heading(p, "Titulo", new Vector2(380f, 925f), new Vector2(500f, 50f), Locale.Get("recruit.title"), 34, UiTheme.Accent);
            for (int i = 0; i < ModeCount; i++)
            {
                _modes[i] = UiKit.Button(p, "Solapa" + i, new Vector2(790f + 280f * i, 925f), new Vector2(260f, 52f), Locale.Get("recruit.mode." + i), 25, UiTheme.Button);
            }

            _grid = new TextGrid(p, "Filas", new Vector2(80f, 846f), 58f, Centres, Widths, Rows + 1, 20);
            _prev = UiKit.Button(p, "Anterior", new Vector2(700f, 120f), new Vector2(110f, 56f), "<", 30, UiTheme.Button);
            _next = UiKit.Button(p, "Siguiente", new Vector2(1080f, 120f), new Vector2(110f, 56f), ">", 30, UiTheme.Button);
            _page = UiKit.Label(p, "Pagina", new Vector2(890f, 120f), new Vector2(240f, 56f), string.Empty, 25, UiTheme.TextDim);
            _back = UiKit.Button(p, "Volver", new Vector2(250f, 120f), new Vector2(240f, 64f), Locale.Get("career.back"), 28, UiTheme.AccentDark);
            _sort = UiKit.Button(p, "Orden", new Vector2(1330f, 120f), new Vector2(320f, 56f), string.Empty, 25, UiTheme.Button);
            _detail = UiKit.Label(p, "Detalle", new Vector2(SideX, 815f), new Vector2(SideWidth, 230f), string.Empty, 23, UiTheme.Text, TextAnchor.UpperLeft);
            _provincePrev = UiKit.Button(p, "ProvinciaMenos", new Vector2(1550f, 660f), new Vector2(60f, 56f), "<", 26, UiTheme.Button);
            _provinceNext = UiKit.Button(p, "ProvinciaMas", new Vector2(1830f, 660f), new Vector2(60f, 56f), ">", 26, UiTheme.Button);
            _province = UiKit.Label(p, "Provincia", new Vector2(SideX, 660f), new Vector2(210f, 56f), string.Empty, 23, UiTheme.Text);
            _focusPrev = UiKit.Button(p, "PuestoMenos", new Vector2(1550f, 594f), new Vector2(60f, 56f), "<", 26, UiTheme.Button);
            _focusNext = UiKit.Button(p, "PuestoMas", new Vector2(1830f, 594f), new Vector2(60f, 56f), ">", 26, UiTheme.Button);
            _focus = UiKit.Label(p, "Puesto", new Vector2(SideX, 594f), new Vector2(210f, 56f), string.Empty, 23, UiTheme.Text);
            _monthsButton = UiKit.Button(p, "Meses", new Vector2(SideX, 528f), new Vector2(SideWidth, 56f), string.Empty, 25, UiTheme.Button);
            _sendInfo = UiKit.Label(p, "InfoViaje", new Vector2(SideX, 445f), new Vector2(SideWidth, 96f), string.Empty, 22, UiTheme.Gold, TextAnchor.UpperLeft);
            _send = UiKit.Button(p, "Enviar", new Vector2(SideX, 360f), new Vector2(SideWidth, 60f), Locale.Get("recruit.send"), 25, UiTheme.Accent);
            _action = UiKit.Button(p, "Accion", new Vector2(SideX, 285f), new Vector2(SideWidth, 60f), string.Empty, 25, UiTheme.Accent);
            _action2 = UiKit.Button(p, "Accion2", new Vector2(SideX, 210f), new Vector2(SideWidth, 60f), string.Empty, 25, UiTheme.AccentDark);
        }

        /// <inheritdoc />
        public override void SetVisible(bool visible)
        {
            if (visible)
            {
                _offset = 0;
                _selected = -1;
                _armedFire = -1;
            }

            base.SetVisible(visible);
        }

        private static string Stars(int n) => new string('*', Mathf.Clamp(n, 0, 5)) + new string('-', 5 - Mathf.Clamp(n, 0, 5));

        private static readonly Position[] Positions = (Position[])Enum.GetValues(typeof(Position));

        /// <summary>Puesto elegido para el viaje: el 0 es «cualquiera».</summary>
        private Position? Focus => _focusIndex == 0 ? (Position?)null : Positions[_focusIndex - 1];

        private static string FocusText(Position? focus) => Locale.Get(focus.HasValue ? "pos." + focus.Value : "recruit.focus_any");

        private static string DateText(DateTime date) => date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

        private int Count => _mode == 0 ? _recruiters.Count : _mode == 1 ? _prospects.Count : _requests.Count;

        private string[] Provinces => Session.Recruiting.ProvinceKeys;

        private int[] Months => Session.Recruiting.TripMonths;

        /// <inheritdoc />
        public override void Refresh()
        {
            if (Session == null)
            {
                return;
            }

            _recruiters = new List<Recruiter>(Session.HiredRecruiters);
            _recruiters.AddRange(Session.AvailableRecruiters);
            _prospects = Session.SortedProspects((ProspectSort)_sortMode);
            _requests = Session.LeaveRequests;
            _selected = Mathf.Clamp(_selected, -1, Count - 1);
            _offset = Mathf.Min(_offset, Mathf.Max(0, (Count - 1) / Rows * Rows)); // si se vació la última página, vuelve a la anterior
            _sort.SetVisible(_mode == 1);
            _sort.Label.text = Locale.Get("recruit.sort." + _sortMode);
            for (int i = 0; i < ModeCount; i++)
            {
                _modes[i].Background.color = i == _mode ? UiTheme.Accent : UiTheme.Button;
            }

            _grid.Clear();
            if (_mode == 0)
            {
                _grid.SetRow(0, Locale.Get("recruit.col.name"), Locale.Get("recruit.col.exp"), Locale.Get("recruit.col.opinion"), Locale.Get("recruit.col.wage"), Locale.Get("recruit.col.state"),
                    Locale.Get("recruit.col.destination"), Locale.Get("recruit.col.return"));
            }
            else if (_mode == 1)
            {
                _grid.SetRow(0, Locale.Get("agents.col.player"), Locale.Get("recruit.col.age"), Locale.Get("medical.col.pos"), Locale.Get("recruit.col.potential"), Locale.Get("recruit.col.interest"), Locale.Get("recruit.col.rating"), Locale.Get("recruit.col.valid"));
            }
            else
            {
                _grid.SetRow(0, Locale.Get("agents.col.player"), Locale.Get("recruit.col.age"), Locale.Get("medical.col.pos"), Locale.Get("recruit.col.rating"), Locale.Get("recruit.col.province"), Locale.Get("recruit.col.deadline"));
            }

            for (int k = 0; k < Rows && _offset + k < Count; k++)
            {
                int row = k + 1;
                int index = _offset + k;
                if (_mode == 0)
                {
                    Recruiter r = _recruiters[index];
                    RecruitTrip trip = Session.TripOf(r.Id);
                    string state = !r.Hired ? Locale.Get("recruit.state.available") : trip != null ? Locale.Get("recruit.state.trip") : Locale.Get("recruit.state.hired");
                    _grid.SetRow(row, CareerText.Fit(r.Name, 22), Stars(r.Experience), Stars(r.Opinion), CareerText.Money(Session.RecruiterWage(r)), state,
                        trip != null ? Locale.Get("province." + trip.Province) : "—", trip != null ? DateText(trip.End) : "—");
                    _grid.SetColor(row, 4, !r.Hired ? UiTheme.TextDim : trip != null ? Warn : Good);
                }
                else if (_mode == 1)
                {
                    RecruitProspect pr = _prospects[index];
                    Player p = pr.Player;
                    RivalInterest interest = Session.InterestIn(pr);
                    _grid.SetRow(row, CareerText.Fit(p.FirstName.Substring(0, Mathf.Min(1, p.FirstName.Length)) + ". " + p.LastName, 22), p.AgeOn(Data.Today).ToString(), Locale.Get("pos." + p.Position),
                        pr.PotentialLow + "-" + pr.PotentialHigh, Locale.Get("recruit.interest." + interest), pr.EstimatedOverall.ToString(),
                        Mathf.Max(0, (int)(pr.ValidUntil - Data.Today).TotalDays) + " " + Locale.Get("recruit.days"));
                    _grid.SetColor(row, 4, interest == RivalInterest.High ? UiTheme.Danger : interest == RivalInterest.Low ? Warn : UiTheme.TextDim);
                }
                else
                {
                    LeaveRequest lr = _requests[index];
                    Player p = Data.Players[lr.PlayerId];
                    string origin = Session.OriginOf(p.Id);
                    _grid.SetRow(row, CareerText.Fit(p.FirstName.Substring(0, Mathf.Min(1, p.FirstName.Length)) + ". " + p.LastName, 22), p.AgeOn(Data.Today).ToString(), Locale.Get("pos." + p.Position),
                        Session.VisibleRating(p).ToString(), origin != null ? Locale.Get("province." + origin) : "—",
                        Mathf.Max(0, (int)(lr.Deadline - Data.Today).TotalDays) + " " + Locale.Get("recruit.days"));
                }

                _grid.Highlight(row, index == _selected);
            }

            int pages = Mathf.Max(1, (Count + Rows - 1) / Rows);
            _page.text = pages > 1 ? CareerText.Format("career.page", _offset / Rows + 1, pages) : string.Empty;
            _prev.SetVisible(pages > 1);
            _next.SetVisible(pages > 1);
            RefreshSide();
        }

        private void RefreshSide()
        {
            bool has = _selected >= 0 && _selected < Count;
            RecruitingConfig rc = Session.Recruiting;
            _provincePrev.SetVisible(false);
            _provinceNext.SetVisible(false);
            _monthsButton.SetVisible(false);
            _focusPrev.SetVisible(false);
            _focusNext.SetVisible(false);
            _focus.text = string.Empty;
            _send.SetVisible(false);
            _sendInfo.text = string.Empty;
            _province.text = string.Empty;
            _action.Background.color = UiTheme.Accent;
            _action.SetVisible(has);
            _action2.SetVisible(false);
            if (!has)
            {
                _detail.text = CareerText.Format("recruit.hint." + _mode, rc.MaxRecruiters);
                _action.SetVisible(false);
                return;
            }

            if (_mode == 0)
            {
                Recruiter r = _recruiters[_selected];
                _detail.text = CareerText.Format("recruit.detail.recruiter", r.Name, Stars(r.Experience), Stars(r.Opinion), CareerText.Money(Session.RecruiterWage(r)), Session.ReportHalfWidth(r), Locale.Get("province." + r.Home));
                RecruitTrip trip = Session.TripOf(r.Id);
                bool armed = r.Hired && _armedFire == r.Id;
                _action.Label.text = Locale.Get(armed ? "recruit.fire_confirm" : r.Hired ? "recruit.fire" : "recruit.hire");
                _action.Background.color = armed ? UiTheme.Danger : r.Hired ? UiTheme.AccentDark : UiTheme.Accent;
                if (trip != null)
                {
                    _sendInfo.text = armed ? Locale.Get("recruit.fire_warning") : CareerText.Format("recruit.trip_info", Locale.Get("province." + trip.Province), DateText(trip.End))
                        + "\n" + CareerText.Format("recruit.trip_focus", FocusText(trip.Focus));
                }
                else if (r.Hired)
                {
                    int months = Months[Mathf.Clamp(_monthsIndex, 0, Months.Length - 1)];
                    _provincePrev.SetVisible(true);
                    _provinceNext.SetVisible(true);
                    _monthsButton.SetVisible(true);
                    _focusPrev.SetVisible(true);
                    _focusNext.SetVisible(true);
                    _focus.text = CareerText.Format("recruit.focus", FocusText(Focus));
                    _send.SetVisible(true);
                    string province = Provinces[Mathf.Clamp(_provinceIndex, 0, Provinces.Length - 1)];
                    _province.text = Locale.Get("province." + province);
                    _monthsButton.Label.text = CareerText.Format("recruit.months", months);
                    int expected = Session.ExpectedCandidates(r, months, province, Focus);
                    _sendInfo.text = CareerText.Format("recruit.send_info", CareerText.Money(Session.TripCost(months)), expected)
                        + (Focus.HasValue ? "\n" + CareerText.Format("recruit.info_focus", Session.FocusedCandidates(expected)) : string.Empty)
                        + (r.Home == province ? "\n" + Locale.Get("recruit.info_home") : string.Empty);
                }
            }
            else if (_mode == 1)
            {
                RecruitProspect pr = _prospects[_selected];
                _detail.text = CareerText.Format("recruit.detail.prospect", pr.Player.FirstName + " " + pr.Player.LastName, pr.Player.AgeOn(Data.Today), Locale.Get("province." + pr.Province),
                    pr.PotentialLow, pr.PotentialHigh, pr.EstimatedOverall, Session.ReserveSquad(Data.UserClubId).Count, Session.MaxReserveSize,
                    Locale.Get("recruit.interest." + Session.InterestIn(pr)));
                _action.Label.text = Locale.Get("recruit.sign");
                _action2.SetVisible(true);
                _action2.Label.text = Locale.Get("recruit.dismiss");
            }
            else
            {
                Player p = Data.Players[_requests[_selected].PlayerId];
                (int low, int high) = Session.VisiblePotentialRange(p);
                _detail.text = CareerText.Format("recruit.detail.leave", p.FirstName + " " + p.LastName, p.AgeOn(Data.Today), Session.VisibleRating(p), low, high, CareerText.Money(Session.YouthCompensation(p)));
                _action.Label.text = Locale.Get("recruit.offer");
                _action2.SetVisible(true);
                _action2.Label.text = Locale.Get("recruit.letgo");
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

            int armedBefore = _armedFire;
            _armedFire = -1; // cualquier otro toque cancela el despido
            for (int i = 0; i < ModeCount; i++)
            {
                if (_modes[i].Contains(p))
                {
                    _mode = i;
                    _offset = 0;
                    _selected = -1;
                    Refresh();
                    return;
                }
            }

            bool has = _selected >= 0 && _selected < Count;
            if (_prev.Root.activeSelf && _prev.Contains(p))
            {
                _offset = Mathf.Max(0, _offset - Rows);
            }
            else if (_next.Root.activeSelf && _next.Contains(p) && _offset + Rows < Count)
            {
                _offset += Rows;
            }
            else if (_sort.Contains(p))
            {
                _sortMode = (_sortMode + 1) % SortCount;
                _offset = 0;
                _selected = -1;
            }
            else if (_provincePrev.Root.activeSelf && _provincePrev.Contains(p))
            {
                _provinceIndex = (_provinceIndex + Provinces.Length - 1) % Provinces.Length;
            }
            else if (_provinceNext.Root.activeSelf && _provinceNext.Contains(p))
            {
                _provinceIndex = (_provinceIndex + 1) % Provinces.Length;
            }
            else if (_focusPrev.Contains(p))
            {
                _focusIndex = (_focusIndex + Positions.Length) % (Positions.Length + 1);
            }
            else if (_focusNext.Contains(p))
            {
                _focusIndex = (_focusIndex + 1) % (Positions.Length + 1);
            }
            else if (_monthsButton.Root.activeSelf && _monthsButton.Contains(p))
            {
                _monthsIndex = (_monthsIndex + 1) % Months.Length;
            }
            else if (has && _send.Root.activeSelf && _send.Contains(p))
            {
                Report(Session.StartRecruitTrip(_recruiters[_selected].Id, Provinces[_provinceIndex], Months[_monthsIndex], Focus));
            }
            else if (has && _action.Root.activeSelf && _action.Contains(p))
            {
                Act(false, armedBefore);
            }
            else if (has && _action2.Root.activeSelf && _action2.Contains(p))
            {
                Act(true, armedBefore);
            }
            else
            {
                int row = _grid.RowAt(p);
                if (row >= 1 && _offset + row - 1 < Count)
                {
                    _selected = _offset + row - 1;
                }
            }

            Refresh();
        }

        private void Act(bool second, int armedBefore)
        {
            if (_mode == 0)
            {
                Recruiter r = _recruiters[_selected];
                if (r.Hired && armedBefore != r.Id)
                {
                    _armedFire = r.Id; // el primer toque solo pide confirmación
                    return;
                }

                Report(r.Hired ? Session.FireRecruiter(r.Id) : Session.HireRecruiter(r.Id));
                _selected = -1;
            }
            else if (_mode == 1)
            {
                int id = _prospects[_selected].Player.Id;
                if (second)
                {
                    Session.DismissProspect(id);
                    Host.SetStatus(Locale.Get("recruit.dismissed"));
                }
                else
                {
                    Report(Session.SignProspect(id));
                }

                _selected = -1;
            }
            else
            {
                int id = _requests[_selected].PlayerId;
                Report(second ? Session.LetYouthGo(id) : Session.OfferProfessionalContract(id));
                _selected = -1;
            }
        }

        private void Report(RecruitResult result) => Host.SetStatus(Locale.Get("recruit.result." + result));
    }
}

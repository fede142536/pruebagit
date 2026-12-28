using System.Collections.Generic;
using System.Linq;
using Football.Core.Career;
using Football.Core.Domain;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Todos los empleados del cuerpo técnico en un solo lugar: el técnico (el usuario), los siete puestos y los reclutadores. A la izquierda la lista, con el nivel, el
    /// sueldo y lo que cada uno aporta al plantel; a la derecha, el elegido y qué se puede hacer con él: capacitarlo, despedirlo o ver quién podría reemplazarlo.
    /// </summary>
    public sealed class CareerStaffScreen : CareerPage
    {
        private const int Rows = 14;
        private const float SideX = 1600f, SideWidth = 500f;
        private static readonly float[] Centres = { 220f, 535f, 735f, 865f, 1120f };
        private static readonly float[] Widths = { 290f, 310f, 100f, 170f, 360f };

        // Una fila: un puesto (con o sin alguien), un reclutador o un candidato.
        private struct Line
        {
            public StaffRole Role;
            public StaffMember Person;
            public Recruiter Recruiter;
            public bool IsRecruiter, IsManager;
        }

        private readonly TextGrid _grid;
        private readonly Text _title, _wages, _name, _post, _detail, _notes;
        private readonly UiButton _train, _candidates, _fire, _trips, _back;
        private readonly List<Line> _lines = new List<Line>();
        private int _selected = -1;
        private bool _choosing, _armed; // mirando candidatos para un puesto; despido esperando el segundo toque
        private Line _place;

        /// <summary>Crea la pantalla (oculta).</summary>
        /// <param name="root">Área de diseño del contenedor.</param>
        /// <param name="host">Contenedor.</param>
        public CareerStaffScreen(Transform root, ICareerHost host) : base(root, "CuerpoTecnico", host)
        {
            Transform p = Panel;
            UiTheme.Frame(p, "Lista", new Vector2(690f, 510f), new Vector2(1300f, 920f));
            _title = UiKit.Label(p, "Titulo", new Vector2(420f, 930f), new Vector2(720f, 54f), string.Empty, 34, UiTheme.Accent, TextAnchor.MiddleLeft);
            _wages = UiKit.Label(p, "Sueldos", new Vector2(1060f, 930f), new Vector2(520f, 54f), string.Empty, 27, UiTheme.TextDim, TextAnchor.MiddleRight);
            _grid = new TextGrid(p, "Filas", new Vector2(60f, 868f), 58f, Centres, Widths, Rows + 1, 26);

            UiTheme.Frame(p, "Elegido", new Vector2(SideX, 510f), new Vector2(560f, 920f));
            _name = UiKit.Label(p, "Nombre", new Vector2(SideX, 925f), new Vector2(SideWidth, 54f), string.Empty, 34, UiTheme.Gold);
            _post = UiKit.Label(p, "Puesto", new Vector2(SideX, 876f), new Vector2(SideWidth, 40f), string.Empty, 27, UiTheme.Text);
            _detail = UiKit.Label(p, "Detalle", new Vector2(SideX, 735f), new Vector2(SideWidth, 220f), string.Empty, 27, UiTheme.Body, TextAnchor.UpperLeft);
            _notes = UiKit.Label(p, "Notas", new Vector2(SideX, 525f), new Vector2(SideWidth, 180f), string.Empty, 26, UiTheme.TextDim, TextAnchor.UpperLeft);
            _train = UiKit.Button(p, "Capacitar", new Vector2(SideX, 380f), new Vector2(SideWidth, 76f), string.Empty, 27, UiTheme.AccentDark);
            _candidates = UiKit.Button(p, "Candidatos", new Vector2(SideX, 294f), new Vector2(SideWidth, 76f), string.Empty, 27, UiTheme.Selected);
            _fire = UiKit.Button(p, "Despedir", new Vector2(SideX, 208f), new Vector2(SideWidth, 76f), string.Empty, 27, UiTheme.Button);
            _trips = UiKit.Button(p, "Reclutamiento", new Vector2(SideX, 380f), new Vector2(SideWidth, 76f), Locale.Get("staff.trips"), 27, UiTheme.AccentDark);
            _back = UiKit.Button(p, "Volver", new Vector2(SideX, 112f), new Vector2(SideWidth, 76f), Locale.Get("career.back"), 28, UiTheme.AccentDark);
        }

        /// <inheritdoc />
        public override void SetVisible(bool visible)
        {
            if (visible)
            {
                _selected = 1; // el primer puesto que se puede tocar: el 0 es el usuario
                _choosing = _armed = false;
            }

            base.SetVisible(visible);
        }

        private void Collect()
        {
            _lines.Clear();
            if (_choosing)
            {
                if (_place.IsRecruiter)
                {
                    _lines.AddRange(Session.AvailableRecruiters.Select(r => new Line { Recruiter = r, IsRecruiter = true }));
                }
                else
                {
                    _lines.AddRange(Session.StaffCandidates(_place.Role).Select(s => new Line { Role = s.Role, Person = s }));
                }

                return;
            }

            _lines.Add(new Line { IsManager = true });
            _lines.AddRange(CareerSession.ManagedRoles.Select(r => new Line { Role = r, Person = Session.StaffIn(r) }));
            List<Recruiter> hired = Session.HiredRecruiters.ToList();
            _lines.AddRange(hired.Select(r => new Line { Recruiter = r, IsRecruiter = true }));
            if (hired.Count < Session.Recruiting.MaxRecruiters)
            {
                _lines.Add(new Line { IsRecruiter = true });
            }
        }

        /// <inheritdoc />
        public override void Refresh()
        {
            if (Session == null || !Session.HasClub)
            {
                return;
            }

            Collect();
            _selected = Mathf.Clamp(_selected, _choosing ? -1 : 0, _lines.Count - 1);
            _title.text = _choosing ? CareerText.Format("staff.candidates_for", PostName(_place)) : Locale.Get("staff.title");
            _wages.text = _choosing ? (_place.IsRecruiter ? string.Empty : CareerText.Format("staff.pool", Session.StaffPoolDaysLeft))
                : CareerText.Format("staff.wages", CareerText.Money(Session.StaffWages));
            _grid.Clear();
            _grid.SetRow(0, Locale.Get("staff.col.post"), Locale.Get("staff.col.name"), Locale.Get("staff.col.level"), Locale.Get("staff.col.wage"), Locale.Get("staff.col.gives"));
            for (int i = 0; i < _lines.Count && i < Rows; i++)
            {
                WriteRow(i);
            }

            RefreshSide();
        }

        private void WriteRow(int i)
        {
            Line l = _lines[i];
            int row = i + 1;
            if (l.IsManager)
            {
                _grid.SetRow(row, Locale.Get("career.staff.0"), Data.Manager.FullName, "-", CareerText.Money(Session.MyContract.WeeklyWage), Locale.Get("staff.you"));
            }
            else if (l.IsRecruiter)
            {
                bool someone = l.Recruiter != null;
                _grid.SetRow(row, Locale.Get("staff.recruiter"), someone ? l.Recruiter.Name : Locale.Get("staff.vacant"), someone ? RecruiterLevel(l.Recruiter) : "-",
                    someone ? CareerText.Money(Session.RecruiterWage(l.Recruiter)) : "-", Locale.Get("staff.effect.recruiter"));
                _grid.SetColor(row, 1, someone ? UiTheme.Text : UiTheme.TextDim);
            }
            else
            {
                bool someone = l.Person != null;
                int ability = l.Person?.Ability ?? 0;
                _grid.SetRow(row, Locale.Get("career.staff." + (int)l.Role), someone ? l.Person.Name : Locale.Get("staff.vacant"), someone ? CareerText.Num(ability) : "-",
                    someone ? CareerText.Money(l.Person.WeeklyWage) : "-", Effect("staff.short.", l.Role, ability));
                _grid.SetColor(row, 1, someone ? UiTheme.Text : UiTheme.Danger);
                _grid.SetColor(row, 4, ability >= Session.StaffPivot ? StatusColors.Good : UiTheme.Gold);
            }

            _grid.Highlight(row, i == _selected);
        }

        private static string RecruiterLevel(Recruiter r) => CareerText.Num(r.Experience) + "/5";

        private string PostName(Line l) => Locale.Get(l.IsManager ? "career.staff.0" : l.IsRecruiter ? "staff.recruiter" : "career.staff." + (int)l.Role);

        private string Effect(string prefix, StaffRole role, int ability)
        {
            (int first, int second) = Session.StaffEffect(role, ability);
            return CareerText.Format(prefix + (int)role, role == StaffRole.Scout || role == StaffRole.Psychologist ? CareerText.Num(first) : Signed(first), Signed(second));
        }

        private static string Signed(int n) => (n > 0 ? "+" : string.Empty) + CareerText.Num(n);

        private void RefreshSide()
        {
            foreach (UiButton b in new[] { _train, _candidates, _fire, _trips })
            {
                b.SetVisible(false);
            }

            _name.text = _post.text = _detail.text = _notes.text = string.Empty;
            if (_selected < 0 || _selected >= _lines.Count)
            {
                _notes.text = Locale.Get(_lines.Count == 0 ? "staff.no_candidates" : "staff.pick_candidate");
                return;
            }

            Line l = _lines[_selected];
            _post.text = PostName(l);
            if (l.IsManager)
            {
                _name.text = Data.Manager.FullName;
                _detail.text = Locale.Get("staff.you_detail");
                return;
            }

            if (l.IsRecruiter)
            {
                RefreshRecruiter(l.Recruiter);
                return;
            }

            StaffMember s = l.Person;
            _name.text = s?.Name ?? Locale.Get("staff.vacant");
            _detail.text = (s != null ? CareerText.Format("staff.detail", s.Ability, Session.CeilingOf(s), CareerText.Money(s.WeeklyWage)) + "\n" : string.Empty)
                           + Effect("staff.effect.", l.Role, s?.Ability ?? 0);
            if (_choosing)
            {
                StaffMember current = Session.StaffIn(l.Role);
                _notes.text = current == null ? CareerText.Format("staff.room", CareerText.Money(Session.FreeWages))
                    : CareerText.Format("staff.replaces", current.Name, current.Ability, CareerText.Money(Session.SeveranceOf(current)));
                Show(_candidates, Locale.Get("staff.hire"));
                return;
            }

            Show(_candidates, Locale.Get(s == null ? "staff.find" : "staff.replace"));
            if (s == null)
            {
                _notes.text = Locale.Get("staff.vacant_note");
                return;
            }

            int weeks = Session.CourseWeeksLeft(s);
            bool top = s.Ability >= Session.CeilingOf(s);
            _notes.text = _armed ? CareerText.Format(Session.IsRespected(s) ? "staff.fire_note_respected" : "staff.fire_note", CareerText.Money(Session.SeveranceOf(s)))
                : weeks > 0 ? CareerText.Format("staff.studying", weeks, s.Ability + 1)
                : top ? Locale.Get("staff.at_ceiling") : CareerText.Format("staff.course_note", Session.CourseWeeks, s.Ability + 1, CareerText.Money(Session.WageAfterCourse(s)));
            if (weeks == 0 && !top)
            {
                Show(_train, CareerText.Format("staff.train", CareerText.Money(Session.CourseCostOf(s))));
            }

            ShowFire();
        }

        private void RefreshRecruiter(Recruiter r)
        {
            _name.text = r?.Name ?? Locale.Get("staff.vacant");
            _detail.text = (r != null ? CareerText.Format("staff.recruiter_detail", r.Experience, r.Opinion, CareerText.Money(Session.RecruiterWage(r)), Locale.Get("province." + r.Home)) + "\n" : string.Empty)
                           + Locale.Get("staff.recruiter_gives");
            if (r == null || _choosing)
            {
                _notes.text = CareerText.Format("staff.recruiter_places", Session.HiredRecruiters.Count(), Session.Recruiting.MaxRecruiters);
                Show(_candidates, Locale.Get(_choosing ? "staff.hire" : "staff.find"));
                return;
            }

            _trips.SetVisible(true);
            _notes.text = Session.TripOf(r.Id) == null ? Locale.Get("staff.recruiter_idle") : _armed ? Locale.Get("recruit.fire_warning") : Locale.Get("staff.recruiter_trip");
            ShowFire();
        }

        private void ShowFire()
        {
            Show(_fire, Locale.Get(_armed ? "recruit.fire_confirm" : "recruit.fire"));
            _fire.Background.color = _armed ? UiTheme.Danger : UiTheme.Button;
        }

        private static void Show(UiButton b, string text)
        {
            b.SetVisible(true);
            b.Label.text = text;
        }

        /// <inheritdoc />
        public override void Tap(Vector2 p)
        {
            bool armed = _armed;
            _armed = false; // cualquier otro toque cancela el despido
            if (_back.Contains(p))
            {
                if (!_choosing)
                {
                    Host.Open(Host.TakeBack(CareerSection.Menu));
                    return;
                }

                ReturnTo(_place);
            }
            else if (_trips.Contains(p))
            {
                Host.OpenFrom(CareerSection.Recruiting, CareerSection.Staff);
                return;
            }
            else if (_train.Contains(p))
            {
                Report(Session.TrainStaff(_lines[_selected].Person.Id), "staff.course_started");
            }
            else if (_candidates.Contains(p))
            {
                if (_choosing)
                {
                    Hire(_lines[_selected]);
                }
                else
                {
                    _place = _lines[_selected];
                    _choosing = true;
                    _selected = 0;
                }
            }
            else if (_fire.Contains(p))
            {
                if (!armed)
                {
                    _armed = true; // el primer toque solo pide confirmación
                }
                else
                {
                    Fire(_lines[_selected]);
                }
            }
            else
            {
                int row = _grid.RowAt(p) - 1;
                if (row >= 0 && row < _lines.Count)
                {
                    _selected = row;
                }
            }

            Refresh();
        }

        private void Hire(Line l)
        {
            if (l.IsRecruiter)
            {
                RecruitResult r = Session.HireRecruiter(l.Recruiter.Id);
                Host.SetStatus(Locale.Get("recruit.result." + r));
                if (Session.HiredRecruiters.Any(x => x.Id == l.Recruiter.Id))
                {
                    ReturnTo(new Line { IsRecruiter = true, Recruiter = l.Recruiter });
                }

                return;
            }

            StaffResult done = Session.HireStaff(l.Person.Id);
            Report(done, "staff.hired");
            if (done == StaffResult.Done)
            {
                ReturnTo(l);
            }
        }

        private void Fire(Line l)
        {
            if (l.IsRecruiter)
            {
                Host.SetStatus(Locale.Get("recruit.result." + Session.FireRecruiter(l.Recruiter.Id)));
                return;
            }

            Report(Session.FireStaff(l.Person.Id), "staff.fired");
        }

        // De los candidatos a la lista, con el mismo puesto elegido.
        private void ReturnTo(Line place)
        {
            _choosing = false;
            Collect();
            _selected = Mathf.Max(0, _lines.FindIndex(x => x.IsRecruiter == place.IsRecruiter && !x.IsManager
                && (place.IsRecruiter ? x.Recruiter?.Id == place.Recruiter?.Id : x.Role == place.Role)));
        }

        private void Report(StaffResult result, string done) => Host.SetStatus(Locale.Get(result == StaffResult.Done ? done : "staff.result." + result));
    }
}

using System;
using System.IO;
using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.MatchCore
{
    /// <summary>Qué se revisa en el VAR.</summary>
    public enum VarSubject
    {
        /// <summary>Un gol: posible offside en el último pase.</summary>
        Offside,
        /// <summary>Un penal cobrado: si hubo falta.</summary>
        PenaltyFoul,
        /// <summary>Una falta en el borde: si fue adentro o afuera del área.</summary>
        PenaltyPlace,
        /// <summary>Una entrada: posible roja.</summary>
        RedCard
    }

    /// <summary>Una revisión del VAR.</summary>
    public struct VarReview
    {
        /// <summary>Qué se revisa.</summary>
        public VarSubject Subject;
        /// <summary>Equipo: el que hizo el gol, el que recibió la falta o, en una posible roja, el que la cometió.</summary>
        public int Team;
        /// <summary>Jugador: el que estaba en la línea o el que hizo la falta.</summary>
        public int PlayerIndex;
        /// <summary>El que recibió la falta (−1 en un gol).</summary>
        public int VictimIndex;
        /// <summary>La decisión cambia: el gol no vale, no es penal (o sí), es roja.</summary>
        public bool Overturned;
        /// <summary>En un offside, metros que estaba adelantado (negativo = habilitado).</summary>
        public float Margin;
        /// <summary>Con qué se sigue.</summary>
        public Restart Next;
        /// <summary>Tarjeta que corresponde al final.</summary>
        public CardResult Card;
    }

    // VAR: revisiones cortas y pocas (goles finitos, penales dudosos, rojas). Mientras duran no corre el reloj; se saltean con un toque (D-334).
    public sealed partial class MatchEngine
    {
        /// <summary>Lo que rodea al partido: árbitro, VAR, césped y altura. Se elige antes de empezar.</summary>
        public MatchConditions Conditions { get; set; } = new MatchConditions();

        /// <summary>La revisión en curso, o la última.</summary>
        public VarReview Review => _review;

        /// <summary>Se está mirando la jugada.</summary>
        public bool Reviewing => Phase == MatchPhase.Review && !_verdictGiven;

        /// <summary>La decisión ya se anunció y todavía no se reanudó.</summary>
        public bool VerdictShown => Phase == MatchPhase.Review && _verdictGiven;

        /// <summary>Revisiones hechas en el partido.</summary>
        public int Reviews { get; private set; }

        private VarReview _review;
        private bool _reviewPending, _verdictGiven;
        private float _reviewTimer;
        private float[] _offsideMargin = Array.Empty<float>();
        private int _lineTeam = -1, _linePlayer = -1; // el último pase que recibió alguien muy cerca de la línea
        private float _lineMargin;
        private long _lineTick;
        private Vec2 _lineSpot;
        private int _goalEvent = -1, _goalScorer = -1, _goalAssist = -1;

        private bool VarOn => Conditions.Var && FullSided && _shootout == null;

        /// <summary>Los que juegan de local, según la hinchada (−1 en cancha neutral).</summary>
        private int HomeSide => Teams[0].HomeSupport == Teams[1].HomeSupport ? -1 : Teams[0].HomeSupport > Teams[1].HomeSupport ? 0 : 1;

        /// <summary>Multiplicador de faltas de un equipo según el árbitro.</summary>
        private float RefereeFouls(int team) => Conditions.FoulsFor(team == HomeSide, HomeSide < 0);

        /// <summary>Multiplicador de tarjetas de un equipo según el árbitro.</summary>
        private float RefereeCards(int team) => Conditions.CardsFor(team == HomeSide, HomeSide < 0);

        /// <summary>Con el pase ya jugado, guarda cuánto se adelantaba cada uno (con el reglamento justo, sin la tolerancia del línea).</summary>
        private void MeasureOffside(TeamState team, float line)
        {
            if (!VarOn)
            {
                return;
            }

            if (_offsideMargin.Length == 0)
            {
                _offsideMargin = new float[Players.Length];
            }

            float dir = team.AttackDirection, limit = MathF.Max(0f, MathF.Max(dir * line, dir * Ball.Pos.X));
            for (int i = 0; i < team.Players.Length; i++)
            {
                MatchPlayer t = team.Players[i];
                _offsideMargin[t.Index] = dir * t.Pos.X - limit;
            }
        }

        /// <summary>El pase llegó a un compañero al que no le cobraron offside: si estaba muy cerca de la línea, queda anotado por si termina en gol.</summary>
        private void NoteFineOffside(MatchPlayer receiver)
        {
            if (!VarOn || !_lineMeasured || _offsideMargin.Length == 0)
            {
                _lineTeam = -1; // de un córner, un lateral o un saque de arco no hay offside, y el pase anterior ya no cuenta
                return;
            }

            bool fine = MathF.Abs(_offsideMargin[receiver.Index]) < Config.Var.FineOffside;
            _lineTeam = fine ? receiver.Team : -1;
            _linePlayer = receiver.Index;
            _lineMargin = _offsideMargin[receiver.Index];
            _lineTick = TickCount;
            _lineSpot = Pitch.Clamp(receiver.Pos, Config.Tuning.OffsideFreeKickClamp);
        }

        /// <summary>Un gol: si el último pase fue finito, se revisa después del festejo.</summary>
        private void ReviewGoal(int scoring, int scorer, int assist)
        {
            _goalEvent = Events.Count - 1;
            _goalScorer = scorer;
            _goalAssist = assist;
            if (!VarOn || _lineTeam != scoring || TickCount - _lineTick > Config.Var.OffsideMemory * Config.TickRate)
            {
                return;
            }

            bool off = _lineMargin > Config.Var.OffsideMargin;
            _review = new VarReview
            {
                Subject = VarSubject.Offside, Team = scoring, PlayerIndex = _linePlayer, VictimIndex = -1, Margin = _lineMargin, Overturned = off,
                Next = off ? new Restart(RestartKind.FreeKick, 1 - scoring, _lineSpot, true, true) : new Restart(RestartKind.KickOff, 1 - scoring, Vec2.Zero)
            };
            _reviewPending = true;
        }

        /// <summary>
        /// Una falta: decide si se revisa. La falta del borde puede cobrarse al revés (penal por tiro libre o tiro libre por penal), un penal de un roce puede no
        /// serlo y una roja directa puede salir del monitor.
        /// </summary>
        /// <returns>Verdadero si el partido espera al VAR.</returns>
        private bool ReviewFoul(MatchPlayer fouler, MatchPlayer victim, FoulKind kind, Restart restart, CardResult card)
        {
            VarConfig v = Config.Var;
            if (!VarOn || fouler.IsKeeper && card == CardResult.Red)
            {
                return false;
            }

            var review = new VarReview { Team = victim.Team, PlayerIndex = fouler.Index, VictimIndex = victim.Index, Next = restart, Card = card };
            bool penalty = restart.Kind == RestartKind.Penalty;
            if (card == CardResult.Red ? _rng.NextFloat() < v.RedReview : kind == FoulKind.SlideBehind && card == CardResult.Yellow && _rng.NextFloat() < v.YellowReview)
            {
                review.Subject = VarSubject.RedCard;
                review.Team = fouler.Team;
                review.Overturned = card == CardResult.Red;
            }
            else if (OnTheEdge(victim.Pos, Teams[fouler.Team].DefendedEnd))
            {
                review.Subject = VarSubject.PenaltyPlace;
                review.Overturned = _rng.NextFloat() < v.EdgeError;
                if (!review.Overturned && !penalty)
                {
                    return false; // un tiro libre bien cobrado afuera no se revisa
                }
            }
            else if (penalty && (kind == FoulKind.Standing || kind == FoulKind.Charge) && card == CardResult.None && _rng.NextFloat() < v.SoftPenaltyReview)
            {
                review.Subject = VarSubject.PenaltyFoul;
                review.Overturned = _rng.NextFloat() < v.SoftPenaltyOverturn;
                if (review.Overturned)
                {
                    int team = fouler.Team; // no hubo nada: la pelota es del arquero
                    review.Next = new Restart(RestartKind.GoalKick, team, new Vec2(Teams[team].DefendedEnd * (Pitch.HalfLength - Config.Pitch.GoalAreaDepth), 0f));
                }
            }
            else
            {
                return false;
            }

            _review = review;
            Owner = null;
            _passActive = _shotLive = _offsideActive = false;
            _advantageTeam = -1;
            Ball.PlaceAt(victim.Pos);
            _prevBallPos = Ball.Pos;
            StartReview();
            return true;
        }

        /// <summary>La falta fue a menos de un paso de la línea del área.</summary>
        private bool OnTheEdge(Vec2 at, float end)
        {
            float depth = end * at.X - (Pitch.HalfLength - Config.Pitch.PenaltyAreaDepth), side = Config.Pitch.PenaltyAreaHalfWidth - MathF.Abs(at.Y);
            return MathF.Abs(MathF.Min(depth, side)) < Config.Var.EdgeMetres;
        }

        private void StartReview()
        {
            _reviewPending = false;
            _verdictGiven = false;
            _reviewTimer = Config.Var.WaitSeconds * MathF.Max(1f, Pace);
            Reviews++;
            Phase = MatchPhase.Review;
            for (int i = 0; i < Players.Length; i++)
            {
                Players[i].Target = Players[i].Pos;
                Players[i].WantsTackle = false;
            }

            AddEvent(MatchEventType.VarCheck, _review.Team, _review.PlayerIndex, Ball.Pos.Horizontal);
        }

        private void TickReview(float dt)
        {
            TickTimers(dt);
            KeepStamina(true);
            MovePlayers(dt);
            KeepStamina(false);
            if (BallInNet)
            {
                RollBehindTheLine(dt);
            }

            _reviewTimer -= dt;
            if (Teams[0].Input.SkipWait || Teams[1].Input.SkipWait)
            {
                _reviewTimer = 0f;
            }

            if (_reviewTimer > 0f)
            {
                return;
            }

            if (!_verdictGiven)
            {
                _verdictGiven = true;
                _reviewTimer = Config.Var.VerdictSeconds * MathF.Max(1f, Pace);
                GiveVerdict();
                return;
            }

            if (_review.Subject == VarSubject.Offside && !_review.Overturned)
            {
                PlaceForKickoff(_review.Next.Team);
                return;
            }

            StartSetPiece(_review.Next);
        }

        /// <summary>La decisión: se corrige el marcador, la falta o la tarjeta.</summary>
        private void GiveVerdict()
        {
            AddEvent(_review.Overturned ? MatchEventType.VarOverturned : MatchEventType.VarConfirmed, _review.Team, _review.PlayerIndex, Ball.Pos.Horizontal);
            if (_review.Subject == VarSubject.Offside)
            {
                if (_review.Overturned)
                {
                    AnnulGoal();
                }

                return;
            }

            MatchPlayer fouler = Players[_review.PlayerIndex];
            if (_review.Subject == VarSubject.PenaltyFoul && _review.Overturned)
            {
                Teams[fouler.Team].Stats.Fouls--;
                fouler.Stats.Fouls--;
                return;
            }

            ShowCard(fouler, _review.Card, Players[_review.VictimIndex].Pos, false);
        }

        private void AnnulGoal()
        {
            TeamState team = Teams[_review.Team];
            team.Stats.Goals--;
            team.Stats.Offsides++;
            if (_goalScorer >= 0)
            {
                MatchPlayer scorer = Players[_goalScorer];
                if (scorer.Team == _review.Team)
                {
                    scorer.Stats.Goals--;
                }
                else
                {
                    scorer.Stats.OwnGoals--;
                }
            }

            if (_goalAssist >= 0)
            {
                Players[_goalAssist].Stats.Assists--;
            }

            if (_shotCount > 0 && _shots[_shotCount - 1].Goal)
            {
                _shots[_shotCount - 1].Goal = false;
            }

            if (_goalEvent >= 0)
            {
                Events.Retype(_goalEvent, MatchEventType.GoalAnnulled); // no queda entre los goles del partido
            }

            BallInNet = false;
        }

        private void WriteReview(BinaryWriter w)
        {
            bool open = _reviewPending || Phase == MatchPhase.Review;
            w.Write(Reviews);
            w.Write(open);
            if (!open)
            {
                return;
            }

            w.Write(_reviewPending);
            w.Write(_verdictGiven);
            w.Write((byte)_review.Subject);
            w.Write(_review.Team);
            w.Write(_review.PlayerIndex);
            w.Write(_review.VictimIndex);
            w.Write(_review.Overturned);
            w.Write(_review.Margin);
            w.Write((byte)_review.Next.Kind);
            w.Write(_review.Next.Team);
            Write(w, _review.Next.Position);
            w.Write(_review.Next.Indirect);
            w.Write(_review.Next.Offside);
            w.Write((byte)_review.Card);
            w.Write(_goalEvent);
            w.Write(_goalScorer);
            w.Write(_goalAssist);
        }

        /// <summary>Un partido guardado en plena revisión (o con el gol por revisar) sigue desde ahí: la decisión no se pierde.</summary>
        private void ReadReview(BinaryReader r)
        {
            Reviews = r.ReadInt32();
            if (!r.ReadBoolean())
            {
                return;
            }

            bool pending = r.ReadBoolean(), given = r.ReadBoolean();
            _review = new VarReview
            {
                Subject = (VarSubject)r.ReadByte(), Team = r.ReadInt32(), PlayerIndex = r.ReadInt32(), VictimIndex = r.ReadInt32(), Overturned = r.ReadBoolean(),
                Margin = r.ReadSingle(), Next = new Restart((RestartKind)r.ReadByte(), r.ReadInt32(), ReadVec(r), r.ReadBoolean(), r.ReadBoolean()), Card = (CardResult)r.ReadByte()
            };
            _goalEvent = r.ReadInt32();
            _goalScorer = r.ReadInt32();
            _goalAssist = r.ReadInt32();
            Phase = MatchPhase.Review;
            _reviewPending = false;
            _verdictGiven = given && !pending;
            _reviewTimer = 0f;
        }
    }
}

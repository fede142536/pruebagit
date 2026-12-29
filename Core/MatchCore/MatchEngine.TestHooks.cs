using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.MatchCore
{
    // Ganchos solo para pruebas (internal, visibles únicamente para el ensamblado de pruebas): permiten armar
    // escenarios concretos sin esperar a que ocurran durante un partido.
    public sealed partial class MatchEngine
    {
        internal void TestBeginOpenPlay()
        {
            Phase = MatchPhase.Playing;
            Owner = null;
            _passActive = false;
            _shotLive = false;
            ForgetSave();
            _planTimer = 0f;
        }

        /// <summary>El último que le pegó.</summary>
        internal MatchPlayer LastKicker => _lastKicker;

        internal void TestLoseTime(MatchEventType type) => CountLostTime(type);

        internal void TestRivalPush(int team, float seconds) => _push[team] = seconds;

        internal Vec2 TestPassPoint(Vec2 origin, MatchPlayer receiver) => PassTargetPoint(origin, receiver);

        /// <summary>Punto al que va un marcador sin tarea urgente que marca a <paramref name="mark"/> mientras el rival tiene el balón.</summary>
        internal Vec2 TestMarkerTarget(MatchPlayer defender, MatchPlayer mark)
        {
            defender.MarkTarget = mark;
            defender.Anchor = defender.Pos;
            Teams[defender.Team].Presser = null;
            Teams[defender.Team].Presser2 = null;
            Teams[defender.Team].SecondPresser = null;
            Teams[defender.Team].Cover = null;
            DecideOffBall(defender, Teams[defender.Team]);
            return defender.Target;
        }

        internal void TestPlace(MatchPlayer p, Vec2 position)
        {
            p.Pos = position;
            p.Target = position;
            p.Halt();
        }

        internal void TestGiveBall(MatchPlayer p)
        {
            Owner = p;
            LastToucher = p;
            Ball.Pos = new Vec3(p.Pos.X, p.Pos.Y, 0f);
            Ball.Vel = Vec3.Zero;
            _prevBallPos = Ball.Pos;
            p.ActionTimer = 0f;
        }

        internal void TestPlaceBall(Vec3 position, Vec3 velocity, MatchPlayer lastToucher)
        {
            Owner = null;
            Ball.Pos = position;
            Ball.Vel = velocity;
            Ball.Spin = 0f;
            _prevBallPos = position;
            LastToucher = lastToucher;
            _striker = null;
        }

        /// <summary>Marca el balón que vuela como un pase de <paramref name="passer"/> a <paramref name="target"/> (como el que dejaría un golpeo real).</summary>
        internal void TestMarkPass(MatchPlayer passer, MatchPlayer target)
        {
            _passActive = true;
            _passTeam = passer.Team;
            _passTarget = target;
            _receiveBy = -1;
        }

        /// <summary>Marca (o desmarca) a un jugador en fuera de juego para el envío que vuela.</summary>
        internal void TestFlagOffside(MatchPlayer p)
        {
            _offsideActive = true;
            _offsideTeam = p.Team;
            _offsideKicker = null;
            _offsideFlag[p.Index] = true;
        }

        /// <summary>Un jugador toca la pelota (a propósito o no; se queda con ella o no). Verdadero si el árbitro para la jugada.</summary>
        internal bool TestTouch(MatchPlayer p, bool deliberate, bool clean) => OnTouch(p, deliberate, clean);

        /// <summary>Un envío desde un saque sin offside (córner, lateral o saque de arco) o desde uno que sí lo tiene.</summary>
        internal void TestRestartPass(MatchPlayer p, RestartKind kind)
        {
            _restart = new Restart(kind, p.Team, p.Pos);
            _offsideExempt = ExemptFromOffside;
            TestKickPass(p, Vec3.Zero);
            _offsideExempt = false;
        }

        /// <summary>La pelota entra en el arco que ataca ese equipo.</summary>
        internal void TestGoal(int team)
        {
            BallInNet = true;
            ScoreGoal(Teams[team].AttackDirection, new Vec2(Teams[team].AttackDirection * Pitch.HalfLength, 0f));
        }

        internal bool TestPassInFlight => _passActive;

        internal MatchPlayer TestPassTarget => _passTarget;

        internal float TestNearestOpponentDistance(Vec2 pos, int team) => NearestOpponentDistance(pos, team);

        internal void TestKickoff(int team) => PlaceForKickoff(team);

        /// <summary>Espacio que buscaría este jugador (su puesto si le toca quedarse).</summary>
        internal Vec2 TestFindSpace(MatchPlayer p) => SpaceZone(p, Teams[p.Team]) is SpaceRunConfig zone ? FindSpace(p, Teams[p.Team], zone) : p.Anchor;
        internal Vec2 TestRunIntoSpace(MatchPlayer p) => RunIntoSpace(p, Teams[p.Team].AttackDirection);

        /// <summary>El jugador golpea el balón con la velocidad dada, como un tiro o un despeje.</summary>
        internal void TestKick(MatchPlayer p, Vec3 velocity, bool shot)
        {
            Ball.Pos = new Vec3(p.Pos.X, p.Pos.Y, 0.11f);
            _prevBallPos = Ball.Pos;
            Ball.Vel = velocity;
            Ball.Spin = 0f;
            AfterKick(p, shot ? KickKind.Shot : KickKind.Clearance, null);
        }

        /// <summary>El jugador toca un pase con el pie hacia donde indica la velocidad.</summary>
        internal void TestKickPass(MatchPlayer p, Vec3 velocity)
        {
            Ball.Pos = new Vec3(p.Pos.X, p.Pos.Y, 0.11f);
            _prevBallPos = Ball.Pos;
            Ball.Vel = velocity;
            Ball.Spin = 0f;
            AfterKick(p, KickKind.Pass, null);
        }

        /// <summary>Centro de un jugador que ya está en el aire en la posición dada.</summary>
        internal void TestCross(MatchPlayer p, Vec3 ball, Vec3 velocity)
        {
            AfterKick(p, KickKind.Cross, null);
            Ball.Pos = ball;
            _prevBallPos = ball;
            Ball.Vel = velocity;
            Ball.Spin = 0f;
        }

        internal bool TestParryOverTheBar(MatchPlayer keeper)
        {
            if (!TryParryOverTheBar(Teams[keeper.Team].DefendedEnd, out Vec3 velocity))
            {
                return false;
            }

            Ball.Vel = velocity;
            Ball.Spin = 0f;
            OnTouch(keeper, false);
            keeper.KickTimer = 1f;
            return true;
        }

        internal bool TestParryAroundThePost(MatchPlayer keeper, float speed)
        {
            if (!TryParryAroundThePost(Teams[keeper.Team].DefendedEnd, speed, out Vec3 velocity))
            {
                return false;
            }

            Ball.Vel = velocity;
            OnTouch(keeper, false);
            keeper.KickTimer = 1f;
            return true;
        }

        internal void TestAdaptWing(int team) => AdaptWing(team);

        internal Vec2 TestAnchor(MatchPlayer p, bool attacking) => ComputeAnchor(p, attacking ? PlayState.Attacking : PlayState.Defending);

        internal float TestFatigueError(MatchPlayer p) => FatigueError(p);

        internal void TestStartSetPiece(RestartKind kind, int team, Vec2 at, bool indirect = false) => StartSetPiece(new Restart(kind, team, at, indirect));

        internal void TestThrowLimits(MatchPlayer p, Vec2 at, out float distance, out float speed) => ThrowInLimits(p, at, out distance, out speed);

        internal CornerRoutine TestPickCorner(int team)
        {
            PickCornerRoutine(new Restart(RestartKind.Corner, team, Vec2.Zero));
            return _cornerRoutine;
        }

        internal Vec2 TestKeeperAnchor(MatchPlayer keeper) => KeeperAnchor(keeper, Teams[keeper.Team]);

        internal bool TestOneOnOne(int team) => OneOnOne(Teams[team]);

        internal static float TestPassingSkill(MatchPlayer p) => PassingSkill(p);

        internal void TestEndHalf() => EndHalf();

        internal void TestInjure(MatchPlayer p) => Injure(p);

        internal float TestTalkError(MatchPlayer p) => TalkError(p);

        internal float TestFatigueReaction(MatchPlayer p) => FatigueReaction(p);

        internal float TestWeakFootFactor(MatchPlayer p, float kickAngle) => WeakFootFactor(p, kickAngle);

        internal bool TestHasEvent(MatchEventType type) => Events.CountOf(type) > 0;

        internal void TestCommitFoul(MatchPlayer fouler, MatchPlayer victim, FoulKind kind = FoulKind.Standing) => CommitFoul(fouler, victim, kind);

        internal float TestInterceptTime(MatchPlayer p, out Vec2 point) => InterceptTime(p, out point);

        internal void TestStealBall(MatchPlayer p) => TestGiveBall(p);

        /// <summary>El jugador recibe la pelota como en un partido (con el tiempo que tarda en dominarla).</summary>
        internal void TestReceive(MatchPlayer p) => GainPossession(p);

        /// <summary>La persona ya le entró y le erró estas veces al que lleva la pelota.</summary>
        internal void TestPester(MatchPlayer owner, int misses)
        {
            _pestered = owner;
            _pesteringTeam = 1 - owner.Team;
            _pesterTries = misses;
        }

        internal void TestForceFinished() => Phase = MatchPhase.Finished;

        internal float TestCrowdError(MatchPlayer p) => CrowdError(p);

        /// <summary>Pone el reloj en un minuto de una parte.</summary>
        internal void TestSetClock(int half, float minute)
        {
            Half = half;
            HalfElapsed = (minute - (half - 1) * HalfMinutes) / HalfMinutes * HalfLength;
        }

        internal int TestDecideAddedMinutes() => DecideAddedMinutes();

        internal float TestTimeWasteFactor(int team) => TimeWasteFactor(Teams[team]);

        internal float TestRightSide(int team, Vec2 point) => RightSide(Teams[team], point);

        internal float TestTempoScale(int team) => TempoScale(Teams[team]);

        internal float TestEffectiveDirectness(int team) => EffectiveDirectness(Teams[team]);

        internal float TestDefensiveLineDepth(int team)
        {
            PlanDefensiveLine(Teams[team]);
            return Teams[team].DefLineActive ? Teams[team].DefLineDepth : float.NaN;
        }
    }
}

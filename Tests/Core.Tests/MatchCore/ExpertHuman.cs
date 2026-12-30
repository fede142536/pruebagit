using System;
using Football.Core.Common;
using Football.Core.Domain;
using Football.Core.MatchCore;

namespace Football.Core.Tests.MatchCore
{
    /// <summary>
    /// Persona simulada con buena mano: levanta la cabeza y busca al compañero libre más adelantado (al pie o al espacio), conduce cuando tiene campo, tira la pared,
    /// centra desde el fondo y define al palo libre; sin la pelota cambia al mejor ubicado, presiona de a dos y barre de frente. Es la vara para el nivel más alto (D-360).
    /// </summary>
    internal sealed class ExpertHuman
    {
        private const int DecideEvery = 12;
        private const float ShootFrom = 20f, WideFrom = 14f, Pressed = 3.2f, SlideFrom = 2.6f;

        private readonly MatchEngine _e;
        private readonly SeededRandom _rng;
        private readonly int _team;
        private int _wait;
        private float _angle;

        /// <summary>Se llama después de cada paso (para medir).</summary>
        public Action AfterTick;

        /// <summary>Crea la persona.</summary>
        /// <param name="engine">Partido.</param>
        /// <param name="seed">Semilla de sus dudas.</param>
        /// <param name="team">Equipo que maneja.</param>
        public ExpertHuman(MatchEngine engine, ulong seed, int team = 0)
        {
            _e = engine;
            _rng = new SeededRandom(seed);
            _team = team;
        }

        /// <summary>Juega el partido entero.</summary>
        public void Play()
        {
            for (int guard = 0; !_e.IsFinished && guard < 60 * 60 * 15; guard++)
            {
                if (_e.AwaitingSecondHalf)
                {
                    _e.StartSecondHalf();
                }

                _e.SetInput(_team, Decide());
                _e.Tick();
                AfterTick?.Invoke();
            }
        }

        private MatchInput Decide()
        {
            var input = new MatchInput();
            MatchPlayer me = _e.Teams[_team].Controlled;
            float dir = _e.Teams[_team].AttackDirection;
            if (_e.Phase == MatchPhase.SetPiece)
            {
                if (_e.AwaitingHumanRestart && ++_wait > 40)
                {
                    _wait = 0;
                    input.Move = new Vec2(dir * 0.6f, _rng.NextFloat() * 2f - 1f);
                    input.Pass = true;
                    input.PassPower = 0.4f;
                }

                return input;
            }

            if (_e.Phase != MatchPhase.Playing || me == null)
            {
                return input;
            }

            if (_e.Owner == me)
            {
                Attack(me, dir, ref input);
            }
            else if (_e.Owner == null || _e.Owner.Team != _team)
            {
                Defend(me, ref input);
            }
            else
            {
                input.Move = new Vec2(dir, 0f);
            }

            return input;
        }

        private void Defend(MatchPlayer me, ref MatchInput input)
        {
            Vec2 ball = _e.Ball.Pos.Horizontal;
            DefenceState state = _e.DefenceOf(_team);
            input.Press = input.SecondPress = true;
            input.Move = (ball - me.Pos).Normalized;
            input.Sprint = Vec2.Distance(ball, me.Pos) > 2f;
            input.Switch = state.BetterSwitch && _rng.NextFloat() < 0.1f;
            bool ownBox = _e.Pitch.InPenaltyArea(_e.Teams[_team].DefendedEnd, ball);
            input.Slide = state.CanSlide && !ownBox && _e.Owner != null && Vec2.Distance(_e.Owner.Pos, me.Pos) < SlideFrom && _rng.NextFloat() < 0.03f;
        }

        private void Attack(MatchPlayer me, float dir, ref MatchInput input)
        {
            var goal = new Vec2(dir * _e.Pitch.HalfLength, 0f);
            Vec2 ball = _e.Ball.Pos.Horizontal;
            float toGoal = Vec2.Distance(ball, goal);
            bool think = _e.TickCount % DecideEvery == 0;
            if (think)
            {
                Steer(me, goal);
            }

            input.Move = Vec2.FromAngle(_angle);
            input.Sprint = true;
            if (toGoal < ShootFrom && MathF.Abs(ball.Y) < WideFrom && think && Shoot(ball, goal, dir, toGoal, ref input))
            {
                return;
            }

            float room = Nearest(me.Pos, false);
            if (think && (room < Pressed || _rng.NextFloat() < 0.35f) && Pass(me, ball, goal, dir, room < Pressed, ref input))
            {
                return;
            }

            if (think && MathF.Abs(ball.Y) > WideFrom && dir * ball.X > _e.Pitch.HalfLength - 18f)
            {
                input.Cross = true;
                return;
            }

            input.Skill = room < 2.2f && _rng.NextFloat() < 0.05f;
        }

        private bool Shoot(Vec2 ball, Vec2 goal, float dir, float toGoal, ref MatchInput input)
        {
            MatchPlayer keeper = _e.Teams[1 - _team].Players[0];
            float half = _e.Pitch.GoalHalfWidth;
            float shadow = dir * keeper.Pos.X > dir * ball.X + 0.3f ? ball.Y + (keeper.Pos.Y - ball.Y) * (goal.X - ball.X) / (keeper.Pos.X - ball.X) : 99f;
            float side = MathF.Abs(shadow) > half + 1.2f ? 0f : half - shadow > shadow + half ? 1f : -1f;
            var target = new Vec2(goal.X, side * half * 0.82f);
            if (toGoal > 9f && Blocked(ball, target, 0.9f))
            {
                return false;
            }

            input.Move = (target - ball).Normalized;
            input.Shoot = true;
            input.ShootPower = toGoal < 12f ? 0.5f : 0.62f;
            input.Finesse = toGoal > 10f && toGoal < 18f;
            return true;
        }

        private bool Pass(MatchPlayer me, Vec2 ball, Vec2 goal, float dir, bool pressed, ref MatchInput input)
        {
            float best = pressed ? 0.1f : 1.6f; // con campo por delante solo la suelta si mejora claramente
            bool found = false;
            foreach (MatchPlayer mate in _e.Teams[_team].Players)
            {
                if (mate == me || mate.SentOff || mate.IsKeeper)
                {
                    continue;
                }

                float away = Vec2.Distance(mate.Pos, ball), gain = Vec2.Distance(ball, goal) - Vec2.Distance(mate.Pos, goal);
                if (away < 6f || away > 38f || Offside(mate, ball, dir))
                {
                    continue;
                }

                float free = MathF.Min(Nearest(mate.Pos, true), 8f);
                bool lane = !Blocked(ball, mate.Pos, 1.6f);
                float score = gain * 0.09f + free * 0.28f + (lane ? 0f : -2.2f) - away * 0.02f;
                var ahead = new Vec2(mate.Pos.X + dir * 9f, mate.Pos.Y);
                bool space = gain > 4f && Vec2.Dot(mate.Velocity, new Vec2(dir, 0f)) > 2f && Nearest(ahead, true) > 5f && !Blocked(ball, ahead, 1.4f);
                score += space ? 1.2f : 0f;
                if (score > best)
                {
                    best = score;
                    found = true;
                    input.Move = ((space ? ahead : mate.Pos) - ball).Normalized;
                    input.Pass = !space;
                    input.Through = space;
                }
            }

            return found;
        }

        private bool Offside(MatchPlayer mate, Vec2 ball, float dir)
        {
            float last = float.MinValue, second = float.MinValue;
            foreach (MatchPlayer r in _e.Teams[1 - _team].Players)
            {
                float x = dir * r.Pos.X;
                if (r.SentOff)
                {
                    continue;
                }

                if (x > last)
                {
                    second = last;
                    last = x;
                }
                else
                {
                    second = MathF.Max(second, x);
                }
            }

            return dir * mate.Pos.X > MathF.Max(MathF.Max(second, dir * ball.X), 0f) + 0.2f;
        }

        private bool Blocked(Vec2 from, Vec2 to, float width)
        {
            foreach (MatchPlayer r in _e.Teams[1 - _team].Players)
            {
                if (!r.IsKeeper && !r.SentOff && MathUtil.DistancePointSegment(r.Pos, from, to, out float along) < width && along > 0.05f)
                {
                    return true;
                }
            }

            return false;
        }

        private float Nearest(Vec2 at, bool keeperToo)
        {
            float best = 99f;
            foreach (MatchPlayer r in _e.Teams[1 - _team].Players)
            {
                if (!r.SentOff && (keeperToo || !r.IsKeeper))
                {
                    best = MathF.Min(best, Vec2.Distance(r.Pos, at));
                }
            }

            return best;
        }

        private void Steer(MatchPlayer me, Vec2 goal)
        {
            float best = float.MinValue;
            for (int k = 0; k < 24; k++)
            {
                Vec2 d = Vec2.FromAngle(k * MathF.PI / 12f), at = me.Pos + d * 5f;
                float score = (Vec2.Distance(me.Pos, goal) - Vec2.Distance(at, goal)) * 0.35f - MathF.Abs(MathUtil.AngleDiff(d.Angle, me.Heading)) * 0.25f;
                score -= MathF.Abs(at.Y) > _e.Pitch.HalfWidth - 1.5f || MathF.Abs(at.X) > _e.Pitch.HalfLength - 1.5f ? 6f : 0f;
                foreach (MatchPlayer r in _e.Teams[1 - _team].Players)
                {
                    float gap = Vec2.Distance(r.Pos + r.Velocity * 0.3f, at);
                    score -= r.SentOff || gap > 3.4f ? 0f : (3.4f - gap) * 1.1f;
                }

                if (score > best)
                {
                    best = score;
                    _angle = d.Angle;
                }
            }
        }
    }
}

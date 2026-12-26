using System;
using Football.Core.Common;
using Football.Core.Domain;
using Football.Core.MatchCore;

namespace Football.Core.Tests.MatchCore
{
    /// <summary>
    /// Persona simulada que juega sola: con la pelota encara hacia donde ve hueco, usa el regate cuando la enfrentan y define al palo libre; sin ella,
    /// presiona y entra. No pasa casi nunca. Sirve para medir si gambetear a todos alcanza para ganar.
    /// </summary>
    internal sealed class SoloRunner
    {
        private const int Directions = 24, DecideEvery = 9;
        private const float FarFromGoal = 32f, ShootFrom = 17f, Seeing = 0.2f;

        private readonly MatchEngine _e;
        private readonly SeededRandom _rng;
        private float _angle;
        private MatchPlayer _runner;
        private bool _counted;
        private int _wait;

        /// <summary>Jugadas que empezó lejos del arco y cuántas de ellas metieron la pelota en el área en los pies del mismo jugador.</summary>
        public int Runs, ReachedBox;

        public SoloRunner(MatchEngine engine, ulong seed)
        {
            _e = engine;
            _rng = new SeededRandom(seed);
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

                _e.SetInput(0, Decide());
                _e.Tick();
                CountRun();
            }
        }

        private MatchInput Decide()
        {
            var input = new MatchInput();
            MatchPlayer me = _e.Teams[0].Controlled;
            float dir = _e.Teams[0].AttackDirection;
            if (_e.Phase == MatchPhase.SetPiece)
            {
                if (_e.AwaitingHumanRestart && ++_wait > 40)
                {
                    _wait = 0;
                    input.Move = new Vec2(dir * 0.6f, _rng.NextFloat() * 2f - 1f);
                    input.Pass = true;
                    input.PassPower = 0.4f;
                }
            }
            else if (_e.Phase == MatchPhase.Playing && me != null)
            {
                if (_e.Owner == me)
                {
                    Dribble(me, dir, ref input);
                }
                else if (_e.Owner == null || _e.Owner.Team == 1)
                {
                    Vec2 ball = _e.Ball.Pos.Horizontal;
                    float away = Vec2.Distance(ball, me.Pos);
                    input.Press = input.SecondPress = true;
                    input.Move = (ball - me.Pos).Normalized;
                    input.Sprint = away > 3f;
                    input.Tackle = _e.Owner != null && away < 2.5f && _rng.NextFloat() < 0.1f;
                    input.Switch = away > 14f && _rng.NextFloat() < 0.03f;
                }
                else
                {
                    input.Move = new Vec2(dir, 0f);
                }
            }

            return input;
        }

        private void Dribble(MatchPlayer me, float dir, ref MatchInput input)
        {
            var goal = new Vec2(dir * _e.Pitch.HalfLength, 0f);
            MatchPlayer[] rivals = _e.Teams[1].Players;
            if (_e.TickCount % DecideEvery == 0)
            {
                Steer(me, goal, rivals);
            }

            input.Move = Vec2.FromAngle(_angle);
            input.Sprint = true;
            foreach (MatchPlayer r in rivals)
            {
                Vec2 to = r.Pos - me.Pos;
                input.Skill |= !r.SentOff && to.Length < 2.4f && Vec2.Dot(to.Normalized, Vec2.FromAngle(me.Heading)) > 0.3f && _rng.NextFloat() < 0.06f;
            }

            if (Vec2.Distance(me.Pos, goal) >= ShootFrom || MathF.Abs(me.Pos.Y) >= 15f)
            {
                return;
            }

            // La sombra del arquero sobre la línea: patea al lado que deja más libre.
            Vec2 ball = _e.Ball.Pos.Horizontal;
            MatchPlayer keeper = rivals[0];
            float half = _e.Pitch.GoalHalfWidth;
            float shadow = dir * keeper.Pos.X > dir * ball.X + 0.3f ? ball.Y + (keeper.Pos.Y - ball.Y) * (goal.X - ball.X) / (keeper.Pos.X - ball.X) : 99f;
            bool open = MathF.Max(half - shadow, shadow + half) > half + 0.6f || Vec2.Distance(me.Pos, goal) < 11f && Vec2.Distance(keeper.Pos, ball) > 3.5f;
            if (open && _rng.NextFloat() < 0.12f)
            {
                float aim = MathF.Abs(shadow) > half + 1.2f ? 0f : (half - shadow > shadow + half ? 1f : -1f) * half * 0.8f;
                input.Move = (new Vec2(goal.X, aim) - ball).Normalized;
                input.Shoot = true;
                input.ShootPower = 0.55f;
                input.Skill = false;
            }
        }

        // Elige hacia dónde llevarla mirando dónde van a estar los rivales dentro de un rato.
        private void Steer(MatchPlayer me, Vec2 goal, MatchPlayer[] rivals)
        {
            float best = float.MinValue;
            for (int k = 0; k < Directions; k++)
            {
                Vec2 d = Vec2.FromAngle(k * 2f * MathF.PI / Directions);
                float score = Look(me, goal, rivals, d, 0.35f, 1.6f) + Look(me, goal, rivals, d, 0.8f, 0.9f) - MathF.Abs(MathUtil.AngleDiff(d.Angle, me.Heading)) * 0.25f;
                if (score > best)
                {
                    best = score;
                    _angle = d.Angle;
                }
            }
        }

        private float Look(MatchPlayer me, Vec2 goal, MatchPlayer[] rivals, Vec2 d, float seconds, float fear)
        {
            Vec2 at = me.Pos + d * (7.5f * seconds);
            float score = (Vec2.Distance(me.Pos, goal) - Vec2.Distance(at, goal)) * 0.3f;
            if (MathF.Abs(at.Y) > _e.Pitch.HalfWidth - 1.5f || MathF.Abs(at.X) > _e.Pitch.HalfLength - 1.5f)
            {
                score -= 6f;
            }

            foreach (MatchPlayer r in rivals)
            {
                float room = r.IsKeeper ? 3.2f : 2.6f;
                float gap = Vec2.Distance(r.Pos + r.Velocity * MathF.Max(0f, seconds - Seeing), at);
                if (!r.SentOff && gap < room)
                {
                    score -= (room - gap) * fear;
                }
            }

            return score;
        }

        private void CountRun()
        {
            MatchPlayer owner = _e.Owner;
            if (owner == null || owner.Team != 0 || owner.IsKeeper || _e.Phase != MatchPhase.Playing)
            {
                _runner = owner == null ? _runner : null;
                return;
            }

            float dir = _e.Teams[0].AttackDirection;
            if (owner != _runner)
            {
                _runner = owner;
                _counted = Vec2.Distance(owner.Pos, new Vec2(dir * _e.Pitch.HalfLength, 0f)) <= FarFromGoal; // las que empiezan cerca no cuentan
                Runs += _counted ? 0 : 1;
            }
            else if (!_counted && _e.Pitch.InPenaltyArea(dir, owner.Pos))
            {
                _counted = true;
                ReachedBox++;
            }
        }
    }
}

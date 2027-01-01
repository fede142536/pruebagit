using System;
using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.MatchCore
{
    public sealed partial class MatchEngine
    {
        private const float WallAirTime = 0.48f, WallStandingHeight = 1.78f, WallBodyRadius = 0.36f;
        private double _wallJumpPeak = -1;

        private void TimeWallJump(int attacking)
        {
            Vec2 goal = Pitch.GoalCenter(Teams[attacking].AttackDirection);
            Vec2 direction = (goal - _restart.Position).Normalized;
            float plane = (_restart.Position + direction * Config.Rules.SetPieceDistance).X;
            if (BallPhysics.CrossesPlane(Ball, Config.Ball, plane, _dt, out _, out float arrival))
                _wallJumpPeak = TickCount + MathF.Max(WallAirTime * 0.5f, arrival) / _dt;
        }

        internal float WallLift(MatchPlayer player, float tickOffset = 0f)
        {
            if (_wallJumpPeak < 0 || player.SentOff || Array.IndexOf(_wall, player, 0, _wallSize) < 0) return 0f;
            float phase = (float)((TickCount + tickOffset - _wallJumpPeak) * _dt) / (WallAirTime * 0.5f);
            return MathF.Max(0f, 1f - phase * phase) * MathUtil.Lerp(0.25f, 0.48f, player.Skill(AttributeId.Jumping));
        }

        private bool TryWallBlock()
        {
            if (!_shotLive || !_shotOverWall || _wallJumpPeak < 0 ||
                (TickCount - _wallJumpPeak) * _dt > WallAirTime * 0.5f) return false;

            Vec2 from = _prevBallPos.Horizontal, to = Ball.Pos.Horizontal;
            MatchPlayer blocker = null;
            float contact = float.PositiveInfinity, height = 0f;
            for (int i = 0; i < _wallSize; i++)
            {
                MatchPlayer player = _wall[i];
                if (player.SentOff) continue;
                float distance = MathUtil.DistancePointSegment(player.Pos, from, to, out float fraction);
                if (distance > WallBodyRadius + Config.Ball.Radius || fraction >= contact) continue;

                float lift = WallLift(player, fraction);
                float z = MathUtil.Lerp(_prevBallPos.Z, Ball.Pos.Z, fraction);
                if (z + Config.Ball.Radius < lift || z - Config.Ball.Radius > WallStandingHeight + lift) continue;

                blocker = player;
                contact = fraction;
                height = z;
            }

            if (blocker == null) return false;
            Ball.Pos.Z = height;
            Deflect(blocker, from + (to - from) * contact);
            Ball.AngularVelocity *= 0.35f;
            Ball.Flutter = 0f;
            return true;
        }

        private void ClearFreeKickDistance()
        {
            if (!FullSided || _restart.Kind != RestartKind.FreeKick) return;
            Vec2 ball = _restart.Position;
            float minimum = Config.Rules.SetPieceDistance;
            TeamState defenders = Teams[1 - _restart.Team];
            foreach (MatchPlayer p in defenders.Players)
            {
                if (p.SentOff || Vec2.Distance(p.Pos, ball) >= minimum) continue;
                if (p.Pos.X * defenders.DefendedEnd >= Pitch.HalfLength - 0.05f && MathF.Abs(p.Pos.Y) < Pitch.GoalHalfWidth) continue;
                if (p.IsKeeper && Pitch.InPenaltyArea(defenders.DefendedEnd, ball))
                {
                    float betweenPosts = MathUtil.Clamp(p.Pos.Y, -Pitch.GoalHalfWidth + 0.1f, Pitch.GoalHalfWidth - 0.1f);
                    p.Pos = new Vec2(defenders.DefendedEnd * Pitch.HalfLength, betweenPosts);
                    continue;
                }

                Vec2 away = (p.Pos - ball).Normalized;
                Vec2 target = Pitch.Clamp(ball + away * (minimum + 0.05f), 0f);
                if (Vec2.Distance(target, ball) < minimum)
                    target = Pitch.Clamp(ball + new Vec2((ball.X > 0f ? -1f : 1f) * (minimum + 0.05f), 0f), 0f);
                p.Pos = target;
            }
        }
    }
}

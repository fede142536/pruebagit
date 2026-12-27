using System;
using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.MatchCore
{
    // Variedad de remates en cancha de once: meterse hasta el fondo antes de patear, media distancia, centro atrás, rebotes y voleas (D-211).
    public sealed partial class MatchEngine
    {
        private bool _volleyRolled;       // ya se decidió si este envío se remata de volea
        private float _reboundTimer;      // segundos que le quedan a un rebote para que los delanteros vayan a buscarlo

        /// <summary>Partido en cancha grande: el potrero (3 contra 3) y el entrenamiento conservan sus remates de siempre.</summary>
        private bool FullSided => PlayersPerTeam >= Config.Finishing.MinPlayers && !_practiceOn;

        /// <summary>
        /// Con espacio por delante, la IA se mete más antes de patear en lugar de rematar apenas entra en zona. Con un rival encima, o ya cerca, patea.
        /// </summary>
        private bool ShouldDriveOn(MatchPlayer p, Vec2 pos, Vec2 goal, float goalDistance, float opponentDistance)
        {
            FinishingConfig f = Config.Finishing;
            if (!FullSided || goalDistance <= f.CloseRange || goalDistance > Config.Ai.ShootZoneDistance || opponentDistance < Config.Ai.ShotPressureDistance
                || (_boxOwner == p && _boxTime >= Config.Ai.MaxBoxSeconds))
            {
                return false;
            }

            Vec2 ahead = pos + (goal - pos).Normalized * f.DriveSpace;
            return FieldPlayerClearance(pos, ahead, p.Team) > f.DriveLane && _rng.NextFloat() < f.DriveChance;
        }

        /// <summary>Remate de media distancia: con línea limpia y sin nadie encima, los que mejor patean se animan (más con lluvia).</summary>
        private bool TriesLongShot(MatchPlayer p, Vec2 pos, Vec2 goal, float goalDistance, float opponentDistance)
        {
            FinishingConfig f = Config.Finishing;
            if (!FullSided || goalDistance < f.LongShotFrom || goalDistance > f.LongShotTo || opponentDistance < Config.Ai.ShotPressureDistance
                || MathF.Abs(pos.Y) > f.LongShotHalfWidth || FieldPlayerClearance(pos, goal, p.Team) < Config.Ai.ShotLaneClearance)
            {
                return false;
            }

            float shooting = p.Skill(AttributeId.Shooting);
            return _rng.NextFloat() < f.LongShotChance * shooting * shooting * (0.5f + Teams[p.Team].Style.Risk);
        }

        /// <summary>El que llegó al fondo por afuera busca el centro atrás: vale más el pase a un compañero libre frente al arco.</summary>
        private void AddCutbackBonus(MatchPlayer p, Vec2 pos)
        {
            TeamState team = Teams[p.Team];
            if (!FullSided || !InCutbackZone(team, pos))
            {
                return;
            }

            FinishingConfig f = Config.Finishing;
            Vec2 goal = Pitch.GoalCenter(team.AttackDirection);
            for (int i = 0; i < _optionCount; i++)
            {
                if (_options[i].Kind != OptionKind.Pass)
                {
                    continue;
                }

                Vec2 to = _options[i].Point;
                if (Vec2.Distance(to, goal) <= f.CutbackTargetRange && MathF.Abs(to.Y) <= Pitch.GoalHalfWidth + f.CutbackTargetMargin)
                {
                    _options[i].Utility += f.CutbackBonus * MathUtil.Clamp01(NearestOpponentDistance(to, p.Team) / f.CutbackFreeRange);
                }
            }
        }

        /// <summary>Zona del desborde: cerca de la línea de fondo rival y por afuera del arco.</summary>
        private bool InCutbackZone(TeamState team, Vec2 pos) =>
            Pitch.HalfLength - team.AttackDirection * pos.X <= Config.Finishing.CutbackDepth && MathF.Abs(pos.Y) > Pitch.GoalHalfWidth + Config.Finishing.CutbackSide;

        /// <summary>
        /// Llegada al área cuando un compañero desborda, y búsqueda del rebote tras un remate: los más adelantados se reparten el primer palo, el
        /// punto penal y el segundo palo. Devuelve si el jugador tiene orden.
        /// </summary>
        private bool AttackBox(MatchPlayer p, TeamState team, bool mineHasBall)
        {
            if (!FullSided || p == team.Chaser)
            {
                return false;
            }

            FinishingConfig f = Config.Finishing;
            float dir = team.AttackDirection;
            Vec2 ball = Ball.Pos.Horizontal;
            bool cutback = mineHasBall && Owner != p && Pitch.Progress(dir, ball.X) >= f.BoxRunProgress && MathF.Abs(ball.Y) > Pitch.GoalHalfWidth + f.CutbackSide;
            bool rebound = Owner == null && _reboundTimer > 0f && _lastKicker != null && _lastKicker.Team == team.Index;
            if (!cutback && !rebound)
            {
                return false;
            }

            Vec2 goal = Pitch.GoalCenter(dir);
            float mine = Vec2.Distance(p.Pos, goal);
            if (mine > f.BoxRunRange)
            {
                return false;
            }

            int rank = 0;
            for (int i = team.FirstOutfield; i < team.Players.Length; i++)
            {
                MatchPlayer mate = team.Players[i];
                if (mate != p && mate != Owner && mate != team.Chaser && !mate.SentOff && Vec2.Distance(mate.Pos, goal) < mine)
                {
                    rank++;
                }
            }

            if (rank >= (rebound ? f.ReboundRunners : f.BoxRunners))
            {
                return false;
            }

            float side = ball.Y >= 0f ? 1f : -1f;
            float depth = rank == 0 ? f.NearPostDepth : rank == 1 ? Config.Pitch.PenaltySpotDistance : f.FarPostDepth;
            float y = rank == 0 ? side * f.PostOffset : rank == 1 ? 0f : -side * f.PostOffset;
            float x = dir * (Pitch.HalfLength - depth);
            if (Config.Rules.Offside)
            {
                // Nunca por delante del balón ni de la línea: el centro atrás se define viniendo de frente.
                float limit = MathF.Max(dir * ball.X, dir * team.OffsideLine);
                x = dir * MathF.Min(dir * x, limit - f.OnsideMargin);
            }

            p.Target = Pitch.Clamp(new Vec2(x, y), Config.Tuning.TargetMargin);
            p.SpeedFactor = 1f;
            return true;
        }

        /// <summary>Al recibir frente al arco, la IA define de primera en vez de acomodarla.</summary>
        private bool FinishesFirstTime(MatchPlayer p) =>
            FullSided && !p.IsKeeper && !Teams[p.Team].IsHuman
            && Vec2.Distance(p.Pos, Pitch.GoalCenter(Teams[p.Team].AttackDirection)) <= Config.Finishing.FirstTimeRange
            && _rng.NextFloat() < Config.Finishing.FirstTimeChance;

        /// <summary>
        /// Volea: un balón que cae entre la rodilla y el pecho cerca del arco rival se remata en el aire. La IA lo intenta según su técnica; un jugador
        /// de la persona, solo si tiene pedido TIRO. Devuelve verdadero si alguien la jugó.
        /// </summary>
        private bool TryVolley()
        {
            FinishingConfig f = Config.Finishing;
            float height = Ball.Pos.Z;
            if (!FullSided || _shootout != null || Ball.Vel.Z >= 0f || height < f.VolleyMinHeight || height > f.VolleyMaxHeight || LastToucher == null)
            {
                return false;
            }

            Vec2 at = Ball.Pos.Horizontal;
            MatchPlayer nearest = null;
            float best = f.VolleyReach;
            for (int i = 0; i < Players.Length; i++)
            {
                MatchPlayer p = Players[i];
                float distance = Vec2.Distance(p.Pos, at);
                if (distance < best && CanPlay(p))
                {
                    best = distance;
                    nearest = p;
                }
            }

            if (nearest == null || nearest.IsKeeper || (_shotLive && _lastKicker != null && _lastKicker.Team == nearest.Team))
            {
                return false; // nadie llega, gana un arquero, o es un remate propio que ya va al arco
            }

            TeamState team = Teams[nearest.Team];
            Vec2 goal = Pitch.GoalCenter(team.AttackDirection);
            if (Vec2.Distance(at, goal) > f.VolleyRange || MathF.Abs(at.Y) > f.VolleyHalfWidth)
            {
                return false;
            }

            if (team.IsHuman)
            {
                if (!WantsShot(team))
                {
                    return false;
                }
            }
            else
            {
                if (_volleyRolled)
                {
                    return false;
                }

                _volleyRolled = true;
                float technique = 0.5f * (nearest.Skill(AttributeId.Finishing) + nearest.Skill(AttributeId.FirstTouch));
                if (_rng.NextFloat() >= f.VolleyChance * (0.5f + technique))
                {
                    return false;
                }
            }

            return BeginStrike(nearest, false);
        }

        private void PlayVolley(MatchPlayer p)
        {
            TeamState team = Teams[p.Team];
            if (OnTouch(p, true))
            {
                return; // estaba en fuera de juego
            }

            CountPossessionChange(p);
            KickVolley(p, team, Pitch.GoalCenter(team.AttackDirection));
        }

        private void KickVolley(MatchPlayer p, TeamState team, Vec2 goal)
        {
            FinishingConfig f = Config.Finishing;
            Vec2 origin = Ball.Pos.Horizontal;
            float technique = 0.5f * (p.Skill(AttributeId.Finishing) + p.Skill(AttributeId.FirstTouch));
            float aimY = team.IsHuman ? HumanAimY(p, team, team.Input) : float.NaN;
            if (float.IsNaN(aimY))
            {
                aimY = (GoalGuardY(1 - p.Team) > 0f ? -1f : 1f) * (Pitch.GoalHalfWidth - Config.Ai.ShotCornerMargin);
            }

            Vec2 delta = new Vec2(goal.X, aimY) - origin;
            float distance = MathF.Max(delta.Length, 1f);
            float error = (1f - f.VolleyErrorSkill * technique) * (team.IsHuman ? team.Difficulty.PlayerErrorScale : team.Difficulty.ShotErrorScale)
                          * FatigueError(p) * CrowdError(p);
            float angle = delta.Angle + _rng.NextGaussian(0f, f.VolleyAngleErrorDeg * MathUtil.Deg2Rad * error);
            float speed = MathUtil.Lerp(f.VolleySpeedMin, f.VolleySpeedMax, p.Skill(AttributeId.Shooting));
            float flight = distance / speed;
            bool charged = team.IsHuman && team.Input.Shoot && team.Input.ShootPower > 0f; // soltó el botón: la altura es la que cargó
            float height = charged ? HumanShotHeight(team.Input.ShootPower) : MathUtil.Lerp(Config.Tuning.ShotMinHeight, Config.Tuning.ShotMaxHeight, _rng.NextFloat());
            float vertical = (height - Ball.Pos.Z) / flight + 0.5f * Config.Ball.Gravity * flight
                             + _rng.NextGaussian(0f, f.VolleyVerticalError * error * (charged ? Config.Tuning.HumanShotLoftError : 1f));
            Vec2 flat = Vec2.FromAngle(angle) * speed;
            Ball.Vel = new Vec3(flat.X, flat.Y, vertical);
            Ball.Spin = 0f;
            p.Heading = angle;
            AfterKick(p, KickKind.Shot, null);
            if (_shotCount > 0)
            {
                _shots[_shotCount - 1].Volley = true;
            }

            if (team.IsHuman)
            {
                team.HoldSpent = !team.Input.Shoot && team.Input.ShootHeld;
                ConsumeKick(team);
            }
        }
    }
}

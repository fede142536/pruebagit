using System;
using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.MatchCore
{
    public sealed partial class MatchEngine
    {
        private enum OptionKind { Shoot, Pass, Cross, Dribble, Hold }

        private enum KickKind { Pass, Shot, Cross, Clearance }

        private struct Option
        {
            public OptionKind Kind;
            public MatchPlayer Target;
            public bool Cautious;
            public Vec2 Point;
            public float Utility;
        }

        private const int MaxOptions = 32;

        private readonly Option[] _options = new Option[MaxOptions];
        private int _optionCount;
        private bool _offsideExempt;
        private MatchPlayer _holder;
        private float _holdTime;

        private float NearestOpponentDistance(Vec2 pos, int team)
        {
            MatchPlayer nearest = NearestOpponent(pos, team);
            return nearest != null ? Vec2.Distance(nearest.Pos, pos) : float.MaxValue;
        }

        /// <summary>Rival en cancha más cercano a un punto (nulo si no queda ninguno).</summary>
        private MatchPlayer NearestOpponent(Vec2 pos, int team)
        {
            MatchPlayer nearest = null;
            TeamState opponents = Teams[1 - team];
            float best = float.MaxValue;
            for (int i = 0; i < opponents.Players.Length; i++)
            {
                MatchPlayer o = opponents.Players[i];
                if (o.SentOff)
                {
                    continue;
                }

                float d = Vec2.Distance(o.Pos, pos);
                if (d < best)
                {
                    best = d;
                    nearest = o;
                }
            }

            return nearest;
        }

        /// <summary>
        /// Margen de tiempo del balón sobre el rival que antes llegaría a cortar el pase: negativo si el balón pasa antes
        /// (pase seguro), positivo si un rival llega antes (pase cortado). Si nadie puede acercarse, devuelve un valor muy negativo.
        /// </summary>
        private float PassLaneSlack(Vec2 origin, Vec2 point, float distance, int team)
        {
            AiConfig ai = Config.Ai;
            float averageBallSpeed = 0.5f * (Ballistics.GroundSpeedForDistance(distance, ai.PassArrivalSpeed, Config.Ball) + ai.PassArrivalSpeed);
            TeamState opponents = Teams[1 - team];
            float slack = Config.Tuning.NoLaneThreat;
            for (int i = 0; i < opponents.Players.Length; i++)
            {
                MatchPlayer o = opponents.Players[i];
                if (o.SentOff)
                {
                    continue;
                }

                float d = MathUtil.DistancePointSegment(o.Pos, origin, point, out float t);
                if (t <= 0.02f || t >= 0.98f)
                {
                    continue;
                }

                float ballTime = t * distance / averageBallSpeed;
                // Un rival plantado en el carril lo bloquea aunque el balón le llegue enseguida.
                float opponentTime = d <= ai.BlockReach
                    ? 0f
                    : ai.InterceptReaction + MathF.Max(0f, d - ai.InterceptReach) / (o.TopSpeed * ai.InterceptRunFactor);
                float margin = ballTime - opponentTime;
                if (margin > slack)
                {
                    slack = margin;
                }
            }

            return slack;
        }

        /// <summary>
        /// Punto al que apuntar un pase a un receptor que corre: donde va a estar cuando llegue el balón (tiempo de vuelo estimado, entre
        /// <see cref="AiConfig.PassLeadTime"/> y <see cref="AiConfig.PassLeadMax"/>), no a una anticipación fija: los pases largos ya no le llegan por detrás.
        /// </summary>
        /// <param name="origin">Donde está el balón.</param>
        /// <param name="receiver">Receptor.</param>
        private Vec2 PassTargetPoint(Vec2 origin, MatchPlayer receiver)
        {
            AiConfig ai = Config.Ai;
            float distance = Vec2.Distance(origin, receiver.Pos);
            float lead = MathUtil.Clamp(ai.PassLeadTime + ai.PassLeadPerMetre * (distance - ai.PassLeadFreeDistance), ai.PassLeadTime, ai.PassLeadMax);
            // No apuntar más allá de la línea ni sobrepasar al receptor de un pase corto.
            lead = MathF.Min(lead, distance / ai.PassArrivalSpeed);
            Vec2 target = receiver.Pos + receiver.Velocity * lead;
            return Pitch.Clamp(target, 0.3f);
        }

        /// <summary>Distancia mínima de los rivales al segmento entre dos puntos (los extremos no cuentan).</summary>
        private float LaneClearance(Vec2 a, Vec2 b, int team)
        {
            TeamState opponents = Teams[1 - team];
            float best = float.MaxValue;
            for (int i = 0; i < opponents.Players.Length; i++)
            {
                MatchPlayer o = opponents.Players[i];
                if (o.SentOff)
                {
                    continue;
                }

                float d = MathUtil.DistancePointSegment(o.Pos, a, b, out float t);
                if (t > 0.02f && t < 0.98f && d < best)
                {
                    best = d;
                }
            }

            return best;
        }

        /// <summary>Valor de tener el balón en un punto para el equipo que ataca en la dirección dada.</summary>
        private float Threat(float attackDirection, Vec2 pos)
        {
            AiConfig ai = Config.Ai;
            float progress = MathUtil.Clamp01(Pitch.Progress(attackDirection, pos.X));
            float lateral = MathF.Abs(pos.Y) / Pitch.HalfWidth;
            float central = 1f - ai.ThreatCentralityLoss * lateral * lateral;
            return ai.ThreatBase + ai.ThreatScale * MathF.Pow(progress, ai.ThreatExponent) * central;
        }

        private float ExpectedGoal(MatchPlayer p, Vec2 origin, float distance, float opponentDistance)
        {
            AiConfig ai = Config.Ai;
            float dir = Teams[p.Team].AttackDirection;
            float goalX = dir * Pitch.HalfLength;
            float dx = MathF.Max(0.5f, MathF.Abs(goalX - origin.X));
            float angle = MathF.Abs(MathF.Atan2(origin.Y + Pitch.GoalHalfWidth, dx) - MathF.Atan2(origin.Y - Pitch.GoalHalfWidth, dx));
            float angleFactor = MathUtil.Clamp01(angle / Config.Tuning.GoalAngleReference);
            float finishing = 0.5f * (p.Skill(AttributeId.Finishing) + p.Skill(AttributeId.Shooting));
            float block = 0.5f + 0.5f * MathUtil.Clamp01(LaneClearance(origin, Pitch.GoalCenter(dir), p.Team) / 3f);
            float pressure = 0.7f + 0.3f * MathUtil.Clamp01(opponentDistance / Config.Tuning.PressureRange);
            return ai.XgScale * MathF.Exp(-distance / ai.XgDecay) * angleFactor * (0.6f + 0.8f * finishing) * block * pressure;
        }

        private float PassSuccess(MatchPlayer passer, Vec2 from, Vec2 to, float laneSlack, float receiverOpponentDistance)
        {
            AiConfig ai = Config.Ai;
            float skill = PassingSkill(passer);
            float distance = Vec2.Distance(from, to);
            float baseChance = ai.PassBase + ai.PassSkillSpread * skill;
            float ratio = distance / ai.PassDistanceScale;
            float distanceFactor = 1f / (1f + ratio * ratio);
            float lane = Config.Tuning.PassLaneMin + (1f - Config.Tuning.PassLaneMin) * MathUtil.Clamp01(-laneSlack / ai.PassLaneSlackRange);
            float receiver = Config.Tuning.PassRecvPressureMin + (1f - Config.Tuning.PassRecvPressureMin) * MathUtil.Clamp01(receiverOpponentDistance / Config.Tuning.PassPressureRange);
            return baseChance * distanceFactor * lane * receiver;
        }

        private void AddPassOptions(MatchPlayer p, Vec2 origin, float maxDistance, float noiseSigma)
        {
            AiConfig ai = Config.Ai;
            TeamState team = Teams[p.Team];
            float dir = team.AttackDirection;
            float currentProgress = Pitch.Progress(dir, origin.X);
            float passerRival = NearestOpponentDistance(origin, p.Team);
            int firstPass = _optionCount;
            for (int i = 0; i < team.Players.Length && _optionCount < MaxOptions; i++)
            {
                MatchPlayer t = team.Players[i];
                if (t == p || t.SentOff)
                {
                    continue;
                }

                float distance = Vec2.Distance(origin, t.Pos);
                if (distance < ai.PassMinDistance || distance > maxDistance)
                {
                    continue;
                }

                Vec2 point = Pitch.Clamp(PassTargetPoint(origin, t), -Config.Tuning.SafeMarginToLine);
                bool aware = _rng.NextFloat() < Config.Tuning.OffsideAwarenessBase + Config.Tuning.OffsideAwarenessSkill * p.Skill(AttributeId.Decisions);
                if (!_offsideExempt && aware && Rules.IsOffsidePosition(dir, point.X, origin.X, team.OffsideLine))
                {
                    continue;
                }

                float slack = PassLaneSlack(origin, point, distance, p.Team);
                if (slack > 0f)
                {
                    continue;
                }

                float receiverRival = NearestOpponentDistance(point, p.Team);
                float success = PassSuccess(p, origin, point, slack, receiverRival);
                success = MathF.Pow(success, Config.Tuning.RiskBase - team.Style.Risk);

                float value = Threat(dir, point);
                float lost = Threat(-dir, point);
                float utility = success * value - (1f - success) * ai.LossWeight * lost;
                float gain = Pitch.Progress(dir, point.X) - currentProgress;
                utility += Config.Tuning.DirectnessWeight * (EffectiveDirectness(team) - 0.5f) * gain;
                utility -= BackPassPenalty(gain, currentProgress, passerRival);
                if (FullSided && !team.IsHuman)
                {
                    float reading = MathUtil.Clamp01(1.3f - 0.58f * team.Difficulty.DecisionNoiseScale);
                    float open = MathUtil.Clamp01(receiverRival / ai.FreeTeammateRange);
                    bool building = team.BaseStyle.Directness < 0.35f && team.Mentality < Mentality.Attacking;
                    if (building)
                        utility += reading * (0.14f * open - 0.10f * MathUtil.Clamp01(distance / 30f));
                    else if (team.CounterTimer > 0f || team.Mentality == Mentality.VeryAttacking)
                        utility += reading * 0.32f * MathF.Max(0f, gain) * open;
                    utility -= reading * 0.09f * MathUtil.Clamp01(1f + slack / 0.45f) * lost;
                }
                utility += ai.FocusWeight * team.Style.AttackFocus * RightSide(team, point) + ShapeZoneBonus(team, point);
                utility += _rng.NextGaussian(0f, noiseSigma);

                _freeness[_optionCount] = MathUtil.Clamp01(receiverRival / ai.FreeTeammateRange);
                _options[_optionCount++] = new Option { Kind = OptionKind.Pass, Target = t, Point = point, Utility = utility };
            }

            // Prefiere al compañero que está solo: se reparte entre los pases un premio centrado en el promedio, así cambia A QUIÉN se pasa
            // pero no cuánto se pasa frente a conducir o tirar.
            int passes = _optionCount - firstPass;
            if (passes > 1 && ai.FreeTeammateWeight > 0f)
            {
                float mean = 0f, freeWeight = FreeMateWeight(p);
                for (int i = firstPass; i < _optionCount; i++)
                {
                    mean += _freeness[i];
                }

                mean /= passes;
                for (int i = firstPass; i < _optionCount; i++)
                {
                    _options[i].Utility += freeWeight * (_freeness[i] - mean);
                }
            }
        }

        private readonly float[] _freeness = new float[MaxOptions];

        /// <summary>
        /// Conducir o proteger el balón obliga a girar hacia ese punto: cuanto más hay que girar desde donde mira el jugador, menos conviene.
        /// Sin esto, el poseedor cambia de rumbo (adelante, atrás, al otro lado) en cada decisión y da vueltas antes de arrancar.
        /// </summary>
        private MatchPlayer _commitFor;
        private int _commitLeft;

        private void PenalizeTurns(MatchPlayer p, Vec2 pos)
        {
            float penalty = Config.Ai.TurnPenalty;
            for (int i = 0; i < _optionCount; i++)
            {
                if (_options[i].Kind != OptionKind.Dribble && _options[i].Kind != OptionKind.Hold)
                {
                    continue;
                }

                Vec2 to = _options[i].Point - pos;
                if (to.LengthSquared < 0.0001f)
                {
                    continue;
                }

                float turn = MathF.Abs(MathUtil.AngleDiff(to.Angle, p.Heading));
                _options[i].Utility -= penalty * turn / MathF.PI;
            }
        }

        private int BestOption()
        {
            int best = -1;
            float bestUtility = float.MinValue;
            for (int i = 0; i < _optionCount; i++)
            {
                if (_options[i].Utility > bestUtility)
                {
                    bestUtility = _options[i].Utility;
                    best = i;
                }
            }

            return best;
        }

        private float DecisionNoise(MatchPlayer p) =>
            Config.Ai.DecisionNoise * (1.3f - p.Skill(AttributeId.Decisions)) * Teams[p.Team].Difficulty.DecisionNoiseScale;

        private MatchPlayer _boxOwner;
        private float _boxTime;

        /// <summary>
        /// Reglas de la zona de disparo (por delante de la evaluación de opciones): dentro de la zona, la IA patea si tiene
        /// línea limpia al arco, si un rival le llega encima, o si ya lleva demasiado tiempo con el balón en el área (anti
        /// bucle de regates). Nunca desde un ángulo imposible.
        /// </summary>
        private bool MustShoot(MatchPlayer p, Vec2 pos, Vec2 goal, float goalDistance, float opponentDistance)
        {
            AiConfig ai = Config.Ai;
            TeamState team = Teams[p.Team];
            if (Pitch.InPenaltyArea(team.AttackDirection, pos))
            {
                if (_boxOwner != p)
                {
                    _boxOwner = p;
                    _boxTime = 0f;
                }

                _boxTime += ai.OwnerDecisionInterval * team.Difficulty.ReactionScale * FatigueReaction(p);
            }
            else if (_boxOwner == p)
            {
                _boxOwner = null;
            }

            if (goalDistance > ai.ShootZoneDistance)
            {
                return false;
            }

            float xg = ExpectedGoal(p, pos, goalDistance, opponentDistance);
            bool stalling = _boxOwner == p && _boxTime >= ai.MaxBoxSeconds;
            if (stalling)
            {
                return xg >= ai.StallShotMinXg; // lleva demasiado en el área: patea salvo desde un ángulo nulo
            }

            if (xg < ai.ZoneShotMinXg)
            {
                return false; // ángulo cerrado o muy lejos: mejor otra opción
            }

            bool clearLine = FieldPlayerClearance(pos, goal, p.Team) > ai.ShotLaneClearance;
            bool pressed = opponentDistance < ai.ShotPressureDistance;
            return clearLine || pressed;
        }

        /// <summary>Distancia mínima de los jugadores de campo rivales (sin el arquero) al trayecto del tiro.</summary>
        private float FieldPlayerClearance(Vec2 from, Vec2 to, int team)
        {
            TeamState opponents = Teams[1 - team];
            float best = float.MaxValue;
            for (int i = opponents.FirstOutfield; i < opponents.Players.Length; i++)
            {
                MatchPlayer o = opponents.Players[i];
                if (o.SentOff)
                {
                    continue;
                }

                float d = MathUtil.DistancePointSegment(o.Pos, from, to, out float t);
                if (t > 0.02f && t < 0.98f && d < best)
                {
                    best = d;
                }
            }

            return best;
        }

        /// <summary>Fuerza del tiro de la IA: más colocado de cerca, más potente de lejos (con algo de variación).</summary>
        private float ShotPower(float goalDistance)
        {
            AiConfig ai = Config.Ai;
            float byDistance = MathUtil.Lerp(ai.ShotPowerClose, 1f, MathUtil.Clamp01(goalDistance / ai.ShootZoneDistance));
            return MathUtil.Clamp01(byDistance + _rng.NextGaussian(0f, Config.Tuning.ShotPowerRange * 0.25f));
        }

        private void OwnerDecide(MatchPlayer p)
        {
            if (WaitsForRoom(p))
            {
                p.Target = p.Pos; // con la pelota en las manos no hay apuro: espera a que se alejen
                p.SpeedFactor = 0f;
                return;
            }

            if (PlaysFromHisFeet(p))
            {
                PutDown(p);
                return;
            }

            if (TryReturnOneTwo(p))
            {
                return;
            }

            AiConfig ai = Config.Ai;
            TeamState team = Teams[p.Team];
            float dir = team.AttackDirection;
            Vec2 pos = Ball.Pos.Horizontal;
            float opponentDistance = NearestOpponentDistance(pos, p.Team);
            float noise = DecisionNoise(p);
            _optionCount = 0;

            if (Pitch.InPenaltyArea(team.DefendedEnd, pos) && opponentDistance < ai.ClearancePressure && !KeeperHolding(p))
            {
                KickCross(p, ClearanceTarget(p, pos, dir), false, 0f, KickKind.Clearance);
                return;
            }

            Vec2 goal = Pitch.GoalCenter(dir);
            float goalDistance = Vec2.Distance(pos, goal);
            bool clockDown = RunsDownTheClock(p, pos, goalDistance);
            bool driveOn = false;
            if (EmptyNetShot(p, pos, goal, goalDistance))
            {
                KickShot(p, 1f, false);
                return;
            }

            if (!clockDown && RunAtGoal(p, pos, goal, goalDistance))
            {
                return;
            }

            bool mustShoot = MustShoot(p, pos, goal, goalDistance, opponentDistance); // siempre: también lleva la cuenta del tiempo en el área
            if (!clockDown)
            {
                driveOn = ShouldDriveOn(p, pos, goal, goalDistance, opponentDistance);
                mustShoot = !driveOn && (mustShoot || TriesLongShot(p, pos, goal, goalDistance, opponentDistance));
            }

            if (mustShoot && !clockDown)
            {
                KickShot(p, ShotPower(goalDistance), false);
                return;
            }

            if (goalDistance <= ai.ShootMaxRange && !driveOn && !clockDown)
            {
                float xg = ExpectedGoal(p, pos, goalDistance, opponentDistance) * (0.75f + 0.5f * team.Style.Risk) * ai.ShotEagerness;
                float utility = xg + (1f - xg) * ai.ShotMissValue + _rng.NextGaussian(0f, noise);
                _options[_optionCount++] = new Option { Kind = OptionKind.Shoot, Point = goal, Utility = utility };
            }

            AddPassOptions(p, pos, ai.PassMaxDistance, noise);
            AddThroughOptions(p, pos, noise);
            AddCutbackBonus(p, pos);
            if (!clockDown)
            {
                AddCrossOption(p, pos, noise);
            }

            if (_boxOwner != p || _boxTime < ai.MaxBoxSeconds)
            {
                AddDribbleOptions(p, pos, noise);
                AddHoldOption(p, pos, opponentDistance, noise);
            }
            // Con demasiado tiempo en el área sin un tiro posible, ya no gambetea ni espera: solo queda pasar o centrar.

            if (clockDown && _optionCount < MaxOptions)
            {
                _options[_optionCount++] = new Option { Kind = OptionKind.Dribble, Point = CornerFlag(team, pos), Cautious = true, Utility = 1f + _rng.NextGaussian(0f, noise) };
            }

            ApplyTempo(team);
            PenalizeTurns(p, pos);
            int chosen = BestOption();
            if (chosen < 0)
            {
                // Sin opciones (p. ej. pasado el tiempo en el área y sin pase posible): retiene el balón en vez de quedarse paralizado.
                AddHoldOption(p, pos, opponentDistance, noise);
                chosen = BestOption();
                if (chosen < 0)
                {
                    return;
                }
            }

            Option o = _options[chosen];
            if (_commitFor != p)
            {
                _commitFor = p;
                _commitLeft = 0;
            }

            bool carrying = o.Kind == OptionKind.Dribble || o.Kind == OptionKind.Hold;
            if (carrying && _commitLeft > 0)
            {
                _commitLeft--;
                return; // mantiene el rumbo que ya eligió: cambiarlo en cada decisión lo hace zigzaguear
            }

            _commitLeft = carrying ? Config.Ai.OwnerCommitDecisions : 0;
            switch (o.Kind)
            {
                case OptionKind.Shoot:
                    KickShot(p, ShotPower(goalDistance), false);
                    break;
                case OptionKind.Pass:
                    KickPass(p, o.Point, o.Target, true, false, float.MaxValue);
                    MaybeAiOneTwo(p, o.Target);
                    break;
                case OptionKind.Cross:
                    KickCross(p, o.Point, false, (pos.Y > 0f ? -1f : 1f) * Config.Tuning.CrossSpin * dir, KickKind.Cross);
                    break;
                case OptionKind.Hold:
                    p.Target = o.Point;
                    p.SpeedFactor = ai.WalkFraction;
                    break;
                default:
                    if (o.Kind == OptionKind.Dribble && TryAiSkill(p, o.Point))
                    {
                        break;
                    }

                    p.Target = o.Point;
                    p.SpeedFactor = o.Cautious ? Config.Player.JogFraction : 1f;
                    break;
            }

            if (o.Kind == OptionKind.Hold)
            {
                if (_holder != p)
                {
                    _holder = p;
                    _holdTime = 0f;
                }

                _holdTime += ai.OwnerDecisionInterval * team.Difficulty.ReactionScale * FatigueReaction(p);
            }
            else
            {
                _holder = null;
            }
        }

        /// <summary>
        /// Mantener el balón: protegerlo al paso, alejándose del rival más cercano, para esperar un desmarque. Los equipos de
        /// posesión lo valoran más; los directos, menos. Nunca más de <see cref="AiConfig.HoldMaxTime"/> seguidos.
        /// </summary>
        private void AddHoldOption(MatchPlayer p, Vec2 pos, float opponentDistance, float noiseSigma)
        {
            AiConfig ai = Config.Ai;
            if (_optionCount >= MaxOptions || (_holder == p && _holdTime >= ai.HoldMaxTime))
            {
                return;
            }

            TeamState team = Teams[p.Team];
            float dir = team.AttackDirection;
            float skill = 0.5f * (p.Skill(AttributeId.Dribbling) + p.Skill(AttributeId.Composure));
            float safety = MathUtil.Clamp01(opponentDistance / ai.HoldSafeDistance);
            float success = (ai.DribbleBase + ai.DribbleSkillSpread * skill) * (0.35f + 0.65f * safety);
            float patience = ai.HoldStyleWeight * (0.5f - EffectiveDirectness(team)) * 2f;
            float utility = success * Threat(dir, pos) - (1f - success) * ai.LossWeight * Threat(-dir, pos)
                            + ai.HoldBias + (AiProtecting(team) ? Config.Endgame.ProtectHoldBonus : 0f) + patience + _rng.NextGaussian(0f, noiseSigma);

            Vec2 away = pos - NearestOpponentPos(pos, p.Team);
            Vec2 step = away.LengthSquared > 0.0001f ? away.Normalized * ai.HoldStep : Vec2.Zero;
            Vec2 point = Pitch.Clamp(pos + step, -Config.Tuning.SafeMarginToLine);
            _options[_optionCount++] = new Option { Kind = OptionKind.Hold, Point = point, Cautious = true, Utility = utility };
        }

        private Vec2 NearestOpponentPos(Vec2 pos, int team)
        {
            TeamState opponents = Teams[1 - team];
            Vec2 best = pos;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < opponents.Players.Length; i++)
            {
                MatchPlayer o = opponents.Players[i];
                if (o.SentOff)
                {
                    continue;
                }

                float d = Vec2.Distance(o.Pos, pos);
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = o.Pos;
                }
            }

            return best;
        }

        private Vec2 ClearanceTarget(MatchPlayer p, Vec2 pos, float dir)
        {
            float away = pos.Y > 0f ? -1f : 1f;
            return Pitch.Clamp(new Vec2(pos.X + dir * Config.Tuning.ClearanceDistance, pos.Y + away * Config.Tuning.ClearanceSideDistance), -Config.Tuning.SafeMarginToLine);
        }

        private void AddCrossOption(MatchPlayer p, Vec2 pos, float noiseSigma)
        {
            AiConfig ai = Config.Ai;
            TeamState team = Teams[p.Team];
            float dir = team.AttackDirection;
            bool wide = MathF.Abs(pos.Y) > Pitch.HalfWidth - ai.CrossWideDistance;
            if (!wide || Pitch.Progress(dir, pos.X) < ai.CrossMinProgress || _optionCount >= MaxOptions)
            {
                return;
            }

            int inBox = 0;
            for (int i = 0; i < team.Players.Length; i++)
            {
                MatchPlayer t = team.Players[i];
                if (t != p && !t.SentOff && Pitch.InPenaltyArea(dir, t.Pos))
                {
                    inBox++;
                }
            }

            if (inBox == 0)
            {
                return;
            }

            float skill = p.Skill(AttributeId.Crossing);
            float success = ai.CrossBase + 0.4f * skill * MathF.Min(1f, inBox / Config.Tuning.BoxTeammatesForCross);
            success = MathF.Pow(success, Config.Tuning.RiskBase - team.Style.Risk);
            float lost = Threat(-dir, pos);
            float utility = success * ai.CrossBoxValue - (1f - success) * ai.LossWeight * lost + team.AttackShape.Cross + _rng.NextGaussian(0f, noiseSigma);
            var target = new Vec2(dir * (Pitch.HalfLength - 9f), _rng.NextGaussian(0f, ai.CrossTargetSpread));
            _options[_optionCount++] = new Option { Kind = OptionKind.Cross, Point = target, Utility = utility };
        }

        private void AddDribbleOptions(MatchPlayer p, Vec2 pos, float noiseSigma)
        {
            AiConfig ai = Config.Ai;
            TeamState team = Teams[p.Team];
            float dir = team.AttackDirection;
            Vec2 toGoal = (Pitch.GoalCenter(dir) - pos).Normalized;
            float skill = p.Skill(AttributeId.Dribbling);
            float lostHere = Threat(-dir, pos);
            for (int k = -2; k <= 2 && _optionCount < MaxOptions; k++)
            {
                Vec2 d = toGoal.Rotated(k * Config.Tuning.DribbleAngleStep * MathUtil.Deg2Rad);
                Vec2 end = pos + d * ai.DribbleLookahead;
                Vec2 inside = Pitch.Clamp(end, -Config.Tuning.SafeMarginToLine);
                if (Vec2.Distance(inside, end) > 0.5f)
                {
                    continue;
                }

                float free = MathF.Min(ai.DribbleSafeDistance, LaneClearance(pos, end, p.Team));
                // La conducción vale más en el último tercio para llegar al área, pero no dentro de ella (ahí se toca o se remata, no se sigue conduciendo).
                bool approaching = Pitch.Progress(dir, pos.X) >= ai.FinalThirdProgress && !Pitch.InPenaltyArea(Teams[1 - p.Team].DefendedEnd, pos);
                float dribbleBase = ai.DribbleBase * (approaching ? ai.FinalThirdDribbleScale : 1f);
                float success = (dribbleBase + ai.DribbleSkillSpread * skill) * (0.35f + 0.65f * MathUtil.Clamp01(free / ai.DribbleSafeDistance));
                success = MathF.Min(1f, success + OpenCarry(free));
                float utility = success * Threat(dir, end) - (1f - success) * ai.LossWeight * lostHere
                                + ai.DribbleBias + _rng.NextGaussian(0f, noiseSigma);
                // Con rivales cerca se conduce al trote para no perder el control.
                bool cautious = free < ai.DribbleSafeDistance * Config.Tuning.DribbleSprintFree;
                _options[_optionCount++] = new Option { Kind = OptionKind.Dribble, Point = end, Cautious = cautious, Utility = utility };
            }
        }

        /// <summary>Alcance y velocidad máximos del lateral: un jugador fuerte, en el último tercio, puede lanzarlo largo al área.</summary>
        private void ThrowInLimits(MatchPlayer thrower, Vec2 at, out float maxDistance, out float maxSpeed)
        {
            TuningConfig tune = Config.Tuning;
            bool finalThird = Pitch.Progress(Teams[thrower.Team].AttackDirection, at.X) >= Config.Ai.FinalThirdProgress;
            bool strong = thrower.Skill(AttributeId.Strength) >= tune.ThrowLongMinStrength;
            bool longThrow = finalThird && strong;
            maxDistance = longThrow ? tune.ThrowLongMaxDistance : tune.ThrowInMaxDistance;
            maxSpeed = longThrow ? tune.ThrowLongMaxSpeed : tune.ThrowInMaxSpeed;
        }

        /// <summary>Calidad de pase: el arquero juega con el pie según su distribución (los de campo, con su pase).</summary>
        private static float PassingSkill(MatchPlayer p) => p.Skill(p.IsKeeper ? AttributeId.Distribution : AttributeId.Passing);

        private void RestartPass(MatchPlayer p, float maxDistance, float maxSpeed)
        {
            Vec2 origin = Ball.Pos.Horizontal;
            if (!_lining && GoesBehindTheBall && _wayMate != null && !_wayMate.SentOff)
            {
                KickPass(p, Pitch.Clamp(PassTargetPoint(origin, _wayMate), -Config.Tuning.SafeMarginToLine), _wayMate, _wayLob, false, maxSpeed); // el que eligió antes de acomodarse
                return;
            }

            _optionCount = 0;
            AddPassOptions(p, origin, maxDistance, DecisionNoise(p));
            int chosen = BestOption();
            if (chosen >= 0)
            {
                Option o = _options[chosen];
                KickPass(p, o.Point, o.Target, true, false, maxSpeed);
                return;
            }

            // Sin candidatos (todos fuera de rango o en fuera de juego): al compañero más cercano.
            TeamState team = Teams[p.Team];
            MatchPlayer nearest = null;
            float best = float.MaxValue;
            for (int i = 0; i < team.Players.Length; i++)
            {
                MatchPlayer t = team.Players[i];
                float d = Vec2.Distance(origin, t.Pos);
                if (t != p && !t.SentOff && d < best)
                {
                    best = d;
                    nearest = t;
                }
            }

            Vec2 point = nearest != null ? nearest.Pos : origin + new Vec2(team.AttackDirection * Config.Tuning.ThrowDirectionFallback, 0f);
            KickPass(p, point, nearest, false, false, maxSpeed);
        }

        /// <summary>Multiplicador del error de golpeo por cansancio.</summary>
        private float FatigueError(MatchPlayer p) => 1f + Config.Player.FatigueErrorWeight * p.Fatigue;

        /// <summary>Multiplicador del tiempo de reacción por cansancio.</summary>
        private float FatigueReaction(MatchPlayer p) => 1f + Config.Player.FatigueReactionWeight * p.Fatigue;

        private void KickPass(MatchPlayer p, Vec2 point, MatchPlayer target, bool allowLob, bool human, float maxSpeed, float powerScale = 1f, bool forceLob = false, bool driven = false)
        {
            if (_lining)
            {
                KeepTheWay(point, target, allowLob);
                return;
            }

            MovesConfig moves = Config.Moves;
            AiConfig ai = Config.Ai;
            Vec2 origin = Ball.Pos.Horizontal;
            Vec2 delta = point - origin;
            float distance = delta.Length;
            float skill = PassVision(p, distance);
            DifficultyProfile diff = Teams[p.Team].Difficulty;
            float pressure = 1f + 0.6f * (1f - MathUtil.Clamp01(NearestOpponentDistance(origin, p.Team) / Config.Tuning.PressureRange));
            float errorScale = human ? diff.PlayerErrorScale : diff.PassErrorScale;
            float sigma = ai.PassAngleErrorDeg * MathUtil.Deg2Rad * (1f - 0.8f * skill) * (1f + distance / 40f) * pressure * errorScale * RivalPassError(Teams[p.Team]) * Hurried(p)
                          * FatigueError(p) * TalkError(p) * RivalryPressure(p) * CrowdError(p);
            sigma *= TurnedAwayFactor(p, delta.Angle) * WeakFootFactor(p, delta.Angle) * ErrorBySkill(skill, Config.Skills.PassError);
            if (FullSided && p.Style == PlayingStyle.Playmaker)
            {
                sigma *= 1f - 0.16f * MathUtil.Clamp01((distance - 8f) / 18f);
            }
            if (driven)
            {
                sigma *= moves.DrivenPassError;
                powerScale *= moves.DrivenPassPower;
                allowLob = false;
                forceLob = false;
            }

            float angle = delta.Angle + _rng.NextGaussian(0f, sigma);
            if (!_restartKick)
            {
                p.Heading = angle; // el cuerpo termina mirando hacia donde sale el balón (antes salía «de espaldas»); los saques ya se preparan mirando al frente
            }

            float loft = 0f;
            float speed;
            bool throwIn = _restartKick && _restart.Kind == RestartKind.ThrowIn;
            if (throwIn)
            {
                angle = KeepThrowInside(angle);
                // Saque de banda: con las manos, el balón sale desde arriba de la cabeza y describe un arco (no rueda desde los pies).
                loft = Config.Rules.ThrowInLoftDeg * MathUtil.Deg2Rad;
                speed = Ballistics.ThrowSpeed(distance, loft, Config.Rules.ThrowInReleaseHeight - Config.Rules.ThrowInArrivalHeight, Config.Ball);
            }
            else if (forceLob && distance >= moves.LobPassMinDistance)
            {
                loft = moves.LobPassLoftDeg * MathUtil.Deg2Rad;
                speed = Ballistics.LobSpeed(distance, loft, Config.Ball);
            }
            else if (allowLob && distance >= ai.LobPassDistance)
            {
                loft = ai.LobLoftDeg * MathUtil.Deg2Rad;
                speed = Ballistics.LobSpeed(distance, loft, Config.Ball);
            }
            else
            {
                speed = MathUtil.Clamp(Ballistics.GroundSpeedForDistance(distance, ai.PassArrivalSpeed, Config.Ball), ai.PassMinSpeed, ai.PassMaxSpeed);
            }

            speed = MathF.Min(speed * powerScale, MathF.Min(maxSpeed, ai.PassMaxSpeed * powerScale));
            speed *= 1f + _rng.NextGaussian(0f, ai.PassSpeedError * (1f - 0.5f * skill) * errorScale);
            float spin = 0f;
            _kickCurve = loft > 0f && !throwIn ? _kickCurve : 0; // por el piso y con la mano no hay comba
            if (_kickCurve != 0)
            {
                spin = CurveSpin(p, _kickCurve, _kickCurveStrength) * Config.Curve.LongBall;
                angle += MathUtil.AngleDiff((CrossAimPoint(point, Config.Aerial.ContactHeight, loft, new BallFlight(spin)) - origin).Angle, delta.Angle);
            }

            Ballistics.Launch(Ball, Vec2.FromAngle(angle), speed, loft, spin);
            if (throwIn)
            {
                Ball.Pos = new Vec3(Ball.Pos.X, Ball.Pos.Y, Config.Rules.ThrowInReleaseHeight);
            }

            AfterKick(p, KickKind.Pass, target);
        }

        /// <summary>Error extra de un golpeo con el cuerpo de espaldas al destino: 1 si mira hacia donde patea, hasta 1 + <see cref="AiConfig.KickTurnError"/> si mira al lado contrario.</summary>
        private float TurnedAwayFactor(MatchPlayer p, float kickAngle)
        {
            float away = MathF.Abs(MathUtil.AngleDiff(kickAngle, p.Heading)) / MathF.PI;
            return _firstTime
                ? (1f + Config.Ai.KickTurnError * Config.FirstTime.TurnShare * away) * (1f + Config.FirstTime.TechniqueError * (1f - p.Skill(AttributeId.FirstTouch)))
                : 1f + Config.Ai.KickTurnError * away;
        }

        private void KickShot(MatchPlayer p, float power, bool human, float aimY = float.NaN, bool penalty = false, ShotStyle style = ShotStyle.Normal, float aimZ = float.NaN)
        {
            if (_lining)
            {
                KeepTheWay(new Vec2(Pitch.GoalCenter(Teams[p.Team].AttackDirection).X, float.IsNaN(aimY) ? 0f : aimY));
                return;
            }

            MovesConfig moves = Config.Moves;
            AiConfig ai = Config.Ai;
            TeamState team = Teams[p.Team];
            Vec2 origin = Ball.Pos.Horizontal;
            Vec2 goal = Pitch.GoalCenter(team.AttackDirection);
            float distance = Vec2.Distance(origin, goal);
            float guardY = GoalGuardY(1 - p.Team);

            if (float.IsNaN(aimY))
            {
                float side = MathF.Abs(guardY) < 0.5f ? (_rng.NextFloat() < 0.5f ? -1f : 1f) : (guardY > 0f ? -1f : 1f);
                aimY = side * (Pitch.GoalHalfWidth - CornerMargin(p, style == ShotStyle.Finesse ? moves.FinesseCornerMargin : ai.ShotCornerMargin));
            }

            bool charged = human && float.IsNaN(aimZ); // la persona elige la altura con la carga del botón (D-286)
            float aimHeight = charged ? HumanShotHeight(power)
                : float.IsNaN(aimZ) ? MathUtil.Lerp(Config.Tuning.ShotMinHeight, Config.Tuning.ShotMaxHeight, _rng.NextFloat()) : aimZ;
            var aim = new Vec2(goal.X, aimY);
            Vec2 delta = aim - origin;
            _kickCurve = style != ShotStyle.Normal || penalty ? 0 : human ? _kickCurve : AiShotCurve(p, origin, aim, _restartKick);

            float finishing = 0.5f * (p.Skill(AttributeId.Finishing) + p.Skill(AttributeId.Composure));
            if (!penalty)
            {
                float range = MathUtil.Clamp01((distance - Config.Pitch.PenaltyAreaDepth) / Config.Pitch.PenaltyAreaDepth);
                float technique = style == ShotStyle.Finesse ? p.Skill(AttributeId.FirstTouch) : p.Skill(AttributeId.Shooting);
                finishing = MathUtil.Lerp(finishing, technique, style == ShotStyle.Finesse ? 0.35f : range * 0.5f);
            }
            DifficultyProfile diff = team.Difficulty;
            float errorScale = human ? diff.PlayerErrorScale : diff.ShotErrorScale;
            float pressure = penalty ? 1f : 1f + Config.Tuning.ShotPressureWeight * (1f - MathUtil.Clamp01(NearestOpponentDistance(origin, p.Team) / Config.Tuning.PressureRange));
            if (penalty)
            {
                errorScale *= Config.Rules.PenaltyErrorFactor;
            }

            float sigma = ai.ShotAngleErrorDeg * MathUtil.Deg2Rad * (1f - 0.7f * finishing) * pressure * errorScale * (1f + distance / 40f)
                          * FatigueError(p) * TalkError(p) * RivalryPressure(p) * CrowdError(p);
            sigma *= TurnedAwayFactor(p, delta.Angle) * WeakFootFactor(p, delta.Angle) * CurveError(p, _kickCurve) * (penalty ? 1f : ErrorBySkill(finishing, Config.Skills.ShotError));
            if (FullSided && !penalty && !_restartKick && p.Style == PlayingStyle.Finisher && distance <= Config.Pitch.PenaltyAreaDepth)
            {
                sigma *= 0.85f;
            }
            if (style == ShotStyle.Finesse)
            {
                sigma *= moves.FinesseShotError;
            }
            else if (style == ShotStyle.Chip)
            {
                sigma *= moves.ChipError;
            }

            float curl = 0f;
            if (style == ShotStyle.Finesse)
            {
                // Efecto hacia el centro del arco: se apunta más afuera del palo y el balón se cierra (Magnus: gira a la izquierda con efecto positivo).
                Vec2 leftOfShot = new Vec2(-delta.Y, delta.X).Normalized;
                float inward = -MathF.Sign(aimY);
                float side = leftOfShot.Y * inward >= 0f ? 1f : -1f;
                curl = side * moves.FinesseSpin;
                float travel = MathF.Max(distance, 1f);
                float estimatedSpeed = MathUtil.Lerp(ai.ShotSpeedMin, ai.ShotSpeedMax, MathUtil.Clamp01(power)) * moves.FinesseShotSpeed;
                float drift = 0.5f * Config.Ball.MagnusCoefficient * MathF.Abs(curl) * travel * travel / MathF.Max(estimatedSpeed, 1f) * moves.FinesseCompensation;
                aim = new Vec2(aim.X, aim.Y - inward * drift);
                delta = aim - origin;
            }

            float off = _rng.NextGaussian(0f, sigma), angle = delta.Angle + off;
            if (!_restartKick)
            {
                p.Heading = angle;
            }

            if (style == ShotStyle.Chip)
            {
                // Globo: parábola que cae un poco más allá de la línea; si el arquero salió, entra; si no, lo ataja.
                float chipDistance = distance + moves.ChipOverGoalLine;
                float chipLoft = ChipLoft(origin, goal, chipDistance, 1 - p.Team);
                float chipSpeed = Ballistics.LobSpeed(chipDistance, chipLoft, Config.Ball)
                                  * (1f + _rng.NextGaussian(0f, Config.KeeperRush.ChipPowerError * (1f - 0.6f * finishing) * pressure * errorScale)); // corta le vuelve a las manos; larga, se va por arriba
                Ballistics.Launch(Ball, Vec2.FromAngle(angle), chipSpeed, chipLoft, 0f);
                AfterKick(p, KickKind.Shot, null);
                return;
            }

            float speed = MathUtil.Lerp(ai.ShotSpeedMin, ai.ShotSpeedMax, MathUtil.Clamp01(power * (0.55f + 0.45f * p.Skill(AttributeId.Shooting))));
            float flight = distance / MathF.Max(speed, 1f);
            float loft = MathF.Atan2(aimHeight - Ball.Pos.Z + 0.5f * Config.Ball.Gravity * flight * flight, MathF.Max(distance, 1f)); // puede estar bajando todavía
            if (style == ShotStyle.Finesse)
            {
                speed *= moves.FinesseShotSpeed;
            }

            if (charged)
            {
                loft = Ballistics.ShotLoft(delta.Length, aimHeight - Ball.Pos.Z, speed, Config.Ball);
            }

            ShotEffect effect = human && !penalty && style == ShotStyle.Normal ? _kickEffect : ShotEffect.Natural;
            float spin = style == ShotStyle.Finesse ? curl : CurveSpin(p, _kickCurve, _kickCurveStrength);
            BallFlight shotFlight = FlightOf(p, spin, effect, power);
            if (_kickCurve != 0 || effect != ShotEffect.Natural || style == ShotStyle.Finesse)
            {
                speed *= CurveSpeed(p, _kickCurve);
                AimThrough(new Vec3(goal.X, aimY, aimHeight), speed, shotFlight, out angle, out loft); // sale abierta y la comba la trae al lugar apuntado
                angle += off;
            }

            loft += _rng.NextGaussian(0f, ai.ShotLoftErrorDeg * MathUtil.Deg2Rad * (1f - 0.5f * finishing) * errorScale * (charged ? Config.Tuning.HumanShotLoftError : 1f));
            loft = MathUtil.Clamp(loft, 0f, 60f * MathUtil.Deg2Rad);

            if (style != ShotStyle.Finesse && _kickCurve == 0 && effect == ShotEffect.Natural)
                shotFlight = new BallFlight(_rng.NextGaussian(0f, ai.ShotMaxSpin * Config.Tuning.ShotCurl));

            Ballistics.Launch(Ball, Vec2.FromAngle(angle), speed, loft, shotFlight);
            TrackPracticeShot(p, power, delta, aimHeight, false);
            AfterKick(p, KickKind.Shot, null, style == ShotStyle.Finesse);
            if (penalty && _shootout != null)
            {
                _shootoutKickLive = true;
                _shootoutKickTimer = Config.Rules.ShootoutKickSeconds;
            }
        }

        /// <summary>
        /// Altura a la que apunta un tiro de la persona según la carga: un toque sale rasante, a media carga va a media altura, casi a fondo va al
        /// ángulo y a fondo se va por arriba. Antes era al azar, se cargara lo que se cargara.
        /// </summary>
        /// <param name="power">Fuerza del tiro (0..1).</param>
        /// <returns>Altura (m) al llegar al arco.</returns>
        public float HumanShotHeight(float power)
        {
            TuningConfig t = Config.Tuning;
            float share = power <= t.HumanShotTopPower
                ? MathUtil.Lerp(t.HumanShotLowHeight, t.HumanShotTopHeight, MathUtil.Clamp01((power - t.HumanShotLowPower) / (t.HumanShotTopPower - t.HumanShotLowPower)))
                : MathUtil.Lerp(t.HumanShotTopHeight, t.HumanShotOverHeight, MathUtil.Clamp01((power - t.HumanShotTopPower) / (1f - t.HumanShotTopPower)));
            return share * Pitch.GoalHeight;
        }

        /// <summary>A dónde hay que apuntar para que un centro pase por un punto a cierta altura (la de la cabeza, o el piso): se prueba el vuelo y se corrige lo que se corrió.</summary>
        private Vec2 CrossAimPoint(Vec2 target, float height, float loft, BallFlight flight)
        {
            Vec2 origin = Ball.Pos.Horizontal, aim = target;
            for (int i = 0; i < Config.Aerial.CrossAimSteps; i++)
            {
                Vec2 delta = aim - origin;
                _shotProbe.Pos = Ball.Pos;
                Ballistics.Launch(_shotProbe, delta, Ballistics.LobSpeed(delta.Length, loft, Config.Ball), loft, flight);
                if (!BallPhysics.DropTo(_shotProbe, Config.Ball, height, Config.Aerial.FlightStep, out Vec2 drop, out _))
                {
                    return target; // tan cerca que no llega a subir a esa altura
                }

                aim += target - drop;
            }

            return aim;
        }

        /// <summary>Pelota por el aire a un punto.</summary>
        /// <param name="p">El que patea.</param>
        /// <param name="target">Adónde va.</param>
        /// <param name="human">La patea la persona.</param>
        /// <param name="spin">Efecto (rad/s).</param>
        /// <param name="kind">Centro o despeje.</param>
        /// <param name="atHead">Pasa por el punto a la altura de la cabeza, contando el aire y la comba (si no, es donde picaría sin ellos).</param>
        private void KickCross(MatchPlayer p, Vec2 target, bool human, float spin, KickKind kind = KickKind.Cross, bool atHead = false)
        {
            if (_lining)
            {
                KeepTheWay(target);
                return;
            }

            AiConfig ai = Config.Ai;
            Vec2 origin = Ball.Pos.Horizontal;
            float loft = ai.CrossLoftDeg * MathUtil.Deg2Rad;
            if (_kickCurve != 0)
            {
                spin = CurveSpin(p, _kickCurve, _kickCurveStrength) * Config.Curve.LongBall;
            }

            ShotEffect effect = human ? _kickEffect : ShotEffect.Natural;
            BallFlight flight = _kickCurve != 0 || effect != ShotEffect.Natural
                ? FlightOf(p, effect == ShotEffect.Knuckle ? 0f : spin, effect, 0.7f) : new BallFlight(spin);
            // Con comba hay que contarla, o cae a varios metros de donde se quería; pero no por eso va justo a la cabeza: para eso está el aro (atHead).
            Vec2 aim = atHead ? CrossAimPoint(target, Config.Aerial.ContactHeight, loft, flight) :
                _kickCurve != 0 || effect != ShotEffect.Natural ? CrossAimPoint(target, Config.Ball.Radius, loft, flight) : target;
            Vec2 delta = aim - origin;
            float distance = delta.Length;
            float skill = p.Skill(AttributeId.Crossing);
            DifficultyProfile diff = Teams[p.Team].Difficulty;
            float errorScale = human ? diff.PlayerErrorScale : diff.PassErrorScale;
            float sigma = ai.PassAngleErrorDeg * MathUtil.Deg2Rad * (1f - Config.Tuning.CrossErrorSkill * skill) * (1f + distance / 30f) * errorScale
                          * FatigueError(p) * TalkError(p) * RivalryPressure(p) * CrowdError(p);
            sigma *= TurnedAwayFactor(p, delta.Angle) * WeakFootFactor(p, delta.Angle) * CurveError(p, _kickCurve);
            if (atHead && _restartKick)
            {
                errorScale *= Config.Rules.SetPieceCrossError; // pelota quieta y un aro que marca dónde cae: tiene que caer ahí
                sigma *= Config.Rules.SetPieceCrossError;
            }

            float angle = delta.Angle + _rng.NextGaussian(0f, sigma);
            if (!_restartKick)
            {
                p.Heading = angle;
            }

            float speed = Ballistics.LobSpeed(distance, loft, Config.Ball);
            speed *= 1f + _rng.NextGaussian(0f, Config.Tuning.CrossSpeedError * (1f - Config.Tuning.CrossErrorSkill * skill) * errorScale);
            Ballistics.Launch(Ball, Vec2.FromAngle(angle), speed, loft, flight);

            MatchPlayer receiver = null;
            if (kind == KickKind.Cross)
            {
                if (human && HeadingPoint(out Vec2 drop))
                {
                    target = drop; // el que lo recibe es el que está más cerca de donde de verdad va a caer
                }

                float best = float.MaxValue;
                TeamState team = Teams[p.Team];
                for (int i = 0; i < team.Players.Length; i++)
                {
                    MatchPlayer t = team.Players[i];
                    float d = Vec2.Distance(t.Pos, target);
                    if (t != p && !t.SentOff && d < best)
                    {
                        best = d;
                        receiver = t;
                    }
                }
            }

            AfterKick(p, kind, receiver);
        }

        private void AfterKick(MatchPlayer p, KickKind kind, MatchPlayer target, bool finesse = false)
        {
            TeamState team = Teams[p.Team];
            NoteKeeperRelease(p);
            Owner = null;
            LastToucher = p;
            _lastKicker = p;
            _lastKickerOfTeam[p.Team] = p;
            ForgetSave();
            TrackPracticeWall(p, target);
            NoteTheFoot(p, kind, finesse);
            _aimedLive = false;
            p.KickTimer = Config.Player.KickCooldown;
            p.Action = kind == KickKind.Pass ? PlayerAction.Pass : kind == KickKind.Shot ? PlayerAction.Shoot : PlayerAction.Kick;
            _shotFromSpot = _restartKick && _restart.Kind == RestartKind.Penalty;
            _shotOverWall = _restartKick && _wallSize > 0;
            if (_shotOverWall && kind == KickKind.Shot) TimeWallJump(p.Team);
            if (_restartKick)
            {
                _restartKick = false;
                if (_restart.Kind == RestartKind.ThrowIn)
                {
                    p.Action = PlayerAction.ThrowIn;
                }
                else if (_windStarted && (UsesReleaseWind(_restart.Kind) || _restart.Kind == RestartKind.Penalty))
                {
                    p.Action = PlayerAction.Kick; // el gesto del saque ya arrancó con el armado: no se repite al soltar el balón
                }
            }
            p.ActionDisplayTimer = Config.Tuning.KickDisplay;
            p.SpeedFactor = 0f;

            if (p.IsKeeper)
            {
                team.KeeperLock = false; // tras jugar el balón, el control vuelve a los jugadores de campo
            }

            p.FeetOnly = false;
            _backpassTeam = kind == KickKind.Pass && !p.IsKeeper ? p.Team : -1;
            _shotLive = kind == KickKind.Shot;
            _volleyRolled = false;
            _reboundTimer = kind == KickKind.Shot ? Config.Finishing.ReboundSeconds : 0f;
            _crossLive = kind == KickKind.Cross || (kind == KickKind.Pass && FallsInTheBox(p.Team));
            _crossFromSetPiece = false;
            _striker = null;
            _passActive = kind == KickKind.Pass || kind == KickKind.Cross;
            _passTeam = p.Team;
            _passTarget = _passActive ? target : null;
            _receiveBy = _runOnDeadline = -1;
            ForgetJump();

            if (kind == KickKind.Shot)
            {
                NoteCloseDown(p);
                if (_shootout == null)
                {
                    team.Stats.Shots++;
                    RecordShot(p); // los penales de la tanda no cuentan en las estadísticas del partido
                }
                _shotStartTick = TickCount;
                AddEvent(MatchEventType.Shot, p.Team, p.Index, Ball.Pos.Horizontal);
            }
            else if (_passActive)
            {
                team.Stats.Passes++;
                p.Stats.Passes++;
            }

            // El fuera de juego se juzga en cualquier envío de un compañero: pase, centro, despeje o tiro que rebota.
            JudgeOffside(p);
        }

        private void ComputeOffsideFlags(MatchPlayer kicker)
        {
            for (int i = 0; i < _offsideFlag.Length; i++)
            {
                _offsideFlag[i] = false;
            }

            _lineMeasured = false;
            if (_offsideExempt || !Config.Rules.Offside)
            {
                return;
            }

            TeamState team = Teams[kicker.Team];
            TeamState opponents = Teams[1 - kicker.Team];
            int count = 0;
            for (int i = 0; i < opponents.Players.Length; i++)
            {
                if (!opponents.Players[i].SentOff)
                {
                    _scratchX[count++] = opponents.Players[i].Pos.X;
                }
            }

            float line = Rules.OffsideLine(team.AttackDirection, _scratchX, count);
            for (int i = 0; i < team.Players.Length; i++)
            {
                MatchPlayer t = team.Players[i];
                _offsideFlag[t.Index] = t != kicker && !t.SentOff && InOffsidePosition(team, t.Pos.X, Ball.Pos.X, line);
            }

            _lineMeasured = true;
            MeasureOffside(team, line);
        }

        /// <summary>Está adelantado por más que la tolerancia: en línea, o por el largo de un pie, se deja seguir.</summary>
        private bool InOffsidePosition(TeamState team, float playerX, float ballX, float line) =>
            Rules.IsOffsidePosition(team.AttackDirection, playerX - team.AttackDirection * Config.Rules.OffsideTolerance, ballX, line);

        /// <summary>Hasta dónde se adelantan los que esperan un pase: los de la IA se arriesgan; los de la persona se quedan habilitados.</summary>
        private float RunLimit(TeamState team) =>
            team.OffsideLine - team.AttackDirection * (team.IsHuman ? Config.Ai.HumanTeamOffsideMargin : Config.Ai.OffsideMargin);
    }
}

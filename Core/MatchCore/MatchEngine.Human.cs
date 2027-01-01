using System;
using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.MatchCore
{
    public sealed partial class MatchEngine
    {

        /// <summary>Indica si un equipo está controlado por una persona (por defecto la IA controla a ambos).</summary>
        /// <param name="team">Equipo (0 local, 1 visitante).</param>
        /// <param name="isHuman">Verdadero para que lo controle una persona.</param>
        public void SetHuman(int team, bool isHuman)
        {
            Teams[team].IsHuman = isHuman;
            if (!isHuman)
            {
                Teams[team].Controlled = null;
            }

            RaiseCraft(Teams[0]);
            RaiseCraft(Teams[1]);
        }

        /// <summary>
        /// Entrega la entrada de la persona para el próximo paso. Los botones son impulsos; los de golpeo (pase, tiro, centro,
        /// despeje) se guardan un instante (<see cref="PlayerConfig.HumanInputBuffer"/>) por si se pulsan justo antes de
        /// controlar el balón. El movimiento y el esprint se mantienen hasta la siguiente llamada.
        /// </summary>
        /// <param name="team">Equipo controlado.</param>
        /// <param name="input">Entrada.</param>
        public void SetInput(int team, in MatchInput input)
        {
            MatchInput current = Teams[team].Input;
            if (_crossLive && Owner == null && (HasKickInput(input) || input.ShootHeld && !current.ShootHeld || input.PassHeld && !current.PassHeld))
                _headerOrderTick[team] = TickCount;
            if (Teams[team].HoldSpent)
            {
                ReleaseSpentHold(Teams[team], input);
                return;
            }

            current.Move = input.Move;
            current.Sprint = input.Sprint;
            if (input.Shoot || !current.Shoot)
            {
                current.ShootPower = input.ShootPower; // un tiro que espera la pelota conserva la fuerza con la que se soltó el botón
            }

            if (input.Pass || input.Through)
            {
                current.PassPower = input.PassPower;
            }

            if (input.Cross)
            {
                current.CrossPower = input.CrossPower;
            }

            if (HasKickInput(input))
            {
                current.Pass = current.Through = current.Cross = current.Shoot = current.Clear = false; // si cambió de idea antes de que llegue la pelota, vale lo último que pidió
            }

            current.Pass |= input.Pass;
            current.Through |= input.Through;
            current.Cross |= input.Cross;
            current.Shoot |= input.Shoot;
            current.Tackle |= input.Tackle;
            current.Switch |= input.Switch;
            current.Slide |= input.Slide;
            current.Clear |= input.Clear;
            current.Keeper |= input.Keeper;
            current.ShootHeld = input.ShootHeld;
            current.PassHeld = input.PassHeld;
            current.Press = input.Press;
            current.SecondPress = input.SecondPress;
            current.Lob = input.Lob;
            current.Finesse = input.Finesse;
            current.Contain = input.Contain;
            current.Shield = input.Shield;
            current.Skill |= input.Skill;
            current.Charge |= input.Charge;
            current.Call |= input.Call;
            current.OneTwo |= input.OneTwo;
            current.Drop |= input.Drop;
            current.Rush = input.Rush;
            current.Strike |= input.Strike;
            current.SkipWait |= input.SkipWait;
            current.TacticStep += input.TacticStep;
            if (HasKickInput(input) || !HasKickInput(current))
            {
                current.HasAim = input.HasAim; // con el remate ya pedido, vale la mira que tenía al soltar el botón
                current.AimSide = input.AimSide;
                current.AimHeight = input.AimHeight;
                current.Curve = input.Curve;
                current.CurveStrength = input.CurveStrength;
                current.Effect = input.Effect;
            }

            if (input.Dive)
            {
                OrderDive(team, input);
            }

            if (input.Tackle || input.Slide)
            {
                Teams[team].DefendBufferTimer = Config.Player.HumanDefendBuffer;
            }

            if (input.Pass || input.Through || input.Cross || input.Shoot || input.Clear)
            {
                // Con un pase de un compañero en camino, la orden espera hasta que llegue el balón (pase de primera).
                Teams[team].KickBufferTimer = IsPassComingTo(team) || (_crossLive && Owner == null) || ClearanceChance(team) ? Config.Player.HumanFirstTimeBuffer : Config.Player.HumanInputBuffer;
            }

            Teams[team].Input = current;
        }

        /// <summary>El botón que se usó con el dedo puesto (un cabezazo cargando el tiro) no vuelve a patear al soltarse.</summary>
        private void ReleaseSpentHold(TeamState team, MatchInput input)
        {
            bool released = !input.ShootHeld && !input.PassHeld;
            input.Shoot = input.Pass = input.Through = input.Cross = input.OneTwo = input.Call = input.ShootHeld = input.PassHeld = false;
            team.HoldSpent = false;
            SetInput(team.Index, input);
            team.HoldSpent = !released;
        }

        /// <summary>
        /// Compañero al que iría un pase con la dirección dada, para mostrar una vista previa en pantalla.
        /// No modifica el estado ni consume azar.
        /// </summary>
        /// <param name="team">Equipo controlado por la persona.</param>
        /// <param name="stick">Dirección del joystick.</param>
        /// <param name="through">Verdadero para un pase filtrado al espacio.</param>
        /// <returns>El receptor previsto, o null si el equipo no tiene el balón o no hay candidato.</returns>
        public MatchPlayer PreviewPassTarget(int team, Vec2 stick, bool through)
        {
            TeamState t = Teams[team];
            MatchPlayer p = t.Controlled;
            if (p == null || Owner != p)
            {
                return null;
            }

            var input = new MatchInput { Move = stick };
            ChooseHumanTarget(p, t, input, through, 0f, out _, out MatchPlayer target);
            return target;
        }

        /// <summary>El balón está suelto y lo tocó por última vez un compañero del jugador controlado: viene un pase hacia él o hacia su zona.</summary>
        private bool IsPassComingTo(int team)
        {
            MatchPlayer controlled = Teams[team].Controlled;
            if (controlled == null || Owner != null || !_passActive || _passTeam != team || Phase != MatchPhase.Playing)
            {
                return false; // solo si de verdad viene un pase de un compañero: un balón suelto cualquiera no arma el pase guardado
            }

            if (_passTarget == controlled)
            {
                return true;
            }

            // Pase al espacio o apuntado a otro compañero: si el balón viene hacia el jugador controlado y está cerca, también se puede dar de primera.
            Vec2 toPlayer = controlled.Pos - new Vec2(Ball.Pos.X, Ball.Pos.Y);
            float distance = toPlayer.Length;
            if (distance > Config.Player.FirstTimeRange || distance < 0.01f)
            {
                return distance < 0.01f;
            }

            Vec2 velocity = new Vec2(Ball.Vel.X, Ball.Vel.Y);
            return Vec2.Dot(velocity, toPlayer / distance) > 0f;
        }

        private void ClearInputImpulses()
        {
            for (int t = 0; t < 2; t++)
            {
                TeamState team = Teams[t];
                MatchInput i = team.Input;
                i.Switch = i.Keeper = i.Skill = i.Charge = i.Call = i.OneTwo = i.Drop = i.SkipWait = false;
                i.TacticStep = 0;
                team.DefendBufferTimer -= _dt;
                if (team.DefendBufferTimer <= 0f)
                {
                    i.Tackle = i.Slide = false; // la entrada y la barrida esperan un instante si el jugador estaba ocupado
                }

                if (team.KickBufferTimer > Config.Player.HumanInputBuffer && !OrderStillWaits(t))
                {
                    team.KickBufferTimer = Config.Player.HumanInputBuffer; // la orden larga vale mientras el balón venga en camino: si alguien lo tocó, ya no
                }

                if (Phase != MatchPhase.SetPiece || !ClearanceChance(t))
                {
                    team.KickBufferTimer -= _dt; // lo pedido mientras el rival acomoda el córner espera a que lo tire
                }

                if (team.KickBufferTimer <= 0f)
                {
                    i.Pass = i.Through = i.Cross = i.Shoot = i.Clear = false;
                    i.PassPower = 0f;
                }

                team.Input = i;
            }
        }

        /// <summary>
        /// Jugador al que pasaría el control con CAMBIAR (para dibujar su aro). Prioriza el corte y la cobertura al defender.
        /// </summary>
        /// <param name="team">Equipo de la persona.</param>
        public MatchPlayer PreviewSwitchTarget(int team)
        {
            TeamState t = Teams[team];
            return t.IsHuman && !t.KeeperLock && (Owner == null || Owner.Team != team) ? SwitchCandidate(t) : null;
        }

        private MatchPlayer SwitchCandidate(TeamState team)
        {
            return FullSided && Phase == MatchPhase.Playing && (Owner != null && Owner.Team != team.Index
                    || Owner == null && LastToucher != null && LastToucher.Team != team.Index && !_shotLive)
                ? BestCover(team, team.Controlled)
                : NearestToBall(team, team.Controlled);
        }

        private readonly long[] _coverAfterLoss = { -1, -1 };

        private MatchPlayer BestCover(TeamState team, MatchPlayer exclude)
        {
            Vec2 ball = Ball.Pos.Horizontal, goal = Pitch.GoalCenter(team.DefendedEnd);
            Vec2 run = Owner != null ? Owner.Velocity : Ball.Vel.Horizontal;
            Vec2 intercept = Pitch.Clamp(ball + run * (Owner == null ? 0.42f : 0.28f), 0f);
            Vec2 danger = goal;
            if (Owner != null)
            {
                // Buscar al rival que ya gana metros hacia el arco y está más libre para un pase.
                float threat = 0f;
                foreach (MatchPlayer rival in Teams[1 - team.Index].Players)
                {
                    if (rival == Owner || rival.SentOff || rival.IsKeeper) continue;
                    Vec2 lead = Pitch.Clamp(rival.Pos + rival.Velocity * 0.38f, 0f);
                    float depth = (ball.X - lead.X) * team.AttackDirection;
                    float distance = Vec2.Distance(ball, lead);
                    if (depth < 2f || distance > 30f) continue;
                    float score = MathF.Min(depth, 13f) * 0.21f - distance * 0.06f
                        + MathF.Min(4f, NearestOpponentDistance(lead, rival.Team)) * 0.31f;
                    if (score <= threat) continue;
                    threat = score;
                    danger = lead;
                }
            }
            else if (_passActive && _passTarget != null && _passTarget.Team != team.Index)
            {
                danger = _passTarget.Pos;
            }

            Vec2 laneVector = danger - ball;
            Vec2 coverTo = ball + laneVector.Normalized * MathF.Min(laneVector.Length, 19f);
            MatchPlayer best = null;
            float bestTime = float.MaxValue;
            for (int i = team.FirstOutfield; i < team.Players.Length; i++)
            {
                MatchPlayer p = team.Players[i];
                if (p == exclude || p.SentOff || p.RecoverTimer > 0f || p.SlideTimer > 0f) continue;
                Vec2 at = p.Pos + p.Velocity * 0.14f;
                float speed = MathF.Max(1f, p.TopSpeed);
                float press = Vec2.Distance(at, intercept) / speed;
                float lane = MathUtil.DistancePointSegment(at, ball, coverTo, out float along);
                float cover = lane / speed + 0.30f + 0.4f * MathF.Abs(along - 0.52f) + 0.02f * Vec2.Distance(at, intercept);
                float behind = MathF.Max(0f, (at.X - ball.X) * team.AttackDirection);
                float score = MathF.Min(press + behind * 0.08f, cover + behind * 0.12f);
                if (score >= bestTime) continue;
                bestTime = score;
                best = p;
            }

            return best;
        }

        private void AutoCover(TeamState team)
        {
            if (!FullSided || _practiceOn || TickCount > _coverAfterLoss[team.Index] || team.SwitchTimer > 0f || Owner == null
                || Owner.Team == team.Index || KeeperHolding(Owner) || team.Input.Press || team.Input.Contain || team.Input.Tackle || team.Input.Slide
                || team.Input.Move.Length > Config.Tuning.HumanMoveDeadZone)
                return;

            _coverAfterLoss[team.Index] = -1;
            if (Vec2.Distance(team.Controlled.Pos, Owner.Pos) < 6f) return;
            MatchPlayer next = BestCover(team, null);
            if (next != null && next != team.Controlled)
            {
                team.Controlled = next;
                team.SwitchTimer = Config.Ai.SwitchCooldown;
            }
        }

        private MatchPlayer NearestToBall(TeamState team, MatchPlayer exclude)
        {
            Vec2 ball = SwitchPoint(team);
            bool keeperAllowed = Pitch.InPenaltyArea(team.DefendedEnd, ball);
            MatchPlayer best = null;
            float bestDistance = float.MaxValue;
            for (int i = keeperAllowed ? 0 : team.FirstOutfield; i < team.Players.Length; i++)
            {
                MatchPlayer p = team.Players[i];
                if (p.SentOff || p == exclude)
                {
                    continue;
                }

                float d = Vec2.Distance(p.Pos, ball);
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = p;
                }
            }

            return best;
        }

        private void UpdateHumanControl(float dt)
        {
            AiConfig ai = Config.Ai;
            for (int t = 0; t < 2; t++)
            {
                TeamState team = Teams[t];
                if (!team.IsHuman)
                {
                    continue;
                }

                team.SwitchTimer -= dt;
                MatchPlayer keeper = team.Players[0];
                if (team.Input.Keeper)
                {
                    team.KeeperLock = !team.KeeperLock && !keeper.SentOff && keeper.IsKeeper; // sin arquero no hay a quién tomar
                }

                if (Owner != null && Owner.Team == t)
                {
                    team.Controlled = Owner;
                    if (Owner != keeper)
                    {
                        team.KeeperLock = false;
                    }
                }
                else if (Owner == null && _passActive && _passTeam == t && _passTarget != null && !_passTarget.SentOff)
                {
                    team.Controlled = _passTarget;
                }
                else if (team.KeeperLock)
                {
                    team.Controlled = keeper;
                    if (team.Input.Switch)
                    {
                        team.KeeperLock = false;
                        team.Controlled = NearestToBall(team, keeper);
                        team.SwitchTimer = ai.SwitchCooldown;
                    }
                }
                else if (team.Controlled == null || team.Controlled.SentOff)
                {
                    team.Controlled = NearestToBall(team, null);
                    team.SwitchTimer = ai.SwitchCooldown;
                }
                else if (team.Input.Switch)
                {
                    MatchPlayer next = SwitchCandidate(team);
                    if (next != null)
                    {
                        team.Controlled = next;
                        team.SwitchTimer = ai.SwitchCooldown;
                    }
                }
                else
                {
                    AutoCover(team);
                }

                UpdateSecondPress(team);
            }
        }

        /// <summary>Cambia la táctica rápida (más ofensiva o más defensiva) cuando la persona lo pide.</summary>
        private void ApplyTacticStep(int teamIndex)
        {
            TeamState team = Teams[teamIndex];
            int step = team.Input.TacticStep;
            if (step == 0)
            {
                return;
            }

            MovesConfig m = Config.Moves;
            int count = Math.Min(m.TacticPresetMentality.Length, m.TacticPresetPressing.Length);
            MatchInput input = team.Input;
            input.TacticStep = 0;
            team.Input = input;
            if (count == 0)
            {
                return;
            }

            if (team.TacticPreset < 0)
            {
                team.TacticPreset = Math.Clamp(m.TacticPresetStart, 0, count - 1);
            }

            team.TacticPreset = Math.Clamp(team.TacticPreset - Math.Sign(step), 0, count - 1); // la tabla va de más ofensiva a más defensiva: subir es ir hacia el principio
            SetTactics(teamIndex, (Mentality)m.TacticPresetMentality[team.TacticPreset], (PressLevel)m.TacticPresetPressing[team.TacticPreset]);
        }

        private void ApplyHumanInput(float dt)
        {
            if (_shootout != null)
            {
                return; // en la tanda la persona solo apunta y patea el penal (eso lo atiende el saque), no corre
            }

            for (int t = 0; t < 2; t++)
            {
                TeamState team = Teams[t];
                MatchPlayer p = team.Controlled;
                if (!team.IsHuman || p == null || p.SentOff)
                {
                    continue;
                }

                ApplyTacticStep(t);
                MatchInput input = team.Input;
                _dropAsked = input.Drop && KeeperHolding(p) ? p : _dropAsked;
                if (p.SlideTimer > 0f || p.RecoverTimer > 0f)
                {
                    continue; // barriendo o levantándose: no responde
                }

                float length = input.Move.Length;
                bool rivalHasBall = Owner != null && Owner.Team != p.Team;
                if (input.Contain && rivalHasBall)
                {
                    HumanContain(p, input);
                }
                else if (MeetsTheBall(p, team, input, out Vec2 meeting, out float meetingSpeed))
                {
                    p.Target = meeting;
                    p.SpeedFactor = meetingSpeed;
                }
                else if (input.Press && Owner != p)
                {
                    ApplyPress(p, input);
                }
                else if (length > Config.Tuning.HumanMoveDeadZone)
                {
                    p.Target = p.Pos + input.Move / length * Config.Tuning.HumanTargetDistance;
                    p.SpeedFactor = input.Sprint ? 1f : Config.Player.JogFraction * MathUtil.Clamp(length, Config.Tuning.HumanMinMove, 1f);
                    if (Owner == p && input.Shield)
                    {
                        p.Shielding = true;
                        p.SpeedFactor = MathF.Min(p.SpeedFactor, Config.Moves.ShieldSpeed); // cubre el balón: avanza más despacio
                        p.Action = PlayerAction.Shield;
                        p.ActionDisplayTimer = Config.Tuning.ActionDisplay;
                    }
                }
                else
                {
                    p.Target = p.Pos;
                    p.SpeedFactor = 0f;
                }

                if (Owner == p)
                {
                    if (input.Shield && length <= Config.Tuning.HumanMoveDeadZone)
                    {
                        p.Shielding = true; // también protege quieto
                        p.Action = PlayerAction.Shield;
                        p.ActionDisplayTimer = Config.Tuning.ActionDisplay;
                    }

                    if (_dropAsked == p)
                    {
                        PutDown(p);
                    }

                    if (input.Skill)
                    {
                        HumanSkill(p, input);
                        ConsumeMove(team);
                    }

                    if (input.Call)
                    {
                        HumanCall(p, team, input);
                        ConsumeMove(team);
                    }

                    if (input.OneTwo && Owner == p && p.ActionTimer <= 0f && !p.IsKeeper)
                    {
                        HumanOneTwo(p, team, input);
                        ConsumeMove(team);
                    }

                    if (Owner == p && p.ActionTimer <= 0f && (input.Pass || input.Through || input.Cross || input.Shoot || input.Clear))
                    {
                        HumanKick(p, team, input);
                        ConsumeKick(team);
                    }
                }
                else
                {
                    if (input.Charge)
                    {
                        HumanCharge(p, team);
                        ConsumeMove(team);
                    }

                    if (input.Slide)
                    {
                        p.Heading = SlideHeading(p, input.Move);
                        StartSlide(p);
                        ConsumeDefend(team);
                        continue;
                    }

                    p.TackleWindow -= dt;
                    if (input.Tackle)
                    {
                        p.TackleWindow = Config.Tuning.HumanTackleWindow;
                        ConsumeDefend(team);
                    }

                    // Con la presión mantenida, entra de pie en cuanto alcanza al poseedor rival (salvo pegado a la espalda).
                    p.WantsTackle = p.TackleWindow > 0f || input.Press && InTackleReach(p);
                }
            }
        }

        private bool IsBehind(MatchPlayer defender, MatchPlayer owner) => Rules.IsFromBehind(Config.Rules, FrontOf(defender, owner));

        /// <summary>Desde dónde le llega: 1 de frente, 0 de costado, −1 por la espalda.</summary>
        private static float FrontOf(MatchPlayer defender, MatchPlayer owner) =>
            -Vec2.Dot(Vec2.FromAngle(owner.Heading), (owner.Pos - defender.Pos).Normalized);

        /// <summary>Descarta el regate, el choque o el pedido de desmarque ya usados.</summary>
        private static void ConsumeMove(TeamState team)
        {
            MatchInput i = team.Input;
            i.Skill = i.Charge = i.Call = i.OneTwo = false;
            team.Input = i;
        }

        /// <summary>Descarta la entrada o barrida ya usada (para que no se repita mientras dura el buffer).</summary>
        private static void ConsumeDefend(TeamState team)
        {
            MatchInput i = team.Input;
            i.Tackle = i.Slide = false;
            team.Input = i;
            team.DefendBufferTimer = 0f;
        }

        /// <summary>Descarta los botones de golpeo ya usados (para que un pase guardado no se repita).</summary>
        private static void ConsumeKick(TeamState team)
        {
            MatchInput i = team.Input;
            i.Pass = i.Through = i.Cross = i.Shoot = i.Clear = false;
            i.PassPower = 0f;
            team.Input = i;
            team.KickBufferTimer = 0f;
        }

        private void HumanKick(MatchPlayer p, TeamState team, MatchInput input)
        {
            ChooseSpin(input);
            if (input.Shoot)
            {
                float power = input.ShootPower > 0f ? input.ShootPower : Config.Tuning.HumanDefaultPower;
                ShotStyle style = input.Lob ? ShotStyle.Chip : input.Finesse ? ShotStyle.Finesse : ShotStyle.Normal;
                KickShot(p, power, true, HumanAimY(p, team, input), false, style);
            }
            else if (input.Pass)
            {
                HumanPass(p, team, input, false);
            }
            else if (input.Through)
            {
                HumanPass(p, team, input, true);
            }
            else if (input.Cross)
            {
                HumanCross(p, team, input);
            }
            else if (input.Clear)
            {
                Vec2 at = Ball.Pos.Horizontal, usual = ClearanceTarget(p, at, team.AttackDirection) - at;
                KickCross(p, Pitch.Clamp(at + ClearDirection(team, usual.Normalized) * usual.Length, -Config.Tuning.SafeMarginToLine), true, 0f, KickKind.Clearance);
            }
        }

        private float HumanAimY(MatchPlayer p, TeamState team, MatchInput input)
        {
            Vec2 origin = Ball.Pos.Horizontal;
            float dir = team.AttackDirection;
            if (input.Move.Length > Config.Tuning.HumanAimDeadZone && input.Move.X * dir > Config.Tuning.HumanAimForward)
            {
                float dx = MathF.Abs(Pitch.HalfLength * dir - origin.X);
                float y = origin.Y + input.Move.Y / (input.Move.X * dir) * dx;
                float limit = Pitch.GoalHalfWidth + Config.Tuning.HumanAimOverflow;
                return MathUtil.Clamp(y, -limit, limit);
            }

            return float.NaN;
        }

        private bool ChooseHumanTarget(MatchPlayer p, TeamState team, MatchInput input, bool through, float minDistance,
            out Vec2 point, out MatchPlayer target, float maxDistance = float.MaxValue, float minAngleDeg = 0f, bool safe = false)
        {
            AiConfig ai = Config.Ai;
            Vec2 origin = Ball.Pos.Horizontal;
            float dir = team.AttackDirection;
            MatchPlayer runner = p == _oneTwoPartner && !input.OneTwo ? _oneTwoRunner : null; // el que picó en la pared: el botón de pase lo busca a él
            Vec2 stick = input.Move.Length > Config.Tuning.HumanMoveDeadZone ? input.Move.Normalized
                : runner != null ? (runner.Pos - origin).Normalized : Vec2.FromAngle(p.Heading);
            float assist = team.HumanPassAssist >= 0f ? team.HumanPassAssist : team.Difficulty.PassAssist;
            float maxAngle = MathF.Max(Config.Tuning.HumanAssistBaseAngle + Config.Tuning.HumanAssistAngleRange * assist, minAngleDeg) * MathUtil.Deg2Rad;

            point = origin + stick * Config.Tuning.HumanBlindDistance;
            target = null;
            float bestScore = float.MinValue;
            for (int i = 0; i < team.Players.Length; i++)
            {
                MatchPlayer t = team.Players[i];
                if (t == p || t.SentOff)
                {
                    continue;
                }

                Vec2 v = t.Pos - origin;
                float d = v.Length;
                if (d < MathF.Max(ai.PassMinDistance, minDistance) || d > MathF.Min(ai.PassMaxDistance, maxDistance))
                {
                    continue;
                }

                float cos = Vec2.Dot(stick, v / d);
                if (MathF.Acos(MathUtil.Clamp(cos, -1f, 1f)) > (t == runner ? MathF.Max(maxAngle, Config.Moves.OneTwoAimDeg * MathUtil.Deg2Rad) : maxAngle))
                {
                    continue;
                }

                float advance = dir * (t.Pos.X - origin.X);
                Vec2 candidate;
                float score = 2f * cos - d / 50f + 0.3f * MathUtil.Clamp01(NearestOpponentDistance(t.Pos, p.Team) / 6f) + (t == runner ? Config.Moves.OneTwoAimBonus : 0f);
                if (safe)
                {
                    // Pase de un saque: manda la seguridad. Gana el compañero libre de marca, con el camino despejado y cerca; la dirección apuntada solo desempata.
                    float lane = MathUtil.Clamp01(MathF.Min(LaneClearance(origin, t.Pos, p.Team), 5f) / 5f);
                    score = 1.4f * cos - d / 30f + 1.6f * MathUtil.Clamp01(NearestOpponentDistance(t.Pos, p.Team) / 7f) + 1.2f * lane;
                    if (_restart.Kind == RestartKind.ThrowIn)
                    {
                        score -= Config.Tuning.ThrowInDistanceCost * d; // con la mano llega alto y lento: cuanto más lejos, más la cortan
                        if (t == _throwSupportA || t == _throwSupportB)
                        {
                            score += 1.5f; // los dos que se ofrecen vienen corriendo a buscarla: ahí va el pase
                        }
                    }
                }

                if (!_offsideExempt && Config.Rules.Offside && InOffsidePosition(team, t.Pos.X, origin.X, team.OffsideLine))
                {
                    score -= Config.Tuning.HumanOffsideTargetCost; // con otro compañero en esa dirección, el pase va al habilitado
                }

                if (through)
                {
                    if (advance < Config.Tuning.HumanThroughMinAdvance)
                    {
                        continue;
                    }

                    candidate = t.Pos + t.Velocity * Config.Tuning.HumanThroughLead + new Vec2(dir * Config.Tuning.HumanThroughAhead, 0f);
                    score += 0.5f * MathUtil.Clamp01(advance / 30f);
                }
                else
                {
                    candidate = PassTargetPoint(origin, t);
                }

                if (score > bestScore)
                {
                    bestScore = score;
                    target = t;
                    point = Pitch.Clamp(candidate, -Config.Tuning.SafeMarginToLine);
                }
            }

            if (target != null)
            {
                Vec2 toTarget = point - origin;
                Vec2 blended = Vec2.Lerp(stick, toTarget.Normalized, target == runner ? 1f : assist).Normalized; // la devolución de la pared va a su carrera
                point = origin + blended * toTarget.Length;
            }

            return target != null;
        }

        private void HumanPass(MatchPlayer p, TeamState team, MatchInput input, bool through)
        {
            ChooseHumanTarget(p, team, input, through, 0f, out Vec2 point, out MatchPlayer target);
            // Un toque deja la potencia a la asistencia; mantener el botón la elige la persona (más fuerte = más lejos y
            // más rápido, pero más difícil de controlar para el compañero).
            float scale = input.PassPower > 0f
                ? MathUtil.Lerp(Config.Player.HumanPassPowerMin, Config.Player.HumanPassPowerMax, MathUtil.Clamp01(input.PassPower))
                : 1f;
            KickPass(p, point, target, !input.Finesse, true, float.MaxValue, scale, input.Lob || (through && Config.Moves.ThroughAlwaysLobs), input.Finesse && !input.Lob);
        }

        private void HumanCross(MatchPlayer p, TeamState team, MatchInput input)
        {
            AiConfig ai = Config.Ai;
            Vec2 origin = Ball.Pos.Horizontal;
            float dir = team.AttackDirection;
            float spin = (origin.Y > 0f ? -1f : 1f) * Config.Tuning.CrossSpin * dir;
            if (Pitch.Progress(dir, origin.X) >= ai.CrossMinProgress * Config.Tuning.HumanCrossProgressFactor)
            {
                KickCross(p, HumanCrossTarget(p, team), true, spin, KickKind.Cross);
                return;
            }

            ChooseHumanTarget(p, team, input, false, Config.Tuning.HumanLobMinDistance, out Vec2 point, out _);
            KickCross(p, point, true, 0f, KickKind.Cross);
        }

        /// <summary>
        /// Centro de la persona: busca al compañero mejor ubicado para cabecear (en el área, habilitado y con aire), donde va a estar cuando
        /// caiga la pelota. Sin nadie en el área, va al punto de siempre.
        /// </summary>
        /// <param name="p">El que lo tira.</param>
        /// <param name="team">Su equipo.</param>
        private Vec2 HumanCrossTarget(MatchPlayer p, TeamState team)
        {
            FirstTimeConfig c = Config.FirstTime;
            float dir = team.AttackDirection;
            Vec2 origin = Ball.Pos.Horizontal, goal = Pitch.GoalCenter(dir);
            var usual = new Vec2(dir * (Pitch.HalfLength - Config.Tuning.CornerTargetDepth), _rng.NextGaussian(0f, Config.Ai.CrossTargetSpread));
            ComputeOffsideFlags(p);
            MatchPlayer best = null;
            float bestScore = float.MinValue;
            for (int i = team.FirstOutfield; i < team.Players.Length; i++)
            {
                MatchPlayer mate = team.Players[i];
                float away = Vec2.Distance(mate.Pos, goal);
                if (mate == p || mate.SentOff || away > c.CrossMateRange || _offsideFlag[mate.Index])
                {
                    continue;
                }

                float score = MathF.Min(NearestOpponentDistance(mate.Pos, team.Index), Config.Aerial.CrossFreeDistance) - Config.Aerial.CrossDepthWeight * MathF.Abs(away - Config.Pitch.PenaltySpotDistance)
                              + Config.Aerial.CrossHeadingWeight * AerialStrength(mate, team.Index);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = mate;
                }
            }

            if (best == null)
            {
                return usual;
            }

            float flight = CrossFlightSeconds(Vec2.Distance(origin, best.Pos));
            Vec2 meeting = Pitch.Clamp(best.Pos + (goal - best.Pos).Normalized * MathF.Min(best.TopSpeed * flight, Config.Aerial.CrossLeadMax), -Config.Tuning.SafeMarginToLine);
            float line = Pitch.HalfLength - Config.Aerial.CrossMinDepth;
            meeting = new Vec2(MathUtil.Clamp(meeting.X, -line, line), meeting.Y); // tan pegado a la línea se iría afuera o la agarraría el arquero
            return Vec2.Lerp(usual, meeting, c.CrossAssist);
        }

        /// <summary>Cuánto vuela un centro a esa distancia (s).</summary>
        private float CrossFlightSeconds(float distance)
        {
            float loft = Config.Ai.CrossLoftDeg * MathUtil.Deg2Rad;
            return distance / MathF.Max(1f, Ballistics.LobSpeed(distance, loft, Config.Ball) * MathF.Cos(loft));
        }
    }
}

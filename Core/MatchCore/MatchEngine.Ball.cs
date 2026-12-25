using System;
using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.MatchCore
{
    public sealed partial class MatchEngine
    {

        private bool _passActive;
        private int _backpassTeam = -1; // equipo cuyo último toque del balón fue un pase con el pie de un jugador de campo (sin tocar nadie más desde entonces)
        private int _passTeam;
        private MatchPlayer _lastKicker;
        private readonly MatchPlayer[] _lastKickerOfTeam = new MatchPlayer[2];
        private bool _offsideActive;
        private MatchPlayer _beatenKeeper;
        private int _offsideTeam;
        private MatchPlayer _passTarget;
        private readonly bool[] _offsideFlag;
        private bool _shotLive;
        private bool _saveRolled;
        private long _shotStartTick;

        private void UpdateBall(float dt)
        {
            _prevBallPos = Ball.Pos;
            if (Owner != null)
            {
                CarryBall(dt);
                return;
            }

            BallHit hit = BallPhysics.Step(Ball, dt, Config.Ball, Pitch);
            if (hit != BallHit.None)
            {
                AddEvent(MatchEventType.Woodwork, LastToucher != null ? LastToucher.Team : -1,
                    LastToucher != null ? LastToucher.Index : -1, Ball.Pos.Horizontal);
            }

            UpdateKeepers();
            if (Owner == null && Phase == MatchPhase.Playing)
            {
                TryPickup();
            }
        }

        /// <summary>El arquero dentro de su área lleva el balón en las manos: no se le puede quitar ni se le escapa.</summary>
        private bool KeeperHolding(MatchPlayer p) => p.IsKeeper && !p.FeetOnly && Pitch.InPenaltyArea(Teams[p.Team].DefendedEnd, p.Pos);

        private float _settleLeft;
        private MatchPlayer _settleOwner;
        private Vec3 _settleFrom;

        private void CarryBall(float dt)
        {
            MatchPlayer p = Owner;
            PlayerConfig c = Config.Player;
            if (KeeperHolding(p))
            {
                Vec2 chest = p.Pos + Vec2.FromAngle(p.Heading) * c.KeeperHoldForward;
                Ball.Pos = new Vec3(chest.X, chest.Y, c.KeeperHoldHeight);
                Ball.Vel = new Vec3(p.Velocity.X, p.Velocity.Y, 0f);
                Ball.Spin = 0f;
                return;
            }

            Vec2 front = p.Pos + Vec2.FromAngle(p.Heading) * c.CarryDistance;
            Vec2 velocity = p.Velocity;
            if (_settleLeft > 0f && _settleOwner == p && c.ReceptionSettleSeconds > 0f)
            {
                // Recepción: el balón no salta al pie; baja y se acomoda delante del jugador en una fracción de segundo.
                _settleLeft = MathF.Max(0f, _settleLeft - dt);
                float t = 1f - _settleLeft / c.ReceptionSettleSeconds;
                float eased = t * t * (3f - 2f * t);
                Ball.Pos = new Vec3(MathUtil.Lerp(_settleFrom.X, front.X, eased), MathUtil.Lerp(_settleFrom.Y, front.Y, eased), MathUtil.Lerp(_settleFrom.Z, 0f, eased));
            }
            else
            {
                Ball.Pos = new Vec3(front.X, front.Y, 0f);
            }

            Ball.Vel = new Vec3(velocity.X, velocity.Y, 0f);
            Ball.Spin = 0f;

            // Mal toque: cuanto más rápido corre y menos técnica tiene, más probable.
            float relative = p.Speed / p.TopSpeed;
            float skill = 0.5f * (p.Skill(AttributeId.Dribbling) + p.Skill(AttributeId.FirstTouch));
            float rate = c.HeavyTouchRate * relative * relative * (1f - 0.7f * skill);
            if (Teams[p.Team].IsHuman && Teams[p.Team].Controlled == p)
            {
                // La persona no pidió soltar la pelota: sin rival cerca nunca se escapa sola, y con uno cerca es menos probable.
                rate = NearestOpponentDistance(p.Pos, p.Team) < c.HumanHeavyTouchRange ? rate * c.HumanHeavyTouchScale : 0f;
            }

            if (_rng.NextFloat() < rate * dt)
            {
                Vec2 push = Vec2.FromAngle(p.Heading) * c.HeavyTouchSpeed;
                Ball.Vel = new Vec3(velocity.X + push.X, velocity.Y + push.Y, 0f);
                Owner = null;
                p.KickTimer = Config.Tuning.HeavyTouchLockout;
            }
        }

        private void TryPickup()
        {
            PlayerConfig c = Config.Player;
            Vec2 from = _prevBallPos.Horizontal;
            Vec2 to = Ball.Pos.Horizontal;
            if (TryAerialDuel() || TryVolley())
            {
                return;
            }

            if (Ball.Pos.Z > c.ControlMaxHeight)
            {
                return;
            }

            float ballSpeed = Ball.Vel.Length;
            MatchPlayer best = null;
            float bestScore = float.MaxValue;
            MatchPlayer blocker = null;
            float blockerDistance = float.MaxValue;
            Vec2 blockerContact = to;

            for (int i = 0; i < Players.Length; i++)
            {
                MatchPlayer p = Players[i];
                if (p.SentOff || p.KickTimer > 0f || p.SlideTimer > 0f || p.RecoverTimer > 0f || p == _beatenKeeper)
                {
                    continue; // un arquero que ya falló la atajada de este tiro no lo vuelve a tocar
                }

                float distance = MathUtil.DistancePointSegment(p.Pos, from, to, out float along);
                float firstTouch = p.Skill(AttributeId.FirstTouch);
                float radius = p.IsKeeper && !KeeperAway(p) ? c.ControlRadius + Config.Tuning.KeeperHandReach : c.ControlRadius;
                if (distance > radius)
                {
                    continue;
                }

                float maxControl = c.ControlMaxBallSpeed * (1f + c.ControlSpeedSpread * (2f * firstTouch - 1f));
                if (ballSpeed <= maxControl)
                {
                    float score = distance - 0.3f * firstTouch;
                    if (score < bestScore)
                    {
                        bestScore = score;
                        best = p;
                    }
                }
                else if (distance <= c.BlockRadius && distance < blockerDistance)
                {
                    blockerDistance = distance;
                    blocker = p;
                    blockerContact = from + (to - from) * along;
                }
            }

            if (best != null)
            {
                if (best.IsKeeper || !Miscontrols(best, ballSpeed, from, to))
                {
                    GainPossession(best);
                }
                else
                {
                    HeavyTouch(best);
                }
            }
            else if (blocker != null)
            {
                Deflect(blocker, blockerContact);
            }
        }

        private int _possessionTeam = -1;

        /// <summary>
        /// ¿Se le escapa el balón al controlarlo? Más probable con balones rápidos (cerca del máximo controlable), con poco
        /// FirstTouch y con un rival encima. Es la principal causa de pases no completados entre compañeros.
        /// </summary>
        private bool Miscontrols(MatchPlayer p, float ballSpeed, Vec2 from, Vec2 to)
        {
            PlayerConfig c = Config.Player;
            float firstTouch = p.Skill(AttributeId.FirstTouch);
            float maxControl = c.ControlMaxBallSpeed * (1f + c.ControlSpeedSpread * (2f * firstTouch - 1f));
            float relative = MathUtil.Clamp01(ballSpeed / MathF.Max(maxControl, 0.1f));
            TeamState team = Teams[p.Team];
            float difficulty = team.IsHuman && team.Controlled == p ? team.Difficulty.PlayerErrorScale : team.Difficulty.PassErrorScale;
            float chance = c.MiscontrolChance * relative * relative * (1f - c.MiscontrolSkillWeight * firstTouch) * difficulty;
            if (NearestOpponentDistance(p.Pos, p.Team) < c.MiscontrolPressureRange)
            {
                chance *= 1f + c.MiscontrolPressureWeight;
            }

            return _rng.NextFloat() < chance;
        }

        /// <summary>Mal control: el balón sigue hacia delante, más lento y algo desviado; nadie lo tiene.</summary>
        private void HeavyTouch(MatchPlayer p)
        {
            if (OnTouch(p, true, false))
            {
                return;
            }

            PlayerConfig c = Config.Player;
            Vec2 velocity = Ball.Vel.Horizontal.Rotated(_rng.NextGaussian(0f, c.MiscontrolNoise)) * c.MiscontrolSpeedFactor;
            Ball.Pos = new Vec3(p.Pos.X, p.Pos.Y, 0f);
            Ball.Vel = new Vec3(velocity.X, velocity.Y, 0f);
            p.KickTimer = Config.Tuning.BlockLockout;
        }

        // Equipo que tenía el balón por última vez, para contar recuperaciones (un saque lo asigna a quien saca).
        private int _ballTeam = -1;

        private void CountPossessionChange(MatchPlayer p)
        {
            int team = p.Team;
            if (team != _possessionTeam)
            {
                _possessionTeam = team;
                Teams[team].Stats.Possessions++;
            }

            if (_ballTeam >= 0 && _ballTeam != team)
            {
                p.Stats.Recoveries++;
                Teams[team].Stats.Recoveries++;
                if (Teams[team].Style.CounterAttack)
                {
                    Teams[team].CounterTimer = Config.Ai.CounterSeconds;
                }
                TeamState losers = Teams[_ballTeam];
                losers.CounterPressTimer = Config.Ai.CounterPressSeconds;
                losers.LastPasser = losers.LastReceiver = null; // perder el balón anula la asistencia pendiente
            }

            _ballTeam = team;
        }

        private void GainPossession(MatchPlayer p)
        {
            bool backpass = p.IsKeeper && Config.Rules.BackpassRule && _shootout == null && _backpassTeam == p.Team;
            if (OnTouch(p, true))
            {
                return;
            }

            p.FeetOnly = backpass; // pase atrás de un compañero: nada de manos

            CountPossessionChange(p);
            float heightAtTouch = Ball.Pos.Z;
            Owner = p;
            _holder = null;
            _boxOwner = null;
            _settleLeft = p.IsKeeper ? 0f : Config.Player.ReceptionSettleSeconds;
            _settleFrom = Ball.Pos;
            _settleOwner = p;
            Ball.Vel = Vec3.Zero;
            Ball.Spin = 0f;
            p.ActionTimer = Config.Player.ControlDelay;
            for (int t = 0; t < 2; t++)
            {
                TeamState team = Teams[t];
                if (!team.IsHuman || team.KickBufferTimer <= 0f)
                {
                    continue;
                }

                if (t == p.Team && team.Controlled == p && HasKickInput(team.Input))
                {
                    p.ActionTimer = Config.Player.FirstTimeControlDelay; // ya había pedido el pase: lo da al primer toque
                }
                else if (t != p.Team)
                {
                    ConsumeKick(team); // el rival se quedó con el balón: la orden pedida ya no vale
                }
            }

            if (FinishesFirstTime(p))
            {
                p.ActionTimer = Config.Player.FirstTimeControlDelay; // frente al arco: define de primera
            }

            if (p == _oneTwoPartner)
            {
                p.ActionTimer = Config.Player.FirstTimeControlDelay; // la pared se devuelve de primera
            }

            p.OwnerTimer = 0f;
            if (!p.IsKeeper)
            {
                // Solo presentación: el motor no decide nada con la acción (la animación del primer toque).
                p.Action = heightAtTouch >= Config.Player.HeaderHeight ? PlayerAction.Header : PlayerAction.Control;
                p.ActionDisplayTimer = Config.Player.TouchDisplaySeconds;
            }

            // El arquero se queda con el balón en las manos; los demás arrancan hacia delante sin salirse del campo.
            p.Target = p.IsKeeper ? p.Pos : Pitch.Clamp(p.Pos + Vec2.FromAngle(p.Heading) * Config.Ai.DribbleLookahead, -Config.Tuning.SafeMarginToLine);
            p.SpeedFactor = Config.Player.JogFraction;
        }

        private static bool HasKickInput(in MatchInput i) => i.Pass || i.Through || i.Cross || i.Shoot || i.Clear;

        /// <summary>
        /// Un balón demasiado rápido para controlarlo golpea el cuerpo del jugador: rebota según el punto de contacto, pierde
        /// velocidad y, si es el arquero, sale hacia fuera de su portería.
        /// </summary>
        private void Deflect(MatchPlayer p, Vec2 contact)
        {
            if (OnTouch(p, false, false))
            {
                return;
            }

            PlayerConfig c = Config.Player;
            Vec2 velocity = Ball.Vel.Horizontal;
            Vec2 normal = contact - p.Pos;
            normal = normal.LengthSquared > 1e-6f ? normal.Normalized : -velocity.Normalized;
            float into = Vec2.Dot(velocity, normal);
            if (into < 0f)
            {
                velocity -= normal * (2f * into); // reflexión sobre el cuerpo
            }

            velocity = velocity.Rotated(_rng.NextGaussian(0f, c.DeflectionNoise)) * c.DeflectionSpeedFactor;
            if (p.IsKeeper)
            {
                float end = Teams[p.Team].DefendedEnd;
                velocity = new Vec2(-end * MathF.Abs(velocity.X), velocity.Y);
            }

            Ball.Pos = new Vec3(contact.X, contact.Y, Ball.Pos.Z);
            Ball.Vel = new Vec3(velocity.X, velocity.Y, c.DeflectionLift * _rng.NextFloat());
            p.KickTimer = Config.Tuning.BlockLockout;
        }

        /// <summary>
        /// Registra un toque de balón. Devuelve true si provoca una interrupción (fuera de juego).
        /// </summary>
        /// <param name="p">Jugador que toca el balón.</param>
        /// <param name="deliberate">Juega el balón a propósito (control, entrada). Un rebote o una parada no lo es: según el
        /// reglamento, tras ellos sigue valiendo la posición de fuera de juego del último envío.</param>
        /// <param name="clean">El jugador se quedó con el balón. Un mal control o un rebote en un compañero no completan el pase.</param>
        private bool OnTouch(MatchPlayer p, bool deliberate, bool clean = true)
        {
            if (_shootout != null && _shootoutKickLive)
            {
                if (p.IsKeeper || p.Team != Teams[_shootout.NextTeam].Index)
                {
                    ResolveShootoutKick(false, Ball.Pos.Horizontal); // el arquero (o cualquier rival) tocó el balón: no es gol
                    return true;
                }

                return false;
            }

            if (_shotLive && _shotCount > 0 && _lastKicker != null && p.Team != _lastKicker.Team && !p.IsKeeper)
            {
                _shots[_shotCount - 1].Blocked = true;
            }

            if (_shotLive && _shotOnTargetCounted && _lastKicker != null && p.Team != _lastKicker.Team && !p.IsKeeper)
            {
                // Un defensor de campo bloquea el remate: no fue al arco (ese es el criterio de las estadísticas oficiales).
                _shotOnTargetCounted = false;
                _lastKicker.Stats.ShotsOnTarget--;
                Teams[_lastKicker.Team].Stats.ShotsOnTarget--;
                if (_shotCount > 0)
                {
                    _shots[_shotCount - 1].OnTarget = false;
                }
            }

            if (_offsideActive)
            {
                if (p.Team == _offsideTeam && p != _lastKicker && _offsideFlag[p.Index])
                {
                    _offsideActive = false;
                    _passActive = false;
                    CallOffside(p);
                    return true;
                }

                if (p.Team == _offsideTeam || deliberate)
                {
                    _offsideActive = false;
                }
            }

            if (_passActive)
            {
                _passActive = false;
                if (p.Team == _passTeam && p != _lastKicker && clean)
                {
                    Teams[_passTeam].Stats.PassesCompleted++;
                    if (_lastKicker != null && _lastKicker.Team == p.Team)
                    {
                        _lastKicker.Stats.PassesCompleted++;
                        Teams[p.Team].LastPasser = _lastKicker;
                        Teams[p.Team].LastReceiver = p;
                    }
                }
                else if (p.Team != _passTeam)
                {
                    Teams[_passTeam].Stats.PassesIntercepted++;
                }
            }

            LastToucher = p;
            _crossLive = false;
            _backpassTeam = -1;
            _saveRolled = false;
            _shotLive = false;
            _volleyRolled = false;
            _beatenKeeper = null;
            return false;
        }

        private void UpdateKeepers()
        {
            PlayerConfig c = Config.Player;
            for (int t = 0; t < 2; t++)
            {
                MatchPlayer keeper = Teams[t].Players[0];
                if (!keeper.IsKeeper || keeper.SentOff || _saveRolled || Owner != null || LastToucher == null || LastToucher.Team == t || KeeperAway(keeper))
                {
                    continue;
                }

                float speed = Ball.Vel.Length;
                if (speed < Config.Tuning.SaveMinBallSpeed)
                {
                    continue;
                }

                var centre = new Vec3(keeper.Pos.X, keeper.Pos.Y, c.KeeperReachHeight);
                float skill = (keeper.Skill(AttributeId.Reflexes) + keeper.Skill(AttributeId.Handling)
                               + keeper.Skill(AttributeId.GoalkeeperPositioning)) / 3f;
                float time = ShotDistanceForKeeper() / MathF.Max(speed, 1f);
                float comfort = MathUtil.Clamp01((time - c.KeeperComfortTime) / c.KeeperComfortRange);
                float reach = (c.KeeperBaseReach + c.KeeperExtraReach * keeper.Skill(AttributeId.Reflexes)) * (1f + c.KeeperComfortReach * comfort);
                float distance = Vec3.Distance(Ball.Pos, centre);
                if (distance <= reach)
                {
                    _saveRolled = true;
                    // Lo lejos del cuerpo se mide contra todo el cuerpo (del suelo a las manos en alto), no contra un punto:
                    // un remate rasante directo al arquero es un tiro «al cuerpo», no uno colocado.
                    // Se mide por dónde va a pasar el balón al cruzar la posición del arquero (al tirar la atajada el balón
                    // todavía viene de frente, en el borde de su alcance, y esa distancia no dice nada de la colocación).
                    float lateral = Vec2.Distance(Ball.Pos.Horizontal, keeper.Pos);
                    if (MathF.Abs(Ball.Vel.X) > 0.1f)
                    {
                        float until = (keeper.Pos.X - Ball.Pos.X) / Ball.Vel.X;
                        if (until > 0f)
                        {
                            lateral = MathF.Abs(Ball.Pos.Y + Ball.Vel.Y * until - keeper.Pos.Y);
                        }
                    }

                    float above = MathF.Max(0f, Ball.Pos.Z - 2f * c.KeeperReachHeight);
                    float fromBody = MathF.Sqrt(lateral * lateral + above * above);
                    // Colocación: cuánto tuvo que desplazarse desde donde estaba al patear (la estirada lo acerca al balón,
                    // pero un remate al palo sigue siendo más difícil que uno al centro).
                    float placement = _shotLive ? MathF.Abs(Ball.Pos.Y - _keeperYAtShot) / MathF.Max(Pitch.GoalHalfWidth, 0.1f) : 0f;
                    float edge = MathUtil.Clamp01(MathF.Max(fromBody / reach, placement));
                    AttemptSave(keeper, speed, edge, skill, time);
                }
            }
        }

        /// <summary>Distancia desde la que se pateó el remate en curso (si no hay remate, un valor medio).</summary>
        private float ShotDistanceForKeeper()
        {
            return _shotLive && _shotCount > 0 ? _shots[_shotCount - 1].Distance : Config.Tuning.NoShotDistance;
        }

        /// <summary>
        /// Tirada de atajada según el tiempo que tuvo el arquero (distancia del remate ÷ velocidad): con poco tiempo
        /// (mano a mano, remate potente en el área) pesan la urgencia y lo lejos del cuerpo que pasa (pegado al palo); con
        /// mucho tiempo (remate lejano o lento) llega cómodo. También cuentan su nivel y la velocidad del balón.
        /// </summary>
        private void AttemptSave(MatchPlayer keeper, float speed, float edgeFraction, float skill, float time)
        {
            PlayerConfig c = Config.Player;
            float urgency = MathUtil.Clamp01(c.KeeperReactionTime / MathF.Max(time, 0.01f));
            float comfort = MathUtil.Clamp01((time - c.KeeperComfortTime) / c.KeeperComfortRange);
            float chance = c.KeeperSaveBase + c.KeeperSaveSkillSpread * (skill - 0.5f) * 2f
                           - c.KeeperSaveSpeedPenalty * MathF.Max(0f, speed - c.KeeperSaveSpeedRef)
                           - c.KeeperSaveEdgePenalty * edgeFraction * urgency
                           - c.KeeperUrgencyPenalty * urgency * (c.KeeperUrgencyBodyShare + (1f - c.KeeperUrgencyBodyShare) * edgeFraction)
                           + c.KeeperComfortBonus * comfort;
            chance = MathUtil.Clamp(chance, Config.Tuning.MinSaveChance, Config.Tuning.MaxSaveChance);
            if (_rng.NextFloat() >= chance)
            {
                _beatenKeeper = keeper;
                return;
            }

            if (_shootout != null)
            {
                keeper.Action = PlayerAction.Dive;
                keeper.ActionDisplayTimer = Config.Tuning.ActionDisplay;
                keeper.DiveHeight = Ball.Pos.Z;
                Ball.Vel = new Vec3(Ball.Vel.X * Config.Tuning.ParryRetainFactor * 0.25f, Ball.Vel.Y * 0.25f, 0f); // el penal atajado queda en las manos del arquero
                ResolveShootoutKick(false, Ball.Pos.Horizontal);
                return;
            }

            if (_shotLive)
            {
                Teams[keeper.Team].Stats.Saves++;
                keeper.Stats.Saves++;
                CountShotOnTarget(); // si salió desviado y lo ataja igual, también fue al arco
                AddEvent(MatchEventType.Save, keeper.Team, keeper.Index, Ball.Pos.Horizontal);
            }
            keeper.Action = PlayerAction.Dive;
            keeper.ActionDisplayTimer = Config.Tuning.ActionDisplay;
            keeper.DiveHeight = Ball.Pos.Z;

            float handling = keeper.Skill(AttributeId.Handling);
            if (speed <= c.KeeperCatchMaxSpeed * (0.8f + 0.4f * handling) && Ball.Pos.Z < Config.Tuning.CatchHeight)
            {
                GainPossession(keeper);
                return;
            }

            float end = Teams[keeper.Team].DefendedEnd;
            if (_rng.NextFloat() < Config.Tuning.ParryOverBarChance && TryParryOverTheBar(end, out Vec3 overTheBar))
            {
                // Desvía por encima del larguero: el balón sale por la línea de fondo y es córner.
                Ball.Vel = overTheBar;
                Ball.Spin = 0f;
                OnTouch(keeper, false);
                keeper.KickTimer = Config.Tuning.BlockLockout;
                return;
            }

            if (_rng.NextFloat() < c.ParryAroundPostChance && TryParryAroundThePost(end, speed, out Vec3 aroundThePost))
            {
                // Remate esquinado: lo saca junto al palo y es córner.
                Ball.Vel = aroundThePost;
                Ball.Spin = 0f;
                OnTouch(keeper, false);
                keeper.KickTimer = Config.Tuning.BlockLockout;
                return;
            }

            float lateral = _rng.NextGaussian(0f, Config.Tuning.ParryLateralSpeed);
            Ball.Vel = new Vec3(-end * speed * Config.Tuning.ParryRetainFactor, lateral, Config.Tuning.ParryLift * _rng.NextFloat());
            Ball.Spin = 0f;
            OnTouch(keeper, false);
            keeper.KickTimer = Config.Tuning.BlockLockout;
        }

        /// <summary>
        /// Busca un manotazo que pase el balón por encima del larguero: debe estar por encima del travesaño mientras cruza la
        /// línea y caer detrás de ella. Devuelve false si desde donde está el balón no es posible (por ejemplo, pegado a la
        /// línea y a media altura): entonces el arquero lo desvía hacia el campo.
        /// </summary>
        private bool TryParryOverTheBar(float end, out Vec3 velocity)
        {
            BallConfig b = Config.Ball;
            PlayerConfig c = Config.Player;
            float g = b.Gravity;
            float toLine = Pitch.HalfLength - end * Ball.Pos.X;
            float contact = b.Radius + Config.Pitch.PostRadius;
            float height = Config.Pitch.GoalHeight + contact + c.ParryBarMargin - Ball.Pos.Z; // altura a superar
            for (float lift = c.ParryOverBarLift; lift <= c.ParryOverBarMaxLift; lift += Config.Tuning.ParryLiftStep)
            {
                float disc = lift * lift - 2f * g * height;
                if (disc < 0f)
                {
                    continue;
                }

                float root = MathF.Sqrt(disc);
                float up = height <= 0f ? 0f : (lift - root) / g;   // momento en que supera la altura del larguero
                float down = (lift + root) / g;                    // momento en que vuelve a bajar de ella
                float fastest = (toLine + contact + c.ParryLineMargin) / down; // debe pasar la línea antes de bajar
                float slowest = up > 0f ? MathF.Max(0f, toLine - contact) / up : float.MaxValue; // y no llegar antes de subir
                if (fastest <= slowest)
                {
                    float forward = MathF.Min(MathF.Max(c.ParryOverBarForward, fastest), slowest);
                    velocity = new Vec3(end * forward, 0f, lift);
                    return true;
                }
            }

            velocity = Vec3.Zero;
            return false;
        }

        /// <summary>
        /// Busca un manotazo que saque el balón por fuera del palo más cercano. Solo vale para remates esquinados: si habría
        /// que torcer demasiado la trayectoria (balón al medio o pegado a la línea) devuelve false.
        /// </summary>
        private bool TryParryAroundThePost(float end, float speed, out Vec3 velocity)
        {
            PlayerConfig c = Config.Player;
            velocity = Vec3.Zero;
            float toLine = Pitch.HalfLength - end * Ball.Pos.X;
            float side = Ball.Pos.Y >= 0f ? 1f : -1f;
            float toPost = Pitch.GoalHalfWidth + Config.Ball.Radius + Config.Pitch.PostRadius + c.ParryPostMargin - MathF.Abs(Ball.Pos.Y);
            if (toLine <= 0f || toPost > toLine * c.ParryPostMaxSlope)
            {
                return false;
            }

            var direction = new Vec2(end * toLine, side * MathF.Max(toPost, 0f)).Normalized;
            float pace = speed * c.ParryPostRetain;
            velocity = new Vec3(direction.X * pace, direction.Y * pace, 0f);
            return true;
        }

        private MatchPlayer _cutTracked;

        /// <summary>Detecta los recortes del poseedor: un giro brusco a velocidad deja atrás por un instante al defensor.</summary>
        private void TrackDribbleCut(float dt)
        {
            MatchPlayer o = Owner;
            RulesConfig rules = Config.Rules;
            if (o == null)
            {
                _cutTracked = null;
                return;
            }

            if (o != _cutTracked)
            {
                _cutTracked = o;
                o.HeadingSample = o.Heading;
                o.CutSampleTimer = rules.CutSampleInterval;
                o.CutTimer = 0f;
                return;
            }

            o.CutTimer = MathF.Max(0f, o.CutTimer - dt);
            o.CutSampleTimer -= dt;
            if (o.CutSampleTimer > 0f)
            {
                return;
            }

            float turn = MathF.Abs(MathUtil.AngleDiff(o.Heading, o.HeadingSample));
            if (turn >= rules.CutAngleDeg * MathUtil.Deg2Rad && o.Speed >= rules.CutMinSpeed)
            {
                o.CutTimer = rules.CutWindow;
            }

            o.HeadingSample = o.Heading;
            o.CutSampleTimer = rules.CutSampleInterval;
        }

        /// <summary>Probabilidad de que <paramref name="tackler"/> le gane el balón a <paramref name="owner"/> desde donde está ahora.</summary>
        private float ContextTackleChance(MatchPlayer tackler, MatchPlayer owner, out bool fromBehind) =>
            ContextTackleChance(tackler, owner, out fromBehind, out _);

        private float ContextTackleChance(MatchPlayer tackler, MatchPlayer owner, out bool fromBehind, out bool fromFront)
        {
            RulesConfig rules = Config.Rules;
            Vec2 toOwner = (owner.Pos - tackler.Pos).Normalized;
            float facing = Vec2.Dot(Vec2.FromAngle(tackler.Heading), toOwner);
            float front = -Vec2.Dot(Vec2.FromAngle(owner.Heading), toOwner);
            float cut = rules.CutWindow > 0f ? owner.CutTimer / rules.CutWindow : 0f;
            fromBehind = Rules.IsFromBehind(rules, front);
            fromFront = front >= rules.FrontThreshold && facing >= rules.FrontThreshold;
            return Rules.TackleWinChance(rules, tackler.Skill(AttributeId.Tackling), owner.Skill(AttributeId.Dribbling), facing, front, cut);
        }

        private void ResolveTackles()
        {
            MatchPlayer owner = Owner;
            if (owner == null || KeeperHolding(owner))
            {
                return;
            }

            RulesConfig rules = Config.Rules;
            for (int i = 0; i < Players.Length; i++)
            {
                MatchPlayer p = Players[i];
                if (p.Team == owner.Team || p.SentOff || !p.WantsTackle || p.TackleTimer > 0f)
                {
                    continue;
                }

                bool human = Teams[p.Team].IsHuman && Teams[p.Team].Controlled == p;
                if (Vec2.Distance(p.Pos, owner.Pos) > (human ? rules.HumanTackleRange : rules.TackleRange))
                {
                    continue;
                }

                p.TackleTimer = human ? rules.HumanTackleCooldown : rules.TackleCooldown;
                p.WantsTackle = false;
                p.TackleWindow = 0f;
                p.Action = PlayerAction.Tackle;
                p.ActionDisplayTimer = Config.Tuning.ActionDisplay;

                Teams[p.Team].Stats.Tackles++;
                p.Stats.Tackles++;
                float tackling = p.Skill(AttributeId.Tackling);
                float winChance = ContextTackleChance(p, owner, out bool behind, out bool front) * OwnerEvasionScale(owner, p) + (human ? rules.HumanTackleBonus : 0f) + CrowdTackle(p);
                // De frente y mirando al balón es una entrada limpia casi siempre; por detrás, falta fácil.
                float foulChance = Rules.FoulChance(rules, tackling, p.Skill(AttributeId.Aggression)) * RivalryFouls(p)
                                   * (behind ? rules.StandingBehindFoulMultiplier : front ? rules.FrontTackleFoulMultiplier : 1f) * HumanFouls(p);
                TackleOutcome outcome = Rules.ResolveTackle(_rng.NextFloat(), _rng.NextFloat(), foulChance, winChance);

                if (outcome == TackleOutcome.Foul)
                {
                    CommitFoul(p, owner);
                    return;
                }

                if (outcome == TackleOutcome.Won)
                {
                    Teams[p.Team].Stats.TacklesWon++;
                    p.Stats.TacklesWon++;
                    WinBall(p, owner);
                    return;
                }
            }
        }

        /// <summary>Empieza una barrida en la dirección en la que mira el jugador.</summary>
        private void StartSlide(MatchPlayer p)
        {
            if (p.SlideTimer > 0f || p.RecoverTimer > 0f || Owner == p)
            {
                return;
            }

            p.SlideTimer = Config.Rules.SlideDuration;
            p.SlideResolved = false;
            p.Speed = MathF.Max(p.Speed, Config.Rules.SlideSpeed);
            p.WantsTackle = false;
            p.Action = PlayerAction.Slide;
            p.ActionDisplayTimer = Config.Rules.SlideDuration + Config.Rules.SlideRecovery;
        }

        private void SlideStep(MatchPlayer p, float dt)
        {
            p.Speed = MathF.Max(0f, p.Speed - Config.Rules.SlideDeceleration * dt);
            p.Pos += Vec2.FromAngle(p.Heading) * (p.Speed * dt);
        }

        /// <summary>Resuelve las barridas en curso: contra el poseedor rival o contra un balón suelto al alcance.</summary>
        private void ResolveSlides()
        {
            RulesConfig rules = Config.Rules;
            for (int i = 0; i < Players.Length; i++)
            {
                MatchPlayer p = Players[i];
                if (p.SentOff || p.SlideTimer <= 0f || p.SlideResolved)
                {
                    continue;
                }

                MatchPlayer owner = Owner;
                if (owner != null && owner.Team != p.Team && !KeeperHolding(owner))
                {
                    if (Vec2.Distance(p.Pos, owner.Pos) > rules.SlideReach)
                    {
                        continue;
                    }

                    p.SlideResolved = true;
                    Teams[p.Team].Stats.Tackles++;
                    p.Stats.Tackles++;
                    float win = MathUtil.Clamp(ContextTackleChance(p, owner, out bool fromBehind) * OwnerEvasionScale(owner, p) + rules.SlideWinBonus, 0f, 0.95f);
                    float foul = Rules.FoulChance(rules, p.Skill(AttributeId.Tackling), p.Skill(AttributeId.Aggression)) * RivalryFouls(p)
                                 * rules.SlideFoulMultiplier * (fromBehind ? rules.BehindFoulMultiplier : 1f) * HumanFouls(p);
                    TackleOutcome outcome = Rules.ResolveTackle(_rng.NextFloat(), _rng.NextFloat(), foul, win);
                    if (outcome == TackleOutcome.Foul)
                    {
                        CommitFoul(p, owner);
                        return;
                    }

                    if (outcome == TackleOutcome.Won)
                    {
                        Teams[p.Team].Stats.TacklesWon++;
                        p.Stats.TacklesWon++;
                        Owner = null;
                        owner.KickTimer = Config.Tuning.DispossessedLockout;
                        KnockBall(p);
                        return;
                    }

                    continue;
                }

                if (owner == null && Ball.Pos.Z < Config.Tuning.CatchHeight * 0.2f && Vec2.Distance(p.Pos, Ball.Pos.Horizontal) <= rules.SlideReach * 0.8f)
                {
                    p.SlideResolved = true;
                    KnockBall(p);
                    if (Phase != MatchPhase.Playing)
                    {
                        return;
                    }
                }
            }
        }

        /// <summary>El jugador que barre toca el balón y lo manda hacia donde se desliza.</summary>
        private void KnockBall(MatchPlayer p)
        {
            if (OnTouch(p, true))
            {
                return;
            }

            Vec2 direction = Vec2.FromAngle(p.Heading).Rotated(_rng.NextGaussian(0f, Config.Player.DeflectionNoise * 0.5f));
            float speed = Config.Rules.SlideKnockSpeed;
            Ball.Vel = new Vec3(direction.X * speed, direction.Y * speed, 0f);
            Ball.Pos = new Vec3(Ball.Pos.X, Ball.Pos.Y, 0f);
            p.KickTimer = Config.Tuning.BlockLockout;
        }

        private void WinBall(MatchPlayer tackler, MatchPlayer victim)
        {
            Owner = null;
            victim.KickTimer = Config.Tuning.DispossessedLockout;
            if (_rng.NextFloat() < Config.Tuning.TackleKeepChance)
            {
                GainPossession(tackler);
                return;
            }

            if (OnTouch(tackler, true))
            {
                return;
            }

            Vec2 away = (victim.Pos - tackler.Pos).Normalized;
            if (away.LengthSquared < MathUtil.Epsilon)
            {
                away = new Vec2(1f, 0f);
            }

            Vec2 direction = away.Rotated(_rng.NextGaussian(0f, Config.Player.DeflectionNoise));
            Ball.Vel = new Vec3(direction.X * Config.Tuning.TackleKnockSpeed, direction.Y * Config.Tuning.TackleKnockSpeed, 0f);
            Ball.Pos = new Vec3(Ball.Pos.X, Ball.Pos.Y, 0f);
        }

        private void CommitFoul(MatchPlayer fouler, MatchPlayer victim)
        {
            if (_practiceOn)
            {
                return; // en la práctica no se cobran faltas
            }

            TeamState team = Teams[fouler.Team];
            team.Stats.Fouls++;
            fouler.Stats.Fouls++;
            Vec2 at = victim.Pos;
            AddEvent(MatchEventType.Foul, fouler.Team, fouler.Index, at);
            Restart restart = Rules.Foul(Pitch, at, victim.Team, team.DefendedEnd);
            bool hold = restart.Kind != RestartKind.Penalty; // en un penal todos se van del área: reaccionan un instante, pero no se quedan quietos

            CardResult card = Rules.DecideCard(_rng.NextFloat(), fouler.Skill(AttributeId.Aggression), fouler.Yellows, Config.Rules);
            if (fouler.IsKeeper && (card == CardResult.Red || card == CardResult.SecondYellow))
            {
                card = CardResult.Yellow; // Sin sustitutos en esta fase: el portero nunca se expulsa.
            }

            React(fouler, PlayerAction.Protest, Config.Moves.FoulReactionSeconds, hold); // el que la comete reclama
            if (card == CardResult.Yellow || card == CardResult.SecondYellow)
            {
                React(fouler, PlayerAction.Protest, Config.Moves.CardProtestSeconds, hold); // y el amonestado protesta más
                fouler.Yellows++;
                fouler.Stats.Yellows++;
                team.Stats.Yellows++;
                AddEvent(MatchEventType.YellowCard, fouler.Team, fouler.Index, at);
            }

            if (card == CardResult.Red || card == CardResult.SecondYellow)
            {
                SendOff(fouler, at);
            }

            bool advantage = restart.Kind != RestartKind.Penalty && ShouldPlayAdvantage(victim, fouler, at);
            if (!advantage)
            {
                React(victim, PlayerAction.Hurt, Config.Moves.FoulReactionSeconds, hold); // el que la recibe sufre (si sigue la jugada, no)
            }

            if (advantage)
            {
                // Ley de la ventaja: el árbitro deja seguir; si el beneficiado pierde el balón enseguida, se cobra la falta.
                _advantageRestart = restart;
                _advantageTeam = victim.Team;
                _advantageTimer = Config.Moves.AdvantageSeconds;
                AddEvent(MatchEventType.Advantage, victim.Team, victim.Index, at);
                return;
            }

            StartSetPiece(restart);
        }

        /// <summary>Un jugador reacciona a una falta o tarjeta: muestra la acción y se queda quieto durante la pelota parada.</summary>
        private void React(MatchPlayer p, PlayerAction action, float seconds, bool hold)
        {
            if (p.SentOff)
            {
                return;
            }

            p.Action = action;
            p.ActionDisplayTimer = MathF.Max(p.ActionDisplayTimer, seconds);
            if (hold)
            {
                p.ReactTimer = MathF.Max(p.ReactTimer, seconds);
            }
        }

        private Restart _advantageRestart;
        private int _advantageTeam = -1;
        private float _advantageTimer;

        private bool ShouldPlayAdvantage(MatchPlayer victim, MatchPlayer fouler, Vec2 at)
        {
            MovesConfig m = Config.Moves;
            if (Owner != victim || victim.SentOff)
            {
                return false;
            }

            float progress = Pitch.Progress(Teams[victim.Team].AttackDirection, at.X);
            if (progress < m.AdvantageMinProgress)
            {
                return false;
            }

            // La ventaja es real si, sin contar a quien cometió la falta, ningún rival le está encima.
            float nearest = float.MaxValue;
            for (int i = 0; i < Players.Length; i++)
            {
                MatchPlayer o = Players[i];
                if (o.Team != victim.Team && o != fouler && !o.SentOff)
                {
                    nearest = MathF.Min(nearest, Vec2.Distance(o.Pos, victim.Pos));
                }
            }

            return nearest >= m.AdvantageFreeDistance;
        }

        /// <summary>Si hay una ventaja en curso: la falta se cobra en cuanto el beneficiado pierde el balón; si pasa el tiempo, sigue el juego.</summary>
        private void UpdateAdvantage(float dt)
        {
            if (_advantageTeam < 0)
            {
                return;
            }

            _advantageTimer -= dt;
            bool lost = Owner != null && Owner.Team != _advantageTeam;
            if (_shotLive && _lastKicker != null && _lastKicker.Team == _advantageTeam)
            {
                _advantageTeam = -1; // el beneficiado ya tiró a puerta: la jugada terminó y no se cobra después
                return;
            }

            if (lost)
            {
                Restart restart = _advantageRestart;
                _advantageTeam = -1;
                StartSetPiece(restart);
            }
            else if (_advantageTimer <= 0f)
            {
                _advantageTeam = -1;
            }
        }

        internal void SendOff(MatchPlayer p, Vec2 at)
        {
            p.SentOff = true;
            p.MinuteOff = PlayedMinute;
            p.Stats.Reds++;
            Teams[p.Team].Stats.Reds++;
            DropPendingSubstitution(p);
            AddEvent(MatchEventType.RedCard, p.Team, p.Index, at);
            if (Teams[p.Team].Controlled == p)
            {
                Teams[p.Team].Controlled = null;
            }
        }

        /// <summary>
        /// Cancha cerrada: el balón rebota en las paredes de las bandas y del fondo; solo sale por la boca de la portería
        /// (gol). Se comprueba antes de los límites, así nunca hay saques de banda, de esquina ni de puerta.
        /// </summary>
        private void BounceOffWalls()
        {
            PitchConfig c = Config.Pitch;
            if (!c.Walls)
            {
                return;
            }

            float r = Config.Ball.Radius;
            Vec3 pos = Ball.Pos;
            Vec3 vel = Ball.Vel;
            bool bounced = false;
            float sideLimit = Pitch.HalfWidth - r;
            if (MathF.Abs(pos.Y) > sideLimit)
            {
                float sign = MathF.Sign(pos.Y);
                pos = new Vec3(pos.X, sign * sideLimit, pos.Z);
                if (vel.Y * sign > 0f)
                {
                    vel = new Vec3(vel.X, -vel.Y * c.WallRestitution, vel.Z);
                }

                bounced = true;
            }

            float endLimit = Pitch.HalfLength - r;
            bool inMouth = MathF.Abs(pos.Y) < Pitch.GoalHalfWidth - r && pos.Z < Pitch.GoalHeight - r;
            if (MathF.Abs(pos.X) > endLimit && !inMouth)
            {
                float sign = MathF.Sign(pos.X);
                pos = new Vec3(sign * endLimit, pos.Y, pos.Z);
                if (vel.X * sign > 0f)
                {
                    vel = new Vec3(-vel.X * c.WallRestitution, vel.Y, vel.Z);
                }

                bounced = true;
            }

            if (!bounced)
            {
                return;
            }

            Ball.Pos = pos;
            Ball.Vel = vel;
            if (Owner != null)
            {
                // Conduciendo contra la pared: el balón queda pegado a ella y el jugador lo sigue teniendo.
                Ball.Vel = Vec3.Zero;
            }

            _prevBallPos = pos; // el rebote no cuenta como cruce de línea
        }

        private void CheckBoundaries()
        {
            BoundaryResult r = Rules.CheckBoundary(Pitch, _prevBallPos, Ball.Pos, Config.Ball.Radius);
            if (r.Kind == BoundaryKind.None)
            {
                return;
            }

            int lastTeam = LastToucher != null ? LastToucher.Team : 0;
            switch (r.Kind)
            {
                case BoundaryKind.Goal:
                    ScoreGoal(r.EndSign, r.Exit);
                    break;
                case BoundaryKind.Touchline:
                    StartSetPiece(Rules.ThrowIn(Pitch, r.Exit, lastTeam, 1f));
                    break;
                case BoundaryKind.GoalLine:
                    int defending = Teams[0].AttackDirection == -r.EndSign ? 0 : 1;
                    StartSetPiece(Rules.GoalLineOut(Pitch, r.EndSign, r.Exit, lastTeam, defending));
                    break;
            }
        }

        /// <summary>
        /// Autor del gol: el último que tocó el balón si es del equipo que marca. Si lo último fue un rebote o una parada de un
        /// rival, el gol es del último atacante que pateó; solo es en contra si el rival lo metió con un golpeo propio.
        /// </summary>
        private int ScorerIndex(int scoring)
        {
            MatchPlayer last = LastToucher;
            if (last == null)
            {
                return -1;
            }

            if (last.Team == scoring || last == _lastKicker)
            {
                return last.Index;
            }

            MatchPlayer attacker = _lastKickerOfTeam[scoring];
            return attacker != null ? attacker.Index : last.Index;
        }

        private void ScoreGoal(float endSign, Vec2 at)
        {
            if (_shootout != null)
            {
                ResolveShootoutKick(true, at); // un gol de la tanda no suma al marcador del partido
                return;
            }

            int scoring = Teams[0].AttackDirection == endSign ? 0 : 1;
            if (_practiceOn && scoring != PracticeUserTeam)
            {
                MissPracticeAttempt(); // la metió en el arco vacío de atrás: no cuenta
                return;
            }

            Teams[scoring].Stats.Goals++;
            if (_shotLive)
            {
                CountShotOnTarget();
                if (_shotCount > 0)
                {
                    _shots[_shotCount - 1].Goal = true;
                }
            }

            _offsideActive = false;
            int scorer = ScorerIndex(scoring);
            CreditGoal(scoring, scorer);
            _celebrator = scorer >= 0 && Players[scorer].Team == scoring ? Players[scorer] : null;
            _dejected = scorer >= 0 && Players[scorer].Team != scoring ? Players[scorer] : null;
            AddEvent(MatchEventType.Goal, scoring, scorer, at);
            Owner = null;
            _passActive = false;
            _shotLive = false;
            Phase = MatchPhase.GoalPause;
            BeginCelebration(scoring);
            _phaseTimer = _celebration.Seconds;
            _kickoffTeam = 1 - scoring;
            _taker = null;
            _restart = new Restart(RestartKind.KickOff, _kickoffTeam, Vec2.Zero);
            _planTimer = 0f;
            if (_practiceOn)
            {
                CountPracticeGoal();
            }
        }

        private MatchPlayer _celebrator, _dejected;

        /// <summary>Jugador que hizo un gol en contra (se queda quieto, abatido, durante la pausa), o null.</summary>
        public MatchPlayer Dejected => Phase == MatchPhase.GoalPause ? _dejected : null;

        /// <summary>Jugador que festeja el último gol (corre hacia el banderín más cercano durante la pausa), o null.</summary>
        public MatchPlayer Celebrator => Phase == MatchPhase.GoalPause ? _celebrator : null;

        private void TickGoalPause(float dt)
        {
            TickTimers(dt);
            _planTimer -= dt;
            if (_planTimer <= 0f)
            {
                _planTimer = Config.Ai.DecisionInterval;
                UpdateSetPieceTargets();
            }

            KeepStamina(true);
            MovePlayers(dt);
            KeepStamina(false);
            BallPhysics.Step(Ball, dt, Config.Ball, Pitch);
            TickCelebration(dt);
            float limit = Pitch.HalfLength + Config.Tuning.NetDepth;
            if (MathF.Abs(Ball.Pos.X) > limit)
            {
                Ball.Pos.X = MathF.Sign(Ball.Pos.X) * limit;
                Ball.Vel.X *= -0.1f;
            }

            _phaseTimer -= dt;
            if (_phaseTimer <= 0f)
            {
                if (_shootout != null)
                {
                    AdvanceShootout();
                    return;
                }

                if (_practiceOn)
                {
                    StartPracticeAttempt();
                    return;
                }

                PlaceForKickoff(_kickoffTeam);
            }
        }
    }
}

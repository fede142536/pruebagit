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

            float falling = Ball.Vel.Z;
            BallHit hit = BallPhysics.Step(Ball, dt, Config.Ball, Pitch);
            if (falling < 0f && Ball.Vel.Z > 0f && Conditions.PitchWear > Config.Surface.BadBounceFrom)
            {
                BounceBadly();
            }

            if (hit != BallHit.None)
            {
                AddEvent(MatchEventType.Woodwork, LastToucher != null ? LastToucher.Team : -1,
                    LastToucher != null ? LastToucher.Index : -1, Ball.Pos.Horizontal);
            }

            if (TryWallBlock()) return;

            UpdateKeepers();
            if (Owner == null && Phase == MatchPhase.Playing)
            {
                TryPickup();
            }
        }

        /// <summary>Cancha gastada: el pique sale torcido y más alto o más bajo.</summary>
        private void BounceBadly()
        {
            SurfaceConfig s = Config.Surface;
            float wear = MathUtil.Clamp01(Conditions.PitchWear);
            Vec2 flat = Ball.Vel.Horizontal.Rotated(_rng.NextGaussian(0f, s.BadBounceDeg * wear * MathF.PI / 180f));
            Ball.Vel = new Vec3(flat.X, flat.Y, Ball.Vel.Z * MathF.Max(0f, 1f + (_rng.NextFloat() * 2f - 1f) * s.BadBounceLift * wear));
        }

        /// <summary>El arquero dentro de su área lleva el balón en las manos: no se le puede quitar ni se le escapa.</summary>
        private bool KeeperHolding(MatchPlayer p) => p.IsKeeper && !p.FeetOnly && Pitch.InPenaltyArea(Teams[p.Team].DefendedEnd, p.Pos);

        private float _settleLeft, _settleSeconds;
        private MatchPlayer _settleOwner;
        private Vec3 _settleFrom;
        private Vec2 _settleTo; // dónde estaba el pie

        private void CarryBall(float dt)
        {
            MatchPlayer p = Owner;
            PlayerConfig c = Config.Player;
            if (KeeperHolding(p))
            {
                _handled = p;
                Ball.Pos = HeldBall(p, dt);
                Ball.Vel = new Vec3(p.Velocity.X, p.Velocity.Y, 0f);
                Ball.Spin = 0f;
                return;
            }

            if (_handled == p && !p.FeetOnly)
            {
                LetItDown(p); // salió del área con la pelota en las manos: la tiene que bajar
            }

            float touch = p == _firstTouchPlayer ? MathUtil.Clamp01((_firstTouchUntil - TickCount) * _dt / 0.24f) : 0f;
            Vec2 front = p.Pos + Vec2.FromAngle(p.Heading) * (c.CarryDistance * (1f - touch)) + _firstTouchExit * touch;
            Vec2 velocity = p.Velocity;
            bool settling = _settleLeft > 0f && _settleOwner == p;
            if (Vec2.Distance(settling ? _settleTo : Ball.Pos.Horizontal, front) > c.CarryJump + p.Speed * dt)
            {
                Settle(p, front); // el pie cambió de lugar de golpe: gambeta, giro, choque
            }

            _settleTo = front;

            if (_settleLeft > 0f && _settleOwner == p)
            {
                // Recepción: el balón no salta al pie; baja y se acomoda delante del jugador en una fracción de segundo.
                _settleLeft = MathF.Max(0f, _settleLeft - dt);
                float t = 1f - _settleLeft / _settleSeconds;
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
            else
            {
                rate *= LoneTouchScale(p);
            }

            if (_rng.NextFloat() < rate * dt)
            {
                Vec2 push = Vec2.FromAngle(p.Heading) * c.HeavyTouchSpeed;
                Ball.Vel = new Vec3(velocity.X + push.X, velocity.Y + push.Y, 0f);
                Owner = null;
                p.KickTimer = Config.Tuning.HeavyTouchLockout;
            }
        }

        /// <summary>La pelota va desde donde está hasta el pie: de cerca enseguida, y si estaba alta o lejos, en lo que tarda en llegar.</summary>
        private void Settle(MatchPlayer p, Vec2 foot)
        {
            float far = (Ball.Pos - new Vec3(foot.X, foot.Y, 0f)).Length;
            _settleLeft = _settleSeconds = MathF.Max(Config.Player.ReceptionSettleSeconds, far / Config.Player.ReceptionSettleSpeed);
            _settleFrom = Ball.Pos;
            _settleTo = foot;
            _settleOwner = p;
        }

        private void TryPickup()
        {
            PlayerConfig c = Config.Player;
            Vec2 from = _prevBallPos.Horizontal;
            Vec2 to = Ball.Pos.Horizontal;
            if (_striker != null ? ContinueStrike() : TryAerialDuel() || TryVolley() || TryFirstTime())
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
                if (p.SentOff || p.KickTimer > 0f || p.SlideTimer > 0f || p.RecoverTimer > 0f || p == _beatenKeeper || p == _saver || MustLetGo(p))
                {
                    continue; // un arquero que ya falló la atajada de este tiro no lo vuelve a tocar; el que lo va a atajar lo espera con las manos
                }

                float distance = MathUtil.DistancePointSegment(p.Pos, from, to, out float along);
                if (WallLift(p) > 0f) continue; // se prueba antes con la altura real del cuerpo
                float firstTouch = p.Skill(AttributeId.FirstTouch);
                float radius = p.IsKeeper && !KeeperAway(p) ? c.ControlRadius + Config.Tuning.KeeperHandReach : c.ControlRadius * CutReach(p);
                if (distance > radius && distance < blockerDistance && BlocksPass(p, distance, from))
                {
                    blockerDistance = distance; // no la controla, pero la toca con la punta
                    blocker = p;
                    blockerContact = from + (to - from) * along;
                    continue;
                }

                if (distance > radius && !StretchesForIt(p, distance) || LetsItRun(p, to))
                {
                    continue;
                }

                float maxControl = MaxControlSpeed(p, firstTouch);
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
                    HeavyTouch(best, from, to);
                }
            }
            else if (blocker != null)
            {
                Deflect(blocker, blockerContact);
            }
        }

        /// <summary>Velocidad máxima del balón que puede controlar; el pase de un compañero que espera la persona se amortigua mejor.</summary>
        private float MaxControlSpeed(MatchPlayer p, float firstTouch)
        {
            PlayerConfig c = Config.Player;
            float speed = c.ControlMaxBallSpeed * (1f + c.ControlSpeedSpread * (2f * firstTouch - 1f));
            return _passActive && _passTarget == p && Teams[p.Team].IsHuman && Teams[p.Team].Controlled == p ? speed * Config.Reception.PassSpeed : speed;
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
            float maxControl = MaxControlSpeed(p, firstTouch);
            float relative = MathUtil.Clamp01(ballSpeed / MathF.Max(maxControl, 0.1f));
            TeamState team = Teams[p.Team];
            float difficulty = team.IsHuman && team.Controlled == p ? team.Difficulty.PlayerErrorScale : team.Difficulty.PassErrorScale;
            float chance = c.MiscontrolChance * relative * relative * (1f - c.MiscontrolSkillWeight * firstTouch) * difficulty * FeedError(p);
            bool pressed = NearestOpponentDistance(p.Pos, p.Team) < c.MiscontrolPressureRange;
            if (CanDirectTouch(p))
                chance *= DirectedTouchError(p, pressed);

            if (pressed)
            {
                chance *= 1f + c.MiscontrolPressureWeight;
            }
            else if (team.IsHuman && team.Controlled == p)
            {
                chance *= Config.Reception.FreeTouchError; // solo y maneja la persona: casi nunca se le va
            }

            return _rng.NextFloat() < chance;
        }

        /// <summary>Mal control: el balón sigue hacia delante, más lento y algo desviado; nadie lo tiene.</summary>
        private void HeavyTouch(MatchPlayer p, Vec2 from, Vec2 to)
        {
            if (OnTouch(p, true, false))
            {
                return;
            }

            PlayerConfig c = Config.Player;
            Vec2 velocity = Ball.Vel.Horizontal.Rotated(_rng.NextGaussian(0f, c.MiscontrolNoise)) * c.MiscontrolSpeedFactor;
            MathUtil.DistancePointSegment(p.Pos, from, to, out float along);
            Vec2 contact = from + (to - from) * along; // se le va desde donde la tocó y a la altura que venía
            Ball.Pos = new Vec3(contact.X, contact.Y, Ball.Pos.Z);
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
                _coverAfterLoss[losers.Index] = TickCount + (long)(0.45f / _dt);
                losers.CounterPressTimer = Config.Ai.CounterPressSeconds;
                CancelBreak(losers);
                _planTimer = 0f; // reorganiza la presión y las coberturas en el siguiente paso
                losers.LastPasser = losers.LastReceiver = null; // perder el balón anula la asistencia pendiente
            }

            _ballTeam = team;
        }

        private void GainPossession(MatchPlayer p)
        {
            bool directed = CanDirectTouch(p);
            _firstTouchPlayer = null;
            bool backpass = p.IsKeeper && Config.Rules.BackpassRule && _shootout == null && _backpassTeam == p.Team;
            if (OnTouch(p, true))
            {
                return;
            }

            _releaseLeft = 0f;
            p.FeetOnly = backpass || (_handled == p && p.IsKeeper); // pase atrás de un compañero, o ya la había soltado y no la tocó nadie más: nada de manos

            _feetDecided = false;
            _dropAsked = null;
            _pastFor = null;
            CountPossessionChange(p);
            float heightAtTouch = Ball.Pos.Z;
            Owner = p;
            _holder = null;
            _boxOwner = null;
            if (KeeperHolding(p))
            {
                p.HandsTimer = Config.Saves.GatherSeconds; // se la lleva al pecho: no le aparece en las manos
            }
            else
            {
                Settle(p, DirectFirstTouch(p, directed));
            }

            Ball.Vel = Vec3.Zero;
            Ball.Spin = 0f;
            p.ActionTimer = Teams[p.Team].IsHuman && !p.IsKeeper ? Config.FirstTime.ControlDelay : Config.Player.ControlDelay; // la persona patea en cuanto lo pide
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
            StartSettling(p);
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
            if (p != _handled)
            {
                _handled = null;
            }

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
                if (!_shots[_shotCount - 1].Blocked)
                {
                    p.Stats.Blocks++; // el mismo remate puede pegar en varias piernas: cuenta la primera
                }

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
                if (p.Team == _offsideTeam && p != _offsideKicker && _offsideFlag[p.Index])
                {
                    _offsideActive = false;
                    _passActive = false;
                    CallOffside(p);
                    return true;
                }

                if (p.Team != _offsideTeam && !clean && ChallengedOffside(p))
                {
                    return true;
                }

                if (p.Team == _offsideTeam && p != _offsideKicker)
                {
                    NoteFineOffside(p);
                }

                if (p.Team == _offsideTeam || deliberate)
                {
                    _offsideActive = false;
                }
            }

            if (!clean && !_offsideActive)
            {
                JudgeOffside(p); // le rebotó o se le fue: es otro toque, y sus compañeros se miden de nuevo
            }

            if (deliberate && p.Team != _lineTeam)
            {
                _lineTeam = -1; // el rival jugó la pelota: lo que venga después es otra jugada para el VAR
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
                    p.Stats.Interceptions++;
                }
            }

            LastToucher = p;
            _crossLive = false;
            _striker = null;
            _backpassTeam = -1;
            ForgetSave();
            _shotLive = false;
            _volleyRolled = false;
            return false;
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
            float tackle = TackleSkill(tackler);
            if (FullSided && fromFront && tackler.Style == PlayingStyle.Stopper) tackle = MathUtil.Clamp01(tackle + 0.09f);
            return Rules.TackleWinChance(rules, tackle, owner.Skill(AttributeId.Dribbling), facing, front, cut);
        }

        /// <summary>Con qué disputa: el arquero sale a los pies con las manos, no con el quite de un defensor.</summary>
        private static float TackleSkill(MatchPlayer p) =>
            p.IsKeeper ? 0.5f * (p.Skill(AttributeId.Handling) + p.Skill(AttributeId.GoalkeeperPositioning)) : p.Skill(AttributeId.Tackling);

        private void ResolveTackles()
        {
            MatchPlayer owner = Owner;
            if (owner == null || KeeperHolding(owner))
            {
                return;
            }

            if (owner != _pestered)
            {
                _pestered = owner;
                _pesterTries = 0;
            }

            RulesConfig rules = Config.Rules;
            for (int i = 0; i < Players.Length; i++)
            {
                MatchPlayer p = Players[i];
                if (p.Team == owner.Team || p.SentOff || !p.WantsTackle || p.TackleTimer > 0f)
                {
                    continue;
                }

                bool human = OnHumanOrders(p);
                if (Vec2.Distance(p.Pos, owner.Pos) > (human ? rules.HumanTackleRange : rules.TackleRange))
                {
                    continue;
                }

                bool handled = Handles(p);
                bool byFoot = handled && FullSided && !p.IsKeeper && p.TackleWindow > 0f;
                float contact = byFoot ? StandingContact(p, owner) : 1f;
                if (byFoot && contact <= 0f && p.TackleWindow > _dt * 1.1f)
                    continue; // espera a que llegue el botín, dentro de la ventana del toque

                p.TackleTimer = handled ? rules.HumanTackleCooldown : human ? Config.HumanDefence.MateCooldown : rules.TackleCooldown;
                p.WantsTackle = false;
                p.TackleWindow = 0f;
                p.Action = PlayerAction.Tackle;
                p.ActionDisplayTimer = Config.Tuning.ActionDisplay;

                Teams[p.Team].Stats.Tackles++;
                p.Stats.Tackles++;
                float tackling = TackleSkill(p);
                float winChance = ContextTackleChance(p, owner, out bool behind, out bool front) * OwnerEvasionScale(owner, p) * RivalKeepsBall(owner) * DuelScale(p)
                                  * (handled && behind ? Config.HumanDefence.PokeWin : 1f)
                                  + (handled ? rules.HumanTackleBonus + Insistence(p) : human ? Config.HumanDefence.MateBonus : 0f) + CrowdTackle(p) + CrowdBonus();
                // De frente y mirando al balón es una entrada limpia casi siempre; por detrás, falta fácil.
                float foulChance = Rules.FoulChance(rules, tackling, p.Skill(AttributeId.Aggression)) * RivalryFouls(p)
                                   * (behind ? rules.StandingBehindFoulMultiplier : front ? rules.FrontTackleFoulMultiplier : 1f) * HumanFouls(p) * CleanDuel();
                if (byFoot)
                {
                    winChance *= MathUtil.Lerp(0f, 1.45f, contact);
                    foulChance *= MathUtil.Lerp(1.25f, 0.42f, contact);
                }
                TackleOutcome outcome = Rules.ResolveTackle(_rng.NextFloat(), _rng.NextFloat(), Touches(p, owner) ? foulChance : 0f, winChance);

                if (outcome == TackleOutcome.Foul)
                {
                    if (p.IsKeeper)
                    {
                        MissSmother(p);
                    }

                    CommitFoul(p, owner, behind ? FoulKind.StandingBehind : FoulKind.Standing);
                    return;
                }

                if (outcome == TackleOutcome.Won)
                {
                    Teams[p.Team].Stats.TacklesWon++;
                    p.Stats.TacklesWon++;
                    WinBall(p, owner);
                    return;
                }

                if (p.IsKeeper)
                {
                    MissSmother(p);
                }
                else if (handled)
                {
                    Pester(p);
                }
            }
        }

        private float StandingContact(MatchPlayer tackler, MatchPlayer owner)
        {
            Vec2 toBall = Ball.Pos.Horizontal - tackler.Pos;
            float reach = MathF.Max(0.7f, Config.Rules.HumanTackleRange + 0.36f);
            float facing = Vec2.Dot(Vec2.FromAngle(tackler.Heading), toBall.Normalized);
            float distance = toBall.Length;
            if (facing < -0.05f || distance > reach || Ball.Pos.Z > 0.52f) return 0f;
            float clean = MathUtil.Clamp01((reach - distance) / (reach * 0.68f)) * MathUtil.Lerp(0.46f, 1f, MathUtil.Clamp01(facing));
            return IsBehind(tackler, owner) ? clean * 0.62f : clean;
        }

        /// <summary>La entrada de pie llega al cuerpo del rival: está cerca y lo mira. Una pierna al aire o alguien de espaldas no hacen falta.</summary>
        private bool Touches(MatchPlayer p, MatchPlayer owner) =>
            !FullSided || Vec2.Distance(p.Pos, owner.Pos) <= Config.Rules.FoulContact && Vec2.Dot(Vec2.FromAngle(p.Heading), (owner.Pos - p.Pos).Normalized) >= Config.Rules.FoulFacing;

        /// <summary>El arquero se tiró a los pies y no la sacó: queda en el piso, en el lugar, hasta que se levanta.</summary>
        private void MissSmother(MatchPlayer keeper)
        {
            keeper.Speed = 0f;
            keeper.RecoverTimer = Config.Saves.SmotherSeconds;
            keeper.Action = PlayerAction.Rush;
            keeper.ActionDisplayTimer = Config.Saves.SmotherSeconds;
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
            p.Course = p.Heading;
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
                    bool human = Handles(p);
                    Teams[p.Team].Stats.Tackles++;
                    p.Stats.Tackles++;
                    float win = MathUtil.Clamp(ContextTackleChance(p, owner, out bool fromBehind) * OwnerEvasionScale(owner, p) * RivalKeepsBall(owner) * DuelScale(p) + rules.SlideWinBonus
                                               + (human ? Config.HumanDefence.SlideWin + Insistence(p) : 0f) + CrowdBonus(), 0f, 0.95f);
                    float foul = Rules.FoulChance(rules, p.Skill(AttributeId.Tackling), p.Skill(AttributeId.Aggression)) * RivalryFouls(p)
                                 * rules.SlideFoulMultiplier * (fromBehind ? rules.BehindFoulMultiplier : human ? Config.HumanDefence.SlideCleanFoul : 1f) * HumanFouls(p) * CleanDuel();
                    TackleOutcome outcome = Rules.ResolveTackle(_rng.NextFloat(), _rng.NextFloat(), Vec2.Distance(p.Pos, owner.Pos) <= rules.FoulContact ? foul : 0f, win);
                    if (outcome == TackleOutcome.Foul)
                    {
                        CommitFoul(p, owner, fromBehind ? FoulKind.SlideBehind : FoulKind.Slide);
                        return;
                    }

                    if (outcome == TackleOutcome.Won)
                    {
                        Teams[p.Team].Stats.TacklesWon++;
                        p.Stats.TacklesWon++;
                        Owner = null;
                        _scramble = Config.Duel.ScrambleSeconds;
                        if (human)
                        {
                            SlideWins(p, owner);
                            return;
                        }

                        owner.KickTimer = Config.Tuning.DispossessedLockout;
                        KnockBall(p);
                        return;
                    }

                    continue;
                }

                if (owner == null && Ball.Pos.Z < Config.Tuning.CatchHeight * 0.2f && Vec2.Distance(p.Pos, Ball.Pos.Horizontal) <= rules.SlideReach * 0.8f)
                {
                    p.SlideResolved = true;
                    _scramble = Config.Duel.ScrambleSeconds;
                    if (Handles(p))
                    {
                        SlideWins(p);
                    }
                    else
                    {
                        KnockBall(p);
                    }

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
            if (OnTouch(p, false, false)) // estirarse y desviarla no habilita a un adelantado
            {
                return;
            }

            Vec2 direction = Vec2.FromAngle(p.Heading).Rotated(_rng.NextGaussian(0f, Config.Player.DeflectionNoise * 0.5f));
            float speed = Config.Rules.SlideKnockSpeed;
            Ball.Vel = new Vec3(direction.X * speed, direction.Y * speed, 0f);
            p.KickTimer = Config.Tuning.BlockLockout;
        }

        private void WinBall(MatchPlayer tackler, MatchPlayer victim)
        {
            Owner = null;
            victim.KickTimer = Config.Tuning.DispossessedLockout;
            if (_rng.NextFloat() < (Handles(tackler) ? Config.HumanDefence.KeepChance : Config.Tuning.TackleKeepChance))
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
        }

        /// <summary>Saca la tarjeta que corresponda (o ninguna).</summary>
        private void ShowCard(MatchPlayer fouler, CardResult card, Vec2 at, bool hold)
        {
            if (card == CardResult.Yellow || card == CardResult.SecondYellow)
            {
                React(fouler, PlayerAction.Protest, Config.Moves.CardProtestSeconds, hold); // el amonestado protesta más
                fouler.Yellows++;
                fouler.Stats.Yellows++;
                Teams[fouler.Team].Stats.Yellows++;
                AddEvent(MatchEventType.YellowCard, fouler.Team, fouler.Index, at);
            }

            if (card == CardResult.Red || card == CardResult.SecondYellow)
            {
                SendOff(fouler, at);
            }
        }

        private void CommitFoul(MatchPlayer fouler, MatchPlayer victim, FoulKind kind = FoulKind.Standing)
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

            FoulFacts facts = FactsOf(fouler, victim, kind, !hold);
            bool advantage = hold && !facts.LastMan && ShouldPlayAdvantage(victim, fouler, at); // al que se iba solo lo voltean: no puede seguir
            facts.StopsAttack &= !advantage;
            CardResult card = Rules.DecideCard(_rng.NextFloat() / MathF.Max(0.05f, RefereeCards(fouler.Team)), facts, Config.Cards);
            if (fouler.IsKeeper && (card == CardResult.Red || card == CardResult.SecondYellow))
            {
                card = fouler.Yellows > 0 ? CardResult.None : CardResult.Yellow; // al arquero no se lo expulsa: nadie más sabe atajar
            }

            if (!advantage)
            {
                React(fouler, PlayerAction.Protest, Config.Moves.FoulReactionSeconds, hold);
            }

            if (!advantage && ReviewFoul(fouler, victim, kind, restart, card))
            {
                React(victim, PlayerAction.Hurt, Config.Moves.FoulReactionSeconds, false);
                return; // la tarjeta y el saque, cuando decida el VAR
            }

            ShowCard(fouler, card, at, hold);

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
                _advantageVictim = victim;
                _advantageFouler = fouler;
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
        private MatchPlayer _advantageVictim, _advantageFouler;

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
            if (Owner == null ? _passActive || _shotLive : Owner.Team == _advantageTeam && Owner != _advantageVictim)
            {
                _advantageTeam = -1; // el beneficiado ya la jugó (tiró, pasó o la tiene un compañero): la ventaja se cumplió y no se cobra después
                return;
            }

            if (lost)
            {
                Restart restart = _advantageRestart;
                _advantageTeam = -1;
                React(_advantageFouler, PlayerAction.Protest, Config.Moves.FoulReactionSeconds, true);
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
            CoverTheSentOff(p);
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
                    BallInNet = true;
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
            if (ScreenedGoal(scoring))
            {
                return;
            }

            if (_practiceOn && scoring != PracticeUserTeam)
            {
                MissPracticeAttempt(); // te lo hicieron (o la metió en el arco vacío de atrás): no cuenta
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
            int assist = CreditGoal(scoring, scorer);
            _celebrator = scorer >= 0 && Players[scorer].Team == scoring ? Players[scorer] : null;
            _dejected = scorer >= 0 && Players[scorer].Team != scoring ? Players[scorer] : null;
            AddEvent(MatchEventType.Goal, scoring, scorer, at);
            ReviewGoal(scoring, scorer, assist);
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

        /// <summary>La pelota entró y está dentro de la red.</summary>
        public bool BallInNet { get; private set; }

        /// <summary>Un paso de la pelota que ya salió o entró: sigue con su envión y la red la frena, del lado de adentro o del de afuera.</summary>
        private void RollBehindTheLine(float dt)
        {
            Vec3 before = Ball.Pos;
            BallPhysics.Step(Ball, dt, Config.Ball, Pitch);
            if (BallInNet)
            {
                NetPhysics.HoldInside(Ball, before, dt, Config.Net, Config.Ball.Radius, Pitch);
            }
            else
            {
                NetPhysics.HoldOutside(Ball, before, dt, Config.Net, Config.Ball.Radius, Pitch);
            }
        }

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
            RollBehindTheLine(dt);
            TickCelebration(dt);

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

                if (_reviewPending)
                {
                    StartReview();
                    return;
                }

                PlaceForKickoff(_kickoffTeam);
            }
        }
    }
}

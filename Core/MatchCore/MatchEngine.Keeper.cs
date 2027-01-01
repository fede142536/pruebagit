using System;
using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.MatchCore
{
    // El arquero ante un remate (D-221). Tres momentos separados: se acomoda de costado mientras la pelota viaja, se lanza cuando está por llegar y
    // recién la toca cuando pasa por sus manos. Antes la atajada se resolvía apenas la pelota entraba en su alcance, hasta 6 m antes de llegar.
    public sealed partial class MatchEngine
    {
        private MatchPlayer _saver;     // arquero que va a tocar el remate en vuelo (ya se decidió), o null
        private float _saveChance;      // probabilidad con la que se decidió, para saber si fue un paradón
        private float _saveStretch;     // metros que tenía que cubrir al lanzarse

        /// <summary>Arquero que va a tocar el remate en vuelo, o null: la presentación le lleva las manos a la pelota.</summary>
        public MatchPlayer Saver => _saver;

        /// <summary>Borra lo decidido sobre el remate anterior.</summary>
        private void ForgetSave()
        {
            _saveRolled = false;
            _beatenKeeper = null;
            _saver = null;
        }

        /// <summary>El balón, tocado por un rival y suelto, va hacia el arco del arquero con velocidad de remate y pasaría cerca de los palos.</summary>
        /// <param name="keeper">Arquero.</param>
        /// <returns>Verdadero si tiene que ocuparse de ese balón.</returns>
        private bool ShotThreatens(MatchPlayer keeper)
        {
            if (!keeper.IsKeeper || keeper.SentOff || Owner != null || LastToucher == null || LastToucher.Team == keeper.Team || KeeperAway(keeper))
            {
                return false;
            }

            float end = Teams[keeper.Team].DefendedEnd;
            float minSpeed = Config.Player.ShotMinSpeed;
            if (Ball.Vel.X * end <= minSpeed * Config.Tuning.ShotTowardShare || Ball.Vel.HorizontalLength < minSpeed * Config.Tuning.ShotSpeedShare)
            {
                return false;
            }

            float t = (end * Pitch.HalfLength - Ball.Pos.X) / Ball.Vel.X;
            if (t <= 0f || t >= Config.Tuning.KeeperDiveWindow) return false;
            if ((Ball.AngularVelocity.Length > 0.01f || Ball.Flutter > 0f) && BallPhysics.CrossesPlane(Ball, Config.Ball, end * Pitch.HalfLength, _dt, out Vec3 curled))
                return MathF.Abs(curled.Y) < Pitch.GoalHalfWidth + Config.Tuning.KeeperLateralBand;

            return MathF.Abs(Ball.Pos.Y + Ball.Vel.Y * t) < Pitch.GoalHalfWidth + Config.Tuning.KeeperLateralBand;
        }

        /// <summary>Dónde y cuándo pasa el balón por el plano de las manos del arquero, contando el freno del aire, la gravedad y la comba.</summary>
        /// <param name="keeper">Arquero.</param>
        /// <param name="time">Segundos que faltan.</param>
        /// <param name="at">Punto de paso.</param>
        /// <returns>Falso si ya pasó.</returns>
        private bool PredictAtHands(MatchPlayer keeper, out float time, out Vec3 at)
        {
            float plane = keeper.Pos.X - Teams[keeper.Team].DefendedEnd * Config.Saves.HandsForward;
            float straight = (plane - Ball.Pos.X) / Ball.Vel.X; // sin freno
            time = 0f;
            at = Ball.Pos;
            if (straight <= 0f)
            {
                return false;
            }

            BallConfig b = Config.Ball;
            if ((Ball.AngularVelocity.Length > 0.01f || Ball.Flutter > 0f)
                && BallPhysics.CrossesPlane(Ball, b, plane, _dt, out at, out time) && at.Z >= 0f)
                return true;

            float drag = b.AirDrag * Ball.Vel.Length;
            time = drag > MathUtil.Epsilon ? (MathF.Exp(drag * straight) - 1f) / drag : straight;
            float z = Ball.Pos.Z + Ball.Vel.Z * time - 0.5f * b.Gravity * time * time;
            if (z < 0f)
            {
                z = MathF.Min(-z * b.Restitution * b.Restitution, Config.Saves.BounceMaxHeight); // pica antes de llegar
            }

            at = new Vec3(plane, Ball.Pos.Y + Ball.Vel.Y * straight + 0.5f * b.MagnusCoefficient * Ball.Spin * Ball.Vel.X * time * time, z);
            return true;
        }

        /// <summary>Hasta dónde llegan las manos del arquero desde el centro del cuerpo, estirado (m).</summary>
        private float ArmReach(MatchPlayer keeper) => Config.Player.KeeperBaseReach + Config.Player.KeeperExtraReach * keeper.Skill(AttributeId.Reflexes);

        /// <summary>Metros que separan al cuerpo del arquero de un punto: a los costados, y hacia arriba solo lo que pasa de sus manos en alto.</summary>
        private float StretchTo(MatchPlayer keeper, Vec3 at)
        {
            float side = at.Y - keeper.Pos.Y, above = MathF.Max(0f, at.Z - Config.Saves.StandingHeight);
            if (above > Config.Saves.JumpReach)
            {
                return float.MaxValue; // le pasa por arriba aunque salte
            }

            return MathF.Sqrt(side * side + above * above);
        }

        /// <summary>Con un remate en camino, cada arquero se acomoda y se lanza a tiempo. Se llama en cada paso, antes de mover a los jugadores.</summary>
        private void UpdateShotStopping()
        {
            for (int t = 0; t < 2; t++)
            {
                MatchPlayer keeper = Teams[t].Players[0];
                keeper.Shuffling = false;
                keeper.ShotStopping = keeper.DiveAir > 0f || (keeper.IsKeeper && keeper.RecoverTimer > 0f);
                if (TendPenalty(keeper) || keeper.ShotStopping || _saveRolled || !ShotThreatens(keeper))
                {
                    continue;
                }

                float reaction = Config.Tuning.KeeperReactionBase * Teams[t].Difficulty.ReactionScale * (1.3f - keeper.Skill(AttributeId.Reflexes)) + (_shotOverWall ? Config.FreeKick.KeeperBlind : 0f);
                if ((_shotLive && (TickCount - _shotStartTick) * _dt < reaction) || !PredictAtHands(keeper, out float time, out Vec3 at))
                {
                    continue;
                }

                keeper.ShotStopping = true;
                if (time <= Config.Saves.LaunchSeconds)
                {
                    DecideSave(keeper, time, at);
                    Launch(keeper, time, at);
                }
                else
                {
                    Shuffle(keeper, at);
                }
            }
        }

        /// <summary>La pelota todavía está lejos: pasos de costado para quedar detrás de ella (y hacia atrás si le pasaría por arriba).</summary>
        private void Shuffle(MatchPlayer keeper, Vec3 at)
        {
            float end = Teams[keeper.Team].DefendedEnd;
            float limit = Pitch.GoalHalfWidth + Config.Tuning.KeeperDiveMargin;
            bool overHead = at.Z > Config.Saves.StandingHeight + Config.Saves.BounceMaxHeight;
            float inset = _shotOverWall ? Config.FreeKick.KeeperUnderBar : Config.Tuning.KeeperGoalInset;
            keeper.Target = new Vec2(overHead ? end * (Pitch.HalfLength - inset) : keeper.Pos.X, MathUtil.Clamp(at.Y, -limit, limit));
            keeper.Shuffling = true;
        }

        /// <summary>
        /// Tirada de atajada, una sola vez por remate, al lanzarse. Si la pelota pasa más lejos de lo que puede cubrir, no llega; si no, pesan el
        /// tiempo que tuvo (distancia del remate ÷ velocidad), lo colocado, la velocidad y su nivel.
        /// </summary>
        private void DecideSave(MatchPlayer keeper, float time, Vec3 at)
        {
            _saveRolled = true;
            float reach = ArmReach(keeper);
            float stretch = StretchTo(keeper, at);
            float cover = reach + Config.Player.KeeperDiveSpeed * time;
            _saveStretch = stretch;
            _saveChance = 0f;
            if (stretch > cover)
            {
                _beatenKeeper = keeper;
                return;
            }

            // Colocación: cuánto tuvo que desplazarse desde donde estaba al patear (acomodarse lo acerca al balón, pero un remate al palo
            // sigue siendo más difícil que uno al centro).
            float placement = _shotLive ? MathF.Abs(at.Y - _keeperYAtShot) / MathF.Max(Pitch.GoalHalfWidth, 0.1f) : 0f;
            _saveChance = SaveChance(keeper, Ball.Vel.Length, MathUtil.Clamp01(MathF.Max(stretch / cover, placement)))
                          - (_shotCurved ? Config.Curve.KeeperMisread * MathF.Min(1f, MathF.Abs(Ball.Spin) / Config.Curve.InsideSpin) : 0f)
                          - (_shotOverWall ? Config.FreeKick.CornerPenalty * placement * placement : 0f);
            if (_rng.NextFloat() < _saveChance)
            {
                _saver = keeper;
            }
            else
            {
                _beatenKeeper = keeper;
            }
        }

        /// <summary>
        /// Probabilidad de atajar: con poco tiempo (mano a mano, remate potente en el área) pesan la urgencia y lo lejos del cuerpo que pasa
        /// (pegado al palo); con mucho tiempo (remate lejano o lento) llega cómodo. También cuentan su nivel y la velocidad del balón.
        /// </summary>
        private float SaveChance(MatchPlayer keeper, float speed, float edge)
        {
            PlayerConfig c = Config.Player;
            float skill = (keeper.Skill(AttributeId.Reflexes) + keeper.Skill(AttributeId.Handling) + keeper.Skill(AttributeId.GoalkeeperPositioning)) / 3f;
            float time = ShotDistanceForKeeper() / MathF.Max(speed, 1f);
            float urgency = MathUtil.Clamp01(c.KeeperReactionTime / MathF.Max(time, 0.01f));
            float comfort = MathUtil.Clamp01((time - c.KeeperComfortTime) / c.KeeperComfortRange);
            float chance = c.KeeperSaveBase + c.KeeperSaveSkillSpread * (skill - 0.5f) * 2f
                           - c.KeeperSaveSpeedPenalty * MathF.Max(0f, speed - c.KeeperSaveSpeedRef)
                           - c.KeeperSaveEdgePenalty * edge * urgency
                           - c.KeeperUrgencyPenalty * urgency * (c.KeeperUrgencyBodyShare + (1f - c.KeeperUrgencyBodyShare) * edge)
                           + c.KeeperComfortBonus * comfort
                           + Smothered()
                           + KeeperAgainstHuman(keeper);
            return AgainstShooter(MathUtil.Clamp(chance, Config.Tuning.MinSaveChance, Config.Tuning.MaxSaveChance));
        }

        /// <summary>Distancia desde la que se pateó el remate en curso (si no hay remate, un valor medio).</summary>
        private float ShotDistanceForKeeper()
        {
            return _shotLive && _shotCount > 0 ? _shots[_shotCount - 1].Distance : Config.Tuning.NoShotDistance;
        }

        /// <summary>
        /// Se lanza: el cuerpo recorre justo lo que falta para que las manos lleguen a la pelota cuando pasa. Si no la va a tocar, se queda corto,
        /// llega tarde o se vence para el otro lado.
        /// Si le viene al cuerpo la espera parado.
        /// </summary>
        private void Launch(MatchPlayer keeper, float time, Vec3 at)
        {
            SaveConfig s = Config.Saves;
            float gap = at.Y - keeper.Pos.Y, distance = MathF.Abs(gap), side = gap < 0f ? -1f : 1f;
            bool saved = _saver == keeper;
            keeper.Heading = Teams[keeper.Team].DefendedEnd > 0f ? MathF.PI : 0f; // de frente a la cancha: se tira de costado
            keeper.DiveSide = side;
            keeper.DiveHeight = at.Z;
            keeper.DiveIn = time;
            keeper.WantsTackle = false;
            if (saved && distance <= s.StandingReach && at.Z <= s.StandingHeight)
            {
                keeper.DiveStanding = true;
                keeper.DiveVelocity = MathUtil.Clamp(gap / time, -Config.Player.KeeperShuffleSpeed, Config.Player.KeeperShuffleSpeed);
                keeper.DiveAir = time;
                keeper.Action = PlayerAction.Save;
                keeper.ActionDisplayTimer = time + s.StandingHold;
                return;
            }

            float travel;
            if (saved)
            {
                travel = MathF.Min(MathF.Max(0f, distance - s.HandsAside), s.SavingDiveSpeed * time);
            }
            else if (distance > ArmReach(keeper) + s.MissMargin)
            {
                travel = MathF.Min(distance - ArmReach(keeper) - s.MissMargin, Config.Player.KeeperDiveSpeed * time); // se queda corto
            }
            else if (distance > s.StandingReach)
            {
                travel = 0f;
                keeper.DiveIn = time + s.LateSeconds; // llega tarde: la pelota ya pasó cuando estira los brazos
            }
            else
            {
                side = -side; // a contrapié: venció el cuerpo para el otro lado
                keeper.DiveSide = side;
                travel = s.StandingReach + s.MissMargin - distance;
            }

            keeper.DiveStanding = false;
            keeper.DiveVelocity = side * MathF.Min(travel / MathF.Max(time, _dt), s.SavingDiveSpeed); // a quemarropa no le da el tiempo: no se corre de golpe
            keeper.DiveAir = time + s.LandSeconds;
            keeper.Diving = true;
            keeper.Target = new Vec2(keeper.Pos.X, keeper.Pos.Y + side * travel);
            keeper.Action = PlayerAction.Dive;
            keeper.ActionDisplayTimer = keeper.DiveAir + s.GetUpSeconds;
        }

        /// <summary>Un paso de la estirada: el cuerpo va por el aire con la velocidad del salto, frena al caer y después tarda en levantarse.</summary>
        private void DiveStep(MatchPlayer keeper, float dt)
        {
            SaveConfig s = Config.Saves;
            keeper.DiveIn -= dt;
            keeper.DiveAir -= dt;
            float fade = keeper.DiveStanding || keeper.DiveIn > 0f ? 1f : MathUtil.Clamp01(keeper.DiveAir / MathF.Max(s.LandSeconds, dt));
            float step = keeper.DiveVelocity * fade;
            keeper.Pos = new Vec2(keeper.Pos.X, keeper.Pos.Y + step * dt);
            keeper.Speed = keeper.DiveStanding ? 0f : MathF.Abs(step);
            if (keeper.DiveAir <= 0f)
            {
                keeper.DiveAir = 0f;
                keeper.Diving = false;
                keeper.Speed = 0f;
                keeper.RecoverTimer = keeper.DiveStanding ? 0f : s.GetUpSeconds;
            }
        }

        /// <summary>Después de mover la pelota: ¿pasó por las manos de un arquero?</summary>
        private void UpdateKeepers()
        {
            for (int t = 0; t < 2; t++)
            {
                MatchPlayer keeper = Teams[t].Players[0];
                if (!keeper.IsKeeper || keeper.SentOff || Owner != null || LastToucher == null || LastToucher.Team == t || KeeperAway(keeper))
                {
                    continue;
                }

                if (_saver == keeper)
                {
                    if (ReachesHands(keeper, out Vec3 at))
                    {
                        _saver = null;
                        if (StretchTo(keeper, at) > ArmReach(keeper) + Config.Saves.HandSize)
                        {
                            _beatenKeeper = keeper; // un rebote o un desvío la sacó de su alcance
                            continue;
                        }

                        Ball.Pos = at;
                        CompleteSave(keeper);
                    }

                    continue;
                }

                if (!_saveRolled && Ball.Vel.Length >= Config.Tuning.SaveMinBallSpeed)
                {
                    TryReflex(keeper);
                }
            }
        }

        /// <summary>El balón cruzó en este paso el plano de las manos del arquero.</summary>
        private bool ReachesHands(MatchPlayer keeper, out Vec3 at)
        {
            float end = Teams[keeper.Team].DefendedEnd;
            float plane = end * keeper.Pos.X - Config.Saves.HandsForward;
            float before = end * _prevBallPos.X, now = end * Ball.Pos.X;
            at = Ball.Pos;
            if (now < plane)
            {
                return false;
            }

            if (now > before + MathUtil.Epsilon && before < plane)
            {
                float f = (plane - before) / (now - before);
                at = new Vec3(MathUtil.Lerp(_prevBallPos.X, Ball.Pos.X, f), MathUtil.Lerp(_prevBallPos.Y, Ball.Pos.Y, f), MathUtil.Lerp(_prevBallPos.Z, Ball.Pos.Z, f));
            }

            return true;
        }

        /// <summary>
        /// Balones para los que no llegó a lanzarse: un remate a quemarropa que ya le pasa al lado, o uno que no va al arco (un centro raso, un
        /// rebote) y le queda al alcance de las manos.
        /// </summary>
        private void TryReflex(MatchPlayer keeper)
        {
            bool shot = ShotThreatens(keeper);
            Vec3 at = Ball.Pos;
            if (shot && !ReachesHands(keeper, out at))
            {
                return;
            }

            float reach = keeper.RecoverTimer > 0f || keeper.DiveAir > 0f ? Config.Saves.GroundReach : ArmReach(keeper);
            float distance = shot ? StretchTo(keeper, at) : Vec3.Distance(at, new Vec3(keeper.Pos.X, keeper.Pos.Y, Config.Player.KeeperReachHeight));
            if (distance > reach)
            {
                if (shot)
                {
                    _saveRolled = true;
                    _beatenKeeper = keeper;
                }

                return;
            }

            _saveRolled = true;
            _saveStretch = distance;
            _saveChance = SaveChance(keeper, Ball.Vel.Length, MathUtil.Clamp01(distance / reach));
            if (_rng.NextFloat() >= _saveChance)
            {
                _beatenKeeper = keeper;
                return;
            }

            if (keeper.RecoverTimer <= 0f && keeper.DiveAir <= 0f)
            {
                keeper.Action = PlayerAction.Save;
                keeper.ActionDisplayTimer = Config.Saves.StandingHold;
                keeper.DiveStanding = true;
            }

            keeper.DiveHeight = at.Z;
            keeper.DiveSide = at.Y < keeper.Pos.Y ? -1f : 1f;
            keeper.DiveIn = 0f;
            Ball.Pos = at;
            CompleteSave(keeper);
        }

        /// <summary>La pelota llegó a las manos: la agarra, la saca por arriba o por al lado del palo, o da rebote.</summary>
        private void CompleteSave(MatchPlayer keeper)
        {
            PlayerConfig c = Config.Player;
            float speed = Ball.Vel.Length;
            keeper.DiveIn = MathF.Min(keeper.DiveIn, 0f);
            if (_shootout != null)
            {
                Ball.Vel = new Vec3(Ball.Vel.X * Config.Tuning.ParryRetainFactor * 0.25f, Ball.Vel.Y * 0.25f, 0f); // el penal atajado queda en las manos del arquero
                ResolveShootoutKick(false, Ball.Pos.Horizontal);
                return;
            }

            if (_shotLive)
            {
                Teams[keeper.Team].Stats.Saves++;
                keeper.Stats.Saves++;
                CountShotOnTarget(); // si salió desviado y lo ataja igual, también fue al arco
                bool great = _saveChance < Config.Saves.GreatChance || _saveStretch > Config.Saves.GreatStretch;
                AddEvent(MatchEventType.Save, keeper.Team, keeper.Index, Ball.Pos.Horizontal, great);
            }

            float handling = keeper.Skill(AttributeId.Handling);
            float catchSpeed = c.KeeperCatchMaxSpeed * (0.8f + 0.4f * handling) * (keeper.DiveStanding ? Config.Saves.StandingCatch : Config.Saves.DivingCatch);
            if (speed <= catchSpeed && Ball.Pos.Z < Config.Tuning.CatchHeight)
            {
                Vec3 hands = Ball.Pos;
                GainPossession(keeper);
                if (Owner == keeper)
                {
                    Ball.Pos = hands;
                    float down = !keeper.DiveStanding ? keeper.DiveAir + Config.Saves.GetUpSeconds : Kneeling(keeper) ? Config.Saves.KneelSeconds : 0f;
                    keeper.HandsTimer = Config.Saves.GatherSeconds + down;
                    if (Kneeling(keeper))
                    {
                        keeper.DiveAir = 0f;
                        keeper.Diving = false;
                        keeper.RecoverTimer = down;
                        keeper.ActionDisplayTimer = down;
                    }

                    keeper.ActionTimer = MathF.Max(keeper.ActionTimer, keeper.HandsTimer); // hasta que se levanta no puede sacar
                }

                return;
            }

            float end = Teams[keeper.Team].DefendedEnd;
            if (_rng.NextFloat() < Config.Tuning.ParryOverBarChance && TryParryOverTheBar(end, out Vec3 overTheBar))
            {
                Parry(keeper, overTheBar); // desvía por encima del larguero: el balón sale por la línea de fondo y es córner
                return;
            }

            if (_rng.NextFloat() < c.ParryAroundPostChance && TryParryAroundThePost(end, speed, out Vec3 aroundThePost))
            {
                Parry(keeper, aroundThePost); // remate esquinado: lo saca junto al palo y es córner
                return;
            }

            float lateral = _rng.NextGaussian(0f, Config.Tuning.ParryLateralSpeed);
            Parry(keeper, new Vec3(-end * speed * Config.Tuning.ParryRetainFactor, lateral, Config.Tuning.ParryLift * _rng.NextFloat()));
        }

        /// <summary>Ataja arrodillado: le vino al cuerpo y baja.</summary>
        internal bool Kneeling(MatchPlayer keeper) => keeper.Action == PlayerAction.Save && keeper.DiveStanding && keeper.DiveHeight < Config.Saves.KneelHeight;

        /// <summary>Manotazo: la pelota sale con esa velocidad y el arquero no la vuelve a tocar enseguida.</summary>
        private void Parry(MatchPlayer keeper, Vec3 velocity)
        {
            Ball.Vel = velocity;
            Ball.Spin = 0f;
            OnTouch(keeper, false);
            keeper.KickTimer = Config.Tuning.BlockLockout;
        }

        /// <summary>Dónde tiene la pelota el arquero que la agarró: contra el pecho; tras una estirada, abajo y al costado hasta que se levanta.</summary>
        private Vec3 HeldBall(MatchPlayer p, float dt)
        {
            PlayerConfig c = Config.Player;
            SaveConfig s = Config.Saves;
            Vec2 chest = p.Pos + Vec2.FromAngle(p.Heading) * c.KeeperHoldForward;
            var held = new Vec3(chest.X, chest.Y, c.KeeperHoldHeight);
            if (p.HandsTimer <= 0f)
            {
                return held;
            }

            p.HandsTimer -= dt;
            if (p.HandsTimer > s.GatherSeconds)
            {
                held = new Vec3(chest.X, p.DiveStanding ? chest.Y : p.Pos.Y + p.DiveSide * s.HandsAside, s.GroundHoldHeight); // todavía abajo
            }

            Vec3 way = held - Ball.Pos;
            float share = 1f - MathF.Exp(-s.GatherRate * dt), length = way.Length;
            return Ball.Pos + way * MathF.Min(share, s.GatherSpeed * dt / MathF.Max(length, MathUtil.Epsilon));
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
    }
}

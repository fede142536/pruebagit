using System;
using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.MatchCore
{
    /// <summary>
    /// La defensa de la persona: PRESIÓN (su jugador va solo a cortarle el paso al que lleva la pelota y le entra al alcanzarlo) y 2ª MARCA (además sale un compañero, por el
    /// otro lado). <see cref="DefenceOf"/> le dice a la pantalla qué puede hacer en este momento, para que los botones lo muestren.
    /// </summary>
    public sealed partial class MatchEngine
    {
        private MatchPlayer _pestered;          // a quién le viene entrando la persona, y cuántas veces le erró
        private int _pesteringTeam = -1, _pesterTries;
        private float _settling;                // lo que le falta al rival para dominar la pelota que acaba de recibir (s)

        /// <summary>Qué puede hacer ahora el equipo de la persona para sacarle la pelota al rival (para iluminar los botones). No modifica el estado.</summary>
        /// <param name="team">Equipo de la persona.</param>
        /// <returns>La situación; vacía si el rival no tiene la pelota en juego.</returns>
        public DefenceState DefenceOf(int team)
        {
            TeamState t = Teams[team];
            MatchPlayer p = t.Controlled;
            var state = new DefenceState { SecondIndex = t.SecondPresser?.Index ?? -1 };
            if (Phase != MatchPhase.Playing || p == null || Owner == null || Owner.Team == team || BallInHands)
            {
                return state;
            }

            HumanDefenceConfig c = Config.HumanDefence;
            float distance = Vec2.Distance(p.Pos, Owner.Pos);
            bool behind = IsBehind(p, Owner);
            state.Active = true;
            state.CanTackle = InTackleReach(p) && (!FullSided || p.IsKeeper || StandingContact(p, Owner) > 0f);
            state.Behind = behind && distance <= c.SlideShowRange;
            state.CanSlide = !behind && distance <= c.SlideShowRange && p.SlideTimer <= 0f && p.RecoverTimer <= 0f;
            MatchPlayer other = t.KeeperLock ? null : SwitchCandidate(t);
            state.BetterSwitch = other != null && distance > c.SwitchShowFrom && Vec2.Distance(other.Pos, Owner.Pos) < distance - c.SwitchShowGain;
            return state;
        }

        /// <summary>Defiende por orden de la persona: el que maneja o el que salió por la segunda marca.</summary>
        private bool OnHumanOrders(MatchPlayer p) => Teams[p.Team].IsHuman && (p == Teams[p.Team].Controlled || p == Teams[p.Team].SecondPresser);

        /// <summary>Es el jugador que maneja la persona: las ayudas de la presión y de la barrida son para el que mueve el dedo, no para el compañero de la segunda marca.</summary>
        private bool Handles(MatchPlayer p) => Teams[p.Team].IsHuman && p == Teams[p.Team].Controlled;

        /// <summary>Está al alcance del que lleva la pelota y puede meter el pie: de frente, de costado o desde atrás, salvo pegado a la espalda.</summary>
        private bool InTackleReach(MatchPlayer p) =>
            Owner != null && Owner.Team != p.Team && Vec2.Distance(p.Pos, Owner.Pos) <= Config.Rules.HumanTackleRange && FrontOf(p, Owner) >= (Handles(p) ? Config.HumanDefence.PokeFrom : Config.Rules.BehindThreshold);

        /// <summary>Lo que suma haberle errado antes a este mismo rival en esta jugada: la presión que se sostiene termina dando resultado.</summary>
        private float Insistence(MatchPlayer p) => p.Team == _pesteringTeam && Owner == _pestered
            ? MathF.Min(Config.HumanDefence.InsistMost, Config.HumanDefence.InsistStep * _pesterTries) : 0f;

        /// <summary>La persona le entró y no se la sacó: queda más cerca de sacársela en la próxima.</summary>
        private void Pester(MatchPlayer tackler)
        {
            _pesteringTeam = tackler.Team;
            _pesterTries++;
        }

        /// <summary>Es el jugador que maneja la persona y está apretando PRESIÓN.</summary>
        private bool Presses(MatchPlayer p) => Handles(p) && Teams[p.Team].Input.Press;

        /// <summary>Apretando PRESIÓN estira la pierna y toca un pase del rival que le viene o le pasa al lado (no uno que se aleja).</summary>
        private bool BlocksPass(MatchPlayer p, float distance, Vec2 ball) =>
            _passActive && _passTeam != p.Team && distance <= Config.HumanDefence.BlockReach && Presses(p) && Vec2.Dot(Ball.Vel.Horizontal, p.Pos - ball) > 0f;

        /// <summary>Cuánto se apura el rival que patea con la persona encima: multiplica el error del pase.</summary>
        private float Hurried(MatchPlayer passer) =>
            _restartKick ? 1f : 1f + Config.HumanDefence.HurryError * MathF.Max(0f, 1f - PersonDistance(passer) / Config.HumanDefence.HurryRange);

        /// <summary>Un rival recibe la pelota: cuánto tarda en dominarla y levantar la cabeza, si la persona lo apura. Una parte de las veces la toca de primera.</summary>
        private void StartSettling(MatchPlayer p)
        {
            _settling = 0f;
            TeamState team = Teams[p.Team];
            if (p.IsKeeper || team.IsHuman || !Teams[1 - p.Team].IsHuman || p == _oneTwoPartner)
            {
                return;
            }

            HumanDefenceConfig c = Config.HumanDefence;
            float reaction = team.Difficulty.ReactionScale;
            _settling = _rng.NextFloat() < c.FirstTouchShare / reaction ? 0f : c.SettleSeconds * reaction * (1.25f - 0.5f * p.Skill(AttributeId.FirstTouch));
        }

        /// <summary>Todavía la está dominando con la persona yéndole encima: no la puede jugar. Lejos de la persona o cerca del arco no espera.</summary>
        private bool StillSettling(MatchPlayer p, float dt)
        {
            if (_settling <= 0f)
            {
                return false;
            }

            _settling -= dt;
            return PersonDistance(p) <= Config.HumanDefence.SettleRange
                   && Vec2.Distance(p.Pos, Pitch.GoalCenter(Teams[p.Team].AttackDirection)) > Config.Ai.ShootZoneDistance;
        }

        /// <summary>Metros hasta el jugador que maneja la persona, si está apretando PRESIÓN (infinito si no). El de la segunda marca no cuenta: apretar sin moverse no apura a nadie.</summary>
        private float PersonDistance(MatchPlayer rival)
        {
            MatchPlayer mine = Teams[1 - rival.Team].Controlled;
            return mine != null && Presses(mine) ? Vec2.Distance(mine.Pos, rival.Pos) : float.MaxValue;
        }

        /// <summary>
        /// Hacia dónde se barre la persona: a donde va a estar el rival con la pelota (o la pelota suelta) cuando la barrida llegue. Si el joystick pide claramente otro lado, manda el joystick.
        /// </summary>
        private float SlideHeading(MatchPlayer p, Vec2 stick)
        {
            HumanDefenceConfig c = Config.HumanDefence;
            RulesConfig r = Config.Rules;
            bool pushed = stick.Length > Config.Tuning.HumanMoveDeadZone;
            float asked = pushed ? stick.Angle : p.Heading;
            bool carried = Owner != null && Owner.Team != p.Team;
            if (Owner != null && !carried || Ball.Pos.Z > Config.Tuning.CatchHeight)
            {
                return asked;
            }

            Vec2 from = carried ? Owner.Pos : Ball.Pos.Horizontal, speed = carried ? Owner.Velocity : Ball.Vel.Horizontal;
            if (Vec2.Distance(p.Pos, from) > c.SlideAimRange)
            {
                return asked;
            }

            float start = MathF.Max(p.Speed, r.SlideSpeed);
            Vec2 meeting = from;
            for (float t = 0f; t <= r.SlideDuration; t += _dt)
            {
                meeting = from + speed * t;
                if (Vec2.Distance(p.Pos, meeting) <= start * t - 0.5f * r.SlideDeceleration * t * t)
                {
                    break;
                }
            }

            float angle = (meeting - p.Pos).Angle;
            return pushed && MathF.Abs(MathUtil.AngleDiff(angle, asked)) > c.SlideAimDeg * MathUtil.Deg2Rad ? asked : angle;
        }

        /// <summary>La barrida de la persona tocó la pelota: sale para el compañero más cercano (o queda ahí nomás). El rival que la perdió, si la tenía, tarda en reponerse.</summary>
        private void SlideWins(MatchPlayer p, MatchPlayer victim = null)
        {
            HumanDefenceConfig c = Config.HumanDefence;
            if (victim != null)
            {
                victim.KickTimer = victim.StumbleTimer = c.SlideVictimSeconds;
            }

            if (OnTouch(p, true))
            {
                return;
            }

            Vec2 ahead = Vec2.FromAngle(p.Heading);
            MatchPlayer mate = NearestMate(p, c.SlideMateRange);
            Vec2 to = mate != null ? (mate.Pos + mate.Velocity * Config.Tuning.PressLead - Ball.Pos.Horizontal).Normalized : ahead;
            float speed = mate != null ? Config.Rules.SlideKnockSpeed * SlideToMate : c.SlideKeepSpeed;
            Ball.Vel = new Vec3(to.X * speed, to.Y * speed, 0f);
            p.KickTimer = Config.Tuning.BlockLockout;
        }

        private const float SlideToMate = 1.4f; // la que va a un compañero sale más fuerte que la que solo se punteó

        /// <summary>El compañero de campo más cercano a <paramref name="p"/> a menos de <paramref name="range"/> metros, o null.</summary>
        private MatchPlayer NearestMate(MatchPlayer p, float range)
        {
            TeamState team = Teams[p.Team];
            MatchPlayer best = null;
            for (int i = team.FirstOutfield; i < team.Players.Length; i++)
            {
                MatchPlayer m = team.Players[i];
                float d = Vec2.Distance(m.Pos, p.Pos);
                if (m != p && !m.SentOff && d < range)
                {
                    range = d;
                    best = m;
                }
            }

            return best;
        }

        /// <summary>
        /// Dónde va a estar el que lleva la pelota cuando el defensor llegue: cuanto más lejos está, más adelante lo espera. Correr a donde está ahora lo deja siempre detrás.
        /// </summary>
        private Vec2 CarrierAhead(MatchPlayer p)
        {
            HumanDefenceConfig c = Config.HumanDefence;
            float seconds = MathUtil.Clamp(Vec2.Distance(p.Pos, Owner.Pos) * c.LeadPerMeter, Config.Tuning.PressLead, c.LeadMost);
            return Owner.Pos + Owner.Velocity * seconds;
        }

        /// <summary>
        /// Presión mantenida: el jugador va a toda carrera a cortarle el paso al que lleva la pelota (el dedo que presiona no llega al ESPRINT) y, ya de frente y cerca, va a la
        /// pelota y le entra al alcanzarlo. Con la pelota suelta, va a buscarla.
        /// </summary>
        private void ApplyPress(MatchPlayer p, MatchInput input)
        {
            HumanDefenceConfig c = Config.HumanDefence;
            float run = 0.5f * (1f + Config.Player.JogFraction);
            if (Owner == null || Owner.Team == p.Team)
            {
                p.Target = _crossLive && HeadingPoint(out Vec2 drop) ? drop : Ball.Pos.Horizontal; // un centro se espera donde cae, no debajo de donde vuela
                p.SpeedFactor = input.Sprint || Vec2.Distance(p.Pos, p.Target) > c.CloseRange ? 1f : run;
                return;
            }

            bool behind = IsBehind(p, Owner);
            float distance = Vec2.Distance(p.Pos, Owner.Pos);
            if (!behind && distance <= c.CloseRange)
            {
                p.Target = Owner.Pos + Owner.Velocity * Config.Tuning.PressLead;
            }
            else
            {
                p.Target = GoalSideOf(p, CarrierAhead(p));
            }

            p.SpeedFactor = input.Sprint || behind || distance > c.CloseRange || Owner.Speed > p.TopSpeed * run ? 1f : run;
        }

        /// <summary>Punto entre el que lleva la pelota y el arco propio; si el defensor viene pegado a su espalda, lo rodea por el costado.</summary>
        private Vec2 GoalSideOf(MatchPlayer defender, Vec2 carrier)
        {
            float gap = Config.Ai.ContainDistance;
            Vec2 goalDir = (Pitch.GoalCenter(Teams[defender.Team].DefendedEnd) - carrier).Normalized;
            Vec2 rel = defender.Pos - carrier;
            var side = new Vec2(-goalDir.Y, goalDir.X);
            float lateral = Vec2.Dot(rel, side);
            return Vec2.Dot(rel, goalDir) < 0f && MathF.Abs(lateral) < gap
                ? carrier + side * ((lateral >= 0f ? 1f : -1f) * gap) + goalDir * gap
                : carrier + goalDir * gap;
        }

        /// <summary>
        /// Segunda marca: mientras la persona la mantiene y el rival tiene el balón, el compañero más cercano al poseedor
        /// (sin contar al controlado ni al arquero, y a menos de <see cref="PlayerConfig.SecondPressMaxDistance"/>) sale a apretarlo. El que salió no se
        /// cambia por otro apenas más cercano: dos que se turnan no llega ninguno.
        /// </summary>
        private void UpdateSecondPress(TeamState team)
        {
            MatchPlayer previous = team.SecondPresser;
            team.SecondPresser = null;
            if (!team.Input.SecondPress || Owner == null || Owner.Team == team.Index || BallInHands)
            {
                return;
            }

            MatchPlayer best = null;
            float bestDistance = Config.Player.SecondPressMaxDistance;
            for (int i = team.FirstOutfield; i < team.Players.Length; i++)
            {
                MatchPlayer p = team.Players[i];
                if (p.SentOff || p == team.Controlled)
                {
                    continue;
                }

                float d = Vec2.Distance(p.Pos, Owner.Pos) - (p == previous ? Config.HumanDefence.SecondKeep : 0f);
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = p;
                }
            }

            team.SecondPresser = best;
            if (best != null)
            {
                SecondPress(best, team);
            }
        }

        /// <summary>El de la segunda marca va a fondo por el lado que la persona deja libre (o del lado del arco, si ella está lejos) y entra en cuanto está bien puesto.</summary>
        private void SecondPress(MatchPlayer p, TeamState team)
        {
            HumanDefenceConfig c = Config.HumanDefence;
            MatchPlayer mine = team.Controlled;
            bool behind = IsBehind(p, Owner);
            float distance = Vec2.Distance(p.Pos, Owner.Pos);
            p.WantsTackle = InTackleReach(p);
            if (!behind && distance <= c.CloseRange)
            {
                p.Target = Owner.Pos + Owner.Velocity * Config.Tuning.PressLead;
            }
            else if (mine != null && !behind && Vec2.Distance(mine.Pos, Owner.Pos) <= c.TrapRange)
            {
                p.Target = CarrierAhead(p) + (Owner.Pos - mine.Pos).Normalized * c.TrapGap;
            }
            else
            {
                p.Target = GoalSideOf(p, CarrierAhead(p));
            }

            p.Target = Pitch.Clamp(p.Target, Config.Tuning.TargetMargin);
            p.SpeedFactor = 1f;
        }
    }
}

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
            state.CanTackle = InTackleReach(p);
            state.Behind = behind && distance <= c.SlideShowRange;
            state.CanSlide = !behind && distance <= c.SlideShowRange && p.SlideTimer <= 0f && p.RecoverTimer <= 0f;
            MatchPlayer other = t.KeeperLock ? null : SwitchCandidate(t);
            state.BetterSwitch = other != null && distance > c.SwitchShowFrom && Vec2.Distance(other.Pos, Owner.Pos) < distance - c.SwitchShowGain;
            return state;
        }

        /// <summary>Defiende por orden de la persona: el que maneja o el que salió por la segunda marca.</summary>
        private bool OnHumanOrders(MatchPlayer p) => Teams[p.Team].IsHuman && (p == Teams[p.Team].Controlled || p == Teams[p.Team].SecondPresser);

        /// <summary>Está al alcance del que lleva la pelota y bien puesto (no por la espalda): la presión premia la posición, no el botón.</summary>
        private bool InTackleReach(MatchPlayer p) =>
            Owner != null && Owner.Team != p.Team && Vec2.Distance(p.Pos, Owner.Pos) <= Config.Rules.HumanTackleRange && !IsBehind(p, Owner);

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
            p.WantsTackle = !behind && distance <= Config.Rules.HumanTackleRange;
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

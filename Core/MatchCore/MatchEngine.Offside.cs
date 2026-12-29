using System;
using Football.Core.Common;

namespace Football.Core.MatchCore
{
    /// <summary>Por qué se cobró un offside (Regla 11: estar adelantado no alcanza, hay que intervenir).</summary>
    public enum OffsideReason
    {
        /// <summary>Jugó la pelota que le llegó de un compañero, también tras un palo, una atajada o un rebote.</summary>
        Played,
        /// <summary>Le tapaba la visión al arquero, o lo tenía encima, en un remate que fue gol.</summary>
        KeeperView,
        /// <summary>Disputó la pelota con un rival y no lo dejó jugarla.</summary>
        Challenge
    }

    /// <summary>Offside sin tocar la pelota (D-338): el adelantado que molesta al arquero o a un defensor. La posición se juzga en <c>ComputeOffsideFlags</c>.</summary>
    public sealed partial class MatchEngine
    {
        private MatchPlayer _screen;        // adelantado que le tapa la pelota al arquero en este envío
        private MatchPlayer _offsideKicker; // quien jugó la pelota por última vez en el equipo que ataca: a él no se le cobra
        private bool _lineMeasured;         // los márgenes del VAR son de este envío (un córner, un lateral o un saque de arco no se miden)

        /// <summary>Motivo del último offside cobrado.</summary>
        public OffsideReason LastOffside { get; private set; }

        /// <summary>Un compañero jugó la pelota (con el pie o con un rebote en el cuerpo): la posición de los demás se juzga en ese instante.</summary>
        private void JudgeOffside(MatchPlayer kicker)
        {
            ComputeOffsideFlags(kicker);
            _offsideKicker = kicker;
            _offsideActive = true;
            _offsideTeam = kicker.Team;
            _screen = ScreenOf(kicker);
        }

        /// <summary>Adelantado que está entre la pelota y el arquero, o pegado a él; null si no hay.</summary>
        private MatchPlayer ScreenOf(MatchPlayer kicker)
        {
            TeamState rivals = Teams[1 - kicker.Team];
            if (!rivals.HasKeeper || rivals.Players[0].SentOff)
            {
                return null;
            }

            RulesConfig r = Config.Rules;
            Vec2 ball = Ball.Pos.Horizontal, keeper = rivals.Players[0].Pos, sight = keeper - ball;
            float length = sight.Length;
            foreach (MatchPlayer mate in Teams[kicker.Team].Players)
            {
                if (!_offsideFlag[mate.Index])
                {
                    continue;
                }

                float toKeeper = Vec2.Distance(mate.Pos, keeper), along = length > MathUtil.Epsilon ? Vec2.Dot(mate.Pos - ball, sight) / length : 0f;
                float aside = Vec2.Distance(mate.Pos, ball + sight * (length > MathUtil.Epsilon ? along / length : 0f));
                if (toKeeper < r.OffsideHinderDistance || along > 0f && along < length && aside < r.OffsideViewWidth && toKeeper < r.OffsideViewDistance)
                {
                    return mate;
                }
            }

            return null;
        }

        /// <summary>La pelota entró sin que la tocara el adelantado, pero le tapaba la visión al arquero: no es gol.</summary>
        /// <param name="scoring">Equipo que lo hizo.</param>
        private bool ScreenedGoal(int scoring)
        {
            if (!_offsideActive || _offsideTeam != scoring || _screen == null || _practiceOn)
            {
                return false;
            }

            CallOffside(_screen, OffsideReason.KeeperView);
            return true;
        }

        /// <summary>Un rival no pudo jugar bien el pase: si un adelantado se la estaba disputando, hay offside. Si el rival se quedó con la pelota, sigue.</summary>
        /// <param name="rival">Quien la tocó.</param>
        private bool ChallengedOffside(MatchPlayer rival)
        {
            if (!_passActive)
            {
                return false;
            }

            foreach (MatchPlayer mate in Teams[_offsideTeam].Players)
            {
                if (_offsideFlag[mate.Index] && mate != _offsideKicker && Vec2.Distance(mate.Pos, rival.Pos) < Config.Rules.OffsideChallengeDistance
                    && (mate == _passTarget || Vec2.Dot(mate.Velocity, Ball.Pos.Horizontal - mate.Pos) > 0f))
                {
                    CallOffside(mate, OffsideReason.Challenge);
                    return true;
                }
            }

            return false;
        }

        private void CallOffside(MatchPlayer p, OffsideReason reason = OffsideReason.Played)
        {
            LastOffside = reason;
            Teams[p.Team].Stats.Offsides++;
            AddEvent(MatchEventType.Offside, p.Team, p.Index, p.Pos);
            StartSetPiece(new Restart(RestartKind.FreeKick, 1 - p.Team, Pitch.Clamp(p.Pos, Config.Tuning.OffsideFreeKickClamp), true, true)); // tiro libre indirecto donde intervino
        }
    }
}

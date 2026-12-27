using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.MatchCore
{
    /// <summary>
    /// Córner y tiro libre al área sin espera: cuando la pelota terminó de salir (o pasó la protesta por la falta) hay un corte de escena, como
    /// en la televisión, y el que patea y todos los que van al área aparecen en su lugar. Antes el que patea cruzaba media cancha trotando con
    /// el reloj del partido corriendo, y al tiro libre lateral no llegaba nadie a cabecear.
    /// </summary>
    public sealed partial class MatchEngine
    {
        private bool _boxCutPending, _boxCutDone;

        /// <summary>Cortes de escena del partido: cada vez que los jugadores cambian de lugar de golpe para un córner o un tiro libre al área.</summary>
        public int CutCount { get; private set; }

        /// <summary>El reloj espera el saque: el del medio y, si la escena corta, el córner y el tiro libre al área (acomodarse y apuntar no cuestan minutos).</summary>
        private bool ClockWaits => Phase == MatchPhase.SetPiece
                                   && (_restart.Kind == RestartKind.KickOff || (_restart.Kind == RestartKind.Corner && Config.Rules.CornerCut) || _boxCutDone);

        /// <summary>Se está por sacar un córner o un tiro libre que se puede tirar al área, con todos ya acomodados (para encuadrarlos).</summary>
        public bool BoxRestart => Phase == MatchPhase.SetPiece && _boxCutDone;

        /// <summary>El saque se juega al área: todos los que cabecean van para allá.</summary>
        private bool IsBoxPlay(in Restart r) => r.Kind == RestartKind.Corner
            || (r.Kind == RestartKind.FreeKick && Vec2.Distance(r.Position, Pitch.GoalCenter(Teams[r.Team].AttackDirection)) < Config.Tuning.SetPieceBoxMaxDistance);

        private bool CutsToTheBox(in Restart r) => r.Kind == RestartKind.Corner
            ? Config.Rules.CornerCut
            : r.Kind == RestartKind.Penalty ? ManualPenalty && _shootout == null && !_practiceOn // después de la protesta, todos afuera del área y el que patea listo
            : Config.Rules.FreeKickCut && FullSided && _shootout == null && IsBoxPlay(r);

        /// <summary>Al tiro libre se corta después de la protesta (y de la tarjeta, si hubo); al córner, apenas la pelota terminó de salir.</summary>
        private bool BoxCutDue(float dt) => _boxCutPending && _lingerTimer <= 0f && (_restart.Kind == RestartKind.Corner || _phaseTimer <= dt);

        /// <summary>Corta la escena: cada uno aparece en su puesto, quieto y mirando la pelota.</summary>
        private void CutToTheBox()
        {
            _boxCutPending = false;
            _boxCutDone = true;
            for (int i = 0; i < Players.Length; i++)
            {
                Players[i].ReactTimer = 0f; // el que protestaba o seguía en el piso ya se levantó
            }

            PlaceForTheBox(_restart.Team);
            PlaceForTheBox(1 - _restart.Team); // después: la marca hombre a hombre se para según dónde quedó su rival
            _phaseTimer = HumanTakes(Teams[_restart.Team]) || ManualPenalty ? 0f : Config.Rules.CornerDelay * TimeWasteFactor(Teams[_restart.Team]);
            CutCount++;
        }

        private void PlaceForTheBox(int team)
        {
            UpdateSetPieceTargets();
            MatchPlayer[] players = Teams[team].Players;
            for (int i = 0; i < players.Length; i++)
            {
                MatchPlayer p = players[i];
                if (p.SentOff)
                {
                    continue;
                }

                p.Pos = p == _taker ? TakerSpot() : p.Target;
                p.Target = p.Pos;
                p.Heading = (_restart.Position - p.Pos).Angle;
                p.Halt();
                p.ActionTimer = p.ActionDisplayTimer = p.KickTimer = 0f;
                p.SlideTimer = p.RecoverTimer = p.StumbleTimer = 0f;
                p.DiveHeight = p.DiveAir = p.HandsTimer = 0f;
                p.Diving = false;
                p.Action = PlayerAction.Idle;
            }
        }
    }
}

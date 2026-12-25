using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.MatchCore
{
    /// <summary>
    /// Córner sin espera: cuando la pelota terminó de salir hay un corte de escena, como en la televisión, y el que patea y todos los que
    /// van al área aparecen en su lugar. Antes el que patea cruzaba media cancha trotando con el reloj del partido corriendo.
    /// </summary>
    public sealed partial class MatchEngine
    {
        private bool _cornerCutPending;

        /// <summary>Cortes de escena del partido: cada vez que los jugadores cambian de lugar de golpe para un córner.</summary>
        public int CutCount { get; private set; }

        /// <summary>El reloj espera el saque: el del medio y, si la escena corta, el córner (acomodarse y apuntar no cuestan minutos).</summary>
        private bool ClockWaits => Phase == MatchPhase.SetPiece
                                   && (_restart.Kind == RestartKind.KickOff || (_restart.Kind == RestartKind.Corner && Config.Rules.CornerCut));

        /// <summary>Corta la escena: cada uno aparece en su puesto del córner, quieto y mirando la pelota.</summary>
        private void CutToCorner()
        {
            _cornerCutPending = false;
            for (int i = 0; i < Players.Length; i++)
            {
                Players[i].ReactTimer = 0f; // el que protestaba o seguía en el piso ya se levantó
            }

            PlaceForCorner(_restart.Team);
            PlaceForCorner(1 - _restart.Team); // después: la marca hombre a hombre se para según dónde quedó su rival
            _phaseTimer = HumanTakes(Teams[_restart.Team]) ? 0f : Config.Rules.CornerDelay * TimeWasteFactor(Teams[_restart.Team]);
            CutCount++;
        }

        private void PlaceForCorner(int team)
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
                p.Speed = 0f;
                p.SpeedFactor = 0f;
                p.ActionTimer = p.ActionDisplayTimer = p.KickTimer = 0f;
                p.SlideTimer = p.RecoverTimer = p.StumbleTimer = 0f;
                p.DiveHeight = p.DiveAir = p.HandsTimer = 0f;
                p.Diving = false;
                p.Action = PlayerAction.Idle;
            }
        }
    }
}

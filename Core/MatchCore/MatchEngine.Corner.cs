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

        /// <summary>El reloj espera el saque del medio, los tiros libres, los penales y los córners con corte de escena.</summary>
        private bool ClockWaits => Phase == MatchPhase.SetPiece
                                   && (_restart.Kind == RestartKind.KickOff || _restart.Kind == RestartKind.FreeKick || _restart.Kind == RestartKind.Penalty
                                       || (_restart.Kind == RestartKind.Corner && Config.Rules.CornerCut));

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

        private bool _tidyPending;

        /// <summary>
        /// Saque de arco: cuando la pelota terminó de salir, si quedaron rivales en el área o los equipos están lejos de sus puestos (después de un
        /// córner, casi siempre), corte de escena y cada uno en su lugar. Si falta poco, llegan trotando y el arquero los espera.
        /// </summary>
        private void TidyUpForTheGoalKick()
        {
            if (!_tidyPending || _lingerTimer > 0f)
            {
                return;
            }

            _tidyPending = false;
            UpdateSetPieceTargets();
            RulesConfig r = Config.Rules;
            if (RivalsInTheArea() < r.GoalKickCutRivals && AwayFromTheirPlaces() < r.GoalKickCutDistance)
            {
                return;
            }

            for (int i = 0; i < Players.Length; i++)
            {
                Players[i].ReactTimer = 0f;
            }

            PlaceForTheBox(_restart.Team);
            PlaceForTheBox(1 - _restart.Team);
            _phaseTimer = HumanTakes(Teams[_restart.Team]) ? 0f : r.GoalKickCutDelay * TimeWasteFactor(Teams[_restart.Team]);
            CutCount++;
        }

        /// <summary>Rivales de campo del que saca que siguen dentro de su área.</summary>
        private int RivalsInTheArea()
        {
            float end = Teams[_restart.Team].DefendedEnd;
            MatchPlayer[] rivals = Teams[1 - _restart.Team].Players;
            int inside = 0;
            for (int i = 0; i < rivals.Length; i++)
            {
                inside += !rivals[i].SentOff && Pitch.InPenaltyArea(end, rivals[i].Pos) ? 1 : 0;
            }

            return inside;
        }

        /// <summary>A cuántos metros de su puesto está cada jugador de campo, en promedio.</summary>
        private float AwayFromTheirPlaces()
        {
            float total = 0f;
            int counted = 0;
            for (int i = 0; i < Players.Length; i++)
            {
                MatchPlayer p = Players[i];
                if (!p.SentOff && !p.IsKeeper && p != _taker)
                {
                    total += Vec2.Distance(p.Pos, p.Target);
                    counted++;
                }
            }

            return counted > 0 ? total / counted : 0f;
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

using System;
using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.MatchCore
{
    // Instrucciones tácticas finas del equipo: ritmo, lado de ataque, contraataque, trampa del offside y pérdida de tiempo (ver TeamStyle).
    public sealed partial class MatchEngine
    {
        /// <summary>
        /// Cambia en vivo la idea de juego de un equipo: el estilo, los roles por línea y las instrucciones finas, lo mismo que se elige en el once inicial. La
        /// mentalidad, la presión y los gritos se siguen sumando encima.
        /// </summary>
        /// <param name="team">Equipo.</param>
        /// <param name="style">Estilo nuevo (se copia).</param>
        public void SetStyle(int team, TeamStyle style)
        {
            Teams[team].BaseStyle.CopyFrom(style);
            RefreshStyle(Teams[team]);
            _planTimer = 0f; // se recolocan en el próximo paso
        }

        /// <summary>Juego directo del equipo, con el extra del contraataque mientras dura.</summary>
        private float EffectiveDirectness(TeamState team) =>
            MathUtil.Clamp01(team.Style.Directness + (team.CounterTimer > 0f ? Config.Ai.CounterDirectness : 0f));

        /// <summary>Qué tan a la derecha (−1..+1) está un punto para el equipo, según su sentido de ataque.</summary>
        private float RightSide(TeamState team, Vec2 point) => -point.Y * team.AttackDirection / Math.Max(1f, Pitch.HalfWidth);

        /// <summary>Factor del intervalo de decisión del poseedor: menos de 1 con ritmo alto (decide antes).</summary>
        private float TempoScale(TeamState team) =>
            Math.Max(0.5f, 1f - Config.Ai.TempoSpan * (team.Style.Tempo - 0.5f) * 2f);

        /// <summary>A más ritmo, conducir y retener el balón valen menos frente a soltarlo (y al revés con ritmo bajo).</summary>
        private void ApplyTempo(TeamState team)
        {
            float cost = Config.Ai.TempoCarryCost * (team.Style.Tempo - 0.5f) * 2f;
            for (int i = 0; i < _optionCount; i++)
            {
                if (_options[i].Kind == OptionKind.Dribble || _options[i].Kind == OptionKind.Hold)
                {
                    _options[i].Utility -= cost;
                }
            }
        }

        /// <summary>Factor del tiempo que se demora un saque: más de 1 si el equipo gana y pierde tiempo (por instrucción o por grito).</summary>
        private float TimeWasteFactor(TeamState team)
        {
            float waste = team.Shout == TouchlineShout.WasteTime ? 1f : 0f;
            if (Teams[team.Index].Stats.Goals > Teams[1 - team.Index].Stats.Goals)
            {
                waste = Math.Max(waste, team.Style.TimeWasting);
            }

            if (AiChasing(team))
            {
                return Config.Endgame.ChaseRestartFactor; // pierde y se acaba: va corriendo a sacar
            }

            if (AiProtecting(team))
            {
                waste = Math.Max(waste, Config.Endgame.ProtectTimeWasting);
            }

            return 1f + (Config.Coach.WasteTimeDelayFactor - 1f) * waste;
        }
    }
}

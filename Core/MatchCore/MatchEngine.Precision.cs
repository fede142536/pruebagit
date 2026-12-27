using System;
using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.MatchCore
{
    /// <summary>Estado de la barra de precisión, para dibujarla (<see cref="MatchEngine.Precision"/>).</summary>
    public struct PrecisionBar
    {
        /// <summary>El que patea está tomando carrera: la barra se ve.</summary>
        public bool Visible;
        /// <summary>La persona ya frenó la aguja.</summary>
        public bool Struck;
        /// <summary>Dónde está la aguja (0 a 1).</summary>
        public float Needle;
        /// <summary>Medio del verde (0 a 1).</summary>
        public float Spot;
        /// <summary>Medio ancho del verde.</summary>
        public float Half;
        /// <summary>Cuánto le erró: 0 en el verde, hasta −1 si fue temprano y hasta 1 si fue tarde.</summary>
        public float Miss;
    }

    /// <summary>
    /// Barra de precisión (D-309): al soltar TIRO en un penal o un tiro libre con mira, el que patea toma carrera y una aguja recorre la barra. El segundo
    /// toque la frena: en el verde, la pelota va a donde se apuntó; antes, sale mordida y se cierra; después, se abre y se levanta. Sin segundo toque es
    /// como llegar tarde.
    /// </summary>
    public sealed partial class MatchEngine
    {
        private PrecisionBar _bar;
        private float _runUpSeconds = 1f;

        /// <summary>Barra de precisión del remate en curso.</summary>
        public PrecisionBar Precision => _bar;

        /// <summary>Punto del plano del arco que corresponde a la mira de la persona: llega a los palos y también afuera.</summary>
        /// <param name="side">De −1 a 1 a lo ancho (Y del campo): los extremos quedan por afuera de los palos.</param>
        /// <param name="height">De 0 (al ras) a 1 (por encima del travesaño).</param>
        /// <param name="y">Metros desde el medio del arco.</param>
        /// <param name="z">Altura (m).</param>
        public void TakeAim(float side, float height, out float y, out float z)
        {
            y = MathUtil.Clamp(side, -1f, 1f) * Pitch.GoalHalfWidth * (1f + Config.Precision.AimPastPost);
            z = MathUtil.Lerp(Config.Penalty.AimLow, Pitch.GoalHeight * (1f + Config.Precision.AimOverBar), MathUtil.Clamp01(height));
        }

        private void HidePrecision() => _bar = default;

        /// <summary>Prepara la barra: el verde es más ancho cuanto mejor es el que patea y más angosto a toda fuerza o de lejos.</summary>
        private void ShowPrecision(MatchPlayer p, TeamState team, float power)
        {
            PrecisionConfig c = Config.Precision;
            float skill = 0.5f * (p.Skill(AttributeId.Finishing) + p.Skill(AttributeId.Composure));
            float distance = Vec2.Distance(_restart.Position, Pitch.GoalCenter(team.AttackDirection));
            float half = MathUtil.Lerp(c.HalfPoor, c.HalfFine, skill) * (1f - c.PowerShrink * power * power)
                         * (1f + c.LevelEase * (1f - team.Difficulty.PlayerErrorScale))
                         * MathUtil.Clamp01(1f - c.FarShrink * MathF.Max(0f, distance - c.FarFrom));
            _bar = new PrecisionBar { Visible = true, Spot = MathUtil.Lerp(c.SpotFrom, c.SpotTo, _rng.NextFloat()), Half = half };
            ForgetStrike(team);
        }

        private static void ForgetStrike(TeamState team)
        {
            MatchInput i = team.Input;
            i.Strike = false;
            team.Input = i;
        }

        /// <summary>Un paso de la aguja; el toque la deja donde está.</summary>
        /// <param name="team">Equipo del que patea.</param>
        /// <param name="share">Parte de la carrera que ya hizo (0 a 1).</param>
        private void TickPrecision(TeamState team, float share)
        {
            if (!_bar.Visible || _bar.Struck)
            {
                return;
            }

            PrecisionConfig c = Config.Precision;
            _bar.Needle = MathUtil.Clamp01((share - c.Start) / (1f - c.Start));
            float off = _bar.Needle - _bar.Spot, away = MathF.Max(0f, MathF.Abs(off) - _bar.Half);
            _bar.Miss = MathF.Sign(off) * MathUtil.Clamp01(away / c.MissRange);
            _bar.Struck = team.Input.Strike && _bar.Needle > 0f;
            ForgetStrike(team);
        }

        /// <summary>Lo que se corre el remate por no pegarle en el verde, y cuánto queda del error de siempre.</summary>
        /// <param name="distance">Metros hasta el arco.</param>
        /// <param name="y">Punto apuntado a lo ancho: se corrige.</param>
        /// <param name="z">Altura apuntada: se corrige.</param>
        /// <param name="speed">Velocidad de salida: un remate mordido pierde fuerza.</param>
        /// <returns>Parte del error de siempre que se conserva.</returns>
        private float SpoilTheShot(float distance, ref float y, ref float z, ref float speed)
        {
            if (!_bar.Visible)
            {
                return 1f;
            }

            PrecisionConfig c = Config.Precision;
            float miss = _bar.Miss, size = MathF.Abs(miss);
            if (size <= 0f)
            {
                return c.GreenError;
            }

            float outward = MathF.Abs(y) > c.MiddleShare * Pitch.GoalHalfWidth ? MathF.Sign(y) : _rng.NextFloat() < 0.5f ? -1f : 1f; // apuntando al medio se va para cualquier lado
            y += outward * miss * MathF.Tan(c.MissSideDeg * MathUtil.Deg2Rad) * distance;
            z = MathF.Max(Config.Ball.Radius, z + miss * MathF.Tan((miss > 0f ? c.MissHighDeg : c.MissLowDeg) * MathUtil.Deg2Rad) * distance);
            speed *= miss < 0f ? 1f - c.MissSpeed * size : 1f;
            return MathUtil.Lerp(c.NearError, 1f, size);
        }
    }
}

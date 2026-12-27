using System;
using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.MatchCore
{
    /// <summary>Particularidades de cada formación dentro del partido (D-295): ver <see cref="FormationProfile"/>.</summary>
    public sealed partial class MatchEngine
    {
        private static readonly FormationProfile PlainShape = new FormationProfile();

        /// <summary>Toma las particularidades de los dibujos en uso (con y sin pelota) y recalcula el estilo.</summary>
        private void RefreshShape(TeamState t)
        {
            t.AttackShape = ShapeOf(t.Formation);
            t.DefendShape = ShapeOf(t.DefensiveFormation ?? t.Formation);
            RefreshStyle(t);
        }

        private FormationProfile ShapeOf(Formation formation)
        {
            foreach (FormationProfile shape in Config.Shapes)
            {
                if (shape.Name == formation.Name)
                {
                    return shape;
                }
            }

            return PlainShape; // la cancha cerrada y los dibujos sin particularidades
        }

        // Lo que cambia cómo juega. Dónde se para cada uno (ancho, altura de la línea, bloque) va en ComputeAnchor: depende de quién tiene la pelota.
        private static void ApplyShape(TeamState t)
        {
            TeamStyle s = t.Style;
            FormationProfile with = t.AttackShape;
            s.Directness = MathUtil.Clamp01(s.Directness + with.Directness);
            s.Risk = MathUtil.Clamp01(s.Risk + with.Risk);
            s.Tempo = MathUtil.Clamp01(s.Tempo + with.Tempo);
            s.PressIntensity = MathUtil.Clamp01(s.PressIntensity + t.DefendShape.PressIntensity);
        }

        private static bool IsWideRole(Position role) =>
            role == Position.LeftMidfielder || role == Position.RightMidfielder || role == Position.LeftWinger || role == Position.RightWinger;

        private static bool IsMiddleRole(Position role) =>
            role == Position.CentralMidfielder || role == Position.AttackingMidfielder || role == Position.DefensiveMidfielder;

        /// <summary>Corrimiento a lo largo que la formación le da a este puesto sin la pelota (fracción del largo).</summary>
        private static float ShapeAdvance(TeamState team, Position role, PlayState state)
        {
            if (state != PlayState.Defending)
            {
                return 0f;
            }

            return IsWideRole(role) ? -team.DefendShape.WideDrop : role == Position.Striker ? team.DefendShape.StrikerStay : 0f;
        }

        /// <summary>Factor de apertura que la formación le da a este puesto con la pelota.</summary>
        private static float ShapeWidth(TeamState team, Position role, PlayState state)
        {
            if (state != PlayState.Attacking)
            {
                return 1f;
            }

            return IsWideRole(role) ? team.AttackShape.WideWidth : IsMiddleRole(role) ? team.AttackShape.MiddleWidth : 1f;
        }

        /// <summary>Lo que suma un pase por llevar el juego donde le gusta a la formación: afuera o adentro (de −1 en el medio a +1 sobre la raya).</summary>
        private float ShapeZoneBonus(TeamState team, Vec2 point) =>
            Config.Ai.WingPlayWeight * team.AttackShape.WingPlay * (2f * MathF.Abs(point.Y) / Pitch.HalfWidth - 1f);

        /// <summary>Cuánto se aleja de su puesto a buscar el espacio según la formación.</summary>
        private static float ShapeRun(TeamState team, Position role)
        {
            FormationProfile shape = team.AttackShape;
            return role == Position.LeftBack || role == Position.RightBack ? shape.FullbackRun : IsWideRole(role) ? shape.WideRun : IsMiddleRole(role) ? shape.MiddleRun : 1f;
        }
    }
}

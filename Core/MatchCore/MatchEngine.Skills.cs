using System;
using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.MatchCore
{
    // Lo que cada atributo cambia en la cancha de once (D-343): definición, tiro, pase, visión y sacrificio.
    public sealed partial class MatchEngine
    {
        /// <summary>Factor de error de un golpeo: 1 al nivel de referencia, menos con más calidad y más con menos.</summary>
        private float ErrorBySkill(float skill, float weight)
        {
            SkillConfig s = Config.Skills;
            return FullSided ? MathUtil.Clamp(1f + weight * (s.Pivot - skill), s.ErrorLeast, s.ErrorMost) : 1f;
        }

        /// <summary>Calidad con la que da un pase: en los largos pesa también la visión.</summary>
        private float PassVision(MatchPlayer p, float distance)
        {
            float passing = PassingSkill(p);
            if (!FullSided || p.IsKeeper)
            {
                return passing;
            }

            SkillConfig s = Config.Skills;
            float far = 0.5f * MathUtil.Clamp01((distance - s.LongFrom) / (s.LongFull - s.LongFrom));
            return MathUtil.Lerp(passing, p.Skill(AttributeId.Vision), far);
        }

        /// <summary>Calidad del pase para el que lo recibe y para el que lo quiere cortar: técnica más elegir bien el momento y el lugar.</summary>
        private float PassQuality(MatchPlayer p) => p.IsKeeper ? PassingSkill(p) : MathUtil.Lerp(PassingSkill(p), p.Skill(AttributeId.Vision), Config.Skills.VisionShare);

        /// <summary>A cuántos metros del palo apunta la IA: el que define bien la pone más cerca.</summary>
        private float CornerMargin(MatchPlayer p, float margin)
        {
            SkillConfig s = Config.Skills;
            return FullSided ? MathF.Max(s.CornerLeast, margin + s.CornerMargin * (s.Pivot - p.Skill(AttributeId.Finishing))) : margin;
        }

        /// <summary>
        /// La chance de atajar según quién remató en juego (los penales y los tiros libres tienen lo suyo): el que define bien le saca una parte al arquero y el que define mal se la regala.
        /// </summary>
        private float AgainstShooter(float chance)
        {
            MatchPlayer p = LastToucher;
            if (!FullSided || !_shotLive || _shotFromSpot || _shotOverWall || _shootout != null || p == null)
            {
                return chance;
            }

            float edge = Config.Skills.BeatKeeper * (0.5f * (p.Skill(AttributeId.Finishing) + p.Skill(AttributeId.Shooting)) - Config.Skills.Pivot);
            return edge >= 0f ? chance * (1f - MathF.Min(1f, edge)) : chance - edge * (1f - chance);
        }

        /// <summary>Un pase mal dado se controla peor; uno bien dado, mejor.</summary>
        private float FeedError(MatchPlayer receiver)
        {
            MatchPlayer from = LastToucher;
            return _passActive && from != null && from != receiver && from.Team == receiver.Team ? ErrorBySkill(PassQuality(from), Config.Skills.FeedQuality) : 1f;
        }

        /// <summary>Hasta dónde llega un rival a cortar el pase en viaje: el bien dado pasa lejos de su pierna; el mal dado se le regala.</summary>
        private float CutReach(MatchPlayer rival)
        {
            MatchPlayer from = LastToucher;
            return _passActive && _passTeam != rival.Team && from != null && from.Team == _passTeam ? ErrorBySkill(PassQuality(from), Config.Skills.CutReach) : 1f;
        }

        /// <summary>Ve (o no) el pase al espacio en esta decisión, según su visión.</summary>
        private bool SeesThrough(MatchPlayer p)
        {
            SkillConfig s = Config.Skills;
            return _rng.NextFloat() < s.SeeThrough + s.SeeThroughSpread * (p.Skill(AttributeId.Vision) - s.Pivot);
        }

        /// <summary>Cuánto busca al compañero libre, según su visión.</summary>
        private float FreeMateWeight(MatchPlayer p) => !FullSided ? Config.Ai.FreeTeammateWeight
            : Config.Ai.FreeTeammateWeight * MathF.Max(0f, 1f + Config.Skills.SeeFree * (p.Skill(AttributeId.Vision) - Config.Skills.Pivot));

        /// <summary>Velocidad sin la pelota según el sacrificio: el que se mata corre más, el que no, trota.</summary>
        private float WorkSpeed(MatchPlayer p, float speed) => !FullSided || p.IsKeeper || speed <= 0f ? speed
            : MathUtil.Clamp(speed * (1f + Config.Skills.WorkSpeed * (p.Skill(AttributeId.WorkRate) - Config.Skills.Pivot)), 0f, 1f);

        /// <summary>El cansado guarda fuerzas: trota más despacio, pero la carrera a fondo la hace igual (con lo que le queda).</summary>
        private float Pacing(MatchPlayer p, float speed) => speed >= 1f ? speed : speed * (1f - Config.Player.TiredPace * p.Fatigue);

        /// <summary>Parte del repliegue que hace un volante según su sacrificio (0..1).</summary>
        private float WorkDrop(MatchPlayer p) =>
            MathUtil.Lerp(Config.Skills.WorkDropLeast, 1f, MathUtil.Clamp01(p.Skill(AttributeId.WorkRate) / Config.Skills.Pivot));

        /// <summary>Metros que le suma o le resta el sacrificio al que sale a tomar a un rival suelto.</summary>
        private float WorkReach(MatchPlayer p) => Config.Skills.WorkReach * (p.Skill(AttributeId.WorkRate) - Config.Skills.Pivot);
    }
}

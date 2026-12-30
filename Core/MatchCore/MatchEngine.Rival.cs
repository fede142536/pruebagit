using System;
using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.MatchCore
{
    // El rival de la persona en cancha de once: sale a jugar y reacciona cuando lo dominan; si es él quien domina, afloja (D-262).
    public sealed partial class MatchEngine
    {
        private readonly float[] _push = new float[2]; // segundos recientes de cada equipo con la pelota en campo rival (memoria corta)
        private float _rivalDrive;

        /// <summary>Es la IA que juega contra una persona en cancha de once.</summary>
        private bool FacesHuman(TeamState team) => FullSided && !team.IsHuman && Teams[1 - team.Index].IsHuman;

        /// <summary>
        /// Reacción del rival de la persona, de −1 (domina él: afloja) a 1 (lo están dominando: va con todo). Sale de quién viene teniendo la pelota
        /// en campo contrario y de la diferencia de goles; 0 en partidos sin una persona de un solo lado o en cancha chica.
        /// </summary>
        public float RivalDrive => _rivalDrive;

        /// <summary>Anota quién está atacando.</summary>
        private void UpdateRivalPush(float dt)
        {
            float decay = 1f - dt / Config.Rival.MemorySeconds;
            _push[0] *= decay;
            _push[1] *= decay;
            if (Owner != null && Pitch.Progress(Teams[Owner.Team].AttackDirection, Ball.Pos.X) >= Config.Rival.AttackProgress)
            {
                _push[Owner.Team] += dt;
            }
        }

        /// <summary>El rival mide cada tanto cómo viene el partido y ajusta cuánto arriesga.</summary>
        /// <param name="team">Equipo de la IA.</param>
        /// <param name="mentality">Mentalidad que pide el resultado; se devuelve la que va a usar.</param>
        private void ReactToTheMatch(TeamState team, ref Mentality mentality)
        {
            RivalConfig c = Config.Rival;
            float theirs = _push[1 - team.Index], own = _push[team.Index];
            float dominated = (theirs - own) / (theirs + own + c.EvenSeconds);
            float drive = c.PushWeight * dominated - c.GoalWeight * GoalDifference(team);
            _rivalDrive = MathUtil.Clamp(drive, -1f, 1f) * team.Difficulty.Reaction;
            if (mentality == Mentality.Defensive || mentality == Mentality.VeryDefensive)
            {
                return; // cuida la ventaja sobre la hora
            }

            // Una vez que fue con todo sigue así hasta que el partido se empareje: cambiar de idea a cada rato no se entiende.
            if (_rivalDrive >= (team.Mentality == Mentality.VeryAttacking ? c.AllOutUntil : c.AllOutDrive))
            {
                mentality = Mentality.VeryAttacking;
            }
            else if (_rivalDrive > -c.EaseDrive && mentality == Mentality.Balanced)
            {
                mentality = Mentality.Attacking; // sale a jugar: no espera atrás a ver qué hace la persona
            }
        }

        /// <summary>
        /// En los niveles altos el rival de la persona juega por encima de su plantel: compensa parte de la diferencia de calidad con técnica y cabeza. El cuerpo es el de siempre.
        /// </summary>
        private void RaiseCraft(TeamState team)
        {
            if (!FacesHuman(team))
            {
                foreach (MatchPlayer p in team.Players)
                {
                    p.Craft = 0f;
                }

                return;
            }

            float gap = MathF.Max(0f, KnowHow(Teams[1 - team.Index]) - KnowHow(team));
            float craft = team.Difficulty.Craft + team.Difficulty.Rise * gap;
            foreach (MatchPlayer p in team.Players)
            {
                p.Craft = craft;
            }
        }

        // Promedio de lo técnico y lo mental de los que juegan, sin lo que suma el nivel.
        private static float KnowHow(TeamState team)
        {
            float sum = 0f;
            int count = 0;
            foreach (MatchPlayer p in team.Players)
            {
                if (p.SentOff || p.IsKeeper)
                {
                    continue;
                }

                foreach (AttributeId id in Craftwork)
                {
                    sum += MathUtil.Skill01(p.Attr[id]);
                    count++;
                }
            }

            return count == 0 ? 0f : sum / count;
        }

        private static readonly AttributeId[] Craftwork =
        {
            AttributeId.Passing, AttributeId.Dribbling, AttributeId.FirstTouch, AttributeId.Tackling, AttributeId.Positioning, AttributeId.Decisions, AttributeId.Composure
        };

        /// <summary>Multiplica la chance de sacarle la pelota al rival de la persona: según el nivel; reaccionando la cuida mejor y, cuando domina, se confía.</summary>
        private float RivalKeepsBall(MatchPlayer owner) =>
            FacesHuman(Teams[owner.Team]) ? Teams[owner.Team].Difficulty.LoseBall * (1f - (_rivalDrive > 0f ? Config.Rival.KeepBall : Config.Rival.Ease) * _rivalDrive) : 1f;

        /// <summary>Multiplica el error de los pases del rival de la persona según su reacción.</summary>
        private float RivalPassError(TeamState team) =>
            FacesHuman(team) ? 1f - (_rivalDrive > 0f ? Config.Rival.Sharpness : Config.Rival.Ease) * _rivalDrive : 1f;
    }
}

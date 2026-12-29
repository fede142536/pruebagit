using System;
using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.MatchCore
{
    // Defender al que encara en cancha de once: sale el que está del lado del arco, otro lo cubre y los demás se cierran (D-268).
    public sealed partial class MatchEngine
    {
        private bool _runner; // el poseedor corre hacia el arco rival
        private int _crowd;          // rivales que encierran al que lleva la pelota
        private float _scramble;     // lo que queda del rato que sigue a una barrida que tocó la pelota (s)
        private bool _shotFromSpot; // el último golpeo fue un penal

        /// <summary>Anota si el poseedor viene encarando.</summary>
        private void WatchRunner()
        {
            _runner = FullSided && Owner != null && !Owner.IsKeeper && Teams[Owner.Team].AttackDirection * Owner.Velocity.X >= Config.Duel.RunSpeed;
        }

        /// <summary>Cuenta en cada paso los rivales de campo, de pie, que encierran al que lleva la pelota.</summary>
        private void WatchCrowd(float dt)
        {
            _scramble = MathF.Max(0f, _scramble - dt);
            _crowd = 0;
            float range = Config.Duel.CrowdRange;
            if (Owner == null || Owner.IsKeeper || range <= 0f)
            {
                return;
            }

            TeamState rivals = Teams[1 - Owner.Team];
            for (int i = rivals.FirstOutfield; i < rivals.Players.Length; i++)
            {
                MatchPlayer p = rivals.Players[i];
                _crowd += !p.SentOff && p.RecoverTimer <= 0f && Vec2.Distance(p.Pos, Owner.Pos) <= range ? 1 : 0;
            }
        }

        /// <summary>Lo que suma a una entrada tener encerrado al que lleva la pelota: entre varios se la sacan, sea de la IA o de la persona.</summary>
        private float CrowdBonus() => MathF.Min(Config.Duel.CrowdMost, Config.Duel.CrowdStep * Encloses);

        /// <summary>Cuántos escalones de encierro hay: 0 mientras no lleguen a <see cref="DuelConfig.CrowdFrom"/>.</summary>
        private int Encloses => Math.Max(0, _crowd - Config.Duel.CrowdFrom + 1);

        /// <summary>Multiplica las faltas: menos si lo tienen encerrado y muchas menos en el rebote de una barrida.</summary>
        private float CleanDuel() =>
            1f / (1f + Config.Duel.CrowdFoulCut * Encloses) * (_scramble > 0f ? Config.Duel.ScrambleFoulScale : 1f);

        /// <summary>El que está al lado del que lleva la pelota también mete el pie, aunque no sea el que salió a presionar: antes lo miraban de a tres.</summary>
        private bool JoinsIn(MatchPlayer p, TeamState team) =>
            Encloses > 0 && Vec2.Distance(p.Pos, Owner.Pos) <= Config.Duel.JoinRange && !(team.IsHuman && p == team.Controlled) && AiShouldTackle(p, team);

        /// <summary>Distancia de un punto al arco que defiende un equipo.</summary>
        private float ToOwnGoal(TeamState team, Vec2 at) => Vec2.Distance(at, Pitch.GoalCenter(team.DefendedEnd));

        /// <summary>El poseedor ya lo pasó: queda más lejos de su arco que la pelota.</summary>
        private bool Beaten(MatchPlayer p) =>
            ToOwnGoal(Teams[p.Team], p.Pos) > ToOwnGoal(Teams[p.Team], Owner.Pos) + Config.Duel.BeatenMargin;

        /// <summary>Velocidad con la pelota en los pies respecto de correr sin ella: un poco menos, según el regate.</summary>
        private float CarryPace(MatchPlayer p) =>
            FullSided && p == Owner && !KeeperHolding(p) ? Config.Duel.CarrySpeed + Config.Duel.CarrySkill * p.Skill(AttributeId.Dribbling) : 1f;

        /// <summary>Multiplica la chance de la IA de sacarle la pelota a una persona según el nivel.</summary>
        private float DuelScale(MatchPlayer tackler) => FacesHuman(Teams[tackler.Team]) ? Teams[tackler.Team].Difficulty.Duel : 1f;

        /// <summary>
        /// El que está entre el que encara y el arco le sale cuando lo tiene cerca, aunque venga retrocediendo: se planta y va a la pelota en vez de
        /// acompañarlo hasta el área. Solo contra una persona: entre equipos de la IA el que conduce ya suelta la pelota cuando lo encaran.
        /// </summary>
        private bool StandsUpTo(MatchPlayer p) =>
            _runner && FacesHuman(Teams[p.Team]) && !Beaten(p) && Vec2.Distance(p.Pos, Owner.Pos) <= Config.Duel.EngageDistance;

        /// <summary>Lo que suma el arquero de la IA al atajarle a una persona: según el nivel, y más cuanto más encima del que patea está (achicó). Los penales no cambian.</summary>
        private float KeeperAgainstHuman(MatchPlayer keeper)
        {
            TeamState team = Teams[keeper.Team];
            if (!FacesHuman(team) || !_shotLive || _shotFromSpot || _shootout != null)
            {
                return 0f;
            }

            float close = 1f - MathUtil.Clamp01(_keeperGapAtShot / Config.Duel.KeeperCloseRange);
            return team.Difficulty.KeeperSave * (1f + Config.Duel.KeeperCloseBonus * close);
        }

        /// <summary>
        /// Mientras alguien encara, los que no lo marcan se cierran sobre el camino al arco y los superados vuelven a fondo: nadie mira caminando.
        /// </summary>
        /// <param name="p">Defensor sin otra tarea.</param>
        /// <param name="team">Su equipo.</param>
        /// <param name="target">Su lugar; se corre hacia el camino al arco.</param>
        /// <returns>Verdadero si tiene que ir corriendo.</returns>
        private bool CloseDown(MatchPlayer p, TeamState team, ref Vec2 target)
        {
            DuelConfig c = Config.Duel;
            if (!_runner || p.ManMark != null || ToOwnGoal(team, Owner.Pos) > c.CloseRange)
            {
                return false;
            }

            float near = 1f - MathUtil.Clamp01(Vec2.Distance(p.Pos, Owner.Pos) / c.CloseReach);
            if (near <= 0f || IsAttackingRole(p.Role) && Beaten(p))
            {
                return false;
            }

            Vec2 goal = Pitch.GoalCenter(team.DefendedEnd);
            MathUtil.DistancePointSegment(target, Owner.Pos, goal, out float along);
            Vec2 onWay = Vec2.Lerp(Owner.Pos, goal, MathF.Max(along, 0.25f));
            float weight = FacesHuman(team) ? c.CloseWeight : c.CloseWeightAi;
            target = Vec2.Lerp(target, onWay, weight * MathF.Min(1f, 2f * near) * MathF.Min(1f, team.Difficulty.Duel));
            return true;
        }
    }
}

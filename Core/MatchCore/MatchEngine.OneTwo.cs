using System;
using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.MatchCore
{
    // Jugadas entre compañeros: la pared (paso y voy), la marca personal elegida por el DT y las llegadas ensayadas del córner.
    public sealed partial class MatchEngine
    {
        private MatchPlayer _oneTwoRunner, _oneTwoPartner;
        private float _oneTwoTimer;
        private float _oneTwoHeld;

        /// <summary>Jugador que tocó y salió corriendo a buscar la devolución de una pared; null si no hay una en curso.</summary>
        public MatchPlayer OneTwoRunner => _oneTwoRunner;

        /// <summary>Compañero que tiene que devolver la pared; null si no hay una en curso o si ya la devolvió.</summary>
        public MatchPlayer OneTwoPartner => _oneTwoPartner;

        /// <summary>
        /// Pared pedida por la persona: toca al compañero apuntado y el que tocó pica al espacio; el compañero se la devuelve
        /// de primera si el carril está libre. Mientras dura, la persona sigue manejando al que pica.
        /// </summary>
        private void HumanOneTwo(MatchPlayer p, TeamState team, MatchInput input)
        {
            if (!ChooseHumanTarget(p, team, input, false, 0f, out Vec2 point, out MatchPlayer target, Config.Moves.OneTwoMaxDistance) || target == null || target.IsKeeper)
            {
                return;
            }

            KickPass(p, point, target, false, true, float.MaxValue);
            StartOneTwo(p, target);
        }

        /// <summary>La IA convierte algunos pases cortos en pared cuando tiene un rival encima por delante.</summary>
        private void MaybeAiOneTwo(MatchPlayer p, MatchPlayer target)
        {
            MovesConfig m = Config.Moves;
            TeamState team = Teams[p.Team];
            if (team.IsHuman || target == null || target.IsKeeper || p.IsKeeper || Owner != null || _restartKick
                || Vec2.Distance(p.Pos, target.Pos) > m.OneTwoMaxDistance
                || Pitch.Progress(team.AttackDirection, p.Pos.X) < m.AiOneTwoMinProgress
                || NearestOpponentDistance(p.Pos, p.Team) > m.AiOneTwoPressure)
            {
                return;
            }

            if (_rng.NextFloat() < m.AiOneTwoRate * p.Skill(AttributeId.Passing))
            {
                StartOneTwo(p, target);
            }
        }

        private void StartOneTwo(MatchPlayer runner, MatchPlayer partner)
        {
            MovesConfig m = Config.Moves;
            _oneTwoRunner = runner;
            _oneTwoPartner = partner;
            _oneTwoTimer = m.OneTwoSeconds;
            _oneTwoHeld = 0f;
            OrderRun(runner, new Vec2(runner.Pos.X + Teams[runner.Team].AttackDirection * m.OneTwoRun, runner.Pos.Y), m.OneTwoSeconds);
        }

        /// <summary>Manda a un jugador a correr a un punto durante unos segundos, sin quedar en fuera de juego.</summary>
        private void OrderRun(MatchPlayer p, Vec2 target, float seconds)
        {
            TeamState team = Teams[p.Team];
            float dir = team.AttackDirection;
            float limit = RunLimit(team);
            if (dir * target.X > dir * limit && dir * target.X > dir * Ball.Pos.X)
            {
                target.X = dir * MathF.Max(dir * limit, dir * Ball.Pos.X);
            }

            p.RunOrderTarget = Pitch.Clamp(target, Config.Tuning.TargetMargin);
            p.RunOrderTimer = seconds;
            p.DecisionTimer = 0f;
        }

        private void ClearOneTwo()
        {
            _oneTwoRunner = _oneTwoPartner = null;
        }

        /// <summary>La pared termina si vence el tiempo, si el balón cae en un tercero o en el rival, o si se para el juego.</summary>
        private void UpdateOneTwo(float dt)
        {
            if (_oneTwoRunner == null)
            {
                return;
            }

            _oneTwoTimer -= dt;
            if (Owner != null && Owner == _oneTwoPartner)
            {
                _oneTwoHeld += dt;
            }

            if (Phase != MatchPhase.Playing || _oneTwoTimer <= 0f || _oneTwoHeld > Config.Moves.OneTwoMaxHold
                || (Owner != null && Owner != _oneTwoPartner) || _oneTwoRunner.SentOff || (_oneTwoPartner != null && _oneTwoPartner.SentOff)
                || Teams[_oneTwoRunner.Team].Input.Switch)
            {
                ClearOneTwo();
            }
        }

        /// <summary>
        /// El que hace de pared devuelve el balón en cuanto el carril hacia el que pica está libre. Devuelve verdadero si ya
        /// jugó o si todavía espera el momento (entonces no decide otra cosa).
        /// </summary>
        private bool TryReturnOneTwo(MatchPlayer p)
        {
            if (p != _oneTwoPartner || _oneTwoRunner == null)
            {
                return false;
            }

            MatchPlayer runner = _oneTwoRunner;
            Vec2 origin = Ball.Pos.Horizontal;
            Vec2 point = Pitch.Clamp(PassTargetPoint(origin, runner), -Config.Tuning.SafeMarginToLine);
            float distance = Vec2.Distance(origin, point);
            TeamState team = Teams[p.Team];
            bool offside = !_offsideExempt && Config.Rules.Offside && Rules.IsOffsidePosition(team.AttackDirection, runner.Pos.X, origin.X, team.OffsideLine);
            if (offside || distance < Config.Ai.PassMinDistance || distance > Config.Moves.OneTwoReturnDistance || PassLaneSlack(origin, point, distance, p.Team) > 0f)
            {
                return true; // aguanta un instante a que se abra (UpdateOneTwo corta la espera)
            }

            // La devolución va en camino: el que pica sigue hasta el balón (aunque la persona haya soltado el joystick).
            _oneTwoPartner = null;
            _oneTwoTimer = Config.Moves.OneTwoReturnSeconds;
            runner.RunOrderTarget = point;
            runner.RunOrderTimer = _oneTwoTimer;
            KickPass(p, point, runner, false, team.IsHuman, float.MaxValue);
            return true;
        }

        /// <summary>
        /// Marca personal: un jugador de campo sigue a un rival elegido mientras el equipo defiende, en vez de cuidar su zona.
        /// Se pierde si uno de los dos sale o es expulsado.
        /// </summary>
        /// <param name="marker">El que marca.</param>
        /// <param name="rival">A quién sigue; null la quita.</param>
        /// <returns>Falso si la pareja no vale (arqueros, mismo equipo o expulsados).</returns>
        public bool SetManMark(MatchPlayer marker, MatchPlayer rival)
        {
            if (marker == null || marker.IsKeeper || marker.SentOff)
            {
                return false;
            }

            if (rival != null && (rival.Team == marker.Team || rival.IsKeeper || rival.SentOff))
            {
                return false;
            }

            if (rival != null)
            {
                foreach (MatchPlayer mate in Teams[marker.Team].Players)
                {
                    if (mate.ManMark == rival)
                    {
                        mate.ManMark = null; // un solo marcador por rival
                    }
                }
            }

            marker.ManMark = rival;
            _planTimer = 0f;
            return true;
        }

        /// <summary>Punto desde el que sigue a su marca personal: del lado del arco propio, casi pegado.</summary>
        private Vec2 ManMarkSpot(MatchPlayer p) =>
            p.ManMark.Pos + (Pitch.GoalCenter(Teams[p.Team].DefendedEnd) - p.ManMark.Pos).Normalized * Config.Tuning.ManMarkDistance;

        /// <summary>Asigna las marcas personales vigentes antes que las de zona.</summary>
        private void ApplyManMarks(TeamState team)
        {
            for (int i = team.FirstOutfield; i < team.Players.Length; i++)
            {
                MatchPlayer p = team.Players[i];
                if (p.ManMark == null)
                {
                    continue;
                }

                if (p.SentOff || p.ManMark.SentOff)
                {
                    p.ManMark = null;
                    continue;
                }

                if (p.ManMark == Owner)
                {
                    if (Vec2.Distance(p.Pos, Owner.Pos) <= Config.Ai.ManMarkPressDistance)
                    {
                        team.Presser = p; // su hombre tiene el balón: sale él
                    }

                    continue;
                }

                _claimed[p.ManMark.Index] = true;
                p.MarkTarget = p.ManMark;
            }
        }

        /// <summary>Córner «llegada desde atrás»: al patear, los atacantes arrancan a la vez, cada uno a un lugar distinto del área.</summary>
        private void StartCornerRuns(MatchPlayer taker)
        {
            if (_restart.Kind != RestartKind.Corner || _cornerRoutine != CornerRoutine.LateRuns)
            {
                return;
            }

            TeamState team = Teams[taker.Team];
            float goalSign = team.AttackDirection;
            float postSide = _restart.Position.Y >= 0f ? 1f : -1f;
            for (int i = team.FirstOutfield; i < team.Players.Length; i++)
            {
                MatchPlayer p = team.Players[i];
                if (p == taker || p.SentOff || _boxRole[p.Index] != BoxRole.Box)
                {
                    continue; // los que esperan el rebote y los que cuidan la contra no se mueven
                }

                // Reparto: primer palo, punto penal y segundo palo.
                int order = _boxOrder[p.Index];
                float y = postSide * (1 - order % 3) * Pitch.GoalHalfWidth;
                float depth = order % 3 == 1 ? Config.Pitch.PenaltySpotDistance : Config.Tuning.BoxAttackDepth;
                p.RunOrderTarget = new Vec2(goalSign * (Pitch.HalfLength - depth), y);
                p.RunOrderTimer = Config.Moves.CornerRunSeconds;
                p.DecisionTimer = 0f;
            }
        }

        /// <summary>El que espera el córner al borde del área: el mejor pateador de campo que no saca.</summary>
        private MatchPlayer EdgeCornerPlayer(TeamState team)
        {
            MatchPlayer best = null;
            float bestSkill = float.MinValue;
            for (int i = 2; i < team.Players.Length; i++)
            {
                MatchPlayer p = team.Players[i];
                float skill = p.Skill(AttributeId.Shooting);
                if (!p.SentOff && !p.IsKeeper && p != _taker && skill > bestSkill)
                {
                    bestSkill = skill;
                    best = p;
                }
            }

            return best;
        }

        private Vec2 EdgeCornerSpot(float goalSign, float postSide) =>
            new Vec2(goalSign * (Pitch.HalfLength - Config.Tuning.EdgeCornerDepth), postSide * Config.Tuning.EdgeCornerSide);
    }
}

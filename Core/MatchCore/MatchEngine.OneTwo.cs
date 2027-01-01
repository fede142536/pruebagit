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
        private float _oneTwoRethink;
        private bool _oneTwoShields;
        private bool _oneTwoReturned;

        /// <summary>Jugador que tocó y salió corriendo a buscar la devolución de una pared; null si no hay una en curso.</summary>
        public MatchPlayer OneTwoRunner => _oneTwoRunner;

        /// <summary>Compañero que recibe y tiene que devolver la pared; null si no hay una en curso o si ya la devolvió.</summary>
        public MatchPlayer OneTwoPartner => _oneTwoPartner;

        /// <summary>El que picó quedó solo: habilitado, sin rivales cerca y con el camino del pase libre. Es el momento de devolvérsela.</summary>
        public bool OneTwoRunnerFree => _oneTwoPartner != null && Owner == _oneTwoPartner && CanReachRunner(_oneTwoPartner, out _) && RunnerIsAlone;

        private bool RunnerIsAlone => NearestOpponentDistance(_oneTwoRunner.Pos, _oneTwoRunner.Team) >= Config.Moves.OneTwoFreeDistance;

        /// <summary>
        /// Pared pedida por la persona: toca al compañero apuntado y el que tocó pica al espacio por su cuenta. La persona pasa a manejar al que
        /// recibe y decide cuándo devolverla: puede aguantar la pelota hasta que el otro quede solo (D-293).
        /// </summary>
        private void HumanOneTwo(MatchPlayer p, TeamState team, MatchInput input)
        {
            if (!ChooseHumanTarget(p, team, input, false, 0f, out Vec2 point, out MatchPlayer target, Config.Moves.OneTwoMaxDistance) || target.IsKeeper)
            {
                // No hay nadie donde apunta (o no apuntó): la toca con el mejor ubicado de alrededor, en vez de no hacer nada.
                MatchPlayer mate = OneTwoMateAround(p, team, input);
                if (mate == null)
                {
                    return;
                }

                target = mate;
                point = PassTargetPoint(Ball.Pos.Horizontal, mate);
            }

            bool back = p == _oneTwoPartner && target == _oneTwoRunner;
            if (_practiceOn && Drill == PracticeDrill.WallPass && (_wallRunner == null || !back && p != _wallPartner))
            {
                _wallRunner = p;
                _wallPartner = target;
                _wallReachedPartner = _wallReturning = false;
            }
            KickPass(p, point, target, false, true, float.MaxValue);
            StartOneTwo(p, target);
            _oneTwoReturned = back; // la devuelve y pica él: otra pared encadenada
            team.Controlled = target; // desde ya, para poder pedir la devolución de primera
        }

        /// <summary>El compañero con más aire y mejor camino para una pared, prefiriendo a los que están hacia donde apunta la persona; null si no hay ninguno.</summary>
        private MatchPlayer OneTwoMateAround(MatchPlayer p, TeamState team, MatchInput input)
        {
            MovesConfig m = Config.Moves;
            Vec2 ball = Ball.Pos.Horizontal, aim = input.Move.Length > Config.Tuning.HumanMoveDeadZone ? input.Move.Normalized : Vec2.FromAngle(p.Heading);
            MatchPlayer best = null;
            float bestScore = float.MinValue;
            for (int i = team.FirstOutfield; i < team.Players.Length; i++)
            {
                MatchPlayer mate = team.Players[i];
                float distance = Vec2.Distance(ball, mate.Pos);
                if (mate == p || mate.SentOff || distance < Config.Ai.PassMinDistance || distance > m.OneTwoReturnDistance)
                {
                    continue;
                }

                float score = MathF.Min(m.OneTwoSearchFree, NearestOpponentDistance(mate.Pos, p.Team)) + m.OneTwoAimWeight * Vec2.Dot(aim, (mate.Pos - ball) / distance)
                              - (PassLaneSlack(ball, mate.Pos, distance, p.Team) > 0f ? m.OneTwoLaneCost : 0f) - m.OneTwoFarCost * MathF.Max(0f, distance - m.OneTwoMaxDistance);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = mate;
                }
            }

            return best;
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

            if (_rng.NextFloat() < m.AiOneTwoRate * team.AttackShape.OneTwo * p.Skill(AttributeId.Passing))
            {
                StartOneTwo(p, target);
            }
        }

        private void StartOneTwo(MatchPlayer runner, MatchPlayer partner)
        {
            MovesConfig m = Config.Moves;
            _oneTwoRunner = runner;
            _oneTwoPartner = partner;
            _oneTwoTimer = Teams[runner.Team].IsHuman ? m.HumanOneTwoSeconds : m.OneTwoSeconds;
            _oneTwoHeld = 0f;
            _oneTwoShields = _oneTwoReturned = false;
            _oneTwoRethink = m.OneTwoStraightSeconds; // primero le gana la espalda al que lo marca; después busca el claro
            Vec2 target = new Vec2(runner.Pos.X + Teams[runner.Team].AttackDirection * m.OneTwoRun, runner.Pos.Y);
            // Si le cierran el carril, salir en diagonal por el lado que deja libre la devolución.
            float best = LaneClearance(partner.Pos, target, runner.Team);
            Vec2 chosen = target;
            for (int side = -1; side <= 1; side += 2)
            {
                Vec2 diagonal = Pitch.Clamp(new Vec2(target.X, target.Y + side * m.OneTwoPartnerSpace * 0.5f), Config.Tuning.TargetMargin);
                float gap = LaneClearance(partner.Pos, diagonal, runner.Team);
                if (gap > best && Vec2.Distance(diagonal, partner.Pos) >= m.OneTwoPartnerSpace)
                {
                    best = gap;
                    chosen = diagonal;
                }
            }
            OrderRun(runner, chosen, _oneTwoTimer);
        }

        /// <summary>Manda a un jugador a correr a un punto durante unos segundos, sin quedar en fuera de juego.</summary>
        private void OrderRun(MatchPlayer p, Vec2 target, float seconds)
        {
            TeamState team = Teams[p.Team];
            if (p == team.BreakRunner || p == team.BreakSupport) CancelBreak(team);
            p.RunOrderTarget = Pitch.Clamp(KeepOnside(team, target), Config.Tuning.TargetMargin);
            p.RunOrderTimer = seconds;
            p.DecisionTimer = 0f;
        }

        // Acerca un destino a la línea del fuera de juego si se pasa de ella (y de la pelota).
        private Vec2 KeepOnside(TeamState team, Vec2 target)
        {
            float dir = team.AttackDirection, limit = OnsideLimit(team);
            if (dir * target.X > dir * limit && dir * target.X > dir * Ball.Pos.X)
            {
                target.X = dir * MathF.Max(dir * limit, dir * Ball.Pos.X);
            }

            return target;
        }

        private void ClearOneTwo()
        {
            _oneTwoRunner = _oneTwoPartner = null;
        }

        /// <summary>
        /// Mientras el compañero aguanta la pelota, el que picó busca quedar solo. La pared termina cuando la sueltan, si vence el tiempo, si el balón
        /// cae en un tercero o en el rival, o si se para el juego.
        /// </summary>
        private void UpdateOneTwo(float dt)
        {
            MatchPlayer runner = _oneTwoRunner, partner = _oneTwoPartner;
            if (runner == null)
            {
                return;
            }

            TeamState team = Teams[runner.Team];
            _oneTwoTimer -= dt;
            _oneTwoHeld += partner != null && Owner == partner ? dt : 0f;
            if (partner != null && Owner == null && _oneTwoHeld > 0f && LastToucher == partner)
            {
                _oneTwoReturned = _passTarget == runner;
                runner.RunOrderTimer = _oneTwoReturned ? 0f : runner.RunOrderTimer; // se la devolvió: ya la va a buscar como cualquier pase
                ClearOneTwo();
                return;
            }

            if (Phase != MatchPhase.Playing || _oneTwoTimer <= 0f || (!team.IsHuman && _oneTwoHeld > Config.Moves.OneTwoMaxHold)
                || (Owner != null && Owner != partner) || (Owner == null && LastToucher != null && LastToucher.Team != runner.Team) || runner.SentOff || (partner != null && partner.SentOff) || team.Input.Switch)
            {
                runner.RunOrderTimer = 0f;
                ClearOneTwo();
                return;
            }

            _oneTwoRethink -= dt;
            if (_oneTwoRethink <= 0f && partner != null)
            {
                _oneTwoRethink = Config.Moves.OneTwoRethinkSeconds;
                runner.RunOrderTarget = RunnerSpot(runner, partner, team);
                runner.DecisionTimer = 0f;
            }
        }

        /// <summary>
        /// Adónde sigue la carrera del que picó: entre ir derecho o abrirse a un lado o al otro, el lugar con más aire que además se pueda alcanzar con
        /// un pase desde donde está la pelota, sin pasarle por encima al que recibe (le llevaría su marcador). Pegado a la línea del fuera de juego se mueve a lo ancho.
        /// </summary>
        private Vec2 RunnerSpot(MatchPlayer runner, MatchPlayer partner, TeamState team)
        {
            MovesConfig m = Config.Moves;
            Vec2 from = Owner == partner ? Ball.Pos.Horizontal : partner.Pos, best = runner.RunOrderTarget;
            float bestScore = float.MinValue;
            for (int k = -2; k <= 2; k++)
            {
                Vec2 spot = Pitch.Clamp(KeepOnside(team, runner.Pos + new Vec2(team.AttackDirection * m.OneTwoSearchAhead, k * m.OneTwoSearchWide)), Config.Tuning.TargetMargin);
                float distance = Vec2.Distance(from, spot);
                float score = MathF.Min(m.OneTwoSearchFree, NearestOpponentDistance(spot, team.Index)) - m.OneTwoTurnCost * Math.Abs(k)
                              - (PassLaneSlack(from, spot, distance, team.Index) > 0f ? m.OneTwoLaneCost : 0f)
                              - m.OneTwoFarCost * MathF.Max(0f, distance - m.OneTwoReturnDistance) - m.OneTwoCrowdCost * MathF.Max(0f, m.OneTwoPartnerSpace - MathUtil.DistancePointSegment(partner.Pos, runner.Pos, spot, out _));
                if (score > bestScore)
                {
                    bestScore = score;
                    best = spot;
                }
            }

            return best;
        }

        // Si la devolución se puede hacer ahora: a distancia de pase, habilitado y sin nadie que la corte.
        private bool CanReachRunner(MatchPlayer partner, out Vec2 point)
        {
            MatchPlayer runner = _oneTwoRunner;
            TeamState team = Teams[partner.Team];
            Vec2 origin = Ball.Pos.Horizontal;
            point = Pitch.Clamp(PassTargetPoint(origin, runner), -Config.Tuning.SafeMarginToLine);
            float distance = Vec2.Distance(origin, point);
            bool offside = !_offsideExempt && Config.Rules.Offside && Rules.IsOffsidePosition(team.AttackDirection, runner.Pos.X, origin.X, team.OffsideLine);
            return !offside && distance >= Config.Ai.PassMinDistance && distance <= Config.Moves.OneTwoReturnDistance && PassLaneSlack(origin, point, distance, partner.Team) <= 0f;
        }

        /// <summary>
        /// La IA que hace de pared aguanta la pelota de espaldas al rival más cercano hasta que el que picó queda solo y ahí se la devuelve; si la
        /// aprietan, no espera más: se la da en cuanto el camino está libre. Devuelve verdadero si ya jugó o si todavía espera (entonces no decide otra cosa).
        /// </summary>
        private bool TryReturnOneTwo(MatchPlayer p)
        {
            if (p != _oneTwoPartner || _oneTwoRunner == null)
            {
                return false;
            }

            MovesConfig m = Config.Moves;
            TeamState team = Teams[p.Team];
            if (Vec2.Distance(p.Pos, Pitch.GoalCenter(team.AttackDirection)) <= m.OneTwoOwnShotDistance)
            {
                ClearOneTwo(); // está para patear: decide como siempre (y dársela al que picó sigue siendo una opción)
                return false;
            }

            float pressure = NearestOpponentDistance(p.Pos, p.Team);
            if (!CanReachRunner(p, out Vec2 point) || (!RunnerIsAlone && pressure > m.OneTwoPressDistance))
            {
                HoldForRunner(p, pressure);
                return true; // aguanta a que quede solo (UpdateOneTwo corta la espera)
            }

            // La devolución va en camino: el que pica sigue hasta el balón.
            MatchPlayer runner = _oneTwoRunner;
            _oneTwoPartner = null;
            _oneTwoTimer = m.OneTwoReturnSeconds;
            runner.RunOrderTarget = point;
            runner.RunOrderTimer = _oneTwoTimer;
            KickPass(p, point, runner, false, team.IsHuman, float.MaxValue);
            return true;
        }

        private void HoldForRunner(MatchPlayer p, float pressure)
        {
            p.SpeedFactor = Config.Ai.WalkFraction;
            p.Target = p.Pos;
            _oneTwoShields = pressure < Config.Moves.OneTwoShieldDistance; // pone el cuerpo entre el rival y la pelota
            if (_oneTwoShields)
            {
                MatchPlayer rival = NearestOpponent(p.Pos, p.Team);
                p.Target = Pitch.Clamp(p.Pos + (p.Pos - rival.Pos).Normalized * Config.Moves.OneTwoShieldStep, Config.Tuning.TargetMargin);
            }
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

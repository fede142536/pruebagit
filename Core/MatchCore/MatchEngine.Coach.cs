using System;
using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.MatchCore
{
    // Director técnico en vivo: doble dibujo (con y sin balón), gritos desde el banco, charla del entretiempo y jugadas de
    // pelota parada. Todo cambia datos del equipo que la IA ya usa (estilo, puestos); no hay ramas de «trampa».
    public sealed partial class MatchEngine
    {
        /// <summary>
        /// Formación que el equipo adopta sin balón (por ejemplo, 4-3-3 con balón y 4-4-2 sin él). Debe tener los mismos
        /// puestos que la formación con balón; cada jugador conserva su puesto (índice) en las dos.
        /// </summary>
        /// <param name="team">Equipo.</param>
        /// <param name="formation">Formación sin balón, o null para usar la misma que con balón.</param>
        /// <returns>Falso si la cantidad de puestos no coincide.</returns>
        public bool SetDefensiveFormation(int team, Formation formation)
        {
            TeamState t = Teams[team];
            if (formation != null && formation.Slots.Length != t.Formation.Slots.Length)
            {
                return false;
            }

            t.DefensiveFormation = formation;
            RefreshShape(t);
            _planTimer = 0f;
            return true;
        }

        /// <summary>Elige las jugadas de pelota parada de un equipo.</summary>
        /// <param name="team">Equipo.</param>
        /// <param name="corners">Jugada de córner a favor.</param>
        /// <param name="marking">Marcaje en contra.</param>
        /// <param name="freeKicks">Jugada de tiro libre a favor (null deja la que había).</param>
        public void SetSetPieces(int team, CornerRoutine corners, SetPieceMarking marking, FreeKickRoutine? freeKicks = null)
        {
            Teams[team].Corners = corners;
            if (freeKicks.HasValue)
            {
                Teams[team].FreeKicks = freeKicks.Value;
            }

            Teams[team].Marking = marking;
        }

        /// <summary>Grito táctico desde el banco: cambia el estilo durante <see cref="CoachConfig.ShoutSeconds"/>.</summary>
        /// <param name="team">Equipo.</param>
        /// <param name="shout">Grito (<see cref="TouchlineShout.None"/> lo cancela).</param>
        public void Shout(int team, TouchlineShout shout)
        {
            TeamState t = Teams[team];
            t.Shout = shout;
            t.ShoutTimer = shout == TouchlineShout.None ? 0f : Config.Coach.ShoutSeconds;
            RefreshStyle(t);
            AddEvent(MatchEventType.TacticsChanged, team, -1, Ball.Pos.Horizontal);
        }

        /// <summary>
        /// Charla del entretiempo (solo durante el descanso, una vez). El efecto depende del marcador: calmado sirve ganando,
        /// apasionado perdiendo, exigente empatando; con una goleada en contra, la exigencia sale mal.
        /// </summary>
        /// <param name="team">Equipo.</param>
        /// <param name="talk">Tono.</param>
        /// <param name="reaction">Cómo la recibió el plantel.</param>
        /// <returns>Falso si no es el entretiempo o ya se dio la charla.</returns>
        public bool GiveTeamTalk(int team, TeamTalk talk, out TalkReaction reaction)
        {
            reaction = TalkReaction.Neutral;
            TeamState t = Teams[team];
            if (!_halfTimeBreak || t.TalkGiven)
            {
                return false;
            }

            int difference = t.Stats.Goals - Teams[1 - team].Stats.Goals;
            t.TalkBoost = TalkEffect(talk, difference);
            t.TalkGiven = true;
            reaction = t.TalkBoost > 0.2f ? TalkReaction.Positive : t.TalkBoost < -0.2f ? TalkReaction.Negative : TalkReaction.Neutral;
            RefreshStyle(t);
            AddEvent(MatchEventType.TacticsChanged, team, -1, Ball.Pos.Horizontal);
            return true;
        }

        /// <summary>Efecto de una charla según la diferencia de goles (−1 a +1).</summary>
        /// <param name="talk">Tono.</param>
        /// <param name="goalDifference">Goles propios menos ajenos.</param>
        public static float TalkEffect(TeamTalk talk, int goalDifference)
        {
            switch (talk)
            {
                case TeamTalk.Calm:
                    return goalDifference > 0 ? 1f : goalDifference == 0 ? 0.5f : -0.5f;
                case TeamTalk.Passionate:
                    return goalDifference < 0 ? 1f : goalDifference == 0 ? 0.5f : 0f;
                default:
                    return goalDifference == 0 ? 0.8f : goalDifference > 0 ? 0.5f : goalDifference == -1 ? 0.3f : -1f;
            }
        }

        /// <summary>La IA da su charla al empezar el descanso: apasionada si pierde, calmada si gana, exigente si empata.</summary>
        private void AiTeamTalks()
        {
            for (int t = 0; t < 2; t++)
            {
                TeamState team = Teams[t];
                if (team.IsHuman || team.TalkGiven)
                {
                    continue;
                }

                int difference = team.Stats.Goals - Teams[1 - t].Stats.Goals;
                TeamTalk talk = difference < 0 ? TeamTalk.Passionate : difference > 0 ? TeamTalk.Calm : TeamTalk.Demanding;
                GiveTeamTalk(t, talk, out _);
            }
        }

        /// <summary>Los gritos se apagan solos al pasar su tiempo.</summary>
        private void UpdateShouts(float dt)
        {
            for (int t = 0; t < 2; t++)
            {
                TeamState team = Teams[t];
                if (team.Shout == TouchlineShout.None)
                {
                    continue;
                }

                team.ShoutTimer -= dt;
                if (team.ShoutTimer <= 0f)
                {
                    team.Shout = TouchlineShout.None;
                    RefreshStyle(team);
                }
            }
        }

        /// <summary>Recalcula el estilo efectivo: base + mentalidad y presión + grito + charla.</summary>
        private void RefreshStyle(TeamState t)
        {
            Tactics.Apply(t.BaseStyle, t.Mentality, t.Pressing, Config.Ai, t.Style);
            ApplyShape(t);
            CoachConfig c = Config.Coach;
            TeamStyle s = t.Style;
            float step = c.ShoutStep;
            switch (t.Shout)
            {
                case TouchlineShout.TakeOn:
                    s.Risk = MathUtil.Clamp01(s.Risk + step);
                    s.Width = MathUtil.Clamp01(s.Width + step * 0.5f);
                    break;
                case TouchlineShout.ShortPassing:
                    s.Directness = MathUtil.Clamp01(s.Directness - step);
                    s.Risk = MathUtil.Clamp01(s.Risk - step * 0.5f);
                    s.Compactness = MathUtil.Clamp01(s.Compactness + step * 0.3f);
                    break;
                case TouchlineShout.WasteTime:
                    s.Directness = MathUtil.Clamp01(s.Directness - step);
                    s.Risk = MathUtil.Clamp01(s.Risk - step);
                    s.LineHeight = MathUtil.Clamp01(s.LineHeight - step * 0.5f);
                    break;
                case TouchlineShout.CounterPress:
                    s.PressIntensity = MathUtil.Clamp01(s.PressIntensity + step);
                    s.LineHeight = MathUtil.Clamp01(s.LineHeight + step * 0.3f);
                    break;
                case TouchlineShout.FindStriker:
                    s.Directness = MathUtil.Clamp01(s.Directness + step);
                    s.Risk = MathUtil.Clamp01(s.Risk + step * 0.3f);
                    break;
            }

            s.PressIntensity = MathUtil.Clamp01(s.PressIntensity + c.TalkPressStep * t.TalkBoost);
        }

        /// <summary>Multiplicador del error de golpeo por la charla del entretiempo (menos de 1 = más preciso).</summary>
        private float TalkError(MatchPlayer p) => 1f - Config.Coach.TalkErrorStep * Teams[p.Team].TalkBoost;

        /// <summary>Puesto en el que se coloca el jugador: con balón, el de la formación; sin balón, el del doble dibujo.</summary>
        private FormationSlot SlotFor(TeamState team, MatchPlayer p, PlayState state)
        {
            Formation f = state != PlayState.Attacking && team.DefensiveFormation != null ? team.DefensiveFormation : team.Formation;
            return f.Slots[p.Spot];
        }

        /// <summary>El jugador que sale a recibir el córner corto: el primero de campo (desde el puesto 5) que no saca.</summary>
        private MatchPlayer ShortCornerPlayer(TeamState team)
        {
            for (int i = 5; i < team.Players.Length; i++)
            {
                MatchPlayer p = team.Players[i];
                if (!p.SentOff && p != _taker)
                {
                    return p;
                }
            }

            return null;
        }

        /// <summary>El que recibe un córner jugado en corto o al borde del área; null si el córner va al área.</summary>
        private MatchPlayer CornerReceiver(TeamState team) =>
            _cornerRoutine == CornerRoutine.Short ? ShortCornerPlayer(team) : _cornerRoutine == CornerRoutine.EdgeOfBox ? EdgeCornerPlayer(team) : null;

        /// <summary>Lugar en el área de un atacante según la jugada de córner (o tiro libre cercano) de su equipo.</summary>
        /// <param name="order">Su lugar entre los que van al área: 0 es el mejor de cabeza.</param>
        /// <param name="r">Saque.</param>
        /// <param name="goalSign">Lado del arco que se ataca.</param>
        private Vec2 AttackingBoxSpot(int order, in Restart r, float goalSign)
        {
            TuningConfig t = Config.Tuning;
            float goalX = goalSign * Pitch.HalfLength;
            CornerRoutine routine = r.Kind == RestartKind.Corner ? _cornerRoutine : CornerRoutine.Mixed;
            float postSide = r.Position.Y >= 0f ? 1f : -1f;
            switch (routine)
            {
                case CornerRoutine.NearPost when order < 3:
                case CornerRoutine.FarPost when order < 3: // tres cargan ese palo; los demás, como siempre
                    return new Vec2(goalX - goalSign * (t.BoxAttackDepth + t.BoxStep * (order % 3)),
                        (routine == CornerRoutine.NearPost ? postSide : -postSide) * (Pitch.GoalHalfWidth + ((order % 3) - 1) * t.NearPostSpread));
                case CornerRoutine.PenaltySpot:
                    return new Vec2(goalX - goalSign * (Config.Pitch.PenaltySpotDistance + ((order % 3) - 1) * t.SpotSpread),
                        ((order * 7) % 5 - 2) * t.SpotSpread);
                case CornerRoutine.LateRuns:
                    return new Vec2(goalSign * (Pitch.HalfLength - t.EdgeCornerDepth - t.BoxStep * (order % 2)),
                        -postSide * ((order % 5) - 1) * t.SpotSpread);
                default:
                    return new Vec2(goalSign * (Pitch.HalfLength - t.BoxAttackDepth - t.BoxStep * (order % 3)), ((order * 7) % 9 - 4) * 3.2f);
            }
        }

        /// <summary>Lugar de un defensor en su área: por zonas (del medio hacia afuera) o marcando a un rival de los que van a cabecear.</summary>
        /// <param name="team">Equipo que defiende.</param>
        /// <param name="p">Defensor.</param>
        /// <param name="order">Su lugar entre los que marcan en el área: 0 es el mejor de cabeza.</param>
        /// <param name="goalSign">Lado del arco que se defiende.</param>
        private Vec2 DefendingBoxSpot(TeamState team, MatchPlayer p, int order, float goalSign)
        {
            if (p.ManMark != null && p.ManMark != _taker && !p.ManMark.SentOff)
            {
                return ManMarkSpot(p);
            }

            if (team.Marking == SetPieceMarking.ManToMan)
            {
                MatchPlayer rival = InTheBox(Teams[1 - team.Index], order); // el mejor de cabeza toma al mejor de cabeza
                if (rival != null)
                {
                    Vec2 goal = Pitch.GoalCenter(team.DefendedEnd);
                    return rival.Pos + (goal - rival.Pos).Normalized * Config.Tuning.ManMarkDistance;
                }
            }

            return new Vec2(goalSign * (Pitch.HalfLength - Config.Tuning.BoxDefendDepth - Config.Tuning.BoxStep * (order % 3)),
                (order % 2 == 0 ? -1f : 1f) * ((order + 1) / 2) * Config.BoxPlay.ZoneSpacing);
        }

        /// <summary>El atacante que va al área con ese orden; null si no hay.</summary>
        private MatchPlayer InTheBox(TeamState attackers, int order)
        {
            for (int i = 0; i < attackers.Players.Length; i++)
            {
                MatchPlayer a = attackers.Players[i];
                if (_boxRole[a.Index] == BoxRole.Box && _boxOrder[a.Index] == order && !a.SentOff)
                {
                    return a;
                }
            }

            return null;
        }

        /// <summary>Multiplicador de faltas por la rivalidad del partido.</summary>
        private float RivalryFouls(MatchPlayer p) => (1f + Config.Coach.RivalryFoulStep * (int)Teams[p.Team].Rivalry) * RefereeFouls(p.Team);

        /// <summary>Multiplicador de faltas del jugador que maneja la persona, de la IA que la enfrenta y del que espera de frente al que encara.</summary>
        private float HumanFouls(MatchPlayer p) => OnHumanOrders(p) ? Config.Rules.HumanFoulScale
            : (FacesHuman(Teams[p.Team]) ? Config.Duel.FoulScale * CareAgainstPerson(p) / MathF.Max(1f, Teams[p.Team].Difficulty.Duel)
            : (_runner && !Beaten(p) ? Config.Duel.FacingFoulScale : 1f) * (Teams[p.Team].IsHuman ? Config.Duel.MatesFoulScale : 1f)) * (p.Yellows > 0 ? Config.Cards.BookedCare : 1f);

        /// <summary>Multiplicador de error por la presión de un clásico (los serenos lo sienten menos).</summary>
        private float RivalryPressure(MatchPlayer p) =>
            1f + Config.Coach.RivalryPressureStep * (int)Teams[p.Team].Rivalry * (1f - p.Skill(AttributeId.Composure));

    }
}

using System;

namespace Football.Core.MatchCore
{
    /// <summary>Por qué se perdió tiempo en una parte (lo que el árbitro repone al final).</summary>
    public enum LostTimeCause
    {
        /// <summary>Goles: el festejo mientras corre el reloj y la vuelta al medio.</summary>
        Goals,
        /// <summary>Cambios (los que se hacen juntos cuentan casi como uno).</summary>
        Substitutions,
        /// <summary>Lesiones.</summary>
        Injuries,
        /// <summary>Tarjetas y penales: reclamos y trámite.</summary>
        Cards,
        /// <summary>Demoras: saques que tardan más de lo normal, por cansancio, por acomodarse o por hacer tiempo.</summary>
        Delays
    }

    // Tiempo agregado: el árbitro anota lo que se pierde de verdad en cada parte y lo repone al final (D-261).
    public sealed partial class MatchEngine
    {
        private readonly float[] _lost = new float[5]; // minutos perdidos en esta parte, por causa
        private float _deadSeconds;                     // segundos de reloj que lleva parada la pelota
        private float _lastSubMinute = float.MinValue;

        /// <summary>Minutos que se perdieron en esta parte por una causa.</summary>
        /// <param name="cause">Causa.</param>
        public float LostMinutes(LostTimeCause cause) => _lost[(int)cause];

        /// <summary>Lo que más tiempo hizo perder en esta parte.</summary>
        public LostTimeCause MainLostTime
        {
            get
            {
                int main = 0;
                for (int i = 1; i < _lost.Length; i++)
                {
                    main = _lost[i] > _lost[main] ? i : main;
                }

                return (LostTimeCause)main;
            }
        }

        private float LostTotal()
        {
            float total = 0f;
            for (int i = 0; i < _lost.Length; i++)
            {
                total += _lost[i];
            }

            return total;
        }

        private void Lose(LostTimeCause cause, float minutes)
        {
            if (!_addedDecided)
            {
                _lost[(int)cause] += minutes;
            }
        }

        private void ForgetLostTime()
        {
            Array.Clear(_lost, 0, _lost.Length);
            _deadSeconds = 0f;
            _lastSubMinute = float.MinValue;
        }

        /// <summary>El reloj corrió este paso: si la pelota está parada, se anota.</summary>
        private void CountDeadBall(float dt)
        {
            if (Phase == MatchPhase.GoalPause)
            {
                Lose(LostTimeCause.Goals, dt * Config.Rules.StoppageClockShare * HalfMinutes / HalfLength);
            }
            else if (Phase == MatchPhase.SetPiece)
            {
                _deadSeconds += dt;
            }
        }

        /// <summary>La pelota volvió a jugarse: lo que el saque tardó de más respecto de lo normal es tiempo perdido.</summary>
        private void SettleDeadBall()
        {
            RulesConfig r = Config.Rules;
            float normal = _restart.Kind == RestartKind.ThrowIn ? r.ThrowInUsualSeconds : _restart.Kind == RestartKind.GoalKick ? r.GoalKickUsualSeconds : r.FreeKickUsualSeconds;
            if (_restart.Kind != RestartKind.Penalty && _deadSeconds > normal) // el penal ya cuenta aparte
            {
                Lose(LostTimeCause.Delays, (_deadSeconds - normal) * r.StoppageClockShare * HalfMinutes / HalfLength);
            }

            _deadSeconds = 0f;
        }

        /// <summary>Anota lo que hace perder cada hecho del partido.</summary>
        private void CountLostTime(MatchEventType type)
        {
            RulesConfig r = Config.Rules;
            switch (type)
            {
                case MatchEventType.Goal: Lose(LostTimeCause.Goals, r.StoppagePerGoal); break;
                case MatchEventType.Injury: Lose(LostTimeCause.Injuries, r.StoppagePerInjury); break;
                case MatchEventType.RedCard: Lose(LostTimeCause.Cards, r.StoppagePerRedCard); break;
                case MatchEventType.YellowCard: Lose(LostTimeCause.Cards, r.StoppagePerYellowCard); break;
                case MatchEventType.Penalty: Lose(LostTimeCause.Cards, r.StoppagePerPenalty); break;
                case MatchEventType.VarCheck: Lose(LostTimeCause.Cards, Config.Var.StoppageMinutes); break;
                case MatchEventType.Substitution:
                    if (!AwaitingSecondHalf)
                    {
                        bool together = Minute - _lastSubMinute < r.SameStopMinutes;
                        Lose(LostTimeCause.Substitutions, together ? r.StoppagePerExtraSubstitution : r.StoppagePerSubstitution);
                        _lastSubMinute = Minute;
                    }

                    break;
            }
        }

        /// <summary>Minutos que da el árbitro: los perdidos, redondeados a su criterio, entre el mínimo y el máximo.</summary>
        private int DecideAddedMinutes()
        {
            RulesConfig r = Config.Rules;
            if (Half > 2)
            {
                return 0;
            }

            int most = r.MaxAddedMinutes, lead = UndisputedLead;
            if (lead >= r.DecidedLead)
            {
                most = Math.Min(most, r.DecidedMaxMinutes - (lead - r.DecidedLead)); // con el partido definido no se alarga
            }

            float judged = LostTotal() * Math.Max(0f, 1f + _rng.NextGaussian(0f, r.StoppageJudgement));
            return Math.Max(r.MinAddedMinutes, Math.Min(most, (int)Math.Round(judged)));
        }

        /// <summary>Diferencia de gol que ya no se discute: la del partido o, en una llave de ida y vuelta, la global si es menor (un 3-0 que empata la serie no está definido).</summary>
        private int UndisputedLead
        {
            get
            {
                int lead = Teams[0].Stats.Goals - Teams[1].Stats.Goals;
                return Math.Min(Math.Abs(lead), Math.Abs(lead + AggregateLead));
            }
        }

        /// <summary>Hasta cuándo se deja seguir una jugada de gol pasado el tiempo agregado (minutos de partido).</summary>
        private float EndPlayLimit => UndisputedLead >= Config.Rules.DecidedLead ? Config.Rules.DecidedEndPlayMinutes : Config.Rules.EndPlayHardMinutes;
    }
}

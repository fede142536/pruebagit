using Football.Core.Domain;
using UnityEngine;

namespace Football.Game
{
    /// <summary>
    /// Lo que se elige en TÁCTICA, INSTRUCCIONES y PELOTA PARADA, venga del once inicial, de la alineación de hoy o del partido en juego. Cada toque pasa a
    /// la opción que sigue; quien abrió la pantalla lee el resultado y lo guarda donde corresponda.
    /// </summary>
    public sealed class TacticChoices
    {
        /// <summary>Filas de la solapa TÁCTICA que se eligen igual en todos lados (la marca personal, solo en el partido, va aparte).</summary>
        public const int TacticRows = 5;
        /// <summary>Filas de la solapa INSTRUCCIONES.</summary>
        public const int InstructionRows = 6;

        private static readonly string[] StyleNames = { "Balanced", "Possession", "Counter Attack", "High Press", "Defensive" };
        private static readonly PlayerDuty[] FullbackDuties = { PlayerDuty.Auto, PlayerDuty.Defensive, PlayerDuty.WingBack };
        private static readonly PlayerDuty[] MidfieldDuties = { PlayerDuty.Auto, PlayerDuty.BallWinner, PlayerDuty.Playmaker, PlayerDuty.BoxToBox };
        private static readonly PlayerDuty[] StrikerDuties = { PlayerDuty.Auto, PlayerDuty.TargetMan, PlayerDuty.Runner };
        private static readonly float[] Tempos = { 0f, 0.25f, 0.5f, 0.75f, 1f };
        private static readonly float[] Focuses = { -1f, 0f, 1f };
        private static readonly float[] Wastes = { 0f, 0.5f, 1f };
        private static readonly string[] TacticKeys = { "career.defensive_formation", "career.style", "career.role.fullbacks", "career.role.midfield", "career.role.strikers" };
        private const int CornerRoutines = 7, FreeKickRoutines = 4;

        /// <summary>Dibujos entre los que se elige el de sin la pelota (los de once o los de tres).</summary>
        public Formation[] Shapes = Formations.All;
        /// <summary>Dibujo sin la pelota (vacío = el mismo que con la pelota).</summary>
        public string DefensiveFormation = string.Empty;
        /// <summary>Estilo (<see cref="TeamStyle.Name"/>).</summary>
        public string Style = StyleNames[0];
        /// <summary>Roles por línea.</summary>
        public PlayerDuty Fullbacks, Midfield, Strikers;
        /// <summary>Ritmo, lado de ataque y pérdida de tiempo.</summary>
        public float Tempo = 0.5f, AttackFocus, TimeWasting;
        /// <summary>Contraataque y trampa del offside.</summary>
        public bool CounterAttack, OffsideTrap;
        /// <summary>El estilo elegido ya sale de contraataque: la instrucción no se lo quita.</summary>
        public bool StyleCounters;
        /// <summary>Jugada de los córners.</summary>
        public CornerRoutine Corners;
        /// <summary>Jugada de los tiros libres.</summary>
        public FreeKickRoutine FreeKicks;
        /// <summary>Marca en las pelotas paradas en contra.</summary>
        public SetPieceMarking Marking;

        /// <summary>Nombre de una fila de TÁCTICA.</summary>
        /// <param name="row">Fila.</param>
        /// <param name="hint">Para qué sirve.</param>
        /// <param name="value">Lo elegido.</param>
        public string TacticRow(int row, out string hint, out string value)
        {
            hint = Locale.Get(TacticKeys[row] + ".hint");
            value = row == 0 ? (string.IsNullOrEmpty(DefensiveFormation) ? Locale.Get("career.same") : DefensiveFormation)
                : row == 1 ? Locale.Get("style." + Style)
                : Locale.Get("career.duty." + (int)(row == 2 ? Fullbacks : row == 3 ? Midfield : Strikers));
            return Locale.Get(TacticKeys[row]);
        }

        /// <summary>Nombre de una fila de INSTRUCCIONES.</summary>
        /// <param name="row">Fila.</param>
        /// <param name="hint">Para qué sirve.</param>
        /// <param name="value">Lo elegido.</param>
        /// <param name="on">Es algo que está encendido (se resalta).</param>
        public string InstructionRow(int row, out string hint, out string value, out bool on)
        {
            hint = Locale.Get("instr." + row + ".hint");
            on = (row == 2 && (CounterAttack || StyleCounters)) || (row == 3 && OffsideTrap);
            switch (row)
            {
                case 0: value = Locale.Get("instr.tempo." + Nearest(Tempos, Tempo)); break;
                case 1: value = Locale.Get("instr.focus." + Nearest(Focuses, AttackFocus)); break;
                case 2: value = Locale.Get(StyleCounters ? "instr.by_style" : CounterAttack ? "instr.on" : "instr.off"); break;
                case 3: value = Locale.Get(OffsideTrap ? "instr.on" : "instr.off"); break;
                case 4: value = Locale.Get("instr.waste." + Nearest(Wastes, TimeWasting)); break;
                default: value = Locale.Get(Marking == SetPieceMarking.Zonal ? "instr.marking.0" : "instr.marking.1"); break;
            }

            return Locale.Get("instr." + row);
        }

        /// <summary>Jugada elegida para una pelota parada («» si no tiene: los penales).</summary>
        /// <param name="duty">Pelota parada.</param>
        public string PlayOf(TakerDuty duty) => duty == TakerDuty.Corners ? Locale.Get("tac.co." + (int)Corners)
            : duty == TakerDuty.FreeKicks ? Locale.Get("tac.fk." + (int)FreeKicks) : string.Empty;

        /// <summary>Pasa a la opción que sigue en una fila de TÁCTICA.</summary>
        /// <param name="row">Fila.</param>
        public void NextTactic(int row)
        {
            switch (row)
            {
                case 0:
                    // «El mismo» y después cada dibujo.
                    int i = string.IsNullOrEmpty(DefensiveFormation) ? -1 : System.Array.FindIndex(Shapes, f => f.Name == DefensiveFormation);
                    DefensiveFormation = i + 1 >= Shapes.Length ? string.Empty : Shapes[i + 1].Name;
                    break;
                case 1: Style = Next(StyleNames, Style); break;
                case 2: Fullbacks = Next(FullbackDuties, Fullbacks); break;
                case 3: Midfield = Next(MidfieldDuties, Midfield); break;
                default: Strikers = Next(StrikerDuties, Strikers); break;
            }
        }

        /// <summary>Pasa a la opción que sigue en una fila de INSTRUCCIONES.</summary>
        /// <param name="row">Fila.</param>
        public void NextInstruction(int row)
        {
            switch (row)
            {
                case 0: Tempo = NextValue(Tempos, Tempo); break;
                case 1: AttackFocus = NextValue(Focuses, AttackFocus); break;
                case 2: CounterAttack = StyleCounters ? CounterAttack : !CounterAttack; break;
                case 3: OffsideTrap = !OffsideTrap; break;
                case 4: TimeWasting = NextValue(Wastes, TimeWasting); break;
                default: Marking = Marking == SetPieceMarking.Zonal ? SetPieceMarking.ManToMan : SetPieceMarking.Zonal; break;
            }
        }

        /// <summary>Pasa a la jugada que sigue de una pelota parada.</summary>
        /// <param name="duty">Pelota parada.</param>
        public void NextPlay(TakerDuty duty)
        {
            if (duty == TakerDuty.Corners)
            {
                Corners = (CornerRoutine)(((int)Corners + 1) % CornerRoutines);
            }
            else if (duty == TakerDuty.FreeKicks)
            {
                FreeKicks = (FreeKickRoutine)(((int)FreeKicks + 1) % FreeKickRoutines);
            }
        }

        private static T Next<T>(T[] values, T current) => values[(System.Array.IndexOf(values, current) + 1) % values.Length];

        private static float NextValue(float[] values, float v) => values[(Nearest(values, v) + 1) % values.Length];

        private static int Nearest(float[] values, float v)
        {
            int best = 0;
            for (int i = 1; i < values.Length; i++)
            {
                if (Mathf.Abs(values[i] - v) < Mathf.Abs(values[best] - v))
                {
                    best = i;
                }
            }

            return best;
        }
    }
}

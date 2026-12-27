using System;
using System.Globalization;
using Football.Core.Domain;

namespace Football.Core.Career
{
    /// <summary>Instrucciones tácticas finas del usuario (ver <see cref="TeamStyle"/>).</summary>
    public sealed class TacticInstructions
    {
        /// <summary>Ritmo de juego, 0..1.</summary>
        public float Tempo = 0.5f;
        /// <summary>Lado de ataque: −1 izquierda, 0 todos lados, +1 derecha.</summary>
        public float AttackFocus;
        /// <summary>Contraataque al recuperar.</summary>
        public bool CounterAttack;
        /// <summary>Trampa del offside.</summary>
        public bool OffsideTrap;
        /// <summary>Pérdida de tiempo con ventaja, 0..1.</summary>
        public float TimeWasting;
    }

    // Instrucciones tácticas finas: se guardan como texto en OperationsState.Blobs["instructions"] ("ritmo|lado|contra|trampa|tiempo") para no cambiar el formato de partida.
    public sealed partial class CareerSession
    {
        private const string InstructionsKey = "instructions";
        private readonly TacticInstructions _instructions = new TacticInstructions();

        /// <summary>Instrucciones del once inicial (solo lectura: se cambian con <see cref="SetInstructions"/>).</summary>
        public TacticInstructions Instructions => _instructions;

        /// <summary>Cambia las instrucciones tácticas finas.</summary>
        /// <param name="tempo">Ritmo 0..1.</param>
        /// <param name="attackFocus">−1 izquierda, 0 todos lados, +1 derecha.</param>
        /// <param name="counterAttack">Contraataque.</param>
        /// <param name="offsideTrap">Trampa del offside.</param>
        /// <param name="timeWasting">Pérdida de tiempo 0..1.</param>
        /// <param name="plan">Plan que cambia (null = el once inicial).</param>
        public void SetInstructions(float tempo, float attackFocus, bool counterAttack, bool offsideTrap, float timeWasting, UserPlan plan = null)
        {
            Set(plan == null ? _instructions : plan.Instructions, tempo, attackFocus, counterAttack, offsideTrap, timeWasting);
            SyncInstructions();
        }

        private static void Set(TacticInstructions t, float tempo, float attackFocus, bool counterAttack, bool offsideTrap, float timeWasting)
        {
            t.Tempo = Math.Max(0f, Math.Min(1f, tempo));
            t.AttackFocus = Math.Max(-1f, Math.Min(1f, attackFocus));
            t.CounterAttack = counterAttack;
            t.OffsideTrap = offsideTrap;
            t.TimeWasting = Math.Max(0f, Math.Min(1f, timeWasting));
        }

        private static void ApplyInstructions(TeamStyle style, TacticInstructions t)
        {
            style.Tempo = t.Tempo;
            style.AttackFocus = t.AttackFocus;
            style.CounterAttack = t.CounterAttack;
            style.OffsideTrap = t.OffsideTrap;
            style.TimeWasting = t.TimeWasting;
        }

        private void SyncInstructions() => Data.Ops.Blobs[InstructionsKey] = FormatInstructions(_instructions);

        private static string FormatInstructions(TacticInstructions t) =>
            string.Join("|", t.Tempo.ToString("R", Inv), t.AttackFocus.ToString("R", Inv), t.CounterAttack ? "1" : "0", t.OffsideTrap ? "1" : "0", t.TimeWasting.ToString("R", Inv));

        private static void ReadInstructions(TacticInstructions t, string[] f, int at) =>
            Set(t, float.Parse(f[at], Inv), float.Parse(f[at + 1], Inv), f[at + 2] == "1", f[at + 3] == "1", float.Parse(f[at + 4], Inv));

        private void RestoreInstructions()
        {
            _instructions.Tempo = 0.5f;
            _instructions.AttackFocus = 0f;
            _instructions.CounterAttack = _instructions.OffsideTrap = false;
            _instructions.TimeWasting = 0f;
            if (Data.Ops.Blobs.TryGetValue(InstructionsKey, out string text) && !string.IsNullOrEmpty(text))
            {
                string[] f = text.Split('|');
                if (f.Length == 5)
                {
                    ReadInstructions(_instructions, f, 0);
                }
            }
        }
    }
}

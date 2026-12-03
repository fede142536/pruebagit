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

        /// <summary>Instrucciones vigentes (solo lectura: se cambian con <see cref="SetInstructions"/>).</summary>
        public TacticInstructions Instructions => _instructions;

        /// <summary>Cambia las instrucciones tácticas finas.</summary>
        /// <param name="tempo">Ritmo 0..1.</param>
        /// <param name="attackFocus">−1 izquierda, 0 todos lados, +1 derecha.</param>
        /// <param name="counterAttack">Contraataque.</param>
        /// <param name="offsideTrap">Trampa del offside.</param>
        /// <param name="timeWasting">Pérdida de tiempo 0..1.</param>
        public void SetInstructions(float tempo, float attackFocus, bool counterAttack, bool offsideTrap, float timeWasting)
        {
            _instructions.Tempo = Math.Max(0f, Math.Min(1f, tempo));
            _instructions.AttackFocus = Math.Max(-1f, Math.Min(1f, attackFocus));
            _instructions.CounterAttack = counterAttack;
            _instructions.OffsideTrap = offsideTrap;
            _instructions.TimeWasting = Math.Max(0f, Math.Min(1f, timeWasting));
            SyncInstructions();
        }

        private void ApplyInstructions(TeamStyle style)
        {
            style.Tempo = _instructions.Tempo;
            style.AttackFocus = _instructions.AttackFocus;
            style.CounterAttack = _instructions.CounterAttack;
            style.OffsideTrap = _instructions.OffsideTrap;
            style.TimeWasting = _instructions.TimeWasting;
        }

        private void SyncInstructions()
        {
            Data.Ops.Blobs[InstructionsKey] = string.Join("|", _instructions.Tempo.ToString("R", Inv), _instructions.AttackFocus.ToString("R", Inv), _instructions.CounterAttack ? "1" : "0",
                _instructions.OffsideTrap ? "1" : "0", _instructions.TimeWasting.ToString("R", Inv));
        }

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
                    SetInstructions(float.Parse(f[0], Inv), float.Parse(f[1], Inv), f[2] == "1", f[3] == "1", float.Parse(f[4], Inv));
                }
            }
        }
    }
}

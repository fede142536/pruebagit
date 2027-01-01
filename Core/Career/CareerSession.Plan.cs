using System;
using System.Collections.Generic;
using System.Linq;
using Football.Core.Domain;
using Football.Core.Management;
using Football.Core.MatchCore;

namespace Football.Core.Career
{
    /// <summary>
    /// Todo lo que el DT decide para salir a la cancha: dibujo, once y banco, estilo, roles, instrucciones y pateadores. Hay uno fijo, el once inicial, que
    /// vale para todos los partidos, y puede haber otro armado antes de jugar que vale solo para ese partido (D-285).
    /// </summary>
    public sealed class UserPlan
    {
        private readonly List<int>[] _takers;

        internal UserPlan(UserTactics tactics, TacticInstructions instructions, List<int>[] takers, bool onlyForMatch)
        {
            Tactics = tactics;
            Instructions = instructions;
            _takers = takers;
            OnlyForMatch = onlyForMatch;
        }

        /// <summary>Dibujo, estilo, roles y alineación elegida.</summary>
        public UserTactics Tactics { get; }

        /// <summary>Instrucciones finas (se cambian con <see cref="CareerSession.SetInstructions"/>).</summary>
        public TacticInstructions Instructions { get; }

        /// <summary>Vale solo para el partido de hoy; el once inicial no cambia.</summary>
        public bool OnlyForMatch { get; }

        /// <summary>Si el DT eligió la alineación (falso = la arma la computadora).</summary>
        public bool HasCustomLineup => !string.IsNullOrWhiteSpace(Tactics.Lineup);

        /// <summary>Pateadores elegidos para una pelota parada (vacío = automático).</summary>
        /// <param name="duty">Penales, tiros libres o córners.</param>
        public List<int> TakerOrder(TakerDuty duty) => _takers[(int)duty];
    }

    // El plan de juego del usuario: el fijo (Data.Tactics, instrucciones y pateadores, como siempre) y el de un solo partido, que se guarda aparte en
    // Blobs["matchplan"] con el número del partido. Antes la pantalla previa al partido escribía sobre el fijo y el cambio quedaba para siempre.
    public sealed partial class CareerSession
    {
        private const string MatchPlanKey = "matchplan";
        private const int MatchPlanFields = 8; // sin contar las instrucciones
        private UserPlan _matchPlan;
        private int _matchPlanFixture;

        /// <summary>Plan fijo: el once inicial, que vale para todos los partidos.</summary>
        public UserPlan BasePlan => new UserPlan(Data.Tactics, _instructions, TakersOf(Data.Ops.TakerOrder), false);

        /// <summary>Plan que solo vale para el partido de hoy, o null si se juega con el once inicial.</summary>
        public UserPlan MatchPlan => PendingUserFixture != null && _matchPlan != null && _matchPlanFixture == PendingUserFixture.Id ? _matchPlan : null;

        /// <summary>Con qué plan se sale a jugar hoy.</summary>
        public UserPlan PlanInUse => MatchPlan ?? BasePlan;

        /// <summary>Abre el plan del partido de hoy: si no hay uno, empieza como una copia del once inicial. Sin partido hoy devuelve el fijo.</summary>
        public UserPlan OpenMatchPlan()
        {
            if (PendingUserFixture == null || MatchPlan != null)
            {
                return PlanInUse;
            }

            _matchPlan = ParsePlan(FormatPlan(BasePlan).Split('|'), 0);
            _matchPlanFixture = PendingUserFixture.Id;
            return _matchPlan;
        }

        /// <summary>El plan del partido de hoy tiene algo distinto del once inicial.</summary>
        public bool MatchPlanDiffers => MatchPlan != null && FormatPlan(_matchPlan) != FormatPlan(BasePlan);

        /// <summary>Descarta el plan del partido de hoy: vuelve a salir el once inicial.</summary>
        public void DropMatchPlan() => _matchPlan = null;

        /// <summary>Al cerrar la pantalla: si el plan del partido quedó igual al once inicial, no hace falta (y un cambio posterior del once inicial vale también hoy).</summary>
        public void TidyMatchPlan()
        {
            if (!MatchPlanDiffers)
            {
                _matchPlan = null;
            }
        }

        /// <summary>Cantidad de alineaciones guardadas del club.</summary>
        public const int LineupSlots = 4;

        private string LineupSlotKey(int slot) => "oncedt:" + Data.UserClubId.ToString(Inv) + ":" + slot.ToString(Inv);

        /// <summary>Dice si la ranura contiene una plantilla.</summary>
        public bool HasLineupSlot(int slot) => slot >= 0 && slot < LineupSlots && Data.Ops.Blobs.ContainsKey(LineupSlotKey(slot));

        /// <summary>Guarda dibujo, titulares y suplentes sin tocar las otras ranuras.</summary>
        public void SaveLineupSlot(int slot, UserPlan plan, IReadOnlyList<int> starters, IReadOnlyList<int> bench)
        {
            if (slot < 0 || slot >= LineupSlots || !SetUserLineup(starters, bench, plan)) return;
            Data.Ops.Blobs[LineupSlotKey(slot)] = plan.Tactics.Formation + "|" + plan.Tactics.Lineup;
        }

        /// <summary>Aplica la alineación guardada. El mismo selector del partido cubre las bajas o salidas del plantel.</summary>
        public bool ApplyLineupSlot(int slot, UserPlan plan)
        {
            if (!HasLineupSlot(slot)) return false;
            string[] entry = Data.Ops.Blobs[LineupSlotKey(slot)].Split('|');
            if (entry.Length != 2 || string.IsNullOrEmpty(entry[0])) return false;
            plan.Tactics.Formation = entry[0];
            plan.Tactics.Lineup = entry[1];
            return true;
        }

        /// <summary>Devuelve el once guardado para comparar el estado físico antes de aplicarlo, o null si está vacío.</summary>
        public MatchPreparation.Lineup PreviewLineupSlot(int slot)
        {
            var preview = new UserPlan(new UserTactics(), null, null, false);
            return ApplyLineupSlot(slot, preview) ? LineupOf(preview) : null;
        }

        private static List<int>[] TakersOf(Func<TakerDuty, List<int>> order) =>
            Enumerable.Range(0, MatchEngine.TakerDuties).Select(i => order((TakerDuty)i)).ToArray();

        // "dibujo|sin balón|estilo|laterales|medios|delanteros|alineación|instrucciones (FormatInstructions)|pateadores;pateadores;pateadores"
        private static string FormatPlan(UserPlan plan)
        {
            UserTactics t = plan.Tactics;
            return string.Join("|", t.Formation, t.DefensiveFormation ?? string.Empty, t.Style, ((int)t.FullbackDuty).ToString(Inv), ((int)t.MidfieldDuty).ToString(Inv),
                ((int)t.StrikerDuty).ToString(Inv), t.Lineup ?? string.Empty, FormatInstructions(plan.Instructions),
                string.Join(";", TakersOf(plan.TakerOrder).Select(order => string.Join(",", order.Select(id => id.ToString(Inv))))));
        }

        private static UserPlan ParsePlan(string[] f, int at)
        {
            var tactics = new UserTactics
            {
                Formation = f[at], DefensiveFormation = f[at + 1], Style = f[at + 2], FullbackDuty = (PlayerDuty)int.Parse(f[at + 3], Inv),
                MidfieldDuty = (PlayerDuty)int.Parse(f[at + 4], Inv), StrikerDuty = (PlayerDuty)int.Parse(f[at + 5], Inv), Lineup = f[at + 6]
            };
            var instructions = new TacticInstructions();
            int fields = f.Length - at - MatchPlanFields; // las partidas de antes no guardaban las jugadas de pelota parada
            ReadInstructions(instructions, f, at + 7, fields == InstructionFields);
            List<int>[] takers = f[at + 7 + fields].Split(';').Select(order => order.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(id => int.Parse(id, Inv)).ToList()).ToArray();
            return new UserPlan(tactics, instructions, takers, true);
        }

        private void SyncMatchPlan() =>
            Data.Ops.Blobs[MatchPlanKey] = MatchPlan == null ? string.Empty : _matchPlanFixture.ToString(Inv) + "|" + FormatPlan(_matchPlan);

        private void RestoreMatchPlan()
        {
            _matchPlan = null;
            if (Data.Ops.Blobs.TryGetValue(MatchPlanKey, out string text) && !string.IsNullOrEmpty(text))
            {
                string[] f = text.Split('|');
                if (f.Length == MatchPlanFields + 1 + InstructionFields || f.Length == MatchPlanFields + 1 + OldInstructionFields)
                {
                    _matchPlan = ParsePlan(f, 1);
                    _matchPlanFixture = int.Parse(f[0], Inv);
                }
            }
        }
    }
}

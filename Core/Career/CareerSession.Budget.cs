using System;
using System.Linq;
using Football.Core.Domain;

namespace Football.Core.Career
{
    /// <summary>Presupuesto del club del usuario (vive en <c>career.json</c>).</summary>
    [Serializable]
    public sealed class BudgetConfig
    {
        /// <summary>Parte de la caja que la directiva destina a fichajes al empezar una temporada: con la popularidad en 0 y en 100.</summary>
        public float[] YearShare = { 0.2f, 0.45f };
        /// <summary>Popularidad mínima para que la directiva amplíe el presupuesto, y parte de la caja libre que suma como mucho.</summary>
        public float AskPopularity = 55f, AskShare = 0.25f;
        /// <summary>Meses de sueldos que la directiva no deja tocar para ampliar el presupuesto.</summary>
        public int ReserveMonths = 3;
    }

    /// <summary>Qué es lo que hoy no deja gastar más en fichajes.</summary>
    public enum BudgetLimit
    {
        /// <summary>El presupuesto que dio la directiva.</summary>
        Board,
        /// <summary>La plata que hay en la caja.</summary>
        Cash
    }

    /// <summary>Respuesta de la directiva a un pedido de más presupuesto.</summary>
    public enum BudgetAnswer
    {
        /// <summary>Lo amplía.</summary>
        Granted,
        /// <summary>Ya se pidió esta temporada.</summary>
        AlreadyAsked,
        /// <summary>No confía lo suficiente en el técnico.</summary>
        NoTrust,
        /// <summary>No hay plata de sobra en la caja.</summary>
        NoCash
    }

    /// <summary>El presupuesto explicado: de dónde sale cada número.</summary>
    public struct BudgetView
    {
        /// <summary>Plata en la caja.</summary>
        public long Cash;
        /// <summary>Lo que la directiva deja gastar en fichajes.</summary>
        public long Assigned;
        /// <summary>De eso, lo comprometido en pases acordados que esperan al libro.</summary>
        public long Committed;
        /// <summary>Lo que se puede gastar hoy.</summary>
        public long Spendable;
        /// <summary>Qué lo limita.</summary>
        public BudgetLimit Limit;
        /// <summary>Tope de sueldos por semana.</summary>
        public long WageCap;
        /// <summary>Sueldos por semana del plantel.</summary>
        public long SquadWages;
        /// <summary>Sueldos por semana del cuerpo técnico.</summary>
        public long StaffWages;
        /// <summary>Sueldos por semana de los que ya están acordados y todavía no llegaron.</summary>
        public long ComingWages;
        /// <summary>Lo que queda libre para sueldos nuevos.</summary>
        public long FreeWages;
        /// <summary>Lo que entró y lo que salió en los últimos 30 días.</summary>
        public long MonthIn, MonthOut;
        /// <summary>Cuotas de pases por pagar y por cobrar.</summary>
        public long Owed, DueToUs;
        /// <summary>Lo que daría la directiva para la próxima temporada con la caja y la popularidad de hoy.</summary>
        public long NextSeason;
    }

    // El presupuesto del usuario: qué hay, qué está comprometido, qué se puede gastar, cómo se renueva cada año y el pedido de ampliación a la directiva.
    public sealed partial class CareerSession
    {
        private const string BudgetAskedKey = "budget_asked";
        private const int LastDays = 30;

        private BudgetConfig BudgetCfg => _cfg.Career.Budget;

        /// <summary>Sueldos por semana de los jugadores acordados que todavía no llegaron al club del usuario.</summary>
        public long ComingWages => _agreed.Where(d => d.Offer.BuyerClubId == Data.UserClubId).Sum(d => d.Wage);

        /// <summary>Lugar que queda para sueldos nuevos por semana en el club del usuario.</summary>
        public long FreeWages => HasClub ? Math.Max(0L, Data.Finances[Data.UserClubId].WeeklyWageBudget - WeeklyWages(Data.UserClubId) - ComingWages) : 0L;

        /// <summary>Todos los números del presupuesto, ya explicados.</summary>
        public BudgetView Budget()
        {
            ClubFinances f = Data.Finances[Data.UserClubId];
            var v = new BudgetView
            {
                Cash = f.Cash, Assigned = f.TransferBudget, Committed = CommittedOnTransfers(Data.UserClubId), Spendable = SpendableOnTransfers(Data.UserClubId),
                Limit = f.Cash < f.TransferBudget ? BudgetLimit.Cash : BudgetLimit.Board, WageCap = f.WeeklyWageBudget, StaffWages = StaffWages, ComingWages = ComingWages, FreeWages = FreeWages,
                Owed = OwedOnTransfers, DueToUs = DueToUs, NextSeason = Math.Max(f.TransferBudget, YearBudget(f))
            };
            v.SquadWages = WeeklyWages(Data.UserClubId) - v.StaffWages;
            foreach (LedgerEntry e in f.Ledger.Where(e => (Data.Today - e.Date).TotalDays < LastDays))
            {
                v.MonthIn += Math.Max(0L, e.Amount);
                v.MonthOut += Math.Max(0L, -e.Amount);
            }

            return v;
        }

        // Lo que la directiva separa de la caja para fichar en un año: más cuanto mejor le va al técnico, sin contar lo que se debe en cuotas.
        private long YearBudget(ClubFinances f)
        {
            float[] share = BudgetCfg.YearShare;
            return Math.Max(0L, (long)((f.Cash - OwedOnTransfers) * (double)(share[0] + (share[1] - share[0]) * Data.Manager.Popularity / 100f)));
        }

        /// <summary>Al cerrar la temporada la directiva repone el presupuesto de fichajes del usuario (nunca lo baja), como ya hacían los demás clubes.</summary>
        private void RenewBudget()
        {
            if (!HasClub || Data.TournamentOnly)
            {
                return;
            }

            ClubFinances f = Data.Finances[Data.UserClubId];
            long now = YearBudget(f);
            if (now > f.TransferBudget)
            {
                f.TransferBudget = now;
                Data.Club(Data.UserClubId).TransferBudget = now;
                _inbox.Post("news.budget_renewed", FormatMoney(now));
            }
        }

        /// <summary>Lo que la directiva podría sumar hoy al presupuesto de fichajes: parte de la caja que no está asignada ni hace falta para sueldos.</summary>
        public long BudgetExtension()
        {
            ClubFinances f = Data.Finances[Data.UserClubId];
            double spare = f.Cash - f.TransferBudget - OwedOnTransfers - f.WeeklyWageBudget * WeeksPerMonth * BudgetCfg.ReserveMonths;
            return Math.Max(0L, Rounded(Math.Max(0.0, spare * BudgetCfg.AskShare)));
        }

        /// <summary>Le pide a la directiva más presupuesto de fichajes: una vez por temporada.</summary>
        /// <param name="amount">Lo que sumó (0 si dijo que no).</param>
        public BudgetAnswer AskForBudget(out long amount)
        {
            amount = 0;
            if (AskedForBudget)
            {
                return BudgetAnswer.AlreadyAsked;
            }

            long extra = BudgetExtension();
            if (extra <= 0)
            {
                return BudgetAnswer.NoCash; // no gasta el pedido del año: con más caja se puede volver a pedir
            }

            Data.Ops.Blobs[BudgetAskedKey] = Data.Season.ToString(Inv) + "|" + Data.UserClubId.ToString(Inv);
            if (Data.Manager.Popularity < BudgetCfg.AskPopularity)
            {
                return BudgetAnswer.NoTrust;
            }

            amount = extra;
            Data.Finances[Data.UserClubId].TransferBudget += extra;
            Data.Club(Data.UserClubId).TransferBudget += extra;
            return BudgetAnswer.Granted;
        }

        /// <summary>Ya se le pidió más presupuesto a la directiva esta temporada.</summary>
        public bool AskedForBudget => Data.Ops.Blobs.TryGetValue(BudgetAskedKey, out string text) && text == Data.Season.ToString(Inv) + "|" + Data.UserClubId.ToString(Inv);
    }
}

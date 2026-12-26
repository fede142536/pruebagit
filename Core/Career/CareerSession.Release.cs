using System;
using System.Collections.Generic;
using System.Linq;
using Football.Core.Common;
using Football.Core.Domain;
using Football.Core.Management;

namespace Football.Core.Career
{
    /// <summary>Parámetros de la rescisión de contratos (en <c>career.json</c>).</summary>
    [Serializable]
    public sealed class ReleaseConfig
    {
        /// <summary>Parte de los sueldos que le quedan por cobrar que el club paga de una vez como indemnización.</summary>
        public float SettlementShare = 0.6f;
        /// <summary>Semanas de sueldo que se pagan como mínimo, por corto que sea el contrato.</summary>
        public float MinWeeks = 8f;
        /// <summary>Jugadores de primera que tienen que quedar después de liberar a uno.</summary>
        public int MinSquad = 18;
        /// <summary>Arqueros de primera que tienen que quedar.</summary>
        public int MinGoalkeepers = 2;
        /// <summary>Ánimo que pierde cada compañero: liberando al que menos pesa y al que más pesa.</summary>
        public float[] SquadMorale = { 1.5f, 8f };
        /// <summary>Ánimo que pierden además sus amigos.</summary>
        public float FriendMorale = 6f;
        /// <summary>Relación con los socios que se pierde: por el que menos pesa y por el que más pesa.</summary>
        public float[] FanRelation = { 1f, 12f };
        /// <summary>Disgusto de los socios que se suma: por el que menos pesa y por el que más pesa.</summary>
        public float[] FanUnrest = { 1f, 15f };
        /// <summary>Popularidad del DT ante la directiva que se pierde: por el que menos pesa y por el que más pesa.</summary>
        public float[] BoardPopularity = { 1f, 6f };
        /// <summary>Popularidad que se pierde además si la indemnización equivale a un mes de todos los sueldos del club (proporcional, con ese tope).</summary>
        public float BoardCostPopularity = 5f;
        /// <summary>Cuánto más molesta cada rescisión anterior de la misma temporada.</summary>
        public float RepeatStep = 0.3f;
        /// <summary>De lo que pesa un jugador, parte que da su lugar en el orden de nivel del plantel; el resto lo da su jerarquía en el vestuario.</summary>
        public float LevelShare = 0.7f;
        /// <summary>Curva del nivel: por encima de 1, los del fondo del plantel casi no pesan.</summary>
        public float LevelCurve = 1.6f;
        /// <summary>Cuánto pesa un jugador de la reserva respecto de uno de primera.</summary>
        public float ReserveWeight = 0.3f;
    }

    /// <summary>Si se puede liberar a un jugador y, si no, por qué.</summary>
    public enum ReleaseCheck
    {
        /// <summary>Se puede.</summary>
        Allowed,
        /// <summary>No es del club o no tiene contrato.</summary>
        NotYours,
        /// <summary>Está a préstamo (en el club o en otro).</summary>
        OnLoan,
        /// <summary>Ya tiene un pase acordado con otro club.</summary>
        AlreadySold,
        /// <summary>El plantel de primera quedaría demasiado corto.</summary>
        SquadTooSmall,
        /// <summary>No quedarían arqueros suficientes.</summary>
        NotEnoughGoalkeepers,
        /// <summary>La caja no alcanza para la indemnización.</summary>
        NoCash
    }

    /// <summary>Lo que cuesta liberar a un jugador, para mostrarlo antes de confirmar.</summary>
    public sealed class ReleaseTerms
    {
        /// <summary>Si se puede.</summary>
        public ReleaseCheck Check;
        /// <summary>Indemnización que paga el club.</summary>
        public long Cost;
        /// <summary>Sueldo semanal que se deja de pagar.</summary>
        public long WeeklySaving;
        /// <summary>Ánimo que pierde cada compañero (puntos sobre 100).</summary>
        public float Squad;
        /// <summary>Amigos del jugador en el plantel, que lo sienten más.</summary>
        public int Friends;
        /// <summary>Relación con los socios que se pierde (puntos sobre 100).</summary>
        public float Fans;
        /// <summary>Popularidad ante la directiva que se pierde (puntos sobre 100).</summary>
        public float Board;
        /// <summary>Jugadores de primera que quedan.</summary>
        public int SquadAfter;
    }

    // Rescisión: el club libera a un jugador antes de que venza su contrato. Achica el plantel y baja los sueldos, pero se paga una indemnización y se resiente la relación
    // con el plantel, los socios y la directiva. Los liberados en la temporada quedan en OperationsState.Blobs["released"] ("temporada|jugador;…").
    public sealed partial class CareerSession
    {
        private const string ReleasedKey = "released";
        private const float WeeksPerMonth = 4f;

        private List<int> ReleasedThisSeason() => Records(ReleasedKey, 2).Where(f => int.Parse(f[0], Inv) == Data.Season).Select(f => int.Parse(f[1], Inv)).ToList();

        /// <summary>El jugador fue liberado por este club en la temporada en curso: no acepta volver.</summary>
        /// <param name="playerId">Jugador.</param>
        public bool ReleasedByUs(int playerId) => ReleasedThisSeason().Contains(playerId);

        /// <summary>Cuánto cuesta liberar a un jugador y a quién le va a caer mal.</summary>
        /// <param name="playerId">Jugador del club.</param>
        public ReleaseTerms ReleaseTermsFor(int playerId)
        {
            var terms = new ReleaseTerms { Check = ReleaseCheck.NotYours };
            if (!Data.Players.TryGetValue(playerId, out Player p) || p.ClubId != Data.UserClubId || p.Contract == null)
            {
                terms.Check = LoanOf(playerId)?.OwnerClubId == Data.UserClubId ? ReleaseCheck.OnLoan : ReleaseCheck.NotYours;
                return terms;
            }

            ReleaseConfig c = _cfg.Career.Release;
            bool reserve = IsInReserve(playerId);
            List<Player> squad = Squad(Data.UserClubId);
            float weeks = Math.Max(c.MinWeeks, (float)(p.Contract.ExpiresOn - Data.Today).TotalDays / DaysPerWeek * c.SettlementShare);
            float weight = WeightInClub(p, squad, c) * (reserve ? c.ReserveWeight : 1f), repeat = 1f + c.RepeatStep * ReleasedThisSeason().Count;
            terms.Cost = (long)(p.Contract.WeeklyWage * (double)weeks);
            terms.WeeklySaving = p.Contract.WeeklyWage;
            terms.Squad = repeat * MathUtil.Lerp(c.SquadMorale[0], c.SquadMorale[1], weight);
            terms.Fans = repeat * MathUtil.Lerp(c.FanRelation[0], c.FanRelation[1], weight);
            double month = Math.Max(1.0, WeeklyWages(Data.UserClubId) * (double)WeeksPerMonth);
            terms.Board = repeat * MathUtil.Lerp(c.BoardPopularity[0], c.BoardPopularity[1], weight) + c.BoardCostPopularity * MathUtil.Clamp01((float)(terms.Cost / month));
            terms.Friends = squad.Count(x => x.Id != playerId && Relationships.AreFriends(x, p, Data.Today, _cfg.Career.Relations));
            terms.SquadAfter = squad.Count - (reserve ? 0 : 1);
            terms.Check = LoanOf(playerId) != null ? ReleaseCheck.OnLoan : AgreedDealOf(playerId) != null ? ReleaseCheck.AlreadySold
                : !reserve && terms.SquadAfter < c.MinSquad ? ReleaseCheck.SquadTooSmall
                : !reserve && p.Position == Position.Goalkeeper && squad.Count(x => x.Position == Position.Goalkeeper) <= c.MinGoalkeepers ? ReleaseCheck.NotEnoughGoalkeepers
                : Data.Finances[Data.UserClubId].Cash < terms.Cost ? ReleaseCheck.NoCash : ReleaseCheck.Allowed;
            return terms;
        }

        /// <summary>Libera a un jugador: paga la indemnización, queda libre y se resienten el plantel, los socios y la directiva.</summary>
        /// <param name="playerId">Jugador del club.</param>
        /// <returns>Si se hizo y, si no, por qué.</returns>
        public ReleaseCheck ReleasePlayer(int playerId)
        {
            ReleaseTerms terms = ReleaseTermsFor(playerId);
            if (terms.Check != ReleaseCheck.Allowed)
            {
                return terms.Check;
            }

            ReleaseConfig c = _cfg.Career.Release;
            Player p = Data.Players[playerId];
            foreach (Player mate in Squad(Data.UserClubId).Where(x => x.Id != playerId))
            {
                Moral(mate.Id, -(terms.Squad + (Relationships.AreFriends(mate, p, Data.Today, _cfg.Career.Relations) ? c.FriendMorale : 0f)));
            }

            // El disgusto de los socios va en la misma proporción que la relación que se pierde.
            float hurt = MathUtil.Clamp01((terms.Fans - c.FanRelation[0]) / Math.Max(0.01f, c.FanRelation[1] - c.FanRelation[0]));
            Data.Supporters.Relation = MathUtil.Clamp(Data.Supporters.Relation - terms.Fans, 0f, 100f);
            Data.Supporters.Unrest = MathUtil.Clamp(Data.Supporters.Unrest + MathUtil.Lerp(c.FanUnrest[0], c.FanUnrest[1], hurt), 0f, 100f);
            Pop(-terms.Board);
            Data.Finances[Data.UserClubId].Record(Data.Today, FinanceCategory.Wages, -terms.Cost);
            _offers.RemoveAll(o => o.Offer.PlayerId == playerId);
            Data.Listings.Remove(playerId);
            _leaveRequests.RemoveAll(r => r.PlayerId == playerId);
            Data.Talks.Remove(playerId);
            _mentors.Remove(playerId);
            foreach (int protege in ProtegesOf(playerId))
            {
                _mentors.Remove(protege);
            }

            IEnumerable<int> released = ReleasedThisSeason().Append(playerId);
            Release(p);
            Data.Ops.Blobs[ReleasedKey] = string.Join(";", released.Select(id => Data.Season.ToString(Inv) + "|" + id.ToString(Inv)));
            _inbox.Post("news.player_released", FullName(p), terms.Cost.ToString(Inv));
            CheckBoardWarning();
            CheckSack();
            return ReleaseCheck.Allowed;
        }

        /// <summary>Cuánto pesa un jugador en el club (0 a 1): su lugar por nivel en el plantel y su jerarquía en el vestuario.</summary>
        private float WeightInClub(Player p, List<Player> squad, ReleaseConfig c)
        {
            float own = PlayerRatings.Overall(p.Attributes, p.Position);
            int others = squad.Count(x => x.Id != p.Id), better = squad.Count(x => x.Id != p.Id && PlayerRatings.Overall(x.Attributes, x.Position) > own);
            float level = (float)Math.Pow(1f - better / (float)Math.Max(1, others), c.LevelCurve);
            float tier = DressingRoom.Hierarchy(squad, Data.Today).TryGetValue(p.Id, out DressingRoomTier t) ? (int)t / (float)(int)DressingRoomTier.TeamLeader : 0f;
            return MathUtil.Clamp01(c.LevelShare * level + (1f - c.LevelShare) * tier);
        }
    }
}

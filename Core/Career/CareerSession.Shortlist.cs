using System;
using System.Collections.Generic;
using System.Linq;
using Football.Core.Domain;

namespace Football.Core.Career
{
    /// <summary>Situación de un jugador de la lista de ojeo.</summary>
    public enum TargetState
    {
        /// <summary>Sigue en su club con contrato largo.</summary>
        AtClub,
        /// <summary>Su contrato vence pronto: se puede firmar un precontrato.</summary>
        Expiring,
        /// <summary>Está libre: se puede fichar sin pagar traspaso.</summary>
        FreeAgent,
        /// <summary>Ya es del club del usuario.</summary>
        Mine,
        /// <summary>Se retiró o dejó de existir.</summary>
        Gone
    }

    /// <summary>Un objetivo de fichaje del usuario.</summary>
    public sealed class ShortlistEntry
    {
        /// <summary>Jugador.</summary>
        public int PlayerId;
        /// <summary>Prioridad: 1 alta, 2 media, 3 baja.</summary>
        public int Priority = 2;
        /// <summary>Precio máximo que se está dispuesto a pagar (0 = sin tope).</summary>
        public long TargetPrice;
        /// <summary>Última situación avisada (para avisar solo cuando cambia).</summary>
        public TargetState Notified;
        /// <summary>Ya se avisó de que su valor bajó del tope.</summary>
        public bool PriceNotified;
    }

    // Lista de ojeo y objetivos de fichaje: el usuario marca jugadores con prioridad y precio tope; cada lunes el buzón avisa si uno queda libre, si su contrato está por
    // vencer o si su valor de mercado bajó del tope. Se guarda en OperationsState.Blobs["shortlist"] ("jugador|prioridad|tope|situación|avisó;…").
    public sealed partial class CareerSession
    {
        private const string ShortlistKey = "shortlist";
        private readonly Dictionary<int, ShortlistEntry> _shortlist = new Dictionary<int, ShortlistEntry>();

        /// <summary>Cuántos jugadores caben en la lista de ojeo.</summary>
        public int MaxShortlist => _cfg.Career.Shortlist.MaxEntries;

        /// <summary>Objetivos de fichaje, los de mayor prioridad primero.</summary>
        public List<ShortlistEntry> Shortlist => _shortlist.Values.OrderBy(e => e.Priority).ThenBy(e => e.PlayerId).ToList();

        /// <summary>El jugador está en la lista de ojeo.</summary>
        /// <param name="playerId">Jugador.</param>
        public bool IsOnShortlist(int playerId) => _shortlist.ContainsKey(playerId);

        /// <summary>Agrega un jugador (que no sea del propio club) a la lista de ojeo. False si ya estaba, no existe, es propio o la lista está llena.</summary>
        /// <param name="playerId">Jugador.</param>
        /// <param name="priority">1 alta, 2 media, 3 baja.</param>
        /// <param name="targetPrice">Precio máximo (0 = sin tope).</param>
        public bool AddToShortlist(int playerId, int priority = 2, long targetPrice = 0)
        {
            Player p = PlayerOf(playerId);
            if (p == null || _shortlist.ContainsKey(playerId) || _shortlist.Count >= MaxShortlist || p.ClubId == Data.UserClubId)
            {
                return false;
            }

            BringIn(playerId);
            _shortlist[playerId] = new ShortlistEntry { PlayerId = playerId, Priority = Math.Max(1, Math.Min(3, priority)), TargetPrice = Math.Max(0, targetPrice), Notified = StateOf(p) };
            SyncShortlist();
            return true;
        }

        /// <summary>Cómo va el ojeo de un jugador: días que faltan para el informe (−1 si nadie lo está mirando) y cuánto se lo conoce (0–1).</summary>
        /// <param name="playerId">Jugador.</param>
        public (int DaysLeft, float Knowledge) ScoutingOf(int playerId) =>
            (_scoutAssignments.TryGetValue(playerId, out int days) ? days : -1, _scouting.Knowledge(Data.UserClubId, playerId));

        /// <summary>Quita un jugador de la lista.</summary>
        /// <param name="playerId">Jugador.</param>
        public bool RemoveFromShortlist(int playerId)
        {
            bool removed = _shortlist.Remove(playerId);
            if (removed)
            {
                SyncShortlist();
            }

            return removed;
        }

        /// <summary>Cambia la prioridad y el precio tope de un objetivo.</summary>
        /// <param name="playerId">Jugador.</param>
        /// <param name="priority">1 alta, 2 media, 3 baja.</param>
        /// <param name="targetPrice">Precio máximo (0 = sin tope).</param>
        public bool SetTarget(int playerId, int priority, long targetPrice)
        {
            if (!_shortlist.TryGetValue(playerId, out ShortlistEntry e))
            {
                return false;
            }

            e.Priority = Math.Max(1, Math.Min(3, priority));
            e.TargetPrice = Math.Max(0, targetPrice);
            e.PriceNotified = false;
            SyncShortlist();
            return true;
        }

        /// <summary>Situación actual de un jugador respecto de la posibilidad de ficharlo.</summary>
        /// <param name="p">Jugador.</param>
        public TargetState StateOf(Player p)
        {
            if (Data.Ops.Retired.Contains(p.Id))
            {
                return TargetState.Gone;
            }

            if (p.ClubId == Data.UserClubId)
            {
                return TargetState.Mine;
            }

            if (!p.ClubId.HasValue)
            {
                return TargetState.FreeAgent;
            }

            return p.Contract != null && IsExpiringSoon(p, _cfg.Career.Shortlist.ExpiringDays) ? TargetState.Expiring : TargetState.AtClub;
        }

        /// <summary>Valor de mercado de un jugador hoy.</summary>
        /// <param name="p">Jugador.</param>
        public long MarketValueOf(Player p) => _market.Value(p, Data.Today);

        /// <summary>Cada lunes: avisa de los cambios en los objetivos y limpia los que ya no tienen sentido.</summary>
        private void ShortlistWeek()
        {
            if (_shortlist.Count == 0)
            {
                return;
            }

            foreach (ShortlistEntry e in _shortlist.Values.OrderBy(x => x.PlayerId).ToList())
            {
                if (!Data.Players.TryGetValue(e.PlayerId, out Player p))
                {
                    _shortlist.Remove(e.PlayerId);
                    continue;
                }

                TargetState now = StateOf(p);
                if (now == TargetState.Mine || now == TargetState.Gone)
                {
                    _shortlist.Remove(e.PlayerId);
                    continue;
                }

                if (now != e.Notified)
                {
                    if (now == TargetState.FreeAgent)
                    {
                        _inbox.Post("news.target_free", FullName(p));
                    }
                    else if (now == TargetState.Expiring)
                    {
                        _inbox.Post("news.target_expiring", FullName(p), p.Contract.ExpiresOn.ToString("dd/MM/yyyy", Inv));
                    }

                    e.Notified = now;
                }

                bool cheap = e.TargetPrice > 0 && now != TargetState.FreeAgent && MarketValueOf(p) <= e.TargetPrice;
                if (cheap && !e.PriceNotified)
                {
                    _inbox.Post("news.target_price", FullName(p), FormatMoney(MarketValueOf(p)));
                }

                e.PriceNotified = cheap;
            }

            SyncShortlist();
        }

        internal void TestShortlistWeek() => ShortlistWeek();

        internal void TestWeeklyScouting() => WeeklyScouting();

        private void SyncShortlist()
        {
            Data.Ops.Blobs[ShortlistKey] = string.Join(";", _shortlist.Values.OrderBy(e => e.PlayerId).Select(e =>
                e.PlayerId.ToString(Inv) + "|" + e.Priority.ToString(Inv) + "|" + e.TargetPrice.ToString(Inv) + "|" + ((int)e.Notified).ToString(Inv) + "|" + (e.PriceNotified ? "1" : "0")));
        }

        private void RestoreShortlist()
        {
            _shortlist.Clear();
            foreach (string[] f in Records(ShortlistKey, 5))
            {
                int id = int.Parse(f[0], Inv);
                if (Data.Players.ContainsKey(id))
                {
                    _shortlist[id] = new ShortlistEntry
                    {
                        PlayerId = id, Priority = int.Parse(f[1], Inv), TargetPrice = long.Parse(f[2], Inv), Notified = (TargetState)int.Parse(f[3], Inv), PriceNotified = f[4] == "1"
                    };
                }
            }
        }
    }
}

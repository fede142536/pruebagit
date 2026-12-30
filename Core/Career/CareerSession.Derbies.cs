using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Football.Core.Data;
using Football.Core.Domain;
using Football.Core.MatchCore;

namespace Football.Core.Career
{
    /// <summary>Historial del usuario contra un rival.</summary>
    public sealed class HeadToHead
    {
        /// <summary>Rival.</summary>
        public int ClubId;
        /// <summary>Ganados, empatados y perdidos.</summary>
        public int Won, Drawn, Lost;
        /// <summary>Goles a favor y en contra.</summary>
        public int GoalsFor, GoalsAgainst;

        /// <summary>Partidos jugados.</summary>
        public int Played => Won + Drawn + Lost;
    }

    // Rivalidades y clásicos: ganar o perder contra un rival histórico mueve el ánimo del plantel y la popularidad del DT más que un partido común, el buzón avisa la semana
    // previa y cuenta el resultado, y se lleva el historial contra cada rival ("h2h" en OperationsState.Blobs: "club|g|e|p|gf|gc;…", sin estado en memoria).
    public sealed partial class CareerSession
    {
        private const string HeadToHeadKey = "h2h", DerbyWarnKey = "derbywarn";

        private DerbyConfig DerbyCfg => _cfg.Career.Derbies;

        private static int LevelIndex(RivalryLevel level) => Math.Max(0, Math.Min(2, (int)level - 1));

        /// <summary>Suma a una partida ya empezada los clásicos que el archivo de equipos aprendió después (y sube los que pasaron a ser más importantes).</summary>
        /// <param name="rivalries">Rivalidades del archivo.</param>
        public void LearnRivalries(IEnumerable<RivalryDefinition> rivalries)
        {
            foreach (RivalryDefinition r in rivalries ?? Array.Empty<RivalryDefinition>())
            {
                Club a = Data.Clubs.Find(c => c.Name == r.TeamA), b = Data.Clubs.Find(c => c.Name == r.TeamB);
                if (a == null || b == null || !Enum.TryParse(r.Level, true, out RivalryLevel level))
                {
                    continue;
                }

                ClubRivalry known = Data.Rivalries.Find(x => (x.ClubA == a.Id && x.ClubB == b.Id) || (x.ClubA == b.Id && x.ClubB == a.Id));
                if (known == null)
                {
                    Data.Rivalries.Add(new ClubRivalry { ClubA = a.Id, ClubB = b.Id, Level = level, Name = r.Name });
                }
                else if (level > known.Level)
                {
                    known.Level = level;
                    known.Name = r.Name;
                }
            }
        }

        /// <summary>Nombre de la rivalidad entre dos clubes ("" si no hay).</summary>
        /// <param name="a">Club.</param>
        /// <param name="b">Club.</param>
        public string RivalryName(int a, int b) => Data.Rivalries.Find(r => (r.ClubA == a && r.ClubB == b) || (r.ClubA == b && r.ClubB == a))?.Name ?? string.Empty;

        /// <summary>Historial del usuario contra un club.</summary>
        /// <param name="clubId">Rival.</param>
        public HeadToHead HeadToHeadWith(int clubId) => ReadHeadToHead().TryGetValue(clubId, out HeadToHead h) ? h : new HeadToHead { ClubId = clubId };

        /// <summary>Rivales históricos del usuario con su historial, los más calientes primero.</summary>
        public List<(ClubRivalry Rivalry, int OpponentId, HeadToHead Record)> UserRivalries()
        {
            var list = new List<(ClubRivalry, int, HeadToHead)>();
            foreach (ClubRivalry r in Data.Rivalries.Where(r => r.ClubA == Data.UserClubId || r.ClubB == Data.UserClubId))
            {
                int other = r.ClubA == Data.UserClubId ? r.ClubB : r.ClubA;
                list.Add((r, other, HeadToHeadWith(other)));
            }

            return list.OrderByDescending(x => (int)x.Item1.Level).ThenBy(x => x.Item2).ToList();
        }

        private Dictionary<int, HeadToHead> ReadHeadToHead()
        {
            var map = new Dictionary<int, HeadToHead>();
            foreach (string[] f in Records(HeadToHeadKey, 6))
            {
                int id = int.Parse(f[0], Inv);
                map[id] = new HeadToHead { ClubId = id, Won = int.Parse(f[1], Inv), Drawn = int.Parse(f[2], Inv), Lost = int.Parse(f[3], Inv), GoalsFor = int.Parse(f[4], Inv), GoalsAgainst = int.Parse(f[5], Inv) };
            }

            return map;
        }

        private void WriteHeadToHead(Dictionary<int, HeadToHead> map)
        {
            Data.Ops.Blobs[HeadToHeadKey] = string.Join(";", map.Values.OrderBy(h => h.ClubId).Select(h => string.Join("|", new[] { h.ClubId, h.Won, h.Drawn, h.Lost, h.GoalsFor, h.GoalsAgainst }.Select(v => v.ToString(Inv)))));
        }

        /// <summary>Después de un partido del usuario: anota el historial y, si fue contra un rival histórico, mueve el ánimo, la popularidad y el buzón.</summary>
        private void AfterRivalMatch(Fixture f, MatchReport report, int side)
        {
            int opponent = f.HomeClubId == Data.UserClubId ? f.AwayClubId : f.HomeClubId;
            int mine = report.Teams[side].Goals, theirs = report.Teams[1 - side].Goals;
            Dictionary<int, HeadToHead> map = ReadHeadToHead();
            if (!map.TryGetValue(opponent, out HeadToHead h))
            {
                map[opponent] = h = new HeadToHead { ClubId = opponent };
            }

            h.GoalsFor += mine;
            h.GoalsAgainst += theirs;
            int sign = mine > theirs ? 1 : mine < theirs ? -1 : 0;
            if (sign > 0) { h.Won++; } else if (sign < 0) { h.Lost++; } else { h.Drawn++; }
            WriteHeadToHead(map);

            RivalryLevel level = RivalryBetween(Data.UserClubId, opponent);
            if (level == RivalryLevel.None)
            {
                return;
            }

            int li = LevelIndex(level);
            DerbyConfig dc = DerbyCfg;
            float morale = sign > 0 ? dc.MoraleWin[li] : sign < 0 ? -dc.MoraleLoss[li] : 0f;
            if (morale != 0f)
            {
                foreach (PlayerReport r in report.Teams[side].Players.Where(r => r.Minutes > 0f))
                {
                    Moral(r.PlayerId, morale);
                }
            }

            float pop = sign > 0 ? dc.PopularityWin[li] : sign < 0 ? -dc.PopularityLoss[li] : 0f;
            Data.Manager.Popularity = Math.Max(0f, Math.Min(100f, Data.Manager.Popularity + pop));
            string rival = Data.Club(opponent).Name, name = RivalryName(Data.UserClubId, opponent), score = mine + "-" + theirs;
            _inbox.Post(sign > 0 ? "news.derby_won" : sign < 0 ? "news.derby_lost" : "news.derby_drawn", name.Length > 0 ? name : rival, rival, score);
        }

        /// <summary>Un día antes del clásico de la semana siguiente (una sola vez por partido), el buzón avisa que se viene.</summary>
        private void DerbyWeekNotice()
        {
            Fixture next = NextUserFixture();
            if (next == null || (next.Date - Data.Today).TotalDays > DerbyCfg.NoticeDays || (next.Date - Data.Today).TotalDays < 0)
            {
                return;
            }

            int opponent = next.HomeClubId == Data.UserClubId ? next.AwayClubId : next.HomeClubId;
            if (RivalryBetween(Data.UserClubId, opponent) == RivalryLevel.None)
            {
                return;
            }

            string stamp = next.Id.ToString(Inv);
            if (Data.Ops.Blobs.TryGetValue(DerbyWarnKey, out string last) && last == stamp)
            {
                return;
            }

            Data.Ops.Blobs[DerbyWarnKey] = stamp;
            string name = RivalryName(Data.UserClubId, opponent);
            _inbox.Post("news.derby_week", name.Length > 0 ? name : Data.Club(opponent).Name, Data.Club(opponent).Name);
        }

        internal void TestAfterRivalMatch(Fixture f, MatchReport report, int side) => AfterRivalMatch(f, report, side);

        internal void TestDerbyWeekNotice() => DerbyWeekNotice();
    }
}

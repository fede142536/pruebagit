using System;
using System.Collections.Generic;
using System.Linq;
using Football.Core.Domain;
using Football.Core.MatchCore;

namespace Football.Core.Career
{
    /// <summary>Resumen de la temporada del club del usuario (todas las competiciones).</summary>
    public sealed class TeamSeasonSummary
    {
        /// <summary>Partidos jugados, ganados, empatados y perdidos.</summary>
        public int Played, Won, Drawn, Lost;
        /// <summary>Goles a favor y en contra.</summary>
        public int GoalsFor, GoalsAgainst;
        /// <summary>Partidos sin recibir gol y sin convertir.</summary>
        public int CleanSheets, FailedToScore;
        /// <summary>Puntos de local y de visitante, y partidos de cada tipo.</summary>
        public int HomePoints, AwayPoints, HomePlayed, AwayPlayed;
        /// <summary>Racha actual de partidos ganados y sin perder.</summary>
        public int WinStreak, UnbeatenStreak, LossStreak;
        /// <summary>Mayor victoria y peor derrota (diferencia de goles y marcador «a-b»), vacío si no hubo.</summary>
        public string BestWin = string.Empty, WorstLoss = string.Empty;
        /// <summary>Últimos 10 resultados (G, E, P), el más reciente al final.</summary>
        public string Form = string.Empty;

        /// <summary>Puntos totales.</summary>
        public int Points => Won * 3 + Drawn;

        /// <summary>Puntos por partido.</summary>
        public float PointsPerGame => Played > 0 ? (float)Points / Played : 0f;

        /// <summary>Diferencia de goles.</summary>
        public int GoalDifference => GoalsFor - GoalsAgainst;
    }

    /// <summary>Estadísticas de temporada de un jugador del usuario.</summary>
    public sealed class PlayerSeasonRow
    {
        /// <summary>Jugador.</summary>
        public int PlayerId;
        /// <summary>Partidos, goles y asistencias.</summary>
        public int Matches, Goals, Assists;
        /// <summary>Nota media (0 si no tiene partidos calificados).</summary>
        public float Rating;
        /// <summary>Goles más asistencias por partido.</summary>
        public float ContributionPerMatch => Matches > 0 ? (float)(Goals + Assists) / Matches : 0f;
    }

    /// <summary>Orden de la tabla del centro de datos.</summary>
    public enum DataSort
    {
        /// <summary>Nota media.</summary>
        Rating,
        /// <summary>Goles.</summary>
        Goals,
        /// <summary>Asistencias.</summary>
        Assists,
        /// <summary>Partidos.</summary>
        Matches
    }

    // Centro de datos: la temporada del club y de cada jugador en números, calculada de los partidos jugados y las estadísticas guardadas (no agrega estado).
    public sealed partial class CareerSession
    {
        /// <summary>Resumen de la temporada en curso del club del usuario.</summary>
        public TeamSeasonSummary SeasonSummary() => SeasonSummary(Data.Season);

        /// <summary>Resumen de una temporada del club que dirigía el usuario al terminarla.</summary>
        /// <param name="season">Temporada.</param>
        public TeamSeasonSummary SeasonSummary(int season)
        {
            var s = new TeamSeasonSummary();
            int clubId = season == Data.Season ? Data.UserClubId : _pastStats.Find(r => r.Season == season)?.ClubId ?? Data.UserClubId;
            List<Fixture> played = Data.Fixtures.Where(f => f.IsPlayed && Involves(f, clubId) && f.Date.Year == season).OrderBy(f => f.Date).ThenBy(f => f.Id).ToList();
            int bestWin = 0, worstLoss = 0;
            var results = new List<char>();
            foreach (Fixture f in played)
            {
                bool home = f.HomeClubId == clubId;
                int mine = home ? f.HomeGoals.Value : f.AwayGoals.Value, theirs = home ? f.AwayGoals.Value : f.HomeGoals.Value;
                s.Played++;
                s.GoalsFor += mine;
                s.GoalsAgainst += theirs;
                if (theirs == 0)
                {
                    s.CleanSheets++;
                }

                if (mine == 0)
                {
                    s.FailedToScore++;
                }

                int points = mine > theirs ? 3 : mine == theirs ? 1 : 0;
                if (home) { s.HomePoints += points; s.HomePlayed++; } else { s.AwayPoints += points; s.AwayPlayed++; }
                if (points == 3)
                {
                    s.Won++;
                    results.Add('G');
                    if (mine - theirs > bestWin) { bestWin = mine - theirs; s.BestWin = mine + "-" + theirs; }
                }
                else if (points == 1)
                {
                    s.Drawn++;
                    results.Add('E');
                }
                else
                {
                    s.Lost++;
                    results.Add('P');
                    if (theirs - mine > worstLoss) { worstLoss = theirs - mine; s.WorstLoss = mine + "-" + theirs; }
                }
            }

            for (int i = results.Count - 1; i >= 0 && results[i] == 'G'; i--)
            {
                s.WinStreak++;
            }

            for (int i = results.Count - 1; i >= 0 && results[i] != 'P'; i--)
            {
                s.UnbeatenStreak++;
            }

            for (int i = results.Count - 1; i >= 0 && results[i] == 'P'; i--)
            {
                s.LossStreak++;
            }

            s.Form = new string(results.Skip(Math.Max(0, results.Count - 10)).ToArray());
            return s;
        }

        /// <summary>Estadísticas de temporada de los jugadores del plantel del usuario con al menos un partido.</summary>
        /// <param name="sort">Orden (de mayor a menor).</param>
        public List<PlayerSeasonRow> SquadSeasonStats(DataSort sort)
        {
            var rows = new List<PlayerSeasonRow>();
            foreach (Player p in FullRoster(Data.UserClubId))
            {
                if (Data.SeasonStats.TryGetValue(p.Id, out CardStats c) && c.Matches > 0)
                {
                    rows.Add(new PlayerSeasonRow { PlayerId = p.Id, Matches = c.Matches, Goals = c.Goals, Assists = c.Assists, Rating = c.AverageRating });
                }
            }

            IOrderedEnumerable<PlayerSeasonRow> ordered = sort == DataSort.Goals ? rows.OrderByDescending(r => r.Goals).ThenByDescending(r => r.Assists)
                : sort == DataSort.Assists ? rows.OrderByDescending(r => r.Assists).ThenByDescending(r => r.Goals)
                : sort == DataSort.Matches ? rows.OrderByDescending(r => r.Matches).ThenByDescending(r => r.Rating)
                : rows.OrderByDescending(r => r.Rating).ThenByDescending(r => r.Matches);
            return ordered.ThenBy(r => r.PlayerId).ToList();
        }
    }
}

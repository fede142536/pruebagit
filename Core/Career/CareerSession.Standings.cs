using System;
using System.Collections.Generic;
using System.Linq;
using Football.Core.Domain;
using Football.Core.MatchCore;

namespace Football.Core.Career
{
    /// <summary>Zona de la tabla de posiciones a la que pertenece un puesto (cupos de copa, ascenso y descenso).</summary>
    public enum TableZone
    {
        /// <summary>Sin zona.</summary>
        None,
        /// <summary>Campeón del torneo (entra a la Copa Libertadores).</summary>
        Champion,
        /// <summary>Clasifica a la Copa Libertadores.</summary>
        Libertadores,
        /// <summary>Clasifica a la Copa Sudamericana.</summary>
        Sudamericana,
        /// <summary>Asciende a Primera.</summary>
        Promotion,
        /// <summary>Descendería hoy por los promedios.</summary>
        Relegation
    }

    /// <summary>Un jugador en una tabla de líderes (goleadores o asistidores).</summary>
    public sealed class LeaderRow
    {
        /// <summary>Jugador.</summary>
        public int PlayerId;
        /// <summary>Nombre completo.</summary>
        public string Name;
        /// <summary>Club en que juega.</summary>
        public int ClubId;
        /// <summary>Goles o asistencias.</summary>
        public int Value;
        /// <summary>Partidos jugados.</summary>
        public int Matches;
    }

    public sealed partial class CareerSession
    {
        /// <summary>
        /// Zona de un puesto de la tabla según el formato argentino del juego: en la tabla anual, los primeros cupos van a la Libertadores y los siguientes a la
        /// Sudamericana (<see cref="Competitions.ContinentalConfig"/>); en el torneo, el líder es campeón y entra a la Libertadores; en la segunda división, los
        /// primeros ascienden; y los últimos de los promedios descienden en cualquier tabla.
        /// </summary>
        /// <param name="mode">0 = torneo en juego, 1 = tabla anual, 2 = promedios.</param>
        /// <param name="rankIndex">Puesto en la tabla (0 = primero).</param>
        /// <param name="clubId">Club del puesto.</param>
        /// <param name="relegated">Clubes que hoy descenderían (<see cref="RelegationCandidates"/>), para no volver a calcularlos en cada puesto; null = los calcula.</param>
        public TableZone ZoneOf(int mode, int rankIndex, int clubId, HashSet<int> relegated = null)
        {
            if (UserDivision == 2)
            {
                return mode != 2 && rankIndex < _cfg.Career.PromotedClubs ? TableZone.Promotion : TableZone.None;
            }

            if ((relegated ?? RelegationCandidates()).Contains(clubId))
            {
                return TableZone.Relegation;
            }

            switch (mode)
            {
                case 0:
                    return rankIndex == 0 ? TableZone.Champion : TableZone.None;
                case 1:
                    int libertadores = _cfg.Career.Continental.LibertadoresSlots, sudamericana = _cfg.Career.Continental.SudamericanaSlots;
                    return rankIndex < libertadores ? TableZone.Libertadores : rankIndex < libertadores + sudamericana ? TableZone.Sudamericana : TableZone.None;
                default:
                    return TableZone.None;
            }
        }

        /// <summary>Clubes de Primera que hoy descenderían por los promedios (los últimos; solo si ya se jugó algo).</summary>
        public HashSet<int> RelegationCandidates()
        {
            List<AverageRow> rows = AveragesTable();
            bool started = Data.Fixtures.Any(f => f.IsPlayed);
            return started ? new HashSet<int>(rows.Skip(Math.Max(0, rows.Count - _cfg.Career.RelegatedClubs)).Select(r => r.ClubId)) : new HashSet<int>();
        }

        /// <summary>Máximos goleadores de la temporada en la división del usuario (más goles primero; a igualdad, menos partidos).</summary>
        /// <param name="count">Cuántos devolver.</param>
        public List<LeaderRow> TopScorers(int count) => Leaders(count, s => s.Goals);

        /// <summary>Máximos asistidores de la temporada en la división del usuario (más asistencias primero; a igualdad, menos partidos).</summary>
        /// <param name="count">Cuántos devolver.</param>
        public List<LeaderRow> TopAssisters(int count) => Leaders(count, s => s.Assists);

        private List<LeaderRow> Leaders(int count, Func<CardStats, int> value)
        {
            int division = UserDivision;
            var rows = new List<LeaderRow>();
            foreach (KeyValuePair<int, CardStats> entry in Data.SeasonStats)
            {
                int amount = value(entry.Value);
                if (amount <= 0 || !Data.Players.TryGetValue(entry.Key, out Player p) || p.ClubId == null)
                {
                    continue;
                }

                Club club = Data.Club(p.ClubId.Value);
                if (club == null || (Data.PrimeraSize > 0 && !Data.TournamentOnly && club.Division != division))
                {
                    continue;
                }

                rows.Add(new LeaderRow { PlayerId = p.Id, Name = (p.FirstName + " " + p.LastName).Trim(), ClubId = club.Id, Value = amount, Matches = entry.Value.Matches });
            }

            return rows.OrderByDescending(r => r.Value).ThenBy(r => r.Matches).ThenBy(r => r.PlayerId).Take(count).ToList();
        }
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Football.Core.Domain;

namespace Football.Core.Career
{
    /// <summary>Un número de las estadísticas de un jugador. Los que son porcentaje o promedio solo existen si hubo con qué calcularlos.</summary>
    public enum PlayerStat
    {
        /// <summary>Partidos jugados.</summary>
        Matches,
        /// <summary>Partidos como titular.</summary>
        Starts,
        /// <summary>Minutos.</summary>
        Minutes,
        /// <summary>Goles.</summary>
        Goals,
        /// <summary>Asistencias.</summary>
        Assists,
        /// <summary>Goles más asistencias.</summary>
        Contributions,
        /// <summary>Nota media.</summary>
        Rating,
        /// <summary>Amarillas.</summary>
        Yellows,
        /// <summary>Rojas.</summary>
        Reds,
        /// <summary>Remates.</summary>
        Shots,
        /// <summary>Remates al arco.</summary>
        ShotsOnTarget,
        /// <summary>Porcentaje de remates que van al arco.</summary>
        ShotAccuracy,
        /// <summary>Goles esperados según los remates que tuvo.</summary>
        ExpectedGoals,
        /// <summary>Porcentaje de remates que terminan en gol.</summary>
        Conversion,
        /// <summary>Minutos por gol.</summary>
        MinutesPerGoal,
        /// <summary>Pases intentados.</summary>
        Passes,
        /// <summary>Porcentaje de pases completados.</summary>
        PassAccuracy,
        /// <summary>Pelotas recuperadas.</summary>
        Recoveries,
        /// <summary>Pases del rival cortados.</summary>
        Interceptions,
        /// <summary>Quites ganados.</summary>
        TacklesWon,
        /// <summary>Quites intentados.</summary>
        Tackles,
        /// <summary>Porcentaje de quites ganados.</summary>
        TackleSuccess,
        /// <summary>Remates tapados.</summary>
        Blocks,
        /// <summary>Faltas cometidas.</summary>
        Fouls,
        /// <summary>Partidos con la valla invicta.</summary>
        CleanSheets,
        /// <summary>Atajadas.</summary>
        Saves,
        /// <summary>Porcentaje de remates al arco que atajó.</summary>
        SaveRate,
        /// <summary>Goles recibidos (arqueros).</summary>
        Conceded,
        /// <summary>Goles recibidos por partido (arqueros).</summary>
        ConcededPerMatch
    }

    /// <summary>Ajustes de las estadísticas de los jugadores.</summary>
    public sealed class PlayerStatsConfig
    {
        /// <summary>Minutos que hay que jugar para que cuente la valla invicta.</summary>
        public float CleanSheetMinutes = 60f;
        /// <summary>
        /// Para encabezar una tabla de porcentajes, promedios o nota hay que haber jugado (e intentado) al menos esta parte de lo que jugó el que más: si no, el que
        /// pateó una vez y la metió sería el mejor del año.
        /// </summary>
        public float RankingShare = 0.25f;
        /// <summary>Temporadas anteriores del plantel que se guardan.</summary>
        public int SeasonsKept = 15;
    }

    /// <summary>Lo que hizo un jugador en los partidos de una temporada, además de los goles, las asistencias y la nota, que ya llevaba la ficha.</summary>
    public sealed class SeasonActions
    {
        // El orden es el del guardado: lo nuevo se agrega al final.
        private const int Fields = 19;

        /// <summary>Partidos contados (en una partida vieja, menos que los jugados: antes no se guardaba nada de esto).</summary>
        public int Matches;
        /// <summary>Partidos como titular.</summary>
        public int Starts;
        /// <summary>Minutos.</summary>
        public float Minutes;
        /// <summary>Remates, remates al arco y goles esperados.</summary>
        public int Shots, ShotsOnTarget;
        /// <summary>Goles esperados.</summary>
        public float ExpectedGoals;
        /// <summary>Pases intentados y completados.</summary>
        public int Passes, PassesCompleted;
        /// <summary>Pelotas recuperadas, pases cortados, remates tapados, quites intentados y ganados.</summary>
        public int Recoveries, Interceptions, Blocks, Tackles, TacklesWon;
        /// <summary>Faltas, amarillas y rojas.</summary>
        public int Fouls, Yellows, Reds;
        /// <summary>Atajadas, goles recibidos (arqueros) y vallas invictas.</summary>
        public int Saves, Conceded, CleanSheets;

        /// <summary>Suma un partido.</summary>
        /// <param name="p">Informe del jugador.</param>
        /// <param name="conceded">Goles que recibió como arquero.</param>
        /// <param name="cleanSheet">Jugó lo suficiente y su equipo no recibió goles.</param>
        public void Add(PlayerReport p, int conceded, bool cleanSheet)
        {
            PlayerMatchStats s = p.Stats;
            Matches++;
            Starts += p.Started ? 1 : 0;
            Minutes += p.Minutes;
            Shots += s.Shots;
            ShotsOnTarget += s.ShotsOnTarget;
            ExpectedGoals += s.Xg;
            Passes += s.Passes;
            PassesCompleted += s.PassesCompleted;
            Recoveries += s.Recoveries;
            Interceptions += s.Interceptions;
            Blocks += s.Blocks;
            Tackles += s.Tackles;
            TacklesWon += s.TacklesWon;
            Fouls += s.Fouls;
            Yellows += s.Yellows;
            Reds += s.Reds;
            Saves += s.Saves;
            Conceded += conceded;
            CleanSheets += cleanSheet ? 1 : 0;
        }

        /// <summary>Texto para guardar.</summary>
        public string Encode()
        {
            string N(float v) => v.ToString("0.####", CultureInfo.InvariantCulture);
            return string.Join(",", new[]
            {
                Matches, Starts, Minutes, Shots, ShotsOnTarget, ExpectedGoals, Passes, PassesCompleted, Recoveries, Interceptions, Blocks, Tackles, TacklesWon, Fouls,
                Yellows, Reds, Saves, Conceded, CleanSheets
            }.Select(v => N(v)));
        }

        /// <summary>Lee lo que escribió <see cref="Encode"/>.</summary>
        /// <param name="text">Texto.</param>
        /// <returns>Los números, o null si el texto está dañado.</returns>
        public static SeasonActions Decode(string text)
        {
            string[] f = (text ?? string.Empty).Split(',');
            var v = new float[Fields];
            for (int i = 0; i < Fields; i++)
            {
                if (i >= f.Length || !float.TryParse(f[i], NumberStyles.Float, CultureInfo.InvariantCulture, out v[i]))
                {
                    return null;
                }
            }

            int I(int i) => (int)Math.Round(v[i]);
            return new SeasonActions
            {
                Matches = I(0), Starts = I(1), Minutes = v[2], Shots = I(3), ShotsOnTarget = I(4), ExpectedGoals = v[5], Passes = I(6), PassesCompleted = I(7), Recoveries = I(8),
                Interceptions = I(9), Blocks = I(10), Tackles = I(11), TacklesWon = I(12), Fouls = I(13), Yellows = I(14), Reds = I(15), Saves = I(16), Conceded = I(17), CleanSheets = I(18)
            };
        }
    }

    /// <summary>La temporada de un jugador en números (una fila de la tabla).</summary>
    public sealed class PlayerStatsRow
    {
        /// <summary>Temporada.</summary>
        public int Season;
        /// <summary>Jugador (puede no existir más si la temporada es vieja) y su club.</summary>
        public int PlayerId, ClubId;
        /// <summary>Nombre y apellido.</summary>
        public string FirstName = string.Empty, LastName = string.Empty;
        /// <summary>Puesto.</summary>
        public Position Position;
        /// <summary>Partidos, goles y asistencias.</summary>
        public int Matches, Goals, Assists;
        /// <summary>Suma de notas y partidos con nota.</summary>
        public float RatingSum;
        /// <summary>Partidos con nota.</summary>
        public int Rated;
        /// <summary>El resto de los números (null si todavía no se contó ningún partido).</summary>
        public SeasonActions Actions;

        /// <summary>Partidos de los que solo se saben goles, asistencias y nota: se jugaron antes de que el juego guardara lo demás.</summary>
        public int Uncounted => Math.Max(0, Matches - (Actions?.Matches ?? 0));

        /// <summary>Valor de una estadística.</summary>
        /// <param name="stat">Cuál.</param>
        /// <returns>El número (los porcentajes, de 0 a 100), o null si no hay con qué calcularlo.</returns>
        public float? Value(PlayerStat stat)
        {
            switch (stat)
            {
                case PlayerStat.Matches: return Matches;
                case PlayerStat.Goals: return Goals;
                case PlayerStat.Assists: return Assists;
                case PlayerStat.Contributions: return Goals + Assists;
                case PlayerStat.Rating: return Rated > 0 ? RatingSum / Rated : (float?)null;
            }

            SeasonActions a = Actions;
            if (a == null)
            {
                return null;
            }

            switch (stat)
            {
                case PlayerStat.Starts: return a.Starts;
                case PlayerStat.Minutes: return (float)Math.Round(a.Minutes);
                case PlayerStat.Yellows: return a.Yellows;
                case PlayerStat.Reds: return a.Reds;
                case PlayerStat.Shots: return a.Shots;
                case PlayerStat.ShotsOnTarget: return a.ShotsOnTarget;
                case PlayerStat.ShotAccuracy: return Percent(a.ShotsOnTarget, a.Shots);
                case PlayerStat.ExpectedGoals: return a.ExpectedGoals;
                case PlayerStat.Conversion: return Uncounted > 0 ? null : Percent(Goals, a.Shots); // los goles de antes no tienen sus remates
                case PlayerStat.MinutesPerGoal: return Uncounted > 0 || Goals == 0 ? (float?)null : a.Minutes / Goals;
                case PlayerStat.Passes: return a.Passes;
                case PlayerStat.PassAccuracy: return Percent(a.PassesCompleted, a.Passes);
                case PlayerStat.Recoveries: return a.Recoveries;
                case PlayerStat.Interceptions: return a.Interceptions;
                case PlayerStat.TacklesWon: return a.TacklesWon;
                case PlayerStat.Tackles: return a.Tackles;
                case PlayerStat.TackleSuccess: return Percent(a.TacklesWon, a.Tackles);
                case PlayerStat.Blocks: return a.Blocks;
                case PlayerStat.Fouls: return a.Fouls;
                case PlayerStat.CleanSheets: return a.CleanSheets;
                case PlayerStat.Saves: return a.Saves;
                case PlayerStat.SaveRate: return Percent(a.Saves, a.Saves + a.Conceded);
                case PlayerStat.Conceded: return a.Conceded;
                case PlayerStat.ConcededPerMatch: return a.Minutes > 0f ? a.Conceded * FullMatch / a.Minutes : (float?)null;
                default: return null;
            }
        }

        private const float FullMatch = 90f;

        private static float? Percent(int part, int whole) => whole > 0 ? 100f * Math.Min(part, whole) / whole : (float?)null;

        /// <summary>De cuántos intentos sale el porcentaje o promedio (0 si la estadística es una cuenta simple).</summary>
        /// <param name="stat">Estadística.</param>
        public float SampleOf(PlayerStat stat)
        {
            switch (stat)
            {
                case PlayerStat.Rating: return Rated;
                case PlayerStat.ShotAccuracy: case PlayerStat.Conversion: return Actions?.Shots ?? 0;
                case PlayerStat.PassAccuracy: return Actions?.Passes ?? 0;
                case PlayerStat.TackleSuccess: return Actions?.Tackles ?? 0;
                case PlayerStat.SaveRate: return Actions == null ? 0 : Actions.Saves + Actions.Conceded;
                case PlayerStat.ConcededPerMatch: case PlayerStat.MinutesPerGoal: return Actions?.Minutes ?? 0f;
                default: return 0f;
            }
        }
    }

    /// <summary>Orden y comparación de las filas de estadísticas (sin estado: lo usan las tablas y la hoja de cada jugador).</summary>
    public static class PlayerStatTable
    {
        /// <summary>La estadística es un porcentaje (se muestra con %).</summary>
        /// <param name="stat">Estadística.</param>
        public static bool IsPercent(PlayerStat stat) => stat == PlayerStat.ShotAccuracy || stat == PlayerStat.Conversion || stat == PlayerStat.PassAccuracy
            || stat == PlayerStat.TackleSuccess || stat == PlayerStat.SaveRate;

        /// <summary>Menos es mejor: tarjetas, faltas y goles recibidos no se festejan.</summary>
        /// <param name="stat">Estadística.</param>
        public static bool LowerIsBetter(PlayerStat stat) => stat == PlayerStat.ConcededPerMatch || stat == PlayerStat.MinutesPerGoal || IsCost(stat);

        /// <summary>Lo que cuesta caro: no se destaca al que más tiene.</summary>
        /// <param name="stat">Estadística.</param>
        public static bool IsCost(PlayerStat stat) => stat == PlayerStat.Yellows || stat == PlayerStat.Reds || stat == PlayerStat.Fouls || stat == PlayerStat.Conceded;

        /// <summary>
        /// Ordena una tabla: de más a menos (los promedios en los que menos es mejor, al revés). Primero los que tienen una muestra suficiente, después los demás y al
        /// final los que no tienen el dato.
        /// </summary>
        /// <param name="rows">Filas.</param>
        /// <param name="stat">Estadística.</param>
        /// <param name="share">Parte de la muestra del que más tiene que hace falta (<see cref="PlayerStatsConfig.RankingShare"/>).</param>
        public static List<PlayerStatsRow> Sort(IEnumerable<PlayerStatsRow> rows, PlayerStat stat, float share)
        {
            List<PlayerStatsRow> all = rows.ToList();
            float needed = share * all.Select(r => r.SampleOf(stat)).DefaultIfEmpty(0f).Max();
            float sign = LowerIsBetter(stat) && !IsCost(stat) ? -1f : 1f;
            return all.OrderBy(r => r.Value(stat) == null ? 2 : r.SampleOf(stat) < needed ? 1 : 0).ThenByDescending(r => sign * (r.Value(stat) ?? 0f))
                .ThenByDescending(r => r.Value(PlayerStat.Rating) ?? 0f).ThenByDescending(r => r.Matches).ThenBy(r => r.PlayerId).ToList();
        }

        /// <summary>Puesto de un jugador en una estadística (1 = el mejor); 0 si no hay con quién compararlo, no tiene el dato, no alcanza la muestra o está en cero.</summary>
        /// <param name="rows">Filas con las que se compara.</param>
        /// <param name="row">Jugador.</param>
        /// <param name="stat">Estadística.</param>
        /// <param name="share">Ver <see cref="Sort"/>.</param>
        public static int RankOf(IReadOnlyList<PlayerStatsRow> rows, PlayerStatsRow row, PlayerStat stat, float share)
        {
            float needed = share * rows.Select(r => r.SampleOf(stat)).DefaultIfEmpty(0f).Max();
            float? mine = row.Value(stat);
            if (rows.Count < 2 || mine == null || mine.Value <= 0f && !LowerIsBetter(stat) || row.SampleOf(stat) < needed || IsCost(stat))
            {
                return 0;
            }

            return 1 + rows.Count(r => r.PlayerId != row.PlayerId && r.SampleOf(stat) >= needed && r.Value(stat) is float other
                                       && (LowerIsBetter(stat) ? other < mine.Value : other > mine.Value));
        }
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.Competitions
{
    /// <summary>Copa continental de la CONMEBOL.</summary>
    public enum ContinentalKind
    {
        /// <summary>Copa Libertadores.</summary>
        Libertadores = 0,
        /// <summary>Copa Sudamericana.</summary>
        Sudamericana = 1
    }

    /// <summary>Fase de una copa continental.</summary>
    public enum ContinentalStage
    {
        /// <summary>Fase de grupos (8 grupos de 4, ida y vuelta).</summary>
        Group = 0,
        /// <summary>Octavos de final (ida y vuelta).</summary>
        RoundOf16 = 1,
        /// <summary>Cuartos de final (ida y vuelta).</summary>
        Quarter = 2,
        /// <summary>Semifinales (ida y vuelta).</summary>
        Semi = 3,
        /// <summary>Final (partido único).</summary>
        Final = 4
    }

    /// <summary>Club extranjero de las copas, con una fuerza estimada en la misma escala que la media de un plantel del juego.</summary>
    [Serializable]
    public sealed class ForeignClub
    {
        /// <summary>Nombre.</summary>
        public string Name = string.Empty;
        /// <summary>País.</summary>
        public string Country = string.Empty;
        /// <summary>Fuerza (media del plantel, 50 a 80).</summary>
        public float Strength = 60f;
        /// <summary>Copa en la que juega: 0 Libertadores, 1 Sudamericana.</summary>
        public int Cup;
    }

    /// <summary>Participante de una copa: un club del juego (con su identificador) o uno extranjero (identificador −1).</summary>
    public sealed class ContinentalTeam
    {
        /// <summary>Nombre.</summary>
        public string Name = string.Empty;
        /// <summary>País.</summary>
        public string Country = string.Empty;
        /// <summary>Fuerza.</summary>
        public float Strength;
        /// <summary>Identificador del club en el juego, o −1 si es extranjero.</summary>
        public int ClubId = -1;
    }

    /// <summary>Un partido de una copa continental.</summary>
    public sealed class ContinentalMatch
    {
        /// <summary>Identificador dentro de la copa.</summary>
        public int Id;
        /// <summary>Fase.</summary>
        public ContinentalStage Stage;
        /// <summary>Fecha de grupos (1 a 6) o partido de ida (1) y vuelta (2) en las eliminatorias.</summary>
        public int Leg;
        /// <summary>Grupo (0 a 7) en la fase de grupos; en las eliminatorias, el cruce (0 en adelante).</summary>
        public int Tie;
        /// <summary>Local (índice en <see cref="ContinentalCup.Teams"/>).</summary>
        public int Home;
        /// <summary>Visitante (índice en <see cref="ContinentalCup.Teams"/>).</summary>
        public int Away;
        /// <summary>Fecha.</summary>
        public DateTime Date;
        /// <summary>Tiene resultado.</summary>
        public bool Played;
        /// <summary>Goles del local.</summary>
        public int HomeGoals;
        /// <summary>Goles del visitante.</summary>
        public int AwayGoals;
        /// <summary>Penales del local (solo si se definió por penales).</summary>
        public int HomePenalties;
        /// <summary>Penales del visitante.</summary>
        public int AwayPenalties;
    }

    /// <summary>
    /// Reglas y fechas de las copas continentales (valores en <c>Data/balance/career.json</c>).
    /// </summary>
    [Serializable]
    public sealed class ContinentalRules
    {
        /// <summary>Días desde el inicio de la temporada hasta cada fecha de grupos (miércoles).</summary>
        public int[] GroupDays = { 72, 86, 93, 100, 107, 121 };
        /// <summary>Días de la ida y la vuelta de octavos, cuartos y semifinales (en ese orden).</summary>
        public int[] KnockoutDays = { 198, 205, 219, 226, 247, 254 };
        /// <summary>Día de la final.</summary>
        public int FinalDay = 296;
        /// <summary>Goles medios de un equipo parejo jugando de local.</summary>
        public float HomeGoals = 1.45f;
        /// <summary>Goles medios de un equipo parejo jugando de visitante.</summary>
        public float AwayGoals = 1.0f;
        /// <summary>Cuánto cambia la media de goles por cada punto de diferencia de fuerza (en logaritmo).</summary>
        public float StrengthSensitivity = 0.06f;
        /// <summary>Probabilidad de convertir un penal en una tanda simulada.</summary>
        public float PenaltyChance = 0.75f;
        /// <summary>Cuánto mejora la probabilidad de ganar la tanda por cada punto de fuerza de diferencia.</summary>
        public float PenaltyStrengthBonus = 0.004f;
        /// <summary>Reputación que gana un club del juego al pasar de fase.</summary>
        public int ReputationPerRound = 1;
        /// <summary>Reputación que gana un club del juego al salir campeón.</summary>
        public int ReputationChampion = 5;
        /// <summary>Premio por empezar la fase de grupos (dólares; el juego lo pasa a pesos).</summary>
        public long StartFeeUsd = 1_500_000;
        /// <summary>Premio por ganar un partido de grupos (dólares).</summary>
        public long GroupWinUsd = 300_000;
        /// <summary>Premio por empatar un partido de grupos (dólares).</summary>
        public long GroupDrawUsd = 100_000;
        /// <summary>Premio por llegar a octavos, cuartos, semifinales y final (dólares).</summary>
        public long[] RoundUsd = { 700_000, 1_000_000, 1_500_000, 2_500_000 };
        /// <summary>Premio por salir campeón (dólares).</summary>
        public long ChampionUsd = 8_000_000;
        /// <summary>Los premios de la Sudamericana son esta fracción de los de la Libertadores.</summary>
        public float SudamericanaPrizeFactor = 0.4f;
    }

    /// <summary>
    /// Una copa continental completa: sorteo de 8 grupos de 4 (cabezas de serie por fuerza, sin dos clubes del mismo país en un grupo), seis fechas de grupos
    /// ida y vuelta, octavos, cuartos y semifinales a doble partido (gana el global; si empatan, penales) y final a partido único. Clasifican los dos primeros de cada grupo.
    /// Los resultados los pone quien la maneja (<see cref="Record"/>) y las fases siguientes se arman solas con <see cref="Advance"/>.
    /// </summary>
    public sealed class ContinentalCup
    {
        private const int GroupCount = 8, GroupSize = 4, TeamCount = 32;
        private readonly DateTime _start;
        private readonly ContinentalRules _rules;

        /// <summary>Crea una copa a partir de sus 32 participantes y la sortea.</summary>
        /// <param name="kind">Copa.</param>
        /// <param name="season">Temporada.</param>
        /// <param name="teams">Los 32 participantes.</param>
        /// <param name="seasonStart">Inicio de la temporada (las fechas cuentan desde ahí).</param>
        /// <param name="rules">Reglas y fechas.</param>
        /// <param name="rng">Azar del sorteo.</param>
        public ContinentalCup(ContinentalKind kind, int season, IReadOnlyList<ContinentalTeam> teams, DateTime seasonStart, ContinentalRules rules, IRandom rng)
        {
            if (teams.Count != TeamCount)
            {
                throw new ArgumentException("Una copa continental tiene " + TeamCount + " participantes.");
            }

            Kind = kind;
            Season = season;
            _start = seasonStart;
            _rules = rules;
            Teams = teams.ToList();
            Groups = Draw(rng);
            for (int leg = 0; leg < 6; leg++)
            {
                // Seis fechas: ida de la 1 a la 3 y vuelta de la 4 a la 6, con rotación de rivales (todos contra todos).
                int[,] pairs = leg % 3 == 0 ? new[,] { { 0, 1 }, { 2, 3 } } : leg % 3 == 1 ? new[,] { { 0, 2 }, { 1, 3 } } : new[,] { { 0, 3 }, { 1, 2 } };
                for (int g = 0; g < GroupCount; g++)
                {
                    for (int k = 0; k < 2; k++)
                    {
                        int a = Groups[g][pairs[k, 0]], b = Groups[g][pairs[k, 1]];
                        bool reverse = leg >= 3;
                        Add(ContinentalStage.Group, leg + 1, g, reverse ? b : a, reverse ? a : b, Day(_rules.GroupDays[leg]));
                    }
                }
            }
        }

        private ContinentalCup(ContinentalKind kind, int season, DateTime seasonStart, ContinentalRules rules)
        {
            Kind = kind;
            Season = season;
            _start = seasonStart;
            _rules = rules;
            Teams = new List<ContinentalTeam>();
            Groups = new List<List<int>>();
        }

        /// <summary>Copa.</summary>
        public ContinentalKind Kind { get; }

        /// <summary>Temporada.</summary>
        public int Season { get; }

        /// <summary>Participantes.</summary>
        public List<ContinentalTeam> Teams { get; }

        /// <summary>Grupos sorteados (índices en <see cref="Teams"/>, del 0 al 7).</summary>
        public List<List<int>> Groups { get; }

        /// <summary>Todos los partidos armados hasta ahora (los de fases siguientes se agregan al terminar la anterior).</summary>
        public List<ContinentalMatch> Matches { get; } = new List<ContinentalMatch>();

        /// <summary>Campeón (índice en <see cref="Teams"/>), o −1 mientras se juega.</summary>
        public int Champion { get; private set; } = -1;

        /// <summary>Fase en juego.</summary>
        public ContinentalStage Stage => Matches.Count == 0 ? ContinentalStage.Group : Matches[Matches.Count - 1].Stage;

        /// <summary>La copa terminó.</summary>
        public bool Finished => Champion >= 0;

        /// <summary>Último partido de la copa (fecha).</summary>
        public DateTime LastDate => Matches.Count == 0 ? _start : Matches.Max(m => m.Date);

        private DateTime Day(int days) => _start.AddDays(days);

        private ContinentalMatch Add(ContinentalStage stage, int leg, int tie, int home, int away, DateTime date)
        {
            var m = new ContinentalMatch { Id = Matches.Count + 1, Stage = stage, Leg = leg, Tie = tie, Home = home, Away = away, Date = date };
            Matches.Add(m);
            return m;
        }

        /// <summary>Partidos sin jugar de una fecha.</summary>
        /// <param name="date">Fecha.</param>
        public List<ContinentalMatch> MatchesOn(DateTime date) => Matches.Where(m => !m.Played && m.Date.Date == date.Date).ToList();

        /// <summary>Partidos de un equipo.</summary>
        /// <param name="team">Índice del equipo.</param>
        public List<ContinentalMatch> MatchesOf(int team) => Matches.Where(m => m.Home == team || m.Away == team).ToList();

        /// <summary>Índice del equipo de un club del juego (−1 si no juega esta copa).</summary>
        /// <param name="clubId">Club.</param>
        public int TeamOfClub(int clubId) => Teams.FindIndex(t => t.ClubId == clubId);

        /// <summary>Posiciones de un grupo, del primero al último.</summary>
        /// <param name="group">Grupo (0 a 7).</param>
        public List<Standing> GroupTable(int group)
        {
            var table = new LeagueTable(Groups[group], new[] { Tiebreaker.Points, Tiebreaker.GoalDifference, Tiebreaker.GoalsFor, Tiebreaker.AwayGoals, Tiebreaker.Wins });
            foreach (ContinentalMatch m in Matches.Where(m => m.Stage == ContinentalStage.Group && m.Tie == group && m.Played))
            {
                table.Add(new Fixture { HomeClubId = m.Home, AwayClubId = m.Away, HomeGoals = m.HomeGoals, AwayGoals = m.AwayGoals });
            }

            return table.Ranked();
        }

        /// <summary>Equipos que siguen en carrera (todos mientras dura la fase de grupos que no definió nada).</summary>
        public List<int> Alive()
        {
            if (Stage == ContinentalStage.Group)
            {
                return Enumerable.Range(0, Teams.Count).ToList();
            }

            var alive = new HashSet<int>(Matches.Where(m => m.Stage == Stage).SelectMany(m => new[] { m.Home, m.Away }));
            foreach (ContinentalMatch m in Matches.Where(m => m.Stage == Stage && m.Played && m.Leg == (Stage == ContinentalStage.Final ? 1 : 2)))
            {
                alive.Remove(Loser(m));
            }

            return alive.ToList();
        }

        /// <summary>Anota el resultado de un partido (los penales solo cuentan si definen una eliminatoria).</summary>
        /// <param name="match">Partido.</param>
        /// <param name="homeGoals">Goles del local.</param>
        /// <param name="awayGoals">Goles del visitante.</param>
        /// <param name="homePenalties">Penales del local (0 si no hubo).</param>
        /// <param name="awayPenalties">Penales del visitante.</param>
        public void Record(ContinentalMatch match, int homeGoals, int awayGoals, int homePenalties = 0, int awayPenalties = 0)
        {
            match.HomeGoals = homeGoals;
            match.AwayGoals = awayGoals;
            match.HomePenalties = homePenalties;
            match.AwayPenalties = awayPenalties;
            match.Played = true;
        }

        /// <summary>
        /// Resultado simulado por la fuerza de los equipos (goles de Poisson); si es una eliminatoria que se decide en ese partido y queda igualada, la define una tanda.
        /// </summary>
        /// <param name="match">Partido a jugar.</param>
        /// <param name="rng">Azar.</param>
        /// <param name="homeEdge">Puntos de fuerza de más para el local (la altura).</param>
        public void Simulate(ContinentalMatch match, IRandom rng, float homeEdge = 0f)
        {
            (int hg, int ag) = Score(Teams[match.Home].Strength + homeEdge, Teams[match.Away].Strength, _rules, rng);
            Record(match, hg, ag);
            ResolvePenalties(match, rng);
        }

        /// <summary>Resultado al azar de un partido entre dos equipos según su fuerza (goles de Poisson).</summary>
        /// <param name="home">Fuerza del local.</param>
        /// <param name="away">Fuerza del visitante.</param>
        /// <param name="rules">Reglas (goles medios y cuánto pesa la diferencia).</param>
        /// <param name="rng">Azar.</param>
        public static (int Home, int Away) Score(float home, float away, ContinentalRules rules, IRandom rng)
        {
            float diff = home - away;
            int hg = Poisson(rng, rules.HomeGoals * (float)Math.Exp(rules.StrengthSensitivity * diff * 0.5f));
            int ag = Poisson(rng, rules.AwayGoals * (float)Math.Exp(-rules.StrengthSensitivity * diff * 0.5f));
            return (hg, ag);
        }

        /// <summary>Si el partido (ya anotado) deja una eliminatoria igualada, la define una tanda simple: cinco por equipo y, si siguen igualados, de a uno.</summary>
        /// <param name="match">Partido con resultado.</param>
        /// <param name="rng">Azar.</param>
        public void ResolvePenalties(ContinentalMatch match, IRandom rng)
        {
            match.HomePenalties = match.AwayPenalties = 0;
            if (!TieStillOpen(match, match.HomeGoals, match.AwayGoals))
            {
                return;
            }

            (match.HomePenalties, match.AwayPenalties) = PenaltyScore(Teams[match.Home].Strength - Teams[match.Away].Strength, _rules, rng);
        }

        /// <summary>Tanda de penales simple: cinco por equipo y, si siguen igualados, otra vuelta.</summary>
        /// <param name="advantage">Diferencia de fuerza a favor del local.</param>
        /// <param name="rules">Reglas (acierto y cuánto pesa la diferencia).</param>
        /// <param name="rng">Azar.</param>
        public static (int Home, int Away) PenaltyScore(float advantage, ContinentalRules rules, IRandom rng)
        {
            float edge = MathUtil.Clamp(rules.PenaltyStrengthBonus * advantage, -0.15f, 0.15f);
            int hp, ap;
            do
            {
                hp = ap = 0;
                for (int i = 0; i < 5; i++)
                {
                    hp += rng.Chance(rules.PenaltyChance + edge) ? 1 : 0;
                    ap += rng.Chance(rules.PenaltyChance - edge) ? 1 : 0;
                }
            }
            while (hp == ap);
            return (hp, ap);
        }

        /// <summary>El partido es el que define la eliminatoria: la vuelta de octavos, cuartos o semifinales, o la final.</summary>
        /// <param name="match">Partido.</param>
        public static bool IsDecider(ContinentalMatch match) => match.Stage == ContinentalStage.Final || (match.Stage != ContinentalStage.Group && match.Leg == 2);

        /// <summary>
        /// Goles de ventaja que trae el local de este partido de los anteriores de la serie (en la vuelta, lo que hizo menos lo que recibió en la ida; 0 en el resto).
        /// </summary>
        /// <param name="match">Partido.</param>
        public int HomeLead(ContinentalMatch match)
        {
            if (match.Stage == ContinentalStage.Group || match.Stage == ContinentalStage.Final || match.Leg != 2)
            {
                return 0;
            }

            ContinentalMatch first = Matches.Find(m => m.Stage == match.Stage && m.Tie == match.Tie && m.Leg == 1);
            return first == null ? 0 : first.AwayGoals - first.HomeGoals;
        }

        /// <summary>Con este resultado, la eliminatoria sigue igualada al terminar el partido que la define (hay que jugar prórroga y penales).</summary>
        /// <param name="match">Partido.</param>
        /// <param name="homeGoals">Goles del local.</param>
        /// <param name="awayGoals">Goles del visitante.</param>
        public bool TieStillOpen(ContinentalMatch match, int homeGoals, int awayGoals) => IsDecider(match) && homeGoals + HomeLead(match) == awayGoals;

        private static int Poisson(IRandom rng, float mean)
        {
            double limit = Math.Exp(-mean), product = 1.0;
            int k = 0;
            do
            {
                k++;
                product *= rng.NextFloat();
            }
            while (product > limit && k < 12);
            return k - 1;
        }

        /// <summary>Equipo que pierde la eliminatoria que cierra este partido (vuelta, o final).</summary>
        private int Loser(ContinentalMatch m) => Winner(m) == m.Home ? m.Away : m.Home;

        /// <summary>Equipo que gana la eliminatoria que cierra este partido (la vuelta, o la final).</summary>
        /// <param name="m">Partido de vuelta o final, ya jugado.</param>
        public int Winner(ContinentalMatch m)
        {
            int home = m.HomeGoals, away = m.AwayGoals;
            if (m.Stage != ContinentalStage.Final)
            {
                ContinentalMatch first = Matches.Find(x => x.Stage == m.Stage && x.Tie == m.Tie && x.Leg == 1);
                home += first.AwayGoals;
                away += first.HomeGoals;
            }

            if (home != away)
            {
                return home > away ? m.Home : m.Away;
            }

            return m.HomePenalties > m.AwayPenalties ? m.Home : m.Away;
        }

        /// <summary>
        /// Si la fase en juego terminó, arma la siguiente (octavos con los dos primeros de cada grupo; después, los ganadores en orden de cuadro) o define al campeón.
        /// Llamarlo después de anotar resultados.
        /// </summary>
        public void Advance()
        {
            if (Finished || Matches.Any(m => !m.Played))
            {
                return;
            }

            switch (Stage)
            {
                case ContinentalStage.Group:
                    BuildRoundOf16();
                    break;
                case ContinentalStage.Final:
                    Champion = Winner(Matches[Matches.Count - 1]);
                    break;
                default:
                    BuildNextRound(Stage);
                    break;
            }
        }

        private void BuildRoundOf16()
        {
            var winners = new int[GroupCount];
            var seconds = new int[GroupCount];
            for (int g = 0; g < GroupCount; g++)
            {
                List<Standing> table = GroupTable(g);
                winners[g] = table[0].ClubId;
                seconds[g] = table[1].ClubId;
            }

            // Primero de un grupo contra segundo del grupo vecino (A-B, C-D, E-F, G-H y a la inversa); el primero juega la vuelta de local.
            for (int tie = 0; tie < GroupCount; tie++)
            {
                int pair = tie / 2 * 2, other = pair + (tie % 2 == 0 ? 1 : 0), self = pair + (tie % 2);
                AddTie(ContinentalStage.RoundOf16, tie, seconds[other], winners[self], 0);
            }
        }

        private void BuildNextRound(ContinentalStage stage)
        {
            ContinentalStage next = stage + 1;
            var winners = Matches.Where(m => m.Stage == stage && m.Leg == 2).OrderBy(m => m.Tie).Select(Winner).ToList();
            if (next == ContinentalStage.Final)
            {
                Add(ContinentalStage.Final, 1, 0, winners[0], winners[1], Day(_rules.FinalDay));
                return;
            }

            for (int tie = 0; tie < winners.Count / 2; tie++)
            {
                int a = winners[2 * tie], b = winners[2 * tie + 1];
                // Juega la vuelta de local el de mayor fuerza.
                bool aHomeSecond = Teams[a].Strength >= Teams[b].Strength;
                AddTie(next, tie, aHomeSecond ? b : a, aHomeSecond ? a : b, 0);
            }
        }

        private void AddTie(ContinentalStage stage, int tie, int firstHome, int secondHome, int unused)
        {
            int index = (int)stage - 1; // octavos 0, cuartos 1, semifinales 2
            Add(stage, 1, tie, firstHome, secondHome, Day(_rules.KnockoutDays[index * 2]));
            Add(stage, 2, tie, secondHome, firstHome, Day(_rules.KnockoutDays[index * 2 + 1]));
        }

        /// <summary>Sorteo: cuatro bombos de ocho por fuerza; cada bombo reparte un equipo por grupo, sin repetir país en el grupo.</summary>
        private List<List<int>> Draw(IRandom rng)
        {
            List<int> order = Enumerable.Range(0, Teams.Count).OrderByDescending(i => Teams[i].Strength).ThenBy(i => i).ToList();
            for (int attempt = 0; attempt < 400; attempt++)
            {
                var groups = Enumerable.Range(0, GroupCount).Select(_ => new List<int>()).ToList();
                bool ok = true;
                for (int pot = 0; pot < GroupSize && ok; pot++)
                {
                    List<int> teams = order.Skip(pot * GroupCount).Take(GroupCount).OrderBy(_ => rng.NextFloat()).ToList();
                    var free = Enumerable.Range(0, GroupCount).ToList();
                    foreach (int team in teams)
                    {
                        List<int> options = free.Where(g => !groups[g].Any(o => Teams[o].Country == Teams[team].Country)).ToList();
                        if (options.Count == 0 && attempt >= 300)
                        {
                            options = free; // si no hay forma de separar a todos, se tolera (muchos clubes de un solo país)
                        }

                        if (options.Count == 0)
                        {
                            ok = false;
                            break;
                        }

                        int pick = options[rng.NextInt(0, options.Count)];
                        groups[pick].Add(team);
                        free.Remove(pick);
                    }
                }

                if (ok)
                {
                    return groups;
                }
            }

            throw new InvalidOperationException("No se pudo sortear la copa.");
        }

        // ------------------------------------------------------------------ guardado

        /// <summary>Texto compacto de la copa completa (sin saltos de línea) para guardar.</summary>
        public string Encode()
        {
            var inv = CultureInfo.InvariantCulture;
            string teams = string.Join(";", Teams.Select(t => string.Join("~", Clean(t.Name), Clean(t.Country), t.Strength.ToString("R", inv), t.ClubId.ToString(inv))));
            string groups = string.Join(";", Groups.Select(g => string.Join(",", g)));
            string matches = string.Join(";", Matches.Select(m => string.Join(",", (int)m.Stage, m.Leg, m.Tie, m.Home, m.Away, m.Date.Ticks.ToString(inv),
                m.Played ? 1 : 0, m.HomeGoals, m.AwayGoals, m.HomePenalties, m.AwayPenalties)));
            return string.Join("|", (int)Kind, Season, _start.Ticks.ToString(inv), Champion, teams, groups, matches);
        }

        private static string Clean(string text) => (text ?? string.Empty).Replace('|', ' ').Replace(';', ' ').Replace('~', ' ').Replace(',', ' ');

        /// <summary>Recompone una copa guardada con <see cref="Encode"/> (null si el texto no sirve).</summary>
        /// <param name="text">Texto guardado.</param>
        /// <param name="rules">Reglas y fechas.</param>
        public static ContinentalCup Decode(string text, ContinentalRules rules)
        {
            try
            {
                var inv = CultureInfo.InvariantCulture;
                string[] f = (text ?? string.Empty).Split('|');
                if (f.Length < 7)
                {
                    return null;
                }

                var cup = new ContinentalCup((ContinentalKind)int.Parse(f[0], inv), int.Parse(f[1], inv), new DateTime(long.Parse(f[2], inv)), rules)
                {
                    Champion = int.Parse(f[3], inv)
                };
                foreach (string team in f[4].Split(';'))
                {
                    string[] t = team.Split('~');
                    cup.Teams.Add(new ContinentalTeam { Name = t[0], Country = t[1], Strength = float.Parse(t[2], inv), ClubId = int.Parse(t[3], inv) });
                }

                foreach (string group in f[5].Split(';'))
                {
                    cup.Groups.Add(group.Split(',').Select(i => int.Parse(i, inv)).ToList());
                }

                foreach (string match in f[6].Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    string[] m = match.Split(',');
                    cup.Matches.Add(new ContinentalMatch
                    {
                        Id = cup.Matches.Count + 1, Stage = (ContinentalStage)int.Parse(m[0], inv), Leg = int.Parse(m[1], inv), Tie = int.Parse(m[2], inv),
                        Home = int.Parse(m[3], inv), Away = int.Parse(m[4], inv), Date = new DateTime(long.Parse(m[5], inv)), Played = m[6] == "1",
                        HomeGoals = int.Parse(m[7], inv), AwayGoals = int.Parse(m[8], inv), HomePenalties = int.Parse(m[9], inv), AwayPenalties = int.Parse(m[10], inv)
                    });
                }

                return cup.Teams.Count == TeamCount ? cup : null;
            }
            catch (Exception e) when (e is FormatException || e is IndexOutOfRangeException || e is OverflowException || e is ArgumentException)
            {
                return null;
            }
        }
    }
}

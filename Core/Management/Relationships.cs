using System;
using System.Collections.Generic;
using System.Linq;
using Football.Core.Domain;

namespace Football.Core.Management
{
    /// <summary>Parámetros de las relaciones entre jugadores y de la mentoría (viven en <c>career.json</c>).</summary>
    [Serializable]
    public sealed class RelationshipConfig
    {
        /// <summary>Afinidad por la misma nacionalidad.</summary>
        public float SameNationality = 0.35f;
        /// <summary>Afinidad por edades parecidas (hasta <see cref="CloseAgeYears"/> de diferencia).</summary>
        public float CloseAge = 0.2f;
        /// <summary>Diferencia de edad hasta la que se consideran parecidos.</summary>
        public int CloseAgeYears = 3;
        /// <summary>Afinidad por llevar mucha diferencia de edad (desde <see cref="FarAgeYears"/>).</summary>
        public float FarAge = -0.1f;
        /// <summary>Diferencia de edad desde la que se consideran de generaciones distintas.</summary>
        public int FarAgeYears = 10;
        /// <summary>Afinidad por haber llegado al club el mismo año.</summary>
        public float SameArrivalYear = 0.15f;
        /// <summary>Afinidad por jugar en la misma línea.</summary>
        public float SameLine = 0.1f;
        /// <summary>Variación personal fija (± este valor) para que no todo salga de reglas.</summary>
        public float Personal = 0.3f;
        /// <summary>Afinidad entre un líder y un profesional.</summary>
        public float LeaderWithProfessional = 0.2f;
        /// <summary>Choque entre dos temperamentales, o entre un temperamental y un ambicioso.</summary>
        public float Clash = -0.4f;
        /// <summary>Choque entre un ambicioso y un líder (quiere su lugar).</summary>
        public float AmbitiousVsLeader = -0.15f;
        /// <summary>Afinidad desde la que dos jugadores son amigos.</summary>
        public float FriendFrom = 0.45f;
        /// <summary>Afinidad hasta la que dos jugadores están peleados.</summary>
        public float FeudUpTo = -0.45f;
        /// <summary>Jugadores mínimos para que un grupo de amigos sea un «grupito».</summary>
        public int CliqueMin = 3;
        /// <summary>Fracción en que un grupito acerca la moral de sus miembros a la del grupo cada mes.</summary>
        public float CliquePull = 0.2f;
        /// <summary>Moral que pierden los dos peleados que juegan juntos de titulares (por mes).</summary>
        public float FeudMorale = 3f;

        /// <summary>Edad máxima de un protegido.</summary>
        public int MaxProtegeAge = 22;
        /// <summary>Edad mínima de un mentor.</summary>
        public int MinMentorAge = 27;
        /// <summary>Protegidos que puede tener un mentor a la vez.</summary>
        public int MaxPerMentor = 2;
        /// <summary>Multiplicador del progreso del protegido (con un mentor profesional o líder se suma <see cref="MentorTraitBonus"/>).</summary>
        public float MentorGrowth = 1.15f;
        /// <summary>Multiplicador extra si el mentor es profesional o líder.</summary>
        public float MentorTraitBonus = 0.1f;
        /// <summary>Semanas de mentoría tras las cuales puede contagiarse la personalidad.</summary>
        public int ShiftWeeks = 26;
        /// <summary>Probabilidad de que el protegido adopte el rasgo del mentor profesional o líder.</summary>
        public float GoodShiftChance = 0.6f;
        /// <summary>Probabilidad de que adopte el rasgo de un mentor temperamental.</summary>
        public float BadShiftChance = 0.4f;
    }

    /// <summary>Relaciones entre jugadores: quién se lleva bien con quién, grupitos y peleas. Todo se calcula de datos fijos del jugador (nada se guarda).</summary>
    public static class Relationships
    {
        private const int HashSteps = 2000;

        private static float Noise(int a, int b)
        {
            int lo = Math.Min(a, b), hi = Math.Max(a, b);
            uint h = unchecked((uint)lo * 2654435761u ^ (uint)hi * 40503u);
            h ^= h >> 13;
            h = unchecked(h * 3266489917u);
            return ((h >> 8) % HashSteps) / (float)HashSteps * 2f - 1f;
        }

        /// <summary>Afinidad entre dos jugadores (aprox. −1 a 1; simétrica).</summary>
        /// <param name="a">Un jugador.</param>
        /// <param name="b">El otro.</param>
        /// <param name="today">Fecha (para las edades).</param>
        /// <param name="c">Parámetros.</param>
        public static float Affinity(Player a, Player b, DateTime today, RelationshipConfig c)
        {
            float v = c.Personal * Noise(a.Id, b.Id);
            if (!string.IsNullOrEmpty(a.Nationality) && a.Nationality == b.Nationality)
            {
                v += c.SameNationality;
            }

            int gap = Math.Abs(a.AgeOn(today) - b.AgeOn(today));
            v += gap <= c.CloseAgeYears ? c.CloseAge : gap >= c.FarAgeYears ? c.FarAge : 0f;
            if (a.JoinedOn.Year == b.JoinedOn.Year)
            {
                v += c.SameArrivalYear;
            }

            if (PlayerRatings.LineOf(a.Position) == PlayerRatings.LineOf(b.Position))
            {
                v += c.SameLine;
            }

            PersonalityTrait x = a.Personality, y = b.Personality;
            bool Pair(PersonalityTrait p, PersonalityTrait q) => (x == p && y == q) || (x == q && y == p);
            if (Pair(PersonalityTrait.Leader, PersonalityTrait.Professional))
            {
                v += c.LeaderWithProfessional;
            }

            if ((x == PersonalityTrait.Temperamental && (y == PersonalityTrait.Temperamental || y == PersonalityTrait.Ambitious))
                || (y == PersonalityTrait.Temperamental && x == PersonalityTrait.Ambitious))
            {
                v += c.Clash;
            }

            if (Pair(PersonalityTrait.Ambitious, PersonalityTrait.Leader))
            {
                v += c.AmbitiousVsLeader;
            }

            return Math.Max(-1f, Math.Min(1f, v));
        }

        /// <summary>Son amigos.</summary>
        public static bool AreFriends(Player a, Player b, DateTime today, RelationshipConfig c) => Affinity(a, b, today, c) >= c.FriendFrom;

        /// <summary>Están peleados.</summary>
        public static bool AreFeuding(Player a, Player b, DateTime today, RelationshipConfig c) => Affinity(a, b, today, c) <= c.FeudUpTo;

        /// <summary>Grupitos del plantel: conjuntos de amigos encadenados (de a tres o más), del más grande al más chico.</summary>
        /// <param name="squad">Plantel.</param>
        /// <param name="today">Fecha.</param>
        /// <param name="c">Parámetros.</param>
        public static List<List<int>> Cliques(IReadOnlyList<Player> squad, DateTime today, RelationshipConfig c)
        {
            int n = squad.Count;
            var parent = Enumerable.Range(0, n).ToArray();
            int Find(int i) => parent[i] == i ? i : (parent[i] = Find(parent[i]));
            for (int i = 0; i < n; i++)
            {
                for (int j = i + 1; j < n; j++)
                {
                    if (AreFriends(squad[i], squad[j], today, c))
                    {
                        parent[Find(i)] = Find(j);
                    }
                }
            }

            return Enumerable.Range(0, n).GroupBy(Find).Select(g => g.Select(i => squad[i].Id).OrderBy(id => id).ToList()).Where(g => g.Count >= c.CliqueMin)
                .OrderByDescending(g => g.Count).ThenBy(g => g[0]).ToList();
        }
    }
}

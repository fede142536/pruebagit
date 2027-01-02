using System;
using System.Collections.Generic;
using System.Linq;
using Football.Core.Common;
using Football.Core.Competitions;
using Football.Core.Data;
using Football.Core.Domain;
using Football.Core.Management;

namespace Football.Core.Career
{
    public sealed partial class CareerSession
    {
        private const int CupGuestDivision = 3;
        private const int ArgentineCupFirstDivision = 30;
        private const int ArgentineCupFirstRound = 32;

        // AFA, Boletín Especial 6811, art. 7. Los clasificados sin liga simulada usan la nómina de la edición 2026.
        // Los dos primeros de la nómina del Nacional son los ascendidos, cabezas de serie junto con los 30 de Primera.
        private static readonly string[] NationalCupClubs =
        {
            "Gimnasia y Esgrima (Mendoza)", "Estudiantes (Río Cuarto)", "Agropecuario", "Atlanta",
            "Chaco For Ever", "Deportivo Madryn", "Deportivo Maipú", "Deportivo Morón", "Estudiantes (Buenos Aires)",
            "Gimnasia y Esgrima (Jujuy)", "Gimnasia y Tiro (Salta)", "San Martín (Tucumán)", "San Miguel", "Temperley", "Tristán Suárez"
        };

        private static readonly string[] AscensoCupClubs =
        {
            // Primera B (5)
            "Acassuso", "Argentino de Merlo", "Deportivo Armenio", "Ferrocarril Midland", "Real Pilar",
            // Primera C (4)
            "Claypole", "Deportivo Camioneros", "Ituzaingó", "Sportivo Barracas",
            // Federal A (10)
            "Argentino de Monte Maíz", "Atenas (Río Cuarto)", "Atlético Rafaela", "Ciudad de Bolívar", "Deportivo Rincón",
            "Gimnasia y Esgrima (Concepción del Uruguay)", "Olimpo", "San Martín (Formosa)", "Sarmiento (La Banda)", "Sportivo Belgrano"
        };


        // AFA, Boletín Especial 6812. Nómina de la edición siguiente para categorías que el juego no simula.
        private static readonly string[] NationalCupClubs2027 =
        {
            "Godoy Cruz Antonio Tomba", "Deportivo Madryn", "Almirante Brown", "Atlanta", "Ciudad de Bolívar", "Colegiales",
            "Colón", "Deportivo Maipú", "Deportivo Morón", "Ferrocarril Midland", "Ferro Carril Oeste",
            "Gimnasia y Esgrima (Jujuy)", "Gimnasia y Tiro (Salta)", "Temperley", "Tristán Suárez"
        };

        private static readonly string[] AscensoCupClubs2027 =
        {
            // Primera B (5)
            "Arsenal", "Deportivo Camioneros", "Excursionistas", "Sportivo Italiano", "Talleres (Remedios de Escalada)",
            // Primera C (4)
            "Berazategui", "Cañuelas", "Luján", "Sacachispas",
            // Federal A (10)
            "Alvarado", "Atenas (Río Cuarto)", "Cipolletti", "Defensores de Belgrano (Villa Ramallo)", "Douglas Haig",
            "Gimnasia y Esgrima (Concepción del Uruguay)", "Kimberley", "Olimpo", "San Martín (Formosa)", "Sol de América (Formosa)"
        };

        /// <summary>Los partidos de Copa Argentina se definen por penales si empatan a los 90 minutos.</summary>
        public bool CopaArgentinaMatch(Fixture f) => f != null && !IsContinental(f) && !IsPreSeason(f)
            && KindOf(f) == TournamentKind.Cup && CareerCountry == TeamDefinition.ArgentineLeague;

        /// <summary>Partido oficial argentino con sede designada, incluido el Trofeo de Campeones.</summary>
        public bool DomesticNeutralVenue(Fixture f)
        {
            if (f == null || IsContinental(f) || IsPreSeason(f) || CareerCountry != TeamDefinition.ArgentineLeague) return false;
            TournamentKind kind = KindOf(f);
            return kind == TournamentKind.Cup || IsChampionsCup(kind) || IsFirstPromotionFinal(f)
                || ((kind == TournamentKind.AperturaPlayoff || kind == TournamentKind.ClausuraPlayoff) && IsCupFinal(f));
        }

        /// <summary>Sede asignada en el calendario. Ninguno de los clubes que juegan es dueño de la cancha.</summary>
        public StadiumState DomesticCupStadium(Fixture f)
        {
            if (!DomesticNeutralVenue(f)) return null;
            StadiumState[] venues =
            {
                new StadiumState { Name = "Madre de Ciudades", Capacity = 30000 },
                new StadiumState { Name = "Estadio Único Diego Armando Maradona", Capacity = 53000 },
                new StadiumState { Name = "Único La Pedrera", Capacity = 28000 },
                new StadiumState { Name = "Padre Ernesto Martearena", Capacity = 20000 },
                new StadiumState { Name = "Estadio Único de San Nicolás", Capacity = 23000 }
            };
            return venues[f.Id % venues.Length];
        }

        private bool StartArgentineCupBracket(List<int> first, DateTime date, ref int nextId)
        {
            if (CareerCountry != TeamDefinition.ArgentineLeague) return false;

            if (first.Count == VintageFirstDivision)
            {
                List<int> second = Data.Clubs.Where(c => c.Division == 2)
                    .OrderByDescending(c => Data.Finances[c.Id].Reputation).Select(c => c.Id).ToList();
                if (second.Count < 25) return false;
                // Vintage tiene 20 clubes de Primera: completa el bombo de 30 con los mejores del Nacional.
                first.AddRange(second.Take(ArgentineCupFirstDivision - VintageFirstDivision));
            }

            if (first.Count != ArgentineCupFirstDivision) return false;

            int lastRegistered = Data.Clubs.Max(c => c.Id);
            bool recent = Data.Season >= 2027;
            string[] nationalPool = recent ? NationalCupClubs2027 : NationalCupClubs;
            string[] ascensoPool = recent ? AscensoCupClubs2027 : AscensoCupClubs;
            if (Data.Season == 2027 && !HasDivisions)
            {
                // El archivo de la liga conserva los clubes de Primera de 2025. El cuadro oficial
                // de 2027 toma la Primera de 2026, con Gimnasia de Mendoza y Estudiantes de Río Cuarto.
                int godoy = first.FindIndex(id => Data.Club(id).Name == "Godoy Cruz Antonio Tomba");
                int sanMartin = first.FindIndex(id => Data.Club(id).Name == "San Martín (San Juan)");
                if (godoy >= 0 && sanMartin >= 0
                    && !first.Any(id => Data.Club(id).Name == "Gimnasia y Esgrima (Mendoza)" || Data.Club(id).Name == "Estudiantes (Río Cuarto)"))
                {
                    first[godoy] = CupClub("Gimnasia y Esgrima (Mendoza)", 64);
                    first[sanMartin] = CupClub("Estudiantes (Río Cuarto)", 64);
                }
            }

            var taken = new HashSet<int>(first);
            var national = new List<int>();
            int previous = Data.Season - 1;
            List<Standing> nationalTable = AnnualTable(previous, 2).Where(s => s.Played > 0).ToList();
            if (nationalTable.Count > 0)
            {
                foreach (List<int> zone in SecondDivisionZones(previous))
                {
                    national.AddRange(zone.Take(7).Where(taken.Add));
                }

                national.AddRange(nationalTable.Select(s => s.ClubId).Where(x => !taken.Contains(x)).Take(nationalPool.Length - national.Count));
                taken.UnionWith(national);
            }

            foreach (string name in nationalPool)
            {
                if (national.Count == nationalPool.Length) break;
                if (Data.Clubs.Any(c => c.Name == name && taken.Contains(c.Id))) continue;
                int club = CupClub(name, 59);
                national.Add(club);
                taken.Add(club);
            }

            // Cuando un clasificado del Nacional ya está en Primera, se completa su plaza con otro del Nacional.
            foreach (string name in NationalCupClubs2027.Concat(NationalCupClubs).Concat(new[] { "San Telmo", "Quilmes", "Chacarita Juniors" }))
            {
                if (national.Count == nationalPool.Length) break;
                if (Data.Clubs.Any(c => c.Name == name && taken.Contains(c.Id))) continue;
                int club = CupClub(name, 58);
                national.Add(club);
                taken.Add(club);
            }

            var qualifiers = national.Skip(2).ToList();
            qualifiers.AddRange(ascensoPool.Select(name => CupClub(name, 51)).Where(taken.Add));
            foreach (string name in new[] { "Flandria", "Excursionistas", "Villa San Carlos", "General Lamadrid", "Sol de Mayo" })
            {
                if (qualifiers.Count == ArgentineCupFirstRound) break;
                int id = CupClub(name, 51);
                if (taken.Add(id)) qualifiers.Add(id);
            }
            first.AddRange(national.Take(2));
            int[] newcomers = Data.Clubs.Where(c => c.Id > lastRegistered).Select(c => c.Id).ToArray();
            if (newcomers.Length > 0) AssignIdentities(newcomers, null);
            IRandom rng = new SeededRandom(Mix(Data.Season)).Fork("sorteo-copa-argentina");
            ShuffleCupPot(first, rng);
            ShuffleCupPot(qualifiers, rng);
            AddCupRound(first.Zip(qualifiers, (a, b) => new[] { a, b }).SelectMany(pair => pair).ToList(), 1, date, ref nextId, fixedBracket: true);
            return true;
        }

        private static void ShuffleCupPot(List<int> pot, IRandom rng)
        {
            for (int i = pot.Count - 1; i > 0; i--)
            {
                int j = rng.NextInt(0, i + 1);
                (pot[i], pot[j]) = (pot[j], pot[i]);
            }
        }

        private int CupClub(string name, float rating)
        {
            Club known = Data.Clubs.Find(c => c.Name == name);
            if (known != null) return known.Id;

            int id = Data.Clubs.Max(c => c.Id) + 1;
            IRandom rng = new SeededRandom(Mix(id)).Fork("plantel-copa");
            string[] positions =
            {
                "POR", "LD", "DFC", "DFC", "LI", "MD", "MC", "MC", "MI", "DC", "DC",
                "POR", "LI", "DFC", "LD", "MI", "MCD", "MC", "MD", "DC"
            };
            var def = new TeamDefinition
            {
                Name = name, ShortName = name.Length >= 3 ? name.Substring(0, 3).ToUpperInvariant() : name.ToUpperInvariant(),
                Home = new KitDefinition { Shirt = "#253F78", Secondary = "#FFFFFF" },
                Players = positions.Select((position, i) => new PlayerDefinition
                {
                    Name = name + " " + (i + 1), Number = i + 1, Position = position, Rating = (int)rating - i / 5
                }).ToArray()
            };
            int playerId = _youth.NextId;
            for (int i = 0; i < def.Players.Length; i++) _youth.NewId();
            int staffId = Math.Max(_history.NextStaffId, Data.Staff.Select(s => s.Id).DefaultIfEmpty(0).Max() + 1);
            CreateCareerClub(Data, _cfg, def, id, CupGuestDivision, null, Data.Today, rng, _market, ref playerId, ref staffId);
            _history.NextStaffId = staffId;
            FixShirtNumbers(Data, id);
            _finance.Register(Data.Finances[id], Data.Facilities[id]);
            return id;
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Football.Core.Common;
using Football.Core.Domain;
using Football.Core.MatchCore;

namespace Football.Tools.PlayerProfiles
{
    /// <summary>
    /// Genera el perfil fijo (atributos, potencial y, para los investigados, media) de cada jugador de Data/teams/argentina.json (D-180).
    /// Uso: PlayerProfiles &lt;argentina.json&gt; &lt;player_research.json&gt; &lt;salida.json&gt;. La salida es una lista en el mismo orden que el archivo
    /// (primero los jugadores de cada equipo, luego los agentes libres) y un script de Python la fusiona sin tocar el formato.
    /// </summary>
    public static class Program
    {
        private sealed class Research
        {
            public int Rating;
            public int Potential;
            public string[] Traits = Array.Empty<string>();
        }

        private static readonly AttributeId[] Keeper = { AttributeId.Reflexes, AttributeId.Handling, AttributeId.GoalkeeperPositioning, AttributeId.Distribution };

        public static int Main(string[] args)
        {
            var options = new JsonSerializerOptions { IncludeFields = true, PropertyNameCaseInsensitive = true };
            using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(args[0]));
            Dictionary<string, Research> research = JsonSerializer.Deserialize<Dictionary<string, Research>>(File.ReadAllText(args[1]), options);
            var output = new List<object>();
            var used = new HashSet<string>();
            foreach (JsonElement team in doc.RootElement.GetProperty("Teams").EnumerateArray())
            {
                foreach (JsonElement p in team.GetProperty("Players").EnumerateArray())
                {
                    output.Add(Build(p, research, used));
                }
            }

            foreach (JsonElement p in doc.RootElement.GetProperty("FreeAgents").EnumerateArray())
            {
                output.Add(Build(p, research, used));
            }

            foreach (string name in research.Keys.Where(k => !used.Contains(k)))
            {
                Console.Error.WriteLine("Investigado pero no está en el archivo: " + name);
            }

            File.WriteAllText(args[2], JsonSerializer.Serialize(output, new JsonSerializerOptions { IncludeFields = true, WriteIndented = false }));
            Console.WriteLine("Perfiles: " + output.Count);
            return 0;
        }

        private static object Build(JsonElement p, Dictionary<string, Research> research, HashSet<string> used)
        {
            string name = p.GetProperty("Name").GetString();
            Position role = TeamBuilder.ParsePosition(p.GetProperty("Position").GetString());
            int rating = p.GetProperty("Rating").GetInt32();
            int age = p.TryGetProperty("Age", out JsonElement a) ? a.GetInt32() : 0;
            if (age <= 0)
            {
                age = 30;
            }

            string[] traits = null;
            int potential = 0;
            if (research.TryGetValue(name, out Research r))
            {
                used.Add(name);
                if (r.Rating > 0)
                {
                    rating = r.Rating;
                }

                potential = r.Potential;
                traits = r.Traits;
            }

            IRandom rng = PlayerCards.RandomFor(name).Fork("perfil");
            if (traits == null || traits.Length == 0)
            {
                traits = AutoTraits(role, rng);
            }

            var attrs = new AttributeSet();
            RosterFactory.FillAttributes(rng, rating, role, attrs);
            Apply(attrs, role, traits, age);
            Fit(attrs, role, rating);
            if (potential <= 0)
            {
                potential = DefaultPotential(rating, age, rng);
            }

            potential = Math.Max(potential, rating);
            return new { Name = name, Rating = rating, Potential = potential, Attrs = PlayerProfile.Format(attrs) };
        }

        private static string[] AutoTraits(Position role, IRandom rng)
        {
            string[] pool;
            switch (role)
            {
                case Position.Goalkeeper: pool = new[] { "shotstopper", "sweeper", "commander" }; break;
                case Position.CenterBack: pool = new[] { "aerial", "power", "wall", "wall", "playmaker" }; break;
                case Position.LeftBack:
                case Position.RightBack: pool = new[] { "speed", "crosser", "engine", "wall", "dribbler" }; break;
                case Position.DefensiveMidfielder: pool = new[] { "engine", "wall", "power", "playmaker" }; break;
                case Position.CentralMidfielder: pool = new[] { "playmaker", "engine", "power", "dribbler", "finisher" }; break;
                case Position.AttackingMidfielder: pool = new[] { "playmaker", "dribbler", "finisher", "setpiece" }; break;
                case Position.LeftMidfielder:
                case Position.RightMidfielder: pool = new[] { "crosser", "engine", "dribbler", "speed", "playmaker" }; break;
                case Position.LeftWinger:
                case Position.RightWinger: pool = new[] { "speed", "dribbler", "crosser", "finisher" }; break;
                default: pool = new[] { "finisher", "aerial", "power", "speed", "dribbler", "playmaker" }; break;
            }

            int first = rng.NextInt(0, pool.Length);
            int second = rng.NextInt(0, pool.Length);
            return first == second || pool[first] == pool[second] ? new[] { pool[first] } : new[] { pool[first], pool[second] };
        }

        private static void Apply(AttributeSet a, Position role, string[] traits, int age)
        {
            foreach (string t in traits)
            {
                switch (t)
                {
                    case "speed": Add(a, 8, AttributeId.Pace, AttributeId.Acceleration); Add(a, 3, AttributeId.Agility); break;
                    case "dribbler": Add(a, 7, AttributeId.Dribbling); Add(a, 5, AttributeId.Agility); Add(a, 4, AttributeId.FirstTouch); break;
                    case "playmaker": Add(a, 7, AttributeId.Passing); Add(a, 8, AttributeId.Vision); Add(a, 4, AttributeId.Decisions); Add(a, 3, AttributeId.FirstTouch); break;
                    case "finisher": Add(a, 7, AttributeId.Finishing); Add(a, 5, AttributeId.Shooting, AttributeId.Composure); Add(a, 3, AttributeId.Positioning); break;
                    case "aerial": Add(a, 8, AttributeId.Heading, AttributeId.Jumping); Add(a, 4, AttributeId.Strength); break;
                    case "power": Add(a, 8, AttributeId.Strength); Add(a, 4, AttributeId.Aggression); Add(a, 2, AttributeId.Tackling, AttributeId.Stamina); break;
                    case "engine": Add(a, 8, AttributeId.Stamina, AttributeId.WorkRate); break;
                    case "wall": Add(a, 4, AttributeId.Tackling); Add(a, 5, AttributeId.Positioning); Add(a, 3, AttributeId.Decisions); break;
                    case "crosser": Add(a, 8, AttributeId.Crossing); Add(a, 3, AttributeId.Passing); break;
                    case "setpiece": Add(a, 4, AttributeId.Shooting); Add(a, 3, AttributeId.Passing, AttributeId.Crossing); break;
                    case "shotstopper": Add(a, 6, AttributeId.Reflexes); Add(a, 2, AttributeId.Jumping); break;
                    case "sweeper": Add(a, 8, AttributeId.Distribution); Add(a, 3, AttributeId.Pace, AttributeId.FirstTouch); break;
                    case "commander": Add(a, 5, AttributeId.GoalkeeperPositioning); Add(a, 4, AttributeId.Handling); break;
                }
            }

            if (age <= 22)
            {
                Add(a, 3, AttributeId.Pace, AttributeId.Acceleration);
                Add(a, -3, AttributeId.Strength, AttributeId.Composure, AttributeId.Decisions);
            }
            else if (age >= 32)
            {
                Add(a, -8, AttributeId.Pace, AttributeId.Acceleration);
                Add(a, -5, AttributeId.Stamina);
                Add(a, -4, AttributeId.Agility);
                Add(a, 3, AttributeId.Composure, AttributeId.Decisions);
                Add(a, 2, AttributeId.Vision);
            }
        }

        private static void Add(AttributeSet a, int delta, params AttributeId[] ids)
        {
            foreach (AttributeId id in ids)
            {
                if (Array.IndexOf(Keeper, id) >= 0 && a[id] <= 10)
                {
                    continue; // portero irrelevante en jugadores de campo
                }

                a[id] = (int)MathUtil.Clamp(a[id] + delta, AttributeScale.Min, AttributeScale.Max);
            }
        }

        /// <summary>Desplaza todos los atributos relevantes hasta que la media mostrada coincida con la del archivo.</summary>
        private static void Fit(AttributeSet a, Position role, int rating)
        {
            for (int pass = 0; pass < 8; pass++)
            {
                int delta = (int)MathF.Round(rating - RosterFactory.DisplayRating(a, role));
                if (delta == 0)
                {
                    return;
                }

                foreach (AttributeId id in AttributeSet.All)
                {
                    if (role != Position.Goalkeeper && Array.IndexOf(Keeper, id) >= 0)
                    {
                        continue;
                    }

                    a[id] = (int)MathUtil.Clamp(a[id] + delta, AttributeScale.Min, AttributeScale.Max);
                }
            }
        }

        private static int DefaultPotential(int rating, int age, IRandom rng)
        {
            int growth;
            if (age <= 19) { growth = 9 + rng.NextInt(0, 6); }
            else if (age <= 21) { growth = 6 + rng.NextInt(0, 6); }
            else if (age <= 23) { growth = 4 + rng.NextInt(0, 4); }
            else if (age <= 26) { growth = 2 + rng.NextInt(0, 3); }
            else if (age <= 29) { growth = rng.NextInt(0, 2); }
            else { growth = 0; }

            // los juveniles de mejor media tienen menos margen que los de media baja
            if (rating >= 70) { growth = (int)Math.Round(growth * 0.7); }
            return Math.Min(rating + growth, 90);
        }
    }
}

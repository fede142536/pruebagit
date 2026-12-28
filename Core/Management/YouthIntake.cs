using System;
using System.Collections.Generic;
using Football.Core.Common;
using Football.Core.Domain;
using Football.Core.MatchCore;

namespace Football.Core.Management
{
    /// <summary>
    /// Juveniles de la cantera (regens): cada año llegan unos pocos chicos de 16 o 17 años, con potencial según el nivel
    /// de la cantera y la capacidad del entrenador de juveniles. Nombres ficticios (sin jugadores reales).
    /// Los potenciales se piensan como la media que se ve; el jugador los guarda en la escala del crecimiento (<see cref="RosterFactory.GrowthShift"/>).
    /// </summary>
    public sealed class YouthIntake
    {
        private static readonly string[] FirstNames =
        {
            "Tomás", "Bautista", "Thiago", "Valentín", "Benjamín", "Joaquín", "Lautaro", "Santino", "Mateo", "Facundo", "Agustín",
            "Franco", "Lucas", "Ignacio", "Nahuel", "Bruno", "Gonzalo", "Ramiro", "Ezequiel", "Julián"
        };

        private static readonly string[] LastNames =
        {
            "Arrieta", "Benítez", "Corvalán", "Durán", "Echeverría", "Funes", "Galeano", "Herrera", "Ibarra", "Juárez", "Ledesma",
            "Maidana", "Nieva", "Ocampo", "Paredes", "Quiroga", "Rivas", "Sosa", "Toledo", "Vera", "Zárate", "Montiel", "Pereyra"
        };

        private static readonly Position[] Positions =
        {
            Position.Goalkeeper, Position.CenterBack, Position.LeftBack, Position.RightBack, Position.DefensiveMidfielder,
            Position.CentralMidfielder, Position.AttackingMidfielder, Position.LeftWinger, Position.RightWinger, Position.Striker
        };

        private readonly ManagementConfig _config;
        private readonly EventBus _bus;
        private int _nextId;

        /// <summary>Próximo identificador que usará (se guarda con la partida: los ids ya usados por juveniles borrados no se reutilizan).</summary>
        public int NextId => _nextId;

        /// <summary>Crea el generador.</summary>
        /// <param name="config">Parámetros.</param>
        /// <param name="bus">Bus de eventos.</param>
        /// <param name="firstPlayerId">Primer identificador libre para los juveniles.</param>
        public YouthIntake(ManagementConfig config, EventBus bus, int firstPlayerId)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _bus = bus ?? throw new ArgumentNullException(nameof(bus));
            _nextId = firstPlayerId;
        }

        /// <summary>Reserva y devuelve un identificador de jugador libre (para los candidatos de reclutamiento).</summary>
        public int NewId() => _nextId++;

        /// <summary>
        /// Crea un candidato de reclutamiento (sin club): nombre y puesto al azar, atributos actuales proporcionales al potencial
        /// (algo menos cuanto más chico, para que a los 15 años se note) y un año de nacimiento entre las edades dadas.
        /// </summary>
        /// <param name="potential">Potencial real, en la escala de la media que se ve (35–95).</param>
        /// <param name="age">Edad en años cumplidos (15–17).</param>
        /// <param name="today">Fecha.</param>
        /// <param name="rng">Azar.</param>
        /// <param name="position">Puesto (null = al azar).</param>
        public Player CreateProspect(int potential, int age, DateTime today, IRandom rng, Position? position = null)
        {
            var player = new Player
            {
                Id = _nextId++, ClubId = null, FirstName = FirstNames[rng.NextInt(0, FirstNames.Length)],
                LastName = LastNames[rng.NextInt(0, LastNames.Length)], BirthDate = today.AddYears(-age).AddDays(-rng.NextInt(0, 365)),
                Position = position ?? Positions[rng.NextInt(0, Positions.Length)], JoinedOn = today,
                Personality = (PersonalityTrait)rng.NextInt(0, Enum.GetValues(typeof(PersonalityTrait)).Length)
            };
            float ageFactor = 1f - 0.04f * (17 - Math.Max(15, Math.Min(17, age)));
            FillLevel(player, potential, potential * _config.YouthCurrentShare * ageFactor, rng);
            return player;
        }

        // Atributos parejos alrededor del nivel de hoy y el techo, los dos dados como la media que se ve y guardados en la escala del crecimiento.
        private static void FillLevel(Player player, int potential, float current, IRandom rng)
        {
            float shift = RosterFactory.GrowthShift(player.Position);
            foreach (AttributeId id in AttributeSet.All)
            {
                player.Attributes[id] = (int)Math.Round(Math.Max(AttributeScale.Min, Math.Min(AttributeScale.Max, rng.NextGaussian(current + shift, 5f))));
            }

            player.Potential = (int)Math.Min(AttributeScale.Max, Math.Round(potential + shift));
        }

        /// <summary>Genera la camada anual de un club.</summary>
        /// <param name="clubId">Club.</param>
        /// <param name="academyLevel">Nivel de la cantera (1–5).</param>
        /// <param name="youthCoachAbility">Capacidad del entrenador de juveniles (1–20).</param>
        /// <param name="today">Fecha.</param>
        /// <param name="rng">Azar.</param>
        /// <param name="potentialBonus">Potencial medio extra (complejo de inferiores).</param>
        public List<Player> Generate(int clubId, int academyLevel, int youthCoachAbility, DateTime today, IRandom rng, float potentialBonus = 0f)
        {
            ManagementConfig c = _config;
            int count = rng.NextInt(c.YouthIntakeSize[0], c.YouthIntakeSize[1] + 1);
            float mean = c.YouthPotentialBase + c.YouthPotentialPerLevel * (academyLevel - 1) + c.YouthPotentialPerCoach * (youthCoachAbility - 10) + potentialBonus;
            var intake = new List<Player>();
            int best = 0;
            for (int i = 0; i < count; i++)
            {
                int potential = (int)Math.Round(Math.Max(35f, Math.Min(95f, rng.NextGaussian(mean, 8f))));
                Position position = Positions[rng.NextInt(0, Positions.Length)];
                var player = new Player
                {
                    Id = _nextId++, ClubId = clubId, FirstName = FirstNames[rng.NextInt(0, FirstNames.Length)],
                    LastName = LastNames[rng.NextInt(0, LastNames.Length)], BirthDate = today.AddYears(-rng.NextInt(16, 18)).AddDays(-rng.NextInt(0, 365)),
                    Position = position, JoinedOn = today,
                    Personality = (PersonalityTrait)rng.NextInt(0, Enum.GetValues(typeof(PersonalityTrait)).Length)
                };
                FillLevel(player, potential, potential * c.YouthCurrentShare, rng);
                best = Math.Max(best, potential);
                intake.Add(player);
            }

            _bus.Publish(new YouthIntakeArrived { ClubId = clubId, Count = count, BestPotential = best });
            return intake;
        }
    }
}

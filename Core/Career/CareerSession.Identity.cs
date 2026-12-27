using System;
using System.Collections.Generic;
using System.Linq;
using Football.Core.Common;
using Football.Core.Domain;
using Football.Core.Management;
using Football.Core.MatchCore;

namespace Football.Core.Career
{
    /// <summary>A qué juega un club de la computadora.</summary>
    public sealed class ClubIdentity
    {
        /// <summary>Estilo (nombre de <see cref="MatchConfig.Styles"/>).</summary>
        public string Style = CareerSession.BalancedStyle;
        /// <summary>Trabaja la pelota parada: va fuerte por arriba y carga el área en córners y tiros libres.</summary>
        public bool SetPieces;
        /// <summary>Con qué dibujo juega (nombre de <see cref="Formations"/>).</summary>
        public string Formation = Formations.F442.Name;
    }

    // Identidad de los clubes de la computadora: la de su archivo o, si juega «equilibrado», la que mejor le queda a su plantel. Dura hasta que cambia el DT.
    public sealed partial class CareerSession
    {
        private const string IdentityKey = "identity", PossessionStyle = "Possession", CounterStyle = "Counter Attack", PressStyle = "High Press", DefensiveStyle = "Defensive";
        internal const string BalancedStyle = "Balanced";
        private const string Yes = "1", No = "0";

        private static readonly string[] TraitStyles = { PossessionStyle, CounterStyle, PressStyle, DefensiveStyle };

        // Atributos que piden cada estilo (en el orden de TraitStyles) y, al final, la pelota parada.
        private static readonly AttributeId[][] StyleTraits =
        {
            new[] { AttributeId.Passing, AttributeId.FirstTouch, AttributeId.Vision },
            new[] { AttributeId.Pace, AttributeId.Acceleration, AttributeId.Finishing },
            new[] { AttributeId.Stamina, AttributeId.WorkRate, AttributeId.Aggression },
            new[] { AttributeId.Tackling, AttributeId.Positioning, AttributeId.Strength },
            new[] { AttributeId.Heading, AttributeId.Jumping, AttributeId.Crossing }
        };

        private Dictionary<int, ClubIdentity> _identities;

        /// <summary>A qué juega un club dirigido por la computadora.</summary>
        /// <param name="clubId">Club.</param>
        public ClubIdentity IdentityOf(int clubId)
        {
            EnsureIdentities();
            return _identities.TryGetValue(clubId, out ClubIdentity identity) ? identity : new ClubIdentity();
        }

        // Los clubes sin identidad guardada (partidas anteriores a esta versión) la reciben la primera vez que hace falta.
        private void EnsureIdentities()
        {
            var plain = new List<int>(); // sin dibujo propio: partidas de cuando todos jugaban 4-4-2
            if (_identities == null)
            {
                _identities = new Dictionary<int, ClubIdentity>();
                foreach (string[] f in Records(IdentityKey, 4, 3))
                {
                    if (int.TryParse(f[0], out int id) && _cfg.Match.Styles.Any(s => s.Name == f[1]))
                    {
                        _identities[id] = new ClubIdentity { Style = f[1], SetPieces = f[2] == Yes };
                        if (f.Length > 3 && Formations.All.Any(x => x.Name == f[3]))
                        {
                            _identities[id].Formation = f[3];
                        }
                        else
                        {
                            plain.Add(id);
                        }
                    }
                }
            }

            List<int> missing = Data.Clubs.Select(c => c.Id).Where(id => !_identities.ContainsKey(id)).ToList();
            if (missing.Count > 0)
            {
                AssignIdentities(missing, null);
            }

            if (plain.Count > 0)
            {
                foreach (int id in plain)
                {
                    _identities[id].Formation = FormationFor(id, _identities[id].Style);
                }

                SaveIdentities();
            }
        }

        /// <summary>
        /// El dibujo que mejor le queda a un club: cómo rinden sus jugadores en cada puesto, más un gusto por los dibujos de su estilo y una costumbre
        /// propia del club (siempre la misma), para que no todos los de planteles parecidos jueguen igual (D-295).
        /// </summary>
        private string FormationFor(int clubId, string style)
        {
            IdentityConfig ic = _cfg.Career.Identity;
            Formation best = _aiFormation;
            float bestFit = float.MinValue;
            var rng = new SeededRandom(Mix(clubId * 7919L + 295));
            foreach (Formation f in Formations.All)
            {
                float fit = ic.FormationHabit * rng.NextFloat() + (ic.Likes(style, f.Name) ? ic.StyleFormationBonus : 0f);
                fit += FormationRating(clubId, f, NoConditions);
                if (fit > bestFit)
                {
                    bestFit = fit;
                    best = f;
                }
            }

            return best.Name;
        }

        /// <summary>Media que tendría hoy el mejor once del club de la persona con un dibujo (0 si no le alcanzan los jugadores).</summary>
        /// <param name="formation">Nombre del dibujo.</param>
        public float FormationRating(string formation) => FormationRating(Data.UserClubId, TeamBuilder.ParseFormation(formation), Data.Conditions);

        private float FormationRating(int clubId, Formation f, IReadOnlyDictionary<int, PlayerCondition> conditions)
        {
            List<Player> squad = Squad(clubId);
            if (squad.Count(p => !conditions.TryGetValue(p.Id, out PlayerCondition c) || c.Available) < f.Slots.Length)
            {
                return 0f;
            }

            List<Player> eleven = MatchPreparation.Resolve(string.Empty, squad, conditions, f, null).Starters;
            return f.Slots.Select((s, i) => RosterFactory.DisplayRating(eleven[i].Attributes, s.Role)).Average();
        }

        private static readonly Dictionary<int, PlayerCondition> NoConditions = new Dictionary<int, PlayerCondition>();

        private void SaveIdentities() => Data.Ops.Blobs[IdentityKey] = string.Join(";", _identities.OrderBy(k => k.Key)
            .Select(k => k.Key.ToString(Inv) + "|" + k.Value.Style + "|" + (k.Value.SetPieces ? Yes : No) + "|" + k.Value.Formation));

        /// <summary>Asigna la identidad de cada club: la de su archivo (<paramref name="fileStyles"/>, <paramref name="fileFormations"/>) o, si no tiene una propia, la de su plantel.</summary>
        private void AssignIdentities(IReadOnlyCollection<int> clubIds, IReadOnlyDictionary<int, string> fileStyles, IReadOnlyDictionary<int, string> fileFormations = null)
        {
            _identities = _identities ?? new Dictionary<int, ClubIdentity>();
            Dictionary<int, float[]> traits = Data.Clubs.ToDictionary(c => c.Id, c => SquadTraits(c.Id));
            int count = StyleTraits.Length;
            var mean = new float[count];
            var spread = new float[count];
            for (int i = 0; i < count; i++)
            {
                mean[i] = traits.Values.Average(t => t[i]);
                spread[i] = Math.Max(MinTraitSpread, (float)Math.Sqrt(traits.Values.Average(t => (t[i] - mean[i]) * (t[i] - mean[i]))));
            }

            IdentityConfig ic = _cfg.Career.Identity;
            foreach (int id in clubIds)
            {
                float[] own = traits[id];
                float Edge(int i) => (own[i] - mean[i]) / spread[i];
                var identity = new ClubIdentity { SetPieces = Edge(count - 1) >= ic.SetPieceEdge };
                if (fileStyles != null && fileStyles.TryGetValue(id, out string style) && style != BalancedStyle && _cfg.Match.Styles.Any(s => s.Name == style))
                {
                    identity.Style = style;
                }
                else
                {
                    int best = Enumerable.Range(0, TraitStyles.Length).OrderByDescending(Edge).First();
                    if (Edge(best) >= ic.StyleEdge)
                    {
                        identity.Style = TraitStyles[best];
                    }
                }

                // El 4-4-2 del archivo es el de relleno: solo se respeta un dibujo elegido a propósito.
                identity.Formation = fileFormations != null && fileFormations.TryGetValue(id, out string drawn) && drawn != _aiFormation.Name && Formations.All.Any(f => f.Name == drawn)
                    ? drawn : FormationFor(id, identity.Style);
                _identities[id] = identity;
            }

            SaveIdentities();
        }

        internal void TestForgetIdentities() => _identities = null;

        private const float MinTraitSpread = 0.01f;

        // Cuánto sobresalen los titulares en cada rasgo respecto de su propio nivel: así un club grande no es «bueno en todo».
        private float[] SquadTraits(int clubId)
        {
            List<Player> best = Squad(clubId).Where(p => p.Position != Position.Goalkeeper).OrderByDescending(p => PlayerRatings.Overall(p.Attributes, p.Position)).ThenBy(p => p.Id)
                .Take(_cfg.Career.Identity.SquadPlayers).ToList();
            var result = new float[StyleTraits.Length];
            if (best.Count == 0)
            {
                return result;
            }

            float level = best.Average(p => StyleTraits.Average(t => (float)t.Average(a => p.Attributes[a])));
            for (int i = 0; i < result.Length; i++)
            {
                result[i] = best.Average(p => (float)StyleTraits[i].Average(a => p.Attributes[a])) - level;
            }

            return result;
        }

        private TeamStyle StyleOf(ClubIdentity identity) => TeamBuilder.ParseStyle(identity.Style, _cfg.Match).Clone();

        private static void ApplySetPieces(MatchTeamSetup setup, bool specialist)
        {
            setup.SetPieceSpecialist = specialist;
            if (specialist)
            {
                setup.FreeKicks = FreeKickRoutine.Cross;
            }
        }

        /// <summary>Identidad de un equipo extranjero de relleno: siempre la misma para el mismo nombre.</summary>
        private ClubIdentity ForeignIdentity(string name)
        {
            ulong hash = 17;
            foreach (char c in name)
            {
                hash = unchecked(hash * 31 + c);
            }

            var rng = new SeededRandom(hash);
            return new ClubIdentity
            {
                Style = _cfg.Match.Styles[rng.NextInt(0, _cfg.Match.Styles.Length)].Name,
                SetPieces = rng.NextFloat() < _cfg.Career.Identity.ForeignSetPieceChance,
                Formation = Formations.All[rng.NextInt(0, Formations.All.Length)].Name
            };
        }
    }
}

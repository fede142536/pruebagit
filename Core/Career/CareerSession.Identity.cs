using System;
using System.Collections.Generic;
using System.Linq;
using Football.Core.Common;
using Football.Core.Domain;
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
            if (_identities == null)
            {
                _identities = new Dictionary<int, ClubIdentity>();
                foreach (string[] f in Records(IdentityKey, 3))
                {
                    if (int.TryParse(f[0], out int id) && _cfg.Match.Styles.Any(s => s.Name == f[1]))
                    {
                        _identities[id] = new ClubIdentity { Style = f[1], SetPieces = f[2] == Yes };
                    }
                }
            }

            List<int> missing = Data.Clubs.Select(c => c.Id).Where(id => !_identities.ContainsKey(id)).ToList();
            if (missing.Count > 0)
            {
                AssignIdentities(missing, null);
            }
        }

        /// <summary>Asigna la identidad de cada club: la de su archivo (<paramref name="fileStyles"/>) o, si no tiene una propia, la de su plantel.</summary>
        private void AssignIdentities(IReadOnlyCollection<int> clubIds, IReadOnlyDictionary<int, string> fileStyles)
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

                _identities[id] = identity;
            }

            Data.Ops.Blobs[IdentityKey] = string.Join(";", _identities.OrderBy(k => k.Key).Select(k => k.Key.ToString(Inv) + "|" + k.Value.Style + "|" + (k.Value.SetPieces ? Yes : No)));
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
            return new ClubIdentity { Style = _cfg.Match.Styles[rng.NextInt(0, _cfg.Match.Styles.Length)].Name, SetPieces = rng.NextFloat() < _cfg.Career.Identity.ForeignSetPieceChance };
        }
    }
}

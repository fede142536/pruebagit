using System;
using System.Collections.Generic;
using System.Linq;
using Football.Core.Common;
using Football.Core.Competitions;
using Football.Core.Domain;

namespace Football.Core.Career
{
    // Prórroga y tanda de penales de las eliminatorias (copas y fases finales).
    public sealed partial class CareerSession
    {
        /// <summary>Tanda de penales del último partido del usuario que se definió así (null si no hubo). Se muestra en el resultado.</summary>
        public ShootoutResult LastShootout { get; private set; }

        /// <summary>Partido de la <see cref="LastShootout"/> (0 si no hubo).</summary>
        public int LastShootoutFixtureId { get; private set; }

        /// <summary>Club local de la <see cref="LastShootout"/> (identificador negativo si es un rival extranjero de las copas).</summary>
        public int LastShootoutHomeClubId { get; private set; }

        /// <summary>Club visitante de la <see cref="LastShootout"/>.</summary>
        public int LastShootoutAwayClubId { get; private set; }

        /// <summary>El partido se definió con prórroga (sus goles incluyen los de los 30 minutos extra).</summary>
        /// <param name="fixtureId">Partido.</param>
        public bool WentToExtraTime(int fixtureId) => Data.Ops.ExtraTimeFixtures.Contains(fixtureId);

        /// <summary>Orden de pateadores elegido por el usuario (vacío = automático por calidad).</summary>
        public IReadOnlyList<int> PenaltyOrder => PlanInUse.TakerOrder(TakerDuty.Penalties);

        /// <summary>
        /// Elige los pateadores de penales del usuario: los cinco primeros son los designados y el resto el orden de la muerte súbita.
        /// Se ignoran los repetidos y los que no son del plantel de primera.
        /// </summary>
        /// <param name="playerIds">Jugadores en orden.</param>
        public void SetPenaltyOrder(IEnumerable<int> playerIds) => SetTakers(TakerDuty.Penalties, playerIds);

        /// <summary>Los pateadores que saldrían hoy por el usuario, en orden (el elegido completado por calidad).</summary>
        public List<int> EffectivePenaltyOrder() => EffectiveTakers(TakerDuty.Penalties);

        /// <summary>Elige los pateadores del usuario para una pelota parada. Se ignoran los repetidos y los que no son del plantel de primera.</summary>
        /// <param name="duty">Penales, tiros libres o córners.</param>
        /// <param name="playerIds">Jugadores en orden: patea el primero que esté en la cancha. Vacío = automático.</param>
        /// <param name="plan">Plan que cambia (null = el once inicial).</param>
        public void SetTakers(TakerDuty duty, IEnumerable<int> playerIds, UserPlan plan = null)
        {
            List<int> order = (plan ?? BasePlan).TakerOrder(duty);
            var valid = new HashSet<int>(Squad(Data.UserClubId).Select(p => p.Id));
            var chosen = playerIds.Where(valid.Contains).Distinct().ToList();
            order.Clear();
            order.AddRange(chosen);
        }

        /// <summary>El usuario eligió los pateadores de esa pelota parada (falso = automático).</summary>
        /// <param name="duty">Penales, tiros libres o córners.</param>
        public bool HasChosenTakers(TakerDuty duty) => PlanInUse.TakerOrder(duty).Count > 0;

        /// <summary>Orden de pateadores que vale hoy: el elegido completado por calidad.</summary>
        /// <param name="duty">Penales, tiros libres o córners.</param>
        /// <param name="plan">De qué plan (null = el que sale hoy).</param>
        public List<int> EffectiveTakers(TakerDuty duty, UserPlan plan = null)
        {
            List<Player> squad = Squad(Data.UserClubId).ToList();
            List<int> order = (plan ?? PlanInUse).TakerOrder(duty).Where(id => squad.Any(p => p.Id == id)).ToList();
            order.AddRange(squad.OrderByDescending(p => TakerQuality(p, duty)).ThenBy(p => p.Id).Select(p => p.Id).Where(id => !order.Contains(id)));
            return order;
        }

        /// <summary>Calidad de un jugador para patear (0 a 1): el penal, remate y sangre fría; el tiro libre, tiro; el córner, centro. Es lo mismo que mira el partido.</summary>
        /// <param name="p">Jugador.</param>
        /// <param name="duty">Penales, tiros libres o córners.</param>
        public static float TakerQuality(Player p, TakerDuty duty) => TakerQuality(p.Attributes, duty);

        /// <summary>Calidad para patear según los atributos (0 a 1).</summary>
        /// <param name="a">Atributos.</param>
        /// <param name="duty">Penales, tiros libres o córners.</param>
        public static float TakerQuality(AttributeSet a, TakerDuty duty) => duty == TakerDuty.Penalties
            ? MathUtil.Clamp01((a[AttributeId.Finishing] + a[AttributeId.Composure]) / 200f)
            : MathUtil.Clamp01(a[duty == TakerDuty.Corners ? AttributeId.Crossing : AttributeId.Shooting] / 100f);

        /// <summary>Calidad de un jugador como pateador de penales (0 a 1): remate y sangre fría.</summary>
        /// <param name="p">Jugador.</param>
        public static float TakerQuality(Player p) => TakerQuality(p.Attributes, TakerDuty.Penalties);

        internal MatchTeamSetup TestSetup(int clubId) => Setup(clubId, true);

        /// <summary>Pateadores elegidos por el usuario, para el partido (null = automático).</summary>
        private int[][] ChosenTakers()
        {
            UserPlan plan = PlanInUse;
            var takers = new int[MatchCore.MatchEngine.TakerDuties][];
            for (int i = 0; i < takers.Length; i++)
            {
                List<int> order = plan.TakerOrder((TakerDuty)i);
                takers[i] = order.Count == 0 ? null : order.ToArray();
            }

            return takers;
        }

        private void SimulateExtraTime(Fixture f, MatchReport report)
        {
            Common.IRandom rng = _dayRng.Fork("prorroga" + f.Id);
            for (int t = 0; t < 2; t++)
            {
                TeamReport team = report.Teams[t];
                float perMatch = team.Stats != null && team.Stats.Xg > 0.1f ? team.Stats.Xg : _cfg.Sim.BaseGoals;
                int goals = PoissonGoals(rng, perMatch * _cfg.Career.ExtraTimeGoalShare);
                for (int g = 0; g < goals; g++)
                {
                    List<PlayerReport> field = team.Players.Where(p => p.Role != Position.Goalkeeper && p.Minutes >= 1f && p.Stats.Reds == 0).ToList();
                    if (field.Count > 0)
                    {
                        field[rng.NextInt(0, field.Count)].Stats.Goals++;
                    }

                    team.Goals++;
                    if (team.Stats != null)
                    {
                        team.Stats.Goals++;
                    }
                }

                foreach (PlayerReport p in team.Players.Where(p => p.Minutes >= 1f && p.Stats.Reds == 0 && (p.Started || p.Minutes > 0f)))
                {
                    p.Minutes += 30f; // los que seguían en la cancha juegan la prórroga (aproximación: no se simulan cambios de la prórroga)
                }
            }

            report.ExtraTime = true;
            f.HomeGoals = report.HomeGoals;
            f.AwayGoals = report.AwayGoals;
        }

        private static int PoissonGoals(Common.IRandom rng, float mean)
        {
            double limit = Math.Exp(-Math.Max(0f, mean));
            int k = 0;
            double product = rng.NextDouble();
            while (product > limit && k < 20)
            {
                k++;
                product *= rng.NextDouble();
            }

            return k;
        }

        private void ResolveShootout(Fixture f, MatchReport report)
        {
            if (report.Shootout != null)
            {
                // La tanda se jugó en la cancha (partido en 3D): se toma tal cual.
                f.HomePenalties = report.Shootout.HomeGoals;
                f.AwayPenalties = report.Shootout.AwayGoals;
                if (Involves(f, Data.UserClubId))
                {
                    LastShootout = report.Shootout;
                    LastShootoutFixtureId = f.Id;
                    LastShootoutHomeClubId = f.HomeClubId;
                    LastShootoutAwayClubId = f.AwayClubId;
                }

                return;
            }

            CareerConfig cc = _cfg.Career;
            var takers = new List<ShootoutTaker>[2];
            var keepers = new float[2];
            for (int side = 0; side < 2; side++)
            {
                int clubId = side == 0 ? f.HomeClubId : f.AwayClubId;
                TeamReport team = report.Teams[side];
                float full = team.Players.Count == 0 ? 0f : team.Players.Max(p => p.Minutes);
                // En la cancha al final: sin expulsar y con la cantidad de minutos del que no salió (o el que entró).
                List<Player> onPitch = team.Players.Where(p => p.Stats.Reds == 0 && p.Minutes > 0f && (!p.Started || p.Minutes >= full - 0.5f))
                    .Select(p => Data.Players.TryGetValue(p.PlayerId, out Player pl) ? pl : null).Where(pl => pl != null).ToList();
                if (onPitch.Count == 0)
                {
                    onPitch = Squad(clubId);
                }

                takers[side] = OrderedTakers(onPitch, clubId == Data.UserClubId ? PlanInUse.TakerOrder(TakerDuty.Penalties) : null);
                Player keeper = onPitch.Where(p => p.Position == Position.Goalkeeper).OrderByDescending(p => p.Attributes[AttributeId.Reflexes]).FirstOrDefault()
                                ?? Squad(clubId).Where(p => p.Position == Position.Goalkeeper).OrderByDescending(p => p.Attributes[AttributeId.Reflexes]).FirstOrDefault();
                keepers[side] = keeper == null ? 0.5f : MathUtil.Clamp01((keeper.Attributes[AttributeId.Reflexes] + keeper.Attributes[AttributeId.Positioning]) / 200f);
            }

            ShootoutResult result = PenaltyShootout.Run(takers[0], takers[1], keepers[0], keepers[1], _dayRng.Fork("tanda" + f.Id),
                cc.ShootoutKicks, cc.ShootoutBaseChance, cc.ShootoutTakerWeight, cc.ShootoutKeeperWeight, cc.ShootoutChanceRange);
            f.HomePenalties = result.HomeGoals;
            f.AwayPenalties = result.AwayGoals;
            if (Involves(f, Data.UserClubId))
            {
                LastShootout = result;
                LastShootoutFixtureId = f.Id;
                LastShootoutHomeClubId = f.HomeClubId;
                LastShootoutAwayClubId = f.AwayClubId;
            }
        }

        /// <summary>Pateadores en orden: primero los elegidos (si están en la cancha), después el resto por calidad.</summary>
        private static List<ShootoutTaker> OrderedTakers(List<Player> onPitch, IReadOnlyList<int> chosen)
        {
            var result = new List<ShootoutTaker>();
            var used = new HashSet<int>();
            if (chosen != null)
            {
                foreach (int id in chosen)
                {
                    Player p = onPitch.Find(x => x.Id == id);
                    if (p != null && used.Add(id))
                    {
                        result.Add(new ShootoutTaker(id, TakerQuality(p)));
                    }
                }
            }

            foreach (Player p in onPitch.OrderByDescending(TakerQuality).ThenBy(p => p.Id))
            {
                if (used.Add(p.Id))
                {
                    result.Add(new ShootoutTaker(p.Id, TakerQuality(p)));
                }
            }

            return result;
        }

        /// <summary>
        /// Un ex jugador que dirige un club de la computadora (los líderes y profesionales que se retiran pasan al cuerpo técnico) mejora o empeora los
        /// atributos de su plantel según su capacidad: hasta <see cref="CareerConfig.AiManagerMaxBonus"/> con capacidad 100.
        /// </summary>
        private const float ManagerNeutralAbility = 10f;

        private void ApplyAiManager(MatchTeamSetup setup, int clubId)
        {
            StaffMember manager = Data.Staff.Where(s => s.ClubId == clubId && s.Role == StaffRole.Manager).OrderByDescending(s => s.Ability).FirstOrDefault();
            if (manager == null)
            {
                return;
            }

            float factor = 1f + _cfg.Career.AiManagerMaxBonus * (manager.Ability - ManagerNeutralAbility) / ManagerNeutralAbility; // capacidad 1–20: 10 no cambia nada, 20 da el máximo
            foreach (PlayerMatchView view in setup.Players.Concat(setup.Bench))
            {
                foreach (AttributeId id in AttributeSet.All)
                {
                    view.Attributes[id] = Math.Max(AttributeScale.Min, Math.Min(AttributeScale.Max, (int)Math.Round(view.Attributes[id] * factor)));
                }
            }
        }
    }
}

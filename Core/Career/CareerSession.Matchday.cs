using System;
using System.Collections.Generic;
using System.Linq;
using Football.Core.Common;
using Football.Core.Competitions;
using Football.Core.Domain;
using Football.Core.Management;
using Football.Core.MatchCore;

namespace Football.Core.Career
{
    /// <summary>Cómo le fue al club del usuario con un árbitro.</summary>
    public sealed class RefereeRecord
    {
        /// <summary>Árbitro.</summary>
        public string Name = string.Empty;
        /// <summary>Ganados.</summary>
        public int Won;
        /// <summary>Empatados.</summary>
        public int Drawn;
        /// <summary>Perdidos.</summary>
        public int Lost;
        /// <summary>Amarillas que le sacó al club.</summary>
        public int Yellows;
        /// <summary>Rojas que le sacó al club.</summary>
        public int Reds;

        /// <summary>Partidos dirigidos.</summary>
        public int Played => Won + Drawn + Lost;
    }

    /// <summary>El viaje del club del usuario a un partido de visitante.</summary>
    public sealed class TripInfo
    {
        /// <summary>Partido.</summary>
        public Fixture Match;
        /// <summary>Ciudad.</summary>
        public string City = string.Empty;
        /// <summary>Kilómetros de ida.</summary>
        public int Km;
        /// <summary>Altura de la ciudad (m).</summary>
        public int Altitude;
        /// <summary>Plan elegido.</summary>
        public TripPlan Plan;
        /// <summary>Todavía se puede cambiar (antes del día del partido).</summary>
        public bool CanChange;
        /// <summary>Energía que se pierde con cada plan.</summary>
        public readonly float[] Loss = new float[3];
        /// <summary>Días de recuperación lenta a la vuelta con cada plan.</summary>
        public readonly int[] SlowDays = new int[3];
        /// <summary>Cuánto más se cansa el equipo en el partido con cada plan (0,3 = 30 % más).</summary>
        public readonly float[] AltitudeDrain = new float[3];
        /// <summary>Costo de cada plan.</summary>
        public readonly long[] Cost = new long[3];
    }

    // Lo que rodea a cada partido de la carrera (D-333 a D-336): el árbitro designado, si hay VAR, cómo está el césped, a qué altura se juega y el viaje de la
    // visita. El árbitro sale del identificador del partido (siempre el mismo); el desgaste, los viajes y el historial van en OperationsState.Blobs.
    public sealed partial class CareerSession
    {
        private const string WearKey = "pitchwear", ReseedKey = "reseed", SlowKey = "tripslow", TripKey = "trip", RefereeKey = "referees", HomeCountry = "Argentina";
        private const long RefereeSalt = 0x5EFE12EEL;
        private readonly Dictionary<int, float> _pitchWear = new Dictionary<int, float>();
        private readonly Dictionary<int, int> _reseeding = new Dictionary<int, int>(), _slowDays = new Dictionary<int, int>();
        private readonly Dictionary<string, RefereeRecord> _referees = new Dictionary<string, RefereeRecord>();
        private TripPlan _tripPlan;
        private int _tripFixture;

        // ------------------------------------------------------------------ árbitro y condiciones

        /// <summary>Árbitro designado para un partido.</summary>
        /// <param name="f">Partido.</param>
        public RefereeProfile RefereeOf(Fixture f)
        {
            IRandom rng = new SeededRandom(Mix(((long)f.Id << 16) ^ RefereeSalt ^ ((long)f.Date.Year << 48)));
            return IsContinental(f)
                ? _cfg.Match.Referees.Pick(rng, null, CountryOf(f.HomeClubId) ?? HomeCountry, CountryOf(f.AwayClubId) ?? HomeCountry)
                : _cfg.Match.Referees.Pick(rng, HomeCountry);
        }

        /// <summary>Hay VAR: en Primera, en las copas y en los torneos sueltos; ni en el Nacional B ni en la pretemporada.</summary>
        /// <param name="f">Partido.</param>
        public bool HasVar(Fixture f) => !IsPreSeason(f) && (IsContinental(f) || Data.TournamentOnly || KindOf(f) != TournamentKind.NacionalB && KindOf(f) != TournamentKind.Promotion);

        /// <summary>Lo que rodea a un partido: árbitro, VAR, césped y altura.</summary>
        /// <param name="f">Partido.</param>
        public MatchConditions ConditionsOf(Fixture f)
        {
            var c = new MatchConditions { Var = HasVar(f) };
            _cfg.Match.Referees.Appoint(c, RefereeOf(f));
            if (!Neutral(f))
            {
                c.PitchWear = PitchWearOf(f.HomeClubId);
                c.Altitude = WhereIs(f.HomeClubId).Altitude;
            }

            return c;
        }

        /// <summary>Historial del club del usuario con un árbitro (null si nunca lo dirigió).</summary>
        /// <param name="name">Árbitro.</param>
        public RefereeRecord RefereeHistory(string name) => _referees.TryGetValue(name ?? string.Empty, out RefereeRecord r) ? r : null;

        // La final de una copa continental y los torneos de verano no tienen local.
        private bool Neutral(Fixture f) => IsPreSeason(f) ? PreSeasonMatchOf(f)?.CupId != 0
            : IsContinental(f) && _cups.Any(c => c.MatchesOn(f.Date).Any(m => m.Stage == ContinentalStage.Final && ClubIdOf(c, m.Home) == f.HomeClubId && ClubIdOf(c, m.Away) == f.AwayClubId));

        private string CountryOf(int clubId) => clubId < 0 && Data.ForeignClubs.TryGetValue(clubId, out Club club) ? club.Country : null;

        private TravelPlace WhereIs(int clubId) => _cfg.Career.Travel.PlaceOf(Data.Club(clubId)?.Name, CountryOf(clubId));

        // ------------------------------------------------------------------ césped

        /// <summary>Desgaste del césped de un club (0 = impecable, 1 = destruido).</summary>
        /// <param name="clubId">Club.</param>
        public float PitchWearOf(int clubId) => _pitchWear.TryGetValue(clubId, out float w) ? w : 0f;

        /// <summary>Días que faltan de la resiembra del club del usuario (0 si no hay).</summary>
        public int ReseedDaysLeft => _reseeding.TryGetValue(Data.UserClubId, out int days) ? days : 0;

        /// <summary>Costo de resembrar la cancha.</summary>
        public long ReseedCost => _cfg.Career.PitchCare.ReseedCost;

        /// <summary>El desgaste ya se nota: la pelota pica mal y conviene resembrar.</summary>
        public bool PitchNeedsCare => PitchWearOf(Data.UserClubId) >= _cfg.Career.PitchCare.NoticeFrom;

        /// <summary>Resiembra la cancha del club del usuario: se paga hoy y se recupera en unos días, aunque se juegue.</summary>
        /// <returns>Falso si ya se está resembrando, la cancha está impecable o no alcanza la caja.</returns>
        public bool Reseed()
        {
            ClubFinances fin = Data.Finances[Data.UserClubId];
            if (ReseedDaysLeft > 0 || PitchWearOf(Data.UserClubId) <= 0f || fin.Cash < ReseedCost)
            {
                return false;
            }

            fin.Record(Data.Today, FinanceCategory.Maintenance, -ReseedCost);
            _reseeding[Data.UserClubId] = _cfg.Career.PitchCare.ReseedDays;
            return true;
        }

        private void PitchDay()
        {
            PitchCareConfig c = _cfg.Career.PitchCare;
            float growth = c.GrowthByMonth[Data.Today.Month - 1];
            foreach (int id in _pitchWear.Keys.ToList())
            {
                float gain = c.RecoveryByPitch[PitchLevel(id)] * growth;
                if (_reseeding.TryGetValue(id, out int days))
                {
                    gain += c.ReseedPerDay;
                    if (days > 1)
                    {
                        _reseeding[id] = days - 1;
                    }
                    else
                    {
                        _reseeding.Remove(id);
                        if (id == Data.UserClubId)
                        {
                            _inbox.Post("news.pitch_fresh");
                        }
                    }
                }

                _pitchWear[id] = Math.Max(0f, _pitchWear[id] - gain);
            }
        }

        private int PitchLevel(int clubId) => Data.Stadiums.TryGetValue(clubId, out StadiumState s) ? (int)s.Pitch : (int)PitchCondition.Regular;

        private void WearPitch(Fixture f)
        {
            if (!Data.Stadiums.ContainsKey(f.HomeClubId) || Neutral(f))
            {
                return;
            }

            PitchCareConfig c = _cfg.Career.PitchCare;
            float before = PitchWearOf(f.HomeClubId);
            float after = MathUtil.Clamp01(before + c.WearPerMatch * c.WearByPitch[PitchLevel(f.HomeClubId)] * (ForecastOf(f).Weather == MatchWeather.Rain ? c.RainScale : 1f));
            _pitchWear[f.HomeClubId] = after;
            if (_reseeding.ContainsKey(f.HomeClubId))
            {
                return;
            }

            if (f.HomeClubId == Data.UserClubId)
            {
                if (before < c.NoticeFrom && after >= c.NoticeFrom)
                {
                    _inbox.Post("news.pitch_worn", Num((long)Math.Round(after * 100f)), Num(c.ReseedCost));
                }
            }
            else if (after >= c.AiReseedFrom)
            {
                Data.Finances[f.HomeClubId].Record(Data.Today, FinanceCategory.Maintenance, -c.ReseedCost);
                _reseeding[f.HomeClubId] = c.ReseedDays;
            }
        }

        // ------------------------------------------------------------------ viajes y altura

        /// <summary>Próximo partido oficial de visitante del club del usuario, con lo que cuesta el viaje según el plan (null si no hay o si es cerca y a poca altura).</summary>
        public TripInfo NextTrip()
        {
            Fixture f = NextOfficialMatch();
            return f == null || f.HomeClubId == Data.UserClubId ? null : TripOf(f);
        }

        /// <summary>El viaje del club del usuario a un partido (null si juega en casa, en cancha neutral o si es cerca y a poca altura).</summary>
        /// <param name="f">Partido.</param>
        public TripInfo TripOf(Fixture f)
        {
            if (f == null || f.AwayClubId != Data.UserClubId || Neutral(f) || IsPreSeason(f))
            {
                return null;
            }

            TravelConfig c = _cfg.Career.Travel;
            TravelPlace to = WhereIs(f.HomeClubId);
            float km = WhereIs(Data.UserClubId).KmTo(to), strain = UnusedStrain(f.HomeClubId, Data.UserClubId);
            if (km < c.FromKm && strain <= 0f)
            {
                return null;
            }

            var trip = new TripInfo
            {
                Match = f, City = to.City, Km = (int)Math.Round(km / 10f) * 10, Altitude = (int)to.Altitude, Plan = _tripFixture == f.Id ? _tripPlan : TripPlan.Normal,
                CanChange = f.Date > Data.Today
            };
            for (int i = 0; i < trip.Loss.Length; i++)
            {
                trip.Loss[i] = TripLoss(km, (TripPlan)i);
                trip.SlowDays[i] = SlowDaysFor(km, (TripPlan)i);
                trip.AltitudeDrain[i] = strain * c.AltitudeDrain * (i == (int)TripPlan.Early ? c.EarlyAltitudeShare : 1f);
                trip.Cost[i] = TripCost(km, (TripPlan)i);
            }

            return trip;
        }

        /// <summary>Elige cómo viaja el plantel al próximo partido de visitante. Se paga el día del viaje.</summary>
        /// <param name="plan">Plan.</param>
        /// <returns>Falso si no hay viaje, ya se viajó o no alcanza la caja.</returns>
        public bool SetTripPlan(TripPlan plan)
        {
            TripInfo trip = NextTrip();
            if (trip == null || !trip.CanChange || plan != TripPlan.Normal && Data.Finances[Data.UserClubId].Cash < trip.Cost[(int)plan])
            {
                return false;
            }

            _tripFixture = trip.Match.Id;
            _tripPlan = plan;
            return true;
        }

        /// <summary>Próximo partido oficial del club del usuario, contando las copas continentales.</summary>
        public Fixture NextOfficialMatch()
        {
            if (PendingUserFixture != null)
            {
                return PendingUserFixture;
            }

            Fixture next = NextUserFixture();
            foreach (ContinentalCup cup in _cups.Where(c => !c.Finished))
            {
                int mine = cup.TeamOfClub(Data.UserClubId);
                ContinentalMatch m = mine < 0 ? null : cup.MatchesOf(mine).Where(x => !x.Played && x.Date >= Data.Today).OrderBy(x => x.Date).FirstOrDefault();
                if (m != null && (next == null || m.Date < next.Date))
                {
                    next = FixtureOf(cup, m);
                }
            }

            return next;
        }

        private float TripLoss(float km, TripPlan plan)
        {
            TravelConfig c = _cfg.Career.Travel;
            return km < c.FromKm ? 0f : Math.Min(c.MaxLoss, c.LossPer1000Km * km / 1000f) * (plan == TripPlan.Charter ? c.CharterShare : 1f);
        }

        private int SlowDaysFor(float km, TripPlan plan)
        {
            TravelConfig c = _cfg.Career.Travel;
            return (int)Math.Round(km / c.KmPerSlowDay * (plan == TripPlan.Charter ? c.CharterShare : 1f));
        }

        private long TripCost(float km, TripPlan plan) =>
            plan == TripPlan.Charter ? (long)Math.Round(km / 100f) * 100 * _cfg.Career.Travel.CharterPerKm : plan == TripPlan.Early ? _cfg.Career.Travel.EarlyCost : 0;

        // Lo que siente la visita: la altura del lugar menos la que ya tiene en su casa.
        private float UnusedStrain(int homeId, int awayId) => Math.Max(0f, _cfg.Match.Altitude.Strain(WhereIs(homeId).Altitude) - _cfg.Match.Altitude.Strain(WhereIs(awayId).Altitude));

        /// <summary>Puntos de fuerza que vale la altura para el local en un partido entre otros.</summary>
        private float AltitudeEdge(int homeId, int awayId) => _cfg.Career.Travel.AltitudeStrength * UnusedStrain(homeId, awayId);

        /// <summary>La altura del partido para la visita y el cansancio del viaje de un club extranjero (el de los clubes de la partida ya está en su estado físico).</summary>
        private void ApplyTrip(Fixture f, MatchTeamSetup home, MatchTeamSetup away)
        {
            if (Neutral(f))
            {
                return;
            }

            TravelConfig c = _cfg.Career.Travel;
            bool early = f.AwayClubId == Data.UserClubId && _tripFixture == f.Id && _tripPlan == TripPlan.Early;
            away.StaminaDrain = 1f + c.AltitudeDrain * UnusedStrain(f.HomeClubId, f.AwayClubId) * (early ? c.EarlyAltitudeShare : 1f);
            if (f.AwayClubId < 0)
            {
                AtMost(away, 1f - TripLoss(WhereIs(f.AwayClubId).KmTo(WhereIs(f.HomeClubId)), TripPlan.Normal));
            }
        }

        /// <summary>El día del partido los que viajaron lo sienten; unos días antes de un viaje largo o a la altura llega el aviso.</summary>
        private void TravelDay()
        {
            foreach (Fixture f in Data.Fixtures.Where(f => f.Date.Date == Data.Today.Date && !f.IsPlayed).ToList())
            {
                Travel(f);
            }

            foreach (ContinentalCup cup in _cups.Where(c => !c.Finished))
            {
                foreach (ContinentalMatch m in cup.MatchesOn(Data.Today).Where(m => cup.Teams[m.Away].ClubId >= 0 && m.Stage != ContinentalStage.Final))
                {
                    Travel(FixtureOf(cup, m));
                }
            }

            TripInfo trip = HasClub ? NextTrip() : null;
            TravelConfig c = _cfg.Career.Travel;
            if (trip == null || (trip.Match.Date.Date - Data.Today.Date).Days != c.NoticeDays)
            {
                return;
            }

            string rival = Data.Club(trip.Match.HomeClubId).Name;
            if (trip.Altitude >= c.AltitudeWarning && trip.AltitudeDrain[0] > 0f)
            {
                _inbox.Post("news.trip_altitude", rival, trip.City, Num(trip.Altitude), Num(c.NoticeDays));
            }
            else if (trip.Km >= c.LongTripKm)
            {
                _inbox.Post("news.trip_long", rival, trip.City, Num(trip.Km), Num(c.NoticeDays));
            }
        }

        private void Travel(Fixture f)
        {
            float km = WhereIs(f.AwayClubId).KmTo(WhereIs(f.HomeClubId));
            bool user = f.AwayClubId == Data.UserClubId;
            TripPlan plan = user && _tripFixture == f.Id ? _tripPlan : TripPlan.Normal;
            long cost = TripCost(km, plan);
            if (cost > 0)
            {
                Data.Finances[f.AwayClubId].Record(Data.Today, FinanceCategory.Operations, -cost);
            }

            float loss = TripLoss(km, plan);
            if (loss <= 0f)
            {
                return;
            }

            foreach (Player p in Squad(f.AwayClubId))
            {
                PlayerCondition cond = Data.Conditions[p.Id];
                if (!cond.InReserve && cond.Available)
                {
                    cond.Fitness = Math.Max(0f, cond.Fitness - loss);
                }
            }

            int slow = SlowDaysFor(km, plan);
            if (slow > 0)
            {
                _slowDays[f.AwayClubId] = Math.Max(slow, _slowDays.TryGetValue(f.AwayClubId, out int left) ? left : 0);
            }
        }

        /// <summary>Jugadores de los clubes que vuelven de un viaje largo: hoy se recuperan menos. Descuenta el día.</summary>
        /// <param name="scale">Cuánto se recuperan.</param>
        private HashSet<int> JustBack(out float scale)
        {
            scale = _cfg.Career.Travel.SlowRecovery;
            var tired = new HashSet<int>();
            foreach (int club in _slowDays.Keys.ToList())
            {
                if (_slowDays[club] <= 0)
                {
                    _slowDays.Remove(club);
                    continue;
                }

                _slowDays[club]--;
                foreach (Player p in Squad(club))
                {
                    tired.Add(p.Id);
                }
            }

            return tired;
        }

        // ------------------------------------------------------------------ cierre y guardado

        /// <summary>Con el partido terminado: la cancha se gasta y queda anotado cómo le fue al club con el árbitro.</summary>
        private void AfterMatchday(Fixture f, MatchReport report)
        {
            WearPitch(f);
            if (!Involves(f, Data.UserClubId))
            {
                return;
            }

            int side = f.HomeClubId == Data.UserClubId ? 0 : 1, mine = side == 0 ? report.HomeGoals : report.AwayGoals, theirs = side == 0 ? report.AwayGoals : report.HomeGoals;
            string name = RefereeOf(f).Name;
            if (!_referees.TryGetValue(name, out RefereeRecord r))
            {
                _referees[name] = r = new RefereeRecord { Name = name };
            }

            r.Won += mine > theirs ? 1 : 0;
            r.Drawn += mine == theirs ? 1 : 0;
            r.Lost += mine < theirs ? 1 : 0;
            r.Yellows += report.Teams[side].Stats.Yellows;
            r.Reds += report.Teams[side].Stats.Reds;
        }

        private static string Pairs(Dictionary<int, int> map) => string.Join(";", map.OrderBy(k => k.Key).Select(k => k.Key.ToString(Inv) + "|" + k.Value.ToString(Inv)));

        private void SyncMatchday()
        {
            Data.Ops.Blobs[WearKey] = string.Join(";", _pitchWear.OrderBy(k => k.Key).Where(k => k.Value > 0f).Select(k => k.Key.ToString(Inv) + "|" + k.Value.ToString("0.####", Inv)));
            Data.Ops.Blobs[ReseedKey] = Pairs(_reseeding);
            Data.Ops.Blobs[SlowKey] = Pairs(_slowDays);
            Data.Ops.Blobs[TripKey] = _tripFixture.ToString(Inv) + "|" + ((int)_tripPlan).ToString(Inv);
            Data.Ops.Blobs[RefereeKey] = string.Join(";", _referees.Values.OrderBy(r => r.Name, StringComparer.Ordinal).Select(r => string.Join("|",
                Clean(r.Name), r.Won.ToString(Inv), r.Drawn.ToString(Inv), r.Lost.ToString(Inv), r.Yellows.ToString(Inv), r.Reds.ToString(Inv))));
        }

        private void RestoreMatchday()
        {
            _pitchWear.Clear();
            _reseeding.Clear();
            _slowDays.Clear();
            _referees.Clear();
            _tripFixture = 0;
            _tripPlan = TripPlan.Normal;
            foreach (string[] f in Records(WearKey, 2))
            {
                _pitchWear[int.Parse(f[0], Inv)] = MathUtil.Clamp01(float.Parse(f[1], Inv));
            }

            foreach (string[] f in Records(ReseedKey, 2))
            {
                _reseeding[int.Parse(f[0], Inv)] = int.Parse(f[1], Inv);
            }

            foreach (string[] f in Records(SlowKey, 2))
            {
                _slowDays[int.Parse(f[0], Inv)] = int.Parse(f[1], Inv);
            }

            foreach (string[] f in Records(TripKey, 2))
            {
                _tripFixture = int.Parse(f[0], Inv);
                _tripPlan = (TripPlan)MathUtil.Clamp(int.Parse(f[1], Inv), 0, (int)TripPlan.Early);
            }

            foreach (string[] f in Records(RefereeKey, 6))
            {
                _referees[f[0]] = new RefereeRecord
                {
                    Name = f[0], Won = int.Parse(f[1], Inv), Drawn = int.Parse(f[2], Inv), Lost = int.Parse(f[3], Inv), Yellows = int.Parse(f[4], Inv), Reds = int.Parse(f[5], Inv)
                };
            }
        }
    }
}

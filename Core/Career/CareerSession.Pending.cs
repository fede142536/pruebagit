using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Football.Core.Domain;

namespace Football.Core.Career
{
    // Estado de la sesión que no tiene tabla propia (ofertas pendientes, ojeadores, ceremonias sin ver): se guarda como texto dentro de
    // OperationsState.Blobs y viaja por los dos formatos de guardado sin cambiar su esquema.
    public sealed partial class CareerSession
    {
        private const string OffersKey = "offers", ScoutsKey = "scouts", CeremoniesKey = "ceremonies";
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        private static string Clean(string text) => (text ?? string.Empty).Replace('|', ' ').Replace(';', ' ').Replace(',', ' ').Replace('\n', ' ');

        /// <summary>Copia a <see cref="CareerData"/> lo que la sesión guarda en campos propios.</summary>
        private void SyncPending()
        {
            SyncContinental();
            SyncTraining();
            SyncJobs();
            SyncCoachMarket();
            SyncAnalysis();
            SyncMedical();
            SyncMentors();
            SyncAgents();
            SyncShortlist();
            SyncInstructions();
            SyncMatchPlan();
            SyncCallups();
            SyncRecruiting();
            SyncStaff();
            SyncDeals();
            SyncAgreed();
            SyncOutside();
            SyncPreSeason();
            SyncPlayerStats();
            SyncWorld();
            SyncTransferLog();
            SyncMatchday();
            SyncReserveLeague();
            Data.Ops.Blobs[OffersKey] = string.Join(";", _offers.Select(o => string.Join("|",
                o.Offer.PlayerId.ToString(Inv), o.Offer.BuyerClubId.ToString(Inv), o.Offer.SellerClubId.ToString(Inv), o.Offer.Fee.ToString(Inv),
                o.Offer.SellOnShare.ToString("R", Inv), o.Offer.AppearanceBonus.ToString(Inv), o.Offer.ReleaseClause.ToString(Inv), o.Received.Ticks.ToString(Inv),
                ((int)o.Kind).ToString(Inv), o.WageShare.ToString("R", Inv), o.PurchaseFee.ToString(Inv), o.MinMinutes.ToString("R", Inv),
                o.Listed ? "1" : "0", ((int)o.Stance).ToString(Inv), o.FirstAmount.ToString(Inv), o.Rounds.ToString(Inv), o.Final ? "1" : "0", o.Offer.Instalments.ToString(Inv))));
            Data.Ops.Blobs[ScoutsKey] = string.Join(";", _scoutAssignments.OrderBy(k => k.Key).Select(k => k.Key.ToString(Inv) + "|" + k.Value.ToString(Inv)));
            Data.Ops.Blobs[CeremoniesKey] = string.Join(";", _ceremonies.Select(c => string.Join("|",
                c.CompetitionId.ToString(Inv), c.Season.ToString(Inv), ((int)c.Kind).ToString(Inv), Clean(c.Name), c.Finished ? "1" : "0",
                c.ChampionClubId.ToString(Inv), c.UserChampion ? "1" : "0", c.UserPosition.ToString(Inv), c.UserPlayed.ToString(Inv),
                c.UserLastCupRound.ToString(Inv), c.UserLastCupRoundSize.ToString(Inv), c.UserEliminated ? "1" : "0", c.DivisionChange.ToString(Inv))));
        }

        /// <summary>Recompone ofertas, ojeadores y ceremonias al cargar una partida guardada.</summary>
        private void RestorePending()
        {
            Safely(RestoreContinental);
            Safely(RestoreOutside);
            Safely(RestoreWorld);
            Safely(RestoreTraining);
            Safely(RestoreCoachMarket); // antes que las ofertas: las viejas sin sueldo lo calculan con el cartel del DT
            Safely(RestoreJobs);
            Safely(RestoreAnalysis);
            Safely(RestoreMedical);
            Safely(RestoreMentors);
            Safely(RestoreAgents);
            Safely(RestoreShortlist);
            Safely(RestoreInstructions);
            Safely(RestoreMatchPlan);
            Safely(RestoreCallups);
            Safely(RestoreRecruiting);
            Safely(RestoreStaff);
            Safely(RestoreDeals);
            Safely(RestoreAgreed);
            Safely(RestoreTransferLog);
            Safely(RestorePreSeason);
            Safely(RestorePlayerStats);
            Safely(RestoreMatchday);
            Safely(RestoreStands);
            Safely(RestoreShops);
            Safely(RestorePaint);
            Safely(RestoreReserveLeague);
            _offers.Clear();
            _scoutAssignments.Clear();
            _ceremonies.Clear();
            Safely(() =>
            {
                foreach (string[] f in Records(OffersKey, OfferFields, CounterOfferFields).Concat(Records(OffersKey, FirstOfferFields)))
                {
                    if (!Data.Players.ContainsKey(int.Parse(f[0], Inv)))
                    {
                        continue;
                    }

                    _offers.Add(new PendingOffer
                    {
                        Offer = new TransferOffer
                        {
                            PlayerId = int.Parse(f[0], Inv), BuyerClubId = int.Parse(f[1], Inv), SellerClubId = int.Parse(f[2], Inv), Fee = long.Parse(f[3], Inv),
                            SellOnShare = float.Parse(f[4], Inv), AppearanceBonus = long.Parse(f[5], Inv), ReleaseClause = long.Parse(f[6], Inv),
                            Instalments = f.Length > CounterOfferFields ? int.Parse(f[17], Inv) : 0
                        },
                        Received = new DateTime(long.Parse(f[7], Inv)), Kind = (DealKind)int.Parse(f[8], Inv), WageShare = float.Parse(f[9], Inv),
                        PurchaseFee = long.Parse(f[10], Inv), MinMinutes = float.Parse(f[11], Inv), Listed = f[12] == "1", Stance = (PlayerStance)int.Parse(f[13], Inv),
                        FirstAmount = f.Length > FirstOfferFields ? long.Parse(f[14], Inv) : 0, Rounds = f.Length > FirstOfferFields ? int.Parse(f[15], Inv) : 0,
                        Final = f.Length > FirstOfferFields && f[16] == "1"
                    });
                }
            });

            Safely(() =>
            {
                foreach (string[] f in Records(ScoutsKey, 2))
                {
                    _scoutAssignments[int.Parse(f[0], Inv)] = int.Parse(f[1], Inv);
                }
            });

            Safely(() =>
            {
                foreach (string[] f in Records(CeremoniesKey, 13))
                {
                    _ceremonies.Add(new CompetitionRecord
                    {
                        CompetitionId = int.Parse(f[0], Inv), Season = int.Parse(f[1], Inv), Kind = (TournamentKind)int.Parse(f[2], Inv), Name = f[3],
                        Finished = f[4] == "1", ChampionClubId = int.Parse(f[5], Inv), UserChampion = f[6] == "1", UserPosition = int.Parse(f[7], Inv),
                        UserPlayed = int.Parse(f[8], Inv), UserLastCupRound = int.Parse(f[9], Inv), UserLastCupRoundSize = int.Parse(f[10], Inv),
                        UserEliminated = f[11] == "1", DivisionChange = int.Parse(f[12], Inv)
                    });
                }
            });
        }

        /// <summary>Ejecuta una restauración de blobs; si el texto guardado está dañado (número ilegible, enum fuera de rango) esa parte queda en su valor por defecto y la partida igual carga.</summary>
        private static void Safely(Action restore)
        {
            try
            {
                restore();
            }
            catch (Exception e) when (e is FormatException || e is OverflowException || e is ArgumentException || e is IndexOutOfRangeException || e is InvalidCastException)
            {
            }
        }

        // Campos de una oferta guardada: los de ahora, los de antes de las cuotas y los de antes de las contraofertas.
        private const int OfferFields = 18, CounterOfferFields = 17, FirstOfferFields = 14;

        private IEnumerable<string[]> Records(string key, params int[] fields)
        {
            if (!Data.Ops.Blobs.TryGetValue(key, out string text) || text.Length == 0)
            {
                yield break;
            }

            foreach (string record in text.Split(';'))
            {
                string[] f = record.Split('|');
                if (Array.IndexOf(fields, f.Length) >= 0)
                {
                    yield return f; // un registro dañado se ignora: no impide cargar la partida
                }
            }
        }
    }
}

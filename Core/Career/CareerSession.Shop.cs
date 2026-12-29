using System;
using System.Collections.Generic;
using System.Linq;
using Football.Core.Domain;
using Football.Core.Management;

namespace Football.Core.Career
{
    // La tienda del club (D-353): lo que entra por merchandising depende de su nivel y de la reputación del club. Se abre y se mejora como las otras obras del estadio.
    // El nivel se guarda en OperationsState.Blobs ("shop.levels": club|nivel) y viaja por los dos formatos de guardado sin cambiar su esquema.
    public sealed partial class CareerSession
    {
        private const string ShopKey = "shop.levels", NoShop = "0|0"; // la marca de «ya se guardó»: sin ella la partida es de antes de la tienda
        private const int ShopFields = 2;

        /// <summary>Lo que vendería por mes la tienda del club del usuario en un nivel.</summary>
        /// <param name="level">Nivel (0 = sin tienda).</param>
        public long ShopSales(int level) => ShopSales(Data.UserClubId, level);

        /// <summary>Lo que vende por mes hoy la tienda del club del usuario (0 si no tiene).</summary>
        public long CurrentShopSales => HasClub ? ShopSales(UserStadium.ShopLevel) : 0L;

        private long ShopSales(int clubId, int level) => Data.Finances[clubId].Reputation * _cfg.Career.Stadium.MerchPerReputation[level];

        private void ShopMonth(DateTime date)
        {
            foreach (KeyValuePair<int, StadiumState> pair in Data.Stadiums)
            {
                long sales = ShopSales(pair.Key, pair.Value.ShopLevel);
                if (sales > 0)
                {
                    Data.Finances[pair.Key].Record(date, FinanceCategory.Merchandise, sales);
                }
            }
        }

        private void SyncShops() =>
            Data.Ops.Blobs[ShopKey] = string.Join(";", new[] { NoShop }.Concat(Data.Stadiums.Where(s => s.Value.ShopLevel > 0).OrderBy(s => s.Key)
                .Select(s => s.Key.ToString(Inv) + "|" + s.Value.ShopLevel.ToString(Inv))));

        private void RestoreShops()
        {
            if (!Data.Ops.Blobs.ContainsKey(ShopKey))
            {
                KeepOldShops();
                return;
            }

            foreach (string[] f in Records(ShopKey, ShopFields))
            {
                if (Data.Stadiums.TryGetValue(int.Parse(f[0], Inv), out StadiumState s))
                {
                    s.ShopLevel = Math.Max(s.ShopLevel, int.Parse(f[1], Inv));
                }
            }
        }

        // Antes la tienda venía con el nivel 2 de servicios: quien ya lo tenía (o lo estaba pagando) la conserva y sigue cobrando lo mismo.
        private void KeepOldShops()
        {
            int old = _cfg.Career.Stadium.ShopFromOldServices;
            foreach (StadiumState s in Data.Stadiums.Values)
            {
                if (Math.Max(s.ServicesLevel, s.ActiveWork(RemodelCategory.Services)?.Tier ?? 0) >= old)
                {
                    s.ShopLevel = Math.Max(s.ShopLevel, old);
                }
            }

            SyncShops();
        }
    }
}

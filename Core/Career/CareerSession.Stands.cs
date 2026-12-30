using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Football.Core.Data;
using Football.Core.Management;

namespace Football.Core.Career
{
    // Tribunas del estadio, una por una (D-347): cuántas bandejas tiene cada una, cuántas se pueden agregar y el plan de obra. Lo construido y el plan en marcha se guardan en
    // OperationsState.Blobs ("stands.built" y "stands.plan": club|enfrente|cámara|izquierda|derecha|lugares) y viajan por los dos formatos de guardado sin cambiar su esquema.
    public sealed partial class CareerSession
    {
        private const string BuiltKey = "stands.built", StandPlanKey = "stands.plan";
        private const int StandFields = 2 + StandBuild.Sides;

        /// <summary>Estilo del estadio del club del usuario.</summary>
        public StadiumStyle UserStadiumStyle => _cfg.Stadiums.Of(Data.Club(Data.UserClubId).Name);

        /// <summary>Medida de las tribunas del estadio del usuario, con lo que se construyó.</summary>
        public StandRows UserStands => _cfg.Stadiums.Rows(UserStadiumStyle, UserStadium.ShapeCapacity, UserStadium.Built);

        /// <summary>Ahí no hay tribuna sino platea y palcos: lo que se agrega son pisos de palcos.</summary>
        /// <param name="side">Tribuna.</param>
        public bool IsBoxStand(StandSide side) => StadiumStyles.IsBoxes(UserStadiumStyle, side);

        /// <summary>Bandejas que tiene hoy cada tribuna, por <see cref="StandSide"/>; donde hay palcos, 1 más los pisos agregados.</summary>
        public int[] StandTrays()
        {
            StandRows rows = UserStands;
            return Enumerable.Range(0, StandBuild.Sides).Select(i => IsBoxStand((StandSide)i) ? 1 + UserStadium.Built.Trays[i] : rows.TraysOf((StandSide)i)).ToArray();
        }

        /// <summary>Bandejas que puede tener una tribuna como mucho.</summary>
        /// <param name="side">Tribuna.</param>
        public int MostTraysOf(StandSide side) => IsBoxStand(side) ? 1 + _cfg.Stadiums.MostBoxFloors : _cfg.Stadiums.MostTrays;

        /// <summary>Presupuesto de un plan de tribunas.</summary>
        /// <param name="add">Bandejas nuevas de cada tribuna, por <see cref="StandSide"/>.</param>
        public StandQuote QuoteStands(int[] add) => StadiumRemodelingSystem.QuoteStands(StandTrays(), add, BoxSides(), _cfg.Career.Stadium);

        /// <summary>Contrata un plan de tribunas.</summary>
        /// <param name="add">Bandejas nuevas de cada tribuna, por <see cref="StandSide"/>.</param>
        /// <returns>Resultado.</returns>
        public RemodelResult BuildStands(int[] add)
        {
            int[] most = Enumerable.Range(0, StandBuild.Sides).Select(i => MostTraysOf((StandSide)i)).ToArray();
            RemodelResult result = StadiumRemodelingSystem.ContractStands(UserStadium, Data.Finances[Data.UserClubId], StandTrays(), add, most, BoxSides(), Data.Today, _cfg.Career.Stadium);
            SyncStands();
            return result;
        }

        private bool[] BoxSides() => Enumerable.Range(0, StandBuild.Sides).Select(i => IsBoxStand((StandSide)i)).ToArray();

        private static string StandText(int club, int[] trays, int seats) =>
            string.Join("|", new[] { club }.Concat(trays).Concat(new[] { seats }).Select(n => n.ToString(CultureInfo.InvariantCulture)));

        private void SyncStands()
        {
            Data.Ops.Blobs[BuiltKey] = string.Join(";", Data.Stadiums.Where(s => s.Value.Built.Total > 0).OrderBy(s => s.Key)
                .Select(s => StandText(s.Key, s.Value.Built.Trays, s.Value.Built.Seats)));
            Data.Ops.Blobs[StandPlanKey] = string.Join(";", Data.Stadiums.Where(s => s.Value.ActiveWork(RemodelCategory.Stands)?.Plan != null).OrderBy(s => s.Key)
                .Select(s => StandText(s.Key, s.Value.ActiveWork(RemodelCategory.Stands).Plan, s.Value.ActiveWork(RemodelCategory.Stands).Seats)));
        }

        private void RestoreStands()
        {
            foreach (string[] f in Records(BuiltKey, StandFields))
            {
                if (Data.Stadiums.TryGetValue(int.Parse(f[0], Inv), out StadiumState s) && s.Built.Total == 0)
                {
                    s.Built.Add(TraysIn(f), int.Parse(f[StandFields - 1], Inv));
                }
            }

            foreach (string[] f in Records(StandPlanKey, StandFields))
            {
                RemodelWork work = Data.Stadiums.TryGetValue(int.Parse(f[0], Inv), out StadiumState s) ? s.ActiveWork(RemodelCategory.Stands) : null;
                if (work != null)
                {
                    work.Plan = TraysIn(f);
                    work.Seats = int.Parse(f[StandFields - 1], Inv);
                }
            }
        }

        private static int[] TraysIn(IReadOnlyList<string> fields) => fields.Skip(1).Take(StandBuild.Sides).Select(x => int.Parse(x, Inv)).ToArray();
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Football.Core.Domain;

namespace Football.Core.Career
{
    // Datos de los eventos inesperados y de los sponsors. Son clases con campos públicos y cadenas para los tipos (JSON simple): Unity las lee con JsonUtility
    // y las pruebas con System.Text.Json (el núcleo no trae lector de JSON). Los textos NO van acá: salen de los archivos de idiomas por clave.

    /// <summary>Prioridad de un evento o de un desafío.</summary>
    public enum OpsPriority
    {
        /// <summary>Baja.</summary>
        Low,
        /// <summary>Alta.</summary>
        High,
        /// <summary>Crítica.</summary>
        Critical
    }

    /// <summary>Cuándo se evalúa un desafío de sponsor.</summary>
    public enum ChallengeTiming
    {
        /// <summary>Al terminar el primer torneo (Apertura y su fase final).</summary>
        MidSeason,
        /// <summary>Al cerrar la temporada.</summary>
        EndOfSeason,
        /// <summary>Después de cada partido: si el límite se rompe, se rescinde en el acto.</summary>
        ImmediateOnFail
    }

    /// <summary>Qué mide un desafío de sponsor.</summary>
    public enum ChallengeKind
    {
        /// <summary>Tarjetas rojas de la temporada: máximo permitido.</summary>
        RedCardsMax,
        /// <summary>Victorias de local en la liga: mínimo.</summary>
        HomeWinsMin,
        /// <summary>No terminar entre los últimos N de la tabla anual.</summary>
        AvoidBottom,
        /// <summary>Terminar en la tabla anual en el puesto N o mejor.</summary>
        AnnualPositionMax,
        /// <summary>Fracción de minutos que juegan los juveniles: mínimo.</summary>
        YouthMinutesShareMin,
        /// <summary>Clasificar a la fase final de algún torneo.</summary>
        PlayoffQualified,
        /// <summary>Derrotas en clásicos: máximo.</summary>
        ClassicLossesMax,
        /// <summary>Victorias en clásicos: mínimo.</summary>
        ClassicWinsMin,
        /// <summary>Ganar algún título (torneo, Copa o Trofeo de Campeones).</summary>
        TitleWon,
        /// <summary>Llegar a la ronda de la Copa con a lo sumo N cruces (2 = semifinales).</summary>
        CupStageMax
    }

    /// <summary>Qué mide la condición de un evento.</summary>
    public enum EventConditionKind
    {
        /// <summary>Siempre.</summary>
        Always,
        /// <summary>Días que faltan para el próximo partido, entre <c>min</c> y <c>max</c>.</summary>
        DaysToMatch,
        /// <summary>Derrotas seguidas: al menos <c>min</c>.</summary>
        LosingStreak,
        /// <summary>Victorias seguidas: al menos <c>min</c>.</summary>
        WinningStreak,
        /// <summary>Caja actual sobre la del comienzo de la temporada, entre <c>min</c> y <c>max</c>.</summary>
        ClubBudget,
        /// <summary>Clima pronosticado del próximo partido (<c>value</c>: Sunny, Cloudy o Rain) a <c>max</c> días o menos.</summary>
        Weather,
        /// <summary>Moral media del plantel, entre <c>min</c> y <c>max</c>.</summary>
        TeamMorale,
        /// <summary>Lesionados: al menos <c>min</c>.</summary>
        Injuries,
        /// <summary>Historias encadenadas: el evento <c>value</c> ya ocurrió hace entre <c>min</c> y <c>max</c> días (el que sigue de una historia).</summary>
        AfterEvent,
        /// <summary>El próximo partido es un clásico (o derbi, según <c>value</c>: Rivalry, Derby o Classic como mínimo) y falta entre <c>min</c> y <c>max</c> días.</summary>
        RivalMatch
    }

    /// <summary>Condición para que un evento pueda dispararse.</summary>
    [Serializable]
    public sealed class EventCondition
    {
        /// <summary>Tipo (nombre de <see cref="EventConditionKind"/>).</summary>
        public string kind = "Always";
        /// <summary>Mínimo.</summary>
        public float min = float.MinValue;
        /// <summary>Máximo.</summary>
        public float max = float.MaxValue;
        /// <summary>Valor de texto (el clima).</summary>
        public string value = string.Empty;

        /// <summary>Tipo ya interpretado.</summary>
        public EventConditionKind KindEnum => Enum.TryParse(kind, true, out EventConditionKind k) ? k : EventConditionKind.Always;
    }

    /// <summary>Lo que cambia una opción: los tres indicadores y los efectos sobre el jugador, el equipo o la caja.</summary>
    [Serializable]
    public sealed class EventEffect
    {
        /// <summary>Cambio del Respeto del Plantel.</summary>
        public float respect;
        /// <summary>Cambio de la Confianza del Vestuario.</summary>
        public float trust;
        /// <summary>Cambio del Manejo del Club.</summary>
        public float management;
        /// <summary>A quién van los efectos sobre jugadores: <c>PLAYER</c>, <c>PLAYER2</c>, <c>BOTH</c> (los dos) o <c>TEAM</c>.</summary>
        public string target = "PLAYER";
        /// <summary>Cambio de moral de los afectados.</summary>
        public float morale;
        /// <summary>Cambio porcentual de la energía (estado físico) de los afectados antes del próximo partido.</summary>
        public float energyPercent;
        /// <summary>Partidos de suspensión de los afectados.</summary>
        public int suspendMatches;
        /// <summary>Probabilidad (0–1) de que cada afectado se lesione.</summary>
        public float injuryRisk;
        /// <summary>Dinero (en unidades de <see cref="CareerConfig.OpsMoneyScale"/>; negativo = gasto).</summary>
        public long budget;
    }

    /// <summary>Una de las tres decisiones de un evento.</summary>
    [Serializable]
    public sealed class EventOption
    {
        /// <summary>Identificador (parte de la clave del texto).</summary>
        public string id = string.Empty;
        /// <summary>Efectos.</summary>
        public EventEffect effect = new EventEffect();
    }

    /// <summary>Evento inesperado: condiciones, quién protagoniza y tres decisiones.</summary>
    [Serializable]
    public sealed class EventDefinition
    {
        /// <summary>Identificador (textos: <c>event.&lt;id&gt;.title</c>, <c>.desc</c> y <c>.opt.&lt;opción&gt;</c>).</summary>
        public string id = string.Empty;
        /// <summary>Prioridad: LOW, HIGH o CRITICAL.</summary>
        public string priority = "LOW";
        /// <summary>Peso del sorteo.</summary>
        public int weight = 1;
        /// <summary>Días hasta que puede repetirse.</summary>
        public int cooldownDays = 60;
        /// <summary>Máximo de veces por temporada (0 = sin límite).</summary>
        public int maxPerSeason = 1;
        /// <summary>Condiciones (todas deben cumplirse).</summary>
        public List<EventCondition> conditions = new List<EventCondition>();
        /// <summary>Quién es <c>{PLAYER_NAME}</c>: ANY, STARTER, BENCH, YOUTH, LEADER, VETERAN (en edad de retirarse), CAPTAIN (el titular más líder y con más años), TEMPERAMENTAL o AMBITIOUS (vacío = no hay jugador).</summary>
        public string player = string.Empty;
        /// <summary>Si además hay un <c>{PLAYER_2_NAME}</c>.</summary>
        public bool secondPlayer;
        /// <summary>Las decisiones.</summary>
        public List<EventOption> options = new List<EventOption>();

        /// <summary>Prioridad interpretada.</summary>
        public OpsPriority PriorityEnum => ParsePriority(priority);

        /// <summary>Interpreta una prioridad escrita (LOW/BAJA, HIGH/ALTA, CRITICAL/CRITICA).</summary>
        /// <param name="text">Texto.</param>
        public static OpsPriority ParsePriority(string text)
        {
            switch ((text ?? string.Empty).Trim().ToUpperInvariant())
            {
                case "HIGH": case "ALTA": return OpsPriority.High;
                case "CRITICAL": case "CRITICA": case "CRÍTICA": return OpsPriority.Critical;
                default: return OpsPriority.Low;
            }
        }
    }

    /// <summary>Un desafío de un sponsor.</summary>
    [Serializable]
    public sealed class SponsorChallenge
    {
        /// <summary>Identificador (texto: <c>sponsor.challenge.&lt;id&gt;</c>).</summary>
        public string id = string.Empty;
        /// <summary>Qué mide (nombre de <see cref="ChallengeKind"/>).</summary>
        public string kind = "RedCardsMax";
        /// <summary>Valor objetivo.</summary>
        public float target;
        /// <summary>Cuándo se evalúa (nombre de <see cref="ChallengeTiming"/>).</summary>
        public string timing = "EndOfSeason";
        /// <summary>Prioridad: LOW, HIGH o CRITICAL.</summary>
        public string priority = "LOW";
        /// <summary>Si es obligatorio: fallarlo rescinde el contrato. Si no, solo se pierde el bono.</summary>
        public bool mandatory = true;

        /// <summary>Tipo interpretado.</summary>
        public ChallengeKind KindEnum => Enum.TryParse(kind, true, out ChallengeKind k) ? k : ChallengeKind.RedCardsMax;

        /// <summary>Momento interpretado.</summary>
        public ChallengeTiming TimingEnum => Enum.TryParse(timing, true, out ChallengeTiming t) ? t : ChallengeTiming.EndOfSeason;

        /// <summary>Prioridad interpretada.</summary>
        public OpsPriority PriorityEnum => EventDefinition.ParsePriority(priority);
    }

    /// <summary>Un sponsor que ofrece firmar a los clubes de su categoría.</summary>
    [Serializable]
    public sealed class SponsorData
    {
        /// <summary>Identificador.</summary>
        public string id = string.Empty;
        /// <summary>Nombre (ficticio).</summary>
        public string name = string.Empty;
        /// <summary>Categoría de club a la que ofrece: 1 barrio, 2 regional, 3 candidato.</summary>
        public int tier = 1;
        /// <summary>Pago por firmar (en unidades de <see cref="CareerConfig.OpsMoneyScale"/>).</summary>
        public long signingFee;
        /// <summary>Bono si se cumplen todos los desafíos (mismas unidades).</summary>
        public long completionBonus;
        /// <summary>Texto que se estampa en el pecho de la camiseta.</summary>
        public string shirtText = string.Empty;
        /// <summary>Puntos de Manejo del Club que se pierden si se rescinde.</summary>
        public int rescissionClubManagementPenalty;
        /// <summary>Desafíos.</summary>
        public List<SponsorChallenge> challenges = new List<SponsorChallenge>();
    }

    /// <summary>Archivo <c>events.json</c>.</summary>
    [Serializable]
    public sealed class EventsFile
    {
        /// <summary>Eventos.</summary>
        public List<EventDefinition> events = new List<EventDefinition>();
    }

    /// <summary>Archivo <c>sponsors.json</c>.</summary>
    [Serializable]
    public sealed class SponsorsFile
    {
        /// <summary>Sponsors.</summary>
        public List<SponsorData> sponsors = new List<SponsorData>();
    }

    /// <summary>Contenido de la carrera que viene de archivos de datos (eventos y sponsors).</summary>
    public sealed class CareerContent
    {
        /// <summary>Eventos inesperados.</summary>
        public List<EventDefinition> Events = new List<EventDefinition>();
        /// <summary>Sponsors.</summary>
        public List<SponsorData> Sponsors = new List<SponsorData>();
    }

    /// <summary>Estado de un contrato de sponsor.</summary>
    public enum ContractStatus
    {
        /// <summary>Vigente.</summary>
        Active,
        /// <summary>Cumplido: se cobró el bono.</summary>
        Completed,
        /// <summary>Rescindido por incumplimiento.</summary>
        Rescinded,
        /// <summary>Terminó sin cumplirse todos los desafíos (solo había desafíos no obligatorios fallados): sin bono.</summary>
        Expired
    }

    /// <summary>Contrato firmado con un sponsor en una temporada.</summary>
    public sealed class SponsorContract
    {
        /// <summary>Sponsor.</summary>
        public string SponsorId = string.Empty;
        /// <summary>Temporada (año).</summary>
        public int Season;
        /// <summary>Estado.</summary>
        public ContractStatus Status;
        /// <summary>Texto en el pecho de la camiseta (vacío si se rescindió).</summary>
        public string ShirtText = string.Empty;
        /// <summary>Resultado de cada desafío por posición: 0 pendiente, 1 cumplido, 2 fallado.</summary>
        public List<int> ChallengeStates = new List<int>();
        /// <summary>El tramo de mitad de temporada ya se evaluó.</summary>
        public bool MidEvaluated;
    }

    /// <summary>Aviso de un contrato rescindido, para mostrarlo en un popup crítico.</summary>
    public sealed class RescissionNotice
    {
        /// <summary>Nombre del sponsor.</summary>
        public string SponsorName = string.Empty;
        /// <summary>Desafío que se incumplió.</summary>
        public string ChallengeId = string.Empty;
        /// <summary>Bono que se pierde.</summary>
        public long LostBonus;
        /// <summary>Puntos de Manejo del Club que se restan.</summary>
        public int Penalty;
    }

    /// <summary>
    /// Estado de los eventos, los tres indicadores de gestión y el sponsor de la carrera (lo que se guarda). Se guarda como un texto de líneas <c>clave=valor</c>
    /// (<see cref="Serialize"/>), igual en el archivo binario y en SQL.
    /// </summary>
    public sealed class OperationsState
    {
        /// <summary>Respeto del Plantel (0–100): autoridad y disciplina.</summary>
        public float Respect = 50f;
        /// <summary>Confianza del Vestuario (0–100): moral y cercanía.</summary>
        public float Trust = 50f;
        /// <summary>Manejo del Club (0–100): criterio profesional, cuidado de la caja y respaldo de la dirigencia.</summary>
        public float Management = 50f;
        /// <summary>Último día en que se disparó un evento.</summary>
        public DateTime LastEventDate = DateTime.MinValue;
        /// <summary>Último día de cada evento (para el enfriamiento).</summary>
        public Dictionary<string, DateTime> EventLastDate = new Dictionary<string, DateTime>();
        /// <summary>Veces que se disparó cada evento en la temporada.</summary>
        public Dictionary<string, int> EventCountThisSeason = new Dictionary<string, int>();
        /// <summary>Evento esperando respuesta del usuario (vacío si no hay).</summary>
        public string PendingEventId = string.Empty;
        /// <summary>Primer jugador del evento pendiente (0 = ninguno).</summary>
        public int PendingPlayer1;
        /// <summary>Segundo jugador del evento pendiente (0 = ninguno).</summary>
        public int PendingPlayer2;
        /// <summary>Contrato de la temporada (null si no hay).</summary>
        public SponsorContract Contract;
        /// <summary>Última temporada en la que el usuario decidió no firmar con nadie.</summary>
        public int DeclinedSeason;
        /// <summary>Tarjetas rojas del club del usuario en la temporada.</summary>
        public int SeasonRedCards;
        /// <summary>Contrato rescindido que todavía no se mostró.</summary>
        public RescissionNotice PendingRescission;
        /// <summary>Jugadores que ya se retiraron: no vuelven a figurar como libres ni a firmar.</summary>
        public readonly HashSet<int> Retired = new HashSet<int>();
        /// <summary>Orden de los pateadores de penales del usuario (ids de jugador): los cinco primeros son los designados y el resto el orden de la muerte súbita. Vacío = automático.</summary>
        public readonly List<int> PenaltyOrder = new List<int>();

        private static readonly string[] TakerKeys = { "penorder", "fkorder", "coorder" }; // en el orden de TakerDuty

        /// <summary>Orden de pateadores de tiros libres elegido por el usuario (vacío = automático).</summary>
        public readonly List<int> FreeKickOrder = new List<int>();

        /// <summary>Orden de pateadores de córners elegido por el usuario (vacío = automático).</summary>
        public readonly List<int> CornerOrder = new List<int>();

        /// <summary>Orden elegido para una pelota parada.</summary>
        /// <param name="duty">Pelota parada.</param>
        public List<int> TakerOrder(TakerDuty duty) => duty == TakerDuty.Corners ? CornerOrder : duty == TakerDuty.FreeKicks ? FreeKickOrder : PenaltyOrder;
        /// <summary>Partidos (ids) que llegaron a la prórroga: sus goles incluyen los de los 30 minutos extra.</summary>
        public readonly HashSet<int> ExtraTimeFixtures = new HashSet<int>();
        /// <summary>Estado de la sesión que no vive en tablas propias (ofertas pendientes, ojeadores, ceremonias sin ver, última tanda): una línea de texto por clave.</summary>
        public readonly Dictionary<string, string> Blobs = new Dictionary<string, string>();

        /// <summary>Texto de la camiseta ahora mismo (vacío si no hay sponsor vigente).</summary>
        public string ShirtText => Contract != null && Contract.Status == ContractStatus.Active ? Contract.ShirtText : string.Empty;

        private static string F(float v) => v.ToString("R", CultureInfo.InvariantCulture);

        /// <summary>Convierte el estado a texto.</summary>
        public string Serialize()
        {
            var sb = new StringBuilder();
            sb.Append("scores=").Append(F(Respect)).Append(',').Append(F(Trust)).Append(',').Append(F(Management)).Append('\n');
            sb.Append("last=").Append(LastEventDate.Ticks.ToString(CultureInfo.InvariantCulture)).Append('\n');
            foreach (KeyValuePair<string, DateTime> e in EventLastDate)
            {
                sb.Append("ev=").Append(e.Key).Append(',').Append(e.Value.Ticks.ToString(CultureInfo.InvariantCulture)).Append('\n');
            }

            foreach (KeyValuePair<string, int> e in EventCountThisSeason)
            {
                sb.Append("cnt=").Append(e.Key).Append(',').Append(e.Value.ToString(CultureInfo.InvariantCulture)).Append('\n');
            }

            sb.Append("pending=").Append(PendingEventId).Append(',').Append(PendingPlayer1.ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append(PendingPlayer2.ToString(CultureInfo.InvariantCulture)).Append('\n');
            sb.Append("declined=").Append(DeclinedSeason.ToString(CultureInfo.InvariantCulture)).Append('\n');
            sb.Append("reds=").Append(SeasonRedCards.ToString(CultureInfo.InvariantCulture)).Append('\n');
            for (int i = 0; i < TakerKeys.Length; i++)
            {
                List<int> order = TakerOrder((TakerDuty)i);
                if (order.Count > 0)
                {
                    sb.Append(TakerKeys[i]).Append('=').Append(string.Join(";", order)).Append('\n');
                }
            }

            if (ExtraTimeFixtures.Count > 0)
            {
                sb.Append("extratime=").Append(string.Join(";", ExtraTimeFixtures.OrderBy(i => i))).Append('\n');
            }

            foreach (KeyValuePair<string, string> b in Blobs.OrderBy(k => k.Key, StringComparer.Ordinal))
            {
                if (b.Value.Length > 0)
                {
                    sb.Append("blob.").Append(b.Key).Append('=').Append(b.Value.Replace('\n', ' ')).Append('\n');
                }
            }

            if (Retired.Count > 0)
            {
                sb.Append("retired=").Append(string.Join(";", Retired.OrderBy(i => i))).Append('\n');
            }

            if (Contract != null)
            {
                sb.Append("contract=").Append(Contract.SponsorId).Append(',').Append(Contract.Season.ToString(CultureInfo.InvariantCulture)).Append(',')
                    .Append(((int)Contract.Status).ToString(CultureInfo.InvariantCulture)).Append(',').Append(Contract.MidEvaluated ? '1' : '0').Append(',')
                    .Append(Contract.ShirtText.Replace(',', ' ').Replace('\n', ' ')).Append(',').Append(string.Join(";", Contract.ChallengeStates)).Append('\n');
            }

            if (PendingRescission != null)
            {
                sb.Append("rescission=").Append(PendingRescission.SponsorName.Replace(',', ' ')).Append(',').Append(PendingRescission.ChallengeId).Append(',')
                    .Append(PendingRescission.LostBonus.ToString(CultureInfo.InvariantCulture)).Append(',').Append(PendingRescission.Penalty.ToString(CultureInfo.InvariantCulture)).Append('\n');
            }

            return sb.ToString();
        }

        /// <summary>Lee un estado de texto (uno vacío o dañado da el estado inicial).</summary>
        /// <param name="text">Texto de <see cref="Serialize"/>.</param>
        public static OperationsState Parse(string text)
        {
            var s = new OperationsState();
            if (string.IsNullOrWhiteSpace(text))
            {
                return s;
            }

            foreach (string raw in text.Split('\n'))
            {
                int eq = raw.IndexOf('=');
                if (eq <= 0)
                {
                    continue;
                }

                string key = raw.Substring(0, eq), value = raw.Substring(eq + 1);
                if (key.StartsWith("blob.", StringComparison.Ordinal))
                {
                    s.Blobs[key.Substring(5)] = value;
                    continue;
                }

                string[] p = value.Split(',');
                try
                {
                    switch (key)
                    {
                        case "scores": s.Respect = Pf(p[0]); s.Trust = Pf(p[1]); s.Management = Pf(p[2]); break;
                        case "last": s.LastEventDate = new DateTime(Pl(value)); break;
                        case "ev": s.EventLastDate[p[0]] = new DateTime(Pl(p[1])); break;
                        case "cnt": s.EventCountThisSeason[p[0]] = (int)Pl(p[1]); break;
                        case "pending": s.PendingEventId = p[0]; s.PendingPlayer1 = (int)Pl(p[1]); s.PendingPlayer2 = (int)Pl(p[2]); break;
                        case "declined": s.DeclinedSeason = (int)Pl(value); break;
                        case "reds": s.SeasonRedCards = (int)Pl(value); break;
                        case "penorder":
                        case "fkorder":
                        case "coorder":
                            foreach (string id in value.Split(';'))
                            {
                                if (id.Length > 0)
                                {
                                    s.TakerOrder((TakerDuty)Array.IndexOf(TakerKeys, key)).Add((int)Pl(id));
                                }
                            }

                            break;
                        case "extratime":
                            foreach (string id in value.Split(';'))
                            {
                                if (id.Length > 0)
                                {
                                    s.ExtraTimeFixtures.Add((int)Pl(id));
                                }
                            }

                            break;
                        case "retired":
                            foreach (string id in value.Split(';'))
                            {
                                if (id.Length > 0)
                                {
                                    s.Retired.Add((int)Pl(id));
                                }
                            }

                            break;
                        case "contract":
                            s.Contract = new SponsorContract
                            {
                                SponsorId = p[0], Season = (int)Pl(p[1]), Status = (ContractStatus)(int)Pl(p[2]), MidEvaluated = p[3] == "1", ShirtText = p[4]
                            };
                            foreach (string st in p[5].Split(';'))
                            {
                                if (st.Length > 0)
                                {
                                    s.Contract.ChallengeStates.Add((int)Pl(st));
                                }
                            }

                            break;
                        case "rescission":
                            s.PendingRescission = new RescissionNotice { SponsorName = p[0], ChallengeId = p[1], LostBonus = Pl(p[2]), Penalty = (int)Pl(p[3]) };
                            break;
                    }
                }
                catch (Exception e) when (e is FormatException || e is IndexOutOfRangeException || e is ArgumentOutOfRangeException)
                {
                    // una línea dañada no impide cargar la partida
                }
            }

            return s;
        }

        private static float Pf(string v) => float.Parse(v, CultureInfo.InvariantCulture);

        private static long Pl(string v) => long.Parse(v, CultureInfo.InvariantCulture);
    }
}

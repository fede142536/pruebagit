using System;
using System.IO;
using System.Text;
using Football.Core.Data;
using Football.Core.Domain;

namespace Football.Core.MatchCore
{
    /// <summary>De dónde salió un partido a medias.</summary>
    public enum BookmarkMode : byte
    {
        /// <summary>Amistoso de once.</summary>
        Friendly,
        /// <summary>Cancha cerrada, tres contra tres.</summary>
        Indoor,
        /// <summary>Partido del día del modo carrera.</summary>
        Career,
        /// <summary>Partido del día del torneo.</summary>
        Tournament
    }

    /// <summary>
    /// Partido a medias: todo lo que hace falta para armarlo otra vez igual (semilla, equipos y ajustes) más la <see cref="MatchTape"/> con lo que se jugó.
    /// El lado 0 es siempre el de la persona. Lleva también una foto (<see cref="MatchEngine.TakePicture"/>) para seguirlo aunque el juego se haya actualizado.
    /// </summary>
    public sealed class MatchBookmark
    {
        private const int Magic = 0x4D504650;      // «PFPM»
        private const int Version = 8, DirectPenaltiesSince = 8, FirstVersion = 1, PictureSince = 2, TakersSince = 3, EliteSince = 4, ConditionsSince = 5, StandsSince = 6, CareSince = 7; // la 1 no tenía foto ni hora; la 2, pateadores elegidos; la 3, puntos de élite; la 4, árbitro, césped ni altura; la 5, las tribunas una por una; la 6, los segundos de cada tiempo ni la pintura del estadio: se siguen leyendo
        private const ulong NextSeed = 6364136223846793005UL;
        private const int MaxPlayers = 64, MaxTape = 1 << 24;   // más que esto es un archivo dañado

        /// <summary>Modo.</summary>
        public BookmarkMode Mode;
        /// <summary>Ranura de la carrera (0 fuera de la carrera).</summary>
        public int Slot;
        /// <summary>Partido del calendario (identificador, 0 en los amistosos).</summary>
        public int FixtureId;
        /// <summary>Día del partido en la carrera (<see cref="DateTime.Ticks"/>).</summary>
        public long Date;
        /// <summary>La persona solo mira.</summary>
        public bool Spectate;
        /// <summary>Eliminatoria: hay prórroga y penales.</summary>
        public bool Knockout;
        /// <summary>El empate se define por penales al terminar el tiempo reglamentario.</summary>
        public bool DirectPenalties;
        /// <summary>El equipo de la persona es el dueño de casa.</summary>
        public bool UserIsHome = true;
        /// <summary>Ventaja que trae de la ida.</summary>
        public int AggregateLead;
        /// <summary>Pateadores de la tanda, o null.</summary>
        public int[] ShootoutOrder;
        /// <summary>Dificultad.</summary>
        public int Difficulty;
        /// <summary>Minutos reales por tiempo.</summary>
        public int HalfMinutes;
        /// <summary>Segundos reales por tiempo a los que corre el motor. Los partidos guardados antes de D-355 corrían siempre a <see cref="OldHalfSeconds"/>, más rápido o más lento.</summary>
        public float HalfSeconds = OldHalfSeconds;
        /// <summary>Lo que duraba un tiempo del motor antes de D-355.</summary>
        public const float OldHalfSeconds = 180f;
        /// <summary>Semilla del partido.</summary>
        public ulong Seed;
        /// <summary>Clima.</summary>
        public MatchWeather Weather;
        /// <summary>Árbitro, VAR, césped y altura.</summary>
        public MatchConditions Conditions = new MatchConditions();
        /// <summary>Ocupación del estadio (0–1).</summary>
        public float Attendance;
        /// <summary>Nombre del estadio.</summary>
        public string Stadium;
        /// <summary>Anillos de tribuna.</summary>
        public int Tiers;
        /// <summary>Hay una tribuna en obra.</summary>
        public bool StandsWork;
        /// <summary>Capacidad del estadio (0 = la que se deduce de los anillos).</summary>
        public int Capacity;
        /// <summary>Bandejas construidas en la carrera (vacío si no hay).</summary>
        public StandBuild Built = new StandBuild();
        /// <summary>Pintura, colores y tribunas de pie.</summary>
        public StandPaint Paint = new StandPaint();
        /// <summary>Tribunas en obra: un bit por <see cref="StandSide"/>.</summary>
        public int WorkSides;
        /// <summary>Camisetas elegidas de cada lado, como las guarda la presentación.</summary>
        public readonly string[] Kits = { string.Empty, string.Empty };
        /// <summary>Club de cada lado (nombre en el archivo de equipos).</summary>
        public readonly string[] Clubs = { string.Empty, string.Empty };
        /// <summary>Equipos tal como salieron a la cancha.</summary>
        public readonly MatchTeamSetup[] Teams = new MatchTeamSetup[2];

        /// <summary>Goles de cada lado al guardar (para contar cómo iba).</summary>
        public readonly int[] Goals = new int[2];
        /// <summary>Minuto al guardar.</summary>
        public int Minute;
        /// <summary>Pasos jugados (<see cref="MatchTape.Ticks"/>).</summary>
        public int Ticks;
        /// <summary>Estado del motor al guardar (<see cref="MatchEngine.StateHash"/>).</summary>
        public ulong Hash;
        /// <summary>Grabación (<see cref="MatchTape.ToArray"/>).</summary>
        public byte[] Tape = new byte[0];
        /// <summary>Foto del partido al guardar, para cuando la repetición ya no da lo mismo; null si lo guardó una versión sin fotos.</summary>
        public byte[] Picture;
        /// <summary>Foto desde la que arranca la cinta (el partido ya pasó por una actualización), o null si arranca del comienzo.</summary>
        public byte[] Base;
        /// <summary>Cuándo se guardó (<see cref="DateTime.Ticks"/>, hora universal; 0 = no se sabe).</summary>
        public long SavedAt;

        /// <summary>Anota por dónde va el partido.</summary>
        /// <param name="engine">Motor.</param>
        /// <param name="tape">Su cinta.</param>
        public void Mark(MatchEngine engine, MatchTape tape)
        {
            Goals[0] = engine.Teams[0].Stats.Goals;
            Goals[1] = engine.Teams[1].Stats.Goals;
            Minute = (int)engine.Minute;
            Ticks = tape.Ticks;
            Hash = engine.StateHash();
            Tape = tape.ToArray();
            Picture = engine.TakePicture();
        }

        /// <summary>
        /// Arma el partido y lo deja donde quedó. Primero repite la cinta, que da el mismo instante; si el juego se actualizó y sale otro partido, sigue
        /// desde la foto: mismo minuto, resultado, jugadores y estadísticas, con la pelota parada.
        /// </summary>
        /// <param name="create">Crea el motor sin avanzar, con los equipos y ajustes del partido y la semilla que recibe.</param>
        /// <param name="engine">Motor listo para seguir, o null.</param>
        /// <param name="exact">Quedó en el mismo instante (falso = sigue desde la foto).</param>
        /// <returns>La cinta para seguir grabando, o null si el archivo está dañado.</returns>
        public MatchTape Resume(Func<ulong, MatchEngine> create, out MatchEngine engine, out bool exact)
        {
            exact = true;
            engine = create(Seed);
            if (Base == null || engine.RestorePicture(Base))
            {
                MatchTape same = MatchTape.Replay(engine, Tape, Ticks, Hash);
                if (same != null)
                {
                    return same;
                }
            }

            exact = false;
            ulong seed = unchecked(Seed * NextSeed + (ulong)Ticks + 1UL); // si no, el azar de lo que falta repetiría el del comienzo
            engine = create(seed);
            if (Picture == null)
            {
                engine.RestoreScore(Minute, Goals, Tape);
            }
            else if (!engine.RestorePicture(Picture))
            {
                engine = null;
                return null;
            }

            // Desde acá empieza otra cinta. Hasta que se vuelva a guardar vale el archivo anterior, que da este mismo punto.
            Base = Picture = engine.TakePicture();
            Seed = seed;
            Tape = new byte[0];
            Ticks = 0;
            engine = create(seed);
            if (!engine.RestorePicture(Base))
            {
                engine = null;
                return null;
            }

            Hash = engine.StateHash();
            return new MatchTape(engine);
        }

        /// <summary>Es el partido de la carrera (o el torneo) de esa ranura, ese día y ese cruce.</summary>
        /// <param name="tournament">Modo Torneo.</param>
        /// <param name="slot">Ranura.</param>
        /// <param name="fixtureId">Partido.</param>
        /// <param name="date">Día.</param>
        public bool IsFor(bool tournament, int slot, int fixtureId, DateTime date) =>
            IsOfSave(tournament, slot) && FixtureId == fixtureId && Date == date.Ticks;

        /// <summary>Pertenece a esa partida guardada, sea cual sea el día.</summary>
        /// <param name="tournament">Modo Torneo.</param>
        /// <param name="slot">Ranura.</param>
        public bool IsOfSave(bool tournament, int slot) => tournament ? Mode == BookmarkMode.Tournament : Mode == BookmarkMode.Career && Slot == slot;

        /// <summary>Contenido para guardar en un archivo.</summary>
        public byte[] ToBytes()
        {
            using (var stream = new MemoryStream(Tape.Length + 8192))
            using (var w = new BinaryWriter(stream, Encoding.UTF8))
            {
                w.Write(Magic);
                w.Write(Version);
                w.Write((byte)Mode);
                w.Write(Slot);
                w.Write(FixtureId);
                w.Write(Date);
                w.Write(Spectate);
                w.Write(Knockout);
                w.Write(UserIsHome);
                w.Write(AggregateLead);
                w.Write(ShootoutOrder == null ? -1 : ShootoutOrder.Length);
                for (int i = 0; ShootoutOrder != null && i < ShootoutOrder.Length; i++)
                {
                    w.Write(ShootoutOrder[i]);
                }

                w.Write(Difficulty);
                w.Write(HalfMinutes);
                w.Write(Seed);
                w.Write((byte)Weather);
                w.Write(Attendance);
                w.Write(Stadium ?? string.Empty);
                w.Write(Tiers);
                w.Write(StandsWork);
                for (int t = 0; t < 2; t++)
                {
                    w.Write(Kits[t] ?? string.Empty);
                    w.Write(Clubs[t] ?? string.Empty);
                    w.Write(Goals[t]);
                    WriteTeam(w, Teams[t]);
                }

                w.Write(Minute);
                w.Write(Ticks);
                w.Write(Hash);
                w.Write(Tape.Length);
                w.Write(Tape);
                WriteBlock(w, Picture);
                WriteBlock(w, Base);
                w.Write(SavedAt);
                for (int t = 0; t < 2; t++)
                {
                    MatchEngine.WriteTakers(w, Teams[t].Takers);
                }

                for (int t = 0; t < 2; t++)
                {
                    WriteElite(w, Teams[t].Players);
                    WriteElite(w, Teams[t].Bench);
                }

                w.Write(Conditions.Referee ?? string.Empty);
                w.Write((byte)Conditions.Style);
                w.Write(Conditions.FoulScale);
                w.Write(Conditions.CardScale);
                w.Write(Conditions.HomeBias);
                w.Write(Conditions.Var);
                w.Write(Conditions.PitchWear);
                w.Write(Conditions.Altitude);
                w.Write(Teams[0].StaminaDrain);
                w.Write(Teams[1].StaminaDrain);
                w.Write(Capacity);
                w.Write(WorkSides);
                w.Write(Built.Seats);
                for (int i = 0; i < StandBuild.Sides; i++)
                {
                    w.Write((byte)Built.Trays[i]);
                }

                w.Write(HalfSeconds);
                w.Write(Paint.Wall ?? string.Empty);
                w.Write(Paint.Seats ?? string.Empty);
                w.Write(Paint.Accent ?? string.Empty);
                w.Write(Paint.Upkeep);
                w.Write(Paint.Standing);
                w.Write(DirectPenalties);

                w.Flush();
                return stream.ToArray();
            }
        }

        /// <summary>Lee un partido a medias.</summary>
        /// <param name="bytes">Contenido del archivo.</param>
        /// <returns>El partido, o null si el archivo está dañado o es de otra versión.</returns>
        public static MatchBookmark FromBytes(byte[] bytes)
        {
            try
            {
                using (var r = new BinaryReader(new MemoryStream(bytes ?? new byte[0]), Encoding.UTF8))
                {
                    if (r.ReadInt32() != Magic)
                    {
                        return null;
                    }

                    int version = r.ReadInt32();
                    if (version < FirstVersion || version > Version)
                    {
                        return null;
                    }

                    var b = new MatchBookmark
                    {
                        Mode = (BookmarkMode)r.ReadByte(), Slot = r.ReadInt32(), FixtureId = r.ReadInt32(), Date = r.ReadInt64(),
                        Spectate = r.ReadBoolean(), Knockout = r.ReadBoolean(), UserIsHome = r.ReadBoolean(), AggregateLead = r.ReadInt32()
                    };
                    int order = Count(r.ReadInt32(), MaxPlayers);
                    b.ShootoutOrder = order < 0 ? null : new int[order];
                    for (int i = 0; i < order; i++)
                    {
                        b.ShootoutOrder[i] = r.ReadInt32();
                    }

                    b.Difficulty = r.ReadInt32();
                    b.HalfMinutes = r.ReadInt32();
                    b.Seed = r.ReadUInt64();
                    b.Weather = (MatchWeather)r.ReadByte();
                    b.Attendance = r.ReadSingle();
                    b.Stadium = r.ReadString();
                    b.Tiers = r.ReadInt32();
                    b.StandsWork = r.ReadBoolean();
                    for (int t = 0; t < 2; t++)
                    {
                        b.Kits[t] = r.ReadString();
                        b.Clubs[t] = r.ReadString();
                        b.Goals[t] = r.ReadInt32();
                        b.Teams[t] = ReadTeam(r);
                    }

                    b.Minute = r.ReadInt32();
                    b.Ticks = r.ReadInt32();
                    b.Hash = r.ReadUInt64();
                    int length = Count(r.ReadInt32(), MaxTape);
                    b.Tape = r.ReadBytes(length);
                    if (version >= PictureSince)
                    {
                        b.Picture = ReadBlock(r);
                        b.Base = ReadBlock(r);
                        b.SavedAt = r.ReadInt64();
                    }

                    for (int t = 0; version >= TakersSince && t < 2; t++)
                    {
                        b.Teams[t].Takers = MatchEngine.ReadTakers(r);
                    }

                    for (int t = 0; version >= EliteSince && t < 2; t++)
                    {
                        ReadElite(r, b.Teams[t].Players);
                        ReadElite(r, b.Teams[t].Bench);
                    }

                    if (version >= ConditionsSince)
                    {
                        b.Conditions = new MatchConditions
                        {
                            Referee = r.ReadString(), Style = (RefereeStyle)r.ReadByte(), FoulScale = r.ReadSingle(), CardScale = r.ReadSingle(),
                            HomeBias = r.ReadSingle(), Var = r.ReadBoolean(), PitchWear = r.ReadSingle(), Altitude = r.ReadSingle()
                        };
                        b.Teams[0].StaminaDrain = r.ReadSingle();
                        b.Teams[1].StaminaDrain = r.ReadSingle();
                    }

                    if (version >= StandsSince)
                    {
                        b.Capacity = r.ReadInt32();
                        b.WorkSides = r.ReadInt32();
                        b.Built.Seats = r.ReadInt32();
                        for (int i = 0; i < StandBuild.Sides; i++)
                        {
                            b.Built.Trays[i] = r.ReadByte();
                        }
                    }

                    if (version >= CareSince)
                    {
                        b.HalfSeconds = r.ReadSingle();
                        b.Paint = new StandPaint { Wall = r.ReadString(), Seats = r.ReadString(), Accent = r.ReadString(), Upkeep = r.ReadSingle(), Standing = r.ReadInt32() };
                    }

                    if (version >= DirectPenaltiesSince) b.DirectPenalties = r.ReadBoolean();

                    return b.Tape.Length == length ? b : null;
                }
            }
            catch (Exception e) when (e is IOException || e is ArgumentException || e is InvalidDataException || e is FormatException)
            {
                return null;
            }
        }

        private static void WriteBlock(BinaryWriter w, byte[] block)
        {
            w.Write(block == null ? -1 : block.Length);
            if (block != null)
            {
                w.Write(block);
            }
        }

        private static byte[] ReadBlock(BinaryReader r)
        {
            int length = Count(r.ReadInt32(), MaxTape);
            if (length < 0)
            {
                return null;
            }

            byte[] block = r.ReadBytes(length);
            return block.Length == length ? block : throw new InvalidDataException("Archivo cortado.");
        }

        private static int Count(int value, int most) => value <= most ? value : throw new InvalidDataException("Cantidad inválida.");

        private static void WriteTeam(BinaryWriter w, MatchTeamSetup t)
        {
            w.Write(t.Name ?? string.Empty);
            w.Write(t.Formation.Name);
            w.Write(t.DefensiveFormation == null ? string.Empty : t.DefensiveFormation.Name);
            MatchEngine.WriteStyle(w, t.Style);
            w.Write((int)t.Corners);
            w.Write((int)t.FreeKicks);
            w.Write((int)t.Marking);
            w.Write(t.SetPieceSpecialist);
            w.Write((int)t.Rivalry);
            w.Write(t.HomeSupport);
            w.Write(t.Duties == null ? -1 : t.Duties.Length);
            for (int i = 0; t.Duties != null && i < t.Duties.Length; i++)
            {
                w.Write((int)t.Duties[i]);
            }

            WritePlayers(w, t.Players);
            WritePlayers(w, t.Bench);
        }

        private static void WritePlayers(BinaryWriter w, PlayerMatchView[] players)
        {
            w.Write(players == null ? -1 : players.Length);
            for (int i = 0; players != null && i < players.Length; i++)
            {
                PlayerMatchView p = players[i];
                w.Write(p.Id);
                w.Write(p.Name ?? string.Empty);
                w.Write(p.Number);
                w.Write((int)p.Role);
                w.Write(p.Form);
                w.Write(p.Morale);
                w.Write(p.Fitness);
                foreach (AttributeId id in AttributeSet.All)
                {
                    w.Write((byte)p.Attributes[id]);
                }
            }
        }

        private static void WriteElite(BinaryWriter w, PlayerMatchView[] players)
        {
            for (int i = 0; players != null && i < players.Length; i++)
            {
                w.Write((byte)players[i].Attributes.Elite);
            }
        }

        private static void ReadElite(BinaryReader r, PlayerMatchView[] players)
        {
            for (int i = 0; players != null && i < players.Length; i++)
            {
                players[i].Attributes.Elite = r.ReadByte();
            }
        }

        private static MatchTeamSetup ReadTeam(BinaryReader r)
        {
            var t = new MatchTeamSetup
            {
                Name = r.ReadString(), Formation = Formations.Find(r.ReadString()) ?? throw new InvalidDataException("Formación desconocida."),
                DefensiveFormation = Formations.Find(r.ReadString()),
                Style = MatchEngine.ReadStyle(r),
                Corners = (CornerRoutine)r.ReadInt32(), FreeKicks = (FreeKickRoutine)r.ReadInt32(), Marking = (SetPieceMarking)r.ReadInt32(), SetPieceSpecialist = r.ReadBoolean(),
                Rivalry = (RivalryLevel)r.ReadInt32(), HomeSupport = r.ReadSingle()
            };
            int duties = Count(r.ReadInt32(), MaxPlayers);
            t.Duties = duties < 0 ? null : new PlayerDuty[duties];
            for (int i = 0; i < duties; i++)
            {
                t.Duties[i] = (PlayerDuty)r.ReadInt32();
            }

            t.Players = ReadPlayers(r) ?? throw new InvalidDataException("Equipo sin jugadores.");
            t.Bench = ReadPlayers(r);
            return t;
        }

        private static PlayerMatchView[] ReadPlayers(BinaryReader r)
        {
            int count = Count(r.ReadInt32(), MaxPlayers);
            if (count < 0)
            {
                return null;
            }

            var players = new PlayerMatchView[count];
            for (int i = 0; i < count; i++)
            {
                var p = new PlayerMatchView
                {
                    Id = r.ReadInt32(), Name = r.ReadString(), Number = r.ReadInt32(), Role = (Position)r.ReadInt32(),
                    Form = r.ReadSingle(), Morale = r.ReadSingle(), Fitness = r.ReadSingle()
                };
                foreach (AttributeId id in AttributeSet.All)
                {
                    p.Attributes[id] = r.ReadByte();
                }

                players[i] = p;
            }

            return players;
        }
    }
}

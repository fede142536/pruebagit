using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.MatchCore
{
    /// <summary>
    /// Foto del partido: cómo va (reloj, goles, tarjetas, cambios, cansancio, táctica, estadísticas), sin los detalles del instante. Repetir la cinta
    /// (<see cref="MatchTape"/>) deja el partido exacto, pero solo si el motor es el mismo: con cualquier cambio del juego sale otro partido. La foto se
    /// puede poner en un motor nuevo, así que una actualización ya no pierde el partido a medias: sigue desde el mismo minuto, con la pelota parada.
    /// </summary>
    public sealed partial class MatchEngine
    {
        private const int PictureVersion = 7;      // si se agrega un dato: subir la versión y leerlo solo cuando esté
        private const int MaxPictureItems = 4096;  // más que esto es un archivo dañado
        private const float LegacyTiredness = 0.35f; // cansancio de quien jugó 90 minutos, para los partidos guardados sin foto

        private enum ResumePoint : byte { SetPiece, HalfTime, Finished }

        /// <summary>Saca la foto del partido.</summary>
        public byte[] TakePicture()
        {
            using (var stream = new MemoryStream(4096))
            using (var w = new BinaryWriter(stream, Encoding.UTF8))
            {
                w.Write(PictureVersion);
                w.Write(Half);
                w.Write(HalfElapsed);
                w.Write(LostTotal());
                w.Write(_addedDecided);
                w.Write(_addedMinutes);
                w.Write(FirstHalfAdded);
                w.Write(SecondHalfAdded);
                w.Write(ExtraTimePlayed);
                w.Write((byte)(Phase == MatchPhase.Finished || _shootout != null ? ResumePoint.Finished : AwaitingSecondHalf ? ResumePoint.HalfTime : ResumePoint.SetPiece));
                Restart restart = RestartFromHere();
                w.Write((byte)FirstKickoff);
                w.Write(FirstDirection > 0f);
                w.Write((byte)restart.Kind);
                w.Write(restart.Team);
                Write(w, restart.Position);
                w.Write(restart.Indirect);
                w.Write(restart.Offside);
                for (int i = 0; i < _lost.Length; i++)
                {
                    w.Write(_lost[i]);
                }

                for (int t = 0; t < 2; t++)
                {
                    WriteTeam(w, Teams[t]);
                }

                Write(w, Players, (b, p) => b.Write(p.ManMark == null ? -1 : p.ManMark.Index));
                for (int t = 0; t < 2; t++)
                {
                    WriteTakers(w, Teams[t].Takers);
                    WriteStyle(w, Teams[t].BaseStyle);
                }

                w.Write(Events.Count);
                for (int i = 0; i < Events.Count; i++)
                {
                    WriteEvent(w, Events[i]);
                }

                w.Write(_shotCount);
                for (int i = 0; i < _shotCount; i++)
                {
                    WriteShot(w, _shots[i]);
                }

                WriteReview(w);
                w.Flush();
                return stream.ToArray();
            }
        }

        /// <summary>Con qué pelota parada se reanuda: la que estaba por sacarse o, en plena jugada, un tiro libre del que la tenía.</summary>
        private Restart RestartFromHere()
        {
            if (Phase == MatchPhase.GoalPause)
            {
                return new Restart(RestartKind.KickOff, _kickoffTeam, Vec2.Zero);
            }

            if (Phase == MatchPhase.SetPiece)
            {
                return _restart;
            }

            int team = Owner != null ? Owner.Team : LastToucher != null ? LastToucher.Team : 0;
            TeamState t = Teams[team];
            Vec2 at = Pitch.Clamp(Ball.Pos.Horizontal, Config.Tuning.InjuryRestartMargin);
            if (Pitch.InPenaltyArea(t.DefendedEnd, at) && t.HasKeeper)
            {
                return new Restart(RestartKind.GoalKick, team, new Vec2(t.DefendedEnd * (Pitch.HalfLength - Config.Pitch.GoalAreaDepth), 0f));
            }

            if (Pitch.InPenaltyArea(t.AttackDirection, at))
            {
                at.X = t.AttackDirection * (Pitch.HalfLength - Config.Pitch.PenaltyAreaDepth - Config.Tuning.InjuryRestartMargin); // el que ataca no pierde la jugada
            }

            return new Restart(RestartKind.FreeKick, team, at, true);
        }

        /// <summary>Deja un partido recién creado (mismos equipos) como en la foto, con la pelota parada.</summary>
        /// <param name="picture">Foto (<see cref="TakePicture"/>).</param>
        /// <returns>Falso si está dañada o es de otros equipos: el motor ya no sirve.</returns>
        public bool RestorePicture(byte[] picture)
        {
            try
            {
                using (var r = new BinaryReader(new MemoryStream(picture ?? new byte[0]), Encoding.UTF8))
                {
                    int version = r.ReadInt32();
                    if (version > PictureVersion)
                    {
                        return false; // de una versión más nueva del juego
                    }

                    Half = r.ReadInt32();
                    HalfElapsed = r.ReadSingle();
                    float stoppage = r.ReadSingle();
                    _addedDecided = r.ReadBoolean();
                    _addedMinutes = r.ReadInt32();
                    FirstHalfAdded = r.ReadInt32();
                    SecondHalfAdded = r.ReadInt32();
                    ExtraTimePlayed = r.ReadBoolean();
                    var point = (ResumePoint)r.ReadByte();
                    SetToss(version > 1 ? r.ReadByte() & 1 : 0, version > 1 && !r.ReadBoolean() ? -1f : 1f); // antes de la 2 no había sorteo
                    var restart = new Restart((RestartKind)r.ReadByte(), r.ReadInt32(), ReadVec(r), r.ReadBoolean(), version > 2 && r.ReadBoolean());
                    var lost = new float[_lost.Length];
                    lost[(int)LostTimeCause.Delays] = stoppage; // antes de la 3 no se sabía por qué
                    for (int i = 0; version > 2 && i < lost.Length; i++)
                    {
                        lost[i] = r.ReadSingle();
                    }

                    var corners = new int[2];
                    for (int t = 0; t < 2; t++)
                    {
                        ReadTeam(r, version, Teams[t]);
                        corners[t] = Teams[t].Stats.Corners;
                    }

                    var marks = new int[Players.Length];
                    ReadInto(r, marks, b => b.ReadInt32());
                    for (int i = 0; i < Players.Length; i++)
                    {
                        Players[i].ManMark = marks[i] < 0 ? null : Players[marks[i]];
                    }

                    for (int t = 0; version > 3 && t < 2; t++) // antes de la 4 pateaba siempre el mejor
                    {
                        ReadTakers(r).CopyTo(Teams[t].Takers, 0);
                        if (version > 4) // antes de la 5 el estilo y las instrucciones no cambiaban durante el partido
                        {
                            Teams[t].BaseStyle.CopyFrom(ReadStyle(r));
                            RefreshStyle(Teams[t]);
                        }
                    }

                    Continue(point, restart);
                    int events = Amount(r.ReadInt32());
                    Events.Clear(); // el saque con el que se sigue se anotó de más
                    for (int i = 0; i < events; i++)
                    {
                        Events.Add(ReadEvent(r));
                    }

                    _shotCount = Math.Min(MaxShots, Amount(r.ReadInt32()));
                    for (int i = 0; i < _shotCount; i++)
                    {
                        _shots[i] = ReadShot(r);
                    }

                    for (int t = 0; t < 2; t++)
                    {
                        Teams[t].Stats.Corners = corners[t];
                    }

                    lost.CopyTo(_lost, 0);
                    if (version > 6) // antes de la 7 no había VAR
                    {
                        ReadReview(r);
                    }

                    return true;
                }
            }
            catch (Exception e) when (e is IOException || e is ArgumentException || e is InvalidDataException || e is IndexOutOfRangeException || e is FormatException)
            {
                return false;
            }
        }

        /// <summary>
        /// Partido guardado por una versión sin foto: solo se sabe el minuto, el resultado y los cambios que pidió la persona
        /// (<see cref="MatchTape.RepeatChanges"/>). Sigue con eso; los autores de los goles y las tarjetas de antes no se pueden recuperar.
        /// </summary>
        /// <param name="minute">Minuto.</param>
        /// <param name="goals">Goles de cada lado.</param>
        /// <param name="tape">Grabación, de la que salen los cambios.</param>
        internal void RestoreScore(int minute, int[] goals, byte[] tape)
        {
            float half = Config.Rules.MinutesPerHalf, played = MathF.Max(0f, minute);
            Half = played < half ? 1 : !ExtraTimeAllowed || played <= 2f * half ? 2 : played < 2f * half + Config.Rules.ExtraTimeHalfMinutes ? 3 : 4;
            HalfElapsed = MathUtil.Clamp((played - StartMinute(Half)) / HalfMinutes, 0f, 1f) * HalfLength;
            ExtraTimePlayed = Half > 2;
            SetToss(0, 1f);
            MatchTape.RepeatChanges(this, tape);
            for (int t = 0; t < 2; t++)
            {
                TeamState team = Teams[t];
                team.Stats.Goals = goals[t];
                for (int i = team.FirstOutfield; i < team.Players.Length; i++)
                {
                    MatchPlayer p = team.Players[i];
                    p.Stamina = MathUtil.Clamp01(p.Stamina - LegacyTiredness * (PlayedMinute - p.MinuteOn) / (2f * half));
                }
            }

            PlaceForKickoff(0);
        }

        private void Continue(ResumePoint point, Restart restart)
        {
            if (point == ResumePoint.Finished)
            {
                Phase = MatchPhase.Finished;
                Owner = null;
                return;
            }

            if (point == ResumePoint.HalfTime)
            {
                Phase = MatchPhase.SetPiece;
                Owner = null;
                _halfTimeBreak = true;
                AwaitingSecondHalf = true;
                return;
            }

            if (restart.Team < 0 || restart.Team > 1)
            {
                throw new InvalidDataException("Saque inválido.");
            }

            if (restart.Kind == RestartKind.KickOff)
            {
                PlaceForKickoff(restart.Team);
            }
            else
            {
                StartSetPiece(restart);
            }
        }

        // ------------------------------------------------------------------ equipos

        private static void WriteTeam(BinaryWriter w, TeamState t, int[] pendingOut, int[] pendingIn, int pendingFrom, int pending)
        {
            w.Write(t.Formation.Name);
            w.Write(t.DefensiveFormation == null ? string.Empty : t.DefensiveFormation.Name);
            w.Write((int)t.Mentality);
            w.Write((int)t.Pressing);
            w.Write(t.TacticPreset);
            w.Write((int)t.Corners);
            w.Write((int)t.FreeKicks);
            w.Write((int)t.Marking);
            w.Write(t.HumanPassAssist);
            w.Write(t.TalkBoost);
            w.Write(t.TalkGiven);
            w.Write((int)t.Shout);
            w.Write(t.ShoutTimer);
            w.Write(t.WingGuard);
            w.Write(t.SubstitutionsUsed);
            w.Write(t.WindowsUsed);
            w.Write(t.Controlled == null ? -1 : t.Controlled.Slot);
            Write(w, t.BenchUsed, (b, v) => b.Write(v));
            Write(w, t.Duties, (b, v) => b.Write((int)v));
            Write(w, t.Heat, (b, v) => b.Write(v));
            Write(w, t.AttackZones, (b, v) => b.Write(v));
            Write(w, t.RecentAttack, (b, v) => b.Write(v));
            Write(w, t.SubstitutedOut.ToArray(), (b, v) => b.Write(v ?? string.Empty));
            WriteStats(w, t.Stats);
            Write(w, t.Players, WritePlayer);
            Write(w, t.Departed.ToArray(), WritePlayer);
            w.Write(pending);
            for (int i = 0; i < pending; i++)
            {
                w.Write(pendingOut[pendingFrom + i]);
                w.Write(pendingIn[pendingFrom + i]);
            }
        }

        private void WriteTeam(BinaryWriter w, TeamState t) => WriteTeam(w, t, _pendingOut, _pendingIn, t.Index * MaxPending, _pendingCount[t.Index]);

        private void ReadTeam(BinaryReader r, int version, TeamState t)
        {
            t.Formation = Formations.Find(r.ReadString()) ?? throw new InvalidDataException("Formación desconocida.");
            t.DefensiveFormation = Formations.Find(r.ReadString());
            if (t.Formation.Slots.Length != t.Players.Length)
            {
                throw new InvalidDataException("Formación de otra cantidad de jugadores.");
            }

            t.Mentality = (Mentality)r.ReadInt32();
            t.Pressing = (PressLevel)r.ReadInt32();
            t.TacticPreset = r.ReadInt32();
            t.Corners = (CornerRoutine)r.ReadInt32();
            t.FreeKicks = (FreeKickRoutine)r.ReadInt32();
            t.Marking = (SetPieceMarking)r.ReadInt32();
            t.HumanPassAssist = r.ReadSingle();
            t.TalkBoost = r.ReadSingle();
            t.TalkGiven = r.ReadBoolean();
            t.Shout = (TouchlineShout)r.ReadInt32();
            t.ShoutTimer = r.ReadSingle();
            t.WingGuard = r.ReadInt32();
            t.SubstitutionsUsed = r.ReadInt32();
            t.WindowsUsed = r.ReadInt32();
            int controlled = r.ReadInt32();
            ReadInto(r, t.BenchUsed, b => b.ReadBoolean());
            ReadInto(r, t.Duties, b => (PlayerDuty)b.ReadInt32());
            ReadInto(r, t.Heat, b => b.ReadInt32());
            ReadInto(r, t.AttackZones, b => b.ReadInt32());
            ReadInto(r, t.RecentAttack, b => b.ReadSingle());
            int gone = Amount(r.ReadInt32());
            for (int i = 0; i < gone; i++)
            {
                t.SubstitutedOut.Add(r.ReadString());
            }

            ReadStats(r, t.Stats);
            var starters = (MatchPlayer[])t.Players.Clone();
            if (Amount(r.ReadInt32()) != t.Players.Length)
            {
                throw new InvalidDataException("Cantidad de jugadores distinta.");
            }

            for (int i = 0; i < t.Players.Length; i++)
            {
                MatchPlayer p = ReadPlayer(r, version, t, starters);
                if (p != t.Players[p.Slot])
                {
                    Replace(t.Players[p.Slot], p);
                }
            }

            int departed = Amount(r.ReadInt32());
            for (int i = 0; i < departed; i++)
            {
                t.Departed.Add(ReadPlayer(r, version, t, starters));
            }

            _pendingCount[t.Index] = Math.Min(MaxPending, Amount(r.ReadInt32()));
            for (int i = 0; i < _pendingCount[t.Index]; i++)
            {
                _pendingOut[t.Index * MaxPending + i] = r.ReadInt32();
                _pendingIn[t.Index * MaxPending + i] = r.ReadInt32();
            }

            foreach (MatchPlayer p in t.Players)
            {
                p.Role = t.Formation.Slots[p.Spot].Role;
            }

            t.Controlled = t.IsHuman && controlled >= 0 && !t.Players[controlled].SentOff ? t.Players[controlled] : null;
            RefreshShape(t);
        }

        /// <summary>Escribe los pateadores elegidos (también en <see cref="MatchBookmark"/>).</summary>
        internal static void WriteTakers(BinaryWriter w, int[][] takers)
        {
            for (int i = 0; i < TakerDuties; i++)
            {
                int[] order = takers == null || i >= takers.Length ? null : takers[i];
                w.Write(order == null ? 0 : order.Length);
                for (int k = 0; order != null && k < order.Length; k++)
                {
                    w.Write(order[k]);
                }
            }
        }

        internal static void WriteStyle(BinaryWriter w, TeamStyle s)
        {
            w.Write(s.Name ?? string.Empty);
            w.Write(s.LineHeight);
            w.Write(s.PressIntensity);
            w.Write(s.Width);
            w.Write(s.Directness);
            w.Write(s.Risk);
            w.Write(s.Compactness);
            w.Write((int)s.FullbackDuty);
            w.Write((int)s.MidfieldDuty);
            w.Write((int)s.StrikerDuty);
            w.Write(s.Tempo);
            w.Write(s.AttackFocus);
            w.Write(s.CounterAttack);
            w.Write(s.OffsideTrap);
            w.Write(s.TimeWasting);
        }

        /// <summary>Lee lo que escribió <see cref="WriteStyle"/>.</summary>
        internal static TeamStyle ReadStyle(BinaryReader r) => new TeamStyle
        {
            Name = r.ReadString(), LineHeight = r.ReadSingle(), PressIntensity = r.ReadSingle(), Width = r.ReadSingle(), Directness = r.ReadSingle(), Risk = r.ReadSingle(),
            Compactness = r.ReadSingle(), FullbackDuty = (PlayerDuty)r.ReadInt32(), MidfieldDuty = (PlayerDuty)r.ReadInt32(), StrikerDuty = (PlayerDuty)r.ReadInt32(),
            Tempo = r.ReadSingle(), AttackFocus = r.ReadSingle(), CounterAttack = r.ReadBoolean(), OffsideTrap = r.ReadBoolean(), TimeWasting = r.ReadSingle()
        };

        /// <summary>Lee lo que escribió <see cref="WriteTakers"/>.</summary>
        internal static int[][] ReadTakers(BinaryReader r)
        {
            var takers = new int[TakerDuties][];
            for (int i = 0; i < TakerDuties; i++)
            {
                int count = Amount(r.ReadInt32());
                takers[i] = count == 0 ? null : new int[count];
                for (int k = 0; k < count; k++)
                {
                    takers[i][k] = r.ReadInt32();
                }
            }

            return takers;
        }

        private static void WritePlayer(BinaryWriter w, MatchPlayer p)
        {
            w.Write(p.PlayerId);
            w.Write(p.Slot);
            w.Write(p.Spot);
            w.Write((int)p.Role);
            Write(w, p.Pos);
            w.Write(p.Heading);
            w.Write(p.Stamina);
            w.Write(p.Yellows);
            w.Write(p.SentOff);
            w.Write(p.Injured);
            w.Write(p.MinuteOn);
            w.Write(p.MinuteOff);
            PlayerMatchStats s = p.Stats;
            w.Write(s.Goals);
            w.Write(s.OwnGoals);
            w.Write(s.Assists);
            w.Write(s.Shots);
            w.Write(s.ShotsOnTarget);
            w.Write(s.Xg);
            w.Write(s.Passes);
            w.Write(s.PassesCompleted);
            w.Write(s.Recoveries);
            w.Write(s.Tackles);
            w.Write(s.TacklesWon);
            w.Write(s.Fouls);
            w.Write(s.Saves);
            w.Write(s.Yellows);
            w.Write(s.Reds);
            w.Write(s.Injured);
            w.Write(s.Distance);
            w.Write(s.Interceptions);
            w.Write(s.Blocks);
        }

        private MatchPlayer ReadPlayer(BinaryReader r, int version, TeamState t, MatchPlayer[] starters)
        {
            int id = r.ReadInt32(), slot = r.ReadInt32();
            if (slot < 0 || slot >= t.Players.Length)
            {
                throw new InvalidDataException("Lugar inválido.");
            }

            MatchPlayer p = starters[slot].PlayerId == id ? starters[slot] : null;
            for (int i = 0; p == null && i < t.Bench.Length; i++)
            {
                if (t.Bench[i].Id == id)
                {
                    p = new MatchPlayer(starters[slot].Index, t.Index, slot, t.Bench[i], Config.Player); // entró en un cambio
                }
            }

            if (p == null)
            {
                throw new InvalidDataException("Jugador desconocido.");
            }

            p.Spot = Math.Max(0, Math.Min(t.Players.Length - 1, r.ReadInt32()));
            p.Role = (Position)r.ReadInt32(); // el que ya salió se queda con el puesto que tenía
            p.Pos = p.Target = p.Anchor = Pitch.Clamp(ReadVec(r), 0f);
            p.Heading = r.ReadSingle();
            p.Halt();
            p.Stamina = r.ReadSingle();
            p.Yellows = r.ReadInt32();
            p.SentOff = r.ReadBoolean();
            p.Injured = r.ReadBoolean();
            p.SkillScale = p.Injured ? Config.Player.InjurySkillFactor : 1f;
            p.MinuteOn = r.ReadSingle();
            p.MinuteOff = r.ReadSingle();
            PlayerMatchStats s = p.Stats;
            s.Goals = r.ReadInt32();
            s.OwnGoals = r.ReadInt32();
            s.Assists = r.ReadInt32();
            s.Shots = r.ReadInt32();
            s.ShotsOnTarget = r.ReadInt32();
            s.Xg = r.ReadSingle();
            s.Passes = r.ReadInt32();
            s.PassesCompleted = r.ReadInt32();
            s.Recoveries = r.ReadInt32();
            s.Tackles = r.ReadInt32();
            s.TacklesWon = r.ReadInt32();
            s.Fouls = r.ReadInt32();
            s.Saves = r.ReadInt32();
            s.Yellows = r.ReadInt32();
            s.Reds = r.ReadInt32();
            s.Injured = r.ReadBoolean();
            s.Distance = r.ReadSingle();
            if (version > 5)
            {
                s.Interceptions = r.ReadInt32();
                s.Blocks = r.ReadInt32();
            }

            return p;
        }

        private static void WriteStats(BinaryWriter w, TeamStats s)
        {
            w.Write(s.Goals);
            w.Write(s.Shots);
            w.Write(s.ShotsOnTarget);
            w.Write(s.Saves);
            w.Write(s.Passes);
            w.Write(s.PassesCompleted);
            w.Write(s.PassesIntercepted);
            w.Write(s.PassesLost);
            w.Write(s.Fouls);
            w.Write(s.Yellows);
            w.Write(s.Reds);
            w.Write(s.Corners);
            w.Write(s.Offsides);
            w.Write(s.PossessionTicks);
            w.Write(s.Possessions);
            w.Write(s.Tackles);
            w.Write(s.TacklesWon);
            w.Write(s.Xg);
            w.Write(s.Recoveries);
            w.Write(s.Injuries);
            w.Write(s.Distance);
        }

        private static void ReadStats(BinaryReader r, TeamStats s)
        {
            s.Goals = r.ReadInt32();
            s.Shots = r.ReadInt32();
            s.ShotsOnTarget = r.ReadInt32();
            s.Saves = r.ReadInt32();
            s.Passes = r.ReadInt32();
            s.PassesCompleted = r.ReadInt32();
            s.PassesIntercepted = r.ReadInt32();
            s.PassesLost = r.ReadInt32();
            s.Fouls = r.ReadInt32();
            s.Yellows = r.ReadInt32();
            s.Reds = r.ReadInt32();
            s.Corners = r.ReadInt32();
            s.Offsides = r.ReadInt32();
            s.PossessionTicks = r.ReadInt32();
            s.Possessions = r.ReadInt32();
            s.Tackles = r.ReadInt32();
            s.TacklesWon = r.ReadInt32();
            s.Xg = r.ReadSingle();
            s.Recoveries = r.ReadInt32();
            s.Injuries = r.ReadInt32();
            s.Distance = r.ReadSingle();
        }

        // ------------------------------------------------------------------ jugadas

        private static void WriteEvent(BinaryWriter w, MatchEvent e)
        {
            w.Write((int)e.Type);
            w.Write(e.Team);
            w.Write(e.PlayerIndex);
            w.Write(e.Minute);
            w.Write(e.Half);
            w.Write(e.X);
            w.Write(e.Y);
            w.Write(e.Great);
        }

        private static MatchEvent ReadEvent(BinaryReader r) => new MatchEvent
        {
            Type = (MatchEventType)r.ReadInt32(), Team = r.ReadInt32(), PlayerIndex = r.ReadInt32(), Minute = r.ReadSingle(), Half = r.ReadInt32(), X = r.ReadSingle(),
            Y = r.ReadSingle(), Great = r.ReadBoolean()
        };

        private static void WriteShot(BinaryWriter w, ShotRecord s)
        {
            w.Write(s.Team);
            w.Write(s.PlayerIndex);
            w.Write(s.PlayerId);
            w.Write(s.Minute);
            w.Write(s.Distance);
            w.Write(s.Xg);
            w.Write(s.OnTarget);
            w.Write(s.Goal);
            w.Write(s.Blocked);
            w.Write(s.Volley);
            w.Write(s.Along);
            w.Write(s.Side);
            w.Write(s.Located);
        }

        private static ShotRecord ReadShot(BinaryReader r) => new ShotRecord
        {
            Team = r.ReadInt32(), PlayerIndex = r.ReadInt32(), PlayerId = r.ReadInt32(), Minute = r.ReadSingle(), Distance = r.ReadSingle(), Xg = r.ReadSingle(),
            OnTarget = r.ReadBoolean(), Goal = r.ReadBoolean(), Blocked = r.ReadBoolean(), Volley = r.ReadBoolean(), Along = r.ReadSingle(), Side = r.ReadSingle(),
            Located = r.ReadBoolean()
        };

        // ------------------------------------------------------------------ formato

        private static void Write(BinaryWriter w, Vec2 v)
        {
            w.Write(v.X);
            w.Write(v.Y);
        }

        private static Vec2 ReadVec(BinaryReader r) => new Vec2(r.ReadSingle(), r.ReadSingle());

        private static void Write<T>(BinaryWriter w, IReadOnlyList<T> items, Action<BinaryWriter, T> write)
        {
            w.Write(items.Count);
            for (int i = 0; i < items.Count; i++)
            {
                write(w, items[i]);
            }
        }

        // Si la cantidad cambió entre versiones, se leen todos y se guardan los que entran.
        private static void ReadInto<T>(BinaryReader r, T[] items, Func<BinaryReader, T> read)
        {
            int count = Amount(r.ReadInt32());
            for (int i = 0; i < count; i++)
            {
                T item = read(r);
                if (i < items.Length)
                {
                    items[i] = item;
                }
            }
        }

        private static int Amount(int value) => value >= 0 && value <= MaxPictureItems ? value : throw new InvalidDataException("Cantidad inválida.");
    }
}

using System;
using System.Text;
using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.MatchCore
{
    /// <summary>
    /// Cinta de un partido: guarda, en orden, todo lo que la persona le pidió al motor. Como el motor es determinista, con la misma semilla y los mismos
    /// equipos alcanza para volver a cualquier instante exactamente igual (<see cref="Replay"/>). Durante un partido que se pueda retomar, toda orden
    /// tiene que pasar por acá y no directo al motor.
    /// </summary>
    public sealed class MatchTape
    {
        private enum Op : byte { Input, SkipCelebration, Shootout, Shout, SecondHalf, Tactics, Talk, SetPieces, Swap, Substitution, ManMark, Formation, DefensiveFormation, PassAssist, Takers, NextTaker, Pace, Style, CancelChanges, CancelChange, StyledInput }

        [Flags]
        private enum Keys : uint
        {
            None = 0, Sprint = 1, Press = 1 << 1, SecondPress = 1 << 2, Contain = 1 << 3, Shield = 1 << 4, Lob = 1 << 5, Finesse = 1 << 6, // mantenidos: caben en un byte
            Pass = 1 << 7, Through = 1 << 8, Cross = 1 << 9, Shoot = 1 << 10, Tackle = 1 << 11, Switch = 1 << 12, Slide = 1 << 13, Clear = 1 << 14, Keeper = 1 << 15,
            SkipWait = 1 << 16, Skill = 1 << 17, Charge = 1 << 18, Call = 1 << 19, OneTwo = 1 << 20, Preset = 1 << 21, Power = 1 << 22,
            ShootHeld = 1 << 23, PassHeld = 1 << 24, // mantenidos que se agregaron después: el lugar de los demás no cambia
            Aim = 1 << 25, Dive = 1 << 26,           // la mira de los penales (con Aim siguen dos bytes) y la estirada
            Drop = 1 << 27, Rush = 1 << 28,          // bajar la pelota al pie y que salga el arquero (mantenido)
            Strike = 1 << 29, CurveLeft = 1 << 30, CurveRight = 1u << 31, // frenar la aguja de la precisión y la comba del golpe (mantenida)
            Held = Sprint | Press | SecondPress | Contain | Shield | Lob | Finesse | ShootHeld | PassHeld | Aim | Rush | CurveLeft | CurveRight
        }

        private const int StartBytes = 1 << 16;  // alcanza para un partido común sin agrandarse
        private const float StickSteps = 127f, PowerSteps = 255f;
        private const int MaxOrder = 64;         // pateadores de una tanda: más es un archivo dañado

        private readonly MatchEngine _engine;
        private byte[] _data;
        private int _length;
        private int _gap;                        // pasos desde la última orden anotada
        private MatchInput _last;
        private bool _any;
        private readonly bool _recording;

        /// <summary>Empieza a grabar un partido recién creado.</summary>
        /// <param name="engine">Motor, todavía sin avanzar.</param>
        /// <param name="recording">Falso para los partidos que no se retoman (entrenamiento, prueba de rendimiento): solo pasa las órdenes.</param>
        public MatchTape(MatchEngine engine, bool recording = true)
        {
            _engine = engine ?? throw new ArgumentNullException(nameof(engine));
            _recording = recording;
            _data = new byte[recording ? StartBytes : 0];
        }

        /// <summary>Pasos pedidos al motor desde que empezó el partido.</summary>
        public int Ticks { get; private set; }

        /// <summary>Lo que ocupa la grabación (bytes).</summary>
        public int Length => _length;

        /// <summary>Copia de la grabación para guardarla (junto con <see cref="Ticks"/>).</summary>
        public byte[] ToArray()
        {
            var copy = new byte[_length];
            Array.Copy(_data, copy, _length);
            return copy;
        }

        // ------------------------------------------------------------------ órdenes

        /// <summary>Avanza la simulación un paso.</summary>
        public void Tick()
        {
            _engine.Tick();
            Ticks++;
            _gap++;
        }

        /// <summary>Entrega los controles del equipo de la persona. Se redondean a lo que guarda la cinta, para que al repetirlos den lo mismo.</summary>
        /// <param name="input">Controles del cuadro.</param>
        public void SetInput(in MatchInput input)
        {
            Keys keys = Pack(input);
            byte curveStrength = Level(input.CurveStrength);
            ShotEffect effect = input.Effect;
            bool styled = curveStrength != 0 || effect != ShotEffect.Natural;
            MatchInput rounded = Unpack(keys, Steps(input.Move.X), Steps(input.Move.Y), Level(input.ShootPower), Level(input.PassPower), Level(input.CrossPower), input.TacticStep, Steps(input.AimSide), Level(input.AimHeight), curveStrength, effect);
            _engine.SetInput(0, rounded);
            bool held = (keys & ~(Keys.Held | Keys.Power)) == Keys.None;
            if (_any && held && Same(rounded, _last))
            {
                return; // sigue todo igual: el motor ya lo tiene
            }

            _any = true;
            _last = rounded;
            Begin(styled ? Op.StyledInput : Op.Input);
            Number((uint)keys);
            Byte((byte)Steps(input.Move.X));
            Byte((byte)Steps(input.Move.Y));
            if ((keys & Keys.Power) != 0)
            {
                Byte(Level(input.ShootPower));
                Byte(Level(input.PassPower));
                Byte(Level(input.CrossPower));
            }

            if ((keys & Keys.Preset) != 0)
            {
                Byte((byte)(sbyte)input.TacticStep);
            }

            if ((keys & Keys.Aim) != 0)
            {
                Byte((byte)Steps(input.AimSide));
                Byte(Level(input.AimHeight));
            }

            if (styled)
            {
                Byte(curveStrength);
                Byte((byte)effect);
            }
        }

        /// <summary>Corta el festejo (<see cref="MatchEngine.SkipCelebration"/>).</summary>
        public void SkipCelebration()
        {
            Begin(Op.SkipCelebration);
            _engine.SkipCelebration();
        }

        /// <summary>Empieza la tanda de penales (<see cref="MatchEngine.BeginShootout"/>); el rival elige sus pateadores.</summary>
        /// <param name="order">Pateadores de la persona, o null.</param>
        /// <param name="firstTeam">Equipo que patea primero.</param>
        public bool BeginShootout(int[] order, int firstTeam)
        {
            Begin(Op.Shootout);
            Number((uint)(order == null ? 0 : order.Length + 1));
            for (int i = 0; order != null && i < order.Length; i++)
            {
                Number((uint)order[i]);
            }

            Byte((byte)firstTeam);
            return _engine.BeginShootout(order, null, firstTeam);
        }

        /// <summary>Grita una orden desde la línea (<see cref="MatchEngine.Shout"/>).</summary>
        /// <param name="shout">Orden.</param>
        public void Shout(TouchlineShout shout)
        {
            Begin(Op.Shout);
            Byte((byte)shout);
            _engine.Shout(0, shout);
        }

        /// <summary>Termina el descanso (<see cref="MatchEngine.StartSecondHalf"/>).</summary>
        public void StartSecondHalf()
        {
            Begin(Op.SecondHalf);
            _engine.StartSecondHalf();
        }

        /// <summary>Cambia la mentalidad y la presión (<see cref="MatchEngine.SetTactics"/>).</summary>
        /// <param name="mentality">Mentalidad.</param>
        /// <param name="pressing">Presión.</param>
        public void SetTactics(Mentality mentality, PressLevel pressing)
        {
            Begin(Op.Tactics);
            Byte((byte)(sbyte)mentality);
            Byte((byte)(sbyte)pressing);
            _engine.SetTactics(0, mentality, pressing);
        }

        /// <summary>Da la charla del entretiempo (<see cref="MatchEngine.GiveTeamTalk"/>).</summary>
        /// <param name="talk">Tono.</param>
        /// <param name="reaction">Cómo la recibió el plantel.</param>
        public bool GiveTeamTalk(TeamTalk talk, out TalkReaction reaction)
        {
            Begin(Op.Talk);
            Byte((byte)talk);
            return _engine.GiveTeamTalk(0, talk, out reaction);
        }

        /// <summary>Elige las jugadas de pelota parada y el marcaje (<see cref="MatchEngine.SetSetPieces"/>).</summary>
        /// <param name="corners">Jugada de córner.</param>
        /// <param name="marking">Marcaje.</param>
        /// <param name="freeKicks">Jugada de tiro libre.</param>
        public void SetSetPieces(CornerRoutine corners, SetPieceMarking marking, FreeKickRoutine freeKicks)
        {
            Begin(Op.SetPieces);
            Byte((byte)corners);
            Byte((byte)marking);
            Byte((byte)freeKicks);
            _engine.SetSetPieces(0, corners, marking, freeKicks);
        }

        /// <summary>Elige los pateadores de una pelota parada (<see cref="MatchEngine.SetTakers"/>).</summary>
        /// <param name="duty">Pelota parada.</param>
        /// <param name="playerIds">Jugadores en orden, o null para el automático.</param>
        public void SetTakers(TakerDuty duty, int[] playerIds)
        {
            Begin(Op.Takers);
            Byte((byte)duty);
            Number((uint)(playerIds == null ? 0 : playerIds.Length));
            for (int i = 0; playerIds != null && i < playerIds.Length; i++)
            {
                Number(unchecked((uint)playerIds[i])); // los refuerzos de las copas tienen identificador negativo
            }

            _engine.SetTakers(0, duty, playerIds);
        }

        /// <summary>Cambia al que está por patear (<see cref="MatchEngine.NextTaker"/>).</summary>
        /// <returns>Verdadero si cambió.</returns>
        public bool NextTaker()
        {
            Begin(Op.NextTaker);
            return _engine.NextTaker(0);
        }

        /// <summary>Intercambia dos puestos (<see cref="MatchEngine.SwapPositions"/>).</summary>
        /// <param name="a">Un jugador.</param>
        /// <param name="b">El otro.</param>
        public bool SwapPositions(MatchPlayer a, MatchPlayer b)
        {
            Begin(Op.Swap);
            Player(a);
            Player(b);
            return _engine.SwapPositions(a, b);
        }

        /// <summary>Pide un cambio (<see cref="MatchEngine.RequestSubstitution"/>).</summary>
        /// <param name="outgoing">El que sale.</param>
        /// <param name="benchIndex">Lugar en el banco del que entra.</param>
        public SubstitutionResult RequestSubstitution(MatchPlayer outgoing, int benchIndex)
        {
            Begin(Op.Substitution);
            Player(outgoing);
            Number((uint)benchIndex);
            return _engine.RequestSubstitution(0, outgoing, benchIndex);
        }

        /// <summary>Marca personal (<see cref="MatchEngine.SetManMark"/>).</summary>
        /// <param name="marker">El que marca.</param>
        /// <param name="rival">A quién, o null para soltarlo.</param>
        public bool SetManMark(MatchPlayer marker, MatchPlayer rival)
        {
            Begin(Op.ManMark);
            Player(marker);
            Player(rival);
            return _engine.SetManMark(marker, rival);
        }

        /// <summary>Cambia el dibujo (<see cref="MatchEngine.SetFormation"/>).</summary>
        /// <param name="formation">Formación.</param>
        public bool SetFormation(Formation formation)
        {
            Begin(Op.Formation);
            Name(formation);
            return _engine.SetFormation(0, formation);
        }

        /// <summary>Cambia el dibujo sin la pelota (<see cref="MatchEngine.SetDefensiveFormation"/>).</summary>
        /// <param name="formation">Formación, o null para usar la misma.</param>
        public bool SetDefensiveFormation(Formation formation)
        {
            Begin(Op.DefensiveFormation);
            Name(formation);
            return _engine.SetDefensiveFormation(0, formation);
        }

        /// <summary>Ayuda en los pases elegida en Ajustes (<see cref="TeamState.HumanPassAssist"/>).</summary>
        /// <param name="value">Ayuda.</param>
        public void SetPassAssist(float value)
        {
            if (_engine.Teams[0].HumanPassAssist == value)
            {
                return;
            }

            Begin(Op.PassAssist);
            Real(value);
            _engine.Teams[0].HumanPassAssist = value;
        }

        /// <summary>Cambia el estilo, los roles por línea y las instrucciones finas (<see cref="MatchEngine.SetStyle"/>).</summary>
        /// <param name="style">Estilo nuevo.</param>
        public void SetStyle(TeamStyle style)
        {
            Begin(Op.Style);
            Text(style.Name);
            Real(style.LineHeight);
            Real(style.PressIntensity);
            Real(style.Width);
            Real(style.Directness);
            Real(style.Risk);
            Real(style.Compactness);
            Byte((byte)style.FullbackDuty);
            Byte((byte)style.MidfieldDuty);
            Byte((byte)style.StrikerDuty);
            Real(style.Tempo);
            Real(style.AttackFocus);
            Byte((byte)((style.CounterAttack ? 1 : 0) | (style.OffsideTrap ? 2 : 0)));
            Real(style.TimeWasting);
            _engine.SetStyle(0, style);
        }

        private static TeamStyle ReadStyle(Reader r)
        {
            var style = new TeamStyle
            {
                Name = r.Text(), LineHeight = Real(r), PressIntensity = Real(r), Width = Real(r), Directness = Real(r), Risk = Real(r), Compactness = Real(r),
                FullbackDuty = (PlayerDuty)r.Byte(), MidfieldDuty = (PlayerDuty)r.Byte(), StrikerDuty = (PlayerDuty)r.Byte(), Tempo = Real(r), AttackFocus = Real(r)
            };
            byte on = r.Byte();
            style.CounterAttack = (on & 1) != 0;
            style.OffsideTrap = (on & 2) != 0;
            style.TimeWasting = Real(r);
            return style;
        }

        /// <summary>Anula los cambios pedidos que todavía no se hicieron (<see cref="MatchEngine.CancelPendingSubstitutions"/>).</summary>
        public void CancelSubstitutions()
        {
            Begin(Op.CancelChanges);
            _engine.CancelPendingSubstitutions(0);
        }

        /// <summary>Anula un solo cambio de los pedidos (<see cref="MatchEngine.CancelSubstitution"/>).</summary>
        /// <param name="outgoing">El que iba a salir.</param>
        /// <returns>Falso si no había un cambio pedido para él.</returns>
        public bool CancelSubstitution(MatchPlayer outgoing)
        {
            Begin(Op.CancelChange);
            Player(outgoing);
            return _engine.CancelSubstitution(0, outgoing);
        }

        /// <summary>Ritmo con que se reproduce el partido (<see cref="MatchEngine.Pace"/>).</summary>
        /// <param name="value">Segundos de simulación por segundo de verdad.</param>
        public void SetPace(float value)
        {
            if (_engine.Pace == value)
            {
                return;
            }

            Begin(Op.Pace);
            Real(value);
            _engine.Pace = value;
        }

        private void Real(float value)
        {
            int bits = BitConverter.SingleToInt32Bits(value);
            for (int shift = 0; shift < 32; shift += 8)
            {
                Byte((byte)(bits >> shift));
            }
        }

        // ------------------------------------------------------------------ repetición

        /// <summary>
        /// Repite una grabación sobre un partido recién creado con la misma semilla, los mismos equipos y los mismos ajustes, y sigue grabando desde ahí.
        /// </summary>
        /// <param name="engine">Motor sin avanzar.</param>
        /// <param name="tape">Grabación (<see cref="ToArray"/>).</param>
        /// <param name="ticks">Pasos hasta donde llegar (<see cref="Ticks"/>).</param>
        /// <param name="hash">Estado que tenía el motor al guardar (<see cref="MatchEngine.StateHash"/>).</param>
        /// <returns>La cinta lista para seguir, o null si el partido no salió igual (archivo dañado o una versión del juego con otro motor).</returns>
        public static MatchTape Replay(MatchEngine engine, byte[] tape, int ticks, ulong hash)
        {
            var result = new MatchTape(engine);
            try
            {
                var reader = new Reader(tape);
                while (reader.More)
                {
                    int gap = (int)reader.Number();
                    if (gap < 0 || result.Ticks + gap > ticks)
                    {
                        return null;
                    }

                    result.Run(gap);
                    result.Apply((Op)reader.Byte(), reader);
                }

                result.Run(ticks - result.Ticks);
            }
            catch (Exception e) when (e is IndexOutOfRangeException || e is ArgumentException || e is InvalidOperationException || e is NullReferenceException)
            {
                return null; // archivo cortado o cambiado: el partido se juega de nuevo
            }

            return engine.StateHash() == hash ? result : null;
        }

        /// <summary>
        /// Aplica de una vez los cambios de una grabación que siguen valiendo aunque el partido no salga igual: táctica, dibujo, puestos y sustituciones
        /// (no los controles ni lo que depende del momento).
        /// </summary>
        /// <param name="engine">Motor con la pelota parada.</param>
        /// <param name="tape">Grabación; si está dañada, valen los cambios leídos hasta ahí.</param>
        internal static void RepeatChanges(MatchEngine engine, byte[] tape)
        {
            var hand = new MatchTape(engine, false);
            try
            {
                var reader = new Reader(tape);
                while (reader.More)
                {
                    reader.Number();
                    hand.Apply((Op)reader.Byte(), reader, true);
                }
            }
            catch (Exception e) when (e is IndexOutOfRangeException || e is ArgumentException || e is InvalidOperationException || e is NullReferenceException)
            {
                // grabación cortada: el partido sigue con lo que se pudo leer
            }
        }

        private void Run(int ticks)
        {
            for (int i = 0; i < ticks; i++)
            {
                Tick();
            }
        }

        private void Apply(Op op, Reader r, bool changesOnly = false)
        {
            switch (op)
            {
                case Op.Input:
                case Op.StyledInput:
                    var keys = (Keys)r.Number();
                    var x = (sbyte)r.Byte();
                    var y = (sbyte)r.Byte();
                    bool power = (keys & Keys.Power) != 0;
                    byte shoot = power ? r.Byte() : (byte)0, pass = power ? r.Byte() : (byte)0, cross = power ? r.Byte() : (byte)0;
                    int preset = (keys & Keys.Preset) != 0 ? (sbyte)r.Byte() : 0;
                    bool aim = (keys & Keys.Aim) != 0;
                    sbyte side = aim ? (sbyte)r.Byte() : (sbyte)0;
                    byte height = aim ? r.Byte() : (byte)0;
                    byte strength = op == Op.StyledInput ? r.Byte() : (byte)0;
                    ShotEffect effect = op == Op.StyledInput ? (ShotEffect)r.Byte() : ShotEffect.Natural;
                    if (!changesOnly)
                    {
                        SetInput(Unpack(keys, x, y, shoot, pass, cross, preset, side, height, strength, effect));
                    }

                    break;
                case Op.SkipCelebration when changesOnly: break;
                case Op.SecondHalf when changesOnly: break;
                case Op.Shout when changesOnly: r.Byte(); break;
                case Op.Talk when changesOnly: r.Byte(); break;
                case Op.SkipCelebration: SkipCelebration(); break;
                case Op.Shootout:
                    int count = (int)r.Number() - 1;
                    if (count > MaxOrder)
                    {
                        throw new ArgumentException("Tanda inválida.");
                    }

                    int[] order = count < 0 ? null : new int[count];
                    for (int i = 0; i < count; i++)
                    {
                        order[i] = (int)r.Number();
                    }

                    int first = r.Byte();
                    if (!changesOnly)
                    {
                        BeginShootout(order, first);
                    }

                    break;
                case Op.Shout: Shout((TouchlineShout)r.Byte()); break;
                case Op.SecondHalf: StartSecondHalf(); break;
                case Op.Tactics: SetTactics((Mentality)(sbyte)r.Byte(), (PressLevel)(sbyte)r.Byte()); break;
                case Op.Talk: GiveTeamTalk((TeamTalk)r.Byte(), out _); break;
                case Op.SetPieces: SetSetPieces((CornerRoutine)r.Byte(), (SetPieceMarking)r.Byte(), (FreeKickRoutine)r.Byte()); break;
                case Op.Takers:
                    var duty = (TakerDuty)r.Byte();
                    var ids = new int[Math.Min(MaxOrder, r.Number())];
                    for (int i = 0; i < ids.Length; i++)
                    {
                        ids[i] = unchecked((int)r.Number());
                    }

                    SetTakers(duty, ids);
                    break;
                case Op.NextTaker: NextTaker(); break;
                case Op.Swap: SwapPositions(PlayerAt(r.Byte()), PlayerAt(r.Byte())); break;
                case Op.Substitution: RequestSubstitution(PlayerAt(r.Byte()), (int)r.Number()); break;
                case Op.ManMark: SetManMark(PlayerAt(r.Byte()), PlayerAt(r.Byte())); break;
                case Op.Formation: SetFormation(Formations.Find(r.Text())); break;
                case Op.DefensiveFormation: SetDefensiveFormation(Formations.Find(r.Text())); break;
                case Op.PassAssist: SetPassAssist(Real(r)); break;
                case Op.Pace: SetPace(Real(r)); break;
                case Op.Style: SetStyle(ReadStyle(r)); break;
                case Op.CancelChanges: CancelSubstitutions(); break;
                case Op.CancelChange: CancelSubstitution(PlayerAt(r.Byte())); break;
                default: throw new ArgumentException("Orden desconocida.");
            }
        }

        private static float Real(Reader r) => BitConverter.Int32BitsToSingle(r.Byte() | r.Byte() << 8 | r.Byte() << 16 | r.Byte() << 24);

        private MatchPlayer PlayerAt(byte index) => index == byte.MaxValue ? null : _engine.Players[index];

        // ------------------------------------------------------------------ formato

        private static sbyte Steps(float v) => (sbyte)MathF.Round(MathUtil.Clamp(v, -1f, 1f) * StickSteps);

        private static byte Level(float v) => (byte)MathF.Round(MathUtil.Clamp01(v) * PowerSteps);

        /// <summary>El mismo pedido después de pasar por la cinta: lo que un botón nuevo no agregue acá se pierde en el partido (las pruebas revisan todos los campos).</summary>
        internal static MatchInput RoundTrip(in MatchInput i) => Unpack(Pack(i), 0, 0, Level(i.ShootPower), Level(i.PassPower), Level(i.CrossPower), i.TacticStep, 0, 0, Level(i.CurveStrength), i.Effect);

        private static Keys Pack(in MatchInput i)
        {
            Keys k = Keys.None;
            if (i.Sprint) k |= Keys.Sprint;
            if (i.Press) k |= Keys.Press;
            if (i.SecondPress) k |= Keys.SecondPress;
            if (i.Contain) k |= Keys.Contain;
            if (i.Shield) k |= Keys.Shield;
            if (i.Lob) k |= Keys.Lob;
            if (i.Finesse) k |= Keys.Finesse;
            if (i.Pass) k |= Keys.Pass;
            if (i.Through) k |= Keys.Through;
            if (i.Cross) k |= Keys.Cross;
            if (i.Shoot) k |= Keys.Shoot;
            if (i.Tackle) k |= Keys.Tackle;
            if (i.Switch) k |= Keys.Switch;
            if (i.Slide) k |= Keys.Slide;
            if (i.Clear) k |= Keys.Clear;
            if (i.Keeper) k |= Keys.Keeper;
            if (i.SkipWait) k |= Keys.SkipWait;
            if (i.Skill) k |= Keys.Skill;
            if (i.Charge) k |= Keys.Charge;
            if (i.Call) k |= Keys.Call;
            if (i.OneTwo) k |= Keys.OneTwo;
            if (i.Drop) k |= Keys.Drop;
            if (i.Rush) k |= Keys.Rush;
            if (i.ShootHeld) k |= Keys.ShootHeld;
            if (i.PassHeld) k |= Keys.PassHeld;
            if (i.TacticStep != 0) k |= Keys.Preset;
            if (i.HasAim) k |= Keys.Aim;
            if (i.Dive) k |= Keys.Dive;
            if (i.Strike) k |= Keys.Strike;
            if (i.Curve != 0) k |= i.Curve > 0 ? Keys.CurveLeft : Keys.CurveRight;
            if (Level(i.ShootPower) != 0 || Level(i.PassPower) != 0 || Level(i.CrossPower) != 0) k |= Keys.Power;
            return k;
        }

        private static MatchInput Unpack(Keys k, sbyte x, sbyte y, byte shoot, byte pass, byte cross, int preset, sbyte side, byte height, byte strength, ShotEffect effect) => new MatchInput
        {
            Move = new Vec2(x / StickSteps, y / StickSteps), ShootPower = shoot / PowerSteps, PassPower = pass / PowerSteps, CrossPower = cross / PowerSteps, TacticStep = preset,
            Sprint = (k & Keys.Sprint) != 0, Press = (k & Keys.Press) != 0, SecondPress = (k & Keys.SecondPress) != 0, Contain = (k & Keys.Contain) != 0,
            Shield = (k & Keys.Shield) != 0, Lob = (k & Keys.Lob) != 0, Finesse = (k & Keys.Finesse) != 0, Pass = (k & Keys.Pass) != 0, Through = (k & Keys.Through) != 0,
            Cross = (k & Keys.Cross) != 0, Shoot = (k & Keys.Shoot) != 0, Tackle = (k & Keys.Tackle) != 0, Switch = (k & Keys.Switch) != 0, Slide = (k & Keys.Slide) != 0,
            Clear = (k & Keys.Clear) != 0, Keeper = (k & Keys.Keeper) != 0, SkipWait = (k & Keys.SkipWait) != 0, Skill = (k & Keys.Skill) != 0, Charge = (k & Keys.Charge) != 0,
            Call = (k & Keys.Call) != 0, OneTwo = (k & Keys.OneTwo) != 0, Drop = (k & Keys.Drop) != 0, Rush = (k & Keys.Rush) != 0,
            ShootHeld = (k & Keys.ShootHeld) != 0, PassHeld = (k & Keys.PassHeld) != 0,
            HasAim = (k & Keys.Aim) != 0, Dive = (k & Keys.Dive) != 0, Strike = (k & Keys.Strike) != 0, Curve = (k & Keys.CurveLeft) != 0 ? 1 : (k & Keys.CurveRight) != 0 ? -1 : 0,
            CurveStrength = strength / PowerSteps, Effect = effect,
            AimSide = (k & Keys.Aim) != 0 ? side / StickSteps : 0f, AimHeight = (k & Keys.Aim) != 0 ? height / PowerSteps : 0f
        };

        // Solo lo que el motor mantiene de un cuadro a otro: con eso igual y sin impulsos, repetir la llamada no cambia nada.
        private static bool Same(in MatchInput a, in MatchInput b) => a.Move.X == b.Move.X && a.Move.Y == b.Move.Y && a.ShootPower == b.ShootPower && a.AimSide == b.AimSide && a.AimHeight == b.AimHeight
            && a.CurveStrength == b.CurveStrength && a.Effect == b.Effect
            && (Pack(a) & Keys.Held) == (Pack(b) & Keys.Held);

        private void Begin(Op op)
        {
            Number((uint)_gap);
            _gap = 0;
            Byte((byte)op);
        }

        private void Byte(byte value)
        {
            if (!_recording)
            {
                return;
            }

            if (_length == _data.Length)
            {
                Array.Resize(ref _data, 2 * _data.Length);
            }

            _data[_length++] = value;
        }

        // Entero de largo variable: siete bits por byte.
        private void Number(uint value)
        {
            for (; value > 0x7F; value >>= 7)
            {
                Byte((byte)(value | 0x80));
            }

            Byte((byte)value);
        }

        private void Player(MatchPlayer player) => Byte(player == null ? byte.MaxValue : (byte)Array.IndexOf(_engine.Players, player));

        private void Name(Formation formation) => Text(formation == null ? string.Empty : formation.Name);

        private void Text(string value)
        {
            byte[] text = Encoding.UTF8.GetBytes(value ?? string.Empty);
            Number((uint)text.Length);
            for (int i = 0; i < text.Length; i++)
            {
                Byte(text[i]);
            }
        }

        private sealed class Reader
        {
            private readonly byte[] _source;
            private int _at;

            public Reader(byte[] source)
            {
                _source = source ?? throw new ArgumentNullException(nameof(source));
            }

            public bool More => _at < _source.Length;

            public byte Byte() => _source[_at++];

            public uint Number()
            {
                uint value = 0;
                for (int shift = 0; shift < 32; shift += 7)
                {
                    byte b = Byte();
                    value |= (uint)(b & 0x7F) << shift;
                    if (b < 0x80)
                    {
                        return value;
                    }
                }

                throw new ArgumentException("Número inválido.");
            }

            public string Text()
            {
                int length = (int)Number();
                string text = Encoding.UTF8.GetString(_source, _at, length);
                _at += length;
                return text;
            }
        }
    }
}

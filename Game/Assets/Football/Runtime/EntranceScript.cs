using UnityEngine;

namespace Football.Game
{
    /// <summary>Tomas de la entrada de los equipos; el orden lo pone cada versión (<see cref="EntranceScript"/>).</summary>
    public enum EntranceShot
    {
        /// <summary>Dentro de la manga: la cámara retrocede entre las dos filas que esperan.</summary>
        Faces,
        /// <summary>Dentro de la manga, desde atrás: los dorsales y, al fondo, la luz de la cancha.</summary>
        Backs,
        /// <summary>A ras del césped frente a la manga: salen entre el humo y los papelitos.</summary>
        Out,
        /// <summary>La popular los recibe y despliega el telón.</summary>
        Stand,
        /// <summary>Desde lo alto: las dos filas entran a la cancha y se forman.</summary>
        Sky,
        /// <summary>Formados: la cámara los presenta línea por línea.</summary>
        Lines,
        /// <summary>El saludo de los capitanes y el sorteo.</summary>
        Toss,
        /// <summary>La arenga: el equipo en ronda.</summary>
        Huddle,
        /// <summary>Corren a sus puestos y la cámara baja a la de juego.</summary>
        Kickoff,
        /// <summary>Desde el aire: la cámara baja del cielo del estadio lleno hasta la manga, por donde asoman las filas.</summary>
        Drone,
        /// <summary>De costado, acompañando a las dos filas que caminan con la popular de fondo.</summary>
        Walk,
        /// <summary>El saludo: el visitante pasa delante del local dándose la mano uno por uno.</summary>
        Greet,
        /// <summary>El local sale de la manga a la carrera.</summary>
        Burst,
        /// <summary>El local, de cara a su popular, salta con la gente mientras baja el telón.</summary>
        Popular,
        /// <summary>Dentro de la manga: los dos capitanes, uno al lado del otro, se miden de reojo.</summary>
        Captains,
        /// <summary>A ras del césped: los botines que pisan la cancha.</summary>
        Boots,
        /// <summary>La foto de cada equipo: unos parados y abrazados, los otros agachados.</summary>
        Photo,
        /// <summary>Toma panorámica del estadio antes de bajar a los vestuarios.</summary>
        Stadium
    }

    /// <summary>
    /// Guion de la entrada de los equipos: cuánto dura cada toma, dónde está cada uno y dónde va la cámara. Entre toma y toma hay cortes, como en la televisión, así que cada una
    /// coloca a los protagonistas por su cuenta. Hay cuatro versiones que se turnan (<see cref="SceneRotation"/>); todas presentan las formaciones y hacen el sorteo. Solo cuentas:
    /// no toca objetos de la escena ni reserva memoria una vez armado.
    /// </summary>
    public sealed class EntranceScript
    {
        private const int Kinds = (int)EntranceShot.Stadium + 1, Never = -1;
        private const float FaceField = 90f, FullTurn = 360f, FaceStand = 180f;

        // 0: la de siempre. 1: desde el aire, con el saludo entre los equipos. 2: el local sale a la carrera y festeja con su popular. 3: los capitanes, los botines y la foto.
        private static readonly EntranceShot[][] Orders =
        {
            new[] { EntranceShot.Stadium, EntranceShot.Faces, EntranceShot.Backs, EntranceShot.Out, EntranceShot.Stand, EntranceShot.Sky, EntranceShot.Lines, EntranceShot.Toss, EntranceShot.Huddle, EntranceShot.Kickoff },
            new[] { EntranceShot.Drone, EntranceShot.Walk, EntranceShot.Stand, EntranceShot.Lines, EntranceShot.Greet, EntranceShot.Toss, EntranceShot.Kickoff },
            new[] { EntranceShot.Faces, EntranceShot.Burst, EntranceShot.Popular, EntranceShot.Lines, EntranceShot.Toss, EntranceShot.Huddle, EntranceShot.Kickoff },
            new[] { EntranceShot.Stadium, EntranceShot.Captains, EntranceShot.Boots, EntranceShot.Stand, EntranceShot.Sky, EntranceShot.Lines, EntranceShot.Photo, EntranceShot.Toss, EntranceShot.Kickoff },
            new[] { EntranceShot.Stadium, EntranceShot.Faces, EntranceShot.Burst, EntranceShot.Popular, EntranceShot.Lines, EntranceShot.Toss, EntranceShot.Huddle, EntranceShot.Kickoff }
        };

        private readonly EntranceTuning _t;
        private readonly EntranceShot[] _order;
        private readonly int[] _place = new int[Kinds];
        private readonly float[] _from;
        private readonly float _walkFrom;
        private readonly int _perTeam;
        private readonly float _mouth, _row, _halfLength;
        private readonly PlayerPit _pit; // el local sale por su propio túnel (null = los dos por la manga)

        /// <summary>Versiones de la entrada: la de siempre y tres más.</summary>
        public static int Variants => Orders.Length - 1;

        internal const int BocaWelcome = 4;

        /// <summary>La toma es dentro de la manga: la cancha se oye apagada y no se ve la tribuna.</summary>
        /// <param name="shot">Toma.</param>
        public static bool Inside(EntranceShot shot) => shot == EntranceShot.Faces || shot == EntranceShot.Backs || shot == EntranceShot.Captains;

        /// <summary>Arma el guion.</summary>
        /// <param name="tuning">Ajustes.</param>
        /// <param name="variant">Versión (0 a <see cref="Variants"/> − 1).</param>
        /// <param name="perTeam">Jugadores por equipo.</param>
        /// <param name="lines">Líneas que se presentan, sumando los dos equipos.</param>
        /// <param name="halfLength">Medio largo de la cancha (m).</param>
        /// <param name="halfWidth">Medio ancho de la cancha (m).</param>
        /// <param name="pit">Túnel propio del local, si tiene.</param>
        public EntranceScript(EntranceTuning tuning, int variant, int perTeam, int lines, float halfLength, float halfWidth, PlayerPit pit = null)
        {
            _t = tuning;
            _pit = pit;
            _perTeam = perTeam;
            _halfLength = halfLength;
            _mouth = MouthOf(tuning, halfWidth);
            _row = -(halfWidth - tuning.RowInset);
            LineSeconds = Mathf.Min(tuning.LineSeconds, tuning.LinesMost / Mathf.Max(1, lines));
            float[] seconds = // en el orden de EntranceShot
            {
                tuning.FacesSeconds, tuning.BacksSeconds, tuning.OutSeconds, tuning.StandSeconds, tuning.SkySeconds, lines * LineSeconds, tuning.TossSeconds, tuning.HuddleSeconds, tuning.RunSeconds,
                tuning.DroneSeconds, tuning.WalkSeconds, tuning.GreetSeconds, tuning.BurstSeconds, tuning.PopularSeconds, tuning.CaptainsSeconds, tuning.BootsSeconds, tuning.PhotoSeconds * 2f, 2.8f
            };
            if (_pit != null)
            {
                float tail = -_pit.FileAt(perTeam - 1, 0f);
                float fieldArrival = (tail + _pit.OnPitch) / tuning.WalkSpeed;
                if (variant == 1) seconds[(int)EntranceShot.Stand] = Mathf.Max(tuning.StandSeconds,
                    fieldArrival - tuning.DroneWalkLead - tuning.WalkSeconds);
                seconds[(int)EntranceShot.Burst] = Mathf.Max(tuning.BurstSeconds,
                    (tuning.BurstFirst + (perTeam - 1) * tuning.BurstGap + _pit.OnPitch) / tuning.BurstSpeed);
            }

            _order = Orders[Mathf.Clamp(variant, 0, Orders.Length - 1)];
            _from = new float[_order.Length + 1];
            for (int i = 0; i < Kinds; i++)
            {
                _place[i] = Never;
            }

            for (int i = 0; i < _order.Length; i++)
            {
                _place[(int)_order[i]] = i;
                _from[i + 1] = _from[i] + seconds[(int)_order[i]];
            }

            int welcome = 0;
            while (_order[welcome] == EntranceShot.Stadium || Inside(_order[welcome]))
            {
                welcome++;
            }

            Welcome = _order[welcome];
            _walkFrom = Has(EntranceShot.Burst) ? float.MaxValue : Has(EntranceShot.Drone) ? From(EntranceShot.Walk) - tuning.DroneWalkLead : From(Welcome) - tuning.WalkLead; // a la carrera, nadie camina en fila
        }

        /// <summary>Primera toma en la cancha: ahí explota la gente y empiezan el humo y los papelitos.</summary>
        public EntranceShot Welcome { get; }

        /// <summary>Primera toma del guion.</summary>
        public EntranceShot First => _order[0];

        /// <summary>La versión incluye esa toma.</summary>
        /// <param name="shot">Toma.</param>
        public bool Has(EntranceShot shot) => _place[(int)shot] != Never;

        /// <summary>Una toma va antes que otra en esta versión.</summary>
        /// <param name="shot">Toma.</param>
        /// <param name="other">La otra.</param>
        public bool Before(EntranceShot shot, EntranceShot other) => _place[(int)shot] < _place[(int)other];

        /// <summary>Segundo en que la popular aparece en cámara: el telón baja un poco antes.</summary>
        public float StandFrom => From(Has(EntranceShot.Stand) ? EntranceShot.Stand : EntranceShot.Popular);

        /// <summary>Boca de la manga, a lo ancho de la cancha (m).</summary>
        /// <param name="tuning">Ajustes.</param>
        /// <param name="halfWidth">Medio ancho de la cancha (m).</param>
        public static float MouthOf(EntranceTuning tuning, float halfWidth) => -(halfWidth + tuning.MouthOutside);

        /// <summary>Lo que dura toda la entrada (s).</summary>
        public float Seconds => _from[_order.Length];

        /// <summary>Lo que se presenta cada línea (s).</summary>
        public float LineSeconds { get; }

        /// <summary>Boca de la manga, a lo ancho de la cancha (m).</summary>
        public float Mouth => _mouth;

        /// <summary>Dónde se forman, a lo ancho de la cancha (m).</summary>
        public float Row => _row;

        /// <summary>Segundo en que empieza una toma de esta versión.</summary>
        /// <param name="shot">Toma (ver <see cref="Has"/>).</param>
        public float From(EntranceShot shot) => _from[_place[(int)shot]];

        /// <summary>Toma que corresponde a un momento.</summary>
        /// <param name="time">Segundos desde que empezó la entrada.</param>
        /// <param name="into">Segundos que lleva esa toma.</param>
        public EntranceShot At(float time, out float into)
        {
            int shot = _order.Length - 1;
            while (shot > 0 && time < _from[shot])
            {
                shot--;
            }

            into = time - _from[shot];
            return _order[shot];
        }

        /// <summary>Lo que avanzó la fila desde que se puso en marcha (m): arranca un poco antes del corte a la cancha.</summary>
        /// <param name="time">Segundos desde que empezó la entrada.</param>
        public float Advance(float time) => _t.WalkSpeed * Mathf.Max(0f, time - _walkFrom);

        /// <summary>Lugar en la fila: adentro de la manga, dos filas parejas detrás de los árbitros.</summary>
        /// <param name="side">Fila: 1 la del local, −1 la del visitante.</param>
        /// <param name="rank">Puesto en la fila (0 = el capitán).</param>
        /// <param name="advance">Lo que avanzaron (m).</param>
        public Vector2 File(float side, int rank, float advance)
        {
            float uneven = ((rank * 7 + (side > 0f ? 3 : 0)) % 5 - 2) * _t.FileUneven;
            return new Vector2(side * _t.FileOffset + uneven, _mouth - _t.FileFirst - rank * _t.FileGap + uneven + advance);
        }

        /// <summary>Lugar en la fila y hacia dónde camina: el local, por su túnel si lo tiene.</summary>
        /// <param name="side">1 la del local, −1 la del visitante.</param>
        /// <param name="rank">Puesto (0 = el capitán).</param>
        /// <param name="advance">Lo que avanzaron (m).</param>
        /// <param name="heading">Recibe hacia dónde mira.</param>
        /// <param name="outside">Recibe los metros que lleva afuera (negativo: todavía adentro).</param>
        public Vector2 Queue(float side, int rank, float advance, out float heading, out float outside)
        {
            heading = FaceField;
            if (side > 0f && _pit != null)
            {
                outside = _pit.FileAt(rank, advance);
                return _pit.At(outside, 0f, out heading);
            }

            Vector2 at = File(side, rank, advance);
            outside = at.y - _mouth;
            return at;
        }

        /// <summary>De dónde salen hacia la formación en la toma desde lo alto: el que seguía bajo tierra ya está arriba (hubo un corte).</summary>
        /// <param name="side">1 la del local, −1 la del visitante.</param>
        /// <param name="rank">Puesto (0 = el capitán).</param>
        public Vector2 JoinFrom(float side, int rank)
        {
            float advance = Advance(From(EntranceShot.Sky));
            return side > 0f && _pit != null ? _pit.At(_pit.FileAt(rank, advance), 0f, out _) : File(side, rank, advance);
        }

        /// <summary>En la toma aérea el local termina de subir antes de formar.</summary>
        public Vector2 Join(float side, int rank, int slot, float into, out float heading, out float speed)
        {
            Vector2 target = Slot(side, slot);
            float duration = _t.SkySeconds;
            if (side <= 0f || _pit == null)
                return Travel(JoinFrom(side, rank), target, duration - into, duration, _t.JoinSpeed, out heading, out speed);

            float start = _pit.FileAt(rank, Advance(From(EntranceShot.Sky)));
            if (start >= _pit.OnPitch)
                return Travel(_pit.At(start, 0f, out _), target, duration - into, duration, _t.JoinSpeed, out heading, out speed);

            Vector2 gate = _pit.At(_pit.OnPitch, 0f, out _);
            float tunnelDistance = _pit.OnPitch - start;
            // En el túnel todos avanzan a la misma velocidad, así se conserva el orden de la fila.
            float tail = _pit.OnPitch - _pit.FileAt(_perTeam - 1, Advance(From(EntranceShot.Sky)));
            float tunnelTime = duration * 0.65f;
            speed = Mathf.Max(1f, tail / tunnelTime);
            float gateTime = tunnelDistance / speed;
            if (into < gateTime)
                return _pit.At(start + speed * into, 0f, out heading);

            return Travel(gate, target, duration - into, duration - gateTime, float.MaxValue, out heading, out speed);
        }

        /// <summary>Lugar de los árbitros al frente de las dos filas.</summary>
        /// <param name="official">0 el árbitro, 1 y 2 los asistentes.</param>
        /// <param name="advance">Lo que avanzaron (m).</param>
        public Vector2 OfficialFile(int official, float advance) => new Vector2(OfficialSide(official) * _t.OfficialGap, _mouth - (official == 0 ? _t.OfficialFirst : _t.OfficialFirst + _t.OfficialBehind) + advance);

        private static float OfficialSide(int official) => official == 0 ? 0f : official == 1 ? -1f : 1f;

        /// <summary>Lugar en la formación, frente a la cámara.</summary>
        /// <param name="side">1 el local, −1 el visitante.</param>
        /// <param name="place">Orden dentro del equipo (0 = arquero).</param>
        public Vector2 Slot(float side, int place) => new Vector2(SlotX(side, place), _row);

        /// <summary>Lugar a lo largo de la fila (también entre dos jugadores).</summary>
        /// <param name="side">1 el local, −1 el visitante.</param>
        /// <param name="place">Orden dentro del equipo.</param>
        public float SlotX(float side, float place) => side * (_t.TeamCenter + (place - (_perTeam - 1) * 0.5f) * _t.RowGap); // los dos arqueros, junto a los árbitros

        /// <summary>Lugar de los árbitros formados, entre los dos equipos.</summary>
        /// <param name="official">0 el árbitro, 1 y 2 los asistentes.</param>
        public Vector2 OfficialSlot(int official) => new Vector2(OfficialSide(official) * _t.OfficialRowGap, _row - (official == 0 ? 0f : _t.OfficialRowBack));

        /// <summary>Lugar de los árbitros en el sorteo.</summary>
        /// <param name="official">0 el árbitro, 1 y 2 los asistentes.</param>
        public Vector2 OfficialToss(int official) => new Vector2(OfficialSide(official) * _t.TossOfficialGap, official == 0 ? _t.TossReferee : _t.TossReferee + _t.TossOfficialBack);

        /// <summary>Lugar de los capitanes en el sorteo, uno frente al otro.</summary>
        /// <param name="side">1 el local, −1 el visitante.</param>
        public Vector2 Captain(float side) => new Vector2(side * _t.TossGap * 0.5f, 0f);

        /// <summary>Centro de la ronda de un equipo.</summary>
        /// <param name="half">Mitad de la cancha del equipo (−1 o 1).</param>
        public Vector2 HuddleCentre(float half) => new Vector2(half * _halfLength * _t.HuddleAlong, _t.HuddleAcross);

        /// <summary>Lugar en la ronda.</summary>
        /// <param name="half">Mitad de la cancha del equipo (−1 o 1).</param>
        /// <param name="place">Orden dentro del equipo.</param>
        /// <param name="heading">Recibe hacia dónde mira: el centro de la ronda.</param>
        public Vector2 Ring(float half, int place, out float heading)
        {
            float angle = (place + 0.5f) * FullTurn / _perTeam, rad = angle * Mathf.Deg2Rad;
            heading = angle + FullTurn * 0.5f;
            return HuddleCentre(half) + new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * _t.HuddleRadius;
        }

        /// <summary>El local sale corriendo de la manga y se abre hacia su popular.</summary>
        /// <param name="rank">Puesto (0 = el capitán).</param>
        /// <param name="into">Segundos que lleva la toma.</param>
        /// <param name="heading">Recibe hacia dónde corre.</param>
        public Vector2 Sprint(int rank, float into, out float heading)
        {
            float outside = _t.BurstSpeed * into - _t.BurstFirst - rank * _t.BurstGap, open = Mathf.Max(0f, outside);
            if (_pit != null)
            {
                Vector2 at = _pit.At(outside, 0f, out heading);
                float past = Mathf.Max(0f, outside - _pit.OnPitch);
                heading = past > 0f ? Mathf.Atan2(1f, -2f * _t.BurstBend * past) * Mathf.Rad2Deg : heading;
                return at - new Vector2(_t.BurstBend * past * past, 0f);
            }

            heading = Mathf.Atan2(1f, -2f * _t.BurstBend * open) * Mathf.Rad2Deg;
            return new Vector2((rank % 2 == 0 ? _t.BurstLane : -_t.BurstLane) - _t.BurstBend * open * open, _mouth + outside);
        }

        /// <summary>Lugar del local frente a su popular, en fila y de cara a la gente.</summary>
        /// <param name="place">Orden dentro del equipo.</param>
        /// <param name="heading">Recibe hacia dónde mira.</param>
        public Vector2 FacingPopular(int place, out float heading)
        {
            heading = FaceStand;
            return new Vector2(-_halfLength + _t.PopularFrom + (place % 2 == 0 ? 0f : _t.PopularStagger), (place - (_perTeam - 1) * 0.5f) * _t.PopularGap);
        }

        /// <summary>El saludo: por dónde va el primero de la fila que pasa (m, a lo largo).</summary>
        /// <param name="into">Segundos que lleva la toma.</param>
        public float GreetLead(float into) => _t.GreetFrom + _t.GreetSpeed * into;

        /// <summary>El saludo: lugar de uno de los que pasan delante de la otra fila.</summary>
        /// <param name="rank">Puesto (0 = el capitán).</param>
        /// <param name="into">Segundos que lleva la toma.</param>
        public Vector2 Greeting(int rank, float into) => new Vector2(GreetLead(into) - rank * _t.RowGap + ((rank * 7) % 5 - 2) * _t.GreetUneven, _row + _t.GreetGap);

        /// <summary>El saludo: a cuántos metros a lo largo está el más cercano de los que pasan (positivo = más adelante).</summary>
        /// <param name="x">Lugar del que está formado (m, a lo largo).</param>
        /// <param name="into">Segundos que lleva la toma.</param>
        public float NearestGreeting(float x, float into)
        {
            int rank = Mathf.Clamp(Mathf.RoundToInt((GreetLead(into) - x) / _t.RowGap), 0, _perTeam - 1);
            return Greeting(rank, into).x - x;
        }

        /// <summary>El saludo: a cuántos metros a lo largo está el más cercano de los formados (positivo = más adelante).</summary>
        /// <param name="x">Lugar del que pasa (m, a lo largo).</param>
        public float NearestSlot(float x)
        {
            int place = Mathf.Clamp(Mathf.RoundToInt((x - SlotX(1f, 0f)) / _t.RowGap), 0, _perTeam - 1);
            return SlotX(1f, place) - x;
        }

        /// <summary>Lugar en la foto del equipo: atrás, parados y abrazados; adelante, agachados.</summary>
        /// <param name="side">1 el local, −1 el visitante.</param>
        /// <param name="place">Orden dentro del equipo (el arquero va parado).</param>
        /// <param name="standing">Recibe si va parado.</param>
        /// <param name="index">Recibe el puesto en su hilera (0 = la punta del lado de las X menores).</param>
        /// <param name="count">Recibe cuántos hay en esa hilera.</param>
        public Vector2 InPhoto(float side, int place, out bool standing, out int index, out int count)
        {
            int front = _perTeam / 2, back = _perTeam - front;
            standing = place < back;
            index = standing ? place : place - back;
            count = standing ? back : front;
            return new Vector2(side * _t.TeamCenter + (index - (count - 1) * 0.5f) * (standing ? _t.PhotoGap : _t.PhotoFrontGap), _row + _t.PhotoAhead + (standing ? 0f : _t.PhotoFront));
        }

        /// <summary>Distancia entre uno y el de al lado en la ronda (m).</summary>
        public float RingGap => 2f * _t.HuddleRadius * Mathf.Sin(Mathf.PI / _perTeam);

        /// <summary>A qué equipo se le saca la foto: primero al local (1) y después al visitante (−1).</summary>
        /// <param name="into">Segundos que lleva la toma.</param>
        public float PhotoSide(float into) => into < _t.PhotoSeconds ? 1f : -1f;

        /// <summary>
        /// Camino de un punto a otro para llegar justo al final de la toma: el que está demasiado lejos arranca más cerca (hubo un corte, nadie lo ve).
        /// </summary>
        /// <param name="from">De dónde viene.</param>
        /// <param name="to">A dónde llega.</param>
        /// <param name="left">Segundos que faltan.</param>
        /// <param name="total">Segundos de la caminata.</param>
        /// <param name="speed">Velocidad máxima (m/s).</param>
        /// <param name="heading">Recibe hacia dónde va.</param>
        /// <param name="pace">Recibe la velocidad (m/s; 0 si ya llegó).</param>
        public static Vector2 Travel(Vector2 from, Vector2 to, float left, float total, float speed, out float heading, out float pace)
        {
            Vector2 way = from - to;
            float distance = way.magnitude;
            pace = Mathf.Min(speed, distance / Mathf.Max(total, 0.1f));
            heading = distance > 0.01f ? Mathf.Atan2(-way.y, -way.x) * Mathf.Rad2Deg : FaceField;
            if (left <= 0f || distance <= 0.01f)
            {
                pace = 0f;
                return to;
            }

            return to + way / distance * Mathf.Min(distance, pace * left);
        }

        /// <summary>Cámara de una toma (menos la presentación por líneas y la vuelta al juego, que dependen de la formación y de la cámara de juego).</summary>
        /// <param name="shot">Toma.</param>
        /// <param name="into">Segundos que lleva.</param>
        /// <param name="advance">Lo que avanzó la fila (m).</param>
        /// <param name="half">Mitad de la cancha del local (−1 o 1).</param>
        /// <param name="position">Recibe dónde está la cámara.</param>
        /// <param name="lookAt">Recibe hacia dónde mira.</param>
        public void Camera(EntranceShot shot, float into, float advance, float half, out Vector3 position, out Vector3 lookAt)
        {
            float u = Mathf.Clamp01(into / Mathf.Max(0.1f, _from[_place[(int)shot] + 1] - From(shot))), ease = Mathf.SmoothStep(0f, 1f, u);
            if (_pit != null && _pit.Camera(shot, u, advance, _perTeam, _t, out position, out lookAt))
            {
                return;
            }

            switch (shot)
            {
                case EntranceShot.Stadium:
                    // Plano de apertura alto y en diagonal: en cuadro quedan el campo y las dos cabeceras.
                    float width = Mathf.Abs(_row) + _t.RowInset;
                    position = new Vector3(-_halfLength * Mathf.Lerp(1.24f, 1.04f, ease),
                        _halfLength * Mathf.Lerp(1.22f, 1.08f, ease), width * Mathf.Lerp(1.54f, 1.40f, ease));
                    lookAt = new Vector3(0f, 1.5f, 0f);
                    break;
                case EntranceShot.Faces:
                    // Entre las dos filas, de espaldas a la salida: va descubriendo caras hasta los capitanes.
                    float depth = Mathf.Lerp(_t.FacesFrom, _t.FacesTo, u);
                    position = new Vector3(_t.FacesSway * Mathf.Sin(u * Mathf.PI * 2f), _t.FacesHeight, _mouth - depth);
                    lookAt = new Vector3(0f, _t.FacesHeight - _t.FacesDip, _mouth - depth - _t.FacesAhead);
                    break;
                case EntranceShot.Backs:
                    float back = _t.FileFirst + (_perTeam - 1) * _t.FileGap + Mathf.Lerp(_t.BacksBehind, _t.BacksBehindTo, ease);
                    position = new Vector3(0f, _t.BacksHeight, _mouth - back + advance);
                    lookAt = new Vector3(0f, _t.BacksLook, _mouth);
                    break;
                case EntranceShot.Out:
                    position = new Vector3(Mathf.Lerp(_t.OutSide, _t.OutSideTo, ease), Mathf.Lerp(_t.OutHeight, _t.OutHeightTo, ease), _mouth + Mathf.Lerp(_t.OutDistance, _t.OutDistanceTo, ease));
                    lookAt = new Vector3(_t.OutLookSide * ease, Mathf.Lerp(_t.OutLook, _t.OutLookTo, ease), _mouth + _t.OutLookAhead * ease);
                    break;
                case EntranceShot.Stand:
                    // De los hinchas de la primera fila a toda la popular: la cámara retrocede y sube mientras baja el telón.
                    position = new Vector3(-_halfLength + Mathf.Lerp(_t.StandDistance, _t.StandDistanceTo, ease), Mathf.Lerp(_t.StandHeight, _t.StandHeightTo, ease), Mathf.Lerp(_t.StandAlong, 0f, ease));
                    lookAt = new Vector3(-_halfLength - _t.StandDepth, Mathf.Lerp(_t.StandLook, _t.StandLookTo, ease), Mathf.Lerp(_t.StandAlong, 0f, ease));
                    break;
                case EntranceShot.Sky:
                    position = Vector3.Lerp(_t.SkyFrom, _t.SkyTo, ease) + new Vector3(0f, 0f, _mouth);
                    lookAt = new Vector3(0f, _t.SkyLook, Mathf.Lerp(_mouth + _t.SkyAhead, _row, ease));
                    break;
                case EntranceShot.Drone:
                    position = Vector3.Lerp(_t.DroneFrom, _t.DroneTo, ease) + new Vector3(0f, 0f, _mouth);
                    lookAt = new Vector3(0f, Mathf.Lerp(_t.DroneLookFrom, _t.DroneLook, ease), _mouth + _t.DroneAhead * (1f - ease));
                    if (_pit != null)
                    {
                        position.x += _pit.Exit; // baja sobre la escalera del local
                        lookAt.x += _pit.Exit;
                    }

                    break;
                case EntranceShot.Walk:
                    // De costado, a la par de los primeros, con la cabecera del local de fondo.
                    float lead = _mouth - _t.FileFirst + advance;
                    position = new Vector3(_t.WalkSide, _t.WalkHeight, lead + Mathf.Lerp(_t.WalkAhead, _t.WalkAheadTo, u));
                    lookAt = new Vector3(0f, _t.WalkLook, lead - _t.WalkBack);
                    break;
                case EntranceShot.Greet:
                    // De frente a los que vienen, con las dos filas a los costados; la cámara retrocede a la par.
                    float first = GreetLead(into);
                    position = new Vector3(first + _t.GreetDistance, _t.GreetHeight, _row + _t.GreetGap + _t.GreetSide);
                    lookAt = new Vector3(first - _t.GreetBehind, _t.GreetLook, _row + _t.GreetGap * 0.5f);
                    break;
                case EntranceShot.Burst:
                    position = new Vector3(Mathf.Lerp(_t.BurstSide, _t.BurstSideTo, ease), Mathf.Lerp(_t.BurstHeight, _t.BurstHeightTo, ease), _mouth + Mathf.Lerp(_t.BurstDistance, _t.BurstDistanceTo, ease));
                    lookAt = new Vector3(-_t.BurstLook * ease, 1.25f, _mouth + _t.BurstLook * ease);
                    break;
                case EntranceShot.Popular:
                    // Detrás de los jugadores: las espaldas, el telón y toda la popular.
                    position = new Vector3(-_halfLength + _t.PopularFrom + Mathf.Lerp(_t.PopularBehind, _t.PopularBehindTo, ease), Mathf.Lerp(_t.PopularHeight, _t.PopularHeightTo, ease), Mathf.Lerp(_t.PopularAlong, 0f, ease));
                    lookAt = new Vector3(-_halfLength - _t.StandDepth, Mathf.Lerp(_t.PopularLook, _t.PopularLookTo, ease), 0f);
                    break;
                case EntranceShot.Captains:
                    // De la cara de un capitán a la del otro.
                    position = new Vector3(Mathf.Lerp(-_t.CaptainsSlide, _t.CaptainsSlide, ease), _t.CaptainsHeight, _mouth - _t.FileFirst + advance + _t.CaptainsDistance);
                    lookAt = new Vector3(Mathf.Lerp(_t.CaptainsLook, -_t.CaptainsLook, ease), _t.CaptainsHeight - 0.05f, _mouth - _t.FileFirst + advance);
                    break;
                case EntranceShot.Boots:
                    position = new Vector3(_t.BootsSide, _t.BootsHeight, _mouth + Mathf.Lerp(_t.BootsDistance, _t.BootsDistanceTo, ease));
                    lookAt = new Vector3(0f, Mathf.Lerp(_t.BootsLook, _t.BootsLookTo, ease * ease), _mouth - 0.6f + _t.BootsDistanceTo * 0.35f * ease);
                    break;
                case EntranceShot.Photo:
                    // Desde el lugar de los fotógrafos; el corte entre un equipo y otro es a la mitad.
                    float centre = PhotoSide(into) * _t.TeamCenter, near = Mathf.Repeat(into, _t.PhotoSeconds) / _t.PhotoSeconds;
                    position = new Vector3(centre, _t.PhotoHeight, _row + _t.PhotoAhead + _t.PhotoFront + Mathf.Lerp(_t.PhotoDistance, _t.PhotoDistanceTo, near));
                    lookAt = new Vector3(centre, _t.PhotoLook, _row + _t.PhotoAhead);
                    break;
                case EntranceShot.Toss:
                    float turn = Mathf.Lerp(_t.TossAngle, _t.TossAngleTo, u) * Mathf.Deg2Rad, away = Mathf.Lerp(_t.TossDistance, _t.TossDistanceTo, ease);
                    position = new Vector3(Mathf.Sin(turn) * away, _t.TossHeight, -Mathf.Cos(turn) * away);
                    lookAt = new Vector3(0f, _t.TossLook, 0f);
                    break;
                default:
                    Vector2 c = HuddleCentre(half);
                    if (into < _t.HuddleOrbitSeconds)
                    {
                        float orbit = (_t.HuddleAngle + _t.HuddleOrbit * into) * Mathf.Deg2Rad;
                        position = new Vector3(c.x + half * Mathf.Sin(orbit) * _t.HuddleDistance, _t.HuddleHeight, c.y - Mathf.Cos(orbit) * _t.HuddleDistance);
                        lookAt = new Vector3(c.x, _t.HuddleLook, c.y);
                        break;
                    }

                    // Desde el césped, en el medio de la ronda, mirando para arriba.
                    float spin = (_t.InsideAngle + _t.InsideSpin * (into - _t.HuddleOrbitSeconds)) * Mathf.Deg2Rad;
                    position = new Vector3(c.x - Mathf.Cos(spin) * _t.InsideOff, _t.InsideHeight, c.y - Mathf.Sin(spin) * _t.InsideOff);
                    lookAt = new Vector3(c.x + Mathf.Cos(spin) * _t.InsideLean, _t.InsideLook, c.y + Mathf.Sin(spin) * _t.InsideLean);
                    break;
            }
        }
    }
}

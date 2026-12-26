using UnityEngine;

namespace Football.Game
{
    /// <summary>Tomas de la entrada de los equipos, en orden.</summary>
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
        Kickoff
    }

    /// <summary>
    /// Guion de la entrada de los equipos: cuánto dura cada toma, dónde está cada uno y dónde va la cámara. Entre toma y toma hay cortes, como en la televisión, así que cada una
    /// coloca a los protagonistas por su cuenta. Solo cuentas: no toca objetos de la escena ni reserva memoria una vez armado.
    /// </summary>
    public sealed class EntranceScript
    {
        private const int Shots = (int)EntranceShot.Kickoff + 1;
        private const float FaceField = 90f, FullTurn = 360f;

        private readonly EntranceTuning _t;
        private readonly float[] _from = new float[Shots + 1];
        private readonly int _perTeam;
        private readonly float _mouth, _row, _halfLength;

        /// <summary>Arma el guion.</summary>
        /// <param name="tuning">Ajustes.</param>
        /// <param name="perTeam">Jugadores por equipo.</param>
        /// <param name="lines">Líneas que se presentan, sumando los dos equipos.</param>
        /// <param name="halfLength">Medio largo de la cancha (m).</param>
        /// <param name="halfWidth">Medio ancho de la cancha (m).</param>
        public EntranceScript(EntranceTuning tuning, int perTeam, int lines, float halfLength, float halfWidth)
        {
            _t = tuning;
            _perTeam = perTeam;
            _halfLength = halfLength;
            _mouth = MouthOf(tuning, halfWidth);
            _row = -(halfWidth - tuning.RowInset);
            LineSeconds = Mathf.Min(tuning.LineSeconds, tuning.LinesMost / Mathf.Max(1, lines));
            float[] seconds =
            {
                tuning.FacesSeconds, tuning.BacksSeconds, tuning.OutSeconds, tuning.StandSeconds, tuning.SkySeconds, lines * LineSeconds, tuning.TossSeconds, tuning.HuddleSeconds, tuning.RunSeconds
            };
            for (int i = 0; i < Shots; i++)
            {
                _from[i + 1] = _from[i] + seconds[i];
            }
        }

        /// <summary>Boca de la manga, a lo ancho de la cancha (m).</summary>
        /// <param name="tuning">Ajustes.</param>
        /// <param name="halfWidth">Medio ancho de la cancha (m).</param>
        public static float MouthOf(EntranceTuning tuning, float halfWidth) => -(halfWidth + tuning.MouthOutside);

        /// <summary>Lo que dura toda la entrada (s).</summary>
        public float Seconds => _from[Shots];

        /// <summary>Lo que se presenta cada línea (s).</summary>
        public float LineSeconds { get; }

        /// <summary>Boca de la manga, a lo ancho de la cancha (m).</summary>
        public float Mouth => _mouth;

        /// <summary>Dónde se forman, a lo ancho de la cancha (m).</summary>
        public float Row => _row;

        /// <summary>Segundo en que empieza una toma.</summary>
        /// <param name="shot">Toma.</param>
        public float From(EntranceShot shot) => _from[(int)shot];

        /// <summary>Toma que corresponde a un momento.</summary>
        /// <param name="time">Segundos desde que empezó la entrada.</param>
        /// <param name="into">Segundos que lleva esa toma.</param>
        public EntranceShot At(float time, out float into)
        {
            int shot = Shots - 1;
            while (shot > 0 && time < _from[shot])
            {
                shot--;
            }

            into = time - _from[shot];
            return (EntranceShot)shot;
        }

        /// <summary>Lo que avanzó la fila desde que se puso en marcha (m): arranca un poco antes del corte a la cancha.</summary>
        /// <param name="time">Segundos desde que empezó la entrada.</param>
        public float Advance(float time) => _t.WalkSpeed * Mathf.Max(0f, time - (From(EntranceShot.Out) - _t.WalkLead));

        /// <summary>Lugar en la fila: adentro de la manga, dos filas parejas detrás de los árbitros.</summary>
        /// <param name="side">Fila: 1 la del local, −1 la del visitante.</param>
        /// <param name="rank">Puesto en la fila (0 = el capitán).</param>
        /// <param name="advance">Lo que avanzaron (m).</param>
        public Vector2 File(float side, int rank, float advance)
        {
            float uneven = ((rank * 7 + (side > 0f ? 3 : 0)) % 5 - 2) * _t.FileUneven;
            return new Vector2(side * _t.FileOffset + uneven, _mouth - _t.FileFirst - rank * _t.FileGap + uneven + advance);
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

        /// <summary>Distancia entre uno y el de al lado en la ronda (m).</summary>
        public float RingGap => 2f * _t.HuddleRadius * Mathf.Sin(Mathf.PI / _perTeam);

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
            float u = Mathf.Clamp01(into / Mathf.Max(0.1f, _from[(int)shot + 1] - _from[(int)shot])), ease = Mathf.SmoothStep(0f, 1f, u);
            switch (shot)
            {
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

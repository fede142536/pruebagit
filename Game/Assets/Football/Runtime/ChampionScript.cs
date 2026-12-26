using UnityEngine;

namespace Football.Game
{
    /// <summary>Tomas de la fiesta de campeón, en orden.</summary>
    public enum ChampionShot
    {
        /// <summary>Terminó el partido: corren a abrazarse en el medio de la cancha.</summary>
        Embrace,
        /// <summary>La copa en el atril: el capitán la va a buscar.</summary>
        Cup,
        /// <summary>En el podio: el capitán levanta la copa entre papelitos y humo.</summary>
        Lift,
        /// <summary>El DT levanta la copa en medio de la ronda de sus jugadores.</summary>
        Coach,
        /// <summary>La vuelta olímpica, de costado.</summary>
        Lap,
        /// <summary>La vuelta olímpica, de frente.</summary>
        LapFront,
        /// <summary>De cara a la popular (solo si el campeón es el local).</summary>
        Stand,
        /// <summary>La foto del equipo con la copa.</summary>
        Photo
    }

    /// <summary>
    /// Guion de la fiesta de campeón: cuánto dura cada toma, dónde está cada uno y dónde va la cámara. Entre toma y toma hay cortes, así que cada una coloca a los protagonistas por su
    /// cuenta. Las personas se piden por orden: 0 es el capitán, después los demás jugadores y, al final, el DT. Solo cuentas: no toca la escena ni reserva memoria una vez armado.
    /// </summary>
    public sealed class ChampionScript
    {
        private const int Shots = (int)ChampionShot.Photo + 1;
        private const float FaceCamera = -90f, HalfTurn = 180f, FullTurn = 360f, ArriveFrom = 10f, ArriveSpan = 160f, RingOpening = 118f, HashUnit = 1f / 7f, CaptainSteps = 1.05f;

        private readonly ChampionTuning _t;
        private readonly float[] _from = new float[Shots + 1];
        private readonly int _players, _front;
        private readonly float _halfLength, _lap;

        /// <summary>Arma el guion.</summary>
        /// <param name="tuning">Ajustes.</param>
        /// <param name="players">Jugadores del campeón que siguen en la cancha.</param>
        /// <param name="coach">Está el DT (en calidad gráfica BAJA no hay).</param>
        /// <param name="host">El campeón es el local: la popular festeja con ellos.</param>
        /// <param name="halfLength">Medio largo de la cancha (m).</param>
        /// <param name="halfWidth">Medio ancho de la cancha (m).</param>
        public ChampionScript(ChampionTuning tuning, int players, bool coach, bool host, float halfLength, float halfWidth)
        {
            _t = tuning;
            _players = players;
            _front = Mathf.Min(tuning.FrontRow, Mathf.Max(0, players - 1));
            _halfLength = halfLength;
            _lap = halfWidth - tuning.LapInset;
            People = players + (coach ? 1 : 0);
            HasCoach = coach;
            float[] seconds =
            {
                tuning.EmbraceSeconds, tuning.CupSeconds, tuning.LiftSeconds, tuning.CoachSeconds, tuning.LapSeconds, tuning.LapFrontSeconds, host ? tuning.StandSeconds : 0f, tuning.PhotoSeconds
            };
            for (int i = 0; i < Shots; i++)
            {
                _from[i + 1] = _from[i] + seconds[i];
            }
        }

        /// <summary>Cuántos festejan, con el DT.</summary>
        public int People { get; }

        /// <summary>El último de la lista es el DT.</summary>
        public bool HasCoach { get; }

        /// <summary>Lo que dura toda la fiesta (s).</summary>
        public float Seconds => _from[Shots];

        /// <summary>Centro del escalón de adelante del podio (plano del motor).</summary>
        public Vector2 Podium => new Vector2(0f, _t.PodiumAcross);

        /// <summary>Lugar del atril de la copa (plano del motor).</summary>
        public Vector2 Plinth => new Vector2(0f, _t.PodiumAcross - _t.StandAhead);

        /// <summary>Segundo en que empieza una toma.</summary>
        /// <param name="shot">Toma.</param>
        public float From(ChampionShot shot) => _from[(int)shot];

        /// <summary>Toma que corresponde a un momento.</summary>
        /// <param name="time">Segundos desde que empezó la fiesta.</param>
        /// <param name="into">Segundos que lleva esa toma.</param>
        public ChampionShot At(float time, out float into)
        {
            int shot = Shots - 1;
            while (shot > 0 && time < _from[shot])
            {
                shot--;
            }

            into = time - _from[shot];
            return (ChampionShot)shot;
        }

        /// <summary>Quién tiene la copa en una toma (orden de la persona), o −1 si todavía está en el atril.</summary>
        /// <param name="shot">Toma.</param>
        /// <param name="into">Segundos que lleva.</param>
        public int Holder(ChampionShot shot, float into) =>
            shot == ChampionShot.Embrace || shot == ChampionShot.Cup && into < _t.GrabAt ? -1 : shot == ChampionShot.Coach && HasCoach ? People - 1 : 0;

        /// <summary>Cuánto está levantada la copa (0 = contra el pecho; 1 = en lo más alto).</summary>
        /// <param name="shot">Toma.</param>
        /// <param name="into">Segundos que lleva.</param>
        public float Raised(ChampionShot shot, float into) =>
            shot == ChampionShot.Cup ? 0f : shot == ChampionShot.Lift ? Mathf.SmoothStep(0f, 1f, (into - _t.LiftAt) / _t.LiftRise) : shot == ChampionShot.Photo ? 0f : 1f;

        private static float Hash(int rank) => (rank * 5 + 3) % 7 * HashUnit;

        /// <summary>Orden de adentro hacia afuera: 0 en el medio, 1 a la derecha, 2 a la izquierda, 3 más a la derecha…</summary>
        private static float Fan(int rank) => rank == 0 ? 0f : (rank % 2 == 1 ? 1f : -1f) * ((rank + 1) / 2);

        /// <summary>Lugar de una persona en este instante.</summary>
        /// <param name="shot">Toma.</param>
        /// <param name="into">Segundos que lleva.</param>
        /// <param name="rank">Persona: 0 el capitán, después los demás y al final el DT.</param>
        /// <param name="heading">Recibe hacia dónde mira (grados del motor).</param>
        /// <param name="speed">Recibe a qué velocidad va (m/s).</param>
        /// <param name="height">Recibe la altura del piso donde está parado (m).</param>
        /// <returns>El lugar (plano del motor).</returns>
        public Vector2 Place(ChampionShot shot, float into, int rank, out float heading, out float speed, out float height)
        {
            bool coach = HasCoach && rank == People - 1;
            heading = FaceCamera;
            speed = height = 0f;
            switch (shot)
            {
                case ChampionShot.Embrace:
                    return Hug(_t, into, rank, People, out heading, out speed);
                case ChampionShot.Cup when rank == 0:
                    float target = Plinth.y + _t.StandReach, left = Mathf.Max(0f, _t.GrabAt * CaptainSteps - 0.3f - into);
                    speed = left > 0f ? _t.CaptainWalk : 0f;
                    return new Vector2(0f, target + left * _t.CaptainWalk);
                case ChampionShot.Cup:
                case ChampionShot.Lift:
                case ChampionShot.Photo:
                    return OnPodium(rank, coach, out height);
                case ChampionShot.Coach:
                    return AroundTheCoach(rank, coach, out heading);
                case ChampionShot.Lap:
                case ChampionShot.LapFront:
                    heading = HalfTurn;
                    speed = _t.LapSpeed;
                    float behind = (rank + 1) / 2 * _t.LapGap + (rank == 0 ? 0f : 0.35f * Hash(rank)), aside = rank == 0 ? 0f : (rank % 2 == 1 ? 1f : -1f) * _t.LapSpread * (0.55f + 0.45f * Hash(rank + 2));
                    return new Vector2(Lead(shot, into) + behind, _lap + aside);
                default:
                    heading = HalfTurn;
                    return new Vector2(-_halfLength + _t.StandBefore + 0.35f * Hash(rank), _t.StandAlong + Fan(rank) * _t.StandGap);
            }
        }

        /// <summary>El que va primero en la vuelta olímpica, a lo largo de la cancha.</summary>
        private float Lead(ChampionShot shot, float into) => _t.LapFrom - _t.LapSpeed * (shot == ChampionShot.LapFront ? _t.LapSeconds + into : into);

        /// <summary>Vienen corriendo del fondo y se tiran a la montonera, en el centro del plano.</summary>
        /// <param name="t">Ajustes del abrazo.</param>
        /// <param name="into">Segundos que lleva.</param>
        /// <param name="rank">Persona.</param>
        /// <param name="people">Cuántos se abrazan.</param>
        /// <param name="heading">Recibe hacia dónde mira (grados del motor).</param>
        /// <param name="speed">Recibe a qué velocidad viene (m/s).</param>
        /// <returns>El lugar, desde el centro de la montonera (m).</returns>
        internal static Vector2 Hug(ChampionTuning t, float into, int rank, int people, out float heading, out float speed)
        {
            bool inside = rank < t.EmbraceInside;
            int place = inside ? rank : rank - t.EmbraceInside, count = Mathf.Max(1, inside ? Mathf.Min(people, t.EmbraceInside) : people - t.EmbraceInside);
            float ring = (place + (inside ? 0.25f : 0.5f)) * FullTurn / count * Mathf.Deg2Rad, come = (ArriveFrom + ArriveSpan * (rank * 4 % people) / Mathf.Max(1, people - 1)) * Mathf.Deg2Rad;
            Vector2 spot = new Vector2(Mathf.Cos(ring), Mathf.Sin(ring)) * (inside ? t.EmbraceInner : t.EmbraceOuter), start = new Vector2(Mathf.Cos(come), Mathf.Sin(come)) * t.EmbraceFrom;
            Vector2 way = start - spot;
            float distance = way.magnitude, arrive = distance / t.EmbraceSpeed * (inside ? 0.55f : 0.85f) + t.EmbraceUneven * Hash(rank), left = Mathf.Max(0f, arrive - into);
            speed = left > 0f ? t.EmbraceSpeed : 0f;
            heading = left > 0f ? Mathf.Atan2(-way.y, -way.x) * Mathf.Rad2Deg : Mathf.Atan2(-spot.y, -spot.x) * Mathf.Rad2Deg;
            return spot + way / distance * (left * t.EmbraceSpeed);
        }

        /// <summary>Está en la fila de atrás del podio.</summary>
        /// <param name="rank">Persona.</param>
        /// <param name="place">Recibe el puesto en la fila (0 = el de más a la izquierda del motor).</param>
        /// <param name="count">Recibe cuántos hay en esa fila.</param>
        public bool Behind(int rank, out int place, out int count)
        {
            count = _players - 1 - _front;
            place = rank - _front - 1;
            return place >= 0 && place < count;
        }

        /// <summary>Dos escalones: adelante el capitán con dos a cada lado y el DT en la punta; atrás, los demás.</summary>
        private Vector2 OnPodium(int rank, bool coach, out float height)
        {
            height = _t.StepHeight;
            if (coach)
            {
                return Podium + new Vector2((_front / 2 + 1.1f) * _t.RowGap, 0f);
            }

            if (rank <= _front)
            {
                return Podium + new Vector2(Fan(rank) * _t.RowGap, 0f);
            }

            height = _t.StepHeight * 2f;
            int behind = _players - 1 - _front;
            return Podium + new Vector2((rank - _front - 1 - (behind - 1) * 0.5f) * _t.RowGap, _t.StepDepth);
        }

        /// <summary>El DT (o el capitán, si no hay) en el medio y los demás alrededor, con la ronda abierta hacia la cámara.</summary>
        private Vector2 AroundTheCoach(int rank, bool coach, out float heading)
        {
            Vector2 centre = CoachCentre;
            heading = FaceCamera;
            if (rank == Holder(ChampionShot.Coach, 0f))
            {
                return centre;
            }

            int count = People - 1, place = HasCoach ? rank : rank - 1;
            float angle = FaceCamera + RingOpening * 0.5f + (FullTurn - RingOpening) * place / Mathf.Max(1, count - 1), rad = angle * Mathf.Deg2Rad;
            heading = angle + HalfTurn;
            return centre + new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * _t.CoachRadius;
        }

        private Vector2 CoachCentre => new Vector2(0f, _t.PodiumAcross - _t.CoachAhead);

        /// <summary>Cámara de la toma.</summary>
        /// <param name="shot">Toma.</param>
        /// <param name="into">Segundos que lleva.</param>
        /// <param name="position">Recibe dónde está la cámara.</param>
        /// <param name="lookAt">Recibe hacia dónde mira.</param>
        public void Camera(ChampionShot shot, float into, out Vector3 position, out Vector3 lookAt)
        {
            float u = Mathf.Clamp01(into / Mathf.Max(0.1f, _from[(int)shot + 1] - _from[(int)shot])), ease = Mathf.SmoothStep(0f, 1f, u), podium = _t.PodiumAcross - _t.StepDepth * 0.5f;
            switch (shot)
            {
                case ChampionShot.Embrace:
                    Orbit(Vector2.zero, Mathf.Lerp(_t.EmbraceAngle, _t.EmbraceAngleTo, u), Mathf.Lerp(_t.EmbraceDistance, _t.EmbraceDistanceTo, ease), _t.EmbraceHeight, _t.EmbraceLook, out position, out lookAt);
                    break;
                case ChampionShot.Cup:
                    position = new Vector3(_t.CupSide, _t.CupHeight, Plinth.y - Mathf.Lerp(_t.CupDistance, _t.CupDistanceTo, ease));
                    lookAt = new Vector3(0f, _t.CupLook, Plinth.y);
                    break;
                case ChampionShot.Lift:
                    // De cerca mientras toman envión; cuando la copa sube, la cámara se abre y aparecen el arco, los papelitos y la gente.
                    float open = Mathf.SmoothStep(0f, 1f, (into - _t.LiftAt) / Mathf.Max(0.1f, (_t.LiftSeconds - _t.LiftAt) * 0.55f));
                    position = new Vector3(0f, Mathf.Lerp(_t.LiftHeight, _t.LiftHeightTo, open), podium - Mathf.Lerp(_t.LiftDistance, _t.LiftDistanceTo, open));
                    lookAt = new Vector3(0f, Mathf.Lerp(_t.LiftLook, _t.LiftLookTo, open), podium);
                    break;
                case ChampionShot.Coach:
                    Orbit(CoachCentre, Mathf.Lerp(_t.CoachAngle, _t.CoachAngleTo, u), _t.CoachDistance, _t.CoachHeight, _t.CoachLook, out position, out lookAt);
                    break;
                case ChampionShot.Lap:
                    float middle = Lead(shot, into) + _t.LapBack;
                    position = new Vector3(middle - _t.LapAhead, _t.LapHeight, _lap - _t.LapDistance);
                    lookAt = new Vector3(middle, _t.LapLook, _lap);
                    break;
                case ChampionShot.LapFront:
                    float lead = Lead(shot, into);
                    position = new Vector3(lead - _t.FrontAhead, _t.FrontHeight, _lap - _t.FrontSide);
                    lookAt = new Vector3(lead + 1f, _t.FrontLook, _lap);
                    break;
                case ChampionShot.Stand:
                    position = new Vector3(-_halfLength + Mathf.Lerp(_t.StandDistance, _t.StandDistanceTo, ease), _t.StandCameraHeight, _t.StandAlong);
                    lookAt = new Vector3(-_halfLength, _t.StandLook, _t.StandAlong);
                    break;
                default:
                    position = new Vector3(0f, _t.PhotoHeight, podium - Mathf.Lerp(_t.PhotoDistance, _t.PhotoDistanceTo, ease));
                    lookAt = new Vector3(0f, _t.PhotoLook, podium);
                    break;
            }
        }

        /// <summary>Cámara que gira alrededor de un punto (0° = desde la banda de las cámaras).</summary>
        /// <param name="centre">Punto (plano del motor).</param>
        /// <param name="degrees">Ángulo.</param>
        /// <param name="distance">Distancia (m).</param>
        /// <param name="height">Altura de la cámara (m).</param>
        /// <param name="look">Altura a la que mira (m).</param>
        /// <param name="position">Recibe dónde está la cámara.</param>
        /// <param name="lookAt">Recibe hacia dónde mira.</param>
        internal static void Orbit(Vector2 centre, float degrees, float distance, float height, float look, out Vector3 position, out Vector3 lookAt)
        {
            float turn = degrees * Mathf.Deg2Rad;
            position = new Vector3(centre.x + Mathf.Sin(turn) * distance, height, centre.y - Mathf.Cos(turn) * distance);
            lookAt = new Vector3(centre.x, look, centre.y);
        }
    }
}

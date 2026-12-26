using Football.Core.MatchCore;
using UnityEngine;

namespace Football.Game
{
    /// <summary>Tomas del final de un partido.</summary>
    public enum EndingShot
    {
        /// <summary>Corren a abrazarse en el medio de la cancha.</summary>
        Hug,
        /// <summary>El banco: los suplentes abrazados con el DT.</summary>
        Bench,
        /// <summary>De la mano, corren hasta la popular, levantan los brazos y saludan.</summary>
        Salute,
        /// <summary>Los mismos, de frente: abrazados y saltando.</summary>
        Faces,
        /// <summary>El visitante que ganó: la media ronda, saltando frente a una tribuna muda.</summary>
        Ring,
        /// <summary>El que perdió: uno sentado en el césped y un compañero que lo consuela, con el festejo ajeno detrás.</summary>
        Beaten,
        /// <summary>La bronca: rodean al árbitro para protestarle.</summary>
        Protest,
        /// <summary>La popular en silencio.</summary>
        Silence,
        /// <summary>Los dos equipos se saludan.</summary>
        Respect,
        /// <summary>Caminan hacia la popular y le agradecen a la gente.</summary>
        Thanks
    }

    /// <summary>Lo que hay que saber del partido para armar su final.</summary>
    public struct EndingFacts
    {
        /// <summary>Con qué ánimo terminó el equipo de la persona (el 0 del motor).</summary>
        public EndingMood Mood;
        /// <summary>Qué tuvo de especial.</summary>
        public EndingReason Reason;
        /// <summary>La persona es local: la gente es suya.</summary>
        public bool AtHome;
        /// <summary>Hay tribunas (en la cancha cerrada, no).</summary>
        public bool Stands;
        /// <summary>El banco del que festeja tiene suplentes que se abrazan.</summary>
        public bool Bench;
        /// <summary>Jugadores que siguen en la cancha de cada equipo.</summary>
        public int First, Second;
        /// <summary>Medio largo y medio ancho de la cancha (m).</summary>
        public float HalfLength, HalfWidth;
    }

    /// <summary>
    /// Guion del final de un partido: qué tomas van según cómo terminó, cuánto dura cada una, dónde está cada uno y dónde va la cámara. Entre toma y toma hay cortes, así que cada una coloca
    /// a los protagonistas por su cuenta. Los jugadores se piden por orden dentro de su equipo (0 es el capitán). Solo cuentas: no toca la escena ni reserva memoria una vez armado.
    /// </summary>
    public sealed class EndingScript
    {
        private const int MaxShots = 4;
        private const float HalfTurn = 180f, Arrived = 99f, PairLean = 0.35f;
        // El que perdió, visto desde la cámara: a la derecha y hacia el fondo del que está sentado (m).
        private static readonly Vector2[] BeatenSpots =
        {
            new Vector2(0f, 0f), new Vector2(0.62f, 0.2f), new Vector2(-2.5f, 2.6f), new Vector2(2.9f, 3.2f), new Vector2(-1.1f, 5.6f), new Vector2(4.6f, 6.2f), new Vector2(-4.9f, 5.2f),
            new Vector2(1.7f, 8.8f), new Vector2(-3.4f, 9.6f), new Vector2(6.8f, 10f), new Vector2(-7.2f, 8.4f)
        };
        private static readonly float[] BeatenTurns = { 32f, 150f, 60f, -30f, 20f, 160f, 40f, -120f, 170f, 100f, -150f };
        // Alrededor del árbitro (m, desde él; x hacia la derecha de la cámara).
        private static readonly Vector2[] ProtestSpots = { new Vector2(-1.22f, 0f), new Vector2(-0.72f, 1.0f), new Vector2(0.55f, 1.15f), new Vector2(-1.76f, 0.06f), new Vector2(-3.4f, 2.6f), new Vector2(2.9f, 3.9f), new Vector2(-5.2f, 5.5f) };
        private static readonly Vector2[] PairSpots = { new Vector2(0f, 0f), new Vector2(-2.5f, 2.5f), new Vector2(2.7f, 3.1f), new Vector2(-0.5f, 6.4f), new Vector2(5.3f, 7.4f), new Vector2(-5.6f, 7f) };

        private readonly EndingTuning _t;
        private readonly ChampionTuning _hug;
        private readonly EndingFacts _f;
        private readonly EndingShot[] _shot = new EndingShot[MaxShots];
        private readonly float[] _from = new float[MaxShots + 1];
        private int _count;

        /// <summary>Arma el guion.</summary>
        /// <param name="tuning">Ajustes.</param>
        /// <param name="hug">Ajustes de la fiesta de campeón, de donde sale el abrazo.</param>
        /// <param name="facts">Cómo terminó el partido.</param>
        public EndingScript(EndingTuning tuning, ChampionTuning hug, EndingFacts facts)
        {
            _t = tuning;
            _hug = hug;
            _f = facts;
            bool home = facts.AtHome && facts.Stands;
            switch (facts.Mood)
            {
                case EndingMood.Epic:
                    Add(EndingShot.Hug, tuning.HugSeconds);
                    Add(EndingShot.Bench, facts.Bench && facts.Stands ? tuning.BenchSeconds : 0f);
                    Add(home ? EndingShot.Salute : EndingShot.Silence, facts.Stands ? home ? tuning.SaluteSeconds : tuning.SilenceSeconds : 0f);
                    Add(home ? EndingShot.Faces : EndingShot.Ring, facts.Stands ? home ? tuning.FacesSeconds : tuning.RingSeconds : 0f);
                    break;
                case EndingMood.Win:
                    Add(home ? EndingShot.Salute : EndingShot.Ring, home ? tuning.SaluteSeconds : tuning.RingSeconds);
                    Add(home ? EndingShot.Faces : EndingShot.Respect, home ? tuning.FacesSeconds : facts.Stands ? tuning.RespectSeconds : 0f);
                    break;
                case EndingMood.Relief:
                    Add(EndingShot.Hug, tuning.HugSeconds);
                    Add(home ? EndingShot.Thanks : EndingShot.Respect, facts.Stands ? home ? tuning.ThanksSeconds : tuning.RespectSeconds : 0f);
                    break;
                case EndingMood.Draw:
                    Add(EndingShot.Respect, tuning.RespectSeconds);
                    Add(EndingShot.Thanks, home ? tuning.ThanksSeconds : 0f);
                    break;
                case EndingMood.Defeat:
                    Add(EndingShot.Beaten, tuning.BeatenSeconds);
                    Add(home ? EndingShot.Thanks : EndingShot.Respect, facts.Stands ? home ? tuning.ThanksSeconds : tuning.RespectSeconds : 0f);
                    break;
                default:
                    bool protest = facts.Reason == EndingReason.Classic || facts.Reason == EndingReason.LastMinute || facts.Reason == EndingReason.Knockout;
                    Add(EndingShot.Beaten, tuning.BeatenSeconds);
                    Add(EndingShot.Protest, protest && facts.Stands ? tuning.ProtestSeconds : 0f);
                    Add(EndingShot.Silence, home ? tuning.SilenceSeconds : 0f);
                    break;
            }
        }

        private void Add(EndingShot shot, float seconds)
        {
            if (seconds <= 0f)
            {
                return;
            }

            _shot[_count] = shot;
            _from[_count + 1] = _from[_count] + seconds;
            _count++;
        }

        /// <summary>Lo que dura todo (s).</summary>
        public float Seconds => _from[_count];

        /// <summary>El equipo de enfrente festeja: ganó, o lo empató sobre la hora.</summary>
        private bool RivalsCheer => _f.Mood == EndingMood.Defeat || _f.Mood == EndingMood.Bitter;

        /// <summary>El que festeja es el local: lo hace frente a su gente.</summary>
        private bool RivalsAtHome => !_f.AtHome && _f.Stands;

        /// <summary>Toma que corresponde a un momento.</summary>
        /// <param name="time">Segundos desde que empezó.</param>
        /// <param name="into">Segundos que lleva esa toma.</param>
        /// <param name="index">Recibe su número de orden: cambia en cada corte.</param>
        public EndingShot At(float time, out float into, out int index)
        {
            index = _count - 1;
            while (index > 0 && time < _from[index])
            {
                index--;
            }

            into = time - _from[index];
            return _shot[index];
        }

        private int People(bool star) => star ? _f.First : _f.Second;

        /// <summary>Orden de adentro hacia afuera: 0 en el medio, 1 a un lado, 2 al otro, 3 más lejos…</summary>
        private static float Fan(int rank) => rank == 0 ? 0f : (rank % 2 == 1 ? 1f : -1f) * ((rank + 1) / 2);

        /// <summary>En la fila frente a la popular, si tiene a alguien a cada lado.</summary>
        /// <param name="star">Es del equipo de la persona, el protagonista.</param>
        /// <param name="rank">Jugador.</param>
        /// <param name="left">Recibe si tiene a alguien a su izquierda.</param>
        /// <param name="right">Recibe si tiene a alguien a su derecha.</param>
        public void Neighbours(bool star, int rank, out bool left, out bool right)
        {
            int people = People(star);
            float place = Fan(rank), last = people / 2, first = -((people - 1) / 2);
            right = place < last; // miran hacia la popular: su derecha es el lado de adentro del eje y
            left = place > first;
        }

        /// <summary>Qué hacen los rivales mientras se ve al que perdió.</summary>
        public bool RivalsSaluting => RivalsCheer && RivalsAtHome;

        /// <summary>El centro de la toma del que perdió.</summary>
        private Vector2 BeatenSpot => _f.Stands ? new Vector2(-_f.HalfLength + _t.BeatenBefore, _t.BeatenAlong) : new Vector2(_t.IndoorAhead, 0f);

        private Vector2 RefereeCentre => new Vector2(_t.ProtestX, _t.ProtestY);

        /// <summary>El centro de la media ronda.</summary>
        private Vector2 RingCentre => _f.Stands ? new Vector2(-_f.HalfLength + _t.RingBefore, _t.RingAlong) : Vector2.zero;

        private float RingRadius(int people) => (people - 1) * _t.RingGap / (_t.RingArc * Mathf.Deg2Rad);

        /// <summary>Dónde está el árbitro en la protesta.</summary>
        /// <param name="heading">Recibe hacia dónde mira (grados del motor).</param>
        public Vector2 Referee(out float heading)
        {
            heading = HalfTurn;
            return RefereeCentre;
        }

        /// <summary>Lugar de un jugador en este instante.</summary>
        /// <param name="shot">Toma.</param>
        /// <param name="into">Segundos que lleva.</param>
        /// <param name="star">Es del equipo de la persona, el protagonista.</param>
        /// <param name="rank">Jugador, por orden: 0 es el capitán.</param>
        /// <param name="at">Recibe el lugar (plano del motor).</param>
        /// <param name="heading">Recibe hacia dónde mira (grados del motor).</param>
        /// <param name="speed">Recibe a qué velocidad va (m/s).</param>
        /// <returns>Falso si no se lo ve en esta toma.</returns>
        public bool Place(EndingShot shot, float into, bool star, int rank, out Vector2 at, out float heading, out float speed)
        {
            int people = People(star);
            at = Vector2.zero;
            heading = speed = 0f;
            switch (shot)
            {
                case EndingShot.Hug when star:
                    at = ChampionScript.Hug(_hug, into, rank, people, out heading, out speed);
                    return true;
                case EndingShot.Salute when star:
                    at = InLine(rank, _t.LinkGap, Mathf.Max(0f, _t.RunIn - into), out heading, out speed);
                    return true;
                case EndingShot.Faces when star:
                    at = InLine(rank, _t.LinkGap, 0f, out heading, out speed);
                    return true;
                case EndingShot.Faces:
                    return Leaving(into, rank, out at, out heading, out speed);
                case EndingShot.Ring when star:
                    float turn = HalfTurn + ((people > 1 ? rank / (people - 1f) : 0.5f) - 0.5f) * _t.RingArc; // de espaldas a la tribuna, mirando a la cámara; el primero, a la derecha de todos
                    at = RingCentre + new Vector2(Mathf.Cos(turn * Mathf.Deg2Rad), Mathf.Sin(turn * Mathf.Deg2Rad)) * RingRadius(people);
                    heading = turn + HalfTurn;
                    return true;
                case EndingShot.Beaten when star:
                    if (rank >= BeatenSpots.Length)
                    {
                        return false;
                    }

                    Vector2 spot = BeatenSpots[rank];
                    at = BeatenSpot + new Vector2(-spot.y, spot.x) * (_f.Stands || rank < 2 ? 1f : _t.IndoorShrink); // la cámara mira hacia −x: su derecha es +y
                    heading = BeatenTurns[rank];
                    return true;
                case EndingShot.Beaten:
                    return RivalParty(rank, people, out at, out heading);
                case EndingShot.Protest when star:
                    if (rank >= ProtestSpots.Length)
                    {
                        return false;
                    }

                    at = RefereeCentre + ProtestSpots[rank];
                    float late = rank == 2 ? Mathf.Max(0f, _t.ProtestLate - into) : 0f; // uno llega corriendo cuando los otros ya están encima
                    speed = late > 0f ? _t.ProtestRun : 0f;
                    at += new Vector2(_t.ProtestRun * late * 0.75f, _t.ProtestRun * late * 0.65f);
                    Vector2 to = RefereeCentre - at;
                    heading = rank < 4 ? Mathf.Atan2(to.y, to.x) * Mathf.Rad2Deg : -70f - rank * 9f;
                    return true;
                case EndingShot.Respect:
                    return Pair(into, star, rank, out at, out heading);
                case EndingShot.Thanks when star:
                    float walked = _t.ThanksWalk * into, deep = (rank * 5 + 2) % 7 * 0.28f;
                    heading = HalfTurn;
                    speed = _t.ThanksWalk;
                    at = new Vector2(-_f.HalfLength + _t.ThanksBefore + deep - walked, _t.StandAlong + Fan(rank) * _t.ThanksGap);
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>La fila de cara a la popular.</summary>
        private Vector2 InLine(int rank, float gap, float left, out float heading, out float speed)
        {
            heading = HalfTurn;
            speed = left > 0f ? _t.RunSpeed : 0f;
            return new Vector2(-_f.HalfLength + _t.StandBefore + left * _t.RunSpeed, _t.StandAlong + Fan(rank) * gap);
        }

        /// <summary>El otro equipo, que se va de a poco mientras los otros festejan.</summary>
        private bool Leaving(float into, int rank, out Vector2 at, out float heading, out float speed)
        {
            heading = -78f - rank % 3 * 8f;
            speed = _t.LeaveWalk;
            float turn = heading * Mathf.Deg2Rad;
            at = new Vector2(-_f.HalfLength * 0.5f + rank * 3.1f, _t.StandAlong - 3f - rank * 5 % 7 * 1.4f) + new Vector2(Mathf.Cos(turn), Mathf.Sin(turn)) * (into * speed);
            return rank < 6;
        }

        /// <summary>El festejo ajeno, detrás del que perdió: de local, la fila frente a su gente; de visitante, la montonera.</summary>
        private bool RivalParty(int rank, int people, out Vector2 at, out float heading)
        {
            if (RivalsSaluting)
            {
                at = InLine(rank, _t.LinkGap, 0f, out heading, out _);
                return true;
            }

            at = BeatenSpot + new Vector2(-(_f.Stands ? _t.PartyBehind : _t.PartyBehind * _t.IndoorShrink), -_t.PartyAside) + ChampionScript.Hug(_hug, Arrived, rank, people, out heading, out _);
            return true;
        }

        /// <summary>De a dos, uno de cada equipo: el apretón de manos de los capitanes y los demás abrazándose.</summary>
        private bool Pair(float into, bool star, int rank, out Vector2 at, out float heading)
        {
            heading = star ? 0f : HalfTurn;
            at = Vector2.zero;
            if (rank >= PairSpots.Length || rank >= People(!star))
            {
                return false;
            }

            Vector2 spot = PairSpots[rank] * (_f.Stands ? 1f : _t.IndoorShrink);
            float lean = Mathf.Sin(rank * 2.4f) * PairLean, turn = lean * Mathf.Rad2Deg;
            float apart = Mathf.Lerp(_t.PairApart, FanPoses.HugGap, Embracing(rank, into)) * 0.5f;
            heading += turn;
            at = new Vector2(_t.RespectX, _t.RespectY) * (_f.Stands ? 1f : 0f) + spot + new Vector2(Mathf.Cos(lean), Mathf.Sin(lean)) * (star ? -apart : apart);
            return true;
        }

        /// <summary>Cuánto pasó una pareja del apretón de manos al abrazo (0 a 1).</summary>
        /// <param name="rank">Pareja.</param>
        /// <param name="into">Segundos que lleva la toma.</param>
        public float Embracing(int rank, float into) => rank % 3 == 1 ? 1f : rank % 3 == 2 ? 0f : Mathf.SmoothStep(0f, 1f, (into - _t.PairHugAt) / _t.PairHugTime);

        /// <summary>Cámara de la toma; las del banco y la tribuna las pone la escena, que sabe dónde están.</summary>
        /// <param name="shot">Toma.</param>
        /// <param name="index">Su número de orden.</param>
        /// <param name="into">Segundos que lleva.</param>
        /// <param name="position">Recibe dónde está la cámara.</param>
        /// <param name="lookAt">Recibe hacia dónde mira.</param>
        public void Camera(EndingShot shot, int index, float into, out Vector3 position, out Vector3 lookAt)
        {
            float u = Mathf.Clamp01(into / Mathf.Max(0.1f, _from[index + 1] - _from[index])), ease = Mathf.SmoothStep(0f, 1f, u);
            float line = -_f.HalfLength + _t.StandBefore, near = _f.Stands ? 1f : _t.IndoorCamera; // entre pocos, la cámara va más cerca
            switch (shot)
            {
                case EndingShot.Hug:
                    ChampionScript.Orbit(Vector2.zero, Mathf.Lerp(_hug.EmbraceAngle, _hug.EmbraceAngleTo, u), Mathf.Lerp(_hug.EmbraceDistance, _hug.EmbraceDistanceTo, ease) * near, _hug.EmbraceHeight, _hug.EmbraceLook, out position, out lookAt);
                    break;
                case EndingShot.Salute:
                    position = new Vector3(line + Mathf.Lerp(_t.SaluteDistance, _t.SaluteDistanceTo, ease), _t.SaluteHeight, _t.StandAlong);
                    lookAt = new Vector3(line, _t.SaluteLook, _t.StandAlong);
                    break;
                case EndingShot.Faces:
                    position = new Vector3(line - _t.FacesDistance, _t.FacesHeight, _t.StandAlong + Mathf.Lerp(_t.FacesSlide, -_t.FacesSlide, u));
                    lookAt = new Vector3(line, _t.FacesLook, _t.StandAlong + Mathf.Lerp(_t.FacesSlide, -_t.FacesSlide, u) * 0.6f);
                    break;
                case EndingShot.Ring:
                    ChampionScript.Orbit(RingCentre, Mathf.Lerp(_t.RingAngle, _t.RingAngleTo, u), _t.RingDistance * near, _t.RingHeight, _t.RingLook, out position, out lookAt);
                    break;
                case EndingShot.Protest:
                    Vector2 r = RefereeCentre;
                    position = new Vector3(r.x + Mathf.Lerp(_t.ProtestAside, _t.ProtestAsideTo, u), _t.ProtestHeight, r.y - Mathf.Lerp(_t.ProtestDistance, _t.ProtestDistanceTo, ease));
                    lookAt = new Vector3(r.x - 0.5f, _t.ProtestLook, r.y);
                    break;
                case EndingShot.Respect:
                    Vector2 p = new Vector2(_t.RespectX, _t.RespectY) * (_f.Stands ? 1f : 0f);
                    position = new Vector3(p.x + Mathf.Lerp(_t.RespectAside, -_t.RespectAside, u), _t.RespectHeight, p.y - Mathf.Lerp(_t.RespectDistance, _t.RespectDistanceTo, ease));
                    lookAt = new Vector3(p.x, _t.RespectLook, p.y);
                    break;
                case EndingShot.Thanks:
                    position = new Vector3(line + _t.ThanksDistance, _t.ThanksHeight, _t.StandAlong - Mathf.Lerp(_t.ThanksAside, _t.ThanksAsideTo, ease));
                    lookAt = new Vector3(line - _t.StandBefore, _t.ThanksLook, _t.StandAlong + _t.ThanksLookAside);
                    break;
                default: // el que perdió: la cámara, baja, pasa por delante del que está sentado
                    Vector2 b = BeatenSpot;
                    position = new Vector3(b.x + Mathf.Lerp(_t.BeatenDistance, _t.BeatenDistanceTo, ease), Mathf.Lerp(_t.BeatenHeight, _t.BeatenHeightTo, ease), b.y + Mathf.Lerp(-_t.BeatenAside, _t.BeatenAside * 0.4f, u));
                    lookAt = new Vector3(b.x, _t.BeatenLook, b.y + _t.BeatenLookAside);
                    break;
            }
        }
    }
}

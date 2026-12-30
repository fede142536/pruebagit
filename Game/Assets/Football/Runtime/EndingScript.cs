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
        Thanks,
        /// <summary>El árbitro marca el final y cada uno reacciona a su manera.</summary>
        Whistle,
        /// <summary>Desde lo alto: la ronda que salta en el círculo central y los otros, desparramados por el césped.</summary>
        Above,
        /// <summary>De espaldas, se van por la manga.</summary>
        Tunnel,
        /// <summary>Todo el equipo corre hacia la popular y se tira de panza.</summary>
        Slide,
        /// <summary>Desde adentro de la popular, entre los hinchas: los jugadores saltan o aplauden del otro lado.</summary>
        Chant,
        /// <summary>El equipo lanza al DT por el aire.</summary>
        Throw,
        /// <summary>Uno solo, tirado boca arriba, mientras la cámara se aleja hacia el cielo.</summary>
        Alone,
        /// <summary>Los capitanes se dan la mano delante de los árbitros.</summary>
        Captains,
        /// <summary>Los dos técnicos se saludan junto a la línea.</summary>
        Coaches,
        /// <summary>El DT consuela a un jugador con un abrazo.</summary>
        Comfort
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
        /// <summary>Se dibujan el árbitro, el DT de la persona y el del rival (en calidad gráfica BAJA, los técnicos no).</summary>
        public bool Referee, Coach, Rival;
        /// <summary>Jugadores que siguen en la cancha de cada equipo.</summary>
        public int First, Second;
        /// <summary>Medio largo y medio ancho de la cancha (m).</summary>
        public float HalfLength, HalfWidth;
        /// <summary>Túnel propio del equipo del usuario, si es local y lo tiene.</summary>
        public PlayerPit Pit;
    }

    /// <summary>
    /// Guion del final de un partido: qué tomas van según cómo terminó, cuánto dura cada una, dónde está cada uno y dónde va la cámara. Entre toma y toma hay cortes, así que cada una coloca
    /// a los protagonistas por su cuenta. Cada ánimo tiene cuatro versiones que se turnan (<see cref="SceneRotation"/>). Los jugadores se piden por orden dentro de su equipo (0 es el capitán). Solo cuentas: no toca la escena ni reserva memoria una vez armado.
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

        // El silbato final: los dos equipos alrededor del árbitro, visto desde este lado (m, desde él).
        private static readonly Vector2[] WhistleStars = { new Vector2(-1.7f, 1.5f), new Vector2(2.5f, 2.5f), new Vector2(-4f, 3.7f), new Vector2(0.8f, 5.3f), new Vector2(5f, 6.2f), new Vector2(-2.3f, 8f), new Vector2(7f, 9.2f) };
        private static readonly Vector2[] WhistleRivals = { new Vector2(3.5f, 1.1f), new Vector2(-3.3f, 2f), new Vector2(-0.6f, 3.4f), new Vector2(2.8f, 4.5f), new Vector2(-5.5f, 6f), new Vector2(6.1f, 3.6f), new Vector2(-0.6f, 9.6f) };
        // Los que quedaron desparramados por el césped, vistos desde arriba (m, desde el centro del plano).
        private static readonly Vector2[] Scattered =
        {
            new Vector2(3.6f, 1.5f), new Vector2(-3.4f, 2.3f), new Vector2(2.7f, -3.1f), new Vector2(-4.2f, -2f), new Vector2(0.4f, 4.4f), new Vector2(6.1f, -1.2f), new Vector2(-6.6f, 0.9f), new Vector2(5.4f, 4.6f),
            new Vector2(-1.3f, -4.7f), new Vector2(-5.2f, 5f), new Vector2(7.6f, 2.4f)
        };

        private readonly EndingTuning _t;
        private readonly ChampionTuning _hug;
        private readonly EndingFacts _f;
        private readonly EndingShot[] _shot = new EndingShot[MaxShots];
        private readonly float[] _from = new float[MaxShots + 1];
        private int _count;

        /// <summary>Versiones de cada final: la de siempre, desde arriba, con la gente y con el DT.</summary>
        public const int Variants = 4;

        /// <summary>Versión que se va a ver: sin tribunas (cancha cerrada) siempre es la primera, las otras necesitan a la gente y la manga.</summary>
        /// <param name="variant">La que toca.</param>
        /// <param name="stands">Hay tribunas.</param>
        public static int VariantFor(int variant, bool stands) => stands ? Mathf.Clamp(variant, 0, Variants - 1) : 0;

        /// <summary>Arma el guion.</summary>
        /// <param name="tuning">Ajustes.</param>
        /// <param name="variant">Versión (0 a <see cref="Variants"/> − 1; ver <see cref="VariantFor"/>).</param>
        /// <param name="hug">Ajustes de la fiesta de campeón, de donde sale el abrazo.</param>
        /// <param name="facts">Cómo terminó el partido.</param>
        public EndingScript(EndingTuning tuning, int variant, ChampionTuning hug, EndingFacts facts)
        {
            _t = tuning;
            _hug = hug;
            _f = facts;
            bool home = facts.AtHome && facts.Stands;
            switch (VariantFor(variant, facts.Stands))
            {
                case 1:
                    FromAbove(home);
                    return;
                case 2:
                    WithThePeople(home);
                    return;
                case 3:
                    WithTheCoach(home);
                    return;
            }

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

        private bool Happy => _f.Mood == EndingMood.Epic || _f.Mood == EndingMood.Win || _f.Mood == EndingMood.Relief;

        /// <summary>El silbato final, la ronda vista desde el cielo y la salida por la manga; en un triunfo de los que no se olvidan, además, el saludo a la popular.</summary>
        private void FromAbove(bool home)
        {
            Add(EndingShot.Whistle, _f.Referee ? _t.WhistleShotSeconds : 0f);
            Add(EndingShot.Above, _t.AboveSeconds);
            Add(EndingShot.Salute, home && _f.Mood == EndingMood.Epic ? _t.SaluteSeconds : 0f);
            Add(EndingShot.Tunnel, _t.TunnelSeconds);
        }

        /// <summary>La panzada frente a la popular y la fiesta vista desde la tribuna; si no hay nada que festejar, los capitanes o el que quedó solo, y la gente que igual aplaude (o se queda muda).</summary>
        private void WithThePeople(bool home)
        {
            if (Happy)
            {
                Add(EndingShot.Slide, _t.SlideSeconds);
                Add(home ? EndingShot.Chant : EndingShot.Ring, home ? _t.ChantSeconds : _t.RingSeconds);
                return;
            }

            bool draw = _f.Mood == EndingMood.Draw, bitter = _f.Mood == EndingMood.Bitter;
            Add(draw ? _f.Referee ? EndingShot.Captains : EndingShot.Respect : EndingShot.Alone, draw ? _t.RespectSeconds : _t.AloneSeconds);
            Add(EndingShot.Protest, bitter && _f.Reason != EndingReason.None ? _t.ProtestSeconds : 0f);
            Add(bitter ? EndingShot.Silence : home ? EndingShot.Chant : EndingShot.Respect, bitter ? home ? _t.SilenceSeconds : 0f : home ? _t.ChantSeconds : draw && !_f.Referee ? 0f : _t.RespectSeconds);
        }

        /// <summary>El DT por el aire, el saludo de los técnicos o el abrazo al que no encuentra consuelo.</summary>
        private void WithTheCoach(bool home)
        {
            if (Happy)
            {
                Add(EndingShot.Throw, _t.ThrowSeconds);
                Add(home ? _f.Mood == EndingMood.Epic ? EndingShot.Salute : EndingShot.Thanks : EndingShot.Respect, home ? _f.Mood == EndingMood.Epic ? _t.SaluteSeconds : _t.ThanksSeconds : _t.RespectSeconds);
                return;
            }

            if (_f.Mood == EndingMood.Draw)
            {
                bool both = _f.Coach && _f.Rival;
                Add(both ? EndingShot.Coaches : EndingShot.Respect, both ? _t.CoachesSeconds : _t.RespectSeconds);
                Add(home ? EndingShot.Thanks : EndingShot.Tunnel, home ? _t.ThanksSeconds : _t.TunnelSeconds);
                return;
            }

            Add(EndingShot.Comfort, _t.ComfortSeconds);
            Add(EndingShot.Silence, home && _f.Mood == EndingMood.Bitter ? _t.SilenceSeconds : 0f);
            Add(EndingShot.Tunnel, _t.TunnelSeconds);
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
                case EndingShot.Whistle:
                    at = RefereeCentre + (star ? WhistleStars : WhistleRivals)[rank % WhistleStars.Length];
                    heading = -90f + (rank * 67 + (star ? 0 : 31)) % 120 - 60f; // hacia la cámara, cada uno a su manera
                    return rank < WhistleStars.Length;
                case EndingShot.Above when _f.Mood == EndingMood.Draw:
                    bool paired = Pair(into, star, rank, out at, out heading);
                    at = Vector2.Lerp(AbovePairs, at, _t.AbovePairs); // más juntas que en el saludo visto de frente
                    return paired;
                case EndingShot.Above when star == Happy:
                    float round = 360f * rank / people;
                    at = new Vector2(Mathf.Cos(round * Mathf.Deg2Rad), Mathf.Sin(round * Mathf.Deg2Rad)) * (people * _t.AboveGap / (2f * Mathf.PI));
                    heading = round + HalfTurn;
                    return true;
                case EndingShot.Above:
                    at = Scattered[rank % Scattered.Length];
                    heading = rank * 83f;
                    return rank < Scattered.Length;
                case EndingShot.Tunnel when star:
                    speed = _t.TunnelWalk;
                    if (_f.Pit != null)
                    {
                        at = _f.Pit.At(_t.TunnelFirst + rank * _t.TunnelGap * 0.5f - speed * into, _f.Pit.Lane(rank), out heading);
                        heading += HalfTurn;
                        return true;
                    }

                    heading = -90f;
                    at = new Vector2((rank % 2 == 0 ? _t.TunnelSide : -_t.TunnelSide) + 0.12f * Mathf.Sin(rank * 2.1f), Mouth + _t.TunnelFirst + rank / 2 * _t.TunnelGap + 0.2f * (rank % 2) - speed * into);
                    return true;
                case EndingShot.Slide when star:
                    return Sliding(into, rank, out at, out heading, out speed);
                case EndingShot.Chant when star:
                    heading = HalfTurn;
                    at = new Vector2(-_f.HalfLength + _t.ChantBefore + (rank * 5 + 2) % 4 * 0.35f, _t.StandAlong + Fan(rank) * _t.ChantGap);
                    return true;
                case EndingShot.Throw when star:
                    return Throwing(rank, people, out at, out heading);
                case EndingShot.Alone when star:
                    at = BeatenSpot + (rank == 0 ? Vector2.zero : Scattered[rank % Scattered.Length] * 0.8f);
                    heading = rank * 83f + 90f;
                    return rank < Scattered.Length;
                case EndingShot.Captains when rank == 0:
                    heading = star ? 0f : HalfTurn;
                    at = RefereeCentre + new Vector2(star ? -_t.PairApart : _t.PairApart, 0f) * 0.5f;
                    return true;
                case EndingShot.Captains:
                    bool there = Pair(into, star, rank, out at, out heading);
                    at += RefereeCentre - new Vector2(_t.RespectX, _t.RespectY) + new Vector2(rank % 2 == 0 ? 1.4f : -1.4f, 1.8f);
                    return there;
                case EndingShot.Comfort when star && rank == 0:
                    at = BeatenSpot;
                    heading = 90f;
                    return true;
                case EndingShot.Comfort when star && rank == 1 && !_f.Coach:
                    at = Comforter(into, out heading, out speed);
                    return true;
                case EndingShot.Comfort when star && rank == 1:
                    return false; // es el lugar del DT
                case EndingShot.Comfort:
                    return Place(EndingShot.Beaten, into, star, rank, out at, out heading, out speed);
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

        /// <summary>Boca de la manga, a lo ancho de la cancha (m).</summary>
        private float Mouth => EntranceScript.MouthOf(ViewTuning.Current.Entrance, _f.HalfWidth);

        /// <summary>El medio de las parejas que se saludan, visto desde arriba.</summary>
        private Vector2 AbovePairs => new Vector2(_t.RespectX, _t.RespectY + 2.4f);

        /// <summary>El centro de la ronda que lanza a alguien por el aire.</summary>
        public Vector2 ThrowCentre => new Vector2(-_f.HalfLength + _t.ThrowBefore, _t.ThrowAlong);

        /// <summary>A quién lanzan: el DT, o el capitán si el DT no se dibuja.</summary>
        /// <param name="rank">Jugador.</param>
        public bool Tossed(int rank) => rank == 0 && !_f.Coach;

        /// <summary>Lo lanzan entre todos: es uno de los que tienen los brazos debajo.</summary>
        /// <param name="rank">Jugador.</param>
        public bool Lifts(int rank) => rank - (_f.Coach ? 0 : 1) < _t.Throwers;

        /// <summary>Altura del que lanzan: un momento en los brazos y después por el aire (m).</summary>
        /// <param name="into">Segundos que lleva la toma.</param>
        /// <param name="push">Recibe cuánto estiran los brazos los de abajo (0 a 1).</param>
        public float ThrowHeight(float into, out float push)
        {
            float beat = Mathf.Repeat(into / _t.ThrowEvery, 1f), hold = _t.ThrowHold;
            if (beat < hold)
            {
                push = Mathf.SmoothStep(0f, 1f, (beat - hold * 0.45f) / (hold * 0.55f));
                return _t.ThrowRest + _t.ThrowLift * push - 0.12f * Mathf.Sin(Mathf.Clamp01(beat / (hold * 0.45f)) * Mathf.PI);
            }

            float fly = (beat - hold) / (1f - hold);
            push = 1f - Mathf.SmoothStep(0f, 1f, (fly - 0.75f) / 0.25f);
            return _t.ThrowRest + _t.ThrowLift * (1f - fly) + _t.ThrowRise * 4f * fly * (1f - fly);
        }

        private bool Throwing(int rank, int people, out Vector2 at, out float heading)
        {
            heading = 90f; // acostado de costado a la cámara
            at = ThrowCentre;
            if (Tossed(rank))
            {
                return true;
            }

            int place = rank - (_f.Coach ? 0 : 1), lifting = Mathf.Min(_t.Throwers, people - (_f.Coach ? 0 : 1));
            bool lifts = Lifts(rank);
            float open = (_t.ThrowAngle + _t.ThrowAngleTo) * 0.5f - 90f; // la ronda queda abierta del lado de la cámara: se lo ve en los brazos
            float turn = open + (lifts ? _t.ThrowOpen * 0.5f + (place + 0.5f) * (360f - _t.ThrowOpen) / lifting : 130f + (place - lifting) * 50f), rad = turn * Mathf.Deg2Rad;
            Vector2 around = new Vector2(Mathf.Cos(rad) * _t.ThrowWide, Mathf.Sin(rad) * _t.ThrowLong) * (lifts ? 1f : 2.1f);
            at += around;
            heading = Mathf.Atan2(-around.y, -around.x) * Mathf.Rad2Deg;
            return true;
        }

        /// <summary>Corren hacia la popular y se tiran: el que se tira resbala y frena solo.</summary>
        private bool Sliding(float into, int rank, out Vector2 at, out float heading, out float speed)
        {
            float since = into - SlideFrom(rank), far = _t.SlideRun * _t.SlideRun / (2f * _t.SlideBrake), stop = _t.SlideRun / _t.SlideBrake, u = Mathf.Clamp(since, 0f, stop);
            heading = HalfTurn;
            speed = since < 0f ? _t.SlideRun : 0f;
            float left = since < 0f ? far - _t.SlideRun * since : far - (_t.SlideRun * u - 0.5f * _t.SlideBrake * u * u);
            at = new Vector2(-_f.HalfLength + _t.StandBefore + left + rank % 3 * 0.28f, _t.StandAlong + Fan(rank) * _t.SlideGap);
            return true;
        }

        /// <summary>Segundo en que un jugador se tira de panza: no todos a la vez.</summary>
        /// <param name="rank">Jugador.</param>
        public float SlideFrom(int rank) => _t.SlideAt + rank * 5 % 4 * 0.09f;

        /// <summary>El que llega caminando a abrazar al que está mal.</summary>
        /// <param name="into">Segundos que lleva la toma.</param>
        /// <param name="heading">Recibe hacia dónde mira.</param>
        /// <param name="speed">Recibe a qué velocidad viene.</param>
        public Vector2 Comforter(float into, out float heading, out float speed)
        {
            float left = Mathf.Max(0f, _t.ComfortAt - into);
            heading = -90f;
            speed = left > 0f ? _t.ComfortWalk : 0f;
            return BeatenSpot + new Vector2(0f, FanPoses.HugGap + left * _t.ComfortWalk);
        }

        /// <summary>Cuánto se cerró el abrazo del consuelo (0 a 1).</summary>
        /// <param name="into">Segundos que lleva la toma.</param>
        public float Comforted(float into) => Mathf.SmoothStep(0f, 1f, (into - _t.ComfortAt + 0.15f) / 0.45f);

        /// <summary>Lugar de los técnicos cuando se saludan.</summary>
        /// <param name="side">0 el de la persona, 1 el del rival.</param>
        /// <param name="heading">Recibe hacia dónde mira.</param>
        public Vector2 Coach(int side, out float heading)
        {
            heading = side == 0 ? 0f : HalfTurn;
            return new Vector2((side == 0 ? -0.5f : 0.5f) * _t.PairApart + _t.CoachesAlong, -_f.HalfWidth - _t.CoachesOutside);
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
                case EndingShot.Whistle:
                    Vector2 w = RefereeCentre;
                    position = new Vector3(w.x + Mathf.Lerp(-_t.WhistleAside, _t.WhistleAside * 0.3f, u), _t.WhistleHeight, w.y - Mathf.Lerp(_t.WhistleDistance, _t.WhistleDistanceTo, ease));
                    lookAt = new Vector3(w.x + 0.15f, _t.WhistleLook, w.y);
                    break;
                case EndingShot.Above:
                    // Casi vertical: baja girando sobre la ronda.
                    Vector2 a = _f.Mood == EndingMood.Draw ? AbovePairs : Vector2.zero;
                    ChampionScript.Orbit(a, Mathf.Lerp(-_t.AboveTurn, _t.AboveTurn, u), Mathf.Lerp(_t.AboveAside, _t.AboveAsideTo, ease), Mathf.Lerp(_t.AboveHeight, _t.AboveHeightTo, ease), 0.9f, out position, out lookAt);
                    break;
                case EndingShot.Tunnel:
                    position = new Vector3(Mathf.Lerp(_t.TunnelAside, _t.TunnelAside * 0.3f, ease), _t.TunnelHeight, Mouth + Mathf.Lerp(_t.TunnelDistance, _t.TunnelDistanceTo, u));
                    lookAt = new Vector3(0f, _t.TunnelLook, Mouth);
                    if (_f.Pit != null)
                    {
                        position = new Vector3(_f.Pit.Exit + Mathf.Lerp(_t.TunnelAside, _t.TunnelAside * 0.3f, ease) - _t.PitAside, _t.PitHeight, _f.Pit.Centre + Mathf.Lerp(_t.TunnelDistance, _t.TunnelDistanceTo, u));
                        lookAt = new Vector3(_f.Pit.Top + 1f, 0.6f, _f.Pit.Centre);
                    }

                    break;
                case EndingShot.Slide:
                    // En diagonal y a ras del césped, desde el lado de la tribuna: se le vienen encima.
                    position = new Vector3(line - _t.SlideDistance, Mathf.Lerp(_t.SlideHeight, _t.SlideHeightTo, ease), _t.StandAlong - Mathf.Lerp(_t.SlideAside, _t.SlideAside * 0.6f, u));
                    lookAt = new Vector3(line + _t.SlideAhead * (1f - ease * 0.6f), _t.SlideLook, _t.StandAlong + 0.3f);
                    break;
                case EndingShot.Chant: // sin hinchas de cerca (calidad baja), los jugadores de frente
                    position = new Vector3(line - _t.FacesDistance, _t.FacesHeight, _t.StandAlong + Mathf.Lerp(_t.FacesSlide, -_t.FacesSlide, u));
                    lookAt = new Vector3(line, _t.FacesLook, _t.StandAlong);
                    break;
                case EndingShot.Throw:
                    ChampionScript.Orbit(ThrowCentre, Mathf.Lerp(_t.ThrowAngle, _t.ThrowAngleTo, u), _t.ThrowDistance, _t.ThrowCamera, _t.ThrowLook, out position, out lookAt);
                    break;
                case EndingShot.Alone:
                    // Encima del que quedó tirado: arranca cerca y se va hacia el cielo, girando.
                    ChampionScript.Orbit(BeatenSpot, Mathf.Lerp(20f, -25f, u), Mathf.Lerp(_t.AloneAside, _t.AloneAsideTo, ease), Mathf.Lerp(_t.AloneHeight, _t.AloneHeightTo, ease), 0.15f, out position, out lookAt);
                    break;
                case EndingShot.Captains:
                    Vector2 k = RefereeCentre;
                    position = new Vector3(k.x + Mathf.Lerp(_t.RespectAside, -_t.RespectAside, u), _t.RespectHeight, k.y - Mathf.Lerp(_t.CaptainsDistance, _t.CaptainsDistanceTo, ease));
                    lookAt = new Vector3(k.x, _t.RespectLook, k.y);
                    break;
                case EndingShot.Coaches:
                    // Desde la cancha: los técnicos, los bancos y la platea.
                    float across = -_f.HalfWidth - _t.CoachesOutside;
                    position = new Vector3(_t.CoachesAlong + Mathf.Lerp(-_t.RespectAside, _t.RespectAside, u), _t.RespectHeight, across + Mathf.Lerp(_t.CoachesDistance, _t.CoachesDistanceTo, ease));
                    lookAt = new Vector3(_t.CoachesAlong, _t.RespectLook, across);
                    break;
                case EndingShot.Comfort:
                    Vector2 m = BeatenSpot;
                    position = new Vector3(m.x + Mathf.Lerp(_t.ComfortDistance, _t.ComfortDistanceTo, ease), _t.ComfortHeight, m.y + Mathf.Lerp(-_t.ComfortAside, _t.ComfortAside, u));
                    lookAt = new Vector3(m.x, _t.ComfortLook, m.y + 0.12f);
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

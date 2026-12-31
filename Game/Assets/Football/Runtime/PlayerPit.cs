using System;
using UnityEngine;

namespace Football.Game
{
    /// <summary>
    /// El túnel propio del local (D-356): una escalera hundida al lado de la platea, paralela a la línea de banda, por la que los jugadores suben desde abajo de la tribuna, doblan
    /// hacia la cancha y salen entre los carteles. Solo cuentas: el camino, la profundidad del piso y las cámaras. El visitante y los árbitros salen por la manga de siempre.
    /// </summary>
    public sealed class PlayerPit
    {
        private const float QuarterTurn = Mathf.PI * 0.5f, HalfTurn = 180f, StepSettle = 0.06f;
        private readonly PitTuning _t;

        /// <summary>Arma el túnel de una cancha.</summary>
        /// <param name="tuning">Medidas.</param>
        /// <param name="halfWidth">Medio ancho de la cancha (m).</param>
        public PlayerPit(PitTuning tuning, float halfWidth)
        {
            _t = tuning;
            Centre = -(halfWidth + tuning.Outside);
            _outAcross = -(halfWidth - tuning.PitchInside);
        }

        private readonly float _outAcross;

        /// <summary>Medio de la escalera, a lo ancho de la cancha (m).</summary>
        public float Centre { get; }

        /// <summary>Dónde empieza el primer escalón, a lo largo de la cancha (m).</summary>
        public float Top => _t.Top;

        /// <summary>Largo de la escalera (m).</summary>
        public float Run => _t.Steps * _t.StepRun;

        /// <summary>Profundidad del pasillo (m).</summary>
        public float Depth => _t.Steps * _t.StepRise;

        /// <summary>Dónde cruzan la banda, a lo largo de la cancha (m).</summary>
        public float Exit => _t.Top + _t.Straight + _t.Turn;

        /// <summary>Lugar del camino donde ya pisaron el césped (m desde el primer escalón).</summary>
        public float OnPitch => Outside + (_outAcross - Centre - _t.Turn);

        private float Outside => _t.Straight + _t.Turn * QuarterTurn; // terminó de doblar

        /// <summary>Lugar en la fila del local.</summary>
        /// <param name="rank">Puesto (0 = el capitán).</param>
        /// <param name="advance">Lo que avanzaron (m).</param>
        public float FileAt(int rank, float advance) => advance - _t.First - rank * _t.Gap;

        /// <summary>Un punto del camino: negativo, bajo tierra; 0, el primer escalón; positivo, afuera.</summary>
        /// <param name="along">Metros de camino.</param>
        /// <param name="lane">Metros hacia la derecha del que sale.</param>
        /// <param name="heading">Recibe hacia dónde camina el que sale (grados).</param>
        public Vector2 At(float along, float lane, out float heading)
        {
            float bend = Mathf.Clamp(along - _t.Straight, 0f, _t.Turn * QuarterTurn) / _t.Turn, sin = Mathf.Sin(bend), cos = Mathf.Cos(bend);
            heading = bend * Mathf.Rad2Deg;
            float x = _t.Top + Mathf.Min(along, _t.Straight) + _t.Turn * sin, y = Centre + _t.Turn * (1f - cos) + Mathf.Max(0f, along - Outside);
            return new Vector2(x - lane * sin, y + lane * cos);
        }

        /// <summary>Altura del piso (0 en la cancha, negativa en la escalera y el pasillo).</summary>
        /// <param name="x">Lugar a lo largo de la cancha.</param>
        /// <param name="y">Lugar a lo ancho.</param>
        public float GroundAt(float x, float y)
        {
            float into = _t.Top - x;
            return into <= 0f || Mathf.Abs(y - Centre) > _t.Width * 0.5f || into > Run + _t.Corridor ? 0f : -Mathf.Min(Depth, into * _t.StepRise / _t.StepRun + Mathf.Min(StepSettle, into));
        }

        /// <summary>Se van por el túnel: camina hasta la boca, dobla y baja.</summary>
        /// <param name="from">De dónde sale.</param>
        /// <param name="walked">Lo que caminó (m).</param>
        /// <param name="at">Recibe dónde está.</param>
        /// <param name="heading">Recibe hacia dónde camina.</param>
        /// <returns>Falso cuando ya no se lo ve.</returns>
        public bool Leave(Vector2 from, float walked, out Vector2 at, out float heading)
        {
            Vector2 gate = At(OnPitch, 0f, out _), way = gate - from;
            float length = way.magnitude;
            if (walked < length)
            {
                at = from + way * (walked / length);
                heading = Mathf.Atan2(way.y, way.x) * Mathf.Rad2Deg;
                return true;
            }

            float along = OnPitch - (walked - length);
            at = At(along, 0f, out heading);
            heading += HalfTurn;
            return along > -(Run + _t.Hidden);
        }

        // Punto del medio del camino a cierta altura del piso.
        private Vector3 Eye(float along, float height, float side = 0f)
        {
            Vector2 at = At(along, side, out _);
            return new Vector3(at.x, GroundAt(at.x, at.y) + height, at.y);
        }

        /// <summary>Cámara de una toma que mira al local en su túnel.</summary>
        /// <param name="shot">Toma.</param>
        /// <param name="u">Avance de la toma (0–1).</param>
        /// <param name="advance">Lo que avanzó la fila (m).</param>
        /// <param name="perTeam">Jugadores por equipo.</param>
        /// <param name="e">Ajustes de la entrada.</param>
        /// <param name="position">Recibe dónde está la cámara.</param>
        /// <param name="lookAt">Recibe hacia dónde mira.</param>
        /// <returns>Falso si esa toma no cambia.</returns>
        public bool Camera(EntranceShot shot, float u, float advance, int perTeam, EntranceTuning e, out Vector3 position, out Vector3 lookAt)
        {
            float ease = Mathf.SmoothStep(0f, 1f, u), captain = FileAt(0, advance);
            var top = new Vector3(_t.Top, 0f, Centre);
            switch (shot)
            {
                case EntranceShot.Faces:
                    float depth = Mathf.Lerp(_t.FacesFrom, _t.FacesTo, u);
                    position = Eye(-depth, e.FacesHeight, e.FacesSway * Mathf.Sin(u * Mathf.PI * 2f));
                    lookAt = Eye(-depth - e.FacesAhead, e.FacesHeight - e.FacesDip);
                    return true;
                case EntranceShot.Backs:
                    position = Eye(FileAt(perTeam - 1, advance) - Mathf.Lerp(_t.BacksBehind, _t.BacksBehindTo, ease), e.BacksHeight);
                    lookAt = Eye(0f, _t.BacksLook);
                    return true;
                case EntranceShot.Captains:
                    position = Eye(captain + _t.CaptainAhead, e.CaptainsHeight, Mathf.Lerp(-_t.CaptainSlide, _t.CaptainSlide, ease));
                    lookAt = Eye(captain, e.CaptainsHeight - 0.05f, 0f);
                    return true;
                case EntranceShot.Out:
                    position = top + ReflectOffset(Vector3.Lerp(_t.OutFrom, _t.OutTo, ease));
                    lookAt = top + ReflectOffset(Vector3.Lerp(_t.OutLook, _t.OutLookTo, ease));
                    return true;
                case EntranceShot.Boots:
                    position = top + ReflectOffset(Vector3.Lerp(_t.BootsFrom, _t.BootsTo, ease));
                    lookAt = top + ReflectOffset(Vector3.Lerp(_t.BootsLook, _t.BootsLookTo, ease));
                    return true;
                case EntranceShot.Burst:
                    position = top + ReflectOffset(Vector3.Lerp(_t.BurstFrom, _t.BurstTo, ease));
                    lookAt = top + ReflectOffset(Vector3.Lerp(_t.BurstLook, _t.BurstLookTo, ease));
                    return true;
                case EntranceShot.Walk:
                    Vector2 lead = At(captain, 0f, out _);
                    position = new Vector3(Exit - e.WalkSide, e.WalkHeight, lead.y + Mathf.Lerp(e.WalkAhead, e.WalkAheadTo, u));
                    lookAt = new Vector3(lead.x, e.WalkLook, lead.y - e.WalkBack);
                    return true;
                default:
                    position = lookAt = Vector3.zero;
                    return false;
            }
        }

        private static Vector3 ReflectOffset(Vector3 offset) => new Vector3(-offset.x, offset.y, offset.z);

        /// <summary>Construye el pozo: escalones, paredes oscuras, pasillo con luces, reborde claro y la baranda del lado de la platea.</summary>
        /// <param name="club">Color del club: escalones y baranda.</param>
        /// <param name="put">Recibe cada caja: nombre, color, centro y tamaño.</param>
        public void Build(Color club, Action<string, Color, Vector3, Vector3> put)
        {
            // Las medidas de construcción se toman desde el primer escalón hacia el vestuario.
            void Place(string name, Color color, Vector3 centre, Vector3 size)
            {
                centre.x = 2f * Top - centre.x;
                put(name, color, centre, size);
            }

            float run = Run, depth = Depth, half = _t.Width * 0.5f, end = _t.Top + run + _t.Corridor, wall = _t.Wall, middle = (_t.Top + end) * 0.5f, covered = _t.Top + run + _t.Lintel;
            for (int n = 0; n < _t.Steps; n++)
            {
                float top = -(n + 1) * _t.StepRise;
                Place("Tunel", n % 2 == 0 ? club : Color.Lerp(club, Color.black, 0.18f), new Vector3(_t.Top + (n + 0.5f) * _t.StepRun, top - _t.StepRise, Centre), new Vector3(_t.StepRun, _t.StepRise * 2f, _t.Width));
            }

            Place("Tunel", _t.Dark * 0.7f, new Vector3((_t.Top + run + end) * 0.5f, -depth - wall * 0.5f, Centre), new Vector3(_t.Corridor, wall, _t.Width));
            for (int side = -1; side <= 1; side += 2)
            {
                Place("Tunel", _t.Dark, new Vector3(middle, -depth * 0.5f, Centre + side * (half + wall * 0.5f)), new Vector3(end - _t.Top, depth, wall));
                Place("Tunel", _t.Rim, new Vector3((_t.Top + covered) * 0.5f, _t.RimHeight * 0.5f, Centre + side * (half + _t.RimWidth * 0.5f)), new Vector3(covered - _t.Top + _t.RimWidth, _t.RimHeight, _t.RimWidth));
            }

            Place("Tunel", _t.Dark * 0.6f, new Vector3(end + wall * 0.5f, -depth * 0.5f, Centre), new Vector3(wall, depth, _t.Width));
            Place("Tunel", _t.Dark * 0.8f, new Vector3((covered + end) * 0.5f, -_t.Slab * 0.5f - 0.02f, Centre), new Vector3(end - covered, _t.Slab, _t.Width));
            Place("Tunel", _t.Rim, new Vector3(covered + _t.RimWidth * 0.5f, _t.RimHeight * 0.5f, Centre), new Vector3(_t.RimWidth, _t.RimHeight, _t.Width));
            for (float x = covered + 1f; x < end; x += _t.LampEvery)
            {
                Place("LuzTecho", _t.Lamp, new Vector3(x, -_t.Slab - 0.05f, Centre), new Vector3(0.9f, 0.06f, 0.16f));
            }

            // Baranda y reja: del lado de la platea y en la punta de atrás.
            float fence = Centre - half - _t.RimWidth, from = _t.Top - 0.2f, to = covered + _t.RimWidth;
            Color mesh = Color.Lerp(club, Color.white, 0.12f);
            Place("Valla", club, new Vector3((from + to) * 0.5f, _t.Rail, fence), new Vector3(to - from, _t.RailThick, _t.RailThick));
            Place("Valla", club, new Vector3(to, _t.Rail, Centre), new Vector3(_t.RailThick, _t.RailThick, _t.Width + _t.RimWidth * 2f));
            for (float x = from; x <= to + 0.01f; x += _t.BarEvery)
            {
                Place("Valla", mesh, new Vector3(x, _t.Rail * 0.5f, fence), new Vector3(_t.Bar, _t.Rail, _t.Bar));
            }

            for (float y = _t.BarEvery; y < _t.Rail - 0.1f; y += _t.BarEvery)
            {
                Place("Valla", mesh, new Vector3((from + to) * 0.5f, y, fence), new Vector3(to - from, _t.Bar, _t.Bar));
                Place("Valla", mesh, new Vector3(to, y, Centre), new Vector3(_t.Bar, _t.Bar, _t.Width));
            }
        }

        /// <summary>Hueco que hay que dejarle al piso.</summary>
        /// <param name="x0">Borde de la izquierda.</param>
        /// <param name="x1">Borde de la derecha.</param>
        /// <param name="z0">Borde del lado de la platea.</param>
        /// <param name="z1">Borde del lado de la cancha.</param>
        public void Hole(out float x0, out float x1, out float z0, out float z1)
        {
            x0 = Top - Run - _t.Lintel;
            x1 = Top;
            z0 = Centre - _t.Width * 0.5f;
            z1 = Centre + _t.Width * 0.5f;
        }
    }

    /// <summary>Medidas y cámaras del túnel del local (<see cref="PlayerPit"/>). Los lugares de las cámaras son respecto del primer escalón.</summary>
    [Serializable]
    public sealed class PitTuning
    {
        /// <summary>Primer escalón a lo largo de la cancha y medio de la escalera, afuera de la banda (m).</summary>
        public float Top = 17.5f, Outside = 8.1f, Width = 2.7f;
        /// <summary>Escalones: cuántos, huella y alzada (m); largo del pasillo de abajo.</summary>
        public int Steps = 13;
        /// <summary>Huella, alzada, largo del pasillo y hasta dónde llega el hueco más allá del último escalón (m).</summary>
        public float StepRun = 0.5f, StepRise = 0.2f, Corridor = 11f, Lintel = 0.6f;
        /// <summary>Al salir: metros derecho, radio con que doblan hacia la cancha y dónde ya pisan el césped, adentro de la banda.</summary>
        public float Straight = 0.5f, Turn = 1.2f, PitchInside = 1.5f;
        /// <summary>Fila: del capitán al primer escalón, y entre uno y otro (m); cuánto más abajo de la escalera dejan de verse al irse.</summary>
        public float First = 1.1f, Gap = 1.25f, Hidden = 1.5f;
        /// <summary>Paredes, techo y reborde (m).</summary>
        public float Wall = 0.16f, Slab = 0.18f, RimWidth = 0.32f, RimHeight = 0.14f, LampEvery = 3f;
        /// <summary>Baranda: altura y grosor; barrotes: grosor y separación (m).</summary>
        public float Rail = 1.1f, RailThick = 0.1f, Bar = 0.025f, BarEvery = 0.22f;
        /// <summary>Colores: paredes, reborde y lámparas del pasillo.</summary>
        public Color Dark = new Color(0.1f, 0.115f, 0.16f), Rim = new Color(0.88f, 0.85f, 0.76f), Lamp = new Color(1f, 0.96f, 0.84f);
        /// <summary>Cámaras de adentro: profundidad al empezar y terminar, distancia detrás del último, altura a la que mira la salida, y la del capitán.</summary>
        public float FacesFrom = 9.6f, FacesTo = 0.2f, BacksBehind = 3f, BacksBehindTo = 2.1f, BacksLook = 0.1f, CaptainAhead = 1.55f, CaptainSlide = 0.35f;
        /// <summary>La salida, desde la cancha.</summary>
        public Vector3 OutFrom = new Vector3(-3.2f, 0.75f, 3f), OutTo = new Vector3(-4.6f, 2.4f, 8.6f), OutLook = new Vector3(0.6f, 0.5f, 0f), OutLookTo = new Vector3(-0.6f, 0.9f, 0.6f);
        /// <summary>Los botines que suben los últimos escalones.</summary>
        public Vector3 BootsFrom = new Vector3(-2.6f, 0.3f, 0.5f), BootsTo = new Vector3(-4f, 0.7f, 3f), BootsLook = new Vector3(0.5f, -0.1f, 0f), BootsLookTo = new Vector3(-0.8f, 0.9f, 0.5f);
        /// <summary>El local sale a la carrera.</summary>
        public Vector3 BurstFrom = new Vector3(-3.4f, 1.25f, 5.2f), BurstTo = new Vector3(-8.5f, 2.4f, 12f), BurstLook = new Vector3(0.4f, 0.5f, 0f), BurstLookTo = new Vector3(-3f, 1.1f, 6f);
    }
}

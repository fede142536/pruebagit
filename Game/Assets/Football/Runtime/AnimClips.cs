using System.IO;
using UnityEngine;

namespace Football.Game
{
    /// <summary>Una animación ya retargeteada a los 20 huesos del juego (ver <c>Tools/mixamo</c>): rotaciones locales por fotograma y vaivén de la pelvis.</summary>
    public sealed class AnimClip
    {
        /// <summary>Nombre del clip.</summary>
        public string Name;
        /// <summary>Se repite sin cortes (carrera, caminata, reposo).</summary>
        public bool Loop;
        /// <summary>Al terminar deja la última pose mientras el estado que la pidió siga vigente.</summary>
        public bool Hold;
        /// <summary>Velocidad del suelo con la que fue grabada (m/s, ya a la escala del jugador); 0 si no avanza.</summary>
        public float GroundSpeed;
        /// <summary>Velocidad de reproducción base.</summary>
        public float Rate;
        /// <summary>Fotogramas.</summary>
        public int Frames;
        /// <summary>Rotaciones locales: <see cref="AnimClips.BoneCount"/> huesos (sin la raíz) por fotograma.</summary>
        public Quaternion[] Rotations;
        /// <summary>Pelvis (x, y, z) por fotograma: desplazamiento en metros respecto de su posición de reposo.</summary>
        public Vector3[] Pelvis;

        /// <summary>Segundo del golpe al balón (el de mayor velocidad de la pierna); se calcula la primera vez que se pide, -1 = todavía no.</summary>
        public float ContactTime = -1f;

        /// <summary>Momento del ciclo (0 a 1) en el que el pie izquierdo está a mitad de su apoyo; se calcula la primera vez que se pide, -1 = todavía no.</summary>
        public float StanceTime = -1f;

        /// <summary>Duración en segundos.</summary>
        public float Length => Loop ? Frames / AnimClips.Fps : (Frames - 1) / AnimClips.Fps;
    }

    /// <summary>
    /// Curva suave (Catmull-Rom) entre los fotogramas grabados. Los clips vienen a 30 por segundo: yendo en línea recta de uno al otro, cada parte del cuerpo cambiaba de
    /// velocidad de golpe 30 veces por segundo, y a 60 FPS o en la repetición lenta se veía entrecortado.
    /// </summary>
    public struct ClipCurve
    {
        /// <summary>Los cuatro fotogramas vecinos: los dos del medio primero (son los que mandan) y después el anterior y el siguiente.</summary>
        public int A, B, Before, After;
        /// <summary>Cuánto pesa cada uno (suman 1).</summary>
        public float WeightA, WeightB, WeightBefore, WeightAfter;

        /// <summary>Prepara la curva en un punto de un clip.</summary>
        /// <param name="clip">Animación.</param>
        /// <param name="frame">Fotograma, con decimales.</param>
        public static ClipCurve At(AnimClip clip, float frame)
        {
            int last = clip.Frames - 1, a = Mathf.Clamp((int)frame, 0, last), b = Next(clip, a);
            float t = Mathf.Clamp01(frame - a), t2 = t * t, t3 = t2 * t;
            return new ClipCurve
            {
                A = a, B = b, Before = a > 0 ? a - 1 : clip.Loop ? last : 0, After = Next(clip, b),
                WeightA = 1.5f * t3 - 2.5f * t2 + 1f, WeightB = -1.5f * t3 + 2f * t2 + 0.5f * t, WeightBefore = -0.5f * t3 + t2 - 0.5f * t, WeightAfter = 0.5f * t3 - 0.5f * t2
            };
        }

        /// <summary>Corrimiento de la pelvis en este punto (m).</summary>
        /// <param name="clip">Animación.</param>
        public Vector3 Pelvis(AnimClip clip) =>
            clip.Pelvis[A] * WeightA + clip.Pelvis[B] * WeightB + clip.Pelvis[Before] * WeightBefore + clip.Pelvis[After] * WeightAfter;

        private static int Next(AnimClip clip, int frame) => frame + 1 < clip.Frames ? frame + 1 : clip.Loop ? 0 : frame;
    }

    /// <summary>Suma de poses con peso: junta rotaciones de varios fotogramas o animaciones y deja la mezcla en los huesos. Sin asignaciones por fotograma.</summary>
    public sealed class PoseMix
    {
        private const float Tiny = 1e-8f;
        private readonly float[] _sum = new float[AnimClips.BoneCount * 4];

        /// <summary>Empieza una mezcla nueva.</summary>
        public void Clear() => System.Array.Clear(_sum, 0, _sum.Length);

        /// <summary>
        /// Suma un punto de una animación. La primera tiene que pesar más que cero: de dos cuaterniones que son el mismo giro se elige el que está del lado de lo ya sumado, y si
        /// se empieza por uno que resta, los signos se dan vuelta a mitad de camino y la pose salta.
        /// </summary>
        /// <param name="clip">Animación.</param>
        /// <param name="at">Punto de su curva.</param>
        /// <param name="weight">Cuánto pesa.</param>
        /// <param name="turned">Está grabada mirando para el otro lado.</param>
        public void Add(AnimClip clip, in ClipCurve at, float weight, bool turned = false)
        {
            Add(clip.Rotations, at.A, weight * at.WeightA, turned);
            Add(clip.Rotations, at.B, weight * at.WeightB, turned);
            Add(clip.Rotations, at.Before, weight * at.WeightBefore, turned);
            Add(clip.Rotations, at.After, weight * at.WeightAfter, turned);
        }

        /// <summary>Deja la mezcla puesta en los huesos.</summary>
        /// <param name="bones">Los 20 huesos (la raíz queda sin tocar).</param>
        public void Write(Transform[] bones)
        {
            for (int b = 0, k = 0; b < AnimClips.BoneCount; b++, k += 4)
            {
                float x = _sum[k], y = _sum[k + 1], z = _sum[k + 2], w = _sum[k + 3], size = 1f / Mathf.Sqrt(Mathf.Max(Tiny, x * x + y * y + z * z + w * w));
                bones[b + 1].localRotation = new Quaternion(x * size, y * size, z * size, w * size);
            }
        }

        private void Add(Quaternion[] rotations, int frame, float weight, bool turned)
        {
            if (weight == 0f)
            {
                return;
            }

            float[] sum = _sum;
            for (int b = frame * AnimClips.BoneCount, k = 0; k < sum.Length; b++, k += 4)
            {
                Quaternion q = rotations[b];
                if (turned && k == 0)
                {
                    q = new Quaternion(q.z, q.w, -q.x, -q.y); // media vuelta de la pelvis: (0, 1, 0, 0) · q
                }

                float s = sum[k] * q.x + sum[k + 1] * q.y + sum[k + 2] * q.z + sum[k + 3] * q.w < 0f ? -weight : weight; // q y −q son el mismo giro
                sum[k] += q.x * s;
                sum[k + 1] += q.y * s;
                sum[k + 2] += q.z * s;
                sum[k + 3] += q.w * s;
            }
        }
    }

    /// <summary>Un giro con peso: arranca y frena de a poco (nunca más rápido que su límite) en vez de pasar de quieto a girar a fondo de un fotograma al otro.</summary>
    public struct HeavyTurn
    {
        /// <summary>Ángulo actual (grados).</summary>
        public float Value;
        private float _speed;

        /// <summary>Se pone en un ángulo, quieto.</summary>
        /// <param name="value">Ángulo (grados).</param>
        public void Set(float value)
        {
            Value = value;
            _speed = 0f;
        }

        /// <summary>Avanza hacia un ángulo y llega frenando, sin pasarse.</summary>
        /// <param name="gap">Lo que falta girar (grados, con signo).</param>
        /// <param name="most">Rapidez máxima (grados por segundo).</param>
        /// <param name="force">Cuánto puede cambiar esa rapidez (grados por segundo, cada segundo).</param>
        /// <param name="dt">Tiempo del fotograma (s).</param>
        public void Follow(float gap, float most, float force, float dt)
        {
            float size = Mathf.Abs(gap), want = Mathf.Min(most, Mathf.Min(Mathf.Sqrt(2f * force * size), size / dt)); // la rapidez desde la que todavía alcanza a frenar
            _speed = Mathf.MoveTowards(_speed, gap < 0f ? -want : want, force * dt);
            Value += _speed * dt;
        }
    }

    /// <summary>
    /// Animaciones de fútbol de <c>Resources/Anim/clips.bytes</c> (las genera <c>Tools/mixamo/import_animations.py</c> a partir de las de Mixamo). Se leen una vez;
    /// si el archivo falta, el juego sigue con la animación procedural de siempre.
    /// </summary>
    public static class AnimClips
    {
        /// <summary>Fotogramas por segundo de los clips.</summary>
        public const float Fps = 30f;
        /// <summary>Huesos animados por fotograma (los 20 del juego menos la raíz).</summary>
        public const int BoneCount = 19;
        private const string Magic = "ANM1";
        private const string ResourceName = "Anim/clips";
        private const float QuatScale = 1f / 32767f;

        private static AnimClip[] _clips;
        private static bool _loaded;

        /// <summary>Hay animaciones cargadas.</summary>
        public static bool Available
        {
            get
            {
                Load();
                return _clips != null && _clips.Length > 0;
            }
        }

        /// <summary>Busca un clip por nombre; null si no existe.</summary>
        public static AnimClip Find(string name)
        {
            Load();
            if (_clips == null)
            {
                return null;
            }

            for (int i = 0; i < _clips.Length; i++)
            {
                if (_clips[i].Name == name)
                {
                    return _clips[i];
                }
            }

            return null;
        }

        private static void Load()
        {
            if (_loaded)
            {
                return;
            }

            _loaded = true;
            TextAsset asset = Resources.Load<TextAsset>(ResourceName);
            if (asset == null)
            {
                Debug.LogWarning("Football: no se encontró Resources/" + ResourceName + ".bytes; los jugadores usan la animación procedural.");
                return;
            }

            try
            {
                _clips = Parse(asset.bytes);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("Football: no se pudieron leer las animaciones (" + e.Message + "); los jugadores usan la animación procedural.");
                _clips = null;
            }
        }

        /// <summary>Lee el contenido de <c>clips.bytes</c>.</summary>
        public static AnimClip[] Parse(byte[] bytes)
        {
            using (var r = new BinaryReader(new MemoryStream(bytes)))
            {
                if (new string(r.ReadChars(4)) != Magic)
                {
                    throw new InvalidDataException("formato desconocido");
                }

                int count = r.ReadInt32();
                var clips = new AnimClip[count];
                for (int c = 0; c < count; c++)
                {
                    var clip = new AnimClip { Name = r.ReadString(), Loop = r.ReadByte() != 0, Hold = r.ReadByte() != 0, GroundSpeed = r.ReadSingle(), Rate = r.ReadSingle() };
                    clip.Frames = r.ReadInt32();
                    clip.Rotations = new Quaternion[clip.Frames * BoneCount];
                    clip.Pelvis = new Vector3[clip.Frames];
                    for (int f = 0; f < clip.Frames; f++)
                    {
                        clip.Pelvis[f] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                        for (int b = 0; b < BoneCount; b++)
                        {
                            var q = new Quaternion(r.ReadInt16() * QuatScale, r.ReadInt16() * QuatScale, r.ReadInt16() * QuatScale, r.ReadInt16() * QuatScale);
                            clip.Rotations[f * BoneCount + b] = q.normalized;
                        }
                    }

                    clips[c] = clip;
                }

                return clips;
            }
        }
    }
}

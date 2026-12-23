using UnityEngine;

namespace Football.Game
{
    /// <summary>
    /// Cuentas del encuadre de las cámaras laterales: qué parte del césped entra en el cuadro según la altura, la distancia y el campo de visión.
    /// Con ellas la cámara se detiene antes de perder las líneas de banda y avanza lo necesario para mostrar los córners. Distancias en metros.
    /// </summary>
    public static class CameraFraming
    {
        /// <summary>La cámara mira un poco más allá del punto que sigue (m).</summary>
        public const float LookBeyond = 2f;
        private const float MaxDownDegrees = 89f;

        /// <summary>Distancia sobre el césped desde debajo de la cámara hasta el borde de abajo del cuadro.</summary>
        /// <param name="height">Altura de la cámara.</param>
        /// <param name="distance">Distancia horizontal al punto que sigue.</param>
        /// <param name="fov">Campo de visión vertical (grados).</param>
        public static float NearEdge(float height, float distance, float fov)
        {
            float down = Mathf.Min(MaxDownDegrees, Mathf.Atan2(height, distance + LookBeyond) * Mathf.Rad2Deg + fov * 0.5f);
            return height / Mathf.Tan(down * Mathf.Deg2Rad);
        }

        /// <summary>Punto más cercano (Z) que la cámara puede seguir sin que la banda de este lado se salga por abajo.</summary>
        /// <param name="touchline">Distancia del centro de la cancha a lo que debe verse (media cancha más el margen).</param>
        /// <param name="height">Altura de la cámara.</param>
        /// <param name="distance">Distancia horizontal al punto que sigue.</param>
        /// <param name="fov">Campo de visión vertical (grados).</param>
        public static float NearestFollow(float touchline, float height, float distance, float fov) =>
            Mathf.Min(0f, distance - NearEdge(height, distance, fov) - touchline);

        /// <summary>Media anchura de césped que entra en el cuadro a cierta distancia por delante de la cámara.</summary>
        /// <param name="ahead">Distancia horizontal desde la cámara.</param>
        /// <param name="height">Altura de la cámara.</param>
        /// <param name="distance">Distancia horizontal al punto que sigue.</param>
        /// <param name="fov">Campo de visión vertical (grados).</param>
        /// <param name="aspect">Ancho / alto de la pantalla.</param>
        public static float HalfWidthAt(float ahead, float height, float distance, float fov, float aspect)
        {
            float pitch = Mathf.Atan2(height, distance + LookBeyond);
            float depth = Mathf.Max(0f, ahead) * Mathf.Cos(pitch) + height * Mathf.Sin(pitch);
            return depth * Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad) * aspect;
        }

        /// <summary>Corre el centro de la cámara lo justo para que un punto a lo largo de la cancha quede dentro del cuadro.</summary>
        /// <param name="center">Centro previsto (X).</param>
        /// <param name="point">Punto que debe verse (X).</param>
        /// <param name="halfWidth">Media anchura visible a la altura de ese punto.</param>
        public static float Include(float center, float point, float halfWidth) => Mathf.Clamp(center, point - halfWidth, point + halfWidth);
    }
}

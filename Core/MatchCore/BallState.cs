using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.MatchCore
{
    /// <summary>Estado físico del balón. Origen en el centro del campo, Z hacia arriba.</summary>
    public sealed class BallState
    {
        /// <summary>Posición del centro del balón (Z = altura sobre el césped).</summary>
        public Vec3 Pos;

        /// <summary>Velocidad (m/s).</summary>
        public Vec3 Vel;

        /// <summary>Giro alrededor del eje vertical (rad/s); positivo curva hacia +Y si el balón viaja hacia +X.</summary>
        public float Spin
        {
            get => AngularVelocity.Z;
            set => SetSpin(new Vec3(0f, 0f, value), 0f, 0f);
        }

        /// <summary>Velocidad angular física en los ejes del campo (rad/s).</summary>
        public Vec3 AngularVelocity;
        internal float Flutter, FlightAge, FlutterPhase;

        /// <summary>Copia el estado completo para simular una trayectoria sin mover la pelota del partido.</summary>
        public void CopyFrom(BallState ball)
        {
            Pos = ball.Pos;
            Vel = ball.Vel;
            AngularVelocity = ball.AngularVelocity;
            Flutter = ball.Flutter;
            FlightAge = ball.FlightAge;
            FlutterPhase = ball.FlutterPhase;
        }

        internal void SetSpin(Vec3 angular, float flutter, float phase)
        {
            AngularVelocity = angular;
            Flutter = flutter;
            FlutterPhase = phase;
            FlightAge = 0f;
        }

        /// <summary>Coloca el balón en reposo.</summary>
        /// <param name="position">Posición sobre el césped.</param>
        public void PlaceAt(Vec2 position)
        {
            Pos = new Vec3(position.X, position.Y, 0f);
            Vel = Vec3.Zero;
            Spin = 0f;
        }
    }
}

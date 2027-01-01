using System;
using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.MatchCore
{
    /// <summary>
    /// La red del arco: una caja de hilos (fondo, costados y techo) que cede con la pelota, la frena y la devuelve despacio (D-287). Adentro la
    /// pelota no vuelve a salir; desde afuera la frena igual, así que tampoco la atraviesa un tiro que se va. Sin allocations.
    /// </summary>
    public static class NetPhysics
    {
        /// <summary>Después de un paso de <see cref="BallPhysics.Step"/> con la pelota adentro del arco: no pasa de la red ni vuelve a cruzar la línea.</summary>
        /// <param name="ball">Balón ya movido.</param>
        /// <param name="previous">Dónde estaba antes del paso.</param>
        /// <param name="dt">Duración del paso (s).</param>
        /// <param name="c">Cómo cede la red.</param>
        /// <param name="radius">Radio del balón (m).</param>
        /// <param name="pitch">Geometría del campo.</param>
        public static void HoldInside(BallState ball, Vec3 previous, float dt, NetConfig c, float radius, Pitch pitch)
        {
            float end = previous.X < 0f ? -1f : 1f, line = pitch.HalfLength;
            float depth = end * ball.Pos.X - line, speed = end * ball.Vel.X;
            if (depth < radius && speed < 0f)
            {
                speed = 0f; // la boca del arco: de adentro no sale
                depth = MathF.Max(depth, MathF.Min(end * previous.X - line, radius));
            }

            bool caught = Stretch(ref depth, ref speed, end * previous.X - line, pitch.Config.GoalDepth - radius, 1f, dt, c);
            float side = ball.Pos.Y < 0f ? -1f : 1f, across = side * ball.Pos.Y, drift = side * ball.Vel.Y;
            caught |= Stretch(ref across, ref drift, side * previous.Y, pitch.GoalHalfWidth - radius, 1f, dt, c);
            float height = ball.Pos.Z, rise = ball.Vel.Z;
            caught |= Stretch(ref height, ref rise, previous.Z, pitch.GoalHeight - 2f * radius, 1f, dt, c);
            Settle(ball, new Vec3(end * (line + depth), side * across, height), new Vec3(end * speed, side * drift, rise), caught, dt, c);
        }

        /// <summary>Lo mismo con la pelota afuera (un tiro que se va, o que cae arriba del arco): la red de costado, del techo o de atrás la frena.</summary>
        /// <param name="ball">Balón ya movido.</param>
        /// <param name="previous">Dónde estaba antes del paso.</param>
        /// <param name="dt">Duración del paso (s).</param>
        /// <param name="c">Cómo cede la red.</param>
        /// <param name="radius">Radio del balón (m).</param>
        /// <param name="pitch">Geometría del campo.</param>
        public static void HoldOutside(BallState ball, Vec3 previous, float dt, NetConfig c, float radius, Pitch pitch)
        {
            float end = ball.Pos.X < 0f ? -1f : 1f, line = pitch.HalfLength;
            float depth = end * ball.Pos.X - line, before = end * previous.X - line;
            float side = previous.Y < 0f ? -1f : 1f, across = side * ball.Pos.Y;
            float back = pitch.Config.GoalDepth + radius, wide = pitch.GoalHalfWidth + radius, top = pitch.GoalHeight;
            float height = ball.Pos.Z;
            if (depth <= 0f || depth >= back || MathF.Abs(across) >= wide || height >= top)
            {
                return;
            }

            // Por qué cara entró: la que tenía más cerca del lado de afuera antes de este paso.
            float outBack = before - back, outSide = side * previous.Y - wide, outTop = previous.Z - top;
            float speed = end * ball.Vel.X, drift = side * ball.Vel.Y, rise = ball.Vel.Z;
            if (outTop >= outSide && outTop >= outBack)
            {
                Stretch(ref height, ref rise, previous.Z, top, -1f, dt, c);
            }
            else if (outSide >= outBack)
            {
                Stretch(ref across, ref drift, side * previous.Y, wide, -1f, dt, c);
            }
            else
            {
                Stretch(ref depth, ref speed, before, back, -1f, dt, c);
            }

            Settle(ball, new Vec3(end * (line + depth), side * across, height), new Vec3(end * speed, side * drift, rise), true, dt, c);
        }

        /// <summary>
        /// Un eje contra una cara de la red. Pasada la cara, la pelota se frena en poco más de un paso (la distancia es proporcional a la velocidad con
        /// la que llegó), estira los hilos hasta su tope y vuelve despacio.
        /// </summary>
        /// <param name="at">Coordenada después del paso.</param>
        /// <param name="speed">Velocidad en ese eje.</param>
        /// <param name="before">Coordenada antes del paso.</param>
        /// <param name="face">Dónde está la cara.</param>
        /// <param name="outward">Hacia dónde estira: +1 si crece al pasarse, −1 si baja.</param>
        /// <param name="dt">Duración del paso (s).</param>
        /// <param name="c">Cómo cede la red.</param>
        /// <returns>Si la está tocando.</returns>
        private static bool Stretch(ref float at, ref float speed, float before, float face, float outward, float dt, NetConfig c)
        {
            float past = outward * (at - face), was = outward * (before - face), push = outward * speed;
            if (past <= 0f)
            {
                return false;
            }

            if (push > 0f)
            {
                float time = was < 0f ? dt * past / (past - was) : dt; // la parte del paso que ya hizo contra la red
                float left = MathF.Exp(-c.Drag * time);
                past = MathF.Max(was, 0f) + push / c.Drag * (1f - left);
                push *= left;
            }

            if (past >= c.MaxStretch)
            {
                past = c.MaxStretch;
                push = MathF.Min(push, 0f);
            }

            push = MathF.Max(push - c.Spring * past * dt, -c.ReturnSpeed);
            at = face + outward * past;
            speed = outward * push;
            return true;
        }

        /// <summary>Guarda posición y velocidad; los hilos también rozan la pelota: pierde velocidad en los otros ejes y deja de girar.</summary>
        private static void Settle(BallState ball, Vec3 at, Vec3 velocity, bool caught, float dt, NetConfig c)
        {
            ball.Pos = at;
            float keep = caught ? MathF.Exp(-c.Friction * dt) : 1f;
            ball.Vel = velocity * keep;
            ball.AngularVelocity *= keep;
            ball.Flutter = 0f;
        }
    }
}

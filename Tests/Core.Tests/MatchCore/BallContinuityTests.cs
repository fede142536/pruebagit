using System;
using Football.Core.Common;
using Football.Core.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.MatchCore
{
    /// <summary>La pelota va de un lugar a otro pasando por el medio: ni un mal control, ni el arquero, ni una gambeta la hacen aparecer en otro lado.</summary>
    public class BallContinuityTests
    {
        private const int Matches = 24;
        private const float Slack = 0.35f; // lo que la acomoda un pie o una mano en un cuadro

        [Test]
        public void TheBall_NeverAppearsSomewhereElse_DuringPlay()
        {
            int jumps = 0;
            float worst = 0f;
            string where = "";
            for (ulong seed = 1; seed <= Matches; seed++)
            {
                MatchEngine e = MatchEngineTests.NewEngine(900 + seed);
                float dt = 1f / e.Config.TickRate;
                Vec3 position = e.Ball.Pos;
                float speed = 0f;
                int playing = 0;
                while (!e.IsFinished)
                {
                    e.Tick();
                    playing = e.Phase == MatchPhase.Playing ? playing + 1 : 0;
                    float moved = (e.Ball.Pos - position).Length, extra = moved - MathF.Max(speed, e.Ball.Vel.Length) * dt;
                    if (playing > 2 && extra > Slack)
                    {
                        jumps++;
                        if (extra > worst)
                        {
                            worst = extra;
                            where = $"semilla {900 + seed}, minuto {e.Minute:0.00}, {(e.Owner == null ? "suelta" : e.Owner.IsKeeper ? "arquero" : "jugador")}";
                        }
                    }

                    position = e.Ball.Pos;
                    speed = e.Ball.Vel.Length;
                }
            }

            Assert.That(jumps, Is.Zero, $"el mayor salto: {worst:0.00} m ({where})");
        }
    }
}

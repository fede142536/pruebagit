using System;
using System.Collections.Generic;
using System.Linq;
using Football.Core.Common;
using Football.Core.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.MatchCore
{
    /// <summary>
    /// Pases fantasma: la persona solo mueve el joystick (nunca toca un botón de pase, tiro o centro) y, aun así, un jugador suyo
    /// con el balón no debe patearlo nunca (salvo el arquero, que según las reglas no se queda con él para siempre).
    /// </summary>
    [TestFixture]
    public class PhantomPassTests
    {
        private static int Matches => int.TryParse(Environment.GetEnvironmentVariable("PHANTOM_MATCHES"), out int n) ? n : 12;

        [Test]
        public void ACarrierThatTheHumanDoesNotKick_NeverKicksTheBallByItself()
        {
            var report = new Dictionary<string, int>();
            for (int m = 0; m < Matches; m++)
            {
                MatchEngine e = MatchEngineTests.NewEngine((ulong)(1000 + m));
                e.SetHuman(0, true);
                var wobble = new SeededRandom((ulong)(77 + m));
                float angle = 0f;
                int guard = 0;
                float[] lastKickTimer = new float[22];
                while (!e.IsFinished && guard++ < 100000)
                {
                    // Joystick: camina hacia el arco rival con giros; sin botones.
                    if (guard % 45 == 0)
                    {
                        angle = wobble.NextFloat() * 1.6f - 0.8f;
                    }

                    float dir = e.Teams[0].AttackDirection;
                    e.SetInput(0, new MatchInput { Move = new Vec2(dir * MathF.Cos(angle), MathF.Sin(angle)) });
                    MatchPlayer before = e.Owner;
                    bool humanHad = before != null && before.Team == 0 && e.Teams[0].Controlled == before;
                    PlayerAction actionBefore = humanHad ? before.Action : PlayerAction.Idle;
                    MatchPhase phase = e.Phase;
                    e.Tick();
                    for (int i = 0; i < 11; i++)
                    {
                        MatchPlayer p = e.Teams[0].Players[i];
                        bool rose = lastKickTimer[i] < p.KickTimer;
                        bool kicked = rose && (Math.Abs(p.KickTimer - e.Config.Player.KickCooldown) < 1e-4f || (humanHad && before == p && !e.Teams[0].Players[i].IsKeeper && e.Owner != p && Math.Abs(p.KickTimer - e.Config.Tuning.HeavyTouchLockout) < 1e-4f));
                        lastKickTimer[i] = p.KickTimer;
                        if (!kicked)
                        {
                            continue;
                        }

                        bool restart = phase == MatchPhase.SetPiece || e.Phase == MatchPhase.SetPiece;
                        string key = (p.IsKeeper ? "arquero" : "campo") + (restart ? " en saque" : " en juego") + (humanHad && before == p ? " controlado" : " sin control");
                        report[key] = report.TryGetValue(key, out int c) ? c + 1 : 1;
                    }
                }
            }

            TestContext.WriteLine(string.Join("\n", report.OrderBy(k => k.Key).Select(k => k.Key + ": " + k.Value)));
            int phantom = report.Where(k => k.Key.StartsWith("campo en juego")).Sum(k => k.Value);
            Assert.That(phantom, Is.Zero, "pases fantasma de jugadores de campo:\n" + string.Join("\n", report.Select(k => k.Key + ": " + k.Value)));
        }
    }
}

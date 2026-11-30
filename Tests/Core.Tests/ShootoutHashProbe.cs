using System.Collections.Generic;
using System.Linq;
using Football.Core.Common;
using Football.Core.Competitions;
using NUnit.Framework;

namespace Football.Core.Tests
{
    public class ShootoutHashProbe
    {
        [Test, Explicit("sondeo")]
        public void Hash()
        {
            ulong h = 14695981039346656037UL;
            for (ulong seed = 1; seed <= 600; seed++)
            {
                var home = Enumerable.Range(0, 11).Select(i => new ShootoutTaker(i, 0.3f + 0.05f * i)).ToList();
                var away = Enumerable.Range(20, 11).Select(i => new ShootoutTaker(i, 0.9f - 0.04f * (i - 20))).ToList();
                ShootoutResult r = PenaltyShootout.Run(home, away, 0.5f, 0.6f, new SeededRandom(seed), 5, 0.76f, 0.3f, 0.18f, new[] { 0.45f, 0.95f });
                foreach (ShootoutKick k in r.Kicks) { h = (h ^ (ulong)(k.Team * 1000 + k.PlayerId * 10 + (k.Scored ? 1 : 0) + k.Number * 100000)) * 1099511628211UL; }
                h = (h ^ (ulong)(r.HomeGoals * 31 + r.AwayGoals)) * 1099511628211UL;
            }
            TestContext.Out.WriteLine("HASH " + h);
        }
    }
}

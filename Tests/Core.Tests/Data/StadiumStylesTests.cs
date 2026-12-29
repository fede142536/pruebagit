using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Football.Core.Data;
using Football.Core.Tests.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.Data
{
    /// <summary>Cada club tiene su estadio (D-341): los grandes no se repiten y los chicos conservan el de una sola bandeja.</summary>
    [TestFixture]
    public class StadiumStylesTests
    {
        private const int BigCapacity = 40000;
        private static readonly JsonSerializerOptions Options = new JsonSerializerOptions { IncludeFields = true };

        private static readonly StadiumStyles Styles = Load();

        /// <summary>Lee el archivo de estadios del repositorio.</summary>
        internal static StadiumStyles Load() => JsonSerializer.Deserialize<StadiumStyles>(File.ReadAllText(TeamBuilderTests.RepoFile("Data", "teams", "stadiums.json")), Options);


        private static readonly TeamDefinition[] Teams = new[] { "argentina.json", "leagues.json", "continental.json" }
            .SelectMany(f => JsonSerializer.Deserialize<TeamDatabase>(File.ReadAllText(TeamBuilderTests.RepoFile("Data", "teams", f)), Options).Teams).ToArray();

        private static int Capacity(TeamDefinition team) => team.Club != null && team.Club.Capacity > 0 ? team.Club.Capacity : Styles.Of(team.Name).Capacity;

        private static string Shape(TeamDefinition team)
        {
            StadiumStyle s = Styles.Of(team.Name);
            StandRows r = Styles.Rows(s, Capacity(team));
            return string.Join("|", r.Far, r.Near, r.Left, r.Right, s.Open, s.Rise, s.Roof, s.Frame, s.Lights, s.Boxes, s.Wall, s.Cover, s.Track, s.Place, s.Trays, s.Tower, s.Round, s.Gap, s.OpenFar, s.CornerTowers);
        }

        [Test]
        public void EveryClub_HasItsOwnStyleAndACapacity()
        {
            Assert.That(Styles.Clubs.Select(s => s.Club), Is.EquivalentTo(Teams.Select(t => t.Name)));
            Assert.That(Teams.Where(t => Capacity(t) <= 0).Select(t => t.Name), Is.Empty);
        }

        [Test]
        public void Values_AreValid()
        {
            var color = new Regex("^(#[0-9A-F]{6}|Shirt|Second)$");
            foreach (StadiumStyle s in Styles.Clubs)
            {
                Assert.That(Enum.GetNames(typeof(StadiumRoof)), Does.Contain(s.Roof), s.Club);
                Assert.That(Enum.GetNames(typeof(StadiumFrame)), Does.Contain(s.Frame), s.Club);
                Assert.That(Enum.GetNames(typeof(StadiumLights)), Does.Contain(s.Lights), s.Club);
                Assert.That(Enum.GetNames(typeof(StadiumPlace)), Does.Contain(s.Place), s.Club);
                Assert.That(new[] { s.Wall, s.Cover, s.Track }, Is.All.Match(color.ToString()), s.Club);
                Assert.That(s.Rise, Is.InRange(0.4f, 0.85f), s.Club);
                Assert.That(s.Boxes, Is.InRange(0, 2), s.Club);
            }
        }

        [Test]
        public void BigStadiums_AreAllDifferent()
        {
            var repeated = Teams.Where(t => Capacity(t) >= BigCapacity).GroupBy(Shape).Where(g => g.Count() > 1).Select(g => string.Join(" = ", g.Select(t => t.Name)));
            Assert.That(repeated, Is.Empty);
        }

        [Test]
        public void SmallStadiums_KeepTheSingleEvenRing()
        {
            foreach (TeamDefinition team in Teams.Where(t => Capacity(t) <= Styles.SmallCapacity))
            {
                StandRows rows = Styles.Rows(Styles.Of(team.Name), Capacity(team));
                Assert.That(new[] { rows.Far, rows.Near, rows.Left, rows.Right, rows.Corner(true, false) }, Is.All.EqualTo(Styles.SmallRows), team.Name);
            }
        }

        [Test]
        public void MoreCapacity_NeverMeansFewerRows_AndNeverMoreThanTheMaximum()
        {
            foreach (StadiumStyle style in Styles.Clubs)
            {
                int last = 0;
                for (int capacity = 5000; capacity <= 120000; capacity += 2500)
                {
                    int rows = Styles.Rows(style, capacity).Tallest;
                    Assert.That(rows, Is.GreaterThanOrEqualTo(last).And.LessThanOrEqualTo(Styles.MaxRows + (Styles.HasUpper(capacity) ? Styles.UpperRowsTo : 0)), style.Club);
                    last = rows;
                }
            }
        }

        [Test]
        public void OpenCorners_HaveNoRows_AndClosedOnesFollowTheLowerStand()
        {
            var open = new StandRows(12, 10, 8, 9, true);
            var closed = new StandRows(12, 10, 8, 9, false);
            Assert.That(open.Corner(true, true), Is.Zero);
            Assert.That(closed.Corner(true, false), Is.EqualTo(8));
            Assert.That(closed.Corner(false, true), Is.EqualTo(9));
            Assert.That(closed.Tallest, Is.EqualTo(12));
        }

        [Test]
        public void BigStadiums_HaveASecondTray_AndTheOthersDoNot()
        {
            foreach (TeamDefinition team in Teams)
            {
                StandRows rows = Styles.Rows(Styles.Of(team.Name), Capacity(team));
                Assert.That(rows.HasUpper(rows.Tallest), Is.EqualTo(Capacity(team) >= Styles.UpperCapacity && Styles.Of(team.Name).Trays != 1), team.Name);
                foreach (int side in new[] { rows.Far, rows.Near, rows.Left, rows.Right }.Where(rows.HasUpper))
                {
                    Assert.That(side - rows.Upper, Is.GreaterThanOrEqualTo(Styles.UpperLeastRows), team.Name);
                    if (rows.Top > 0)
                    {
                        Assert.That(new[] { rows.Top - rows.Upper, side - rows.Top }, Is.All.GreaterThanOrEqualTo(Styles.UpperLeastRows), team.Name);
                        continue;
                    }

                    Assert.That(rows.Upper, Is.GreaterThanOrEqualTo(side - rows.Upper), team.Name + ": la de arriba nunca es más grande que la de abajo");
                }
            }
        }

        [Test]
        public void SecondTray_StartsRightAtItsCapacity_AndMakesTheStadiumTaller()
        {
            var style = new StadiumStyle { Club = "Boca Juniors" };
            StandRows before = Styles.Rows(style, Styles.UpperCapacity - 1), after = Styles.Rows(style, Styles.UpperCapacity);
            Assert.That(before.Upper, Is.Zero);
            Assert.That(before.Tray(before.Far), Is.Zero);
            Assert.That(after.Far, Is.GreaterThanOrEqualTo(before.Far + Styles.UpperRowsFrom));
            Assert.That(after.Tray(after.Upper), Is.EqualTo(1));
            Assert.That(after.Tray(after.Upper - 1), Is.Zero);
        }

        [Test]
        public void FiveBigArgentineStadiums_KeepWhatMakesThemRecognizable()
        {
            StandRows Of(string club) => Styles.Rows(Styles.Of(club), Capacity(Teams.First(t => t.Name == club)));
            StandRows boca = Of("Boca Juniors");
            Assert.That(boca.Top, Is.GreaterThan(boca.Upper), "tres bandejas");
            Assert.That(boca.Far, Is.EqualTo(Styles.TowerRows), "enfrente, palcos");
            Assert.That(boca.Corner(true, false), Is.Zero);
            Assert.That(boca.Corner(true, true), Is.EqualTo(boca.Left), "herradura");
            Assert.That(Of("Independiente").Open && Styles.Of("Independiente").CornerTowers);
            Assert.That(Of("San Lorenzo").Upper, Is.Zero, "una sola bandeja");
            foreach (string oval in new[] { "River Plate", "Racing Club" })
            {
                Assert.That(Styles.Of(oval).Round, Is.GreaterThan(10f), oval);
            }
        }

        [Test]
        public void RoundCorners_NeverReachTheBoards()
        {
            foreach (StadiumStyle s in Styles.Clubs.Where(s => s.Round > 0f))
            {
                // La esquina de los carteles está a Round·√2 del centro de la curva; la primera fila, a Round + Gap.
                Assert.That(s.Round * Math.Sqrt(2), Is.LessThan(s.Round + s.Gap + 0.75), s.Club);
            }

            Assert.That(Styles.SoftRound, Is.GreaterThan(3f), "los demás estadios cerrados también doblan en curva");
            Assert.That(Styles.SoftRound * Math.Sqrt(2), Is.LessThan(Styles.SoftRound + Styles.SoftGap + 0.75));
        }

        [Test]
        public void UnknownClub_GetsAStyleOfItsOwn_AlwaysTheSame()
        {
            string Text(string club) => JsonSerializer.Serialize(Styles.Of(club), Options);
            Assert.That(Text("Club Inventado"), Is.EqualTo(Text("Club Inventado")));
            var different = new HashSet<string>(Enumerable.Range(0, 20).Select(i => Shape(new TeamDefinition { Name = "Club " + i })));
            Assert.That(different.Count, Is.GreaterThan(10));
        }

        [Test]
        public void GameCopy_IsInSync() =>
            Assert.That(File.ReadAllText(TeamBuilderTests.RepoFile("Game", "Assets", "Football", "Resources", "stadiums.json")), Is.EqualTo(File.ReadAllText(TeamBuilderTests.RepoFile("Data", "teams", "stadiums.json"))));
    }
}

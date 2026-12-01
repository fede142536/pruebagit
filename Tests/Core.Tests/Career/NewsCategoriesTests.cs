using System.IO;
using System.Linq;
using Football.Core.Career;
using Football.Core.Common;
using Football.Core.Management;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    /// <summary>Temas de las noticias del buzón: cada clave tiene el suyo y se pueden apagar (menos los avisos obligatorios).</summary>
    public class NewsCategoriesTests
    {
        [Test]
        public void EveryNewsKey_HasAnExplicitCategory()
        {
            string path = OperationsTests.Find("Data", "locale", "news.es.json");
            var table = StringTable.Parse(File.ReadAllText(path));
            var missing = table.Keys.Where(k => k.StartsWith("news.") && !NewsCategories.TryOf(k, out _)).ToList();
            Assert.That(missing, Is.Empty, "claves de noticia sin tema: " + string.Join(", ", missing));
        }

        [Test]
        public void ATurnedOffCategory_StopsArrivingInTheInbox_ButMandatoryOnesStill()
        {
            CareerSession s = CareerSessionTests.NewCareer(8);
            Assert.That(s.IsNewsEnabled(NewsCategory.Transfers), Is.True, "de fábrica llegan todas");

            s.SetNewsEnabled(NewsCategory.Transfers, false);
            Assert.That(s.IsNewsEnabled(NewsCategory.Transfers), Is.False);
            Assert.That(s.IsNewsEnabled(NewsCategory.Squad), Is.True, "apagar uno no apaga los demás");

            int before = s.Inbox.Chronological.Count;
            s.Inbox.Post("news.offer_received");
            Assert.That(s.Inbox.Chronological.Count, Is.EqualTo(before), "un tema apagado no deja noticias");
            s.Inbox.Post("news.board_review", "50");
            Assert.That(s.Inbox.Chronological.Count, Is.EqualTo(before + 1), "los demás temas siguen");

            s.SetNewsEnabled(NewsCategory.Board, false);
            s.Inbox.Post("news.manager_sacked");
            Assert.That(s.Inbox.Chronological.Count, Is.EqualTo(before + 2), "el despido llega aunque se apague la directiva");

            s.SetNewsEnabled(NewsCategory.Transfers, true);
            s.Inbox.Post("news.offer_received");
            Assert.That(s.Inbox.Chronological.Count, Is.EqualTo(before + 3));
        }

        [Test]
        public void TheChoice_TravelsWithTheSavedGame()
        {
            CareerSession s = CareerSessionTests.NewCareer(9);
            s.SetNewsEnabled(NewsCategory.Club, false);
            s.SetNewsEnabled(NewsCategory.Squad, false);
            var restored = OperationsState.Parse(s.Data.Ops.Serialize());
            Assert.That(restored.Blobs["newsoff"].Split(',').Length, Is.EqualTo(2));
            s.SetNewsEnabled(NewsCategory.Club, true);
            Assert.That(s.IsNewsEnabled(NewsCategory.Club), Is.True);
            Assert.That(s.IsNewsEnabled(NewsCategory.Squad), Is.False);
        }
    }
}

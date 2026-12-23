using System;
using System.Collections.Generic;
using Football.Core.Common;
using Football.Core.Domain;
using Football.Core.Management;
using NUnit.Framework;

namespace Football.Core.Tests.Management
{
    /// <summary>Tipo de cada dato de las noticias: qué número es un jugador, cuál un monto y cuál se muestra tal cual.</summary>
    public class NewsArgsTests
    {
        [Test]
        public void InjuryDays_AreNeverTakenForAPlayer()
        {
            var bus = new EventBus();
            var inbox = new Inbox(1, bus, () => new DateTime(2027, 4, 11), _ => 1);
            bus.Publish(new PlayerInjured { PlayerId = 7, Days = 18 });
            NewsItem item = inbox.Items[0];
            Assert.That(item.Key, Is.EqualTo("news.injury"));
            Assert.That(NewsArgs.KindOf(item.Key, Array.IndexOf(item.Args, "7")), Is.EqualTo(NewsArgKind.Player));
            Assert.That(NewsArgs.KindOf(item.Key, Array.IndexOf(item.Args, "18")), Is.EqualTo(NewsArgKind.Plain), "los días no son un jugador, aunque exista el número 18");
        }

        [TestCase("news.suspension", 1)]
        [TestCase("news.relapse", 1)]
        [TestCase("news.callup_injury", 1)]
        [TestCase("news.leave_request", 1)]
        [TestCase("news.youth_intake", 0)]
        [TestCase("news.youth_intake", 1)]
        [TestCase("news.playoff_qualified", 0)]
        [TestCase("news.board_checkpoint", 2)]
        [TestCase("news.press_unbeaten", 0)]
        public void Counts_AreShownAsTheyAre(string key, int index) => Assert.That(NewsArgs.KindOf(key, index), Is.EqualTo(NewsArgKind.Plain));

        [TestCase("news.transfer_in", 1)]
        [TestCase("news.transfer_out", 1)]
        [TestCase("news.offer_received", 2)]
        [TestCase("news.renewal_counter", 1)]
        [TestCase("news.loan_bought", 2)]
        [TestCase("news.loan_offer_obligation", 3)]
        public void RawAmounts_AreMoney(string key, int index) => Assert.That(NewsArgs.KindOf(key, index), Is.EqualTo(NewsArgKind.Money));

        [Test]
        public void EveryKey_WithASpecialArgument_HasAText()
        {
            Dictionary<string, string> texts = StringTable.Parse(System.IO.File.ReadAllText(Career.OperationsTests.Find("Data", "locale", "news.es.json")));
            foreach (string key in NewsArgs.Keys)
            {
                Assert.That(texts.ContainsKey(key), Is.True, key);
            }
        }
    }
}

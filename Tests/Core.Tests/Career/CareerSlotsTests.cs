using System;
using System.IO;
using Football.Core.Career;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    /// <summary>Ranuras de guardado del Modo Carrera.</summary>
    public class CareerSlotsTests
    {
        private string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "slots_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
        }

        [TearDown]
        public void TearDown() => Directory.Delete(_dir, true);

        private void SaveTo(int slot, int seed)
        {
            CareerSession s = CareerSessionTests.NewCareer(seed);
            s.SyncData();
            CareerFile.Save(CareerSlots.PathOf(_dir, slot), s.Data);
        }

        [Test]
        public void FileNames_AreDistinct_AndOutOfRangeIsRejected()
        {
            Assert.That(CareerSlots.FileName(1), Is.Not.EqualTo(CareerSlots.FileName(2)));
            Assert.Throws<ArgumentOutOfRangeException>(() => CareerSlots.FileName(0));
            Assert.Throws<ArgumentOutOfRangeException>(() => CareerSlots.FileName(CareerSlots.Count + 1));
        }

        [Test]
        public void Summaries_AreIndependentPerSlot_AndEmptyOnesSayNothing()
        {
            SaveTo(2, 301);
            Assert.That(CareerSlots.Summarize(_dir, 1).Exists, Is.False);
            CareerSlotSummary two = CareerSlots.Summarize(_dir, 2);
            Assert.That(two.Exists, Is.True);
            Assert.That(two.Unreadable, Is.False);
            Assert.That(two.ClubName, Is.Not.Empty);
            Assert.That(two.Season, Is.GreaterThan(2000));
            Assert.That(CareerSlots.FirstFree(_dir), Is.EqualTo(1));
        }

        [Test]
        public void ACorruptFile_IsReportedAsUnreadable_NotAsAnException()
        {
            File.WriteAllText(CareerSlots.PathOf(_dir, 3), "esto no es una partida");
            CareerSlotSummary s = CareerSlots.Summarize(_dir, 3);
            Assert.That(s.Exists, Is.True);
            Assert.That(s.Unreadable, Is.True);
        }

        [Test]
        public void TheLegacySingleSave_MovesToSlotOne_OnlyIfItIsFree()
        {
            SaveTo(1, 302);
            File.Move(CareerSlots.PathOf(_dir, 1), Path.Combine(_dir, CareerSlots.LegacyFileName));
            Assert.That(CareerSlots.MigrateLegacy(_dir), Is.True);
            Assert.That(CareerSlots.Summarize(_dir, 1).Exists, Is.True);
            Assert.That(File.Exists(Path.Combine(_dir, CareerSlots.LegacyFileName)), Is.False);

            File.WriteAllText(Path.Combine(_dir, CareerSlots.LegacyFileName), "otra");
            Assert.That(CareerSlots.MigrateLegacy(_dir), Is.False, "la ranura 1 ocupada no se pisa");
        }

        [Test]
        public void Delete_RemovesTheSlotAndItsBackups_ButNotTheOthers()
        {
            SaveTo(1, 303);
            SaveTo(2, 304);
            SaveTo(1, 305); // genera un respaldo de la ranura 1
            CareerSlots.Delete(_dir, 1);
            Assert.That(Directory.GetFiles(_dir, "carrera_1*"), Is.Empty);
            Assert.That(CareerSlots.Summarize(_dir, 2).Exists, Is.True);
        }

        [Test]
        public void FirstFree_IsZero_WhenAllFiveAreTaken()
        {
            for (int s = 1; s <= CareerSlots.Count; s++)
            {
                File.WriteAllText(CareerSlots.PathOf(_dir, s), "x");
            }

            Assert.That(CareerSlots.FirstFree(_dir), Is.EqualTo(0));
        }
    }
}

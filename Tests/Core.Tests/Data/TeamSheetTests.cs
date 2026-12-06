using System;
using System.IO;
using System.Linq;
using Football.Core.Data;
using NUnit.Framework;

namespace Football.Core.Tests.Data
{
    /// <summary>Excel de planteles: exportar, editar, importar y rechazar lo inválido.</summary>
    public class TeamSheetTests
    {
        private static TeamDatabase Base() => new TeamDatabase
        {
            Teams = new[] { Team("Alfa FC", 70), Team("Beta SC", 65) },
            FreeAgents = new[] { new PlayerDefinition { Name = "Libre Uno", Position = "DC", Rating = 60 } }
        };

        private static TeamDefinition Team(string name, int rating)
        {
            string[] pos = { "POR", "DFC", "DFC", "LI", "LD", "MC", "MC", "MCO", "EI", "ED", "DC", "DC" };
            return new TeamDefinition
            {
                Name = name, ShortName = name.Substring(0, 3).ToUpperInvariant(),
                Players = pos.Select((p, i) => new PlayerDefinition { Name = name + " J" + i, Number = i + 1, Position = p, Rating = rating, Nationality = "ARG", Age = 25 }).ToArray()
            };
        }

        private static MemoryStream Book(params XlsxSheet[] sheets)
        {
            var ms = new MemoryStream();
            XlsxFile.Write(ms, sheets);
            ms.Position = 0;
            return ms;
        }

        private static XlsxSheet Sheet(string name, params string[][] rows)
        {
            var s = new XlsxSheet { Name = name };
            s.Rows.AddRange(rows);
            return s;
        }

        [Test]
        public void Export_ThenImport_WithoutEdits_KeepsEverything()
        {
            TeamDatabase db = Base();
            var ms = new MemoryStream();
            TeamSheet.Export(ms, db);
            ms.Position = 0;
            TeamSheetResult r = TeamSheet.Import(ms, db);
            Assert.That(r.Problems, Is.Empty);
            Assert.That(r.Database.Teams.Select(t => t.Name), Is.EqualTo(new[] { "Alfa FC", "Beta SC" }));
            Assert.That(r.Database.Teams[0].Players.Length, Is.EqualTo(12));
            Assert.That(r.Database.Teams[0].Players[0].Rating, Is.EqualTo(70));
            Assert.That(r.Database.FreeAgents.Length, Is.EqualTo(1));
            Assert.That(r.TeamsAdded, Is.EqualTo(0));
        }

        [Test]
        public void EditingARating_UpdatesOnlyThatTeam_AndTheOriginalIsUntouched()
        {
            TeamDatabase db = Base();
            var ms = new MemoryStream();
            TeamSheet.Export(ms, db);
            ms.Position = 0;
            var sheets = XlsxFile.Read(ms);
            XlsxSheet players = sheets.First(s => s.Name == TeamSheet.PlayersSheet);
            string[] row = players.Rows.First(x => x[1] == "Beta SC J3");
            row[4] = "88";
            ms = new MemoryStream();
            XlsxFile.Write(ms, sheets);
            ms.Position = 0;
            TeamSheetResult r = TeamSheet.Import(ms, db);
            Assert.That(r.Database.Teams[1].Players[3].Rating, Is.EqualTo(88));
            Assert.That(db.Teams[1].Players[3].Rating, Is.EqualTo(65), "la base original no se modifica");
        }

        [Test]
        public void ANewTeam_IsAdded_WithItsPlayers_AndDefaultsForWhatIsMissing()
        {
            string[] head = { "Equipo", "Nombre", "Dorsal", "Posición", "Media", "Nacionalidad", "Edad" };
            string[] pos = { "POR", "DFC", "DFC", "LI", "LD", "MC", "MC", "MCO", "EI", "ED", "DC" };
            var rows = new[] { head }.Concat(pos.Select((p, i) => new[] { "Flamengo", "Jugador " + i, (i + 1).ToString(), p, "74", "BRA", "27" })).ToArray();
            TeamSheetResult r = TeamSheet.Import(Book(
                Sheet(TeamSheet.TeamsSheet, new[] { "Equipo", "Sigla", "Camiseta local" }, new[] { "Flamengo", "FLA", "#CC0000" }),
                Sheet(TeamSheet.PlayersSheet, rows)), Base());
            Assert.That(r.Problems, Is.Empty);
            Assert.That(r.TeamsAdded, Is.EqualTo(1));
            TeamDefinition t = r.Database.Teams.Last();
            Assert.That(t.Name, Is.EqualTo("Flamengo"));
            Assert.That(t.Home.Shirt, Is.EqualTo("#CC0000"));
            Assert.That(t.Players.Length, Is.EqualTo(11));
            Assert.That(t.Players[0].Nationality, Is.EqualTo("BRA"));
        }

        [Test]
        public void ANewTeam_GoesBeforeTheVintageOnlyClubs_SoTheClassicListStaysAPrefix()
        {
            TeamDatabase db = Base();
            db.Teams[1].VintageOnly = true;
            string[] pos = { "POR", "DFC", "DFC", "LI", "LD", "MC", "MC", "MCO", "EI", "ED", "DC" };
            var rows = new[] { new[] { "Equipo", "Nombre", "Posicion", "Media" } }.Concat(pos.Select((p, i) => new[] { "Nuevo FC", "J" + i, p, "70" })).ToArray();
            TeamSheetResult r = TeamSheet.Import(Book(Sheet(TeamSheet.PlayersSheet, rows), Sheet(TeamSheet.TeamsSheet, new[] { "Equipo" }, new[] { "Nuevo FC" })), db);
            Assert.That(r.Database.Teams.Select(t => t.Name), Is.EqualTo(new[] { "Alfa FC", "Nuevo FC", "Beta SC" }));
        }

        private static TeamSheetResult ImportForeign(string league, string cup, TeamDatabase db)
        {
            string[] pos = { "POR", "DFC", "DFC", "LI", "LD", "MC", "MC", "MCO", "EI", "ED", "DC" };
            var rows = new[] { new[] { "Equipo", "Nombre", "Posicion", "Media" } }.Concat(pos.Select((p, i) => new[] { "Flamengo", "J" + i, p, "76" })).ToArray();
            return TeamSheet.Import(Book(Sheet(TeamSheet.TeamsSheet, new[] { "Equipo", "Liga", "Copa" }, new[] { "Flamengo", league, cup }), Sheet(TeamSheet.PlayersSheet, rows)), db);
        }

        [Test]
        public void ANewTeamFromAnotherLeague_KeepsItsLeagueAndCup_AndGoesAfterEverythingElse()
        {
            TeamDatabase db = Base();
            db.Teams[1].VintageOnly = true;
            TeamSheetResult r = ImportForeign("Brasil", "libertadores", db);
            Assert.That(r.Problems, Is.Empty);
            TeamDefinition t = r.Database.Teams.Last();
            Assert.That(t.Name, Is.EqualTo("Flamengo"));
            Assert.That(t.IsForeign, Is.True);
            Assert.That(t.League, Is.EqualTo("Brasil"));
            Assert.That(t.Cup, Is.EqualTo("Libertadores"));
            Assert.That(t.CupIndex, Is.EqualTo(0));
        }

        [Test]
        public void TheLeagueAndCup_SurviveAnExportImportRoundTrip()
        {
            TeamDatabase merged = ImportForeign("Uruguay", "Sudamericana", Base()).Database;
            var ms = new MemoryStream();
            TeamSheet.Export(ms, merged);
            ms.Position = 0;
            TeamDefinition back = TeamSheet.Import(ms, Base()).Database.Teams.Single(t => t.Name == "Flamengo");
            Assert.That(back.League, Is.EqualTo("Uruguay"));
            Assert.That(back.CupIndex, Is.EqualTo(1));
        }

        [Test]
        public void AnArgentineTeam_CannotMoveToAnotherLeague_AndACupNeedsAForeignClub()
        {
            string[] head = { "Equipo", "Liga", "Copa" };
            TeamSheetResult r = TeamSheet.Import(Book(Sheet(TeamSheet.TeamsSheet, head, new[] { "Alfa FC", "Brasil", "" }, new[] { "Beta SC", "Argentina", "Libertadores" }, new[] { "Beta SC", "", "Mundial" })), Base());
            Assert.That(r.Database.Teams.All(t => !t.IsForeign), Is.True);
            Assert.That(r.Problems.Any(p => p.Contains("no puede cambiar")), Is.True);
            Assert.That(r.Problems.Any(p => p.Contains("solo se asigna a clubes de otras ligas")), Is.True);
            Assert.That(r.Problems.Any(p => p.Contains("desconocida")), Is.True);
            Assert.That(r.Database.Teams.All(t => string.IsNullOrEmpty(t.Cup)), Is.True);
        }

        [Test]
        public void BadRows_AreRejectedWithTheReason_AndTheRestIsKept()
        {
            string[] head = { "Equipo", "Nombre", "Posicion", "Media" };
            TeamSheetResult r = TeamSheet.Import(Book(Sheet(TeamSheet.PlayersSheet, head,
                new[] { "Alfa FC", "Sin posición válida", "XYZ", "70" },
                new[] { "Alfa FC", "Media rara", "DC", "150" },
                new[] { "No Existe FC", "Perdido", "DC", "70" })), Base());
            Assert.That(r.Problems.Count, Is.GreaterThanOrEqualTo(3));
            Assert.That(r.Problems.Any(p => p.Contains("fila 2") && p.Contains("posición")), Is.True);
            Assert.That(r.Problems.Any(p => p.Contains("no existe")), Is.True);
            Assert.That(r.Database.Teams[0].Players.Length, Is.EqualTo(12), "sin filas válidas, el plantel original queda");
        }

        [Test]
        public void ARosterThatCannotBePlayed_IsIgnored_AndTheOldOneStays()
        {
            string[] head = { "Equipo", "Nombre", "Posicion", "Media" };
            TeamSheetResult r = TeamSheet.Import(Book(Sheet(TeamSheet.PlayersSheet, head, new[] { "Alfa FC", "Solo uno", "DC", "70" })), Base());
            Assert.That(r.Database.Teams[0].Players.Length, Is.EqualTo(12));
            Assert.That(r.Problems.Any(p => p.Contains("se ignora")), Is.True);
        }

        [Test]
        public void ANewTeamWithoutEnoughPlayers_IsNotAdded()
        {
            TeamSheetResult r = TeamSheet.Import(Book(Sheet(TeamSheet.TeamsSheet, new[] { "Equipo" }, new[] { "Fantasma" })), Base());
            Assert.That(r.Database.Teams.Length, Is.EqualTo(2));
            Assert.That(r.TeamsAdded, Is.EqualTo(0));
            Assert.That(r.Problems, Is.Not.Empty);
        }

        [Test]
        public void NamesMatchWithoutCaseOrAccents_AndColumnsCanBeReordered()
        {
            TeamDatabase db = Base();
            db.Teams[0].Name = "Vélez Sarsfield";
            string[] head = { "MEDIA", "nombre", "EQUIPO", "posición" };
            TeamSheetResult r = TeamSheet.Import(Book(Sheet(TeamSheet.PlayersSheet,
                new[] { head }.Concat(Enumerable.Range(0, 12).Select(i => new[] { "81", "Nuevo " + i, "velez sarsfield", i == 0 ? "POR" : "DC" })).ToArray())), db);
            Assert.That(r.Problems, Is.Empty);
            Assert.That(r.Database.Teams[0].Players[0].Rating, Is.EqualTo(81));
            Assert.That(r.Database.Teams[0].Name, Is.EqualTo("Vélez Sarsfield"));
        }

        [Test]
        public void TheFreeAgentsSheet_ReplacesTheList_OnlyWhenPresent()
        {
            TeamSheetResult r = TeamSheet.Import(Book(Sheet(TeamSheet.FreeSheet, new[] { "Nombre", "Posicion", "Media" }, new[] { "Nuevo libre", "MC", "66" })), Base());
            Assert.That(r.Database.FreeAgents.Select(p => p.Name), Is.EqualTo(new[] { "Nuevo libre" }));
            TeamSheetResult none = TeamSheet.Import(Book(Sheet(TeamSheet.TeamsSheet, new[] { "Equipo" })), Base());
            Assert.That(none.Database.FreeAgents.Length, Is.EqualTo(1));
        }

        [Test]
        public void ASharedStringsWorkbook_FromExcel_IsRead()
        {
            // Libro mínimo con cadenas compartidas, texto con formato y una celda numérica, como lo guarda Excel.
            var ms = new MemoryStream();
            using (var zip = new System.IO.Compression.ZipArchive(ms, System.IO.Compression.ZipArchiveMode.Create, true))
            {
                void Add(string path, string text)
                {
                    using (var w = new StreamWriter(zip.CreateEntry(path).Open())) { w.Write(text); }
                }

                const string ns = "xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"";
                Add("xl/workbook.xml", "<workbook " + ns + " xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets><sheet name=\"Libres\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>");
                Add("xl/_rels/workbook.xml.rels", "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Target=\"worksheets/sheet1.xml\"/></Relationships>");
                Add("xl/sharedStrings.xml", "<sst " + ns + "><si><t>Nombre</t></si><si><t>Posicion</t></si><si><t>Media</t></si><si><t>Pepe</t></si><si><r><t>M</t></r><r><t>C</t></r></si></sst>");
                Add("xl/worksheets/sheet1.xml", "<worksheet " + ns + "><sheetData><row r=\"1\"><c r=\"A1\" t=\"s\"><v>0</v></c><c r=\"B1\" t=\"s\"><v>1</v></c><c r=\"C1\" t=\"s\"><v>2</v></c></row>"
                    + "<row r=\"2\"><c r=\"A2\" t=\"s\"><v>3</v></c><c r=\"B2\" t=\"s\"><v>4</v></c><c r=\"C2\"><v>72</v></c></row></sheetData></worksheet>");
            }

            ms.Position = 0;
            TeamSheetResult r = TeamSheet.Import(ms, Base());
            Assert.That(r.Database.FreeAgents.Single().Name, Is.EqualTo("Pepe"));
            Assert.That(r.Database.FreeAgents.Single().Position, Is.EqualTo("MC"));
            Assert.That(r.Database.FreeAgents.Single().Rating, Is.EqualTo(72));
        }

        [Test]
        public void ANonWorkbookFile_ThrowsInvalidData()
        {
            Assert.Throws<InvalidDataException>(() => TeamSheet.Import(new MemoryStream(new byte[] { 1, 2, 3, 4 }), Base()));
        }

        [Test]
        public void TheRealTeamsFile_SurvivesAnExportImportRoundTrip()
        {
            string dir = AppContext.BaseDirectory, path = null;
            while (dir != null && path == null)
            {
                string candidate = Path.Combine(dir, "Data", "teams", "argentina.json");
                path = File.Exists(candidate) ? candidate : null;
                dir = Path.GetDirectoryName(dir);
            }

            Assert.That(path, Is.Not.Null, "Data/teams/argentina.json debe existir");
            TeamDatabase db = System.Text.Json.JsonSerializer.Deserialize<TeamDatabase>(File.ReadAllText(path), new System.Text.Json.JsonSerializerOptions { IncludeFields = true });
            var ms = new MemoryStream();
            TeamSheet.Export(ms, db);
            ms.Position = 0;
            TeamSheetResult r = TeamSheet.Import(ms, db);
            Assert.That(r.Problems, Is.Empty);
            Assert.That(r.Database.Teams.Length, Is.EqualTo(db.Teams.Length));
            Assert.That(r.Database.Teams.Sum(t => t.Players.Length), Is.EqualTo(db.Teams.Sum(t => t.Players.Length)));
            Assert.That(r.Database.FreeAgents.Length, Is.EqualTo(db.FreeAgents.Length));
        }
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Football.Core.Domain;
using Football.Core.MatchCore;

namespace Football.Core.Data
{
    /// <summary>Resultado de importar un Excel de planteles: la base fusionada y qué pasó con cada fila.</summary>
    public sealed class TeamSheetResult
    {
        /// <summary>Base de equipos resultante (los originales más los cambios válidos).</summary>
        public TeamDatabase Database;
        /// <summary>Equipos existentes cuyo plantel o datos cambiaron.</summary>
        public int TeamsUpdated;
        /// <summary>Equipos nuevos agregados.</summary>
        public int TeamsAdded;
        /// <summary>Jugadores aceptados.</summary>
        public int PlayersRead;
        /// <summary>Avisos y errores en español (cada fila rechazada dice cuál y por qué); lo rechazado no cambia nada.</summary>
        public readonly List<string> Problems = new List<string>();
    }

    /// <summary>
    /// Excel de planteles: exporta la base actual a un libro de tres hojas (<c>Equipos</c>, <c>Jugadores</c>, <c>Libres</c>) y vuelve a leer un libro
    /// editado por el usuario, que actualiza equipos existentes (por nombre) y agrega equipos nuevos. Todo lo inválido se rechaza fila por fila, con
    /// el motivo, sin tocar el resto: un error de tipeo nunca rompe la base.
    /// </summary>
    public static class TeamSheet
    {
        /// <summary>Nombre de la hoja de equipos.</summary>
        public const string TeamsSheet = "Equipos";
        /// <summary>Nombre de la hoja de jugadores.</summary>
        public const string PlayersSheet = "Jugadores";
        /// <summary>Nombre de la hoja de jugadores libres.</summary>
        public const string FreeSheet = "Libres";

        private static readonly string[] TeamHeader = { "Equipo", "Sigla", "Estilo", "Formacion", "Camiseta local", "Secundario local", "Camiseta visita", "Secundario visita", "Liga", "Copa" };
        private static readonly string[] PlayerHeader = { "Equipo", "Nombre", "Dorsal", "Posicion", "Media", "Nacionalidad", "Edad", "Nombre corto" };
        private static readonly string[] FreeHeader = { "Nombre", "Dorsal", "Posicion", "Media", "Nacionalidad", "Edad", "Nombre corto" };
        private const string DefaultStyle = "Balanced", DefaultFormation = "4-4-2", DefaultShirt = "#C8C8C8", DefaultSecondary = "#202020";

        /// <summary>Escribe la base como libro de Excel.</summary>
        /// <param name="stream">Destino (se deja abierto).</param>
        /// <param name="db">Equipos y libres a exportar.</param>
        public static void Export(Stream stream, TeamDatabase db)
        {
            var teams = new XlsxSheet { Name = TeamsSheet };
            var players = new XlsxSheet { Name = PlayersSheet };
            var free = new XlsxSheet { Name = FreeSheet };
            teams.Rows.Add(TeamHeader);
            players.Rows.Add(PlayerHeader);
            free.Rows.Add(FreeHeader);
            foreach (TeamDefinition t in db.Teams)
            {
                teams.Rows.Add(new[] { t.Name, t.ShortName ?? string.Empty, t.Style, t.Formation, t.Home.Shirt, t.Home.Secondary, t.Away.Shirt, t.Away.Secondary, t.IsForeign ? t.League : string.Empty, t.IsForeign ? (t.Cup ?? string.Empty) : string.Empty });
                foreach (PlayerDefinition p in t.Players)
                {
                    players.Rows.Add(new[] { t.Name, p.Name, Num(p.Number), p.Position, Num(p.Rating), p.Nationality ?? string.Empty, Num(p.Age), p.ShortName ?? string.Empty });
                }
            }

            foreach (PlayerDefinition p in db.FreeAgents ?? Array.Empty<PlayerDefinition>())
            {
                free.Rows.Add(new[] { p.Name, Num(p.Number), p.Position, Num(p.Rating), p.Nationality ?? string.Empty, Num(p.Age), p.ShortName ?? string.Empty });
            }

            XlsxFile.Write(stream, new List<XlsxSheet> { teams, players, free });
        }

        /// <summary>Lee un libro editado y lo fusiona con la base actual.</summary>
        /// <param name="stream">Archivo <c>.xlsx</c>.</param>
        /// <param name="baseDb">Base sobre la que se aplican los cambios (no se modifica).</param>
        /// <exception cref="InvalidDataException">Si el archivo no es un libro válido o no tiene ninguna de las hojas esperadas.</exception>
        public static TeamSheetResult Import(Stream stream, TeamDatabase baseDb)
        {
            List<XlsxSheet> sheets = XlsxFile.Read(stream);
            XlsxSheet teamSheet = Find(sheets, TeamsSheet), playerSheet = Find(sheets, PlayersSheet), freeSheet = Find(sheets, FreeSheet);
            if (teamSheet == null && playerSheet == null && freeSheet == null)
            {
                throw new InvalidDataException("el libro no tiene las hojas " + TeamsSheet + ", " + PlayersSheet + " ni " + FreeSheet);
            }

            var result = new TeamSheetResult();
            var teams = baseDb.Teams.ToDictionary(t => Key(t.Name), t => t);
            var order = baseDb.Teams.Select(t => Key(t.Name)).ToList();
            var baseKeys = new HashSet<string>(order);
            var touched = new HashSet<string>();
            var added = new HashSet<string>();
            var updated = new Dictionary<string, TeamDefinition>();

            if (teamSheet != null)
            {
                ReadTeams(teamSheet, teams, order, updated, added, result);
            }

            if (playerSheet != null)
            {
                ReadPlayers(playerSheet, teams, updated, touched, result);
            }

            foreach (string key in touched.Concat(added).Distinct())
            {
                if (!updated.TryGetValue(key, out TeamDefinition team))
                {
                    continue;
                }

                string problem = TeamBuilder.Validate(team);
                if (problem != null)
                {
                    result.Problems.Add(problem + " (se ignora)");
                    updated.Remove(key);
                    added.Remove(key);
                }
            }

            var final = new List<TeamDefinition>();
            foreach (string key in order)
            {
                if (updated.TryGetValue(key, out TeamDefinition changed))
                {
                    final.Add(changed);
                    if (added.Contains(key))
                    {
                        result.TeamsAdded++;
                    }
                    else
                    {
                        result.TeamsUpdated++;
                    }
                }
                else if (baseKeys.Contains(key))
                {
                    final.Add(teams[key]);
                }
            }

            PlayerDefinition[] freeAgents = freeSheet == null ? baseDb.FreeAgents : ReadFree(freeSheet, result);
            result.Database = new TeamDatabase
            {
                Source = baseDb.Source, Updated = baseDb.Updated, Notes = baseDb.Notes, Rivalries = baseDb.Rivalries, FreeAgents = freeAgents, Teams = final.ToArray()
            };
            return result;
        }

        private static void ReadTeams(XlsxSheet sheet, Dictionary<string, TeamDefinition> teams, List<string> order, Dictionary<string, TeamDefinition> updated,
            HashSet<string> added, TeamSheetResult result)
        {
            Dictionary<string, int> col = Columns(sheet);
            if (!col.ContainsKey("equipo"))
            {
                result.Problems.Add(TeamsSheet + ": falta la columna «Equipo»");
                return;
            }

            for (int r = 1; r < sheet.Rows.Count; r++)
            {
                string[] row = sheet.Rows[r];
                string name = Cell(row, col, "equipo");
                if (name.Length == 0)
                {
                    continue;
                }

                string key = Key(name);
                bool isNew = !teams.TryGetValue(key, out TeamDefinition existing);
                TeamDefinition t = existing != null ? Copy(updated.TryGetValue(key, out TeamDefinition prior) ? prior : existing) : NewTeam(name);
                string where = TeamsSheet + " fila " + (r + 1) + ": ";
                string short1 = Cell(row, col, "sigla"), style = Cell(row, col, "estilo"), formation = Cell(row, col, "formacion");
                if (short1.Length > 0) { t.ShortName = short1.ToUpperInvariant(); }
                if (style.Length > 0)
                {
                    string canon = KnownStyles().FirstOrDefault(s => string.Equals(s, style, StringComparison.OrdinalIgnoreCase));
                    if (canon == null) { result.Problems.Add(where + "estilo «" + style + "» desconocido (se deja el actual)"); } else { t.Style = canon; }
                }

                if (formation.Length > 0)
                {
                    Formation f = Formations.All.FirstOrDefault(x => string.Equals(x.Name, formation, StringComparison.OrdinalIgnoreCase));
                    if (f == null) { result.Problems.Add(where + "formación «" + formation + "» desconocida (se deja la actual)"); } else { t.Formation = f.Name; }
                }

                SetColor(Cell(row, col, "camiseta local"), where, c => { t.Home.Shirt = c; if (isNew) { t.Home.Shorts = c; t.Home.Socks = c; } }, result);
                SetColor(Cell(row, col, "secundario local"), where, c => t.Home.Secondary = c, result);
                SetColor(Cell(row, col, "camiseta visita"), where, c => { t.Away.Shirt = c; if (isNew) { t.Away.Shorts = c; t.Away.Socks = c; } }, result);
                SetColor(Cell(row, col, "secundario visita"), where, c => t.Away.Secondary = c, result);

                ReadLeague(row, col, where, t, isNew, result);
                updated[key] = t;
                if (isNew)
                {
                    teams[key] = t;
                    if (t.IsForeign)
                    {
                        order.Add(key); // los de otras ligas van al final de todo: la lista argentina sigue siendo un prefijo
                    }
                    else
                    {
                        int at = order.FindLastIndex(k => !teams[k].VintageOnly && !teams[k].IsForeign) + 1; // antes de los exclusivos de Fútbol vintage
                        order.Insert(at, key);
                    }

                    added.Add(key);
                }
            }
        }

        /// <summary>Liga y copa de un equipo: un club argentino existente no cambia de liga; uno nuevo puede ser de otra liga y, en ese caso, jugar una copa continental.</summary>
        private static void ReadLeague(string[] row, Dictionary<string, int> col, string where, TeamDefinition t, bool isNew, TeamSheetResult result)
        {
            string league = Cell(row, col, "liga"), cup = Cell(row, col, "copa");
            if (league.Length > 0)
            {
                bool wantsForeign = !string.Equals(league, TeamDefinition.ArgentineLeague, StringComparison.OrdinalIgnoreCase);
                if (!isNew && wantsForeign != t.IsForeign)
                {
                    result.Problems.Add(where + t.Name + ": un club existente no puede cambiar entre la liga argentina y otra (se deja «" + (t.IsForeign ? t.League : TeamDefinition.ArgentineLeague) + "»)");
                }
                else
                {
                    t.League = wantsForeign ? league : string.Empty;
                }
            }

            if (cup.Length == 0)
            {
                return;
            }

            var probe = new TeamDefinition { Cup = cup };
            if (probe.CupIndex < 0)
            {
                result.Problems.Add(where + "copa «" + cup + "» desconocida (usá Libertadores o Sudamericana; se ignora)");
            }
            else if (!t.IsForeign)
            {
                result.Problems.Add(where + t.Name + ": la copa solo se asigna a clubes de otras ligas (los argentinos clasifican por la tabla; se ignora)");
            }
            else
            {
                t.Cup = probe.CupIndex == 0 ? "Libertadores" : "Sudamericana";
            }
        }

        private static void ReadPlayers(XlsxSheet sheet, Dictionary<string, TeamDefinition> teams, Dictionary<string, TeamDefinition> updated, HashSet<string> touched, TeamSheetResult result)
        {
            Dictionary<string, int> col = Columns(sheet);
            if (!col.ContainsKey("equipo") || !col.ContainsKey("nombre"))
            {
                result.Problems.Add(PlayersSheet + ": faltan las columnas «Equipo» y «Nombre»");
                return;
            }

            var byTeam = new Dictionary<string, List<PlayerDefinition>>();
            for (int r = 1; r < sheet.Rows.Count; r++)
            {
                string[] row = sheet.Rows[r];
                string team = Cell(row, col, "equipo");
                if (team.Length == 0 && Cell(row, col, "nombre").Length == 0)
                {
                    continue;
                }

                string key = Key(team);
                if (!teams.ContainsKey(key))
                {
                    result.Problems.Add(PlayersSheet + " fila " + (r + 1) + ": el equipo «" + team + "» no existe (agregalo primero en la hoja " + TeamsSheet + ")");
                    continue;
                }

                PlayerDefinition p = ReadPlayer(row, col, PlayersSheet + " fila " + (r + 1) + ": ", result);
                if (p == null)
                {
                    continue;
                }

                if (!byTeam.TryGetValue(key, out List<PlayerDefinition> list))
                {
                    byTeam[key] = list = new List<PlayerDefinition>();
                }

                list.Add(p);
            }

            foreach (KeyValuePair<string, List<PlayerDefinition>> kv in byTeam)
            {
                TeamDefinition t = Copy(updated.TryGetValue(kv.Key, out TeamDefinition prior) ? prior : teams[kv.Key]);
                KeepProfiles(teams[kv.Key].Players, kv.Value);
                t.Players = kv.Value.ToArray();
                updated[kv.Key] = t;
                touched.Add(kv.Key);
                result.PlayersRead += kv.Value.Count;
            }
        }

        /// <summary>
        /// Al reimportar un plantel, el jugador que ya estaba conserva su perfil fijo (atributos y potencial) si su media no cambió; si la cambiaron, solo el potencial
        /// (los atributos ya no coincidirían con la media nueva y se vuelven a generar).
        /// </summary>
        private static void KeepProfiles(PlayerDefinition[] before, List<PlayerDefinition> after)
        {
            if (before == null)
            {
                return;
            }

            var byName = new Dictionary<string, PlayerDefinition>(StringComparer.OrdinalIgnoreCase);
            foreach (PlayerDefinition b in before)
            {
                if (b != null && !string.IsNullOrWhiteSpace(b.Name))
                {
                    byName[b.Name.Trim()] = b;
                }
            }

            foreach (PlayerDefinition p in after)
            {
                if (p.Name == null || !byName.TryGetValue(p.Name.Trim(), out PlayerDefinition old))
                {
                    continue;
                }

                if (p.Potential <= 0)
                {
                    p.Potential = old.Potential;
                }

                if (string.IsNullOrEmpty(p.Attrs) && old.Rating == p.Rating)
                {
                    p.Attrs = old.Attrs;
                }
            }
        }

        private static PlayerDefinition[] ReadFree(XlsxSheet sheet, TeamSheetResult result)
        {
            Dictionary<string, int> col = Columns(sheet);
            var list = new List<PlayerDefinition>();
            if (!col.ContainsKey("nombre"))
            {
                result.Problems.Add(FreeSheet + ": falta la columna «Nombre»");
                return null;
            }

            for (int r = 1; r < sheet.Rows.Count; r++)
            {
                string[] row = sheet.Rows[r];
                if (Cell(row, col, "nombre").Length == 0)
                {
                    continue;
                }

                PlayerDefinition p = ReadPlayer(row, col, FreeSheet + " fila " + (r + 1) + ": ", result);
                if (p != null)
                {
                    list.Add(p);
                }
            }

            return list.ToArray();
        }

        private static PlayerDefinition ReadPlayer(string[] row, Dictionary<string, int> col, string where, TeamSheetResult result)
        {
            string name = Cell(row, col, "nombre"), pos = Cell(row, col, "posicion").ToUpperInvariant();
            if (name.Length == 0) { result.Problems.Add(where + "jugador sin nombre"); return null; }
            if (!TeamBuilder.IsKnownPosition(pos)) { result.Problems.Add(where + name + ": posición «" + pos + "» desconocida"); return null; }
            if (!Int(Cell(row, col, "media"), out int rating) || rating < AttributeScale.Min || rating > AttributeScale.Max)
            {
                result.Problems.Add(where + name + ": la media debe ser un número de " + AttributeScale.Min + " a " + AttributeScale.Max);
                return null;
            }

            Int(Cell(row, col, "dorsal"), out int number);
            Int(Cell(row, col, "edad"), out int age);
            return new PlayerDefinition
            {
                Name = name, ShortName = Cell(row, col, "nombre corto"), Number = Math.Max(0, number), Position = pos, Rating = rating,
                Nationality = Cell(row, col, "nacionalidad").ToUpperInvariant(), Age = Math.Max(0, age)
            };
        }

        private static void SetColor(string text, string where, Action<string> set, TeamSheetResult result)
        {
            if (text.Length == 0)
            {
                return;
            }

            string hex = text.StartsWith("#", StringComparison.Ordinal) ? text : "#" + text;
            if (hex.Length == 7 && hex.Skip(1).All(Uri.IsHexDigit))
            {
                set(hex.ToUpperInvariant());
            }
            else
            {
                result.Problems.Add(where + "color «" + text + "» inválido (usá #RRGGBB, por ejemplo #0A2A6B)");
            }
        }

        private static IEnumerable<string> KnownStyles() => new MatchConfig().Styles.Select(s => s.Name);

        private static TeamDefinition NewTeam(string name) => new TeamDefinition
        {
            Name = name.Trim(), ShortName = Key(name).Replace(" ", string.Empty).ToUpperInvariant().Substring(0, Math.Min(3, Key(name).Replace(" ", string.Empty).Length)),
            Style = DefaultStyle, Formation = DefaultFormation,
            Home = new KitDefinition { Shirt = DefaultShirt, Secondary = DefaultSecondary, Shorts = DefaultShirt, Socks = DefaultShirt },
            Away = new KitDefinition { Shirt = DefaultSecondary, Secondary = DefaultShirt, Shorts = DefaultSecondary, Socks = DefaultSecondary }
        };

        private static TeamDefinition Copy(TeamDefinition t) => new TeamDefinition
        {
            Name = t.Name, ShortName = t.ShortName, CommonName = t.CommonName, Style = t.Style, Formation = t.Formation, Home = CopyKit(t.Home), Away = CopyKit(t.Away), Players = t.Players,
            Club = t.Club, VintageOnly = t.VintageOnly, League = t.League, Cup = t.Cup
        };

        private static KitDefinition CopyKit(KitDefinition k) => new KitDefinition
        {
            Shirt = k.Shirt, Secondary = k.Secondary, Tertiary = k.Tertiary, Pattern = k.Pattern, Shorts = k.Shorts, Socks = k.Socks
        };

        private static XlsxSheet Find(List<XlsxSheet> sheets, string name) => sheets.FirstOrDefault(s => Key(s.Name) == Key(name));

        /// <summary>Columnas de la primera fila (por nombre, sin tildes ni mayúsculas) → posición.</summary>
        private static Dictionary<string, int> Columns(XlsxSheet sheet)
        {
            var map = new Dictionary<string, int>();
            if (sheet.Rows.Count > 0)
            {
                for (int c = 0; c < sheet.Rows[0].Length; c++)
                {
                    string k = Key(sheet.Rows[0][c]);
                    if (k.Length > 0 && !map.ContainsKey(k))
                    {
                        map[k] = c;
                    }
                }
            }

            return map;
        }

        private static string Cell(string[] row, Dictionary<string, int> col, string name) =>
            col.TryGetValue(name, out int c) && c < row.Length ? (row[c] ?? string.Empty).Trim() : string.Empty;

        private static bool Int(string s, out int value)
        {
            if (int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
            {
                return true;
            }

            // Excel guarda 75 como «75» pero un 75,0 o un 7.5E1 llega como decimal: se acepta si es entero.
            if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double d) && Math.Abs(d - Math.Round(d)) < 1e-9)
            {
                value = (int)Math.Round(d);
                return true;
            }

            value = 0;
            return false;
        }

        private static string Num(int n) => n.ToString(CultureInfo.InvariantCulture);

        /// <summary>Clave de comparación: minúsculas, sin tildes y sin espacios sobrantes.</summary>
        private static string Key(string s)
        {
            string d = (s ?? string.Empty).Trim().Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder();
            foreach (char ch in d)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
                {
                    sb.Append(char.ToLowerInvariant(ch));
                }
            }

            return sb.ToString().Normalize(NormalizationForm.FormC);
        }
    }
}

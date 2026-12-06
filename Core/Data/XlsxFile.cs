using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Xml.Linq;

namespace Football.Core.Data
{
    /// <summary>Hoja de un libro de Excel: nombre y filas de texto (las celdas vacías quedan como cadena vacía).</summary>
    public sealed class XlsxSheet
    {
        /// <summary>Nombre de la hoja.</summary>
        public string Name = string.Empty;
        /// <summary>Filas, de arriba abajo; cada una con sus celdas de izquierda a derecha.</summary>
        public readonly List<string[]> Rows = new List<string[]>();
    }

    /// <summary>
    /// Lector y escritor mínimo de libros <c>.xlsx</c> (un zip con XML), sin librerías externas: solo texto y números, sin estilos ni
    /// fórmulas. Lee lo que guarda Excel (cadenas compartidas, en línea y números) y escribe cadenas en línea.
    /// </summary>
    public static class XlsxFile
    {
        private static readonly XNamespace Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        private static readonly XNamespace Rel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        private static readonly XNamespace PkgRel = "http://schemas.openxmlformats.org/package/2006/relationships";

        /// <summary>Escribe un libro con las hojas dadas.</summary>
        /// <param name="stream">Destino (se deja abierto).</param>
        /// <param name="sheets">Hojas, en orden.</param>
        public static void Write(Stream stream, IList<XlsxSheet> sheets)
        {
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
            {
                var types = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/>");
                var book = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><workbook xmlns=\"" + Main + "\" xmlns:r=\"" + Rel + "\"><sheets>");
                var bookRels = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"" + PkgRel + "\">");
                for (int i = 0; i < sheets.Count; i++)
                {
                    int n = i + 1;
                    types.Append("<Override PartName=\"/xl/worksheets/sheet" + n + ".xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>");
                    book.Append("<sheet name=\"" + Escape(sheets[i].Name) + "\" sheetId=\"" + n + "\" r:id=\"rId" + n + "\"/>");
                    bookRels.Append("<Relationship Id=\"rId" + n + "\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet" + n + ".xml\"/>");
                    AddEntry(zip, "xl/worksheets/sheet" + n + ".xml", SheetXml(sheets[i]));
                }

                types.Append("</Types>");
                book.Append("</sheets></workbook>");
                bookRels.Append("</Relationships>");
                AddEntry(zip, "[Content_Types].xml", types.ToString());
                AddEntry(zip, "_rels/.rels", "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"" + PkgRel + "\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");
                AddEntry(zip, "xl/workbook.xml", book.ToString());
                AddEntry(zip, "xl/_rels/workbook.xml.rels", bookRels.ToString());
            }
        }

        /// <summary>Lee todas las hojas de un libro.</summary>
        /// <param name="stream">Archivo <c>.xlsx</c>.</param>
        /// <exception cref="InvalidDataException">Si no es un libro de Excel válido.</exception>
        public static List<XlsxSheet> Read(Stream stream)
        {
            try
            {
                using (var zip = new ZipArchive(stream, ZipArchiveMode.Read, true))
                {
                    List<string> shared = SharedStrings(zip);
                    XDocument book = Load(zip, "xl/workbook.xml") ?? throw new InvalidDataException("no es un libro de Excel (falta workbook.xml)");
                    XDocument rels = Load(zip, "xl/_rels/workbook.xml.rels");
                    var result = new List<XlsxSheet>();
                    foreach (XElement s in book.Descendants(Main + "sheet"))
                    {
                        string id = (string)s.Attribute(Rel + "id");
                        XElement rel = rels?.Descendants(PkgRel + "Relationship").FirstOrDefault(r => (string)r.Attribute("Id") == id);
                        string target = rel == null ? null : (string)rel.Attribute("Target");
                        if (target == null)
                        {
                            continue;
                        }

                        string path = target.StartsWith("/", StringComparison.Ordinal) ? target.Substring(1) : "xl/" + target;
                        XDocument doc = Load(zip, path);
                        if (doc != null)
                        {
                            result.Add(ReadSheet((string)s.Attribute("name") ?? string.Empty, doc, shared));
                        }
                    }

                    return result;
                }
            }
            catch (Exception e) when (e is InvalidDataException || e is System.Xml.XmlException || e is IOException)
            {
                throw new InvalidDataException("no es un archivo .xlsx válido: " + e.Message, e);
            }
        }

        private static XlsxSheet ReadSheet(string name, XDocument doc, List<string> shared)
        {
            var sheet = new XlsxSheet { Name = name };
            foreach (XElement row in doc.Descendants(Main + "row"))
            {
                var cells = new List<string>();
                foreach (XElement c in row.Elements(Main + "c"))
                {
                    int col = ColumnIndex((string)c.Attribute("r"), cells.Count);
                    while (cells.Count < col)
                    {
                        cells.Add(string.Empty);
                    }

                    cells.Add(CellText(c, shared));
                }

                sheet.Rows.Add(cells.ToArray());
            }

            return sheet;
        }

        private static string CellText(XElement c, List<string> shared)
        {
            string type = (string)c.Attribute("t");
            if (type == "inlineStr")
            {
                return string.Concat(c.Descendants(Main + "t").Select(t => t.Value));
            }

            string v = (string)c.Element(Main + "v") ?? string.Empty;
            if (type == "s" && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out int index) && index >= 0 && index < shared.Count)
            {
                return shared[index];
            }

            return v;
        }

        private static List<string> SharedStrings(ZipArchive zip)
        {
            XDocument doc = Load(zip, "xl/sharedStrings.xml");
            var list = new List<string>();
            if (doc != null)
            {
                foreach (XElement si in doc.Descendants(Main + "si"))
                {
                    list.Add(string.Concat(si.Descendants(Main + "t").Select(t => t.Value))); // incluye los fragmentos con formato (r/t)
                }
            }

            return list;
        }

        private static XDocument Load(ZipArchive zip, string path)
        {
            ZipArchiveEntry entry = zip.Entries.FirstOrDefault(e => string.Equals(e.FullName, path, StringComparison.OrdinalIgnoreCase));
            if (entry == null)
            {
                return null;
            }

            using (Stream s = entry.Open())
            {
                return XDocument.Load(s);
            }
        }

        /// <summary>Índice de columna (A = 0) de una referencia como <c>C12</c>; si falta, el siguiente a la última celda leída.</summary>
        private static int ColumnIndex(string reference, int fallback)
        {
            if (string.IsNullOrEmpty(reference))
            {
                return fallback;
            }

            int col = 0, i = 0;
            while (i < reference.Length && char.IsLetter(reference[i]))
            {
                col = col * 26 + (char.ToUpperInvariant(reference[i]) - 'A' + 1);
                i++;
            }

            return i == 0 ? fallback : col - 1;
        }

        private static string ColumnName(int index)
        {
            string name = string.Empty;
            for (int n = index + 1; n > 0; n = (n - 1) / 26)
            {
                name = (char)('A' + (n - 1) % 26) + name;
            }

            return name;
        }

        private static string SheetXml(XlsxSheet sheet)
        {
            var sb = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><worksheet xmlns=\"" + Main + "\"><sheetData>");
            for (int r = 0; r < sheet.Rows.Count; r++)
            {
                sb.Append("<row r=\"" + (r + 1) + "\">");
                string[] row = sheet.Rows[r];
                for (int c = 0; c < row.Length; c++)
                {
                    if (!string.IsNullOrEmpty(row[c]))
                    {
                        string cell = ColumnName(c) + (r + 1);
                        if (IsPlainInteger(row[c]))
                        {
                            sb.Append("<c r=\"" + cell + "\"><v>" + row[c] + "</v></c>"); // los números van como números, para que Excel no los marque como texto
                        }
                        else
                        {
                            sb.Append("<c r=\"" + cell + "\" t=\"inlineStr\"><is><t xml:space=\"preserve\">" + Escape(row[c]) + "</t></is></c>");
                        }
                    }
                }

                sb.Append("</row>");
            }

            return sb.Append("</sheetData></worksheet>").ToString();
        }

        private static bool IsPlainInteger(string s) => s.Length > 0 && s.Length <= 9 && (s == "0" || (s[0] != '0' && s.All(char.IsDigit)));

        private static string Escape(string s) => System.Security.SecurityElement.Escape(s) ?? string.Empty;

        private static void AddEntry(ZipArchive zip, string path, string text)
        {
            ZipArchiveEntry entry = zip.CreateEntry(path);
            using (var w = new StreamWriter(entry.Open(), new UTF8Encoding(false)))
            {
                w.Write(text);
            }
        }
    }
}

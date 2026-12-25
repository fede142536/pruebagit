using System.Collections.Generic;
using System.IO;

namespace Football.Core.Data
{
    /// <summary>Hoja de una planilla (mismo contrato que en el núcleo).</summary>
    public sealed class XlsxSheet
    {
        public string Name = string.Empty;
        public readonly List<string[]> Rows = new List<string[]>();
    }

    /// <summary>En la web no hay carpeta donde dejar o buscar planillas de Excel: se avisa con un error y la página pesa un mega menos.</summary>
    public static class XlsxFile
    {
        private static IOException Missing() => new IOException(Football.Game.Locale.Get("web.no_excel"));
        public static void Write(Stream stream, IList<XlsxSheet> sheets) => throw Missing();
        public static List<XlsxSheet> Read(Stream stream) => throw Missing();
    }
}

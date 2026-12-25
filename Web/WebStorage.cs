using System;
using System.Collections.Generic;
using System.IO;

namespace Football.Web
{
    /// <summary>Partidas y ajustes: el juego escribe archivos como siempre y esta clase copia los que cambian al almacén del navegador.</summary>
    internal static class WebStorage
    {
        internal const string Folder = "/save";
        private static readonly Dictionary<string, (long Size, DateTime When)> s_seen = new Dictionary<string, (long, DateTime)>();

        /// <summary>Recupera un archivo guardado en una visita anterior.</summary>
        internal static void Restore(string name, string base64)
        {
            Directory.CreateDirectory(Folder);
            string path = Path.Combine(Folder, Path.GetFileName(name));
            File.WriteAllBytes(path, Convert.FromBase64String(base64));
            s_seen[Path.GetFileName(name)] = Stamp(path);
        }

        private static (long, DateTime) Stamp(string path) { var f = new FileInfo(path); return (f.Length, f.LastWriteTimeUtc); }

        /// <summary>Manda al navegador lo que cambió desde la última vez.</summary>
        internal static void Sync()
        {
            Directory.CreateDirectory(Folder);
            var gone = new List<string>(s_seen.Keys);
            foreach (string path in Directory.GetFiles(Folder))
            {
                string name = Path.GetFileName(path);
                gone.Remove(name);
                var now = Stamp(path);
                if (s_seen.TryGetValue(name, out var before) && before == now) continue;
                s_seen[name] = now;
                Js.StorePut(name, Convert.ToBase64String(File.ReadAllBytes(path)));
            }

            foreach (string name in gone) { s_seen.Remove(name); Js.StoreDelete(name); }
        }
    }
}

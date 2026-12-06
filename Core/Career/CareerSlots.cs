using System;
using System.IO;

namespace Football.Core.Career
{
    /// <summary>Resumen de una ranura de partida del Modo Carrera, leído del archivo sin tocar la partida.</summary>
    public sealed class CareerSlotSummary
    {
        /// <summary>Número de ranura (1 a <see cref="CareerSlots.Count"/>).</summary>
        public int Slot;
        /// <summary>Hay un archivo en la ranura.</summary>
        public bool Exists;
        /// <summary>El archivo existe pero no se pudo leer (dañado o de otra versión).</summary>
        public bool Unreadable;
        /// <summary>Nombre del club que dirige el usuario.</summary>
        public string ClubName = string.Empty;
        /// <summary>Nombre completo del DT.</summary>
        public string ManagerName = string.Empty;
        /// <summary>Fecha de la partida.</summary>
        public DateTime Today;
        /// <summary>Temporada en curso.</summary>
        public int Season;
    }

    /// <summary>
    /// Ranuras de guardado del Modo Carrera: hasta <see cref="Count"/> carreras independientes, cada una en su archivo. Solo
    /// resuelve rutas y resúmenes; el contenido lo escribe <see cref="CareerFile"/>.
    /// </summary>
    public static class CareerSlots
    {
        /// <summary>Cantidad máxima de carreras guardadas.</summary>
        public const int Count = 5;

        /// <summary>Nombre del archivo anterior a las ranuras (una sola carrera).</summary>
        public const string LegacyFileName = "carrera.potrero";

        /// <summary>Nombre de archivo de una ranura.</summary>
        /// <param name="slot">Ranura (1 a <see cref="Count"/>).</param>
        public static string FileName(int slot)
        {
            if (slot < 1 || slot > Count)
            {
                throw new ArgumentOutOfRangeException(nameof(slot));
            }

            return "carrera_" + slot + ".potrero";
        }

        /// <summary>Ruta de una ranura dentro de una carpeta.</summary>
        /// <param name="directory">Carpeta de datos.</param>
        /// <param name="slot">Ranura (1 a <see cref="Count"/>).</param>
        public static string PathOf(string directory, int slot) => Path.Combine(directory, FileName(slot));

        /// <summary>Pasa la carrera única de versiones anteriores a la ranura 1 si esta está libre. Devuelve si movió algo.</summary>
        /// <param name="directory">Carpeta de datos.</param>
        public static bool MigrateLegacy(string directory)
        {
            string legacy = Path.Combine(directory, LegacyFileName);
            string first = PathOf(directory, 1);
            if (!File.Exists(legacy) || File.Exists(first))
            {
                return false;
            }

            File.Move(legacy, first);
            return true;
        }

        /// <summary>Lee el resumen de una ranura (vacía, dañada o con datos).</summary>
        /// <param name="directory">Carpeta de datos.</param>
        /// <param name="slot">Ranura (1 a <see cref="Count"/>).</param>
        public static CareerSlotSummary Summarize(string directory, int slot)
        {
            var summary = new CareerSlotSummary { Slot = slot };
            string path = PathOf(directory, slot);
            if (!File.Exists(path))
            {
                return summary;
            }

            summary.Exists = true;
            try
            {
                CareerData data = CareerFile.Load(path);
                if (data == null)
                {
                    summary.Exists = false;
                    return summary;
                }

                summary.ClubName = data.Club(data.UserClubId)?.Name ?? string.Empty;
                summary.ManagerName = data.Manager.FullName;
                summary.Today = data.Today;
                summary.Season = data.Season;
            }
            catch (Exception e) when (e is IOException || e is InvalidDataException || e is EndOfStreamException || e is UnauthorizedAccessException)
            {
                summary.Unreadable = true;
            }

            return summary;
        }

        /// <summary>Primera ranura libre (0 si las cinco están ocupadas).</summary>
        /// <param name="directory">Carpeta de datos.</param>
        public static int FirstFree(string directory)
        {
            for (int s = 1; s <= Count; s++)
            {
                if (!File.Exists(PathOf(directory, s)))
                {
                    return s;
                }
            }

            return 0;
        }

        /// <summary>Borra la partida de una ranura (con sus respaldos).</summary>
        /// <param name="directory">Carpeta de datos.</param>
        /// <param name="slot">Ranura (1 a <see cref="Count"/>).</param>
        public static void Delete(string directory, int slot)
        {
            string path = PathOf(directory, slot);
            foreach (string f in Directory.GetFiles(directory, Path.GetFileName(path) + "*"))
            {
                File.Delete(f);
            }
        }
    }
}

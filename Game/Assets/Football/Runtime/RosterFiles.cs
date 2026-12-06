using System;
using System.Collections.Generic;
using System.IO;
using Football.Core.Data;
using UnityEngine;

namespace Football.Game
{
    /// <summary>
    /// Archivos de planteles en Excel: dónde viven, exportar el modelo, importar el que editó el usuario y restaurar los originales. El libro importado se guarda
    /// completo como «planteles activos» y <see cref="TeamCatalog"/> lo aplica sobre los equipos de fábrica al arrancar. Sin lógica de datos: la hace <see cref="TeamSheet"/>.
    /// </summary>
    public static class RosterFiles
    {
        private const string SheetName = "planteles.xlsx", PreviousName = "planteles_anterior.xlsx", ActiveName = "planteles_activo.xlsx", FolderName = "POTRERO";

        /// <summary>Carpeta del usuario donde se deja y se lee el Excel: Documentos\POTRERO en la computadora; en el teléfono, la carpeta de datos del juego.</summary>
        public static string Folder
        {
            get
            {
#if UNITY_STANDALONE || UNITY_EDITOR
                string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                if (!string.IsNullOrEmpty(docs))
                {
                    return Path.Combine(docs, FolderName);
                }
#endif
                return Application.persistentDataPath;
            }
        }

        /// <summary>Ruta del Excel que se exporta y se importa.</summary>
        public static string SheetPath => Path.Combine(Folder, SheetName);

        private static string ActivePath => Path.Combine(Application.persistentDataPath, ActiveName);

        /// <summary>Hay planteles importados aplicándose.</summary>
        public static bool HasActive => File.Exists(ActivePath);

        /// <summary>Escribe el Excel con los planteles actuales (el anterior pasa a <c>planteles_anterior.xlsx</c>).</summary>
        /// <returns>Ruta del archivo escrito.</returns>
        public static string Export()
        {
            Directory.CreateDirectory(Folder);
            string path = SheetPath;
            if (File.Exists(path))
            {
                string previous = Path.Combine(Folder, PreviousName);
                File.Copy(path, previous, true);
            }

            var db = new TeamDatabase { Teams = TeamCatalog.AllTeams, FreeAgents = TeamCatalog.Database.FreeAgents };
            using (FileStream stream = File.Create(path))
            {
                TeamSheet.Export(stream, db);
            }

            return path;
        }

        /// <summary>
        /// Lee el Excel del usuario, lo fusiona con los planteles actuales y, si algo entró, lo deja como planteles activos (se aplican al reiniciar).
        /// </summary>
        /// <returns>Resultado de la importación, o null si el archivo no existe.</returns>
        /// <exception cref="InvalidDataException">Si el archivo no es un Excel válido.</exception>
        public static TeamSheetResult Import()
        {
            if (!File.Exists(SheetPath))
            {
                return null;
            }

            var current = new TeamDatabase { Teams = TeamCatalog.AllTeams, FreeAgents = TeamCatalog.Database.FreeAgents };
            TeamSheetResult result;
            using (var stream = new FileStream(SheetPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) // Excel lo deja abierto para lectura
            {
                result = TeamSheet.Import(stream, current);
            }

            if (result.TeamsUpdated + result.TeamsAdded > 0 || result.PlayersRead > 0)
            {
                using (FileStream stream = File.Create(ActivePath))
                {
                    TeamSheet.Export(stream, result.Database); // todo junto: el próximo arranque parte de los equipos de fábrica y aplica este libro
                }
            }

            return result;
        }

        /// <summary>Quita los planteles importados (los originales vuelven al reiniciar). Devuelve false si no había nada.</summary>
        public static bool Restore()
        {
            if (!HasActive)
            {
                return false;
            }

            File.Delete(ActivePath);
            return true;
        }

        /// <summary>Aplica los planteles importados sobre los equipos de fábrica recién leídos; si fallan, se ignoran y se avisa.</summary>
        /// <param name="teams">Equipos válidos del archivo de fábrica.</param>
        /// <param name="db">Archivo de fábrica (libres y rivalidades).</param>
        /// <returns>La lista de equipos a usar.</returns>
        public static List<TeamDefinition> ApplyActive(List<TeamDefinition> teams, TeamDatabase db)
        {
            if (!HasActive)
            {
                return teams;
            }

            try
            {
                var factory = new TeamDatabase { Teams = teams.ToArray(), FreeAgents = db.FreeAgents ?? Array.Empty<PlayerDefinition>(), Rivalries = db.Rivalries };
                TeamSheetResult result;
                using (var stream = new FileStream(ActivePath, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    result = TeamSheet.Import(stream, factory);
                }

                foreach (string problem in result.Problems)
                {
                    Debug.LogWarning("Football: planteles importados: " + problem);
                }

                db.FreeAgents = result.Database.FreeAgents;
                return new List<TeamDefinition>(result.Database.Teams);
            }
            catch (Exception e) when (e is IOException || e is InvalidDataException)
            {
                Debug.LogWarning("Football: no se pudieron aplicar los planteles importados (" + e.Message + ")");
                return teams;
            }
        }
    }
}

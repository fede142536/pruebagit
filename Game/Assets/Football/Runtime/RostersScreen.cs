using System;
using System.Globalization;
using System.IO;
using System.Text;
using Football.Core.Data;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Ajustes → Planteles en Excel: exporta un modelo con los equipos actuales, importa el libro que editó el usuario (actualiza planteles y agrega equipos nuevos)
    /// y restaura los originales. Muestra la carpeta, un resumen y las filas rechazadas con su motivo. Solo traslada pedidos a <see cref="RosterFiles"/>.
    /// </summary>
    public sealed class RostersScreen : MenuScreenBase
    {
        private const int MaxProblemLines = 9;

        private readonly UiButton _export, _import, _restore, _back;
        private readonly Text _folder, _report;

        /// <summary>Se pidió volver a Ajustes.</summary>
        public bool BackRequested { get; private set; }

        /// <summary>Crea la pantalla.</summary>
        public RostersScreen(Transform parent, PointerInput pointers) : base(parent, pointers, "PlantelesUI")
        {
            Title(Locale.Get("rosters.title"), Locale.Get("rosters.subtitle"));
            Image help = UiTheme.Frame(Root, "Ayuda", new Vector2(960f, 735f), new Vector2(1700f, 190f));
            UiKit.Label(help.transform, "Texto", new Vector2(850f, 95f), new Vector2(1640f, 170f), Locale.Get("rosters.help"), 26, UiTheme.Body, TextAnchor.MiddleLeft).horizontalOverflow = HorizontalWrapMode.Wrap;
            _folder = UiKit.Label(Root, "Carpeta", new Vector2(960f, 610f), new Vector2(1700f, 40f), string.Empty, 24, UiTheme.TextDim);
            _export = UiKit.Button(Root, "Exportar", new Vector2(400f, 520f), new Vector2(520f, 90f), Locale.Get("rosters.export"), 32, UiTheme.AccentDark);
            _import = UiKit.Button(Root, "Importar", new Vector2(960f, 520f), new Vector2(520f, 90f), Locale.Get("rosters.import"), 32, UiTheme.AccentDark);
            _restore = UiKit.Button(Root, "Restaurar", new Vector2(1520f, 520f), new Vector2(520f, 90f), Locale.Get("rosters.restore"), 28, UiTheme.Button);
            Image box = UiTheme.Frame(Root, "Informe", new Vector2(960f, 280f), new Vector2(1700f, 380f));
            _report = UiKit.Label(box.transform, "Texto", new Vector2(850f, 190f), new Vector2(1640f, 360f), string.Empty, 24, UiTheme.Text, TextAnchor.UpperLeft);
            _report.horizontalOverflow = HorizontalWrapMode.Wrap;
            _back = UiKit.Button(Root, "Atras", new Vector2(960f, 55f), new Vector2(300f, 70f), Locale.Get("common.back"), 32, UiTheme.Button);
        }

        /// <inheritdoc />
        public override void Show()
        {
            BackRequested = false;
            _folder.text = string.Format(CultureInfo.InvariantCulture, Locale.Get("rosters.folder"), RosterFiles.Folder);
            _report.text = Locale.Get(RosterFiles.HasActive ? "rosters.active" : "rosters.note_new");
            base.Show();
        }

        /// <summary>Procesa los toques del fotograma.</summary>
        public void Update()
        {
            int n = Taps(out Vector2[] taps);
            BackRequested = BackKey;
            for (int t = 0; t < n; t++)
            {
                Vector2 p = taps[t];
                if (_back.Contains(p)) { BackRequested = true; }
                else if (_export.Contains(p)) { Run(DoExport); }
                else if (_import.Contains(p)) { Run(DoImport); }
                else if (_restore.Contains(p)) { Run(DoRestore); }
            }
        }

        // Cualquier falla de archivo se muestra en pantalla: un Excel abierto o sin permisos no debe tirar el juego.
        private void Run(Func<string> action)
        {
            try
            {
                _report.text = action();
            }
            catch (Exception e) when (e is IOException || e is InvalidDataException || e is UnauthorizedAccessException)
            {
                _report.text = string.Format(CultureInfo.InvariantCulture, Locale.Get("rosters.error"), e.Message);
            }
        }

        private static string DoExport() => string.Format(CultureInfo.InvariantCulture, Locale.Get("rosters.exported"), RosterFiles.Export());

        private static string DoRestore() => Locale.Get(RosterFiles.Restore() ? "rosters.restored" : "rosters.nothing");

        private static string DoImport()
        {
            TeamSheetResult r = RosterFiles.Import();
            if (r == null)
            {
                return string.Format(CultureInfo.InvariantCulture, Locale.Get("rosters.no_file"), RosterFiles.SheetPath);
            }

            var sb = new StringBuilder(string.Format(CultureInfo.InvariantCulture, Locale.Get("rosters.imported"), r.TeamsUpdated, r.TeamsAdded, r.PlayersRead));
            if (r.Problems.Count > 0)
            {
                sb.Append('\n').Append(string.Format(CultureInfo.InvariantCulture, Locale.Get("rosters.problems"), r.Problems.Count));
                for (int i = 0; i < r.Problems.Count && i < MaxProblemLines; i++)
                {
                    sb.Append("\n· ").Append(r.Problems[i]);
                }

                if (r.Problems.Count > MaxProblemLines)
                {
                    sb.Append('\n').Append(string.Format(CultureInfo.InvariantCulture, Locale.Get("rosters.more"), r.Problems.Count - MaxProblemLines));
                }
            }

            return sb.ToString();
        }
    }
}

namespace Football.Game
{
    /// <summary>Texto de ayuda de los controles (se muestra en Ajustes → Controles, nunca encima del partido).</summary>
    public static class ControlsHelp
    {
        private const char ColumnBreak = '|'; // separa las columnas en el archivo de textos

        /// <summary>Guía de controles táctiles y de teclado, con las teclas asignadas ahora, en dos columnas.</summary>
        /// <returns>Los textos de la izquierda y de la derecha.</returns>
        public static string[] Columns()
        {
            string[] columns = Locale.Get("controls.help").Split(ColumnBreak);
            string K(GameAction a) => KeyBindings.KeyName(KeyBindings.Get(a));
            string Fill(int column) => column >= columns.Length ? string.Empty : string.Format(columns[column], K(GameAction.Up), K(GameAction.Left), K(GameAction.Down), K(GameAction.Right),
                K(GameAction.Sprint), K(GameAction.Pass), K(GameAction.Shoot), K(GameAction.Clear), K(GameAction.Press), K(GameAction.Slide), K(GameAction.SecondPress), K(GameAction.Switch),
                K(GameAction.Keeper), K(GameAction.Pause), K(GameAction.Rush));
            return new[] { Fill(0), Fill(1) };
        }
    }
}

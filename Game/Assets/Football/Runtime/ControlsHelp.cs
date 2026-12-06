namespace Football.Game
{
    /// <summary>Texto de ayuda de los controles (se muestra en Ajustes → Controles, nunca encima del partido).</summary>
    public static class ControlsHelp
    {
        /// <summary>Guía de controles táctiles y de teclado, con las teclas asignadas ahora.</summary>
        public static string Text()
        {
            string K(GameAction a) => KeyBindings.KeyName(KeyBindings.Get(a));
            return string.Format(Locale.Get("controls.help"), K(GameAction.Up), K(GameAction.Left), K(GameAction.Down), K(GameAction.Right), K(GameAction.Sprint),
                K(GameAction.Pass), K(GameAction.Shoot), K(GameAction.Clear), K(GameAction.Press), K(GameAction.Slide), K(GameAction.SecondPress), K(GameAction.Switch),
                K(GameAction.Keeper), K(GameAction.Pause));
        }
    }
}

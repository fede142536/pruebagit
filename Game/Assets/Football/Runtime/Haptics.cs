using UnityEngine;

namespace Football.Game
{
    /// <summary>Vibración corta del teléfono y del mando (goles, palos). En el ordenador sin mando no hace nada.</summary>
    public static class Haptics
    {
        private const float RumbleLow = 0.5f, RumbleHigh = 0.8f, RumbleSeconds = 0.2f;

        /// <summary>Vibra una vez si la opción está activada.</summary>
        /// <param name="enabled">Ajuste del jugador.</param>
        public static void Pulse(bool enabled)
        {
            if (enabled)
            {
                PointerInput.Rumble(RumbleLow, RumbleHigh, RumbleSeconds); // el mando también vibra
            }

#if UNITY_ANDROID || UNITY_IOS
            if (enabled)
            {
                Handheld.Vibrate();
            }
#endif
        }
    }
}

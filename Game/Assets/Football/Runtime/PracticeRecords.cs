using Football.Core.MatchCore;
using UnityEngine;

namespace Football.Game
{
    /// <summary>Récords de los desafíos del entrenamiento, guardados en el dispositivo.</summary>
    public static class PracticeRecords
    {
        private const string Prefix = "football.practice.best.", TutorialKey = "football.practice.tutorial";
        private static PracticeChallenge[] _challenges;

        /// <summary>Desafío de un ejercicio, o null si no tiene.</summary>
        /// <param name="drill">Ejercicio.</param>
        public static PracticeChallenge ChallengeOf(PracticeDrill drill)
        {
            _challenges = _challenges ?? BalanceConfig.Create(true).Practice.Challenges;
            return System.Array.Find(_challenges, c => c.Drill == drill);
        }

        /// <summary>Mejor puntaje de un ejercicio, o −1 si nunca se terminó el desafío.</summary>
        /// <param name="drill">Ejercicio.</param>
        public static int Best(PracticeDrill drill) => PlayerPrefs.GetInt(Prefix + drill, -1);

        /// <summary>El tutorial ya se completó.</summary>
        public static bool TutorialDone => PlayerPrefs.GetInt(TutorialKey, 0) == 1;

        /// <summary>Guarda un desafío terminado si mejora el récord.</summary>
        /// <param name="drill">Ejercicio.</param>
        /// <param name="score">Aciertos.</param>
        /// <returns>Verdadero si es récord nuevo.</returns>
        public static bool Submit(PracticeDrill drill, int score)
        {
            if (score <= Best(drill))
            {
                return false;
            }

            PlayerPrefs.SetInt(Prefix + drill, score);
            PlayerPrefs.Save();
            return true;
        }

        /// <summary>Anota que el tutorial se completó.</summary>
        public static void CompleteTutorial()
        {
            PlayerPrefs.SetInt(TutorialKey, 1);
            PlayerPrefs.Save();
        }

        /// <summary>Nombre de la medalla («ORO»), o vacío sin medalla.</summary>
        /// <param name="medal">0 ninguna, 1 bronce, 2 plata, 3 oro.</param>
        public static string MedalName(int medal) => medal > 0 ? Locale.Get("practice.medal." + medal) : string.Empty;
    }
}

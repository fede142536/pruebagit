using Football.Core.MatchCore;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Textos del entrenamiento durante el juego: la lección del tutorial, los intentos del desafío y el cartel final. Solo lee el motor; los textos se rearman
    /// cuando cambia algo, no en cada fotograma.
    /// </summary>
    public sealed class PracticeHud
    {
        private const float EndSeconds = 3.5f;
        private const int LineSize = 32;

        private readonly Text _line;
        private int _shownKey = -1, _attempts, _goals;
        private float _endTimer;
        private bool _finished;

        /// <summary>El ejercicio terminó y ya se mostró el resultado: se puede salir.</summary>
        public bool ExitRequested { get; private set; }

        /// <summary>Resultado para la pantalla de Entrenamiento, o null si no terminó.</summary>
        public string Result { get; private set; }

        /// <summary>Aviso corto para mostrar en este fotograma (defensa y penales en contra: cómo terminó el intento), o null.</summary>
        public string Notice { get; private set; }

        /// <summary>Crea el texto (vacío).</summary>
        /// <param name="parent">Lienzo del marcador.</param>
        public PracticeHud(Transform parent)
        {
            _line = UiKit.Label(parent, "EntrenamientoGuia", new Vector2(960f, 965f), new Vector2(1000f, 90f), string.Empty, LineSize, UiTheme.Gold);
            _line.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.8f);
        }

        /// <summary>Empieza un ejercicio (o un partido: entonces no muestra nada).</summary>
        public void Reset()
        {
            _line.text = string.Empty;
            _shownKey = -1;
            _attempts = _goals = 0;
            _endTimer = 0f;
            _finished = false;
            ExitRequested = false;
            Result = null;
            Notice = null;
        }

        /// <summary>Actualiza los textos según el motor.</summary>
        /// <param name="engine">Motor en modo Entrenamiento.</param>
        /// <param name="deltaTime">Tiempo real del fotograma.</param>
        public void Update(MatchEngine engine, float deltaTime)
        {
            Notice = null;
            bool tutorial = engine.Drill == PracticeDrill.Tutorial;
            if (engine.PracticeDone)
            {
                if (!_finished)
                {
                    _finished = true;
                    Finish(engine, tutorial);
                }

                _endTimer += deltaTime;
                ExitRequested = _endTimer >= EndSeconds;
                return;
            }

            if (engine.Drill == PracticeDrill.Defend && engine.PracticeAttempts != _attempts)
            {
                Notice = Locale.Get(engine.PracticeGoals > _goals ? "practice.defend.ok" : "practice.defend.fail");
            }
            else if (engine.Drill == PracticeDrill.SavePenalties && engine.PracticeAttempts != _attempts)
            {
                Notice = Locale.Get(engine.PracticeGoals > _goals ? "practice.saves.ok" : "practice.saves.fail");
            }

            _attempts = engine.PracticeAttempts;
            _goals = engine.PracticeGoals;
            int key = tutorial ? (int)engine.Lesson * 100 + engine.LessonProgress : engine.Challenge != null ? _attempts * 100 + _goals : 0;
            if (key == _shownKey)
            {
                return;
            }

            _shownKey = key;
            if (tutorial)
            {
                _line.text = string.Format(Locale.Get("practice.lesson"), (int)engine.Lesson + 1, MatchEngine.LessonCount, Locale.Get("practice.lesson." + (int)engine.Lesson),
                    engine.LessonProgress, engine.Config.Practice.LessonRepeats);
            }
            else if (engine.Challenge != null)
            {
                PracticeChallenge c = engine.Challenge;
                _line.text = string.Format(Locale.Get("practice.challenge_line"), Mathf.Min(_attempts + 1, c.Attempts), c.Attempts, c.Bronze, c.Silver, c.Gold);
            }
        }

        private void Finish(MatchEngine engine, bool tutorial)
        {
            if (tutorial)
            {
                PracticeRecords.CompleteTutorial();
                Result = Locale.Get("practice.tutorial_done");
            }
            else
            {
                int score = engine.PracticeGoals;
                string medal = PracticeRecords.MedalName(engine.Challenge.MedalFor(score));
                Result = string.Format(Locale.Get("practice.result"), score, engine.Challenge.Attempts)
                         + (medal.Length > 0 ? "  ·  " + string.Format(Locale.Get("practice.result_medal"), medal) : string.Empty)
                         + (PracticeRecords.Submit(engine.Drill, score) ? "  ·  " + Locale.Get("practice.new_record") : string.Empty);
            }

            _line.text = Result;
        }
    }
}

using System;

namespace Football.Core.Common
{
    /// <summary>Parámetros del <see cref="PerformanceGovernor"/>: cuándo baja o sube la carga gráfica (tiempos en segundos, razones respecto del tiempo de fotograma objetivo).</summary>
    public sealed class GovernorConfig
    {
        /// <summary>Segundos al empezar (desde <see cref="PerformanceGovernor.Reset"/>) en los que no se mide: compilar shaders y cargar recursos da tirones que no cuentan.</summary>
        public float WarmupSeconds = 6f;

        /// <summary>Un fotograma más largo que esto es un tirón aislado (cambio de pantalla, pausa del sistema) y se ignora.</summary>
        public float HitchSeconds = 0.25f;

        /// <summary>Constante de tiempo del promedio móvil del tiempo de fotograma.</summary>
        public float SmoothingSeconds = 1.5f;

        /// <summary>El promedio supera el objetivo por esta razón: va lento.</summary>
        public float DegradeRatio = 1.18f;

        /// <summary>Segundos seguidos yendo lento antes de bajar un escalón de carga.</summary>
        public float DegradeSeconds = 3f;

        /// <summary>El promedio está por debajo de esta razón del objetivo: va sobrado para intentar subir.</summary>
        public float UpgradeRatio = 1.06f;

        /// <summary>Segundos seguidos al ritmo objetivo antes de intentar subir un escalón.</summary>
        public float UpgradeSeconds = 40f;

        /// <summary>Si, tras subir, vuelve a ir lento antes de estos segundos, la subida fracasó: ese escalón queda como piso y no se vuelve a intentar.</summary>
        public float RelapseSeconds = 15f;

        /// <summary>Escalón de carga más bajo posible (0 es la calidad completa).</summary>
        public int MaxStep = 4;
    }

    /// <summary>
    /// Decide, mirando los tiempos de fotograma, cuánta carga gráfica soporta el dispositivo. Devuelve un escalón (0 = calidad completa; cada escalón más
    /// baja el costo): baja uno cuando va lento de forma sostenida y sube uno, de a poco, cuando va al ritmo objetivo. Si una subida fracasa, no la repite.
    /// Si se le da un ritmo de reserva, prueba primero el alto (60) y, si no llega ni resignando algo de calidad, pasa al otro (30) y se queda ahí.
    /// No sabe nada de gráficos ni de Unity: el juego traduce el escalón a resolución, suavizado, sombras y cantidad de público.
    /// </summary>
    public sealed class PerformanceGovernor
    {
        private readonly GovernorConfig _config;
        private float _average;
        private bool _hasAverage;
        private float _clock;
        private float _slowTime;
        private float _goodTime;
        private float _lastUpgrade = float.NegativeInfinity;
        private int _floor;

        /// <summary>Crea el regulador.</summary>
        /// <param name="config">Parámetros (si es nulo, los de fábrica).</param>
        public PerformanceGovernor(GovernorConfig config = null)
        {
            _config = config ?? new GovernorConfig();
            TargetFps = 30f;
        }

        /// <summary>Escalón actual de carga (0 = calidad completa).</summary>
        public int Step { get; private set; }

        /// <summary>Piso aprendido: no se intenta bajar de este escalón porque una subida fracasó.</summary>
        public int Floor => _floor;

        /// <summary>Tiempo de fotograma medio suavizado (ms); 0 si todavía no hay medidas.</summary>
        public float AverageMs => _hasAverage ? _average * 1000f : 0f;

        /// <summary>Fotogramas por segundo que se quieren sostener.</summary>
        public float TargetFps { get; set; }

        /// <summary>Ritmo al que se pasa si no alcanza ni con el escalón <see cref="FallbackStep"/>; 0 = no cambiar de ritmo.</summary>
        public float FallbackFps { get; set; }

        /// <summary>Hasta qué escalón se resigna calidad para sostener el ritmo alto, antes de pasar a <see cref="FallbackFps"/>.</summary>
        public int FallbackStep { get; set; }

        /// <summary>El dispositivo no sostuvo el ritmo alto y se pasó a <see cref="FallbackFps"/>. Vale hasta el próximo <see cref="Reset"/>.</summary>
        public bool FellBack { get; private set; }

        /// <summary>Segundos medidos desde <see cref="Reset"/>.</summary>
        public float Clock => _clock;

        /// <summary>Empieza de nuevo (al comenzar un partido).</summary>
        /// <param name="startStep">Escalón inicial (por ejemplo, el aprendido en el partido anterior).</param>
        /// <param name="floor">Piso aprendido (escalón por debajo del cual no se intenta subir).</param>
        public void Reset(int startStep = 0, int floor = 0)
        {
            Step = Math.Max(0, Math.Min(_config.MaxStep, startStep));
            _floor = Math.Max(0, Math.Min(_config.MaxStep, floor));
            Restart();
            _clock = 0f;
            _lastUpgrade = float.NegativeInfinity;
            FellBack = false;
        }

        /// <summary>Registra un fotograma.</summary>
        /// <param name="deltaSeconds">Duración del fotograma (s), sin escala de tiempo.</param>
        /// <returns>Verdadero si el escalón o el ritmo cambiaron con este fotograma.</returns>
        public bool Frame(float deltaSeconds)
        {
            if (deltaSeconds <= 0f)
            {
                return false;
            }

            _clock += deltaSeconds;
            if (deltaSeconds > _config.HitchSeconds || _clock < _config.WarmupSeconds)
            {
                return false;
            }

            float alpha = Math.Min(1f, deltaSeconds / _config.SmoothingSeconds);
            if (!_hasAverage)
            {
                _average = deltaSeconds;
                _hasAverage = true;
            }
            else
            {
                _average += (deltaSeconds - _average) * alpha;
            }

            float budget = 1f / Math.Max(1f, TargetFps);
            if (_average > budget * _config.DegradeRatio)
            {
                _slowTime += deltaSeconds;
                _goodTime = 0f;
            }
            else
            {
                _slowTime = 0f;
                _goodTime = _average <= budget * _config.UpgradeRatio ? _goodTime + deltaSeconds : 0f;
            }

            if (_slowTime >= _config.DegradeSeconds && FallbackFps > 0f && FallbackFps < TargetFps && Step >= FallbackStep)
            {
                // Un ritmo parejo se ve mejor que uno alto que salta: se pasa al de reserva, y desde ahí la calidad vuelve a subir de a poco.
                TargetFps = FallbackFps;
                FellBack = true;
                _floor = 0;
                _lastUpgrade = float.NegativeInfinity;
                Restart();
                return true;
            }

            if (_slowTime >= _config.DegradeSeconds && Step < _config.MaxStep)
            {
                bool relapse = _clock - _lastUpgrade < _config.RelapseSeconds;
                Step++;
                if (relapse)
                {
                    _floor = Step;
                }

                Restart();
                return true;
            }

            if (_goodTime >= _config.UpgradeSeconds && Step > _floor)
            {
                Step--;
                _lastUpgrade = _clock;
                Restart();
                return true;
            }

            return false;
        }

        // Después de un cambio hay que volver a medir desde cero: el promedio viejo todavía refleja la carga anterior.
        private void Restart()
        {
            _average = 0f;
            _hasAverage = false;
            _slowTime = 0f;
            _goodTime = 0f;
        }
    }
}

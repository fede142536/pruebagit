using System.Globalization;

namespace Football.Core.Career
{
    /// <summary>Pasos de la guía del primer día, en el orden en que conviene hacerlos.</summary>
    public enum GuideStep
    {
        /// <summary>Armar el once titular.</summary>
        Lineup,
        /// <summary>Elegir el plan de entrenamiento de la semana.</summary>
        Training,
        /// <summary>Leer lo que pide la directiva.</summary>
        Objectives,
        /// <summary>Buscar un refuerzo.</summary>
        Market,
        /// <summary>Ver el calendario y avanzar hasta el primer partido.</summary>
        Calendar
    }

    // Guía del primer día: cinco pasos que se tildan al visitarlos. Solo existe en las carreras nuevas; el avance se guarda con la partida.
    public sealed partial class CareerSession
    {
        /// <summary>Cantidad de pasos de la guía.</summary>
        public const int GuideSteps = 5;

        private const string GuideKey = "guide";
        private const int GuideShown = 1 << GuideSteps, GuideHidden = 1 << (GuideSteps + 1), GuideAll = (1 << GuideSteps) - 1;

        private int GuideState
        {
            get => Data.Ops.Blobs.TryGetValue(GuideKey, out string raw) && int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int state) ? state : GuideHidden;
            set => Data.Ops.Blobs[GuideKey] = value.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>La guía sigue en pantalla: es una carrera nueva, faltan pasos y no se la escondió.</summary>
        public bool GuideActive => (GuideState & GuideHidden) == 0 && (GuideState & GuideAll) != GuideAll;

        /// <summary>Empieza la guía (al crear una carrera; el Torneo no la tiene).</summary>
        private void StartGuide() => GuideState = Data.TournamentOnly ? GuideHidden : 0;

        /// <summary>Verdadero una sola vez por carrera: hay que presentar la guía.</summary>
        public bool TakeGuideIntro()
        {
            if (!GuideActive || (GuideState & GuideShown) != 0)
            {
                return false;
            }

            GuideState |= GuideShown;
            return true;
        }

        /// <summary>El paso ya se hizo.</summary>
        /// <param name="step">Paso.</param>
        public bool GuideDone(GuideStep step) => (GuideState & (1 << (int)step)) != 0;

        /// <summary>Tilda un paso (al terminar el último, la guía desaparece).</summary>
        /// <param name="step">Paso.</param>
        public void CompleteGuideStep(GuideStep step)
        {
            if (GuideActive)
            {
                GuideState |= 1 << (int)step;
            }
        }

        /// <summary>Esconde la guía para siempre en esta carrera.</summary>
        public void HideGuide() => GuideState |= GuideHidden;
    }
}

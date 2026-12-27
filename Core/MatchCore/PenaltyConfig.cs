using System;

namespace Football.Core.MatchCore
{
    /// <summary>
    /// Penales en los que participa una persona (D-271): la carrera del que patea, el remate apuntado con la mira y la estirada elegida a mano.
    /// Entre dos equipos de la IA no cambia nada.
    /// </summary>
    [Serializable]
    public sealed class PenaltyConfig
    {
        /// <summary>Metros detrás de la pelota desde donde arranca la carrera.</summary>
        public float RunUp = 3.2f;
        /// <summary>Metros hacia el costado del pie malo (llega cruzado a la pelota).</summary>
        public float RunUpSide = 1.1f;
        /// <summary>Segundos que dura la carrera, hasta que le pega.</summary>
        public float RunUpSeconds = 1.15f;
        /// <summary>Metros entre el cuerpo y la pelota al pegarle.</summary>
        public float ContactDistance = 0.5f;
        /// <summary>Segundos que el rival mira la pelota antes de arrancar, para que la persona elija su palo.</summary>
        public float RivalPause = 1.3f;
        /// <summary>Segundos que se ignoran los botones apretados desde antes.</summary>
        public float InputGrace = 0.25f;
        /// <summary>Segundos que tiene la persona para patear; después lo hace el jugador solo.</summary>
        public float HumanTimeout = 25f;

        /// <summary>Metros a cada lado del medio que quedan libres en el borde del área mientras se patea.</summary>
        public float WaitClear = 6f;
        /// <summary>Metros entre los que esperan en el borde del área.</summary>
        public float WaitStep = 3.2f;
        /// <summary>Metros entre un jugador del que patea y su rival de al lado.</summary>
        public float WaitOffset = 1.5f;

        /// <summary>Lo más cerca del palo (m) que llega la mira.</summary>
        public float PostMargin = 0.35f;
        /// <summary>Altura (m) de la mira abajo de todo.</summary>
        public float AimLow = 0.2f;
        /// <summary>Metros por debajo del travesaño de la mira arriba de todo.</summary>
        public float BarMargin = 0.3f;
        /// <summary>Velocidad (m/s) con la carga mínima.</summary>
        public float SpeedMin = 16f;
        /// <summary>Velocidad (m/s) con la carga completa.</summary>
        public float SpeedMax = 31f;
        /// <summary>Carga de un toque corto o de un botón sin fuerza.</summary>
        public float DefaultPower = 0.55f;
        /// <summary>Error (grados) de un remate suave.</summary>
        public float ErrorSoftDeg = 1.1f;
        /// <summary>Error (grados) de un remate a toda fuerza.</summary>
        public float ErrorHardDeg = 4.4f;
        /// <summary>Parte del error que saca la calidad del que patea (definición y serenidad).</summary>
        public float ErrorSkill = 0.6f;

        /// <summary>Radio (m) alrededor de donde se tira el arquero en el que puede atajar.</summary>
        public float ZoneRadius = 0.62f;
        /// <summary>Lo que le suman a ese radio los reflejos y las manos.</summary>
        public float ZoneSkill = 0.42f;
        /// <summary>Medio arco (m) para el que valen esos radios: en uno más chico se achican igual.</summary>
        public float ZoneGoal = 3.66f;
        /// <summary>Cuánto pesa errarle a la altura (las piernas y los brazos también cubren).</summary>
        public float HeightWeight = 0.55f;
        /// <summary>Cuánto pesa que la pelota pase entre el cuerpo y las manos.</summary>
        public float InsideWeight = 0.75f;
        /// <summary>Chance de atajar la que va justo a las manos.</summary>
        public float SaveTop = 0.95f;
        /// <summary>Velocidad (m/s) desde la que un remate dobla las manos.</summary>
        public float HardSpeed = 23f;
        /// <summary>Chance que resta cada m/s por encima.</summary>
        public float HardPenalty = 0.025f;
        /// <summary>Sin tirarse, a cuántos segundos de la pelota se decide a atajar la que le viene al cuerpo.</summary>
        public float StandingSeconds = 0.3f;
        /// <summary>Desvío del joystick desde el que cuenta como palo elegido aunque no se toque ATAJAR.</summary>
        public float LeanStick = 0.5f;

        /// <summary>Arquero de la IA: chance de elegir bien el palo.</summary>
        public float Read = 0.4f;
        /// <summary>Lo que le suma su nivel (<see cref="DifficultyProfile.KeeperSave"/>).</summary>
        public float ReadLevel = 0.6f;
        /// <summary>Lo que le suma cada segundo de más que tarda la pelota (un remate suave se lee).</summary>
        public float ReadSlow = 2.6f;
        /// <summary>Segundos de viaje desde los que un remate se empieza a leer.</summary>
        public float ReadSlowFrom = 0.45f;
        /// <summary>Chance de que se quede parado en el medio.</summary>
        public float Stay = 0.15f;
        /// <summary>Cuánto aprende de los penales anteriores de la persona: del palo que repite y de los que tira al medio.</summary>
        public float Learn = 0.35f;
        /// <summary>Lo más cerca del medio (fracción del arco) a donde se tira.</summary>
        public float DiveNear = 0.38f;
        /// <summary>Lo más lejos (fracción del arco) a donde se tira, lo maneje la IA o la persona.</summary>
        public float DiveFar = 0.82f;

        /// <summary>Pateador de la IA: chance de tirarla al medio.</summary>
        public float Middle = 0.08f;
        /// <summary>Lo más cerca del medio (fracción del arco) a donde patea a un palo.</summary>
        public float PlaceNear = 0.5f;
        /// <summary>Lo más cerca del palo (fracción del arco).</summary>
        public float PlaceFar = 0.92f;
        /// <summary>Cuánto se perfila (grados) hacia el palo que eligió, al final de la carrera: es la pista para el arquero.</summary>
        public float HintDeg = 26f;
        /// <summary>Parte de la carrera desde la que se perfila.</summary>
        public float HintFrom = 0.45f;
        /// <summary>Chance de que un jugador nervioso (serenidad 0) no engañe con el cuerpo.</summary>
        public float HintNervous = 0.95f;
        /// <summary>Lo mismo, con serenidad 100.</summary>
        public float HintCool = 0.62f;
    }
}

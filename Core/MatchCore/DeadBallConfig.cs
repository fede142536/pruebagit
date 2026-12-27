using System;

namespace Football.Core.MatchCore
{
    /// <summary>
    /// La barra de precisión de la persona en penales y tiros libres (D-309): mientras el que patea toma carrera, una aguja recorre la barra; frenarla en el
    /// verde hace que la pelota vaya a donde se apuntó, y cuanto más lejos del verde, más se desvía.
    /// </summary>
    [Serializable]
    public sealed class PrecisionConfig
    {
        /// <summary>Segundos de carrera cuando hay barra (da tiempo a verla venir).</summary>
        public float RunUpSeconds = 1.5f;
        /// <summary>Parte de la carrera desde la que la aguja se empieza a mover.</summary>
        public float Start = 0.12f;
        /// <summary>Lo más temprano (fracción de la barra) que puede caer el medio del verde.</summary>
        public float SpotFrom = 0.52f;
        /// <summary>Lo más tarde que puede caer.</summary>
        public float SpotTo = 0.8f;
        /// <summary>Medio ancho del verde de un pateador sin calidad (definición y serenidad en 0).</summary>
        public float HalfPoor = 0.045f;
        /// <summary>Lo mismo, con la calidad en 100.</summary>
        public float HalfFine = 0.085f;
        /// <summary>Cuánto se achica el verde a toda fuerza (fracción).</summary>
        public float PowerShrink = 0.35f;
        /// <summary>Cuánto lo agranda la ayuda del nivel de dificultad (por cada punto que le falta a <see cref="DifficultyProfile.PlayerErrorScale"/> para 1).</summary>
        public float LevelEase = 0.8f;
        /// <summary>Metros desde los que la distancia también lo achica.</summary>
        public float FarFrom = 16f;
        /// <summary>Cuánto lo achica cada metro de más (fracción).</summary>
        public float FarShrink = 0.012f;

        /// <summary>A qué distancia del borde del verde (fracción de la barra) el desvío es el máximo.</summary>
        public float MissRange = 0.3f;
        /// <summary>Desvío máximo hacia el costado (grados): tarde se abre, temprano se cierra hacia el medio.</summary>
        public float MissSideDeg = 9f;
        /// <summary>Desvío máximo hacia arriba (grados), si se frenó tarde.</summary>
        public float MissHighDeg = 6f;
        /// <summary>Desvío máximo hacia abajo (grados), si se frenó temprano.</summary>
        public float MissLowDeg = 2.5f;
        /// <summary>Fuerza que pierde un remate mordido (frenado muy temprano).</summary>
        public float MissSpeed = 0.2f;
        /// <summary>Parte del error de siempre que queda pegándole en el verde.</summary>
        public float GreenError = 0.12f;
        /// <summary>Lo mismo, apenas afuera del verde (crece hasta 1 con el desvío).</summary>
        public float NearError = 0.4f;

        /// <summary>Cuánto pasa la mira por afuera de los palos (fracción de medio arco).</summary>
        public float AimPastPost = 0.25f;
        /// <summary>Cuánto pasa por encima del travesaño (fracción del alto del arco).</summary>
        public float AimOverBar = 0.28f;
        /// <summary>Apuntando a menos de esto del medio (fracción de medio arco), un remate tarde se puede abrir para cualquier lado.</summary>
        public float MiddleShare = 0.25f;
    }

    /// <summary>Tiro libre de la persona cerca del área (D-310): cámara detrás de la pelota, mira sobre el arco, carrera y barra de precisión.</summary>
    [Serializable]
    public sealed class FreeKickConfig
    {
        /// <summary>Hasta qué distancia del arco (m) se patea con la mira.</summary>
        public float MaxDistance = 32f;
        /// <summary>Apertura mínima (grados) con la que se tiene que ver el arco desde la pelota: más de costado es un centro.</summary>
        public float MinOpeningDeg = 8.5f;
        /// <summary>A qué distancia de la línea (m) espera el arquero un tiro libre con barrera.</summary>
        public float KeeperDepth = 0.9f;
        /// <summary>A qué distancia de la línea (m) se mete ante un tiro libre que le pasaría por arriba: casi debajo del travesaño, para sacarla con las manos en alto.</summary>
        public float KeeperUnderBar = 0.15f;
        /// <summary>Segundos que la barrera le tapa la pelota: recién después se empieza a mover.</summary>
        public float KeeperBlind = 0.3f;
        /// <summary>Chance de atajar que pierde un tiro libre al palo (al medio no pierde nada; crece con el cuadrado de lo lejos que pasa).</summary>
        public float CornerPenalty = 0.6f;
        /// <summary>Velocidad (m/s) con la carga mínima.</summary>
        public float SpeedMin = 22.5f;
        /// <summary>Velocidad (m/s) con la carga completa.</summary>
        public float SpeedMax = 32f;
        /// <summary>Parte de esa velocidad que depende de la potencia del que patea.</summary>
        public float SpeedSkill = 0.12f;
        /// <summary>Carga de un toque corto.</summary>
        public float DefaultPower = 0.5f;
        /// <summary>Error (grados) de un tiro suave.</summary>
        public float ErrorSoftDeg = 1.4f;
        /// <summary>Error (grados) de un tiro a toda fuerza.</summary>
        public float ErrorHardDeg = 3.6f;
        /// <summary>Parte del error que saca la calidad del que patea.</summary>
        public float ErrorSkill = 0.6f;
    }

    /// <summary>
    /// Comba (D-311): pegarle con el interior del pie la cierra hacia el lado del pie malo (a la izquierda, un diestro) y con el exterior la abre para el otro.
    /// El exterior dobla menos y es más difícil. Vale para tiros en jugada, tiros libres, córners, centros y saques de arco, los patee la persona o la IA.
    /// </summary>
    [Serializable]
    public sealed class CurveConfig
    {
        /// <summary>Efecto (rad/s) con el interior del pie.</summary>
        public float InsideSpin = 60f;
        /// <summary>Efecto (rad/s) con el exterior.</summary>
        public float OutsideSpin = 44f;
        /// <summary>Parte del efecto que tiene cualquiera; el resto lo pone la técnica.</summary>
        public float SpinBase = 0.65f;
        /// <summary>Error de dirección con el interior, comparado con un tiro común.</summary>
        public float InsideError = 1f;
        /// <summary>Lo mismo con el exterior, sin técnica.</summary>
        public float OutsideError = 1.6f;
        /// <summary>Parte de ese error de más que saca la técnica.</summary>
        public float OutsideSkill = 0.7f;
        /// <summary>Velocidad de un tiro con el interior, comparada con uno común.</summary>
        public float InsideSpeed = 0.93f;
        /// <summary>Lo mismo con el exterior.</summary>
        public float OutsideSpeed = 0.96f;
        /// <summary>Chance que pierde el arquero ante un tiro que dobla a pleno (la lee tarde).</summary>
        public float KeeperMisread = 0.06f;
        /// <summary>Efecto de un centro o de un saque largo, comparado con el de un tiro.</summary>
        public float LongBall = 0.7f;
        /// <summary>Pasos con los que se corrige la puntería contando la comba.</summary>
        public int AimSteps = 4;
        /// <summary>Paso (s) con el que se prueba el vuelo.</summary>
        public float FlightStep = 0.04f;

        /// <summary>IA: desde qué distancia del arco (m) piensa en darle comba.</summary>
        public float AiMinDistance = 11f;
        /// <summary>IA: chance de darle comba a un tiro en jugada, sin técnica.</summary>
        public float AiChance = 0.08f;
        /// <summary>IA: lo que le suma la técnica.</summary>
        public float AiSkill = 0.4f;
        /// <summary>IA: lo que le suma tener un rival tapando el tiro derecho.</summary>
        public float AiBlocked = 0.25f;
        /// <summary>IA: parte de esa chance cuando tendría que usar el exterior (se multiplica por su técnica).</summary>
        public float AiOutside = 0.6f;
        /// <summary>IA: chance de darle comba a un tiro libre.</summary>
        public float AiFreeKick = 0.8f;
        /// <summary>IA: chance de darle más comba a un córner, con el interior del pie: se cierra hacia el arco o se abre según el lado.</summary>
        public float AiCorner = 0.5f;
        /// <summary>IA: chance de darle comba a un saque de arco largo.</summary>
        public float AiGoalKick = 0.35f;
    }
}

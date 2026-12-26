using System;

namespace Football.Core.MatchCore
{
    /// <summary>Cómo reacciona la IA cuando enfrente hay una persona, en cancha de once: que el partido se dispute en los dos arcos (D-262).</summary>
    [Serializable]
    public sealed class RivalConfig
    {
        /// <summary>Avance de la pelota desde el que un equipo «está atacando» (0 = su arco, 1 = el rival).</summary>
        public float AttackProgress = 0.55f;
        /// <summary>Memoria: segundos en los que se olvida casi dos tercios de lo que pasó.</summary>
        public float MemorySeconds = 60f;
        /// <summary>Segundos de ataque que valen como «parejo»: con pocos ataques de los dos no se saca ninguna conclusión.</summary>
        public float EvenSeconds = 6f;
        /// <summary>Cuánto pesa en la reacción quién viene atacando.</summary>
        public float PushWeight = 1f;
        /// <summary>Cuánto pesa cada gol de diferencia.</summary>
        public float GoalWeight = 0.3f;
        /// <summary>Reacción desde la que va con todo al ataque.</summary>
        public float AllOutDrive = 0.15f;
        /// <summary>Reacción hasta la que sigue yendo con todo, una vez que empezó.</summary>
        public float AllOutUntil = 0.05f;
        /// <summary>Por debajo de esto (en negativo) deja de adelantarse: ya domina.</summary>
        public float EaseDrive = 0.3f;
        /// <summary>Reaccionando a fondo, cuánto más le cuesta a la persona sacarle la pelota.</summary>
        public float KeepBall = 0.5f;
        /// <summary>Reaccionando a fondo, cuánto menos se equivoca en los pases.</summary>
        public float Sharpness = 0.4f;
        /// <summary>Dominando a fondo, cuánto se descuida (pierde más la pelota y falla más pases).</summary>
        public float Ease = 1f;
    }
}

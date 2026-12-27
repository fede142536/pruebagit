using System;

namespace Football.Core.MatchCore
{
    /// <summary>
    /// El arquero con la pelota en las manos (D-284): nadie se la disputa, los rivales salen del área y lo dejan sacar, como manda el reglamento.
    /// </summary>
    [Serializable]
    public sealed class KeeperBallConfig
    {
        /// <summary>Segundos reales que un arquero, de la persona o de la IA, puede tener la pelota en las manos desde que la agarra; al cumplirse la juega solo (D-299).</summary>
        public float HoldSeconds = 6f;
        /// <summary>Segundos que tarda la pelota en bajar de las manos al pie.</summary>
        public float DropSeconds = 0.35f;
        /// <summary>Arquero de la IA: probabilidad de bajarla y jugarla con el pie, con Distribution = 0.</summary>
        public float FeetBase = 0.08f;
        /// <summary>Lo que suma a esa probabilidad jugar bien con los pies (Distribution = 100).</summary>
        public float FeetSkill = 0.4f;
        /// <summary>El arquero de la IA solo la baja si el rival más cercano está a esta distancia o más (m).</summary>
        public float FeetRoom = 14f;
        /// <summary>Metros afuera del área donde esperan los rivales mientras el arquero la tiene en las manos.</summary>
        public float WaitOutside = 3f;
        /// <summary>Distancia mínima que los rivales le dejan al arquero, esté donde esté dentro del área (m).</summary>
        public float Room = 12f;
        /// <summary>Hasta esta distancia del lugar donde la soltó, ningún rival puede tocar el saque: ni taparlo ni cortarlo (m).</summary>
        public float ReleaseRoom = 7f;
        /// <summary>Segundos que dura como máximo esa protección del saque.</summary>
        public float ReleaseSeconds = 1f;
        /// <summary>Segundos que el arquero de la IA espera, como máximo, a que los rivales se alejen antes de jugarla.</summary>
        public float WaitForRoom = 2f;
        /// <summary>El arquero de la IA la juega cuando el rival más cercano está a esta distancia o más (m).</summary>
        public float RoomToPlay = 9f;
    }
}

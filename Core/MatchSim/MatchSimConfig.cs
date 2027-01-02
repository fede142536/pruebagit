using System;
using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.MatchSim
{
    /// <summary>
    /// Parámetros del simulador rápido (<c>Data/balance/matchsim.json</c>). Calibrados contra el motor en tiempo real
    /// (<c>MatchCore</c>) con equipos de calidad conocida: ver <c>Docs/BALANCE.md</c> §7.
    /// </summary>
    [Serializable]
    public sealed class MatchSimConfig
    {
        /// <summary>Goles esperados por equipo entre equipos iguales (MatchCore con HalfDuration 180 s: 1,33-1,40; D-343).</summary>
        public float BaseGoals = 1.26f;
        /// <summary>Cuánto multiplica los goles cada punto de diferencia de fuerza: goles × e^(esto × diferencia).</summary>
        public float StrengthSensitivity = 0.068f;
        /// <summary>
        /// Variación del «tono» del partido, común a los dos equipos (desviación del logaritmo): hay partidos cerrados y
        /// abiertos. Con goles independientes salen menos empates que en el motor en tiempo real.
        /// </summary>
        public float Openness = 0.25f;
        /// <summary>
        /// Saturación del favorito: con mucha diferencia, el equipo fuerte no sigue sumando goles al mismo ritmo (en el motor
        /// en tiempo real, con diferencia 20 marca 3,0 y no 4,2). Se usa diferencia / (1 + diferencia / este valor).
        /// </summary>
        public float StrengthSaturation = 40f;
        /// <summary>Tiros por equipo entre equipos iguales (MatchCore: 4,5; D-326).</summary>
        public float BaseShots = 4.5f;
        /// <summary>Parte de la diferencia de fuerza que se traduce en más tiros (el resto, en mejores ocasiones).</summary>
        public float ShotShare = 0.35f;
        /// <summary>Cuánto cambia la cantidad de tiros el juego directo (fracción por unidad de Directness por encima de 0,5).</summary>
        public float DirectnessShots = 0.3f;
        /// <summary>xG máximo de un remate.</summary>
        public float MaxShotXg = 0.9f;
        /// <summary>Fracción de los remates que van al arco (MatchCore: 0,565).</summary>
        public float OnTargetShare = 0.565f;
        /// <summary>Fracción de los goles con asistencia (MatchCore: 0,50).</summary>
        public float AssistShare = 0.5f;
        /// <summary>Posesión extra por cada punto de diferencia de mediocampo.</summary>
        public float PossessionSensitivity = 0.012f;
        /// <summary>Pases por equipo con la posesión repartida a medias (MatchCore: 76).</summary>
        public float BasePasses = 76f;
        /// <summary>Acierto de pase medio (MatchCore: 0,81).</summary>
        public float PassAccuracy = 0.81f;
        /// <summary>Acierto de pase extra por cada punto de pase medio por encima de 65.</summary>
        public float PassAccuracyPerPoint = 0.003f;
        /// <summary>Faltas por equipo (MatchCore: 3,6).</summary>
        public float Fouls = 3.6f;
        /// <summary>Amarillas por equipo (MatchCore: 0,9).</summary>
        public float Yellows = 0.9f;
        /// <summary>Rojas por equipo (MatchCore: 0,02).</summary>
        public float Reds = 0.02f;
        /// <summary>Más faltas y tarjetas por cada nivel de rivalidad (igual que en el motor en tiempo real).</summary>
        public float RivalryFoulStep = 0.15f;
        /// <summary>Goles de más del local con la hinchada al máximo (fracción; medido con MatchCore).</summary>
        public float HomeGoalBoost = 0.16f;
        /// <summary>Goles de menos del visitante con la hinchada al máximo (fracción).</summary>
        public float AwayGoalLoss = 0.14f;
        /// <summary>Cuánto más aprieta la hinchada por cada nivel de rivalidad (igual que en el motor en tiempo real).</summary>
        public float HomeRivalryStep = 0.15f;
        /// <summary>Con lluvia: multiplicador de los goles (medido con MatchCore).</summary>
        public float RainGoals = 0.88f;
        /// <summary>Con lluvia: acierto de pase que se pierde.</summary>
        public float RainPassLoss = 0.04f;
        /// <summary>Con lluvia: resistencia final que se pierde.</summary>
        public float RainStaminaLoss = 0.02f;
        /// <summary>Parte de los goles que se pierde con el césped destruido (desgaste 1).</summary>
        public float WornGoals = 0.12f;
        /// <summary>Acierto de pase que se pierde con el césped destruido.</summary>
        public float WornPassLoss = 0.05f;
        /// <summary>Resistencia que se lleva el césped destruido.</summary>
        public float WornStaminaLoss = 0.02f;
        /// <summary>Cuánto pesa en los goles cansarse más que el rival (la altura): exponente sobre la diferencia de <see cref="MatchTeamSetup.StaminaDrain"/>.</summary>
        public float TirednessGoals = 0.55f;
        /// <summary>Córners por equipo (MatchCore: 0,97).</summary>
        public float Corners = 0.95f;
        /// <summary>Lesiones leves por equipo (MatchCore: 0,13).</summary>
        public float Injuries = 0.13f;
        /// <summary>Recuperaciones por equipo (MatchCore: 18,9).</summary>
        public float Recoveries = 18.9f;
        /// <summary>Quites intentados por equipo con la posesión repartida a medias (MatchCore: 19,6).</summary>
        public float Tackles = 19.6f;
        /// <summary>Fracción de los quites que se ganan con un Tackling de 65 (MatchCore: 0,32 de media).</summary>
        public float TackleSuccess = 0.29f;
        /// <summary>Quites ganados de más por cada punto de Tackling.</summary>
        public float TackleSuccessPerPoint = 0.003f;
        /// <summary>Pases del rival cortados por equipo con la posesión repartida a medias (MatchCore: 6,2).</summary>
        public float Interceptions = 6.2f;
        /// <summary>De los remates que no van al arco, fracción que tapa un jugador de campo (MatchCore: 1,15 tapados por equipo).</summary>
        public float BlockedShare = 0.58f;
        /// <summary>Resistencia media al final para un jugador de campo que juega todo (MatchCore: 0,66; D-344).</summary>
        public float StaminaLeft = 0.66f;
        /// <summary>Resistencia que gasta cada puesto en 90 minutos con Stamina 70, en el orden de <see cref="Football.Core.Domain.Position"/> (medido con MatchCore).</summary>
        public float[] StaminaSpent = { 0.01f, 0.18f, 0.295f, 0.295f, 0.42f, 0.445f, 0.46f, 0.47f, 0.47f, 0.445f, 0.445f, 0.31f };
        /// <summary>Atributo Stamina con el que se midió ese gasto.</summary>
        public float StaminaReference = 70f;
        /// <summary>Parte del gasto que ahorra (o suma) cada punto de Stamina (igual que en el motor en tiempo real).</summary>
        public float StaminaPerPoint = 0.0125f;
        /// <summary>Resistencia con la que falta empezar por cada punto de estado físico que no se tiene (igual que en el motor en tiempo real).</summary>
        public float UnfitStartStamina = 0.35f;
        /// <summary>Goles que pierde (exponente) un equipo por salir con menos resistencia que el rival.</summary>
        public float StartTirednessGoals = 0.8f;

        /// <summary>Resistencia con la que termina alguien que jugó esos minutos.</summary>
        /// <param name="view">Jugador.</param>
        /// <param name="share">Parte del partido que jugó (0..1).</param>
        public float StaminaAfter(PlayerMatchView view, float share)
        {
            float spent = StaminaSpent[Math.Min((int)view.Role, StaminaSpent.Length - 1)] * Math.Max(0.2f, 1f - StaminaPerPoint * (view.Attributes[AttributeId.Stamina] - StaminaReference));
            return MathUtil.Clamp01(1f - UnfitStartStamina * (1f - MathUtil.Clamp01(view.Fitness)) - spent * share);
        }
        /// <summary>Distancia por jugador de campo en un partido (km; MatchCore comprime 90' en 6 min).</summary>
        public float DistanceKm = 1.0f;
        /// <summary>Cambios por equipo cuando hay suplentes.</summary>
        public int Substitutions = 4;
        /// <summary>Primer minuto en que la IA hace cambios.</summary>
        public float SubstitutionFrom = 58f;
        /// <summary>Último minuto de cambios.</summary>
        public float SubstitutionTo = 82f;
        /// <summary>Estilos con efecto medido en el motor en tiempo real (mismo orden que los factores).</summary>
        public string[] StyleNames = { "Balanced", "Possession", "Counter Attack", "High Press", "Defensive" };
        /// <summary>Goles a favor de cada estilo frente a uno equilibrado (medido con MatchCore, 600 partidos).</summary>
        public float[] StyleAttack = { 1f, 1.15f, 0.89f, 1.36f, 0.75f };
        /// <summary>Goles en contra de cada estilo frente a uno equilibrado.</summary>
        public float[] StyleDefense = { 1f, 1.04f, 0.95f, 1.1f, 0.83f };

        /// <summary>Factor de goles a favor (o en contra) de un estilo por su nombre (1 si no se conoce).</summary>
        /// <param name="style">Nombre del estilo.</param>
        /// <param name="attack">Verdadero para goles a favor; falso para goles en contra.</param>
        public float StyleFactor(string style, bool attack)
        {
            int i = Array.IndexOf(StyleNames, style);
            float[] factors = attack ? StyleAttack : StyleDefense;
            return i >= 0 && i < factors.Length ? factors[i] : 1f;
        }

        /// <summary>Formaciones con efecto medido en el motor en tiempo real, todas contra todas (mismo orden que los factores, D-295).</summary>
        public string[] FormationNames = { "4-4-2", "4-3-3", "4-2-3-1", "3-5-2", "4-3-1-2", "3-4-3", "4-1-4-1", "5-3-2" };
        /// <summary>Goles a favor de cada formación respecto del promedio, sin contar las ventajas de cada cruce.</summary>
        public float[] FormationAttack = { 1f, 1.04f, 0.97f, 1f, 1f, 1f, 1f, 1f };
        /// <summary>Goles en contra de cada formación respecto del promedio, sin contar las ventajas de cada cruce.</summary>
        public float[] FormationDefense = { 1f, 1.04f, 0.97f, 1f, 1f, 1f, 1f, 1f };
        /// <summary>Formaciones a las que cada una les juega cómoda, separadas por comas (en el orden de los nombres).</summary>
        public string[] FormationGoodAgainst = { "", "3-5-2", "4-4-2", "4-4-2,4-2-3-1", "4-4-2,4-2-3-1", "", "", "" };
        /// <summary>Ventaja de goles de la que juega cómoda (y desventaja de la otra).</summary>
        public float FormationEdge = 0.06f;

        /// <summary>Factor de goles a favor de una formación frente a otra (1 si no se conoce alguna).</summary>
        /// <param name="own">Formación del equipo.</param>
        /// <param name="rival">Formación del rival.</param>
        public float FormationFactor(string own, string rival)
        {
            int i = Array.IndexOf(FormationNames, own), j = Array.IndexOf(FormationNames, rival);
            if (i < 0 || j < 0)
            {
                return 1f;
            }

            float edge = i == j ? 1f : Comfortable(i, rival) ? 1f + FormationEdge : Comfortable(j, own) ? 1f / (1f + FormationEdge) : 1f;
            return FormationAttack[i] * FormationDefense[j] * edge;
        }

        private bool Comfortable(int formation, string rival) => Array.IndexOf(FormationGoodAgainst[formation].Split(','), rival) >= 0;

        /// <summary>Peso relativo de cada línea al repartir los remates (arquero, defensa, medio, ataque).</summary>
        public float[] ShotWeights = { 0f, 0.4f, 1.2f, 3.5f };
        /// <summary>Peso relativo de cada línea al repartir los pases (medido con MatchCore).</summary>
        public float[] PassWeights = { 1.2f, 1.4f, 1.8f, 1.7f };
        /// <summary>Peso relativo de cada línea al repartir las asistencias (medido con MatchCore: las dan los de arriba).</summary>
        public float[] AssistWeights = { 0f, 0.1f, 0.5f, 1.6f };
        /// <summary>Peso relativo de cada línea al repartir las recuperaciones (medido con MatchCore).</summary>
        public float[] RecoveryWeights = { 0.9f, 1.6f, 1.6f, 1.5f };
        /// <summary>Peso relativo de cada línea al repartir las faltas y las tarjetas (medido con MatchCore).</summary>
        public float[] FoulWeights = { 0.05f, 1.6f, 1.2f, 0.6f };
        /// <summary>Peso relativo de cada línea al repartir los quites (medido con MatchCore).</summary>
        public float[] TackleWeights = { 0.15f, 2.4f, 2f, 1.35f };
        /// <summary>Peso relativo de cada línea al repartir los pases cortados (medido con MatchCore).</summary>
        public float[] InterceptionWeights = { 0.03f, 0.33f, 0.8f, 0.66f };
        /// <summary>Peso relativo de cada línea al repartir los remates tapados (medido con MatchCore).</summary>
        public float[] BlockWeights = { 0f, 0.18f, 0.08f, 0.04f };
    }
}

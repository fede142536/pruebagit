namespace Football.Core.Domain
{
    /// <summary>Puesto de una formación en el campo de ataque normalizado.</summary>
    public struct FormationSlot
    {
        /// <summary>Posición asignada.</summary>
        public Position Role;
        /// <summary>Avance a lo largo del campo: 0 en la línea de gol propia, 1 en la rival.</summary>
        public float X;
        /// <summary>Posición lateral de -1 a 1; positivo es la izquierda del equipo según su dirección de ataque.</summary>
        public float Y;

        /// <summary>Crea un puesto.</summary>
        public FormationSlot(Position role, float x, float y)
        {
            Role = role;
            X = x;
            Y = y;
        }
    }

    /// <summary>Formación táctica: once puestos (tres en la cancha cerrada); el primero es siempre el portero.</summary>
    public sealed class Formation
    {
        /// <summary>Nombre, p. ej. "4-4-2".</summary>
        public readonly string Name;
        /// <summary>Puestos.</summary>
        public readonly FormationSlot[] Slots;

        /// <summary>Crea una formación.</summary>
        public Formation(string name, FormationSlot[] slots)
        {
            Name = name;
            Slots = slots;
        }
    }

    /// <summary>Formaciones disponibles.</summary>
    public static class Formations
    {
        /// <summary>Cancha cerrada, 3 contra 3: arquero, un jugador de apoyo atrás y un delantero, en diagonal.</summary>
        public static readonly Formation Indoor3 = new Formation("3v3", new[]
        {
            // Potrero: nadie ataja. Cierre (el último), armador y pivote; el cierre tapa el arco sin manos.
            new FormationSlot(Position.CenterBack, 0.14f, 0f),
            new FormationSlot(Position.CentralMidfielder, 0.38f, 0.35f),
            new FormationSlot(Position.Striker, 0.62f, -0.30f)
        });

        /// <summary>Cancha cerrada con arquero: el rival del modo Entrenamiento (arquero y dos para la barrera). No se ofrece para jugar partidos.</summary>
        public static readonly Formation IndoorKeeper = new Formation("1-2", new[]
        {
            new FormationSlot(Position.Goalkeeper, 0.03f, 0f),
            new FormationSlot(Position.CenterBack, 0.25f, 0.30f),
            new FormationSlot(Position.CenterBack, 0.25f, -0.30f)
        });

        /// <summary>Formaciones de la cancha cerrada.</summary>
        public static readonly Formation[] Indoor = { Indoor3 };

        /// <summary>4-4-2 clásico.</summary>
        public static readonly Formation F442 = new Formation("4-4-2", new[]
        {
            new FormationSlot(Position.Goalkeeper, 0.03f, 0f),
            new FormationSlot(Position.LeftBack, 0.20f, 0.80f),
            new FormationSlot(Position.CenterBack, 0.17f, 0.28f),
            new FormationSlot(Position.CenterBack, 0.17f, -0.28f),
            new FormationSlot(Position.RightBack, 0.20f, -0.80f),
            new FormationSlot(Position.LeftMidfielder, 0.46f, 0.80f),
            new FormationSlot(Position.CentralMidfielder, 0.40f, 0.25f),
            new FormationSlot(Position.CentralMidfielder, 0.40f, -0.25f),
            new FormationSlot(Position.RightMidfielder, 0.46f, -0.80f),
            new FormationSlot(Position.Striker, 0.64f, 0.20f),
            new FormationSlot(Position.Striker, 0.64f, -0.20f)
        });

        /// <summary>4-3-3 con extremos.</summary>
        public static readonly Formation F433 = new Formation("4-3-3", new[]
        {
            new FormationSlot(Position.Goalkeeper, 0.03f, 0f),
            new FormationSlot(Position.LeftBack, 0.21f, 0.80f),
            new FormationSlot(Position.CenterBack, 0.17f, 0.28f),
            new FormationSlot(Position.CenterBack, 0.17f, -0.28f),
            new FormationSlot(Position.RightBack, 0.21f, -0.80f),
            new FormationSlot(Position.DefensiveMidfielder, 0.34f, 0f),
            new FormationSlot(Position.CentralMidfielder, 0.46f, 0.32f),
            new FormationSlot(Position.CentralMidfielder, 0.46f, -0.32f),
            new FormationSlot(Position.LeftWinger, 0.66f, 0.75f),
            new FormationSlot(Position.Striker, 0.70f, 0f),
            new FormationSlot(Position.RightWinger, 0.66f, -0.75f)
        });

        /// <summary>4-2-3-1: doble pivote, mediapunta y dos extremos.</summary>
        public static readonly Formation F4231 = new Formation("4-2-3-1", new[]
        {
            new FormationSlot(Position.Goalkeeper, 0.03f, 0f),
            new FormationSlot(Position.LeftBack, 0.21f, 0.80f),
            new FormationSlot(Position.CenterBack, 0.17f, 0.28f),
            new FormationSlot(Position.CenterBack, 0.17f, -0.28f),
            new FormationSlot(Position.RightBack, 0.21f, -0.80f),
            new FormationSlot(Position.DefensiveMidfielder, 0.34f, 0.22f),
            new FormationSlot(Position.DefensiveMidfielder, 0.34f, -0.22f),
            new FormationSlot(Position.LeftWinger, 0.56f, 0.72f),
            new FormationSlot(Position.AttackingMidfielder, 0.54f, 0f),
            new FormationSlot(Position.RightWinger, 0.56f, -0.72f),
            new FormationSlot(Position.Striker, 0.70f, 0f)
        });

        /// <summary>4-3-1-2: tres mediocampistas, un enganche y dos delanteros.</summary>
        public static readonly Formation F4312 = new Formation("4-3-1-2", new[]
        {
            new FormationSlot(Position.Goalkeeper, 0.03f, 0f),
            new FormationSlot(Position.LeftBack, 0.21f, 0.80f),
            new FormationSlot(Position.CenterBack, 0.17f, 0.28f),
            new FormationSlot(Position.CenterBack, 0.17f, -0.28f),
            new FormationSlot(Position.RightBack, 0.21f, -0.80f),
            new FormationSlot(Position.CentralMidfielder, 0.40f, 0.45f),
            new FormationSlot(Position.DefensiveMidfielder, 0.34f, 0f),
            new FormationSlot(Position.CentralMidfielder, 0.40f, -0.45f),
            new FormationSlot(Position.AttackingMidfielder, 0.55f, 0f),
            new FormationSlot(Position.Striker, 0.68f, 0.22f),
            new FormationSlot(Position.Striker, 0.68f, -0.22f)
        });

        /// <summary>3-5-2: tres centrales, carrileros y dos delanteros.</summary>
        public static readonly Formation F352 = new Formation("3-5-2", new[]
        {
            new FormationSlot(Position.Goalkeeper, 0.03f, 0f),
            new FormationSlot(Position.CenterBack, 0.17f, 0.45f),
            new FormationSlot(Position.CenterBack, 0.15f, 0f),
            new FormationSlot(Position.CenterBack, 0.17f, -0.45f),
            new FormationSlot(Position.LeftMidfielder, 0.40f, 0.85f),
            new FormationSlot(Position.DefensiveMidfielder, 0.33f, 0f),
            new FormationSlot(Position.CentralMidfielder, 0.44f, 0.30f),
            new FormationSlot(Position.CentralMidfielder, 0.44f, -0.30f),
            new FormationSlot(Position.RightMidfielder, 0.40f, -0.85f),
            new FormationSlot(Position.Striker, 0.66f, 0.18f),
            new FormationSlot(Position.Striker, 0.66f, -0.18f)
        });

        /// <summary>3-4-3.</summary>
        public static readonly Formation F343 = new Formation("3-4-3", new[]
        {
            new FormationSlot(Position.Goalkeeper, 0.03f, 0.00f),
            new FormationSlot(Position.CenterBack, 0.17f, 0.46f),
            new FormationSlot(Position.CenterBack, 0.15f, 0.00f),
            new FormationSlot(Position.CenterBack, 0.17f, -0.46f),
            new FormationSlot(Position.LeftMidfielder, 0.42f, 0.85f),
            new FormationSlot(Position.CentralMidfielder, 0.39f, 0.25f),
            new FormationSlot(Position.CentralMidfielder, 0.39f, -0.25f),
            new FormationSlot(Position.RightMidfielder, 0.42f, -0.85f),
            new FormationSlot(Position.LeftWinger, 0.64f, 0.64f),
            new FormationSlot(Position.Striker, 0.70f, 0.00f),
            new FormationSlot(Position.RightWinger, 0.64f, -0.64f)
        });

        /// <summary>4-1-4-1.</summary>
        public static readonly Formation F4141 = new Formation("4-1-4-1", new[]
        {
            new FormationSlot(Position.Goalkeeper, 0.03f, 0.00f),
            new FormationSlot(Position.LeftBack, 0.20f, 0.80f),
            new FormationSlot(Position.CenterBack, 0.17f, 0.28f),
            new FormationSlot(Position.CenterBack, 0.17f, -0.28f),
            new FormationSlot(Position.RightBack, 0.20f, -0.80f),
            new FormationSlot(Position.DefensiveMidfielder, 0.31f, 0.00f),
            new FormationSlot(Position.LeftMidfielder, 0.48f, 0.80f),
            new FormationSlot(Position.CentralMidfielder, 0.45f, 0.27f),
            new FormationSlot(Position.CentralMidfielder, 0.45f, -0.27f),
            new FormationSlot(Position.RightMidfielder, 0.48f, -0.80f),
            new FormationSlot(Position.Striker, 0.67f, 0.00f)
        });

        /// <summary>5-3-2.</summary>
        public static readonly Formation F532 = new Formation("5-3-2", new[]
        {
            new FormationSlot(Position.Goalkeeper, 0.03f, 0.00f),
            new FormationSlot(Position.LeftBack, 0.24f, 0.84f),
            new FormationSlot(Position.CenterBack, 0.17f, 0.43f),
            new FormationSlot(Position.CenterBack, 0.14f, 0.00f),
            new FormationSlot(Position.CenterBack, 0.17f, -0.43f),
            new FormationSlot(Position.RightBack, 0.24f, -0.84f),
            new FormationSlot(Position.CentralMidfielder, 0.43f, 0.38f),
            new FormationSlot(Position.DefensiveMidfielder, 0.34f, 0.00f),
            new FormationSlot(Position.CentralMidfielder, 0.43f, -0.38f),
            new FormationSlot(Position.Striker, 0.64f, 0.21f),
            new FormationSlot(Position.Striker, 0.64f, -0.21f)
        });

        /// <summary>Todas las formaciones.</summary>
        public static readonly Formation[] All = { F442, F433, F4231, F352, F4312, F343, F4141, F532 };

        /// <summary>Formación con ese nombre (también las de la cancha cerrada), o null.</summary>
        /// <param name="name">Nombre, p. ej. "4-4-2".</param>
        public static Formation Find(string name) => System.Array.Find(All, f => f.Name == name) ?? (Indoor3.Name == name ? Indoor3 : IndoorKeeper.Name == name ? IndoorKeeper : null);
    }
}

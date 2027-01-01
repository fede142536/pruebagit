using System;
using Football.Core.Domain;

namespace Football.Core.MatchCore
{
    /// <summary>Especialidad que diferencia a un futbolista al jugar, además de su media.</summary>
    public enum PlayingStyle
    {
        /// <summary>Rinde según sus atributos.</summary>
        Ordinary,
        /// <summary>Abre el juego con pases medios y largos.</summary>
        Playmaker,
        /// <summary>Supera rivales con amagues y regates.</summary>
        Dribbler,
        /// <summary>Define con precisión en el área.</summary>
        Finisher,
        /// <summary>Gana duelos con entradas de frente.</summary>
        Stopper
    }

    internal static class PlayingStyles
    {
        public static PlayingStyle Of(string name, AttributeSet attributes, Position position)
        {
            if (PlayerRatings.LineOf(position) == PitchLine.Goalkeeper) return PlayingStyle.Ordinary;
            switch (name)
            {
                case "Leandro Paredes":
                case "Kevin De Bruyne":
                    return PlayingStyle.Playmaker;
                case "Lionel Messi":
                case "Thiago Almada":
                case "Vinícius Júnior":
                case "Lamine Yamal":
                    return PlayingStyle.Dribbler;
                case "Erling Haaland":
                case "Kylian Mbappé":
                case "Edinson Cavani":
                    return PlayingStyle.Finisher;
                case "Nicolás Otamendi":
                case "Virgil van Dijk":
                    return PlayingStyle.Stopper;
            }

            float minimum = Math.Max(76f, PlayerRatings.Overall(attributes, position) + 4f);
            float creative = Pair(attributes, AttributeId.Passing, AttributeId.Vision);
            float dribble = Pair(attributes, AttributeId.Dribbling, AttributeId.Agility);
            float finish = Pair(attributes, AttributeId.Finishing, AttributeId.Composure);
            float tackle = Pair(attributes, AttributeId.Tackling, AttributeId.Positioning);
            if (creative >= minimum && creative >= Math.Max(dribble, Math.Max(finish, tackle))) return PlayingStyle.Playmaker;
            if (dribble >= minimum && dribble >= Math.Max(finish, tackle)) return PlayingStyle.Dribbler;
            if (finish >= minimum && finish >= tackle) return PlayingStyle.Finisher;
            return tackle >= minimum ? PlayingStyle.Stopper : PlayingStyle.Ordinary;
        }

        private static float Pair(AttributeSet a, AttributeId first, AttributeId second) => (a[first] + a[second]) * 0.5f;
    }
}

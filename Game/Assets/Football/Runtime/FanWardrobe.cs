using UnityEngine;

namespace Football.Game
{
    /// <summary>Con qué va vestido un hincha: decide cuántos hay de cada clase en cada tribuna.</summary>
    public enum FanStyle
    {
        /// <summary>Camiseta titular del club.</summary>
        First,
        /// <summary>Camiseta suplente.</summary>
        Second,
        /// <summary>Abrigo con los colores del club.</summary>
        Coat,
        /// <summary>Ropa de calle.</summary>
        Street
    }

    /// <summary>Lo que un hincha lleva en las manos.</summary>
    public enum FanProp
    {
        /// <summary>Nada.</summary>
        None,
        /// <summary>Teléfono: a veces filma.</summary>
        Phone,
        /// <summary>Bufanda que levanta con las dos manos cuando canta.</summary>
        ScarfUp
    }

    /// <summary>Una persona de la hinchada: su cuerpo vestido, su clase de ropa y sus gestos.</summary>
    public struct FanLook
    {
        /// <summary>Cuerpo, ropa y accesorios.</summary>
        public BodySpec Spec;
        /// <summary>Clase de ropa.</summary>
        public FanStyle Style;
        /// <summary>Lo que lleva en las manos.</summary>
        public FanProp Prop;
        /// <summary>Número que elige sus gestos (<see cref="FanPoses.Of"/>).</summary>
        public int Variety;
    }

    /// <summary>
    /// Vestuario de la hinchada: arma las personas distintas que se repiten por las tribunas, con las dos camisetas del club, abrigos en sus colores y ropa de calle;
    /// jeans, joggings y bermudas; gorras, pilusos, gorros y bufandas; pelos, barbas, edades y contexturas variados.
    /// </summary>
    public static class FanWardrobe
    {
        /// <summary>Personas distintas que salen en la foto de la hinchada.</summary>
        public const int Looks = 21;

        private static readonly FanStyle[] Styles =
        {
            FanStyle.First, FanStyle.First, FanStyle.First, FanStyle.First, FanStyle.First, FanStyle.First, FanStyle.First, FanStyle.First,
            FanStyle.Second, FanStyle.Second, FanStyle.Second,
            FanStyle.Coat, FanStyle.Coat, FanStyle.Coat, FanStyle.Coat, FanStyle.Coat,
            FanStyle.Street, FanStyle.Street, FanStyle.Street, FanStyle.Street, FanStyle.Street
        };

        // Pantalones (jean claro y oscuro, negro, gris, beige), ropa de calle y zapatillas.
        private static readonly Color[] Trousers =
        {
            new Color(0.20f, 0.28f, 0.42f), new Color(0.11f, 0.14f, 0.22f), new Color(0.07f, 0.07f, 0.08f), new Color(0.30f, 0.31f, 0.34f), new Color(0.52f, 0.45f, 0.34f), new Color(0.27f, 0.36f, 0.50f)
        };

        private static readonly Color[] Street =
        {
            new Color(0.36f, 0.37f, 0.40f), new Color(0.09f, 0.09f, 0.11f), new Color(0.82f, 0.82f, 0.80f), new Color(0.24f, 0.30f, 0.26f), new Color(0.62f, 0.55f, 0.44f)
        };

        private static readonly Color[] Shoes = { new Color(0.86f, 0.86f, 0.86f), new Color(0.08f, 0.08f, 0.09f), new Color(0.55f, 0.55f, 0.58f), new Color(0.80f, 0.80f, 0.82f) };

        // Tono de piel, pelo (−1 = canas), peinado, barba, gorra, contextura, panza y piernas al aire de cada persona.
        private static readonly int[] Skins = { 1, 2, 0, 1, 2, 1, 3, 0, 2, 1, 0, 1, 2, 0, 1, 3, 1, 2, 0, 1, 4 };
        private static readonly int[] Hairs = { 0, 0, 1, 2, 0, 1, 0, 4, 1, 0, 3, 0, 1, 2, -1, 0, 0, 1, -1, 2, 0 };
        private static readonly int[] HairStyles = { 0, 1, 7, SkinnedBodyGeometry.LongStyle, 4, 5, 3, 0, 1, 9, SkinnedBodyGeometry.LongStyle, 0, 4, 7, 0, 7, 1, SkinnedBodyGeometry.LongStyle, 0, 5, 3 };
        private static readonly int[] Beards = { 1, 0, 0, 0, 1, 2, 0, 1, 0, 1, 0, 2, 1, 0, 1, 0, 0, 0, 0, 1, 2 };
        private static readonly Headwear[] Hats =
        {
            Headwear.None, Headwear.Cap, Headwear.None, Headwear.None, Headwear.Bucket, Headwear.None, Headwear.None, Headwear.CapBack, Headwear.None, Headwear.None, Headwear.None,
            Headwear.Beanie, Headwear.Bucket, Headwear.None, Headwear.Cap, Headwear.None, Headwear.CapBack, Headwear.None, Headwear.None, Headwear.None, Headwear.Beanie
        };
        private static readonly float[] Bulks = { 0.04f, 0.12f, -0.08f, -0.1f, 0.14f, 0f, -0.05f, 0.08f, 0.02f, 0.1f, -0.12f, 0.05f, 0.16f, -0.06f, 0.1f, 0f, -0.04f, -0.12f, 0.08f, 0.03f, 0f };
        private static readonly float[] Bellies = { 0f, 0.07f, 0f, 0f, 0.1f, 0f, 0f, 0.03f, 0f, 0.05f, 0f, 0f, 0.11f, 0f, 0.08f, 0f, 0f, 0f, 0.06f, 0f, 0f };
        private static readonly bool[] Bare = { false, true, false, false, true, false, true, false, false, false, true, false, false, false, false, true, false, false, false, false, false };
        private static readonly FanProp[] Props =
        {
            FanProp.None, FanProp.None, FanProp.Phone, FanProp.ScarfUp, FanProp.None, FanProp.None, FanProp.None, FanProp.None, FanProp.Phone, FanProp.None, FanProp.None,
            FanProp.None, FanProp.None, FanProp.ScarfUp, FanProp.None, FanProp.None, FanProp.Phone, FanProp.None, FanProp.None, FanProp.None, FanProp.None
        };
        private static readonly bool[] Scarves = { false, false, false, false, false, true, false, false, false, true, false, true, false, false, true, false, false, true, true, false, false };
        private static readonly Color Grey = new Color(0.62f, 0.61f, 0.60f);
        private const float DarkCoat = 0.72f;

        /// <summary>Arma las personas de la hinchada de un club.</summary>
        /// <param name="first">Camiseta titular.</param>
        /// <param name="second">Camiseta suplente.</param>
        /// <returns><see cref="Looks"/> personas, en orden de <see cref="FanStyle"/>.</returns>
        public static FanLook[] Dress(KitColors first, KitColors second)
        {
            var looks = new FanLook[Looks];
            int coat = 0, street = 0;
            for (int i = 0; i < Looks; i++)
            {
                FanStyle style = Styles[i];
                var spec = new BodySpec
                {
                    Skin = MatchView.SkinTones[Skins[i]], Hair = Hairs[i] < 0 ? Grey : MatchView.HairColors[Hairs[i]], HairStyle = HairStyles[i], FacialHair = Beards[i], FaceVariant = i * 5 + 2,
                    Boots = Shoes[(i * 3 + 1) % Shoes.Length], Shorts = Trousers[(i * 5 + 2) % Trousers.Length], Socks = Color.white, Trousers = !Bare[i], BareLegs = Bare[i], Crest = -1,
                    Hat = Hats[i], Bulk = Bulks[i], Belly = Bellies[i]
                };
                switch (style)
                {
                    case FanStyle.First: Wear(ref spec, first); break;
                    case FanStyle.Second: Wear(ref spec, second); break;
                    case FanStyle.Coat:
                        Color club = coat % 2 == 0 ? first.Shirt : coat == 1 ? first.Secondary : second.Shirt;
                        spec.Shirt = coat == 2 ? Shade(club, DarkCoat) : club;
                        spec.Secondary = coat % 2 == 0 ? first.Secondary : first.Shirt;
                        spec.LongSleeves = true;
                        spec.Hood = coat % 2 == 0;
                        coat++;
                        break;
                    default:
                        spec.Shirt = spec.Secondary = Street[street % Street.Length];
                        spec.LongSleeves = street != 2;
                        spec.Hood = street < 2;
                        street++;
                        break;
                }

                spec.HatColor = i % 3 == 0 ? new Color(0.09f, 0.09f, 0.1f) : i % 3 == 1 ? first.Shirt : first.Secondary;
                if (Scarves[i])
                {
                    spec.ScarfA = Solid(first.Shirt);
                    spec.ScarfB = Solid(first.Secondary);
                }

                looks[i] = new FanLook { Spec = spec, Style = style, Prop = Props[i], Variety = i };
            }

            return looks;
        }

        private static void Wear(ref BodySpec spec, KitColors kit)
        {
            spec.Shirt = kit.Shirt;
            spec.Secondary = kit.Secondary;
            spec.Pattern = (int)kit.Pattern;
        }

        private static Color Shade(Color c, float level) => new Color(c.r * level, c.g * level, c.b * level, 1f);

        private static Color Solid(Color c) => new Color(c.r, c.g, c.b, 1f);
    }
}

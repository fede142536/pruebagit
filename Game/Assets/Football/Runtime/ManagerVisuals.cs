using Football.Core.Domain;
using Football.Core.MatchCore;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>Adorno de una bandera, además de las franjas.</summary>
    public enum FlagEmblem
    {
        /// <summary>Solo franjas.</summary>
        None,
        /// <summary>Sol en el centro.</summary>
        CenterSun,
        /// <summary>Sol arriba a la izquierda.</summary>
        CornerSun,
        /// <summary>Rombo con círculo.</summary>
        Diamond,
        /// <summary>Cantón con estrella arriba a la izquierda.</summary>
        Canton,
        /// <summary>Cruz de lado a lado.</summary>
        Cross
    }

    /// <summary>Bandera simplificada (franjas iguales y un adorno), dibujada con paneles.</summary>
    public sealed class NationFlag
    {
        /// <summary>Código del país (el que guarda <see cref="ManagerProfile.Nationality"/>).</summary>
        public string Code;
        /// <summary>Franjas, de arriba abajo o de izquierda a derecha.</summary>
        public Color[] Stripes;
        /// <summary>Franjas verticales.</summary>
        public bool Vertical;
        /// <summary>Adorno.</summary>
        public FlagEmblem Emblem;
        /// <summary>Color del adorno.</summary>
        public Color EmblemColor;
        /// <summary>Color secundario del adorno (círculo del rombo o estrella del cantón).</summary>
        public Color EmblemInner;

        private static readonly Color Celeste = new Color(0.45f, 0.72f, 0.92f);
        private static readonly Color White = Color.white;
        private static readonly Color Sun = new Color(0.98f, 0.75f, 0.15f);
        private static readonly Color Blue = new Color(0.05f, 0.2f, 0.6f);
        private static readonly Color Red = new Color(0.82f, 0.1f, 0.15f);
        private static readonly Color Green = new Color(0.0f, 0.55f, 0.27f);
        private static readonly Color Yellow = new Color(1f, 0.82f, 0.1f);

        /// <summary>Naciones elegibles para el DT (la primera, Argentina, es la de fábrica).</summary>
        public static readonly NationFlag[] All =
        {
            new NationFlag { Code = "AR", Stripes = new[] { Celeste, White, Celeste }, Emblem = FlagEmblem.CenterSun, EmblemColor = Sun },
            new NationFlag { Code = "UY", Stripes = new[] { White, Blue, White, Blue, White }, Emblem = FlagEmblem.CornerSun, EmblemColor = Sun },
            new NationFlag { Code = "BR", Stripes = new[] { Green }, Emblem = FlagEmblem.Diamond, EmblemColor = Yellow, EmblemInner = Blue },
            new NationFlag { Code = "CL", Stripes = new[] { White, Red }, Emblem = FlagEmblem.Canton, EmblemColor = Blue, EmblemInner = White },
            new NationFlag { Code = "PY", Stripes = new[] { Red, White, Blue } },
            new NationFlag { Code = "CO", Stripes = new[] { Yellow, Yellow, Blue, Red } },
            new NationFlag { Code = "PE", Stripes = new[] { Red, White, Red }, Vertical = true },
            new NationFlag { Code = "ES", Stripes = new[] { Red, Yellow, Yellow, Red } },
            new NationFlag { Code = "IT", Stripes = new[] { Green, White, Red }, Vertical = true },
            new NationFlag { Code = "FR", Stripes = new[] { Blue, White, Red }, Vertical = true }
        };

        private static readonly NationFlag England = new NationFlag { Code = "EN", Stripes = new[] { White }, Emblem = FlagEmblem.Cross, EmblemColor = Red };

        /// <summary>Bandera del país de una liga (la argentina si no es de otro país o no está dibujada).</summary>
        /// <param name="country">País, como está en el archivo de equipos; null = Argentina.</param>
        public static NationFlag OfLeague(string country)
        {
            switch (country)
            {
                case "Brasil": return All[IndexOf("BR")];
                case "Uruguay": return All[IndexOf("UY")];
                case "España": return All[IndexOf("ES")];
                case "Italia": return All[IndexOf("IT")];
                case "Inglaterra": return England;
                default: return All[0];
            }
        }

        /// <summary>Índice de una nación por código (0, Argentina, si no está).</summary>
        public static int IndexOf(string code)
        {
            for (int i = 0; i < All.Length; i++)
            {
                if (All[i].Code == code)
                {
                    return i;
                }
            }

            return 0;
        }
    }

    /// <summary>Dibujo de una bandera (se arma una vez con el máximo de franjas; después solo cambian colores).</summary>
    public sealed class FlagView
    {
        private const int MaxStripes = 5;
        private const float SunShare = 0.3f;
        private const float CantonShare = 0.5f;
        private const float DiamondShare = 0.62f;
        private const float CrossShare = 0.2f;
        private readonly Image[] _stripes = new Image[MaxStripes];
        private readonly Image _canton, _crossBar, _diamond, _emblem;
        private readonly Vector2 _center, _size;
        private readonly Transform _root;

        /// <summary>Crea la bandera.</summary>
        /// <param name="parent">Padre.</param>
        /// <param name="center">Centro.</param>
        /// <param name="size">Tamaño.</param>
        public FlagView(Transform parent, Vector2 center, Vector2 size)
        {
            _center = center;
            _size = size;
            _root = CareerPage.CreateGroup(parent, "Bandera");
            UiKit.Panel(_root, "Borde", center, size + new Vector2(4f, 4f), new Color(0f, 0f, 0f, 0.5f));
            for (int i = 0; i < MaxStripes; i++)
            {
                _stripes[i] = UiKit.Panel(_root, "Franja" + i, center, size, Color.white);
            }

            _canton = UiKit.Panel(_root, "Canton", center, size, Color.white);
            _crossBar = UiKit.Panel(_root, "Cruz", center, size, Color.white);
            _diamond = UiKit.Panel(_root, "Rombo", center, size, Color.white);
            _diamond.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            _emblem = UiKit.Panel(_root, "Adorno", center, size, Color.white, true);
        }

        /// <summary>Pinta una bandera.</summary>
        public void Set(NationFlag flag)
        {
            int n = flag.Stripes.Length;
            for (int i = 0; i < MaxStripes; i++)
            {
                Image s = _stripes[i];
                s.gameObject.SetActive(i < n);
                if (i >= n)
                {
                    continue;
                }

                s.color = flag.Stripes[i];
                Vector2 size = flag.Vertical ? new Vector2(_size.x / n, _size.y) : new Vector2(_size.x, _size.y / n);
                Vector2 offset = flag.Vertical
                    ? new Vector2(-_size.x * 0.5f + size.x * (i + 0.5f), 0f)
                    : new Vector2(0f, _size.y * 0.5f - size.y * (i + 0.5f));
                Place(s, _center + offset, size);
            }

            float h = _size.y;
            bool cross = flag.Emblem == FlagEmblem.Cross;
            _canton.gameObject.SetActive(flag.Emblem == FlagEmblem.Canton || cross);
            _diamond.gameObject.SetActive(flag.Emblem == FlagEmblem.Diamond);
            _emblem.gameObject.SetActive(flag.Emblem != FlagEmblem.None && !cross);
            _crossBar.gameObject.SetActive(cross);
            switch (flag.Emblem)
            {
                case FlagEmblem.Cross:
                    _canton.color = _crossBar.color = flag.EmblemColor;
                    Place(_canton, _center, new Vector2(h * CrossShare, h));
                    Place(_crossBar, _center, new Vector2(_size.x, h * CrossShare));
                    break;
                case FlagEmblem.CenterSun:
                    _emblem.color = flag.EmblemColor;
                    Place(_emblem, _center, new Vector2(h * SunShare, h * SunShare));
                    break;
                case FlagEmblem.CornerSun:
                    _emblem.color = flag.EmblemColor;
                    Place(_emblem, _center + new Vector2(-_size.x * 0.32f, h * 0.25f), new Vector2(h * SunShare, h * SunShare));
                    break;
                case FlagEmblem.Diamond:
                    float d = h * DiamondShare;
                    _diamond.color = flag.EmblemColor;
                    Place(_diamond, _center, new Vector2(d, d));
                    _emblem.color = flag.EmblemInner;
                    Place(_emblem, _center, new Vector2(h * 0.42f, h * 0.42f));
                    break;
                case FlagEmblem.Canton:
                    Vector2 c = _center + new Vector2(-_size.x * 0.5f + h * CantonShare * 0.5f, h * 0.25f);
                    _canton.color = flag.EmblemColor;
                    Place(_canton, c, new Vector2(h * CantonShare, h * CantonShare));
                    _emblem.color = flag.EmblemInner;
                    Place(_emblem, c, new Vector2(h * 0.2f, h * 0.2f));
                    break;
            }
        }

        private static void Place(Image image, Vector2 center, Vector2 size)
        {
            image.rectTransform.anchoredPosition = center;
            image.rectTransform.sizeDelta = size;
        }
    }

    /// <summary>Aspecto del DT según el avatar elegido (piel, pelo, peinado y barba): lo comparten el ícono y la figura 3D.</summary>
    public static class ManagerLooks
    {
        /// <summary>Cantidad de avatares.</summary>
        public const int Count = 6;
        private static readonly int[] Skin = { 1, 3, 0, 4, 2, 0 };
        private static readonly Color Greying = new Color(0.3f, 0.29f, 0.28f), Silver = new Color(0.66f, 0.66f, 0.67f);
        private static readonly Color[] Hair = { Greying, MatchView.HairColors[0], Silver, MatchView.HairColors[0], MatchView.HairColors[2], MatchView.HairColors[1] };
        private static readonly int[] Style = { 5, 7, 0, 4, 1, 3 };
        private static readonly int[] Beard = { 0, 1, 0, 1, 0, 2 }; // 1 barba, 2 candado
        private static readonly int[] Face = { 4, 1, 9, 7, 12, 15 };
        private static readonly bool[] Glasses = { false, false, true, false, true, false };
        private static readonly float[] Bulk = { 0.03f, 0.05f, 0.08f, 0.04f, 0f, 0.03f }, Belly = { 0.01f, 0.02f, 0.045f, 0.01f, 0f, 0.015f };
        private static readonly Color[] Ties = { new Color(0.55f, 0.07f, 0.11f), new Color(0.1f, 0.2f, 0.45f), new Color(0.12f, 0.33f, 0.24f), new Color(0.72f, 0.55f, 0.16f), new Color(0.32f, 0.14f, 0.36f), new Color(0.35f, 0.4f, 0.48f) };
        private const float TieContrast = 0.35f; // una corbata casi blanca se perdería sobre la camisa

        /// <summary>Color de piel del avatar.</summary>
        public static Color SkinOf(int avatar) => MatchView.SkinTones[Skin[Wrap(avatar)] % MatchView.SkinTones.Length];

        /// <summary>Color de pelo del avatar.</summary>
        public static Color HairOf(int avatar) => Hair[Wrap(avatar)];

        /// <summary>Ropa 3D del DT: traje oscuro con camisa blanca, o buzo con los colores del club (o del juego si no hay club).</summary>
        /// <param name="avatar">Avatar.</param>
        /// <param name="outfit">Traje o buzo.</param>
        /// <param name="club">Colores del club, o null.</param>
        public static PlayerLook Look(int avatar, ManagerOutfit outfit, KitColors? club)
        {
            bool suit = outfit == ManagerOutfit.Suit;
            Color charcoal = new Color(0.14f, 0.15f, 0.19f);
            Color top = suit ? charcoal : club?.Shirt ?? UiTheme.AccentDark;
            Color trim = suit ? Color.white : club?.Secondary ?? Color.white;
            Color legs = suit ? charcoal : club?.Shorts ?? new Color(0.1f, 0.12f, 0.16f);
            int i = Wrap(avatar);
            return new PlayerLook
            {
                Shirt = top, Secondary = trim, Pattern = KitPattern.Solid, Shorts = legs, Socks = legs, Crest = suit ? 0 : club?.Crest ?? 0,
                Skin = SkinOf(avatar), Hair = HairOf(avatar), HairStyle = Style[i] % MatchView.HairStyles, FacialHair = Beard[i], FaceVariant = Face[i], Glasses = Glasses[i], Bulk = Bulk[i], Belly = Belly[i],
                Boots = suit ? new Color(0.06f, 0.05f, 0.05f) : Color.white, Trousers = true, LongSleeves = true,
                Outfit = suit ? Outfit.Suit : Outfit.Tracksuit, Accent = suit ? TieOf(i, club) : trim
            };
        }

        /// <summary>Corbata: la del club que dirige o, sin club, la propia de cada uno.</summary>
        private static Color TieOf(int avatar, KitColors? club)
        {
            if (!club.HasValue)
            {
                return Ties[avatar];
            }

            Color first = club.Value.Shirt, second = club.Value.Secondary;
            return first.grayscale < 1f - TieContrast ? first : second.grayscale < 1f - TieContrast ? second : Ties[avatar];
        }

        /// <summary>Lleva cualquier número a un avatar que existe.</summary>
        internal static int Wrap(int avatar) => ((avatar % Count) + Count) % Count;
    }

    /// <summary>Tarjeta con el retrato de un DT (<see cref="ManagerPortraits"/>).</summary>
    public sealed class AvatarView
    {
        private const float Border = 8f;
        private static readonly Color Backdrop = new Color(0.17f, 0.24f, 0.35f), BackdropChosen = new Color(0.27f, 0.4f, 0.56f);
        private int _avatar;
        private readonly Image _ring, _back;
        private readonly RawImage _photo;

        /// <summary>Crea la tarjeta.</summary>
        /// <param name="parent">Padre.</param>
        /// <param name="center">Centro.</param>
        /// <param name="size">Lado.</param>
        public AvatarView(Transform parent, Vector2 center, float size)
        {
            var inside = new Vector2(size - Border, size - Border);
            _ring = UiKit.Panel(parent, "AvatarAro", center, new Vector2(size, size), UiTheme.Button);
            _back = UiKit.Panel(parent, "AvatarFondo", center, inside, Backdrop);
            var go = new GameObject("AvatarFoto", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = center;
            rect.sizeDelta = inside;
            _photo = go.AddComponent<RawImage>();
            _photo.raycastTarget = false;
            _photo.enabled = false;
        }

        /// <summary>Pone el retrato.</summary>
        /// <param name="avatar">Avatar.</param>
        /// <param name="selected">Es el elegido (borde y fondo de color).</param>
        public void Set(int avatar, bool selected)
        {
            _avatar = avatar;
            _ring.color = selected ? UiTheme.Accent : UiTheme.Button;
            _back.color = selected ? BackdropChosen : Backdrop;
            Refresh();
        }

        /// <summary>Vuelve a tomar la imagen (<see cref="ManagerPortraits.Tick"/> avisó que hay una nueva).</summary>
        public void Refresh()
        {
            Texture photo = ManagerPortraits.Shared.Of(_avatar);
            _photo.texture = photo;
            _photo.enabled = photo != null;
        }
    }
}

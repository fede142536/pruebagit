using System.Text;
using UnityEngine;
using UnityEngine.UI;
using Football.Core.Data;
using Football.Core.Domain;
using Football.Core.MatchCore;

namespace Football.Game
{
    /// <summary>
    /// Presentación de los equipos al estilo de las transmisiones: mientras la cámara muestra de a tres jugadores formados, arriba a la izquierda va el escudo, el nombre y el dibujo
    /// de la formación con los once números (resaltados los tres que se ven), abajo una banda con el número y el apellido de cada uno bajo su figura, y al pie los suplentes.
    /// Se crea una vez y se reubica en cada cuadro; solo presenta, no toca el motor.
    /// </summary>
    public sealed class IntroLineup
    {
        private const int Dots = 11, Bars = 5, BenchMax = 9;   // hasta cinco por línea (el 3-5-2 tiene cinco mediocampistas)
        private const float PanelX = 290f, PitchW = 420f, PitchH = 300f, PitchY = 700f;
        private const float DotW = 44f, DotH = 34f;
        private const float BarW = 270f, BarMinW = 190f, BarH = 112f, BarY = 230f, BarMargin = 150f, BarGap = 14f, BarMinY = 165f, BarMaxY = 640f;
        private const float SubsY = 66f, FormationIconSize = 50f;
        private static readonly Color Dim = new Color(0.07f, 0.1f, 0.12f, 0.82f);
        private static readonly Color Pitch = new Color(0.1f, 0.34f, 0.18f, 0.9f);
        private static readonly Color Line = new Color(1f, 1f, 1f, 0.45f);
        private static readonly Color Highlight = new Color(1f, 0.82f, 0.25f, 1f);
        private static readonly string[] Particles = { "de", "del", "da", "di", "do", "dos", "van", "von", "la", "le", "mac", "mc" };

        private readonly GameObject _root;
        private readonly ClubCrest _crest;
        private readonly Image _header;
        private readonly IconView _formationIcon;
        private readonly Text _name, _formation, _subs;
        private readonly Image[] _dot = new Image[Dots];
        private readonly Text[] _dotNumber = new Text[Dots];
        private readonly Image[] _bar = new Image[Bars], _accent = new Image[Bars];
        private readonly Text[] _barNumber = new Text[Bars], _barName = new Text[Bars];
        private int _team = -1;
        private int _builtFor = -1;

        /// <summary>Hay una presentación visible.</summary>
        public bool Visible => _root.activeSelf;

        /// <summary>Crea los elementos (ocultos).</summary>
        /// <param name="parent">Área de diseño del lienzo del partido.</param>
        public IntroLineup(Transform parent)
        {
            _root = new GameObject("PresentacionTV", typeof(RectTransform));
            _root.transform.SetParent(parent, false);
            var rect = (RectTransform)_root.transform;
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = Vector2.zero;
            rect.sizeDelta = UiKit.Reference;
            Transform r = _root.transform;

            _header = UiKit.Panel(r, "Cabecera", new Vector2(PanelX, 984f), new Vector2(PitchW + 20f, 104f), Dim);
            _crest = new ClubCrest(r, new Vector2(PanelX - PitchW * 0.5f + 40f, 984f), 76f);
            _name = UiKit.Label(r, "Equipo", new Vector2(PanelX + 40f, 1002f), new Vector2(PitchW - 120f, 56f), string.Empty, 40, Color.white, TextAnchor.MiddleLeft);
            _formation = UiKit.Label(r, "Formacion", new Vector2(PanelX + 40f, 957f), new Vector2(PitchW - 120f, 36f), string.Empty, 28, new Color(0.8f, 0.9f, 0.85f), TextAnchor.MiddleLeft);
            _formationIcon = new IconView(r, "IconoFormacion", new Vector2(PanelX + PitchW * 0.5f - 34f, 984f), FormationIconSize);
            UiKit.Panel(r, "Campo", new Vector2(PanelX, PitchY), new Vector2(PitchW + 20f, PitchH + 20f), Dim);
            UiKit.Panel(r, "Cesped", new Vector2(PanelX, PitchY), new Vector2(PitchW, PitchH), Pitch);
            DrawPitchLines(r);
            for (int i = 0; i < Dots; i++)
            {
                _dot[i] = UiKit.Panel(r, "Ficha" + i, new Vector2(PanelX, PitchY), new Vector2(DotW, DotH), Color.white);
                _dotNumber[i] = UiKit.Label(r, "Numero" + i, new Vector2(PanelX, PitchY), new Vector2(DotW, DotH), string.Empty, 22, Color.black);
            }

            for (int i = 0; i < Bars; i++)
            {
                _bar[i] = UiKit.Panel(r, "Banda" + i, new Vector2(960f, BarY), new Vector2(BarW, BarH), Color.white);
                _accent[i] = UiKit.Panel(r, "Franja" + i, new Vector2(960f, BarY - BarH * 0.5f + 5f), new Vector2(BarW, 10f), Color.black);
                _barNumber[i] = UiKit.Label(r, "NumeroJugador" + i, new Vector2(960f, BarY + 22f), new Vector2(BarW - 20f, 64f), string.Empty, 56, Color.black);
                _barName[i] = UiKit.Label(r, "ApellidoJugador" + i, new Vector2(960f, BarY - 30f), new Vector2(BarW - 20f, 36f), string.Empty, 28, Color.black);
            }

            UiKit.Panel(r, "FondoSuplentes", new Vector2(960f, SubsY), new Vector2(1760f, 64f), Dim);
            _subs = UiKit.Label(r, "Suplentes", new Vector2(960f, SubsY), new Vector2(1720f, 56f), string.Empty, 26, Color.white, TextAnchor.MiddleLeft);
            _root.SetActive(false);
        }

        private static void DrawPitchLines(Transform r)
        {
            const float t = 2f;
            float left = PanelX - PitchW * 0.5f, right = PanelX + PitchW * 0.5f, bottom = PitchY - PitchH * 0.5f, top = PitchY + PitchH * 0.5f;
            UiKit.Panel(r, "LineaMedia", new Vector2(PanelX, PitchY + PitchH * 0.5f - 6f), new Vector2(PitchW - 12f, t), Line);
            UiKit.Panel(r, "AreaGrande", new Vector2(PanelX, bottom + 62f), new Vector2(PitchW * 0.62f, t), Line);
            UiKit.Panel(r, "AreaGrandeI", new Vector2(PanelX - PitchW * 0.31f, bottom + 31f), new Vector2(t, 62f), Line);
            UiKit.Panel(r, "AreaGrandeD", new Vector2(PanelX + PitchW * 0.31f, bottom + 31f), new Vector2(t, 62f), Line);
            UiKit.Panel(r, "AreaChica", new Vector2(PanelX, bottom + 26f), new Vector2(PitchW * 0.3f, t), Line);
            UiKit.Panel(r, "AreaChicaI", new Vector2(PanelX - PitchW * 0.15f, bottom + 13f), new Vector2(t, 26f), Line);
            UiKit.Panel(r, "AreaChicaD", new Vector2(PanelX + PitchW * 0.15f, bottom + 13f), new Vector2(t, 26f), Line);
            UiKit.Panel(r, "BordeI", new Vector2(left + 4f, PitchY), new Vector2(t, PitchH - 8f), Line);
            UiKit.Panel(r, "BordeD", new Vector2(right - 4f, PitchY), new Vector2(t, PitchH - 8f), Line);
            UiKit.Panel(r, "BordeAbajo", new Vector2(PanelX, bottom + 4f), new Vector2(PitchW - 8f, t), Line);
            UiKit.Panel(r, "BordeArriba", new Vector2(PanelX, top - 4f), new Vector2(PitchW - 8f, t), Line);
        }

        /// <summary>Muestra o actualiza la presentación del grupo de jugadores que está en cámara.</summary>
        /// <param name="view">Vista del partido (da el lugar de cada jugador en pantalla).</param>
        /// <param name="team">Equipo del motor (0 local de la lista, 1 visitante).</param>
        /// <param name="first">Primer jugador del grupo dentro del equipo.</param>
        /// <param name="length">Jugadores del grupo.</param>
        /// <param name="setup">Los once y los suplentes.</param>
        /// <param name="definition">Club (escudo y nombre).</param>
        /// <param name="kit">Camiseta con la que juega.</param>
        /// <param name="formation">Nombre de la formación.</param>
        public void Show(MatchView view, int team, int first, int length, MatchTeamSetup setup, TeamDefinition definition, KitColors kit, string formation)
        {
            _root.SetActive(true);
            if (_builtFor != team)
            {
                BuildTeam(view, team, setup, definition, kit, formation);
            }

            _team = team;
            Color ink = kit.Shirt.grayscale > 0.55f ? new Color(0.06f, 0.07f, 0.09f) : Color.white;
            for (int i = 0; i < Dots; i++)
            {
                bool shown = i >= first && i < first + length;
                _dot[i].color = shown ? Highlight : new Color(kit.Shirt.r, kit.Shirt.g, kit.Shirt.b, 0.8f);
                _dotNumber[i].color = shown ? Color.black : ink;
            }

            for (int b = 0; b < Bars; b++)
            {
                int k = first + b;
                bool active = b < length && k < setup.Players.Length;
                _bar[b].gameObject.SetActive(active);
                _accent[b].gameObject.SetActive(active);
                _barNumber[b].gameObject.SetActive(active);
                _barName[b].gameObject.SetActive(active);
                if (!active)
                {
                    continue;
                }

                int player = team * Mathf.Max(1, setup.Players.Length) + k;
                float x = 960f, y = BarMinY;
                if (view.FeetOnScreen(player, out Vector3 screen))
                {
                    Vector2 area = UiKit.ToArea(new Vector2(screen.x, screen.y));
                    x = Mathf.Clamp(area.x, BarMargin, UiKit.Reference.x - BarMargin);
                    y = Mathf.Clamp(area.y - BarH * 0.5f - BarGap, BarMinY, BarMaxY);   // la banda queda justo bajo los pies de cada jugador
                }

                Vector2 at = new Vector2(x, y);
                float width = Mathf.Max(BarMinW, BarW * 3f / Mathf.Max(3, length)); // con cuatro o cinco por línea las bandas se angostan para no pisarse
                ((RectTransform)_bar[b].transform).sizeDelta = new Vector2(width, BarH);
                ((RectTransform)_accent[b].transform).sizeDelta = new Vector2(width, 10f);
                ((RectTransform)_barNumber[b].transform).sizeDelta = new Vector2(width - 20f, 64f);
                ((RectTransform)_barName[b].transform).sizeDelta = new Vector2(width - 20f, 36f);
                ((RectTransform)_bar[b].transform).anchoredPosition = at;
                ((RectTransform)_accent[b].transform).anchoredPosition = at + new Vector2(0f, -BarH * 0.5f + 5f);
                ((RectTransform)_barNumber[b].transform).anchoredPosition = at + new Vector2(0f, 22f);
                ((RectTransform)_barName[b].transform).anchoredPosition = at + new Vector2(0f, -30f);
                _bar[b].color = kit.Shirt;
                _accent[b].color = kit.Secondary;
                _barNumber[b].color = ink;
                _barName[b].color = ink;
                _barNumber[b].text = setup.Players[k].Number.ToString();
                _barName[b].text = Surname(setup.Players[k].Name);
            }
        }

        /// <summary>Oculta la presentación.</summary>
        public void Hide()
        {
            _root.SetActive(false);
            _builtFor = -1;
        }

        private void BuildTeam(MatchView view, int team, MatchTeamSetup setup, TeamDefinition definition, KitColors kit, string formation)
        {
            _builtFor = team;
            _crest.Set(definition);
            _name.text = definition.Name.ToUpperInvariant();
            _formation.text = formation;
            _header.color = new Color(kit.Shirt.r * 0.45f + 0.03f, kit.Shirt.g * 0.45f + 0.03f, kit.Shirt.b * 0.45f + 0.03f, 0.92f);
            _formationIcon.Set(TileIconKind.Pitch, new Color(1f, 1f, 1f, 0.8f), new Color(_header.color.r, _header.color.g, _header.color.b, 1f));
            // Dibujo táctico por líneas de la formación (arquero, defensores, mediocampistas, delanteros), parejo y centrado, sin depender de las posiciones de saque.
            int[] lines = MatchView.IntroLinesFor(formation, Mathf.Min(Dots, setup.Players.Length));
            int slot = 0;
            for (int line = 0; line < lines.Length; line++)
            {
                float depth = lines.Length > 1 ? (float)line / (lines.Length - 1) : 0.5f;
                for (int j = 0; j < lines[line]; j++, slot++)
                {
                    if (slot >= Dots)
                    {
                        break;
                    }

                    float lateral = lines[line] == 1 ? 0.5f : (j + 0.5f) / lines[line];
                    Vector2 at = new Vector2(PanelX + (lateral - 0.5f) * PitchW * 0.86f, PitchY - PitchH * 0.5f + 28f + depth * (PitchH - 60f));
                    _dot[slot].gameObject.SetActive(true);
                    _dotNumber[slot].gameObject.SetActive(true);
                    ((RectTransform)_dot[slot].transform).anchoredPosition = at;
                    ((RectTransform)_dotNumber[slot].transform).anchoredPosition = at;
                    _dotNumber[slot].text = setup.Players[slot].Number.ToString();
                }
            }

            for (int k = slot; k < Dots; k++)
            {
                _dot[k].gameObject.SetActive(false);
                _dotNumber[k].gameObject.SetActive(false);
            }

            var sb = new StringBuilder(Locale.Get("intro.subs"));
            sb.Append("   ");
            if (setup.Bench != null)
            {
                for (int i = 0; i < setup.Bench.Length && i < BenchMax; i++)
                {
                    sb.Append(setup.Bench[i].Number).Append(' ').Append(Surname(setup.Bench[i].Name)).Append(i + 1 < setup.Bench.Length && i + 1 < BenchMax ? "  ·  " : string.Empty);
                }
            }

            _subs.text = sb.ToString();
        }

        /// <summary>Apellido para la banda: la última palabra en mayúsculas, con la partícula si la lleva (DE PAUL, VAN DIJK).</summary>
        /// <param name="fullName">Nombre completo.</param>
        public static string Surname(string fullName)
        {
            if (string.IsNullOrWhiteSpace(fullName))
            {
                return string.Empty;
            }

            string[] words = fullName.Trim().Split(' ');
            int from = words.Length - 1;
            if (words.Length >= 2 && System.Array.IndexOf(Particles, words[words.Length - 2].ToLowerInvariant()) >= 0)
            {
                from = words.Length - 2;
            }

            var sb = new StringBuilder();
            for (int i = from; i < words.Length; i++)
            {
                sb.Append(i > from ? " " : string.Empty).Append(words[i].ToUpperInvariant());
            }

            return sb.ToString();
        }
    }
}

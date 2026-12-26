using Football.Core.MatchCore;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>Lo que se eligió en el aviso de partido a medias.</summary>
    public enum ResumeChoice
    {
        /// <summary>Todavía nada.</summary>
        None,
        /// <summary>Seguir el partido.</summary>
        Resume,
        /// <summary>Ahora no.</summary>
        Later
    }

    /// <summary>Aviso sobre el menú principal: quedó un partido a medias, cómo iba y si se quiere seguir.</summary>
    public sealed class ResumePrompt
    {
        private const int SortingOrder = 40;      // encima del menú, debajo del aviso de «preparando»
        private const float VeilAlpha = 0.8f;
        private static readonly Vector2 Centre = new Vector2(960f, 540f), Box = new Vector2(1240f, 560f), ButtonSize = new Vector2(500f, 110f);

        private readonly GameObject _root;
        private readonly PointerInput _pointers;
        private readonly Text _score, _detail, _note;
        private readonly UiButton _resume, _later;

        /// <summary>Crea el aviso, oculto.</summary>
        /// <param name="parent">Objeto que lo contiene.</param>
        /// <param name="pointers">Entrada.</param>
        public ResumePrompt(Transform parent, PointerInput pointers)
        {
            _pointers = pointers;
            Canvas canvas = UiKit.CreateCanvas("PartidoAMedias", parent, SortingOrder);
            RectTransform area = UiKit.CreateArea(canvas);
            UiKit.Panel(area, "Velo", Centre, UiKit.FullScreenSize, new Color(0f, 0f, 0f, VeilAlpha));
            UiTheme.Frame(area, "Caja", Centre, Box).color = UiTheme.Card;
            UiKit.Label(area, "Titulo", Centre + new Vector2(0f, 205f), new Vector2(1140f, 60f), Locale.Get("resume.title"), 40, UiTheme.Gold).fontStyle = FontStyle.Bold;
            _score = UiKit.Label(area, "Marcador", Centre + new Vector2(0f, 95f), new Vector2(1140f, 90f), string.Empty, 58, UiTheme.Text);
            _score.fontStyle = FontStyle.Bold;
            _detail = UiKit.Label(area, "Detalle", Centre + new Vector2(0f, 22f), new Vector2(1140f, 44f), string.Empty, 30, UiTheme.Body);
            _note = UiKit.Label(area, "Nota", Centre + new Vector2(0f, -45f), new Vector2(1140f, 44f), string.Empty, 24, UiTheme.TextDim);
            _resume = UiKit.Button(area, "Seguir", Centre + new Vector2(280f, -180f), ButtonSize, Locale.Get("resume.go"), 38, UiTheme.Gold);
            _resume.Label.color = UiTheme.OnAccent;
            _resume.Label.fontStyle = FontStyle.Bold;
            _later = UiKit.Button(area, "Dejar", Centre + new Vector2(-280f, -180f), ButtonSize, string.Empty, 34, UiTheme.Button);
            _root = canvas.gameObject;
            _root.SetActive(false);
        }

        /// <summary>Partido por el que se pregunta.</summary>
        public MatchBookmark Match { get; private set; }

        /// <summary>Está a la vista.</summary>
        public bool Visible => _root.activeSelf;

        /// <summary>Muestra cómo iba el partido (primero el dueño de casa, como en el marcador).</summary>
        /// <param name="match">Partido a medias.</param>
        /// <param name="starting">Se está por empezar otro amistoso: hay que seguir este o descartarlo.</param>
        public void Show(MatchBookmark match, bool starting = false)
        {
            Match = match;
            int first = match.UserIsHome ? 0 : 1;
            bool career = match.Mode == BookmarkMode.Career || match.Mode == BookmarkMode.Tournament;
            _score.text = string.Format(Locale.Get("resume.score"), match.Clubs[first].ToUpperInvariant(), match.Goals[first], match.Goals[1 - first], match.Clubs[1 - first].ToUpperInvariant());
            _detail.text = string.Format(Locale.Get("resume.detail"), Locale.Get("resume.mode." + match.Mode.ToString().ToLowerInvariant()), match.Minute);
            _note.text = Locale.Get(starting ? "resume.note_starting" : career ? "resume.note_career" : "resume.note_friendly");
            _later.Label.text = Locale.Get(starting ? "resume.discard" : "resume.later");
            _root.SetActive(true);
        }

        /// <summary>Oculta el aviso.</summary>
        public void Hide() => _root.SetActive(false);

        /// <summary>Procesa los toques del cuadro.</summary>
        public ResumeChoice Update()
        {
            for (int i = 0; i < _pointers.Count; i++)
            {
                if (_pointers.Pointers[i].Phase != PointerPhase.Began)
                {
                    continue;
                }

                Vector2 point = UiKit.ToArea(_pointers.Pointers[i].Position);
                if (_resume.Contains(point))
                {
                    return ResumeChoice.Resume;
                }

                if (_later.Contains(point))
                {
                    return ResumeChoice.Later;
                }
            }

            return ResumeChoice.None;
        }
    }
}

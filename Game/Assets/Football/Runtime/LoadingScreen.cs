using System;
using UnityEngine;

namespace Football.Game
{
    /// <summary>
    /// Aviso de «preparando el partido». Armar el estadio, el público y las banderas congela la pantalla varios segundos en un teléfono de gama
    /// baja: primero se dibuja el aviso y recién después se empieza, para que no parezca que el juego se tildó.
    /// </summary>
    public sealed class LoadingScreen
    {
        private const int SortingOrder = 900;       // por encima de todas las pantallas
        private const int FramesBefore = 2;         // cuadros que se dibujan antes de empezar: el aviso ya está a la vista
        private const int TitleSize = 54, NoteSize = 28;

        private readonly GameObject _root;
        private Action _work;
        private int _wait;

        /// <summary>Crea el aviso, oculto.</summary>
        /// <param name="parent">Objeto que lo contiene.</param>
        public LoadingScreen(Transform parent)
        {
            Canvas canvas = UiKit.CreateCanvas("Preparando", parent, SortingOrder);
            RectTransform area = UiKit.CreateArea(canvas);
            Vector2 middle = UiKit.Reference * 0.5f;
            UiTheme.Background(area);
            UiKit.Label(area, "TituloPreparando", middle + new Vector2(0f, 40f), new Vector2(1500f, 90f), Locale.Get("loading.title"), TitleSize, Color.white);
            UiKit.Label(area, "NotaPreparando", middle - new Vector2(0f, 40f), new Vector2(1500f, 60f), Locale.Get("loading.note"), NoteSize, new Color(1f, 1f, 1f, 0.7f));
            _root = canvas.gameObject;
            _root.SetActive(false);
        }

        /// <summary>Hay un trabajo esperando a que se dibuje el aviso.</summary>
        public bool Busy => _work != null;

        /// <summary>Muestra el aviso y deja el trabajo para dentro de un par de cuadros.</summary>
        /// <param name="work">Lo que congela la pantalla.</param>
        public void Run(Action work)
        {
            _work = work;
            _wait = FramesBefore;
            _root.SetActive(true);
        }

        /// <summary>Avanza un cuadro: cuando el aviso ya se vio, hace el trabajo y se retira.</summary>
        public void Update()
        {
            if (_work == null || _wait-- > 0)
            {
                return;
            }

            Action work = _work;
            _work = null;
            try
            {
                work();
            }
            finally
            {
                _root.SetActive(false);
            }
        }
    }
}

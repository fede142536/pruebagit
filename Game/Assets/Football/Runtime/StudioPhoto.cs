using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Football.Game
{
    /// <summary>
    /// Imagen que se dibuja una sola vez, con una cámara propia y lejos de la cancha, y queda guardada para usarla como textura: la hinchada (<see cref="CrowdAtlas"/>),
    /// las telas de la tribuna (<see cref="StandBanners"/>) y los retratos de los DT. Se arma un decorado, se saca la foto y se libera todo menos la imagen; si el
    /// teléfono la descarta al dejar el juego en segundo plano, se vuelve a sacar sola.
    /// </summary>
    public sealed class StudioPhoto
    {
        private const float Far = 200f, Room = 4f, Depth = -900f, Spacing = 200f;
        private const int FramesToDraw = 2;

        private readonly string _name;
        private readonly int _width, _height, _slot;
        private readonly float _worldHeight;
        private readonly Action<StudioPhoto> _arrange;
        private readonly List<Object> _borrowed = new List<Object>();
        private GameObject _set;
        private Camera _camera;
        private int _pending;

        /// <summary>La imagen (cambia de objeto si hubo que volver a sacarla).</summary>
        public RenderTexture Texture { get; private set; }

        /// <summary>Decorado: lo que cuelga de aquí sale en la foto. Su origen es la esquina de abajo a la izquierda; x va a la derecha, y hacia arriba y z hacia el fondo.</summary>
        public Transform Set => _set.transform;

        /// <summary>Mallas del decorado, que se liberan al terminar.</summary>
        public List<Mesh> Meshes { get; } = new List<Mesh>();

        /// <summary>Prepara la foto.</summary>
        /// <param name="name">Nombre.</param>
        /// <param name="slot">Lugar del estudio: cada foto usa uno distinto, así no salen en la de al lado.</param>
        /// <param name="width">Ancho (píxeles).</param>
        /// <param name="height">Alto (píxeles).</param>
        /// <param name="worldHeight">Metros que entran a lo alto.</param>
        /// <param name="arrange">Arma el decorado bajo <see cref="Set"/>.</param>
        public StudioPhoto(string name, int slot, int width, int height, float worldHeight, Action<StudioPhoto> arrange)
        {
            _name = name;
            _slot = slot;
            _width = width;
            _height = height;
            _worldHeight = worldHeight;
            _arrange = arrange;
            Shoot();
        }

        /// <summary>Deja un objeto (textura, material) al cuidado del decorado: se libera al terminar la foto.</summary>
        /// <param name="item">Objeto creado por código.</param>
        public void Borrow(Object item) => _borrowed.Add(item);

        private void Shoot()
        {
            Texture = new RenderTexture(_width, _height, 24) { name = _name, antiAliasing = 1, useMipMap = true, autoGenerateMips = false, filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp };
            Texture.Create();
            _set = new GameObject("Estudio" + _name);
            _set.transform.position = new Vector3(_slot * Spacing, Depth, 0f);
            _arrange(this);

            float width = _worldHeight * _width / _height;
            var eye = new GameObject("Camara");
            eye.transform.SetParent(_set.transform, false);
            eye.transform.localPosition = new Vector3(width * 0.5f, _worldHeight * 0.5f, -Far);
            _camera = eye.AddComponent<Camera>();
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = Color.clear;
            _camera.orthographic = true;
            _camera.orthographicSize = _worldHeight * 0.5f;
            _camera.nearClipPlane = Far - Room;
            _camera.farClipPlane = Far + Room;
            _camera.allowHDR = false;
            _camera.allowMSAA = false;
            _camera.targetTexture = Texture;
            _pending = FramesToDraw;
        }

        /// <summary>Cierra la foto cuando la cámara ya la sacó. Se llama una vez por cuadro.</summary>
        /// <returns>Verdadero si la imagen es otra (hay que volver a ponerla en los materiales que la usan).</returns>
        public bool Tick()
        {
            if (_pending > 0)
            {
                if (--_pending == 0)
                {
                    Texture.GenerateMips();
                    _camera.enabled = false;
                    Texture.DiscardContents(false, true);
                    FreeSet();
                }

                return false;
            }

            if (Texture.IsCreated())
            {
                return false;
            }

            Object.Destroy(Texture);
            Shoot();
            return true;
        }

        private void FreeSet()
        {
            if (_set != null)
            {
                Object.Destroy(_set);
                _set = null;
            }

            foreach (Mesh mesh in Meshes)
            {
                Object.Destroy(mesh);
            }

            foreach (Object item in _borrowed)
            {
                Object.Destroy(item);
            }

            Meshes.Clear();
            _borrowed.Clear();
        }

        /// <summary>Libera la imagen y lo que quede del decorado.</summary>
        public void Destroy()
        {
            FreeSet();
            Object.Destroy(Texture);
        }
    }
}

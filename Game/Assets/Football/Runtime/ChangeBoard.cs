using System.Collections.Generic;
using UnityEngine;

namespace Football.Game
{
    /// <summary>
    /// El cartel luminoso de los cambios: a la izquierda, en rojo, el dorsal del que sale y a la derecha, en verde, el del que entra. Las luces se dibujan punto por punto en una textura chica
    /// que solo se rehace cuando cambian los números.
    /// </summary>
    public sealed class ChangeBoard
    {
        private const int DigitWidth = 5, DigitHeight = 7, Digits = 2, Dot = 6, Columns = 2 * Digits * (DigitWidth + 1) + 3, Rows = DigitHeight + 2, HalfColumns = Digits * (DigitWidth + 1) + 2;
        private const int MaxNumber = 99;
        private const float Width = 0.74f, Thick = 0.045f, Rim = 0.05f, Lift = 0.0015f;
        private static readonly Color Case = new Color(0.07f, 0.07f, 0.08f);
        private static readonly Color32 Off = new Color32(26, 26, 30, 255), Back = new Color32(10, 10, 12, 255), Red = new Color32(255, 66, 52, 255), Green = new Color32(64, 255, 110, 255);

        // Un número por renglón, de arriba hacia abajo; cada renglón son cinco luces (el bit más alto, la de la izquierda).
        private static readonly byte[] Font =
        {
            14, 17, 17, 17, 17, 17, 14, 4, 12, 4, 4, 4, 4, 14, 14, 17, 1, 2, 4, 8, 31, 14, 17, 1, 6, 1, 17, 14, 2, 6, 10, 18, 31, 2, 2,
            31, 16, 30, 1, 1, 17, 14, 6, 8, 16, 30, 17, 17, 14, 31, 1, 2, 4, 4, 8, 8, 14, 17, 17, 14, 17, 17, 14, 14, 17, 17, 15, 1, 2, 12
        };

        private readonly GameObject _root;
        private readonly Texture2D _texture;
        private readonly Material _material;
        private readonly Mesh _mesh;
        private readonly Color32[] _pixels = new Color32[Columns * Dot * Rows * Dot];
        private int _out = -1, _in = -1;

        /// <summary>Alto del cartel (m).</summary>
        public const float Height = Width * Rows / Columns;

        /// <summary>Crea el cartel (oculto).</summary>
        /// <param name="parent">Raíz de la escena.</param>
        public ChangeBoard(Transform parent)
        {
            _root = new GameObject("CartelDeCambios");
            _root.transform.SetParent(parent, false);
            var box = new GameObject("Caja");
            box.transform.SetParent(_root.transform, false);
            box.transform.localScale = new Vector3(Width + Rim, Height + Rim, Thick);
            box.AddComponent<MeshFilter>().sharedMesh = MeshKit.Box;
            box.AddComponent<MeshRenderer>().sharedMaterial = Materials.Get(Case);
            _texture = new Texture2D(Columns * Dot, Rows * Dot, TextureFormat.RGBA32, false) { name = "Cambios", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            _material = Materials.CreateTextured(_texture, Color.white);
            if (_material != null)
            {
                float x = Width * 0.5f, y = Height * 0.5f, z = Thick * 0.5f + Lift;
                _mesh = new Mesh { name = "Cartel" };
                _mesh.SetVertices(new List<Vector3> { new Vector3(-x, -y, z), new Vector3(-x, y, z), new Vector3(x, y, z), new Vector3(x, -y, z) });
                _mesh.SetNormals(new List<Vector3> { Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward });
                _mesh.SetUVs(0, new List<Vector2> { new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0f) }); // se lee desde adelante: el rojo, a la izquierda del que mira
                _mesh.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
                var face = new GameObject("Luces");
                face.transform.SetParent(_root.transform, false);
                face.AddComponent<MeshFilter>().sharedMesh = _mesh;
                face.AddComponent<MeshRenderer>().sharedMaterial = _material;
            }

            _root.SetActive(false);
        }

        /// <summary>Lo coloca y pone los números.</summary>
        /// <param name="at">Centro.</param>
        /// <param name="turn">Orientación (el frente, hacia adelante).</param>
        /// <param name="scale">Tamaño (1 = real).</param>
        /// <param name="leaving">Dorsal del que sale (0: ninguno).</param>
        /// <param name="entering">Dorsal del que entra.</param>
        public void Show(Vector3 at, Quaternion turn, float scale, int leaving, int entering)
        {
            _root.SetActive(true);
            _root.transform.localPosition = at;
            _root.transform.localRotation = turn;
            _root.transform.localScale = Vector3.one * scale;
            if (leaving != _out || entering != _in)
            {
                _out = leaving;
                _in = entering;
                Draw();
            }
        }

        /// <summary>Lo guarda.</summary>
        public void Hide() => _root.SetActive(false);

        private void Draw()
        {
            for (int row = 0; row < Rows; row++)
            {
                for (int column = 0; column < Columns; column++)
                {
                    bool left = column < HalfColumns;
                    int local = left ? column - 1 : column - HalfColumns;
                    bool on = Lit(left ? _out : _in, local, Rows - 2 - row);
                    Light(column, row, on ? left ? Red : Green : Off);
                }
            }

            _texture.SetPixels32(_pixels);
            _texture.Apply(false, false);
        }

        /// <summary>La luz de una columna y un renglón (desde arriba) de un número de dos cifras está prendida.</summary>
        private static bool Lit(int number, int column, int line)
        {
            if (number <= 0 || column < 0 || line < 0 || line >= DigitHeight || column >= Digits * (DigitWidth + 1) || column % (DigitWidth + 1) == DigitWidth)
            {
                return false;
            }

            int shown = Mathf.Min(number, MaxNumber), place = column / (DigitWidth + 1);
            if (shown < 10 && place == 0)
            {
                return false;
            }

            int digit = place == 0 ? shown / 10 : shown % 10;
            return (Font[digit * DigitHeight + line] >> (DigitWidth - 1 - column % (DigitWidth + 1)) & 1) == 1;
        }

        /// <summary>Una luz redonda.</summary>
        private void Light(int column, int row, Color32 color)
        {
            const float middle = (Dot - 1) * 0.5f, radius = Dot * 0.46f;
            for (int y = 0; y < Dot; y++)
            {
                for (int x = 0; x < Dot; x++)
                {
                    float far = (x - middle) * (x - middle) + (y - middle) * (y - middle);
                    _pixels[(row * Dot + y) * Columns * Dot + column * Dot + x] = far <= radius * radius ? color : Back;
                }
            }
        }

        /// <summary>Libera la textura, el material y la malla.</summary>
        public void Destroy()
        {
            Object.Destroy(_texture);
            if (_material != null)
            {
                Object.Destroy(_material);
                Object.Destroy(_mesh);
            }
        }
    }
}

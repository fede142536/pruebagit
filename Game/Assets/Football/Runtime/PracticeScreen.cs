using System.Collections.Generic;
using Football.Core.MatchCore;
using UnityEngine;

namespace Football.Game
{
    /// <summary>Entrenamiento: elegir el ejercicio (práctica libre, tiros libres o penales). Se juega con tu equipo de los amistosos contra el arquero del rival elegido.</summary>
    public sealed class PracticeScreen : MenuScreenBase
    {
        private static readonly PracticeDrill[] Drills = { PracticeDrill.Free, PracticeDrill.FreeKicks, PracticeDrill.Penalties };
        private static readonly string[] Keys = { "practice.free", "practice.freekicks", "practice.penalties" };
        private static readonly TileIconKind[] Icons = { TileIconKind.Ball, TileIconKind.Person, TileIconKind.Goal };
        private const float TileWidth = 540f, TileHeight = 420f, TileGap = 24f, GridTop = 800f;

        private readonly TileGrid _grid;
        private readonly UiButton _back;

        /// <summary>Se pidió volver al menú principal.</summary>
        public bool BackRequested { get; private set; }

        /// <summary>Ejercicio elegido en este fotograma, o null.</summary>
        public PracticeDrill? Choice { get; private set; }

        /// <summary>Crea la pantalla (oculta).</summary>
        /// <param name="parent">Objeto padre.</param>
        /// <param name="pointers">Entrada.</param>
        public PracticeScreen(Transform parent, PointerInput pointers) : base(parent, pointers, "EntrenamientoUI")
        {
            Title(Locale.Get("menu.practice"), Locale.Get("practice.subtitle"));
            float width = Drills.Length * TileWidth + (Drills.Length - 1) * TileGap;
            _grid = new TileGrid(Root, "Ejercicios", Drills.Length, Drills.Length, new Vector2(960f - width * 0.5f, GridTop), new Vector2(TileWidth, TileHeight), TileGap);
            var tiles = new List<TileSpec>(Drills.Length);
            for (int i = 0; i < Drills.Length; i++)
            {
                tiles.Add(new TileSpec
                {
                    Title = Locale.Get(Keys[i]), Subtitle = Locale.Get(Keys[i] + ".desc"), Badge = Locale.Get("menu.play"), Icon = Icons[i], Enabled = true, Tint = UiTheme.MosaicColor(i)
                });
            }

            _grid.SetTiles(tiles);
            _back = UiKit.Button(Root, "Atras", new Vector2(960f, 120f), new Vector2(300f, 76f), Locale.Get("common.back"), 32, UiTheme.Button);
        }

        /// <inheritdoc />
        public override void Show()
        {
            BackRequested = false;
            Choice = null;
            base.Show();
        }

        /// <summary>Procesa los toques del fotograma.</summary>
        public void Update()
        {
            BackRequested = BackKey;
            Choice = null;
            int n = Taps(out Vector2[] taps);
            for (int t = 0; t < n; t++)
            {
                int hit = _grid.Hit(taps[t]);
                if (hit >= 0)
                {
                    _grid.Select(hit);
                    Choice = Drills[hit];
                }
                else if (_back.Contains(taps[t]))
                {
                    BackRequested = true;
                }
            }
        }
    }
}

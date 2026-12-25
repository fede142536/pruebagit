using Football.Core.Domain;
using UnityEngine;

namespace Football.Game
{
    /// <summary>
    /// Retratos de los DT para elegir: el mismo cuerpo, la misma cara y el mismo traje que después se ven en la cancha, fotografiados una vez con <see cref="StudioPhoto"/>.
    /// Se saca uno por cuadro, así la pantalla abre sin tirones.
    /// </summary>
    public sealed class ManagerPortraits
    {
        private const int Size = 224, FirstSlot = 2;
        private const float Tall = 0.5f, HeadTop = 1.86f, Turn = 180f, TurnSpread = 16f;

        private readonly StudioPhoto[] _photos = new StudioPhoto[ManagerLooks.Count];
        private readonly bool[] _wanted = new bool[ManagerLooks.Count];

        /// <summary>Los retratos, compartidos por todas las pantallas que los muestran.</summary>
        public static ManagerPortraits Shared { get; } = new ManagerPortraits();

        /// <summary>Retrato de un avatar. Si todavía no se sacó, queda pedido y mientras tanto es null.</summary>
        /// <param name="avatar">Avatar.</param>
        /// <returns>La imagen, cuadrada y con fondo transparente.</returns>
        public Texture Of(int avatar)
        {
            avatar = ManagerLooks.Wrap(avatar);
            _wanted[avatar] = Materials.PlayerShaderAvailable;
            return _photos[avatar]?.Texture;
        }

        /// <summary>Se llama una vez por cuadro con una pantalla que los muestre: saca uno de los pedidos.</summary>
        /// <returns>Verdadero si hay una imagen nueva que poner.</returns>
        public bool Tick()
        {
            bool changed = false, shot = false;
            for (int i = 0; i < _photos.Length; i++)
            {
                if (_photos[i] != null)
                {
                    changed |= _photos[i].Tick();
                }
                else if (_wanted[i] && !shot)
                {
                    int avatar = i;
                    _photos[i] = new StudioPhoto("DT" + i, FirstSlot + i, Size, Size, Tall, photo => Arrange(photo, avatar));
                    changed = shot = true;
                }
            }

            return changed;
        }

        private static void Arrange(StudioPhoto photo, int avatar)
        {
            var baker = new FigureBaker();
            FigurePose pose = FanPoses.Standing(avatar % 2 == 0 ? 1f : -1f);
            pose.Head = new Vector3(2f, 0f, avatar % 3 - 1f);
            float yaw = Turn + (avatar % 2 == 0 ? TurnSpread : -TurnSpread);
            pose.Head.y = Turn - yaw; // el cuerpo un poco de costado y la cara a la cámara
            ManagerOutfit outfit = avatar % 2 == 0 ? ManagerOutfit.Suit : ManagerOutfit.Tracksuit;
            baker.Add(SkinnedBodyGeometry.Build(PlayerModel.SpecOf(ManagerLooks.Look(avatar, outfit, null))), pose, new Vector3(Tall * 0.5f, Tall - HeadTop, 0f), yaw, 1f);
            baker.Attach("Retrato", photo.Set, photo.Meshes, false);
        }
    }
}

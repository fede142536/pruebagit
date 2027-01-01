using Football.Core.MatchCore;
using UnityEngine;

namespace Football.Game
{
    public sealed partial class PlayerModel
    {
        private const float StrikeWind = 0.35f, StrikeRecovery = 0.42f;
        public KickPresentation Strike { get; set; }
        public float StrikeTime { get; set; }
        public float CardAppealTime { get; set; } = -1f;
        internal float WallJump { get; set; }

        private void PoseWallJump()
        {
            FigurePose pose = FanPoses.Standing(0f);
            pose.Trunk = new Vector3(10f, 0f, 0f);
            pose.Head = new Vector3(-7f, 0f, 0f);
            pose.HandL = new Vector3(-0.09f, 0.99f, 0.17f);
            pose.HandR = new Vector3(0.08f, 1.22f, 0.17f);
            pose.FootL = new Vector3(0f, 0.06f, 0f);
            pose.FootR = new Vector3(0f, 0.06f, -0.025f);
            ApplyFigure(pose, Mathf.SmoothStep(0f, 1f, WallJump / 0.16f), false);
        }

        private bool HasStrikePose(PlayerAction action) => Strike.Foot != 0
            && (action == PlayerAction.Shoot || Strike.Restart == RestartKind.FreeKick || Strike.Restart == RestartKind.Penalty || Strike.Surface != 0 || Strike.Effect != ShotEffect.Natural)
            && (action == PlayerAction.Kick || action == PlayerAction.Shoot || action == PlayerAction.Pass)
            && StrikeTime >= -StrikeWind && StrikeTime < StrikeRecovery;

        private void PoseTheStrike()
        {
            float time = StrikeTime;
            float wind = Mathf.SmoothStep(0f, 1f, (time + StrikeWind) / 0.14f) * Mathf.SmoothStep(1f, 0f, (time + 0.16f) / 0.16f);
            float plant = Mathf.SmoothStep(0f, 1f, (time + 0.20f) / 0.18f) * Mathf.SmoothStep(1f, 0f, (time - 0.055f) / 0.24f);
            float swing = Mathf.SmoothStep(0f, 1f, (time + 0.17f) / 0.3f) * Mathf.SmoothStep(1f, 0f, (time - 0.14f) / 0.28f);
            float mix = Mathf.SmoothStep(0f, 1f, (time + StrikeWind) / 0.12f) * Mathf.SmoothStep(1f, 0f, (time - 0.19f) / 0.20f);
            float side = Strike.Foot;
            bool inside = Strike.Surface > 0, outside = Strike.Surface < 0;
            bool penalty = Strike.Restart == RestartKind.Penalty;
            bool free = Strike.Restart == RestartKind.FreeKick;
            float curveMix = Mathf.Clamp01(Strike.CurveStrength);
            float angle = inside ? Mathf.Lerp(28f, 53f, curveMix) : outside ? Mathf.Lerp(-16f, -29f, curveMix) : 12f;
            float rotation = angle * (0.7f + 0.3f * plant);
            float across = Mathf.Lerp(-0.12f, inside ? -0.27f : outside ? -0.05f : -0.12f, curveMix);
            Vector3 ball = Root.InverseTransformPoint(new Vector3(Strike.Ball.X, Strike.Ball.Z, Strike.Ball.Y));

            // La posición del botín en el contacto depende del costado que toca la pelota.
            // El pie de apoyo se queda a un lado mientras la pierna hábil pasa de atrás hacia delante.
            var strikeBone = side > 0 ? BodyBone.AnkleR : BodyBone.AnkleL;
            var standBone = side > 0 ? BodyBone.AnkleL : BodyBone.AnkleR;
            Vector3 boot = SkinnedBodyGeometry.BindPositions[(int)strikeBone];
            Vector3 support = SkinnedBodyGeometry.BindPositions[(int)standBone];
            float bootX = Mathf.Clamp(ball.x + side * (inside ? 0.075f : outside ? -0.065f : 0f), -0.33f, 0.33f);
            float bootZ = Mathf.Clamp(ball.z - (inside ? 0.085f : 0.15f), 0.03f, 0.56f);
            float bootY = Mathf.Clamp(ball.y, boot.y * 0.82f, boot.y + 0.32f);
            Vector3 at = new Vector3(bootX, bootY, bootZ);
            Vector3 back = new Vector3(side * (inside ? 0.22f : 0.13f), boot.y + 0.29f, penalty ? -0.35f : -0.45f);
            float through = Strike.Effect == ShotEffect.Knuckle ? 0.48f : 1f;
            float rise = Strike.Effect == ShotEffect.Dip ? 0.34f : Strike.Effect == ShotEffect.Float ? 0.21f : outside ? 0.14f : 0.29f;
            Vector3 finish = new Vector3(bootX + side * across * through, bootY + rise * through, bootZ + (inside ? 0.23f : 0.31f) * through);
            Vector3 foot = time < 0f ? Vector3.Lerp(at, back, wind) : Vector3.Lerp(at, finish, Mathf.SmoothStep(0f, 1f, time / 0.15f));
            float plantWidth = Mathf.Clamp((free ? 0.30f : 0.25f) - side * ball.x, 0.10f, 0.38f);
            Vector3 grounded = new Vector3(-side * plantWidth, support.y,
                Mathf.Clamp(ball.z - 0.22f, -0.18f, 0.32f));

            FigurePose pose = FanPoses.Standing(0f);
            // El apoyo lleva el peso también en la trivela: primero se abre la cadera,
            // después el pecho gira con el remate mientras la cabeza sigue la pelota.
            float transfer = Mathf.Min(0.125f, plantWidth * 0.52f) * plant;
            float release = Mathf.SmoothStep(0f, 1f, time / 0.17f)
                * Mathf.SmoothStep(1f, 0f, (time - 0.21f) / 0.21f);
            pose.Hips = new Vector3(-side * transfer, -0.09f * plant, -0.045f * wind + 0.045f * release);
            pose.HipsTurn = new Vector3(-3f * wind, side * ((inside ? 18f : 11f) * plant + 10f * wind - 24f * release),
                side * 4f * plant);
            pose.Trunk = new Vector3((penalty ? 9f : 7f) * plant - 6f * wind + 8f * release,
                side * (8f * plant + 8f * wind - 11f * release), side * ((outside ? 12f : 9f) * plant + 3f * release));
            pose.Head = new Vector3(12f + 9f * plant - 17f * release, -side * (13f * plant + 6f * wind - 12f * release),
                -side * 5f * plant);

            Vector3 swingHand = new Vector3(side * (0.28f + 0.09f * wind), 1.16f + 0.12f * wind, -0.25f * wind + 0.20f * swing);
            Vector3 balanceHand = new Vector3(-side * (0.35f + (free ? 0.23f : 0.17f) * plant), 1.21f + 0.18f * plant, 0.22f * wind - 0.12f * swing);
            pose.HandL = side > 0 ? balanceHand : swingHand;
            pose.HandR = side > 0 ? swingHand : balanceHand;
            pose.ElbowL = new Vector3(-0.66f, -0.65f, -0.42f);
            pose.ElbowR = new Vector3(0.66f, -0.65f, -0.42f);

            Vector3 kickKnee = new Vector3(side * Mathf.Tan(rotation * Mathf.Deg2Rad), 0f, 1f);
            Vector3 standKnee = new Vector3(-side * 0.12f, 0f, 1f);
            pose.FootL = side > 0 ? grounded - support : foot - boot;
            pose.FootR = side > 0 ? foot - boot : grounded - support;
            pose.KneeL = side > 0 ? standKnee : kickKnee;
            pose.KneeR = side > 0 ? kickKnee : standKnee;
            float toe = 30f * wind + (inside ? 5f : outside ? 18f : 11f) * plant + 11f * swing;
            pose.HeelL = side < 0 ? toe : 0f;
            pose.HeelR = side > 0 ? toe : 0f;
            ApplyFigure(pose, mix, false);
        }

        private void PoseTheAppeal(float lookYaw, float lookPitch)
        {
            bool card = CardAppealTime >= 0f;
            float time = card ? CardAppealTime : _actionTime;
            bool right = (_personality & 1) == 0;
            float speak = Mathf.SmoothStep(0f, 1f, (time - 0.12f) / 0.25f);
            float accent = Mathf.Sin(Mathf.PI * Mathf.Clamp01((time - 0.35f) / 0.49f));
            float insist = Mathf.Sin(Mathf.PI * Mathf.Clamp01((time - 0.91f) / 0.62f)) * (card ? 1f : 0.42f);
            float settle = Mathf.SmoothStep(0f, 1f, (time - (card ? 1.8f : 1.32f)) / 0.52f);
            float raised = (0.76f * speak + accent * 0.24f) * (1f - settle);
            float side = right ? 1f : -1f;

            FigurePose pose = FanPoses.Standing(0f);
            pose.Trunk = new Vector3(-6f * speak + 14f * accent + 8f * insist, -side * (9f * accent + 5f * insist), side * 5f * raised);
            pose.Head = new Vector3(-lookPitch - 7f * accent + 9f * insist,
                Mathf.Clamp(lookYaw, -45f, 45f) + 11f * side * (accent - insist), -side * (5f * raised - 3f * settle));

            // Una mano pregunta, la otra llega más tarde y baja antes. La palma acompaña al antebrazo.
            var leading = new Vector3(side * (0.24f + 0.19f * raised), 0.98f + 0.40f * raised + 0.12f * insist, 0.08f + 0.30f * raised);
            var other = new Vector3(-side * (0.23f + 0.16f * accent), 0.96f + 0.22f * accent + 0.09f * insist, 0.06f + 0.21f * accent);
            pose.HandL = right ? other : leading;
            pose.HandR = right ? leading : other;
            pose.ElbowL = new Vector3(-0.62f, -0.85f, -0.3f);
            pose.ElbowR = new Vector3(0.62f, -0.85f, -0.3f);
            pose.WristL = new Vector3(2f, 0f, -34f * (right ? accent : raised));
            pose.WristR = new Vector3(2f, 0f, 34f * (right ? raised : accent));
            ApplyFigure(pose, Mathf.SmoothStep(0f, 1f, time / 0.18f) * (1f - 0.87f * settle), true);
        }
    }
}

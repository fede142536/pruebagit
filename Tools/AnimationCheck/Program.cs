// Usa solo los cálculos de la DLL web, sin abrir una ventana ni invocar al navegador.
using System;
using Football.Game;
using Football.Core.MatchCore;
using UnityEngine;

#pragma warning disable CA1416 // El ensamblado es para navegador. Los cálculos de pose son C# puro.

var local = new Quaternion[SkinnedBodyGeometry.BoneCount];
var global = new Quaternion[local.Length];
var position = new Vector3[local.Length];
int count = 0;

static void Require(bool condition, string reason)
{
    if (!condition) throw new InvalidOperationException(reason);
}

void CheckPose(FigurePose pose)
{
    FigureSolver.Solve(pose, local, global, position);
    count++;
    for (int i = 0; i < local.Length; i++)
    {
        Quaternion q = local[i];
        float lengthSquared = q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w;
        Require(MathF.Abs(lengthSquared - 1f) < 0.002f && float.IsFinite(position[i].sqrMagnitude),
            $"Pose {count}, hueso {i} fuera de rango");
    }
}

// Sin salto de posición al pasar del vuelo al apoyo.
float contact = PartyPoses.LeapAir;
Require(MathF.Abs(PartyPoses.Leap(contact - 0.00001f).Hips.y - PartyPoses.Leap(contact).Hips.y) < 0.001f,
    "La cadera se desplaza de golpe al aterrizar");
Require(PartyPoses.Leap(contact + 0.1f).Hips.y < PartyPoses.Leap(contact).Hips.y,
    "Falta amortiguar la caída");
Require(EntrancePoses.Greeting(EntrancePoses.BadgeSalute, 0f).HandR.y < 1.45f &&
    EntrancePoses.Greeting(EntrancePoses.BadgeSalute, 1f).HandR.y > 1.85f, "El saludo no va del escudo al puño alto");

var party = new CelebrationConfig();
foreach (int fps in new[] { 24, 30, 60, 120 })
{
    CelebrationPose last = CelebrationPoses.Get(PlayerAction.BadgeKiss, 0f, 0f, 0, false);
    for (int frame = 0; frame < fps * 3; frame++)
    {
        float t = (float)frame / fps;
        for (int kind = 0; kind < EntrancePoses.Greetings; kind++)
        {
            CheckPose(EntrancePoses.Greeting(kind, t));
        }

        CheckPose(PartyPoses.Leap(t - 0.4f));
        foreach (PlayerAction action in new[] { PlayerAction.ApplaudStand, PlayerAction.FistJump })
        {
            CheckPose(PartyPoses.Get(action, t, t, party));
            Require(position[(int)BodyBone.WristL].x < position[(int)BodyBone.WristR].x,
                $"Se cruzan las manos en {action} a {t:0.00}s");
        }
        CelebrationPose cheer = CelebrationPoses.Get(PlayerAction.ArmsUp, t, t, 0, false);
        Require(cheer.Lift >= -0.08f && cheer.Lift <= 0.261f, $"Salto fuera de rango a {fps} fps");
        CelebrationPose kiss = CelebrationPoses.Get(PlayerAction.BadgeKiss, t, t, 0, false);
        float armStep = MathF.Max(MathF.Abs(kiss.ArmL - last.ArmL), MathF.Abs(kiss.ArmR - last.ArmR));
        Require(armStep * fps < 640f, $"Cambio brusco de brazos a {fps} fps");
        last = kiss;
    }
}

Console.WriteLine($"{count} poses verificadas a 24, 30, 60 y 120 fps");

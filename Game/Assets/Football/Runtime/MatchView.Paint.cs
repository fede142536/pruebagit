using System;
using Football.Core.Data;
using UnityEngine;

namespace Football.Game
{
    /// <summary>
    /// Cómo se ve el mantenimiento del estadio (D-357): los colores elegidos para butacas, paredes y frentes, la pintura que se gasta y, en las tribunas donde se mira de pie,
    /// escalones pintados con paraavalanchas en lugar de butacas.
    /// </summary>
    public sealed partial class MatchView
    {
        private const float PaintLift = 0.03f, PaintDepthShare = 0.94f, BarrierHeight = 1.1f, BarrierBar = 0.09f, BarrierLength = 2.8f, BarrierSpacing = 6f, PatchFade = 1.7f, MostFade = 0.85f;
        private const int BarrierRows = 3, PatchEvery = 3;
        private static readonly Color Faded = new Color(0.6f, 0.59f, 0.56f), BarrierColor = new Color(0.5f, 0.52f, 0.55f);

        private int _standing;     // tribunas donde se mira de pie: un bit por StandSide
        private float _fade;       // cuánto se lavó la pintura (0 = nueva)

        private static StadiumTuning StandTuning => ViewTuning.Current.Stadium;

        /// <summary>Color de un texto de pintura.</summary>
        /// <param name="value">«Shirt», «Second» o «#RRGGBB».</param>
        /// <param name="kit">Colores del club.</param>
        /// <param name="fallback">Si no dice nada.</param>
        internal static Color Paint(string value, KitColors kit, Color fallback) =>
            value == "Shirt" ? kit.Shirt : value == "Second" ? kit.Secondary : ColorUtility.TryParseHtmlString(value, out Color c) ? c : fallback;

        private void ReadPaint()
        {
            _standing = StandPaint.StandingOf(_style, _look.Paint);
            float upkeep = _look.Paint?.Upkeep ?? 1f;
            _fade = Mathf.Clamp01(1f - upkeep / Mathf.Max(0.01f, StandTuning.FadeFrom)) * StandTuning.MostFade;
        }

        private bool Terrace(StandSide side) => !_classic && (_standing & 1 << (int)side) != 0;

        private static StandSide SideOf(CrowdEnd stand) => stand == CrowdEnd.Left ? StandSide.Left : stand == CrowdEnd.Right ? StandSide.Right : StandSide.Far;

        /// <summary>El color con el sol y la lluvia que le cayeron encima.</summary>
        private Color Worn(Color color, bool patch = false)
        {
            color = Color.Lerp(color, Faded, Mathf.Min(MostFade, _fade * (patch ? PatchFade : 1f)));
            color.a = 1f;
            return color;
        }

        /// <summary>Color de los frentes de las bandejas: los del club o los elegidos.</summary>
        private Color FrontColor(bool first)
        {
            StandPaint p = _look.Paint;
            return Worn(_classic || p == null ? first ? SeatKit.Shirt : SeatKit.Secondary : first ? Paint(p.Wall, SeatKit, SeatKit.Shirt) : Paint(p.Accent, SeatKit, SeatKit.Secondary));
        }

        // Color elegido en la carrera para uno de los dos colores de las butacas; si no eligió ninguno, el del estadio.
        private Color Chosen(int index, Color own)
        {
            StandPaint p = _look.Paint;
            return _classic || p == null ? own : Paint(index == 0 ? p.Seats : p.Accent, SeatKit, own);
        }

        /// <summary>
        /// Lo que va arriba de un escalón recto: butacas entre pasillos o, si se mira de pie, el escalón pintado entero y un paraavalanchas cada tanto.
        /// </summary>
        /// <param name="terrace">Se mira de pie.</param>
        /// <param name="k">Escalón.</param>
        /// <param name="sector">Primer sector.</param>
        /// <param name="off">Distancia al medio del escalón.</param>
        /// <param name="top">Altura.</param>
        /// <param name="length">Largo.</param>
        /// <param name="put">Recibe cada pieza: nombre, color, lugar a lo largo, altura, distancia, largo, alto y profundidad.</param>
        private void DressStep(bool terrace, int k, int sector, float off, float top, float length, Action<string, Color, float, float, float, float, float, float> put)
        {
            for (float a = -length * 0.5f; a < length * 0.5f - AisleWidth; a += AisleSpacing, sector++)
            {
                float width = Mathf.Min(AisleSpacing, length * 0.5f - a) - AisleWidth, at = a + (AisleWidth + width) * 0.5f;
                if (width <= 0f)
                {
                    continue;
                }

                if (!terrace)
                {
                    put("Asiento", SeatColor(k, sector), at, top + SeatThickness * 0.5f, off + StepDepth * SeatBackShift, width, SeatThickness, StepDepth * SeatDepthShare);
                    continue;
                }

                put("Asiento", SeatColor(k, sector), at, top + PaintLift * 0.5f, off, width, PaintLift, StepDepth * PaintDepthShare);
                if (k % BarrierRows != 1)
                {
                    continue;
                }

                for (float b = -width * 0.5f + BarrierSpacing * (k / BarrierRows % 2 == 0 ? 0.35f : 0.75f); b < width * 0.5f - BarrierLength * 0.5f; b += BarrierSpacing)
                {
                    float front = off - StepDepth * 0.4f;
                    put("Paraavalancha", BarrierColor, at + b, top + BarrierHeight, front, BarrierLength, BarrierBar, BarrierBar);
                    for (int post = -1; post <= 1; post += 2)
                    {
                        put("Paraavalancha", BarrierColor, at + b + post * BarrierLength * 0.42f, top + BarrierHeight * 0.5f, front, BarrierBar, BarrierHeight, BarrierBar);
                    }
                }
            }
        }

        /// <summary>Butacas o escalones pintados de la tribuna de este lado, sin tapar el paso de la manga.</summary>
        private void DressNearStep(int k, float halfW, float off, float top, float length)
        {
            if (_classic)
            {
                return;
            }

            float open = Materials.PlayerShaderAvailable && top < MangaClearance ? MangaOpening : 0f;
            DressStep(Terrace(StandSide.Near), k, 0, off, top, length, (name, color, at, y, far, wide, height, depth) =>
            {
                float from = at - wide * 0.5f, to = at + wide * 0.5f;
                void Piece(float a, float b)
                {
                    if (b > a)
                    {
                        StaticShape(name, MeshKit.Box, color, new Vector3((a + b) * 0.5f, y, -(halfW + far)), new Vector3(b - a, height, depth));
                    }
                }

                if (open <= 0f || to <= -open || from >= open)
                {
                    Piece(from, to);
                    return;
                }

                Piece(from, -open);
                Piece(open, to);
            });
        }
    }
}

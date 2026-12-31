using System.Collections.Generic;
using Football.Core.MatchCore;
using UnityEngine;
using UnityEngine.Rendering;

namespace Football.Game
{
    public sealed partial class MatchView
    {
        private const int BoardPixels = 192, BoardLines = 72;
        private const float ScreenWidth = 16f, ScreenHeight = 6f, ScreenFrame = 0.4f;
        private static readonly Color ScreenDark = new Color(0.025f, 0.055f, 0.11f);
        private static readonly Color ScreenFrameColor = new Color(0.07f, 0.07f, 0.09f);
        private static readonly Color ScreenAccent = new Color(0.54f, 0.84f, 1f);
        private static readonly Color GoalGold = new Color(1f, 0.81f, 0.26f);
        private readonly string _guestName;
        private readonly bool _europeanCrowd;
        private Material _screenMaterial;
        private Texture2D _screenTexture;
        private Color32[] _screenPixels;
        private (int Host, int Guest, int Minute, string Mode) _screenState;

        /// <summary>Las dos cabeceras comparten la imagen del marcador. Se actualiza al cambiar los datos.</summary>
        private void BuildBigScreens(float halfLength)
        {
            _screenTexture = new Texture2D(BoardPixels, BoardLines, TextureFormat.RGBA32, false)
            {
                name = "Marcador del estadio",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            _screenPixels = new Color32[BoardPixels * BoardLines];
            PaintScoreboard(0, 0, 0, "intro");
            _screenMaterial = Materials.CreateTextured(_screenTexture, Color.white);
            if (_screenMaterial == null)
            {
                Object.Destroy(_screenTexture);
                _screenTexture = null;
            }

            var points = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            for (int end = -1; end <= 1; end += 2)
            {
                CrowdEnd stand = end < 0 ? CrowdEnd.Left : CrowdEnd.Right;
                int steps = RowsOf(stand);
                float x = end * (halfLength + StandFront + steps * StepDepth + WallThickness + 0.5f);
                float bottom = StepTop(steps - 1) + (Roofed(stand) ? RoofClearance : WallExtraHeight) + 0.8f;
                float y = bottom + ScreenHeight * 0.5f;
                StaticShape("MarcoPantalla", MeshKit.Box, ScreenFrameColor, new Vector3(x, y, 0f),
                    new Vector3(0.5f, ScreenHeight + 2f * ScreenFrame, ScreenWidth + 2f * ScreenFrame));
                for (int leg = -1; leg <= 1; leg += 2)
                    StaticShape("PataPantalla", MeshKit.Box, ScreenFrameColor, new Vector3(x, bottom * 0.5f, leg * ScreenWidth * 0.4f),
                        new Vector3(0.5f, bottom, ScreenFrame));

                float face = x - end * 0.3f;
                float left = end * ScreenWidth * 0.5f;
                int first = points.Count;
                points.Add(new Vector3(face, bottom, left));
                points.Add(new Vector3(face, bottom + ScreenHeight, left));
                points.Add(new Vector3(face, bottom + ScreenHeight, -left));
                points.Add(new Vector3(face, bottom, -left));
                uvs.Add(new Vector2(0, 0));
                uvs.Add(new Vector2(0, 1));
                uvs.Add(new Vector2(1, 1));
                uvs.Add(new Vector2(1, 0));
                triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
            }

            var mesh = new Mesh { name = "Marcadores" };
            mesh.SetVertices(points);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            _meshes.Add(mesh);
            Transform board = Shape("Marcadores", mesh, ScreenDark, Vector3.zero, Vector3.one);
            if (_screenMaterial != null) board.GetComponent<MeshRenderer>().sharedMaterial = _screenMaterial;
        }

        private void UpdateBigScreens(MatchSnapshot snapshot)
        {
            if (_screenTexture == null) return;
            string mode = _teamIntro && !TeamIntroDone ? "intro" : snapshot.Phase == MatchPhase.GoalPause ? "goal" : "score";
            int host = _hostIsSecondTeam ? snapshot.AwayGoals : snapshot.HomeGoals;
            int guest = _hostIsSecondTeam ? snapshot.HomeGoals : snapshot.AwayGoals;
            int minute = mode == "intro" ? 0 : Mathf.FloorToInt(snapshot.Minute);
            if (_screenState.Host == host && _screenState.Guest == guest && _screenState.Minute == minute && _screenState.Mode == mode) return;
            PaintScoreboard(host, guest, minute, mode);
        }

        private void PaintScoreboard(int host, int guest, int minute, string mode)
        {
            _screenState = (host, guest, minute, mode);
            var art = new BannerArt(BoardPixels, BoardLines, ScreenDark);
            bool goal = mode == "goal";
            Color title = goal ? GoalGold : ScreenAccent;
            art.Fill(0, 0, BoardPixels, 2, title);
            art.Fill(0, BoardLines - 2, BoardPixels, 2, title);
            art.Fill(0, 22, BoardPixels, 27, new Color(0.055f, 0.11f, 0.19f));
            art.Shield(8, 26, 15, 21, HostKit);
            art.Shield(169, 26, 15, 21, _hostIsSecondTeam ? _homeKit : _awayKit);
            BoardText(art, _hostName, 49, 29, 1, Color.white, 48);
            BoardText(art, _guestName, 143, 29, 1, Color.white, 48);
            string middle = mode == "intro" ? "VS" : host + " - " + guest;
            BoardText(art, middle, 96, 27, 2, Color.white, 61);
            string header = goal ? Locale.Get("stadium.screen_goal") : Locale.Get(mode == "intro" ? "stadium.screen_welcome" : "stadium.screen_score");
            BoardText(art, header, 96, goal ? 5 : 9, goal ? 2 : 1, title, 184);
            BoardText(art, mode == "intro" ? _look.Name : minute + " MIN", 96, 56, 1, ScreenAccent, 184);
            art.CopyPixels(_screenPixels);
            _screenTexture.SetPixels32(_screenPixels);
            _screenTexture.Apply(false, false);
        }

        private static void BoardText(BannerArt art, string text, int centre, int top, int scale, Color color, int width)
        {
            string clean = BannerArt.Normalize(text).Trim();
            if (BannerArt.TextWidth(clean, scale) > width && scale > 1) scale = 1;
            while (BannerArt.TextWidth(clean, scale) > width)
                clean = clean.Substring(0, clean.Length - 1).TrimEnd();

            art.Text(clean, centre - BannerArt.TextWidth(clean, scale) / 2, top, scale, color, ScreenDark);
        }
    }
}

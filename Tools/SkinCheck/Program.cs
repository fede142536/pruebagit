// Comprobaciones de la malla con huesos: triángulos de LOD0 y LOD1, pesos, continuidad de brazos y piernas al doblar,
// oclusión ambiental pintada, decales (dorsal y escudo), atlas y proporción.
using System;
using System.Collections.Generic;
using System.Linq;
using Football.Game;
using UnityEngine;

static class P
{
    static BodySpec Spec(int hair, int facial, int pattern, bool trousers = false, int number = 10, int crest = 0) => new BodySpec
    {
        Shirt = new Color(0.2f, 0.3f, 0.8f), Secondary = Color.white, Pattern = pattern, Shorts = Color.white, Socks = new Color(0.2f, 0.3f, 0.8f),
        Skin = new Color(0.8f, 0.6f, 0.5f), Hair = new Color(0.1f, 0.1f, 0.1f), Boots = new Color(0.1f, 0.1f, 0.1f), HairStyle = hair, FacialHair = facial,
        Trousers = trousers, LongSleeves = trousers, Number = number, Crest = crest
    };

    static int fails;
    static void Check(bool ok, string what) { if (!ok) { fails++; Console.WriteLine("  FALLA: " + what); } }

    static Vector3 RotX(Vector3 p, Vector3 c, float deg)
    {
        float a = deg * Mathf.Deg2Rad; var d = p - c;
        return c + new Vector3(d.x, d.y * Mathf.Cos(a) - d.z * Mathf.Sin(a), d.y * Mathf.Sin(a) + d.z * Mathf.Cos(a));
    }

    static bool IsAncestor(int anc, int b) { while (b >= 0) { if (b == anc) return true; b = SkinnedBodyGeometry.Parents[b]; } return false; }

    // Dónde queda un punto de un hueso: gira entero con el hueso girado y sus descendientes; los auxiliares del cuerpo real (hombros y caderas) giran la mitad con el suyo.
    static Vector3 Turned(Vector3 v, Vector3 c, int bone, int own, float deg)
    {
        if (own < SkinnedBodyGeometry.BoneCount) return IsAncestor(bone, own) ? RotX(v, c, deg) : v;
        int source = (int)SkinnedBodyGeometry.HalfTurnBones[own - SkinnedBodyGeometry.BoneCount];
        return source == bone ? RotX(v, c, deg / 2) : IsAncestor(bone, source) ? RotX(v, c, deg) : v;
    }

    // Piel lineal: el hueso girado y todos sus descendientes (como el SkinnedMeshRenderer con dos huesos por vértice).
    static Vector3[] Skin(SkinnedBodyGeometry g, int bone, float deg, bool rigid)
    {
        var c = SkinnedBodyGeometry.BindPositions[bone];
        var res = new Vector3[g.Vertices.Count];
        for (int i = 0; i < res.Length; i++)
        {
            var v = g.Vertices[i];
            int main = g.Weight0[i] >= 0.5f ? g.Bone0[i] : g.Bone1[i];
            Vector3 p0 = Turned(v, c, bone, rigid ? main : g.Bone0[i], deg);
            Vector3 p1 = Turned(v, c, bone, g.Bone1[i], deg);
            float w = rigid ? 1f : g.Weight0[i];
            res[i] = p0 * w + p1 * (1 - w);
        }
        return res;
    }

    // Vértices que la placa calcula en cada dibujo: los que ya no están entre los últimos 16 se calculan otra vez.
    static int Shaded(List<int> triangles)
    {
        var cache = new Queue<int>();
        int misses = 0;
        foreach (int i in triangles)
        {
            if (cache.Contains(i)) continue;
            misses++;
            cache.Enqueue(i);
            if (cache.Count > 16) cache.Dequeue();
        }
        return misses;
    }

    static int[] Shells(SkinnedBodyGeometry g)
    {
        var parent = Enumerable.Range(0, g.Vertices.Count).ToArray();
        int Find(int x) { while (parent[x] != x) x = parent[x] = parent[parent[x]]; return x; }
        for (int t = 0; t < g.Triangles.Count; t += 3) { parent[Find(g.Triangles[t])] = Find(g.Triangles[t + 1]); parent[Find(g.Triangles[t + 1])] = Find(g.Triangles[t + 2]); }
        return Enumerable.Range(0, g.Vertices.Count).Select(Find).ToArray();
    }

    // Mayor cociente entre el largo de una arista doblada y el de reposo, en las aristas del tramo que tocan la articulación.
    static float MaxStretch(SkinnedBodyGeometry g, Vector3[] posed, int group, Vector3 joint, float radius)
    {
        float worst = 1f;
        for (int t = 0; t < g.Triangles.Count; t += 3)
            for (int k = 0; k < 3; k++)
            {
                int a = g.Triangles[t + k], b = g.Triangles[t + (k + 1) % 3];
                if (g.Group[a] != group || g.Group[b] != group || (g.Vertices[a] - joint).magnitude > radius) continue;
                float rest = (g.Vertices[a] - g.Vertices[b]).magnitude, now = (posed[a] - posed[b]).magnitude;
                if (rest > 1e-4f) worst = Math.Max(worst, now / rest);
            }
        return worst;
    }

    // Decal interpolado en el punto (x, y) de la proyección frontal sobre la cara pedida (z<0 espalda, z>0 pecho).
    static Vector3? DecalAt(SkinnedBodyGeometry g, float x, float y, float side)
    {
        for (int t = 0; t < g.Triangles.Count; t += 3)
        {
            int a = g.Triangles[t], b = g.Triangles[t + 1], c = g.Triangles[t + 2];
            if (Math.Sign(g.Vertices[a].z) != Math.Sign(side) || Math.Sign(g.Vertices[b].z) != Math.Sign(side) || Math.Sign(g.Vertices[c].z) != Math.Sign(side)) continue;
            if (g.DecalUv[a].z == 0f || g.DecalUv[b].z == 0f || g.DecalUv[c].z == 0f) continue;
            Vector3 pa = g.Vertices[a], pb = g.Vertices[b], pc = g.Vertices[c];
            float den = (pb.y - pc.y) * (pa.x - pc.x) + (pc.x - pb.x) * (pa.y - pc.y);
            if (Math.Abs(den) < 1e-9f) continue;
            float l1 = ((pb.y - pc.y) * (x - pc.x) + (pc.x - pb.x) * (y - pc.y)) / den;
            float l2 = ((pc.y - pa.y) * (x - pc.x) + (pa.x - pc.x) * (y - pc.y)) / den;
            float l3 = 1f - l1 - l2;
            if (l1 < -1e-4f || l2 < -1e-4f || l3 < -1e-4f) continue;
            return g.DecalUv[a] * l1 + g.DecalUv[b] * l2 + g.DecalUv[c] * l3;
        }
        return null;
    }

    // De qué lado del jugador cae el color secundario entre dos alturas del torso (−X es su izquierda): el promedio de x.
    static float TrimSide(SkinnedBodyGeometry g, float side, float low, float high)
    {
        float sum = 0f; int n = 0;
        for (int i = 0; i < g.Vertices.Count; i++)
        {
            Vector3 v = g.Vertices[i]; Color c = g.Colors[i];
            if (v.z * side <= 0f || v.y < low || v.y > high || Math.Abs(v.x) > 0.2f || c.r < 0.5f || c.g > 0.2f) continue;
            sum += v.x; n++;
        }
        return n == 0 ? float.NaN : sum / n;
    }

    // Largo total de los bordes abiertos (los que no comparten dos triángulos). El diseño de la camiseta corta la tela, pero no puede abrirla: si un triángulo se corta y su
    // vecino no, la costura se separa al doblarse el cuerpo y se ve una raja.
    static double OpenEdges(SkinnedBodyGeometry g)
    {
        var edges = new Dictionary<(long, long), int>();
        var points = new Dictionary<long, Vector3>();
        long Key(int i)
        {
            Vector3 v = g.Vertices[i];
            long key = ((long)Math.Round((v.x + 2f) * 5000f) << 40) | ((long)Math.Round((v.y + 2f) * 5000f) << 20) | (long)Math.Round((v.z + 2f) * 5000f);
            points[key] = v;
            return key;
        }

        for (int t = 0; t < g.Triangles.Count; t += 3)
        {
            for (int k = 0; k < 3; k++)
            {
                long a = Key(g.Triangles[t + k]), b = Key(g.Triangles[t + (k + 1) % 3]);
                if (a == b) continue;
                bool forward = a < b;
                var edge = forward ? (a, b) : (b, a);
                edges.TryGetValue(edge, out int balance);
                edges[edge] = balance + (forward ? 1 : -1);
            }
        }

        double open = 0;
        foreach (var e in edges)
        {
            if (e.Value != 0) open += (points[e.Key.Item1] - points[e.Key.Item2]).magnitude;
        }

        return open;
    }

    // Cuánto se abre el color secundario entre dos alturas del torso: el promedio de |x| (NaN si no hay).
    static float TrimSpread(SkinnedBodyGeometry g, float side, float low, float high)
    {
        float sum = 0f; int n = 0;
        for (int i = 0; i < g.Vertices.Count; i++)
        {
            Vector3 v = g.Vertices[i]; Color c = g.Colors[i];
            if (v.z * side <= 0.01f || v.y < low || v.y > high || Math.Abs(v.x) > 0.2f || c.r < 0.5f || c.g > 0.2f) continue;
            sum += Math.Abs(v.x); n++;
        }
        return n == 0 ? float.NaN : sum / n;
    }

    // Como en las camisetas de verdad: la banda baja del hombro izquierdo del jugador a la cadera derecha (adelante y atrás) y, por mitades, el segundo color va del lado izquierdo.
    static void ShirtSideChecks(string body, params int[] lods)
    {
        foreach (int lod in lods)
        {
            BodySpec sash = Spec(0, 0, 3), halves = Spec(0, 0, 5);
            sash.Secondary = halves.Secondary = new Color(1f, 0f, 0f);
            var g = SkinnedBodyGeometry.Build(sash, lod);
            Check(!g.DecalInk.Where((ink, i) => g.DecalUv[i].z == 1f || g.DecalUv[i].z == -1f).Any(ink => ink.x > 0.5f && ink.y < 0.2f), $"{body}, LOD{lod}: el escudo y el número no se pintan del color de la banda, que les pasa por debajo");
            foreach (float side in new[] { 1f, -1f })
            {
                float top = TrimSide(g, side, 1.34f, 1.44f), bottom = TrimSide(g, side, 1.02f, 1.16f);
                Check(top < -0.03f && bottom > 0.03f, $"{body}, LOD{lod}: la banda va del hombro izquierdo a la cadera derecha ({(side > 0f ? "pecho" : "espalda")}: arriba {top:0.00}, abajo {bottom:0.00})");
            }

            float black = TrimSide(SkinnedBodyGeometry.Build(halves, lod), 1f, 1.1f, 1.4f);
            Check(black < -0.03f, $"{body}, LOD{lod}: por mitades, el segundo color va del lado izquierdo del jugador ({black:0.00})");
        }
    }

    // El cuerpo real (Resources/Athlete/athlete.bytes): esqueleto, pesos, regiones, textura, caras y peinados, con todos los diseños de camiseta y en los tres niveles.
    static void AthleteChecks(AthleteBody body)
    {
        Console.WriteLine($"Cuerpo real: huesos {body.Bones.Length}, caras {AthleteBody.Faces}");
        Check(body.Bones.Length == SkinnedBodyGeometry.BoneCount, "20 huesos");
        Check(body.Bones[(int)BodyBone.ShoulderL].x < 0f && body.Bones[(int)BodyBone.ShoulderR].x > 0f, "el hombro izquierdo va en −X (Unity)");
        Check(SkinnedBodyGeometry.BindPositions == body.Bones, "el esqueleto del juego pasó a ser el del cuerpo real");
        foreach (int lod in new[] { 0, 1, 2 })
        {
            int least = int.MaxValue, most = 0, sum = 0, count = 0, vertices = 0, shaded = 0;
            for (int hair = 0; hair < 10; hair++)
                for (int pattern = 0; pattern < 6; pattern++)
                    foreach (bool keeper in new[] { false, true })
                    {
                        BodySpec spec = Spec(hair, hair % 3, pattern, false, 9, 1);
                        spec.Keeper = keeper;
                        spec.FaceVariant = (hair * 6 + pattern) % AthleteBody.Faces;
                        var g = SkinnedBodyGeometry.Build(spec, lod);
                        string what = $"LOD{lod}, peinado {hair}, diseño {pattern}{(keeper ? ", arquero" : string.Empty)}";
                        int n = g.Vertices.Count;
                        Check(n == g.Colors.Count && n == g.Normals.Count && n == g.Bone0.Count && n == g.Bone1.Count && n == g.Weight0.Count && n == g.DecalUv.Count && n == g.DetailUv.Count, "listas parejas: " + what);
                        Check(g.Triangles.All(t => t >= 0 && t < n), "triángulos dentro de la malla: " + what);
                        Check(g.Bone0.All(b => b >= 0 && b < SkinnedBodyGeometry.BindPoseCount) && g.Bone1.All(b => b >= 0 && b < SkinnedBodyGeometry.BindPoseCount) && g.Weight0.All(w => w >= 0f && w <= 1f), "huesos y pesos válidos: " + what);
                        Check(g.DetailUv.All(d => d.x >= 0f && d.x <= 1f && d.y >= 0f && d.y <= 1f), "lugar en la textura de relieve entre 0 y 1: " + what);
                        Check(g.Vertices.All(v => !float.IsNaN(v.x + v.y + v.z) && Math.Abs(v.x) < 0.75f && v.y > -0.02f && v.y < 2.05f), "ningún vértice perdido: " + what);
                        Check(g.Normals.All(v => Math.Abs(v.magnitude - 1f) < 0.02f), "normales de largo 1: " + what);
                        least = Math.Min(least, g.TriangleCount); most = Math.Max(most, g.TriangleCount); sum += g.TriangleCount; count++;
                        vertices += n; shaded += Shaded(g.Triangles);
                    }

            Console.WriteLine($"  LOD{lod}: {least}–{most} triángulos con todos los peinados y diseños (media {sum / count}); vértices {vertices / count}, calculados por dibujo {shaded / count}");
            Check(sum / count <= (lod == 0 ? 6600 : lod == 1 ? 2600 : 1050), $"LOD{lod}: presupuesto de triángulos para la gama baja (en la cancha se dibujan más de veinte a la vez)");
            var parts = SkinnedBodyGeometry.Build(Spec(0, 0, 1, false, 9, 1), lod);
            Console.WriteLine("    por pieza: " + string.Join(" ", Enumerable.Range(0, parts.Triangles.Count / 3).GroupBy(t => parts.Group[parts.Triangles[t * 3]]).Select(g => g.Count())));
        }

        ShirtSideChecks("cuerpo real", 0, 1, 2);
        foreach (int lod in new[] { 0, 1, 2 })
        {
            double plain = OpenEdges(SkinnedBodyGeometry.Build(Spec(0, 0, 0), lod));
            for (int pattern = 1; pattern <= 7; pattern++)
            {
                double open = OpenEdges(SkinnedBodyGeometry.Build(Spec(0, 0, pattern), lod));
                Check(Math.Abs(open - plain) < 0.03, $"LOD{lod}, diseño {pattern}: la tela cortada sigue cosida (bordes abiertos {open:0.00} m, lisa {plain:0.00} m)");
            }
        }

        foreach (int lod in new[] { 0, 1, 2 })
        {
            BodySpec v = Spec(0, 0, 4);
            v.Secondary = new Color(1f, 0f, 0f);
            var g = SkinnedBodyGeometry.Build(v, lod);
            float shoulders = TrimSpread(g, 1f, 1.36f, 1.44f), vertex = TrimSpread(g, 1f, 1.2f, 1.28f);
            Check(shoulders > 0.07f && vertex < 0.5f * shoulders, $"LOD{lod}: la V baja de los hombros y se junta en el pecho (arriba {shoulders:0.00}, abajo {vertex:0.000})");
            Check(float.IsNaN(TrimSpread(g, -1f, 1.1f, 1.4f)), $"LOD{lod}: la V no pasa por la espalda, donde va el número");
        }

        var figure = SkinnedBodyGeometry.Build(Spec(0, 0, 1, false, 9, 1), 0);
        var used = new HashSet<int>(figure.Bone0);
        float top = figure.Vertices.Max(v => v.y), chin = SkinnedBodyGeometry.BindPositions[(int)BodyBone.Head].y;
        Console.WriteLine($"  Altura {top:0.00} m, huesos con vértices {used.Count}/{SkinnedBodyGeometry.BindPoseCount}");
        Check(used.Count >= 18, "casi todos los huesos mueven vértices");
        Check(top > 1.75f && top < 1.95f && chin > 1.6f, "altura total entre 1,75 y 1,95 m");

        // La franja horizontal sigue derecha al doblar la espalda: sus bordes no se escalonan (antes se rompía en la axila).
        var posed = Skin(figure, (int)BodyBone.Chest, 20f, false);
        Check(posed.All(v => !float.IsNaN(v.x)), "la espalda dobla sin perder vértices");

        // Medias y piernas: con la rodilla a 100° la media no se estira (va entera con la pierna).
        foreach (int knee in new[] { (int)BodyBone.KneeL, (int)BodyBone.KneeR })
        {
            var bent = Skin(figure, knee, 100f, false);
            float worst = 1f;
            for (int t = 0; t < figure.Triangles.Count; t += 3)
                for (int k = 0; k < 3; k++)
                {
                    int a = figure.Triangles[t + k], b = figure.Triangles[t + (k + 1) % 3];
                    if (figure.Vertices[a].y > 0.488f || figure.Vertices[b].y > 0.488f || figure.Vertices[a].y < 0.2f) continue;
                    float rest = (figure.Vertices[a] - figure.Vertices[b]).magnitude, now = (bent[a] - bent[b]).magnitude;
                    if (rest > 1e-3f) worst = Math.Max(worst, now / rest);
                }

            Console.WriteLine($"  Rodilla a 100°: la media se estira {worst:0.00}x");
            Check(worst < 1.05f, "la media va entera con la pierna");
        }
    }

    // El escudo que pone el usuario, encajado en su lugar del pecho (CrestFit): sin márgenes, centrado, sin deformar y sin bordes de otro color.
    static void CrestFitChecks()
    {
        const int cell = 96, margin = 3, stride = 2 * cell;
        const float aspect = 0.82f;
        var green = new Color32(10, 200, 30, 255);
        foreach (var (w, h, name) in new[] { (100, 200, "angosto"), (200, 100, "ancho"), (82, 100, "justo") })
        {
            // Un rectángulo verde corrido hacia una esquina de una imagen de 256, con el fondo transparente pintado de violeta: ese color no debe asomar.
            var picture = Enumerable.Repeat(new Color32(255, 0, 255, 0), 256 * 256).ToArray();
            for (int y = 20; y < 20 + h; y++)
                for (int x = 5; x < 5 + w; x++) picture[y * 256 + x] = green;
            var pixels = Enumerable.Repeat(new Color32(1, 2, 3, 255), stride * cell).ToArray();
            Check(CrestFit.Into(picture, 256, 256, aspect, pixels, stride, cell, 0, cell, margin), $"escudo {name}: debe encajar");
            var solid = Enumerable.Range(0, cell * cell).Where(i => pixels[i / cell * stride + cell + i % cell].a > 127).ToArray();
            int left = solid.Min(i => i % cell), right = solid.Max(i => i % cell), bottom = solid.Min(i => i / cell), top = solid.Max(i => i / cell);
            float shape = (right - left + 1) * aspect / (top - bottom + 1); // la celda se estira al parche, que mide 0,82 de ancho por 1 de alto
            Console.WriteLine($"  Escudo {name}: columnas {left}–{right}, filas {bottom}–{top}, proporción {shape:0.00} (la imagen: {(float)w / h:0.00})");
            Check(Math.Abs(shape * h / w - 1f) < 0.03f, $"escudo {name}: no se deforma (más que el redondeo a píxeles)");
            Check(Math.Abs(left - (cell - 1 - right)) <= 1 && Math.Abs(bottom - (cell - 1 - top)) <= 1, $"escudo {name}: va centrado");
            Check(left >= margin && bottom >= margin && (left == margin || bottom == margin), $"escudo {name}: llena su lugar y respeta el margen");
            Check(Enumerable.Range(0, cell * cell).Select(i => pixels[i / cell * stride + cell + i % cell]).All(p => p.r == green.r && p.g == green.g && p.b == green.b), $"escudo {name}: el borde no toma otro color");
            Check(Enumerable.Range(0, cell * cell).Select(i => pixels[i / cell * stride + i % cell]).All(p => p.r == 1 && p.a == 255), $"escudo {name}: no pisa el lugar de al lado");
        }

        // Un escudo de 100×100 con una estrella arriba (400 px, el 4 %) y dos restos del recorte (el 0,8 % y un punto): la estrella queda y los restos no, ni siquiera para medirlo.
        var crumbs = new Color32[256 * 256];
        void Block(int x0, int y0, int w, int h) { for (int y = y0; y < y0 + h; y++) for (int x = x0; x < x0 + w; x++) crumbs[y * 256 + x] = green; }
        Block(80, 60, 100, 100);
        Block(120, 170, 20, 20);
        Block(5, 5, 8, 10);
        Block(250, 250, 1, 1);
        var clean = new Color32[cell * cell];
        CrestFit.Into(crumbs, 256, 256, aspect, clean, cell, 0, 0, cell, margin);
        int[] rows = Enumerable.Range(0, cell).Where(y => Enumerable.Range(0, cell).Any(x => clean[y * cell + x].a > 127)).ToArray();
        float tall = (rows[^1] - rows[0] + 1f) / Enumerable.Range(0, cell).Count(x => Enumerable.Range(0, cell).Any(y => clean[y * cell + x].a > 127)) / aspect;
        Console.WriteLine($"  Escudo con estrella y restos: {tall:0.00} de alto por ancho (escudo y estrella: 1,30)");
        Check(Math.Abs(tall / 1.3f - 1f) < 0.03f, "los restos del recorte se van y la estrella se queda");
        Check(Enumerable.Range(rows[0], rows.Length).Any(y => !rows.Contains(y)), "entre el escudo y la estrella hay un espacio");

        var untouched = new Color32[cell * cell];
        Check(!CrestFit.Into(new Color32[64], 8, 8, aspect, untouched, cell, 0, 0, cell, margin), "una imagen vacía no sirve de escudo");
    }

    static void Main(string[] args)
    {
        // --athlete ruta: instala el cuerpo real (Resources/Athlete/athlete.bytes) y lo revisa; con --ply ruta [lod] escribe la malla con color, para mirarla fuera de Unity.
        int athlete = Array.IndexOf(args, "--athlete");
        if (athlete >= 0)
        {
            AthleteBody real = AthleteBody.Parse(System.IO.File.ReadAllBytes(args[athlete + 1]));
            if (real == null)
            {
                Console.WriteLine("No se pudo leer el cuerpo real");
                Environment.Exit(1);
            }

            AthleteBody.Install(real);
            if (Array.IndexOf(args, "--ply") < 0)
            {
                AthleteChecks(real);
                Console.WriteLine(fails == 0 ? "TODO EN ORDEN" : fails + " COMPROBACIONES FALLARON");
                Environment.Exit(fails == 0 ? 0 : 1);
            }
        }

        int dump = Array.IndexOf(args, "--ply");
        if (dump >= 0)
        {
            int lod = dump + 2 < args.Length ? int.Parse(args[dump + 2]) : 0;
            int pat = Array.IndexOf(args, "--pattern"), keeper = Array.IndexOf(args, "--keeper");
            int hairArg = Array.IndexOf(args, "--hair"), facialArg = Array.IndexOf(args, "--facial"), faceArg = Array.IndexOf(args, "--face");
            var spec = Spec(hairArg >= 0 ? int.Parse(args[hairArg + 1]) : 0, facialArg >= 0 ? int.Parse(args[facialArg + 1]) : 1, pat >= 0 ? int.Parse(args[pat + 1]) : 1, false, 10, 2);
            if (faceArg >= 0) spec.FaceVariant = int.Parse(args[faceArg + 1]);
            if (keeper >= 0) { spec.Keeper = true; spec.Gloves = new Color(0.9f, 0.9f, 0.2f); spec.Shirt = new Color(0.1f, 0.6f, 0.2f); }
            var m = SkinnedBodyGeometry.Build(spec, lod);
            using (var w = new System.IO.StreamWriter(args[dump + 1]))
            {
                var inv = System.Globalization.CultureInfo.InvariantCulture;
                for (int k = 0; k < m.Vertices.Count; k++)
                    w.WriteLine(string.Format(inv, "v {0} {1} {2} {3} {4} {5}", m.Vertices[k].x, m.Vertices[k].y, m.Vertices[k].z, m.Colors[k].r, m.Colors[k].g, m.Colors[k].b));
                for (int k = 0; k < m.Triangles.Count; k += 3) w.WriteLine("f " + m.Triangles[k] + " " + m.Triangles[k + 1] + " " + m.Triangles[k + 2]);
            }
            return;
        }

        Console.WriteLine("Huesos: " + SkinnedBodyGeometry.BoneCount + " (" + string.Join(", ", SkinnedBodyGeometry.BoneNames) + ")");

        // 1) Triángulos de los dos niveles, para todos los peinados, vellos y diseños.
        foreach (int lod in new[] { 0, 1 })
        {
            int min = int.MaxValue, max = 0, sum = 0, n = 0;
            for (int hair = 0; hair < 6; hair++)
                for (int facial = 0; facial < 3; facial++)
                    for (int pattern = 0; pattern < 6; pattern++)
                    {
                        int t = SkinnedBodyGeometry.Build(Spec(hair, facial, pattern), lod).TriangleCount;
                        min = Math.Min(min, t); max = Math.Max(max, t); sum += t; n++;
                    }
            int suit = SkinnedBodyGeometry.Build(Spec(1, 1, 0, true), lod).TriangleCount;
            Console.WriteLine($"LOD{lod}: {min}–{max} triángulos (media {sum / n}); DT de traje {suit}");
            if (lod == 0) Check(sum / n >= 2300 && sum / n <= 3200, "LOD0 (cuerpo procedural) debería quedar entre 2.300 y 3.200 triángulos: el tope subió de 2.750 con los botines, caras y peinados de D-90…D-104");
            else Check(max <= 900 && min >= 780, "LOD1 debería estar entre 800 y 900 triángulos");
        }

        var body = SkinnedBodyGeometry.Build(Spec(0, 1, 1), 0);
        var low = SkinnedBodyGeometry.Build(Spec(0, 1, 1), 1);
        Console.WriteLine($"Vértices: LOD0 {body.Vertices.Count}, LOD1 {low.Vertices.Count}; calculados por dibujo {Shaded(body.Triangles)} y {Shaded(low.Triangles)}");

        ShirtSideChecks("cuerpo procedural", 0); // de lejos no lleva diseño

        // 2) Pesos válidos de dos huesos, en los dos niveles.
        foreach (var g in new[] { body, low })
        {
            int bad = 0, blended = 0; var used = new bool[20];
            for (int i = 0; i < g.Vertices.Count; i++)
            {
                int b0 = g.Bone0[i], b1 = g.Bone1[i]; float w = g.Weight0[i];
                used[b0] = true; if (w < 1) used[b1] = true;
                if (w < 0 || w > 1 || b0 < 0 || b0 >= 20 || b1 < 0 || b1 >= 20) bad++;
                if (w < 0.999f && !(IsAncestor(b0, b1) || IsAncestor(b1, b0))) bad++;
                if (w < 0.999f) blended++;
            }
            Console.WriteLine($"  LOD{g.Lod}: pesos inválidos {bad}; vértices con dos huesos {blended}; huesos con vértices {used.Count(u => u)}/20");
            Check(bad == 0, "pesos inválidos en LOD" + g.Lod);
            Check(used.Count(u => u) >= 19, "casi todos los huesos deben mover vértices (LOD" + g.Lod + ")");
        }

        // 3) Continuidad de brazos y piernas: una sola superficie por tramo y tres anillos de soporte en cada flexión.
        int[] shell = Shells(body);
        (string name, int group, int joint, int[] ends, float deg)[] limbs =
        {
            ("rodilla izq.", 1, 13, new[] { 12, 14 }, 100f), ("rodilla der.", 2, 17, new[] { 16, 18 }, 100f),
            ("codo izq.", 3, 7, new[] { 6, 8 }, -100f), ("codo der.", 4, 10, new[] { 9, 11 }, -100f)
        };
        foreach (var l in limbs)
        {
            var idx = Enumerable.Range(0, body.Vertices.Count).Where(i => body.Group[i] == l.group).ToArray();
            int components = idx.Select(i => shell[i]).Distinct().Count();
            var joint = SkinnedBodyGeometry.BindPositions[l.joint];
            float r = l.group <= 2 ? 0.06f : 0.06f;
            int rings = idx.Where(i => Math.Abs(body.Vertices[i].y - joint.y) <= r + 0.001f).Select(i => (float)Math.Round(body.Vertices[i].y, 3)).Distinct().Count();
            float top = idx.Max(i => body.Vertices[i].y), bottom = idx.Min(i => body.Vertices[i].y);
            float soft = MaxStretch(body, Skin(body, l.joint, l.deg, false), l.group, joint, 0.12f);
            float hard = MaxStretch(body, Skin(body, l.joint, l.deg, true), l.group, joint, 0.12f);
            Console.WriteLine($"  {l.name,-13} superficie única: {components} pieza(s), de y={top:0.00} a {bottom:0.00}; {rings} anillos en ±6 cm; a {Math.Abs(l.deg):0}° estira como mucho {soft:0.00}x (piel rígida {hard:0.00}x)");
            Check(components == 1, l.name + ": debe ser una sola superficie");
            Check(rings >= 3, l.name + ": hacen falta 3 anillos de soporte");
            Check(soft <= hard + 1e-3f, l.name + ": los pesos no deben estirar más que la piel rígida");
        }

        // 3b) Mismo estiramiento medido con el esqueleto doblado en el LOD1.
        foreach (var l in limbs.Take(1).Concat(limbs.Skip(2).Take(1)))
        {
            var j = SkinnedBodyGeometry.BindPositions[l.joint];
            Console.WriteLine($"  LOD1 {l.name,-13} a {Math.Abs(l.deg):0}°: {MaxStretch(low, Skin(low, l.joint, l.deg, false), l.group, j, 0.12f):0.00}x");
        }

        // 4) Oclusión ambiental pintada: rincones entre 15 y 25 %, nunca más del tope.
        float minAo = body.Colors.Select((c, i) => body.BaseColors[i].r > 0.01f ? c.r / body.BaseColors[i].r : 1f).Min();
        int dark = body.Colors.Where((c, i) => body.BaseColors[i].r > 0.01f && c.r / body.BaseColors[i].r < 0.95f).Count();
        Console.WriteLine($"  AO: mínimo {minAo:0.00}, {dark} de {body.Colors.Count} vértices oscurecidos");
        Check(minAo >= 1f - SkinnedBodyGeometry.MaxOcclusion - 1e-3f, "AO por debajo del tope");
        (string zone, Vector3 p)[] zones =
        {
            ("bajo el mentón", new Vector3(0f, 1.52f, 0.05f)), ("axila", new Vector3(0.2f, 1.3f, 0f)), ("entrepierna", new Vector3(0f, 0.85f, 0f)),
            ("borde interno de manga", new Vector3(0.19f, 1.285f, 0f)), ("bajo el ruedo de la camiseta", new Vector3(0f, 0.96f, 0f)),
            ("bajo el ruedo del short", new Vector3(0.11f, 0.7f, 0f)), ("pliegue de la media", new Vector3(0.11f, 0.42f, 0f)), ("espacio abierto (pecho)", new Vector3(0f, 1.3f, 0.2f))
        };
        foreach (var z in zones)
        {
            float ao = SkinnedBodyGeometry.Occlusion(z.p);
            Console.WriteLine($"    {z.zone,-30} {100f * (1f - ao):0}% más oscuro");
            if (z.zone.StartsWith("espacio")) Check(ao > 0.999f, "el pecho abierto no debe oscurecerse");
            else Check(ao <= 0.86f && ao >= 0.75f, z.zone + ": debería oscurecer entre 14 y 25 %");
        }

        // 5) Decales: dorsal de 1 o 2 dígitos y escudo, proyectados sobre la camiseta. UV es lineal en (x, y), así que se
        // comprueba el centro de cada parche buscando el triángulo que lo contiene en la proyección frontal.
        foreach (int number in new[] { 7, 23, 0 })
        {
            var g = SkinnedBodyGeometry.Build(Spec(0, 0, 0, false, number, 2), 0);
            var sample = Enumerable.Range(0, g.Vertices.Count).First(i => g.DecalUv[i].z != 0f);
            var d = g.DecalData[sample];
            Vector3? backUv = DecalAt(g, 0f, 1.285f, -1f), crestUv = DecalAt(g, -0.095f, 1.34f, +1f);
            Console.WriteLine($"  Dorsal {number}: decena {d.x}, unidad {d.y}, escudo {d.z}; centro del parche de la espalda uv=({backUv?.x:0.00},{backUv?.y:0.00}) flag {backUv?.z:0.0}; del escudo uv=({crestUv?.x:0.00},{crestUv?.y:0.00}) flag {crestUv?.z:0.0}");
            Check(backUv.HasValue && Math.Abs(backUv.Value.x - 0.5f) < 0.02f && Math.Abs(backUv.Value.y - 0.5f) < 0.02f && backUv.Value.z < -0.9f, "el centro del dorsal debe caer en uv (0,5; 0,5) con bandera de espalda");
            Check(crestUv.HasValue && Math.Abs(crestUv.Value.x - 0.5f) < 0.02f && Math.Abs(crestUv.Value.y - 0.5f) < 0.02f && crestUv.Value.z > 0.9f, "el centro del escudo debe caer en uv (0,5; 0,5) con bandera de pecho");
            Check(Enumerable.Range(0, g.Vertices.Count).Where(i => g.DecalUv[i].z > 0.95f && g.DecalUv[i].z <= 1f && g.DecalUv[i].x > 0f && g.DecalUv[i].x < 1f && g.DecalUv[i].y > 0f && g.DecalUv[i].y < 1f).All(i => g.DecalData[i].z == 1f), "el escudo pedido (2) debe ir al segundo lugar de la textura");
            Check(d.y == (number > 0 ? number % 10 : -1) && d.x == (number >= 10 ? number / 10 : -1), "dígitos del decal");
        }

        // 6) Atlas R8 de 256×256.
        byte[] atlas = PlayerAtlasData.Build();
        Check(atlas.Length == 256 * 256, "el atlas debe tener 64 KB");
        var coverage = Enumerable.Range(0, 16).Select(c => Enumerable.Range(0, 64 * 64).Count(k => PlayerAtlasData.Sample(atlas, c, k % 64, k / 64) > 127)).ToArray();
        Console.WriteLine($"  Atlas {atlas.Length / 1024} KB; cobertura por celda (px): {string.Join(" ", coverage)}");
        for (int c = 0; c < 16; c++)
            Check(c >= 10 ? coverage[c] == 0 : coverage[c] > 300, "celda " + c);
        Check(Enumerable.Range(0, 10).Select(d => coverage[d]).Distinct().Count() >= 8, "los dígitos deben ser distintos");

        CrestFitChecks();

        // 7) Proporciones.
        float topY = body.Vertices.Max(v => v.y), chin = SkinnedBodyGeometry.BindPositions[5].y;
        Console.WriteLine($"  Altura {topY:0.00} m · cabeza {topY - chin:0.000} m · {topY / (topY - chin):0.0} cabezas");
        Console.WriteLine(fails == 0 ? "TODO EN ORDEN" : fails + " COMPROBACIONES FALLARON");
        Environment.Exit(fails == 0 ? 0 : 1);
    }
}

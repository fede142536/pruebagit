#if BROWSER
using System.Runtime.InteropServices.JavaScript;
#endif

namespace Football.Web
{
    /// <summary>Lo que el juego le pide al navegador (lo implementa <c>Web/gl.js</c>). Los punteros son direcciones dentro de la memoria de WebAssembly.</summary>
    internal static partial class Js
    {
#if BROWSER
        [JSImport("log", "potrero")] internal static partial void Log(int level, string text);
        [JSImport("meshUpload", "potrero")] internal static partial void MeshUpload(int id, int skinned, int vertices, int vertexBytes, int indices, int indexBytes, int wide);
        [JSImport("meshFree", "potrero")] internal static partial void MeshFree(int id);
        [JSImport("textureUpload", "potrero")] internal static partial void TextureUpload(int id, int pixels, int width, int height, int channels, int filter, int clamp, int anisotropy);
        [JSImport("textureFile", "potrero")] internal static partial void TextureFile(int id, string path, int filter, int clamp);
        [JSImport("textureFree", "potrero")] internal static partial void TextureFree(int id);
        [JSImport("targetCreate", "potrero")] internal static partial void TargetCreate(int id, int width, int height, int samples, int mips);
        [JSImport("targetSeal", "potrero")] internal static partial void TargetSeal(int id);
        [JSImport("glyph", "potrero")] internal static partial void Glyph(int face, int style, int pixels, int code, int result);
        [JSImport("advance", "potrero")] internal static partial double Advance(int face, int style, int code);
        [JSImport("present", "potrero")] internal static partial void Present(int commands, int count, int uiVertices, int uiBytes, int uiBatches, int batchInts, int uiChanged);
        [JSImport("gpuTime", "potrero")] internal static partial double GpuTime();
        [JSImport("resourceSize", "potrero")] internal static partial int ResourceSize(string path);
        [JSImport("resourceRead", "potrero")] internal static partial void ResourceRead(string path, int into);
        [JSImport("storePut", "potrero")] internal static partial void StorePut(string name, string base64);
        [JSImport("storeDelete", "potrero")] internal static partial void StoreDelete(string name);
        [JSImport("profile", "potrero")] internal static partial void Profile(int data, int size);
        [JSImport("heapMegabytes", "potrero")] internal static partial int HeapMegabytes();
        [JSImport("vibrate", "potrero")] internal static partial void Vibrate(int milliseconds);
        [JSImport("keepAwake", "potrero")] internal static partial void KeepAwake(int on);
        [JSImport("keyboardOpen", "potrero")] internal static partial void KeyboardOpen(string text, string placeholder);
        [JSImport("keyboardClose", "potrero")] internal static partial void KeyboardClose();
        [JSImport("audioMaster", "potrero")] internal static partial void AudioMaster(float volume, int paused);
        [JSImport("clipSamples", "potrero")] internal static partial void ClipSamples(int id, int samples, int count, int rate);
        [JSImport("clipFile", "potrero")] internal static partial void ClipFile(int id, string path);
        [JSImport("clipFree", "potrero")] internal static partial void ClipFree(int id);
        [JSImport("clipState", "potrero")] internal static partial int ClipState(int id);
        [JSImport("clipLength", "potrero")] internal static partial float ClipLength(int id);
        [JSImport("sourcePlay", "potrero")] internal static partial void SourcePlay(int source, int clip, float at, float pitch, float volume, int loop);
        [JSImport("sourceVolume", "potrero")] internal static partial void SourceVolume(int source, float volume);
        [JSImport("sourceStop", "potrero")] internal static partial void SourceStop(int source);
        [JSImport("sourceShot", "potrero")] internal static partial void SourceShot(int clip, float volume);
#else
        // Sin navegador (comprobaciones en la PC): cuenta lo que se pide y lee los recursos del disco.
        internal static string ResourceRoot = string.Empty;
        internal static int Meshes, Textures, Presents, Warnings;
        internal static void Log(int level, string text) { if (level > 0) { Warnings++; System.Console.WriteLine((level == 1 ? "AVISO " : "ERROR ") + text); } }
        internal static void MeshUpload(int id, int skinned, int vertices, int vertexBytes, int indices, int indexBytes, int wide) => Meshes++;
        internal static void MeshFree(int id) => Meshes--;
        internal static void TextureUpload(int id, int pixels, int width, int height, int channels, int filter, int clamp, int anisotropy) => Textures++;
        internal static void TextureFile(int id, string path, int filter, int clamp) => Textures++;
        internal static void TextureFree(int id) { }
        internal static void TargetCreate(int id, int width, int height, int samples, int mips) { }
        internal static void TargetSeal(int id) { }
        internal static unsafe void Glyph(int face, int style, int pixels, int code, int result) { }
        internal static double Advance(int face, int style, int code) => 0.5;
        internal static void Present(int commands, int count, int uiVertices, int uiBytes, int uiBatches, int batchInts, int uiChanged) => Presents++;
        internal static double GpuTime() => 0;
        private static string FileOf(string path)
        {
            string dir = System.IO.Path.GetDirectoryName(System.IO.Path.Combine(ResourceRoot, path));
            if (!System.IO.Directory.Exists(dir)) return null;
            foreach (string f in System.IO.Directory.GetFiles(dir, System.IO.Path.GetFileName(path) + ".*")) if (!f.EndsWith(".meta")) return f;
            return null;
        }

        internal static int ResourceSize(string path) { string f = FileOf(path); return f == null ? -1 : (int)new System.IO.FileInfo(f).Length; }
        internal static byte[] ResourceBytes(string path) => System.IO.File.ReadAllBytes(FileOf(path));
        internal static void StorePut(string name, string base64) { }
        internal static void StoreDelete(string name) { }
        internal static void Profile(int data, int size) { }
        internal static void Vibrate(int milliseconds) { }
        internal static void KeepAwake(int on) { }
        internal static void KeyboardOpen(string text, string placeholder) { }
        internal static void KeyboardClose() { }
        internal static int HeapMegabytes() => 0;
        internal static int ClipState(int id) => 2;
        internal static void AudioMaster(float volume, int paused) { }
        internal static void ClipSamples(int id, int samples, int count, int rate) { }
        internal static void ClipFile(int id, string path) { }
        internal static void ClipFree(int id) { }
        internal static float ClipLength(int id) => 10f;
        internal static void SourcePlay(int source, int clip, float at, float pitch, float volume, int loop) { }
        internal static void SourceVolume(int source, float volume) { }
        internal static void SourceStop(int source) { }
        internal static void SourceShot(int clip, float volume) { }
#endif
    }
}

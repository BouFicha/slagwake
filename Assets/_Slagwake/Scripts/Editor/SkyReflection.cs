using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Slagwake.Editor
{
    /// <summary>
    /// A map's reflection cubemap, made from its sky HDRI: turned like the skybox (the skybox material's rotation does
    /// not reach reflections), shrunk to 512 x 256, and with the sun's disc clamped. The sun light already draws the
    /// sun; left in the reflections, a sun a thousand times brighter than the sky glints off every pebble.
    /// </summary>
    internal static class SkyReflection
    {
        const int Width = 512, Height = 256;
        const float MaxLuminance = 6f;

        public static Cubemap Make(string hdrPath, float rotation, string outPath)
        {
            var (w, h, src) = Read(hdrPath);
            int bx = w / Width, by = h / Height;
            // the skybox shows source azimuth a at a - rotation, so output column u samples source column u + rotation
            var shift = (int)Math.Round(rotation / 360f * w);
            var dst = new float[Width * Height * 3];
            for (var y = 0; y < Height; y++)
            for (var x = 0; x < Width; x++)
            {
                double r = 0, g = 0, b = 0;
                for (var j = 0; j < by; j++)
                for (var i = 0; i < bx; i++)
                {
                    var sx = ((x * bx + i + shift) % w + w) % w;
                    var k = ((y * by + j) * w + sx) * 3;
                    var lum = 0.2126f * src[k] + 0.7152f * src[k + 1] + 0.0722f * src[k + 2];
                    var s = lum > MaxLuminance ? MaxLuminance / lum : 1f;
                    r += src[k] * s;
                    g += src[k + 1] * s;
                    b += src[k + 2] * s;
                }
                var o = (y * Width + x) * 3;
                var n = bx * by;
                dst[o] = (float)(r / n);
                dst[o + 1] = (float)(g / n);
                dst[o + 2] = (float)(b / n);
            }
            Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
            Write(outPath, Width, Height, dst);
            var (cw, ch, back) = Read(outPath);
            var mid = (Height / 2 * Width + Width / 2) * 3;
            Debug.Assert(cw == Width && ch == Height && Math.Abs(back[mid] - dst[mid]) <= dst[mid] * 0.01f + 1e-6f,
                $"SkyReflection: RGBE round trip failed for {outPath}");

            AssetDatabase.ImportAsset(outPath, ImportAssetOptions.ForceUpdate);
            var ti = (TextureImporter)AssetImporter.GetAtPath(outPath);
            var st = new TextureImporterSettings();
            ti.ReadTextureSettings(st);
            st.textureShape = TextureImporterShape.TextureCube;
            st.generateCubemap = TextureImporterGenerateCubemap.AutoCubemap;
            st.cubemapConvolution = TextureImporterCubemapConvolution.Specular; // mips blurred for rough surfaces
            st.mipmapEnabled = true;
            ti.SetTextureSettings(st);
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Cubemap>(outPath);
        }

        /// <summary>Radiance RGBE, flat or run-length scanlines, to linear RGB floats (top row first).</summary>
        static (int w, int h, float[] px) Read(string path)
        {
            var d = File.ReadAllBytes(path);
            var p = 0;
            string Line()
            {
                var s = p;
                while (d[p] != '\n') p++;
                return Encoding.ASCII.GetString(d, s, p++ - s);
            }
            while (Line().Length > 0) { } // the header ends with an empty line
            var res = Line().Split(' ');  // "-Y <h> +X <w>"
            if (res.Length != 4 || res[0] != "-Y" || res[2] != "+X") throw new InvalidDataException($"{path}: layout {string.Join(" ", res)}");
            int h = int.Parse(res[1]), w = int.Parse(res[3]);
            var exp = new float[256];
            for (var e = 1; e < 256; e++) exp[e] = (float)Math.Pow(2, e - 136); // mantissa / 256 * 2^(e - 128)
            var px = new float[w * h * 3];
            var row = new byte[w * 4];
            for (var y = 0; y < h; y++)
            {
                if (d[p] == 2 && d[p + 1] == 2 && ((d[p + 2] << 8) | d[p + 3]) == w)
                {
                    p += 4;
                    for (var c = 0; c < 4; c++)
                    for (var x = 0; x < w;)
                    {
                        int n = d[p++];
                        if (n > 128)
                        {
                            var v = d[p++];
                            for (n -= 128; n > 0; n--) row[x++ * 4 + c] = v;
                        }
                        else
                            for (; n > 0; n--) row[x++ * 4 + c] = d[p++];
                    }
                }
                else
                {
                    Buffer.BlockCopy(d, p, row, 0, w * 4);
                    p += w * 4;
                }
                for (var x = 0; x < w; x++)
                {
                    var f = exp[row[x * 4 + 3]];
                    var k = (y * w + x) * 3;
                    px[k] = row[x * 4] * f;
                    px[k + 1] = row[x * 4 + 1] * f;
                    px[k + 2] = row[x * 4 + 2] * f;
                }
            }
            return (w, h, px);
        }

        /// <summary>Flat (not run-length) Radiance RGBE.</summary>
        static void Write(string path, int w, int h, float[] px)
        {
            var rgbe = new byte[w * h * 4];
            for (var i = 0; i < w * h; i++)
            {
                float r = px[i * 3], g = px[i * 3 + 1], b = px[i * 3 + 2];
                var m = Math.Max(r, Math.Max(g, b));
                if (m < 1e-30f) continue;
                var e = (int)Math.Floor(Math.Log(m, 2)) + 1; // m = mantissa * 2^e, mantissa in [0.5, 1)
                var s = (float)(256.0 / Math.Pow(2, e));
                rgbe[i * 4] = (byte)Math.Min(255f, r * s);
                rgbe[i * 4 + 1] = (byte)Math.Min(255f, g * s);
                rgbe[i * 4 + 2] = (byte)Math.Min(255f, b * s);
                rgbe[i * 4 + 3] = (byte)(e + 128);
            }
            using var f = File.Create(path);
            var head = Encoding.ASCII.GetBytes($"#?RADIANCE\nFORMAT=32-bit_rle_rgbe\n\n-Y {h} +X {w}\n");
            f.Write(head, 0, head.Length);
            f.Write(rgbe, 0, rgbe.Length);
        }
    }
}

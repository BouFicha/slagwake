using System.IO;
using UnityEditor;

namespace Slagwake.Editor
{
    /// <summary>
    /// Import settings for fetched and baked art (tools/fetch_assets.py, tools/bake_assets.py), chosen from file
    /// names so nobody sets them by hand: normal maps, linear data maps and HDRI skies as cubemaps.
    /// </summary>
    internal sealed class ThirdPartyImport : AssetPostprocessor
    {
        const string Root = "Assets/_Slagwake/ThirdParty/";

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Root)) return;
            var t = (TextureImporter)assetImporter;
            var name = Path.GetFileNameWithoutExtension(assetPath);

            if (assetPath.EndsWith(".hdr"))
            {
                t.textureShape = TextureImporterShape.TextureCube;
                t.generateCubemap = TextureImporterGenerateCubemap.AutoCubemap;
                t.maxTextureSize = 4096;
                t.textureCompression = TextureImporterCompression.CompressedHQ;
                return;
            }
            if (assetPath.Contains("/Baked/Grass/"))
            {
                // terrain grass cards: clean edges and clumps that keep their body in the distance
                t.alphaIsTransparency = true;
                t.wrapMode = UnityEngine.TextureWrapMode.Clamp;
                t.mipMapsPreserveCoverage = true;
                t.alphaTestReferenceValue = 0.5f;
                return;
            }
            if (name.Contains("_nor_gl")) t.textureType = TextureImporterType.NormalMap;
            else if (name.Contains("_ms_") || name.Contains("_arm_") || name.Contains("_rough_") || name.Contains("_metal_"))
                t.sRGBTexture = false;
        }

        /// <summary>Baked characters: generic rig built from the model, no cameras or lights.</summary>
        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Root) || !assetPath.EndsWith(".fbx")) return;
            var m = (ModelImporter)assetImporter;
            m.animationType = ModelImporterAnimationType.Generic;
            m.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            m.importCameras = false;
            m.importLights = false;
            m.importAnimation = true;
            m.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
        }

        /// <summary>Clips named *_Loop (and the locomotion cycles) loop; the rest play once.</summary>
        void OnPreprocessAnimation()
        {
            if (!assetPath.StartsWith(Root)) return;
            var m = (ModelImporter)assetImporter;
            var clips = m.defaultClipAnimations;
            foreach (var c in clips)
            {
                c.name = c.name.Substring(c.name.LastIndexOf('|') + 1); // "Rig|Walk_Loop" -> "Walk_Loop"
                c.loopTime = c.name.EndsWith("_Loop") || c.name == "Pistol_Aim_Neutral" || c.name == "Pistol_Aim_Up"
                             || c.name == "Pistol_Aim_Down";
            }
            m.clipAnimations = clips;
        }
    }
}

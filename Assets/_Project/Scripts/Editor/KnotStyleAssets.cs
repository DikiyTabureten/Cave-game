using UnityEditor;
using UnityEngine;

namespace CaveGame.EditorTools
{
    /// <summary>
    /// Текстуры и материалы стиля «тушь + заливка». Текстуры из Art/KnotStyle импортируются как обычные (Default),
    /// Wrap Mode = Repeat — они повторяются вдоль LineRenderer (Tile). Материалы — в Materials/KnotStyle,
    /// на том же шейдере, что и линии игры.
    /// </summary>
    public sealed class KnotStyleAssets : AssetPostprocessor
    {
        public const string TextureFolder = "Assets/_Project/Art/KnotStyle/";
        public const string MaterialFolder = "Assets/_Project/Materials/KnotStyle";
        public const string HatchTexturePath = TextureFolder + "ink_hatch.png";
        public const string LayTexturePath = TextureFolder + "rope_lay.png";
        public const string HatchMaterialPath = MaterialFolder + "/InkHatch.mat";
        public const string LayMaterialPath = MaterialFolder + "/RopeLay.mat";

        public override uint GetVersion() => 1;

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(TextureFolder)) return;

            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.filterMode = FilterMode.Bilinear;
            importer.mipmapEnabled = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
        }

        /// <summary>Материалы штриховки и «свивки»: создаются при первом вызове, правки в инспекторе сохраняются.</summary>
        public static (Material hatch, Material lay) CreateOrLoadMaterials(Material lineMaterial)
        {
            if (!AssetDatabase.IsValidFolder(MaterialFolder))
            {
                AssetDatabase.CreateFolder("Assets/_Project/Materials", "KnotStyle");
            }
            return (CreateOrLoad(HatchMaterialPath, HatchTexturePath, lineMaterial),
                CreateOrLoad(LayMaterialPath, LayTexturePath, lineMaterial));
        }

        private static Material CreateOrLoad(string path, string texturePath, Material lineMaterial)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;

            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            if (texture == null) Debug.LogWarning($"Текстура стиля не найдена: {texturePath}");

            material = new Material(lineMaterial.shader) { mainTexture = texture };
            AssetDatabase.CreateAsset(material, path);
            AssetDatabase.SaveAssets();
            return material;
        }
    }
}

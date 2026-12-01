using UnityEditor;
using UnityEngine;

namespace CaveGame.EditorTools
{
    /// <summary>
    /// Ассет <see cref="ArtStyleSettings"/>: создаётся со шрифтами по умолчанию, правки в инспекторе сохраняются.
    /// </summary>
    public static class ArtStyleAssets
    {
        public const string SettingsPath = "Assets/_Project/Data/ArtStyleSettings.asset";
        public const string FontsFolder = "Assets/_Project/Fonts/";
        public const string HeadingFontPath = FontsFolder + "Bitter-Bold.ttf";
        public const string BodyFontPath = FontsFolder + "FiraSans-Regular.ttf";
        public const string ButtonFontPath = FontsFolder + "FiraSans-Medium.ttf";

        public static ArtStyleSettings CreateOrLoadSettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<ArtStyleSettings>(SettingsPath);
            bool created = settings == null;
            if (created) settings = ScriptableObject.CreateInstance<ArtStyleSettings>();

            // Пустые поля заполняем шрифтами по умолчанию; заданные вручную не трогаем.
            bool changed = false;
            changed |= Fill(ref settings.headingFont, HeadingFontPath);
            changed |= Fill(ref settings.bodyFont, BodyFontPath);
            changed |= Fill(ref settings.buttonFont, ButtonFontPath);

            if (created) AssetDatabase.CreateAsset(settings, SettingsPath);
            else if (changed) EditorUtility.SetDirty(settings);
            if (created || changed) AssetDatabase.SaveAssets();
            return settings;
        }

        private static bool Fill(ref Font field, string path)
        {
            if (field != null) return false;
            field = AssetDatabase.LoadAssetAtPath<Font>(path);
            if (field == null) Debug.LogWarning($"Шрифт не найден: {path}");
            return field != null;
        }
    }
}

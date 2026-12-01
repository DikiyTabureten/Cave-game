using UnityEditor;
using UnityEngine;

namespace CaveGame.EditorTools
{
    /// <summary>
    /// Ассет <see cref="ArtStyleSettings"/>: создаётся со шрифтами и спрайтами по умолчанию,
    /// правки в инспекторе сохраняются.
    /// </summary>
    public static class ArtStyleAssets
    {
        public const string SettingsPath = "Assets/_Project/Data/ArtStyleSettings.asset";
        public const string FontsFolder = "Assets/_Project/Fonts/";
        public const string HeadingFontPath = FontsFolder + "Bitter-Bold.ttf";
        public const string BodyFontPath = FontsFolder + "FiraSans-Regular.ttf";
        public const string ButtonFontPath = FontsFolder + "FiraSans-Medium.ttf";
        public const string CardsBackgroundPath = BackgroundImport.Folder + "bg_cards_notebook.png";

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
            changed |= Fill(ref settings.cardsBackground, CardsBackgroundPath);
            changed |= Fill(ref settings.cardIdle, CardSpriteImport.Folder + "card_idle.png");
            changed |= Fill(ref settings.cardSelected, CardSpriteImport.Folder + "card_selected.png");
            changed |= Fill(ref settings.cardCorrect, CardSpriteImport.Folder + "card_correct.png");
            changed |= Fill(ref settings.cardWrong, CardSpriteImport.Folder + "card_wrong.png");
            changed |= Fill(ref settings.stampCorrect, CardSpriteImport.Folder + "stamp_correct.png");
            changed |= Fill(ref settings.stampWrong, CardSpriteImport.Folder + "stamp_wrong.png");

            settings.guide ??= new GuideStyle();
            changed |= Fill(ref settings.guide.dash, GuideSpriteImport.DashPath);
            changed |= Fill(ref settings.guide.chevron, GuideSpriteImport.ChevronPath);
            changed |= Fill(ref settings.guide.target, GuideSpriteImport.TargetPath);
            changed |= Fill(ref settings.guide.endFill, GuideSpriteImport.EndFillPath);
            changed |= Fill(ref settings.guide.endOutline, GuideSpriteImport.EndOutlinePath);

            settings.hud ??= new HudStyle();
            changed |= Fill(ref settings.hud.tape, UiSpriteImport.TapePath);
            changed |= Fill(ref settings.hud.pill, UiSpriteImport.PillPath);

            // Материалы стиля «тушь + заливка» — на шейдере линий игры.
            if (settings.inkHatchMaterial == null || settings.ropeLayMaterial == null)
            {
                var lineMaterial = AssetDatabase.LoadAssetAtPath<Material>(KnotPrototypeSceneBuilder.MaterialPath);
                if (lineMaterial != null)
                {
                    var (hatch, lay) = KnotStyleAssets.CreateOrLoadMaterials(lineMaterial);
                    if (settings.inkHatchMaterial == null) { settings.inkHatchMaterial = hatch; changed = true; }
                    if (settings.ropeLayMaterial == null) { settings.ropeLayMaterial = lay; changed = true; }
                }
            }

            if (created) AssetDatabase.CreateAsset(settings, SettingsPath);
            else if (changed) EditorUtility.SetDirty(settings);
            if (created || changed) AssetDatabase.SaveAssets();
            return settings;
        }

        private static bool Fill<T>(ref T field, string path) where T : Object
        {
            if (field != null) return false;
            field = AssetDatabase.LoadAssetAtPath<T>(path);
            if (field == null) Debug.LogWarning($"Ассет не найден: {path}");
            return field != null;
        }
    }
}

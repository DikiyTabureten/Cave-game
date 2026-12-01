using UnityEditor;
using UnityEditor.SceneManagement;
using CaveGame.Cards;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace CaveGame.EditorTools
{
    /// <summary>
    /// Собирает сцены прототипа кодом: главное меню и сцену вязки. В каждой — камера и один
    /// компонент-контроллер, остальное создаётся на старте. Ещё настраивает список сцен в Build Settings.
    /// </summary>
    public static class KnotPrototypeSceneBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/KnotPrototype.unity";
        public const string MenuScenePath = "Assets/_Project/Scenes/MainMenu.unity";
        public const string MaterialPath = "Assets/_Project/Materials/LineUnlit.mat";
        public const string CardSettingsPath = "Assets/_Project/Data/CardModeSettings.asset";
        public const string KnotBackgroundPath = BackgroundImport.Folder + "bg_knot_notebook.png";

        /// <summary>Стартовый размер камеры; от него считается PPU фонов (см. BackgroundImport).</summary>
        public const float CameraOrthographicSize = 5f;

        /// <summary>Фон под всем остальным в слое Default.</summary>
        public const int BackgroundSortingOrder = -1000;

        private const string UnlitSpriteShader = "Universal Render Pipeline/2D/Sprite-Unlit-Default";

        [MenuItem("Tools/Cave Game/Build All Scenes")]
        public static void BuildAll()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            BuildMenuScene();
            BuildKnotScene();
            ConfigureBuildSettings();
            EditorSceneManager.OpenScene(MenuScenePath);
        }

        [MenuItem("Tools/Cave Game/Create Knot Prototype Scene")]
        public static void BuildKnotSceneMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildKnotScene();
        }

        [MenuItem("Tools/Cave Game/Create Main Menu Scene")]
        public static void BuildMenuSceneMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildMenuScene();
        }

        /// <summary>Build Settings: главное меню стартовое, сцена вязки вторая.</summary>
        [MenuItem("Tools/Cave Game/Configure Build Scenes")]
        public static void ConfigureBuildSettings()
        {
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(MenuScenePath, true),
                new EditorBuildSettingsScene(ScenePath, true)
            };
            Debug.Log("Build Settings: MainMenu (0), KnotPrototype (1).");
        }

        private static void BuildKnotScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Ассеты грузим после NewScene: смена сцены выгружает неиспользуемые ассеты, и ссылки обнулились бы.
            var catalog = KnotCatalogBuilder.CreateOrUpdate();
            var material = CreateOrLoadMaterial();
            var camera = CreateCamera();
            CreateBackground(camera, KnotBackgroundPath);

            var controller = new GameObject("KnotPrototype").AddComponent<KnotPrototypeController>();
            var serialized = new SerializedObject(controller);
            serialized.FindProperty("catalog").objectReferenceValue = catalog;
            serialized.FindProperty("lineMaterial").objectReferenceValue = material;
            serialized.FindProperty("targetCamera").objectReferenceValue = camera;
            serialized.FindProperty("artStyle").objectReferenceValue = ArtStyleAssets.CreateOrLoadSettings();
            serialized.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log($"Сцена собрана: {ScenePath}");
        }

        private static void BuildMenuScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var catalog = KnotCatalogBuilder.CreateOrUpdate();
            var camera = CreateCamera();
            var cards = CreateCardScreen();

            var controller = new GameObject("MainMenu").AddComponent<MainMenuController>();
            var serialized = new SerializedObject(controller);
            serialized.FindProperty("catalog").objectReferenceValue = catalog;
            serialized.FindProperty("targetCamera").objectReferenceValue = camera;
            serialized.FindProperty("cards").objectReferenceValue = cards;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, MenuScenePath);
            Debug.Log($"Сцена собрана: {MenuScenePath}");
        }

        /// <summary>Экран «Карточки» в сцене меню: каталог карточек и настройки режима.</summary>
        private static CardMatchController CreateCardScreen()
        {
            var cardCatalog = AssetDatabase.LoadAssetAtPath<KnotCardCatalog>(KnotCardImageRenderer.CardCatalogPath);
            if (cardCatalog == null)
            {
                Debug.LogWarning("Каталога карточек нет: запустите Tools/Cave Game/Render Knot Card Images и пересоберите меню.");
            }

            var cards = new GameObject("CardMatch").AddComponent<CardMatchController>();
            var serialized = new SerializedObject(cards);
            serialized.FindProperty("catalog").objectReferenceValue = cardCatalog;
            serialized.FindProperty("settings").objectReferenceValue = CreateOrLoadCardSettings();
            serialized.FindProperty("artStyle").objectReferenceValue = ArtStyleAssets.CreateOrLoadSettings();
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return cards;
        }

        /// <summary>Настройки режима «Карточки»: создаются со значениями по умолчанию, правки в инспекторе сохраняются.</summary>
        public static CardModeSettings CreateOrLoadCardSettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<CardModeSettings>(CardSettingsPath);
            if (settings != null) return settings;

            settings = ScriptableObject.CreateInstance<CardModeSettings>();
            AssetDatabase.CreateAsset(settings, CardSettingsPath);
            AssetDatabase.SaveAssets();
            return settings;
        }

        private static Camera CreateCamera()
        {
            var cameraGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var camera = cameraGo.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = CameraOrthographicSize;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new KnotVisualSettings().backgroundColor;
            camera.nearClipPlane = 0.3f;
            camera.farClipPlane = 100f;
            cameraGo.transform.position = new Vector3(0f, 0f, -10f);
            cameraGo.AddComponent<UniversalAdditionalCameraData>();
            return camera;
        }

        /// <summary>
        /// Фон-страница блокнота: спрайт на весь кадр камеры (cover), в самом нижнем слое.
        /// Коллайдера нет, поэтому ввод и проверку пути он не перехватывает.
        /// </summary>
        private static void CreateBackground(Camera camera, string spritePath)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
            if (sprite == null)
            {
                Debug.LogWarning($"Фон не найден: {spritePath}. Сцена собрана без фона.");
                return;
            }

            var go = new GameObject("Background");
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingLayerID = SortingLayer.layers[0].id; // самый нижний из существующих
            renderer.sortingOrder = BackgroundSortingOrder;

            var fitter = go.AddComponent<BackgroundFitter>();
            var serialized = new SerializedObject(fitter);
            serialized.FindProperty("targetCamera").objectReferenceValue = camera;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Material CreateOrLoadMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material != null) return material;

            var shader = Shader.Find(UnlitSpriteShader);
            if (shader == null)
            {
                Debug.LogWarning($"Шейдер {UnlitSpriteShader} не найден, беру Sprites/Default.");
                shader = Shader.Find("Sprites/Default");
            }

            material = new Material(shader) { name = "LineUnlit" };
            AssetDatabase.CreateAsset(material, MaterialPath);
            AssetDatabase.SaveAssets();
            return material;
        }
    }
}

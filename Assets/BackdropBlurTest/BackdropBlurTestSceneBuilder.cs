#nullable enable
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

/// <summary>
/// 월드 스페이스 UI Toolkit 패널에 배경 블러 머티리얼을 붙인 실험용 씬을 만듭니다.
/// </summary>
static class BackdropBlurTestSceneBuilder
{
    const string folder = "Assets/BackdropBlurTest";
    const string scenePath = folder + "/Backdrop Blur Test.unity";
    const string panelSettingsPath = folder + "/Backdrop Blur Panel Settings.asset";
    const string visualTreePath = folder + "/Backdrop Blur Test.uxml";
    const string themePath = "Packages/io.github.rumi727.runios.uielements/Resources/RuniOS/UI Elements/ROS Runtime Theme.tss";

    static readonly int baseColorId = Shader.PropertyToID("_BaseColor");



    [MenuItem("RuniOS/Tests/Backdrop Blur Test/Create Test Scene")]
    static void CreateTestScene()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

        Camera camera = Camera.main!;
        camera.transform.SetPositionAndRotation(new Vector3(0, 0, -8), Quaternion.identity);

        CreateBackground();
        CreatePanel();

        EditorSceneManager.SaveScene(scene, scenePath);
    }

    static void CreateBackground()
    {
        // 블러가 잘 보이도록 패널 뒤에 경계가 뚜렷한 색 큐브를 격자로 깔아 둡니다.
        MaterialPropertyBlock block = new MaterialPropertyBlock();
        for (int x = -6; x <= 6; x++)
        {
            for (int y = -3; y <= 3; y++)
            {
                GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cube.name = $"Cube ({x}, {y})";
                cube.transform.position = new Vector3(x * 1.2f, y * 1.2f, 3);
                cube.transform.rotation = Quaternion.Euler(x * 15, y * 20, 0);

                block.SetColor(baseColorId, Color.HSVToRGB((((x + 6) * 7) + (y + 3)) / 91f, 0.8f, 1));
                cube.GetComponent<Renderer>().SetPropertyBlock(block);
            }
        }
    }

    static void CreatePanel()
    {
        GameObject panelObject = new GameObject("Backdrop Blur Panel");

        PanelRenderer panelRenderer = panelObject.AddComponent<PanelRenderer>();
        panelRenderer.panelSettings = LoadOrCreatePanelSettings();
        panelRenderer.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(visualTreePath);
        panelRenderer.worldSpaceSizeMode = WorldSpaceSizeMode.Fixed;
        panelRenderer.worldSpaceSize = new Vector2(800, 450);
    }

    static PanelSettings LoadOrCreatePanelSettings()
    {
        PanelSettings panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>(panelSettingsPath);
        if (panelSettings != null)
            return panelSettings;

        panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
        panelSettings.renderMode = PanelRenderMode.WorldSpace;
        panelSettings.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(themePath);

        AssetDatabase.CreateAsset(panelSettings, panelSettingsPath);
        return panelSettings;
    }
}
#endif

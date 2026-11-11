using System.IO;
using BreakthroughGame;
using Meta.XR;
using Meta.XR.EnvironmentDepth;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// One-shot scene builder: removes the class-assignment objects and adds the board, game controller
/// and environment depth/raycast objects with their materials. Safe to re-run: it replaces its own objects.
/// </summary>
public static class BreakthroughSceneSetup
{
    static readonly string[] ClassObjects =
    {
        "Interaction Manager", "LeftHandText", "RightHandText", "StateText", "Canvas",
        "[BuildingBlock] Passthrough Camera Access", "[BuildingBlock] Object Detection",
    };

    static readonly string[] OwnObjects = { "Breakthrough Board", "Environment Depth", "Breakthrough Game" };

    static Material Mat(string name, string shader, Color c)
    {
        const string dir = "Assets/Materials/Breakthrough";
        if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
        string path = dir + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find(shader));
            AssetDatabase.CreateAsset(m, path);
        }
        m.color = c;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.3f);
        EditorUtility.SetDirty(m);
        return m;
    }

    [MenuItem("Breakthrough/Setup Scene")]
    public static void Setup()
    {
        var scene = SceneManager.GetActiveScene();
        foreach (var go in scene.GetRootGameObjects())
        {
            if (System.Array.IndexOf(ClassObjects, go.name) >= 0 || System.Array.IndexOf(OwnObjects, go.name) >= 0)
                Object.DestroyImmediate(go);
            else if (go.name == "[BuildingBlock] Cube")
            {
                foreach (var typeName in new[] { "A3TalkingCube", "A3TriggerInput" })
                {
                    var c = go.GetComponent(typeName);
                    if (c != null) Object.DestroyImmediate(c);
                }
                go.SetActive(false);
            }
        }

        const string lit = "Universal Render Pipeline/Lit", unlit = "Universal Render Pipeline/Unlit";
        var boardGo = new GameObject("Breakthrough Board");
        var bv = boardGo.AddComponent<BoardView>();
        bv.lightMat = Mat("TileLight", lit, new Color(0.93f, 0.86f, 0.70f));
        bv.darkMat = Mat("TileDark", lit, new Color(0.33f, 0.20f, 0.12f));
        bv.whiteMat = Mat("PieceWhite", lit, new Color(0.95f, 0.95f, 0.92f));
        bv.blackMat = Mat("PieceBlack", lit, new Color(0.07f, 0.07f, 0.08f));
        bv.selectMat = Mat("MarkSelect", unlit, new Color(1f, 0.9f, 0.2f));
        bv.legalMat = Mat("MarkLegal", unlit, new Color(0.2f, 0.9f, 0.3f));
        bv.captureMat = Mat("MarkCapture", unlit, new Color(0.95f, 0.2f, 0.2f));

        var depthGo = new GameObject("Environment Depth");
        depthGo.AddComponent<EnvironmentDepthManager>();
        var erm = depthGo.AddComponent<EnvironmentRaycastManager>();

        var gameGo = new GameObject("Breakthrough Game");
        var gc = gameGo.AddComponent<GameController>();
        gc.board = bv;
        gc.rig = Object.FindAnyObjectByType<OVRCameraRig>();
        gc.envRaycast = erm;
        gc.buttonMat = Mat("Button", lit, new Color(0.15f, 0.35f, 0.6f));
        gc.rayMat = Mat("Ray", unlit, new Color(0.4f, 0.8f, 1f));
        gc.textMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Breakthrough/TextB_URP.mat");

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("Breakthrough scene setup complete and saved.");
    }
}

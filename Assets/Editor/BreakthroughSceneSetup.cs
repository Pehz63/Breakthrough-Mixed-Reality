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

    /// <summary>A translucent unlit material. Keywords are set here so the transparent variant ships in builds.</summary>
    static Material GhostMat(string name, Color c)
    {
        var m = Mat(name, "Universal Render Pipeline/Unlit", c);
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
        m.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.SetOverrideTag("RenderType", "Transparent");
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        EditorUtility.SetDirty(m);
        return m;
    }

    static void AssignGhostMaterials(BoardView bv)
    {
        bv.ghostWhiteMat = GhostMat("GhostWhite", new Color(0.95f, 0.95f, 0.92f, 0.55f));
        bv.ghostBlackMat = GhostMat("GhostBlack", new Color(0.30f, 0.30f, 0.34f, 0.65f));
        bv.pointerMat = GhostMat("PointerSquare", new Color(1f, 0.95f, 0.4f, 0.3f));
        bv.debugMat = GhostMat("DebugVolume", new Color(0.2f, 1f, 0.4f, 0.18f));
        bv.arrowMat = GhostMat("HintArrow", new Color(0.1f, 0.75f, 1f, 0.85f));
        bv.arrowAltMat = GhostMat("HintArrowAlt", new Color(0.1f, 0.75f, 1f, 0.4f));
        EditorUtility.SetDirty(bv);
    }

    [MenuItem("Breakthrough/Assign Ghost Materials")]
    public static void AssignGhostMaterialsToScene()
    {
        var bv = Object.FindAnyObjectByType<BoardView>();
        if (bv == null) { Debug.LogError("No BoardView in the open scene."); return; }
        AssignGhostMaterials(bv);
        var gc = Object.FindAnyObjectByType<GameController>();
        if (gc != null)
        {
            gc.panelMat = Mat("Panel", "Universal Render Pipeline/Lit", new Color(0.08f, 0.09f, 0.12f));
            EditorUtility.SetDirty(gc);
        }
        AssetDatabase.SaveAssets();
        var scene = SceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("Ghost materials assigned and scene saved.");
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
        AssignGhostMaterials(bv);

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
        gc.panelMat = Mat("Panel", lit, new Color(0.08f, 0.09f, 0.12f));

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("Breakthrough scene setup complete and saved.");
    }
}

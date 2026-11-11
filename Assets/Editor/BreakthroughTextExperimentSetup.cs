using BreakthroughGame;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Creates the alternate TMP materials for the text shader experiment and assigns them to the GameController.</summary>
public static class BreakthroughTextExperimentSetup
{
    [MenuItem("Breakthrough/Setup Text Experiment")]
    public static void Setup()
    {
        var fontAsset = TMP_Settings.defaultFontAsset;
        var baseMat = fontAsset.material;

        var urp = AssetDatabase.LoadAssetAtPath<Shader>("Assets/TextMesh Pro/Shaders/TMP_SDF-URP Unlit.shadergraph");
        var sdf = Shader.Find("TextMeshPro/Distance Field");
        Debug.Log($"[Breakthrough] Text experiment shaders: URP={(urp != null ? urp.name : "missing")}, SDF={(sdf != null ? sdf.name : "missing")}");

        var b = Make("TextB_URP", baseMat, urp);
        var c = Make("TextC_SDF", baseMat, sdf);

        var gc = Object.FindAnyObjectByType<GameController>();
        gc.textMatB = b;
        gc.textMatC = c;
        EditorUtility.SetDirty(gc);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(gc.gameObject.scene);
        EditorSceneManager.SaveScene(gc.gameObject.scene);
    }

    static Material Make(string name, Material baseMat, Shader shader)
    {
        string path = "Assets/Materials/Breakthrough/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(baseMat);
            AssetDatabase.CreateAsset(m, path);
        }
        else m.CopyPropertiesFromMaterial(baseMat);
        if (shader != null) m.shader = shader;
        if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", baseMat.GetTexture("_MainTex"));
        EditorUtility.SetDirty(m);
        return m;
    }
}

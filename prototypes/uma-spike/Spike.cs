using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UMA;
using UMA.CharacterSystem;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class Spike
{
    sealed class Look
    {
        public string Name, Hair, Brows, Face, Chest = "male_tshirt_white_Recipe", Beard;
        public Color Skin, HairColor;
        public Dictionary<string, float> Dna = new Dictionary<string, float>();
    }

    static int frames, idx, phase;
    static DynamicCharacterAvatar dca;
    static string outDir;
    static double t0, tStep;
    static List<Look> looks;

    static string Arg(string name, string def)
    {
        var a = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(a, name);
        return i >= 0 && i + 1 < a.Length ? a[i + 1] : def;
    }

    static Color C(string hex) { ColorUtility.TryParseHtmlString(hex, out var c); return c; }

    public static void RunPlay()
    {
        var tm = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        var tags = tm.FindProperty("tags");
        foreach (var tg in new[] { "UMAIgnore", "UMAKeepChain" })
        {
            bool has = false;
            for (int i = 0; i < tags.arraySize; i++) if (tags.GetArrayElementAtIndex(i).stringValue == tg) has = true;
            if (!has) { tags.InsertArrayElementAtIndex(0); tags.GetArrayElementAtIndex(0).stringValue = tg; }
        }
        tm.ApplyModifiedProperties();
        var scene = EditorSceneManager.OpenScene("Assets/UMA/SRP/Samples/Scenes/U3-Character Creator.unity");
        if (UnityEngine.Object.FindFirstObjectByType<UMAGenerator>() == null)
            PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/UMA/Core/Defaults/UMA_GLIB.prefab"));
        var d = UnityEngine.Object.FindFirstObjectByType<DynamicCharacterAvatar>();
        d.editorTimeGeneration = false;
        new GameObject("SpikeRuntime").AddComponent<SpikeRuntime>();
        EditorSceneManager.SaveScene(scene, "Assets/SpikeRuntime/SpikeScene.unity");
        Debug.Log("[spike] entering play mode");
        EditorApplication.EnterPlaymode();
    }

    public static void Run()
    {
        outDir = Arg("-spikeOut", "/tmp/spike");
        Directory.CreateDirectory(outDir);
        var tm = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        var tags = tm.FindProperty("tags");
        foreach (var tg in new[] { "UMAIgnore", "UMAKeepChain" })
        {
            bool has = false;
            for (int i = 0; i < tags.arraySize; i++) if (tags.GetArrayElementAtIndex(i).stringValue == tg) has = true;
            if (!has) { tags.InsertArrayElementAtIndex(0); tags.GetArrayElementAtIndex(0).stringValue = tg; }
        }
        tm.ApplyModifiedProperties();
        EditorSceneManager.OpenScene("Assets/UMA/SRP/Samples/Scenes/U3-Tools-Photobooth.unity");
        if (UnityEngine.Object.FindFirstObjectByType<UMAGenerator>() == null)
            PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/UMA/Core/Defaults/UMA_GLIB.prefab"));
        dca = UnityEngine.Object.FindFirstObjectByType<DynamicCharacterAvatar>();
        dca.editorTimeGeneration = true;
        dca.ChangeRace("Human Male 3.0", true);
        looks = new List<Look>
        {
            new Look { Name = "a-neutral", Hair = "bb_male_haircut_Recipe", Brows = "Eyebrows_Average_Average", Face = "Adult_M_Wardrobe", Skin = C("#E8BFA0"), HairColor = C("#1E1814") },
            new Look { Name = "b-handsome", Hair = "Hair_MessyRightPart_Recipe", Brows = "Eyebrows_EndArch_Average", Face = "TeenFace_1_Wardrobe", Skin = C("#EFCBB0"), HairColor = C("#3B2A20"), Chest = "male_hoodie_blueWhite_Recipe",
                Dna = { { "eyeSize", 0.62f }, { "noseWidth", 0.4f }, { "noseSize", 0.45f }, { "jawsSize", 0.4f }, { "chinSize", 0.42f }, { "headWidth", 0.45f }, { "lipsSize", 0.55f }, { "cheekPronounced", 0.6f } } },
            new Look { Name = "c-plain", Hair = "Hair_VeryShort_Recipe", Brows = "Eyebrows_Thin_Average", Face = "Adult_M_Wardrobe", Skin = C("#D9A47F"), HairColor = C("#1E1814"),
                Dna = { { "eyeSize", 0.35f }, { "noseWidth", 0.75f }, { "noseFlatten", 0.75f }, { "headWidth", 0.7f }, { "jawsSize", 0.75f }, { "lipsSize", 0.35f }, { "eyeSpacing", 0.65f } } },
            new Look { Name = "d-rough", Hair = "bb_Male_Military_Hair_Recipe", Brows = "Eyebrows_Unibrow_Bushy", Face = "Aged_U_Wardrobe", Skin = C("#C98C66"), HairColor = C("#2A2420"), Beard = "Beard_Neckbeard_Recipe", Chest = "male_tanktop_yellow_Recipe",
                Dna = { { "eyeSize", 0.3f }, { "noseSize", 0.8f }, { "noseWidth", 0.8f }, { "headWidth", 0.8f }, { "jawsSize", 0.85f }, { "chinPronounced", 0.2f }, { "foreheadSize", 0.8f } } },
        };
        t0 = EditorApplication.timeSinceStartup;
        EditorApplication.update += Tick;
    }

    static void Apply(Look l)
    {
        var list = dca.preloadWardrobeRecipes.recipes;
        list.Clear();
        foreach (var r in new[] { l.Hair, l.Brows, l.Face, l.Chest, l.Beard, "male_sportpants_grey_Recipe" })
        {
            if (string.IsNullOrEmpty(r)) continue;
            var rec = UMAAssetIndexer.Instance.GetAsset<UMAWardrobeRecipe>(r);
            if (rec == null) { Debug.Log("[spike] missing recipe " + r); continue; }
            list.Add(new DynamicCharacterAvatar.WardrobeRecipeListItem(rec));
        }
        dca.preloadWardrobeRecipes.loadDefaultRecipes = true;
        dca.GenerateSingleUMA(false, true);
        tStep = EditorApplication.timeSinceStartup;
    }

    static void Customize(Look l)
    {
        var dna = dca.GetDNA();
        foreach (var k in new[] { "eyeSize", "noseWidth", "noseSize", "jawsSize", "headWidth", "lipsSize", "noseFlatten", "eyeSpacing", "chinSize", "chinPronounced", "cheekPronounced", "foreheadSize" })
            if (dna.ContainsKey(k)) dna[k].Set(0.5f);
        foreach (var kv in l.Dna) if (dna.ContainsKey(kv.Key)) dna[kv.Key].Set(kv.Value); else Debug.Log("[spike] no dna " + kv.Key);
        foreach (var n in new[] { "Skin", "FaceSkin", "BodySkin" }) dca.SetColor(n, l.Skin);
        foreach (var n in new[] { "Hair", "Brows" }) dca.SetColor(n, l.HairColor);
        dca.umaData.Dirty(true, true, true);
        ((UMAGeneratorBuiltin)dca.umaGenerator).GenerateSingleUMA(dca.umaData, false);
        var after = dca.GetDNA();
        Debug.Log("[spike] " + l.Name + " eyeSize=" + after["eyeSize"].Get() + " headWidth=" + after["headWidth"].Get());
        tStep = EditorApplication.timeSinceStartup;
    }

    static void Tick()
    {
        frames++;
        double now = EditorApplication.timeSinceStartup;
        if (now - t0 > 600) { Debug.LogError("[spike] timeout"); EditorApplication.Exit(2); return; }
        if (now - tStep < 4) return;
        try
        {
            if (idx >= looks.Count) { Debug.Log("[spike] done"); EditorApplication.Exit(0); return; }
            if (phase == 0) { Apply(looks[idx]); phase = 1; return; }
            if (dca.RendererCount == 0) return;
            if (phase == 1) { Customize(looks[idx]); phase = 2; return; }
            if (idx == 0) Debug.Log("[spike] colors: " + string.Join(", ", dca.ActiveColors.Select(c => c.Name)));
            Capture(looks[idx].Name);
            idx++; phase = 0;
        }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(3); }
    }

    static void Capture(string name)
    {
        foreach (var camName in new[] { "FaceCam", "ChestCam" })
        {
            var go = GameObject.Find(camName);
            if (go == null) continue;
            var cam = go.GetComponent<Camera>();
            var rt = new RenderTexture(768, 768, 24) { antiAliasing = 4 };
            var old = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(768, 768, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 768, 768), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(outDir, name + "-" + camName + ".png"), tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = old;
            UnityEngine.Object.DestroyImmediate(rt);
        }
        Debug.Log("[spike] captured " + name);
    }
}

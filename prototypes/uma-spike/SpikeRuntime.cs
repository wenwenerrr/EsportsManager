using System.Collections;
using System.Collections.Generic;
using System.IO;
using UMA;
using UMA.CharacterSystem;
using UnityEngine;

public class SpikeRuntime : MonoBehaviour
{
    public static string OutDir = "/tmp/spike";

    sealed class Look
    {
        public string Name, Hair, Brows, Face, Chest = "male_tshirt_white_Recipe", Beard;
        public string Skin, HairColor;
        public Dictionary<string, float> Dna = new Dictionary<string, float>();
    }

    static Color C(string hex) { ColorUtility.TryParseHtmlString(hex, out var c); return c; }

    bool updated;
    Camera myCam;

    IEnumerator Start()
    {
        var args = System.Environment.GetCommandLineArgs();
        int ai = System.Array.IndexOf(args, "-spikeOut");
        if (ai >= 0 && ai + 1 < args.Length) OutDir = args[ai + 1];
        var looks = new List<Look>
        {
            new Look { Name = "ea1-cool", Hair = "Hair_MessyRightPart_Recipe", Brows = "Eyebrows_Average_Average", Face = "Adult_M_Wardrobe", Skin = "#F3DACB", HairColor = "#141212", Chest = "male_jacket_hive_Recipe",
                Dna = { ["eyeDepth"] = 0.3f, ["nosePronounced"] = 0.38f, ["noseSize"] = 0.42f, ["noseWidth"] = 0.45f, ["noseFlatten"] = 0.55f, ["cheekPronounced"] = 0.45f, ["lowCheekPronounced"] = 0.4f, ["mandibleSize"] = 0.42f, ["BrowPosition"] = 0.45f, ["jawsSize"] = 0.32f, ["chinSize"] = 0.36f, ["eyeRotation"] = 0.6f, ["eyeSize"] = 0.55f, ["headWidth"] = 0.46f, ["lipsSize"] = 0.48f } },
            new Look { Name = "ea2-gentle", Hair = "bb_male_haircut_Recipe", Brows = "Eyebrows_Thin_Average", Face = "Adult_M_Wardrobe", Skin = "#F1D5C3", HairColor = "#141212", Chest = "male_tshirt_white_Recipe",
                Dna = { ["eyeDepth"] = 0.3f, ["nosePronounced"] = 0.38f, ["noseSize"] = 0.42f, ["noseWidth"] = 0.45f, ["noseFlatten"] = 0.55f, ["cheekPronounced"] = 0.45f, ["lowCheekPronounced"] = 0.4f, ["mandibleSize"] = 0.42f, ["BrowPosition"] = 0.45f, ["jawsSize"] = 0.38f, ["chinSize"] = 0.4f, ["eyeRotation"] = 0.52f, ["eyeSize"] = 0.6f, ["headWidth"] = 0.47f, ["lipsSize"] = 0.55f } },
            new Look { Name = "ea3-youth", Hair = "Hair_MessyPomp_Recipe", Brows = "Eyebrows_Average_Average", Face = "Adult_M_Wardrobe", Skin = "#F5DDCF", HairColor = "#141212", Chest = "male_hoodie_grey_Recipe",
                Dna = { ["eyeDepth"] = 0.3f, ["nosePronounced"] = 0.38f, ["noseSize"] = 0.42f, ["noseWidth"] = 0.45f, ["noseFlatten"] = 0.55f, ["cheekPronounced"] = 0.45f, ["lowCheekPronounced"] = 0.4f, ["mandibleSize"] = 0.42f, ["BrowPosition"] = 0.45f, ["jawsSize"] = 0.35f, ["chinSize"] = 0.38f, ["eyeRotation"] = 0.55f, ["eyeSize"] = 0.63f, ["headWidth"] = 0.45f, ["mouthSize"] = 0.45f } },
            new Look { Name = "ea4-sharp", Hair = "bb_Male_Military_Hair_Recipe", Brows = "Eyebrows_Bushy_Average", Face = "Adult_M_Wardrobe", Skin = "#E9C7AE", HairColor = "#141212", Chest = "male_tshirt_white_Recipe",
                Dna = { ["eyeDepth"] = 0.3f, ["nosePronounced"] = 0.38f, ["noseSize"] = 0.42f, ["noseWidth"] = 0.45f, ["noseFlatten"] = 0.55f, ["cheekPronounced"] = 0.45f, ["lowCheekPronounced"] = 0.4f, ["mandibleSize"] = 0.42f, ["BrowPosition"] = 0.45f, ["jawsSize"] = 0.5f, ["chinSize"] = 0.45f, ["eyeRotation"] = 0.62f, ["eyeSize"] = 0.5f, ["headWidth"] = 0.5f, ["nosePronounced"] = 0.48f } },
            new Look { Name = "ea5-plain", Hair = "Hair_VeryShort_Recipe", Brows = "Eyebrows_Thin_Average", Face = "Adult_M_Wardrobe", Skin = "#E6C0A4", HairColor = "#141212", Chest = "male_tshirt_white_Recipe",
                Dna = { ["eyeDepth"] = 0.3f, ["nosePronounced"] = 0.38f, ["noseSize"] = 0.42f, ["noseWidth"] = 0.45f, ["noseFlatten"] = 0.55f, ["cheekPronounced"] = 0.45f, ["lowCheekPronounced"] = 0.4f, ["mandibleSize"] = 0.42f, ["BrowPosition"] = 0.45f, ["jawsSize"] = 0.62f, ["chinSize"] = 0.55f, ["eyeSize"] = 0.38f, ["headWidth"] = 0.62f, ["noseWidth"] = 0.62f, ["lipsSize"] = 0.42f } },
            new Look { Name = "ea0-default", Hair = "bb_male_haircut_Recipe", Brows = "Eyebrows_Average_Average", Face = "Adult_M_Wardrobe", Skin = "#F1D5C3", HairColor = "#141212" },
        };
        foreach (var x in FindObjectsByType<DynamicCharacterAvatar>(FindObjectsInactive.Include)) Debug.Log("[spike] DCA " + x.name + " active=" + x.gameObject.activeInHierarchy + " pos=" + x.transform.position);
        foreach (var x in FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Exclude)) Debug.Log("[spike] SMR " + x.name + " parent=" + (x.transform.root.name) + " enabled=" + x.enabled + " mat=" + (x.sharedMaterial ? x.sharedMaterial.name + "/" + x.sharedMaterial.shader.name : "null"));
        foreach (var x in FindObjectsByType<Camera>(FindObjectsInactive.Exclude)) Debug.Log("[spike] CAM " + x.name + " pos=" + x.transform.position + " rt=" + (x.targetTexture ? x.targetTexture.name : "-"));
        var dca = FindFirstObjectByType<DynamicCharacterAvatar>();
        Directory.CreateDirectory(OutDir);
        dca.CharacterUpdated.AddListener(_ => updated = true);
        yield return null;
        if (System.Array.IndexOf(args, "-spikeDiag") >= 0)
        {
            dca.ChangeRace("Human Male 3.0", true);
            dca.BuildCharacter(true);
            float tt = 0; while (!updated && tt < 30) { tt += Time.unscaledDeltaTime; yield return null; }
            var sb = new System.Text.StringBuilder();
            foreach (var sd in dca.umaData.umaRecipe.slotDataList)
            {
                if (sd == null || sd.asset == null || sd.asset.meshData == null) continue;
                var md = sd.asset.meshData;
                var b = new Bounds(); bool first = true;
                if (md.vertices != null) foreach (var v in md.vertices) { if (first) { b = new Bounds(v, Vector3.zero); first = false; } else b.Encapsulate(v); }
                sb.AppendLine("SLOT " + sd.slotName + " verts=" + (md.vertices == null ? 0 : md.vertices.Length) + " bounds=" + b.center.ToString("F3") + " size=" + b.size.ToString("F3"));
                if (md.bindPoses != null && md.umaBones != null)
                    for (int i = 0; i < md.bindPoses.Length && i < md.boneNameHashes.Length; i++)
                    {
                        string bn = null; foreach (var ub in md.umaBones) if (ub.hash == md.boneNameHashes[i]) bn = ub.name;
                        if (bn != null && (bn.Contains("Eye") || bn.Contains("Brow") || bn.Contains("Nose") || bn.Contains("Head") || bn.Contains("Cheek") || bn.Contains("Lip") || bn.Contains("Jaw") || bn.Contains("Mouth")))
                            sb.AppendLine("  BONE " + bn + " pos=" + md.bindPoses[i].inverse.MultiplyPoint3x4(Vector3.zero).ToString("F4"));
                    }
            }
            File.WriteAllText(Path.Combine(OutDir, "slots.txt"), sb.ToString());
            Debug.Log("[spike] diag written");
#if UNITY_EDITOR
            UnityEditor.EditorApplication.Exit(0);
#endif
            yield break;
        }
        bool sculptMode = System.Array.IndexOf(args, "-spikeSculpt") >= 0;
        MeshModifier sculpt = null;
        UMATextRecipe baseRecipe = null;
        var jobs = new List<(Look, int)>();
        if (sculptMode) { foreach (var l0 in looks.GetRange(0, 3)) { l0.Dna.Remove("eyeRotation"); jobs.Add((l0, 0)); jobs.Add((l0, 1)); } }
        else foreach (var l0 in looks) jobs.Add((l0, -1));
        foreach (var (l, variant) in jobs)
        {
            if (variant >= 0)
            {
                if (sculpt == null)
                {
                    dca.ChangeRace("Human Male 3.0", true);
                    dca.BuildCharacter(true);
                    float t0 = 0; while (!updated && t0 < 30) { t0 += Time.unscaledDeltaTime; yield return null; }
                    foreach (var sd in dca.umaData.umaRecipe.slotDataList)
                        if (sd != null && sd.slotName.StartsWith("UMA30_Body_UDIM1001")) sculpt = Sculpt.Build(sd.asset, sd.slotName);
                    baseRecipe = dca.activeRace.racedata.baseRaceRecipe as UMATextRecipe;
                    Debug.Log("[spike] sculpt built: " + Sculpt.Report);
                }
                baseRecipe.MeshModifiers.Remove(sculpt);
                if (variant == 1) baseRecipe.MeshModifiers.Add(sculpt);
            }
            updated = false;
            dca.ChangeRace("Human Male 3.0", true);
            dca.ClearSlots();
            foreach (var r in new[] { l.Hair, l.Brows, l.Face, l.Chest, l.Beard, "male_sportpants_grey_Recipe" })
                if (!string.IsNullOrEmpty(r)) dca.SetSlot(r);
            foreach (var n in new[] { "Skin", "FaceSkin", "BodySkin" }) dca.SetColor(n, C(l.Skin));
            foreach (var n in new[] { "Hair", "Brows" }) dca.SetColor(n, C(l.HairColor));
            dca.SetColor("Eyes", C("#4A3020"));
            dca.BuildCharacter(true);
            float t = 0; while (!updated && t < 30) { t += Time.unscaledDeltaTime; yield return null; }
            updated = false;
            var dna = dca.GetDNA();
            foreach (var kv in l.Dna) if (dna.ContainsKey(kv.Key)) dna[kv.Key].Set(kv.Value); else Debug.Log("[spike] no dna " + kv.Key);
            dca.ForceUpdate(true, false, false);
            t = 0; while (!updated && t < 30) { t += Time.unscaledDeltaTime; yield return null; }
            for (int i = 0; i < 10; i++) yield return null;
            foreach (var r in dca.GetComponentsInChildren<SkinnedMeshRenderer>())
                foreach (var m in r.materials)
                {
                    if (m == null || !m.shader.name.Contains("Realistic Skin")) continue;
                    m.SetFloat("_OilLobeWeight", 0.08f); m.SetFloat("_OilSmoothness", 0.45f);
                    m.SetFloat("_BumpScale", 0.45f); m.SetFloat("_DiffuseNormalStrength", 0.25f); m.SetFloat("_SSSBlend", 1f);
                }
            yield return null;
            Debug.Log("[spike] built " + l.Name + " updated=" + updated + " renderers=" + dca.RendererCount + " race=" + dca.activeRace.name);
            foreach (var x in dca.GetComponentsInChildren<SkinnedMeshRenderer>()) Debug.Log("[spike]   smr " + x.name + " mats=" + string.Join(",", System.Array.ConvertAll(x.sharedMaterials, m => m ? m.name + "/" + m.shader.name + " tex=" + (m.mainTexture ? m.mainTexture.name : "none") : "null")));
            var head = dca.umaData.GetBoneGameObject("Head");
            if (head != null && myCam == null)
            {
                myCam = new GameObject("SpikeCam").AddComponent<Camera>();
                myCam.fieldOfView = 22f;
                myCam.clearFlags = CameraClearFlags.SolidColor;
                myCam.backgroundColor = new Color(0.78f, 0.83f, 0.87f);
            }
            if (head != null)
            {
                var hp = head.transform.position + new Vector3(0, 0.07f, 0);
                var dir = head.transform.parent != null ? dca.transform.forward : Vector3.forward;
                var mc = Camera.main != null ? Camera.main.transform.position : hp + dir;
                var toMain = mc - hp; toMain.y = 0; toMain.Normalize();
                dir = Vector3.Dot(dir, toMain) < 0 ? -dir : dir;
                myCam.transform.position = hp + dir * 1.25f + new Vector3(0, 0.02f, 0);
                myCam.transform.LookAt(hp - new Vector3(0, 0.03f, 0));
            }
            else Debug.Log("[spike] no head bone");
            string nm = l.Name + (variant < 0 ? "" : variant == 0 ? "-before" : "-after");
            Capture(nm);
            if (head != null && variant >= 0)
            {
                var hp = head.transform.position + new Vector3(0, 0.07f, 0);
                var dir = myCam.transform.position - hp; dir.y = 0; dir.Normalize();
                myCam.transform.position = hp + dir * 0.6f;
                myCam.transform.LookAt(hp - new Vector3(0, 0.0f, 0));
                yield return null;
                Capture(nm + "-close");
            }
        }
        if (baseRecipe != null) baseRecipe.MeshModifiers.Remove(sculpt);
        Debug.Log("[spike] done");
#if UNITY_EDITOR
        UnityEditor.EditorApplication.Exit(0);
#endif
    }

    void Capture(string name)
    {
        foreach (var camName in new[] { "SpikeCam" })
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
            Directory.CreateDirectory(OutDir);
            File.WriteAllBytes(Path.Combine(OutDir, name + "-" + camName + ".png"), tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = old;
            Destroy(rt);
        }
    }
}

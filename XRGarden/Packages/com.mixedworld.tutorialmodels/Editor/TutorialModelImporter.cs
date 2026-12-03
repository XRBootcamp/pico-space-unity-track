using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Polyfork;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace MixedWorld.TutorialModels.Editor
{
    /// <summary>
    /// Imports the models listed in tutorial-models.json:
    /// 1. bakes each Polyfork asset with its knobs through the connector's local module baker
    ///    (choice knobs such as a flower's growth stage only exist there; it also spends no remix budget),
    /// 2. groups the triangles by colour slot - Polyfork colours live in vertex colours, which Unity's
    ///    URP Lit/Unlit ignore - and drops the slots listed in "remove",
    /// 3. writes one mesh (a submesh per slot) and one URP Lit material per slot with stable GUIDs,
    /// 4. creates the prefab that references them (or updates it, keeping its GUID); that prefab is
    ///    committed, the generated assets are not, so scenes keep working for everyone after they import.
    /// </summary>
    public static class TutorialModelImporter
    {
        public enum Status { Ok, Warning, Error }

        public sealed class Result
        {
            public string Key;
            public Status Status;
            public readonly List<string> Messages = new List<string>();
        }

        public static bool IsRunning { get; private set; }
        public static event Action Finished;

        const string TempFolderName = "_import";

        /// <summary>True when the generated mesh of this model exists.</summary>
        public static bool IsImported(TutorialModelsConfig config, TutorialModel model)
            => File.Exists(MeshPath(config, model));

        public static async Task<List<Result>> ImportAllAsync(TutorialModelsConfig config)
        {
            var results = new List<Result>();
            if (IsRunning || config == null) return results;
            IsRunning = true;
            var client = new PolyforkClient();
            IPolyforkJsRuntime js = null;
            try
            {
                PolyforkQuarantineFix.Apply();
                js = PolyforkJsRuntimeProvider.TryCreate();
                if (js == null)
                {
                    var r = new Result { Key = "Polyfork", Status = Status.Error };
                    r.Messages.Add("Polyfork's local baker (QuickJS) could not start. See the Console for the reason. " +
                                   "On macOS, if the project was downloaded as a ZIP, restart Unity once so the " +
                                   "quarantine fix can take effect.");
                    results.Add(r);
                    return results;
                }
                var baker = new PolyforkLocalBaker(js, client);
                for (int i = 0; i < config.models.Count; i++)
                {
                    var model = config.models[i];
                    EditorUtility.DisplayProgressBar("Tutorial Models", $"{model.key} ({model.id})", (float)i / config.models.Count);
                    results.Add(await ImportOneAsync(config, model, client, baker));
                }
                AssetDatabase.SaveAssets();
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                AssetDatabase.DeleteAsset(TempFolder(config));
                js?.Dispose();
                IsRunning = false;
                Finished?.Invoke();
            }
            foreach (var r in results)
            {
                var text = $"[Tutorial Models] {r.Key}: {r.Status}" + (r.Messages.Count > 0 ? "\n  " + string.Join("\n  ", r.Messages) : "");
                if (r.Status == Status.Error) Debug.LogError(text);
                else if (r.Status == Status.Warning) Debug.LogWarning(text);
                else Debug.Log(text);
            }
            return results;
        }

        static async Task<Result> ImportOneAsync(TutorialModelsConfig config, TutorialModel model, PolyforkClient client, PolyforkLocalBaker baker)
        {
            var result = new Result { Key = model.key };
            GameObject baked = null;
            try
            {
                var asset = await client.GetAssetAsync(model.id);
                if (asset == null) return Fail(result, $"Polyfork asset '{model.id}' not found.");
                if (!asset.Free) return Fail(result, $"'{model.id}' is not a free asset - tutorials may only use free assets.");
                var schema = await client.GetParamsAsync(model.id);
                if (schema == null) return Fail(result, $"No parameter schema for '{model.id}'.");
                if (model.rev != 0 && schema.Rev != model.rev)
                    Warn(result, $"Polyfork updated '{model.id}' after this tutorial was written (rev {model.rev} → {schema.Rev}). It may look slightly different.");
                if (!baker.CanBake(asset, schema)) return Fail(result, $"'{model.id}' cannot be baked locally.");

                var geometry = GeometryKnobs(model, schema, result);
                baked = await baker.BakeAsync(new PolyforkBakeRequest(asset, schema, geometry));
                if (baked == null) return Fail(result, "The bake returned nothing.");
                baked.hideFlags = HideFlags.HideAndDontSave;

                var slotColors = SlotColors(model, schema, result);
                var mesh = BuildMesh(model, schema, baked, slotColors.Keys.ToList(), result, out var order, out var extraColors);
                foreach (var extra in extraColors) slotColors[extra.Key] = extra.Value;
                var materials = order.Select(slot => WriteAsset(CreateMaterial(model, slot, slotColors[slot]),
                    MaterialPath(config, model, slot), StableGuid(model.key + "/material/" + slot), config)).ToArray();
                mesh = WriteAsset(mesh, MeshPath(config, model), StableGuid(model.key + "/mesh"), config);
                EnsurePrefab(config, model, mesh, materials, result);
                if (result.Status == Status.Ok)
                    result.Messages.Add($"{mesh.triangles.Length / 3} triangles, {order.Count} materials");
            }
            catch (Exception e)
            {
                Fail(result, e.Message);
                Debug.LogException(e);
            }
            finally
            {
                if (baked != null) Object.DestroyImmediate(baked);
            }
            return result;
        }

        // ------------------------------------------------------------------ knobs and colours

        /// <summary>Geometry knobs go to the baker; colours are applied to the materials instead.</summary>
        static PolyforkKnobValues GeometryKnobs(TutorialModel model, PolyforkParams schema, Result result)
        {
            var values = new PolyforkKnobValues();
            if (model.knobs == null) return values;
            foreach (var property in model.knobs.Properties())
            {
                if (!schema.Knobs.TryGetValue(property.Name, out var knob))
                {
                    Warn(result, $"Unknown knob '{property.Name}' ignored.");
                    continue;
                }
                if (knob.Type == PolyforkKnobType.Color || property.Name == "colorway") continue;
                switch (property.Value.Type)
                {
                    case JTokenType.Integer:
                    case JTokenType.Float: values.SetNumber(property.Name, property.Value.Value<float>()); break;
                    case JTokenType.Boolean: values.SetBool(property.Name, property.Value.Value<bool>()); break;
                    default: values.SetChoice(property.Name, property.Value.Value<string>()); break;
                }
            }
            return values;
        }

        /// <summary>Slot name → sRGB colour: schema defaults, then the colorway preset, then single colour knobs.</summary>
        static Dictionary<string, Color> SlotColors(TutorialModel model, PolyforkParams schema, Result result)
        {
            var colors = schema.DefaultSlotColors();
            if (model.knobs == null) return colors;
            var colorway = model.knobs.Value<string>("colorway");
            if (!string.IsNullOrEmpty(colorway))
            {
                if (schema.TryGetPreset(colorway, out var preset))
                {
                    foreach (var pair in preset)
                        if (colors.ContainsKey(pair.Key) && PolyforkParams.TryParseHex(pair.Value, out var c)) colors[pair.Key] = c;
                }
                else Warn(result, $"Unknown colorway '{colorway}' ignored.");
            }
            foreach (var property in model.knobs.Properties())
                if (colors.ContainsKey(property.Name) && PolyforkParams.TryParseHex(property.Value.Value<string>(), out var c))
                    colors[property.Name] = c;
            return colors;
        }

        // ------------------------------------------------------------------ mesh

        /// <summary>
        /// Merges every baked mesh into one, a submesh per colour slot. Each Polyfork face has one flat
        /// colour, usually one of the asset's default slot colours, so a face belongs to the slot whose
        /// default colour is nearest. Some knobs recolour zones outside that palette (e.g. the sunflower's
        /// autumn season); such faces keep their own colour as an extra slot named after it ("x68584a").
        /// Vertex colours are not kept: the PICO Spatial renderer ignores COLOR_0 on lit materials.
        /// </summary>
        static Mesh BuildMesh(TutorialModel model, PolyforkParams schema, GameObject baked, List<string> slotNames, Result result,
                              out List<string> order, out Dictionary<string, Color> extraColors)
        {
            const float paletteTolerance = 0.0004f; // squared distance; slot colours match to float precision
            var extras = new Dictionary<string, Color>();
            extraColors = extras;
            var defaults = schema.DefaultSlotColors();
            var names = slotNames.Where(defaults.ContainsKey).ToList();
            var srgb = names.Select(n => defaults[n]).ToArray();
            var linear = srgb.Select(c => c.linear).ToArray();
            var filters = baked.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null).ToList();
            // glTF stores linear vertex colours; accept sRGB too, whichever matches better (as the connector does)
            var targets = Distance(filters, linear) <= Distance(filters, srgb) ? linear : srgb;

            var removed = new HashSet<string>(model.remove ?? new List<string>());
            foreach (var slot in removed.Where(s => !defaults.ContainsKey(s)))
                Warn(result, $"'remove' lists unknown colour slot '{slot}'.");

            var faces = new Dictionary<string, List<(Vector3 p, Vector3 n)>>();
            var root = baked.transform.worldToLocalMatrix;
            foreach (var filter in filters)
            {
                var source = filter.sharedMesh;
                var colors = source.colors;
                if (colors == null || colors.Length == 0) { Warn(result, $"Mesh '{source.name}' has no vertex colours, skipped."); continue; }
                var vertices = source.vertices;
                var normals = source.normals;
                var toRoot = root * filter.transform.localToWorldMatrix;
                var normalMatrix = toRoot.inverse.transpose;
                bool mirrored = toRoot.determinant < 0f;
                for (int sub = 0; sub < source.subMeshCount; sub++)
                {
                    var tris = source.GetTriangles(sub);
                    for (int t = 0; t + 2 < tris.Length; t += 3)
                    {
                        var c = (colors[tris[t]] + colors[tris[t + 1]] + colors[tris[t + 2]]) / 3f;
                        int nearest = Nearest(c, targets);
                        var slot = names[nearest];
                        if (SquaredDistance(c, targets[nearest]) > paletteTolerance)
                        {
                            var srgbColor = targets == linear ? c.gamma : c;
                            srgbColor.a = 1f;
                            slot = "x" + ColorUtility.ToHtmlStringRGB(srgbColor).ToLowerInvariant();
                            extras[slot] = srgbColor;
                        }
                        if (removed.Contains(slot)) continue;
                        if (!faces.TryGetValue(slot, out var list)) faces[slot] = list = new List<(Vector3, Vector3)>();
                        for (int k = 0; k < 3; k++)
                        {
                            int i = tris[t + (mirrored && k > 0 ? 3 - k : k)]; // keep winding when the node mirrors
                            var p = toRoot.MultiplyPoint3x4(vertices[i]) * model.scale;
                            var n = normals.Length > i ? normalMatrix.MultiplyVector(normals[i]).normalized : Vector3.up;
                            list.Add((p, n));
                        }
                    }
                }
            }

            var slotOrder = (model.slots != null && model.slots.Count > 0 ? model.slots : names.Where(faces.ContainsKey)).ToList();
            foreach (var extra in faces.Keys.Where(s => !slotOrder.Contains(s) && !extras.ContainsKey(s)).ToList())
            {
                Warn(result, $"Colour slot '{extra}' is not in 'slots' - appended; the committed prefab may lack its material.");
                slotOrder.Add(extra);
            }
            var offPalette = extras.Keys.Where(s => faces.ContainsKey(s) && !slotOrder.Contains(s)).OrderBy(s => s).ToList();
            if (offPalette.Count > 0)
            {
                result.Messages.Add($"{offPalette.Count} colour(s) outside the slot palette kept as own materials: {string.Join(", ", offPalette)}");
                slotOrder.AddRange(offPalette);
            }
            foreach (var missing in slotOrder.Where(s => !defaults.ContainsKey(s) && !extras.ContainsKey(s)))
                Warn(result, $"'slots' lists unknown colour slot '{missing}'.");
            // Only slots that have faces: an empty submesh breaks PICO's glTF exporter
            // ("Accessors - int[] can not have a count of 0").
            order = slotOrder.Where(s => (defaults.ContainsKey(s) || extras.ContainsKey(s)) && faces.ContainsKey(s)).ToList();

            var mesh = new Mesh { name = model.key };
            var allPositions = new List<Vector3>();
            var allNormals = new List<Vector3>();
            foreach (var slot in order)
                if (faces.TryGetValue(slot, out var list))
                    foreach (var (p, n) in list) { allPositions.Add(p); allNormals.Add(n); }
            mesh.indexFormat = allPositions.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(allPositions);
            mesh.SetNormals(allNormals);
            mesh.subMeshCount = order.Count;
            int start = 0;
            for (int s = 0; s < order.Count; s++)
            {
                int count = faces.TryGetValue(order[s], out var list) ? list.Count : 0;
                mesh.SetTriangles(Enumerable.Range(start, count).ToArray(), s, false);
                start += count;
            }
            mesh.RecalculateBounds();
            return mesh;
        }

        static int Nearest(Color c, Color[] targets)
        {
            int best = 0;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < targets.Length; i++)
            {
                float d = (c.r - targets[i].r) * (c.r - targets[i].r) + (c.g - targets[i].g) * (c.g - targets[i].g) + (c.b - targets[i].b) * (c.b - targets[i].b);
                if (d < bestDistance) { bestDistance = d; best = i; }
            }
            return best;
        }

        static float SquaredDistance(Color a, Color b)
            => (a.r - b.r) * (a.r - b.r) + (a.g - b.g) * (a.g - b.g) + (a.b - b.b) * (a.b - b.b);

        static float Distance(List<MeshFilter> filters, Color[] targets)
        {
            float sum = 0f;
            foreach (var f in filters)
                foreach (var c in f.sharedMesh.colors)
                {
                    var t = targets[Nearest(c, targets)];
                    sum += Mathf.Abs(c.r - t.r) + Mathf.Abs(c.g - t.g) + Mathf.Abs(c.b - t.b);
                }
            return sum;
        }

        // ------------------------------------------------------------------ materials and prefab

        static Material CreateMaterial(TutorialModel model, string slot, Color srgb)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var material = new Material(shader) { name = model.key + "_" + slot };
            // PICO's exporter writes _BaseColor unconverted into glTF's baseColorFactor, which glTF defines as linear,
            // so an sRGB colour arrives too light and washed out on the device. Storing the linear value makes the
            // device show the Polyfork colour; in the Unity editor the models look darker than on the device.
            material.SetColor("_BaseColor", srgb.linear);
            material.SetFloat("_Smoothness", 0.15f);
            material.SetFloat("_Metallic", 0f);
            return material;
        }

        /// <summary>
        /// Creates the prefab, or points an existing one at the new mesh and materials (its GUID stays, so scene
        /// references survive). It only holds references, so it can be committed.
        /// </summary>
        static void EnsurePrefab(TutorialModelsConfig config, TutorialModel model, Mesh mesh, Material[] materials, Result result)
        {
            var path = PrefabPath(config, model);
            if (File.Exists(path))
            {
                var contents = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var filter = contents.GetComponentInChildren<MeshFilter>(true);
                    var renderer = contents.GetComponentInChildren<MeshRenderer>(true);
                    if (filter == null || renderer == null)
                    {
                        Warn(result, $"Prefab {path} has no mesh renderer - delete it and import again.");
                        return;
                    }
                    if (filter.sharedMesh == mesh && renderer.sharedMaterials.SequenceEqual(materials)) return;
                    filter.sharedMesh = mesh;
                    renderer.sharedMaterials = materials;
                    PrefabUtility.SaveAsPrefabAsset(contents, path);
                    result.Messages.Add("updated prefab " + path + " (commit it)");
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(contents);
                }
                return;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var root = new GameObject(model.key);
            var child = new GameObject("Model");
            child.transform.SetParent(root.transform, false);
            child.AddComponent<MeshFilter>().sharedMesh = mesh;
            var meshRenderer = child.AddComponent<MeshRenderer>();
            meshRenderer.sharedMaterials = materials;
            meshRenderer.shadowCastingMode = ShadowCastingMode.Off; // PICO Spatial: no lighting/shadows on MeshRenderers
            meshRenderer.receiveShadows = false;
            meshRenderer.lightProbeUsage = LightProbeUsage.Off;
            meshRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            result.Messages.Add("created prefab " + path + " (commit it)");
        }

        // ------------------------------------------------------------------ stable assets

        /// <summary>
        /// Writes an asset under a fixed GUID. Mesh and material are main assets, whose file IDs are fixed
        /// by type, so references from committed prefabs resolve on every machine after the import.
        /// </summary>
        static T WriteAsset<T>(T asset, string path, string guid, TutorialModelsConfig config) where T : Object
        {
            // The temp file gets the final file name (in a folder of its own): CreateAsset names the object after
            // its file, and that name is what participants see in the Inspector.
            string tempDir = TempFolder(config) + "/" + guid;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            Directory.CreateDirectory(tempDir);
            AssetDatabase.Refresh();
            string temp = tempDir + "/" + Path.GetFileName(path);
            AssetDatabase.CreateAsset(asset, temp);
            AssetDatabase.SaveAssets();
            if (File.Exists(path)) AssetDatabase.DeleteAsset(path);
            File.Copy(temp, path, true);
            var meta = Regex.Replace(File.ReadAllText(temp + ".meta"), @"guid: [0-9a-f]{32}", "guid: " + guid);
            File.WriteAllText(path + ".meta", meta);
            AssetDatabase.DeleteAsset(tempDir);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            return AssetDatabase.LoadAssetAtPath<T>(path);
        }

        static string StableGuid(string text)
        {
            using (var md5 = MD5.Create())
                return string.Concat(md5.ComputeHash(Encoding.UTF8.GetBytes("mixedworld.tutorialmodels/" + text)).Select(b => b.ToString("x2")));
        }

        static string MeshPath(TutorialModelsConfig c, TutorialModel m) => $"{c.outputFolder}/{m.key}.asset";
        static string MaterialPath(TutorialModelsConfig c, TutorialModel m, string slot) => $"{c.outputFolder}/Materials/{m.key}_{slot}.mat";
        static string PrefabPath(TutorialModelsConfig c, TutorialModel m) => $"{c.prefabFolder}/{m.key}.prefab";
        static string TempFolder(TutorialModelsConfig c) => $"{c.outputFolder}/{TempFolderName}";

        static Result Fail(Result r, string message) { r.Status = Status.Error; r.Messages.Add(message); return r; }

        static void Warn(Result r, string message)
        {
            if (r.Status == Status.Ok) r.Status = Status.Warning;
            r.Messages.Add(message);
        }
    }
}

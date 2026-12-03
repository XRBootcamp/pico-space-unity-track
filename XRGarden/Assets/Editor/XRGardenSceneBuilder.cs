// Builds the XRGarden Shared Space scene: the planter bed with its planting spots, a header bar and the bridge that
// receives finished tasks from XRTodo.
// The plant models come from the Tutorial Portal (Assets → Import); import them first.
// Re-runnable: existing generated objects are replaced. Menu: XRGarden/...
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using ByteDance.PICO.SpatialAdapter;
using ByteDance.PICO.SpatialAdapter.Component;
using XRGarden;

public static class XRGardenSceneBuilder
{
    const string ModelDir = "Assets/Tutorial/Models";
    const string SharedScenePath = "Assets/Scenes/SampleScene.unity";

    // Spot grid of the bed.
    const int Columns = 3;
    const int Rows = 4;
    // Planter bed in the 1×1×1 m Shared Space volume: 0.6 m wide, flattened to 0.25 m so it doesn't look bulky.
    static readonly Vector3 PlanterScale = new Vector3(0.8f, 0.5f, 0.8f);
    // Shared Space volume (Spatial Camera, constrained, 1×1×1 m): content outside it is clipped.
    const float VolumeSize = 1f;
    // The garden starts a bit smaller than the largest scale that fits into the volume.
    const float StartScale = 0.8f;

    // UI: same look as XRTodo (XRI Starter Assets sprites and palette, see XRTodoSceneBuilder).
    const float PanelCorner = 0.03f;
    const float OutlineGrow = 0.0008f;
    const float LeftTextShift = 0.052f;
    const float TextZ = -0.003f;
    static readonly Color XriOutline = new Color(0.08235294f, 0.08235294f, 0.08235294f);
    static readonly Color XriPanel = new Color(0.09411765f, 0.09411765f, 0.09411765f, 0.92f);
    static readonly Color TextColor = Color.white;
    static readonly Color Transparent = new Color(0, 0, 0, 0);
    static Sprite s_Round;
    static Sprite s_Outline;

    [MenuItem("XRGarden/Build Scene")]
    public static void BuildAll()
    {
        BuildSharedSpaceScene();
        RegisterScenes();
        Debug.Log("[XRGarden] Build done.");
    }

    // ------------------------------------------------------- shared space scene

    static void BuildSharedSpaceScene()
    {
        var scene = EditorSceneManager.OpenScene(SharedScenePath, OpenSceneMode.Single);
        DestroyIfExists("Garden");
        DestroyIfExists("GardenBridge");
        DestroyIfExists("GardenUI");
        DestroyIfExists("EventSystem");
        EnsureMainCamera(new Vector3(0f, 0f, -1.5f));

        // Constrained camera: Dimensions 1x1x1 centered on the camera → floor at y = -0.5
        var garden = new GameObject("Garden");
        garden.transform.position = new Vector3(0f, -0.5f, 0f);

        var planter = (GameObject)PrefabUtility.InstantiatePrefab(Model("PlanterBed"), scene);
        planter.transform.SetParent(garden.transform, false);
        planter.transform.localScale = PlanterScale;
        var soil = SoilBounds(planter, garden.transform);

        // Plants stand on the soil surface; the planting area keeps a margin to the rim.
        var plants = new GameObject("Plants");
        plants.transform.SetParent(garden.transform, false);
        plants.transform.localPosition = new Vector3(soil.center.x, soil.max.y, soil.center.z);

        var manager = garden.AddComponent<GardenManager>();
        manager.plantParent = plants.transform;
        manager.bedSize = new Vector2(soil.size.x, soil.size.z) * 0.85f;
        manager.columns = Columns;
        manager.rows = Rows;
        manager.seedPrefab = Model("Seed");
        manager.seedScale = 0.7f;
        manager.plants = new List<PlantDefinition>
        {
            Def(PlantKind.Wildflower, 1f), // up to 0.35 m
            Def(PlantKind.Cornflower, 1f), // up to 0.32 m
            Def(PlantKind.Sunflower,  1f), // up to 0.54 m
        };

        // Receives task-done broadcasts from other apps (name must match the UnitySendMessage target)
        var bridge = new GameObject("GardenBridge").AddComponent<GardenBridge>();
        bridge.garden = manager;

        // Tallest thing in the bed at scale 1: soil surface + the tallest plant model.
        float contentTop = soil.max.y;
        foreach (var def in manager.plants)
            foreach (var stage in def.stages)
                contentTop = Mathf.Max(contentTop, soil.max.y + ModelHeight(stage) * def.scale);

        // Header bar just above the tallest plant, in front of the bed. The largest scale that keeps bed, plants and
        // bar inside the volume (PICO clips everything outside) limits the start scale.
        LoadXriSprites();
        const float w = 0.62f, h = 0.1f, pad = 0.025f, bh = 0.06f, by = (h - bh) * 0.5f;
        var uiAnchor = new Vector3(0f, contentTop + 0.02f + h * 0.5f, -0.36f);
        var planterSize = planter.GetComponentInChildren<Renderer>().bounds.size; // garden is still at scale 1 here
        float maxScale = Mathf.Min((VolumeSize - h * 0.5f - 0.01f) / uiAnchor.y,
                                   0.95f * VolumeSize / Mathf.Max(planterSize.x, planterSize.z));
        garden.transform.localScale = Vector3.one * Mathf.Min(StartScale, maxScale);
        var ui = UIPanel("GardenUI", garden.transform.TransformPoint(uiAnchor), new Vector2(w, h));

        Debug.Log($"[XRGarden] content top {contentTop:F2} m, max scale {maxScale:F2}, start scale {garden.transform.localScale.x:F2}");
        LeftText(ui, "Header", "XRGarden", 30, pad, by, 0.22f, bh, TextColor);

        EnsureEventSystem();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[XRGarden] Shared Space scene built: " + SharedScenePath);
    }

    static void RegisterScenes()
    {
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(SharedScenePath, true) };
    }

    // ---------------------------------------------------------------- helpers

    // Models are named <Kind><stage>, e.g. Sunflower3 (see Assets/Tutorial/tutorial-models.json).
    static PlantDefinition Def(PlantKind kind, float scale)
    {
        var stages = new GameObject[GardenCycle.SeedHeadStage];
        for (int i = 0; i < stages.Length; i++) stages[i] = Model(kind.ToString() + (i + 1));
        return new PlantDefinition { kind = kind, stages = stages, scale = scale };
    }

    // Height of a model prefab above its pivot (the models stand on their pivot).
    static float ModelHeight(GameObject prefab)
    {
        float top = 0f;
        foreach (var filter in prefab.GetComponentsInChildren<MeshFilter>(true))
            if (filter.sharedMesh != null) top = Mathf.Max(top, filter.sharedMesh.bounds.max.y * filter.transform.localScale.y);
        return top;
    }

    static GameObject Model(string key)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelDir + "/" + key + ".prefab");
        if (prefab == null) throw new Exception("Tutorial model missing: " + ModelDir + "/" + key + ".prefab");
        return prefab;
    }

    // Bounds of the planter's soil surface (colour slot "bed") in the space of 'space'.
    static Bounds SoilBounds(GameObject planter, Transform space)
    {
        var filter = planter.GetComponentInChildren<MeshFilter>();
        var renderer = planter.GetComponentInChildren<MeshRenderer>();
        if (filter == null || filter.sharedMesh == null)
            throw new Exception("PlanterBed has no mesh – run Tutorial → Import Tutorial Models first.");
        int soilIndex = Array.FindIndex(renderer.sharedMaterials, m => m != null && AssetDatabase.GetAssetPath(m).EndsWith("_bed.mat"));
        if (soilIndex < 0) throw new Exception("PlanterBed has no 'bed' (soil) material.");
        var local = filter.sharedMesh.GetSubMesh(soilIndex).bounds;
        var min = space.InverseTransformPoint(filter.transform.TransformPoint(local.min));
        var max = space.InverseTransformPoint(filter.transform.TransformPoint(local.max));
        var bounds = new Bounds((min + max) * 0.5f, Vector3.zero);
        bounds.Encapsulate(min);
        bounds.Encapsulate(max);
        return bounds;
    }

    static void DestroyIfExists(string name)
    {
        foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
            if (go.name == name) UnityEngine.Object.DestroyImmediate(go);
    }

    // SpatialAdapter project validation requires exactly one enabled camera tagged MainCamera per scene.
    static void EnsureMainCamera(Vector3 position)
    {
        DestroyIfExists("Main Camera");
        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        camGo.transform.position = position;
        camGo.AddComponent<Camera>().clearFlags = CameraClearFlags.SolidColor;
    }

    static void EnsureEventSystem()
    {
        if (UnityEngine.Object.FindFirstObjectByType<EventSystem>() != null) return;
        var es = new GameObject("EventSystem");
        es.AddComponent<EventSystem>();
        es.AddComponent<InputSystemUIInputModule>();
    }

    // ------------------------------------------------------------------ XRI-style UI (as in XRTodo)

    static void LoadXriSprites()
    {
        s_Round = FindXriSprite("Round Radius 4");
        s_Outline = FindXriSprite("Round Radius 4 Outline");
        if (s_Round == null || s_Outline == null)
            throw new Exception("XRI Starter Assets sprites not found – import the XR Interaction Toolkit 'Starter Assets' sample.");
    }

    static Sprite FindXriSprite(string name)
    {
        foreach (var guid in AssetDatabase.FindAssets(name + " t:Sprite"))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            if (path.Contains("Starter Assets") && Path.GetFileNameWithoutExtension(path) == name)
                return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
        return null;
    }

    // World-space canvas in meters (PICO Spatial requires World Space) with the dark rounded XRI panel.
    static GameObject UIPanel(string name, Vector3 position, Vector2 size)
    {
        var canvasGo = new GameObject(name, typeof(RectTransform));
        canvasGo.transform.position = position;
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvasGo.AddComponent<GraphicRaycaster>();
        canvasGo.GetComponent<RectTransform>().sizeDelta = size;
        var panel = new GameObject("Panel", typeof(RectTransform));
        panel.transform.SetParent(canvasGo.transform, false);
        var img = Sliced(panel, s_Round, XriPanel, PanelCorner);
        img.raycastTarget = false;
        Stretch(img.rectTransform);
        return canvasGo;
    }

    static Image Sliced(GameObject go, Sprite sprite, Color color, float corner)
    {
        var img = go.AddComponent<Image>();
        img.sprite = sprite;
        img.type = Image.Type.Sliced;
        img.color = color;
        // canvas reference PPU (100) = sprite PPU (100): border px / multiplier = corner size in meters
        img.pixelsPerUnitMultiplier = sprite.border.x / corner;
        return img;
    }

    static void AddOutline(GameObject parent, float corner)
    {
        var go = new GameObject("Outline", typeof(RectTransform));
        go.transform.SetParent(parent.transform, false);
        var img = Sliced(go, s_Outline, XriOutline, corner);
        img.raycastTarget = false;
        var rt = img.rectTransform;
        Stretch(rt);
        rt.offsetMin = new Vector2(-OutlineGrow, -OutlineGrow);
        rt.offsetMax = new Vector2(OutlineGrow, OutlineGrow);
    }

    static SpatialAdapterNativeText LeftText(GameObject parent, string name, string text, int size, float x, float y, float w, float h, Color color)
    {
        var slot = Box(parent, x, y, w, h);
        slot.name = name;
        var t = NativeText(slot, "Text", text, size, TextJustification.Left, new Vector3(-w * 0.5f + LeftTextShift, 0f, TextZ));
        t.TextColor = color;
        return t;
    }

    // PICO native text; background made transparent (default is an opaque white box).
    static SpatialAdapterNativeText NativeText(GameObject parent, string name, string text, int size, TextJustification just, Vector3 localPos)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        go.transform.localPosition = localPos;
        var t = go.AddComponent<SpatialAdapterNativeText>();
        t.Text = text;
        t.TextSize = size;
        t.TextColor = TextColor;
        t.Justification = just;
        t.BackgroundColor = Transparent;
        return t;
    }

    // Element placed from the canvas' top-left corner (x right, y down, meters). Pivot stays centered so
    // labels and the BoxCollider (both at local origin) sit in the middle of the element.
    static GameObject Box(GameObject parent, float x, float y, float w, float h)
    {
        var go = new GameObject("Box", typeof(RectTransform));
        go.transform.SetParent(parent.transform, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(w, h);
        rt.anchoredPosition = new Vector2(x + w * 0.5f, -(y + h * 0.5f));
        return go;
    }

    static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
    }
}

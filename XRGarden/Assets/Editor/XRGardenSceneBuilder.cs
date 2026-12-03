// Builds the XRGarden scenes: the Shared Space garden (planter bed, header bar with scale and Full Space buttons, the
// bridge that receives finished tasks from XRTodo) and the Full Space environment (giant flowers around the user).
// The plant models come from the Tutorial Portal (Assets → Import); import them first.
// Re-runnable: existing generated objects are replaced. Menu: XRGarden/Build Scenes
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Unity.XR.CoreUtils;
using ByteDance.PICO.SpatialAdapter;
using ByteDance.PICO.SpatialAdapter.Component;
using XRGarden;

public static class XRGardenSceneBuilder
{
    const string ModelDir = "Assets/Tutorial/Models";
    const string SharedScenePath = "Assets/Scenes/SampleScene.unity";
    const string FullScenePath = "Assets/Scenes/GardenFullSpace.unity";
    const string StageCameraPrefab = "Packages/com.bytedance.pico.xr/BuildingBlocks/Prefabs/Spatial Camera For Stage Space.prefab";
    const string StageCameraBlockName = "[Building Block] Add Spatial Camera For Stage Space";

    // Same spot grid in both scenes – GardenCycle is shared between them.
    const int Columns = 3;
    const int Rows = 4;
    // Planter bed in the 1×1×1 m Shared Space volume: 0.6 m wide, flattened to 0.25 m so it doesn't look bulky.
    static readonly Vector3 PlanterScale = new Vector3(0.8f, 0.5f, 0.8f);
    // Shared Space volume (Spatial Camera, constrained, 1×1×1 m): content outside it is clipped.
    const float VolumeSize = 1f;
    // The garden starts a bit smaller than the largest scale that fits, so "+" has room.
    const float StartScale = 0.8f;
    // Full Space: the same plants, unnaturally big – as tall as trees (sunflower ~3 m).
    const float GiantScale = 6f;

    // UI: same look as XRTodo (XRI Starter Assets sprites and palette, see XRTodoSceneBuilder).
    const float PanelCorner = 0.03f;
    const float CardCorner = 0.012f;
    const float OutlineGrow = 0.0008f;
    const float LeftTextShift = 0.052f;
    const float TextZ = -0.003f;
    static readonly Color XriBlue = new Color(0.1254902f, 0.5882353f, 0.9529412f);
    static readonly Color XriToggleOff = new Color(0.1792453f, 0.1792453f, 0.1792453f);
    static readonly Color XriOutline = new Color(0.08235294f, 0.08235294f, 0.08235294f);
    static readonly Color XriPanel = new Color(0.09411765f, 0.09411765f, 0.09411765f, 0.92f);
    static readonly Color SubtleText = new Color(0.78f, 0.82f, 0.88f);
    static readonly Color TextColor = Color.white;
    static readonly Color Transparent = new Color(0, 0, 0, 0);
    static Sprite s_Round;
    static Sprite s_Outline;

    [MenuItem("XRGarden/Build Scenes")]
    public static void BuildAll()
    {
        BuildSharedSpaceScene();
        BuildFullSpaceScene();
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
        manager.layout = GardenManager.Layout.Bed;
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

        // Tallest thing in the bed at scale 1: soil surface + the tallest plant model.
        float contentTop = soil.max.y;
        foreach (var def in manager.plants)
            foreach (var stage in def.stages)
                contentTop = Mathf.Max(contentTop, soil.max.y + ModelHeight(stage) * def.scale);

        var switcher = garden.AddComponent<SceneSwitcher>();

        // Receives task-done broadcasts from other apps (name must match the UnitySendMessage target)
        var bridge = new GameObject("GardenBridge").AddComponent<GardenBridge>();
        bridge.garden = manager;

        // Header bar just above the tallest plant, in front of the bed. It follows the garden's scale (position only),
        // and the largest scale keeps bed, plants and bar inside the volume.
        LoadXriSprites();
        const float w = 0.62f, h = 0.1f, pad = 0.025f, bh = 0.06f, by = (h - bh) * 0.5f;
        var uiAnchor = new Vector3(0f, contentTop + 0.02f + h * 0.5f, -0.36f);
        var planterSize = planter.GetComponentInChildren<Renderer>().bounds.size; // garden is still at scale 1 here
        float maxScale = Mathf.Min((VolumeSize - h * 0.5f - 0.01f) / uiAnchor.y,
                                   0.95f * VolumeSize / Mathf.Max(planterSize.x, planterSize.z));
        garden.transform.localScale = Vector3.one * Mathf.Min(StartScale, maxScale);
        var ui = UIPanel("GardenUI", garden.transform.TransformPoint(uiAnchor), new Vector2(w, h));

        var scaler = garden.AddComponent<GardenScaler>();
        scaler.target = garden.transform;
        scaler.minScale = 0.3f;
        scaler.maxScale = maxScale;
        scaler.follower = ui.transform;
        scaler.followerAnchor = uiAnchor;
        Debug.Log($"[XRGarden] content top {contentTop:F2} m, max scale {maxScale:F2}, start scale {garden.transform.localScale.x:F2}");
        LeftText(ui, "Header", "XRGarden", 30, pad, by, 0.22f, bh, TextColor);
        float x = w - pad - 0.18f;
        var full = XriButton(ui, "Btn_FullSpace", "Full Space", Box(ui, x, by, 0.18f, bh), XriBlue, 22);
        UnityEventTools.AddVoidPersistentListener(full.onClick, switcher.LoadFullSpace);
        x -= 0.01f + 0.07f;
        var up = XriButton(ui, "Btn_ScaleUp", "+", Box(ui, x, by, 0.07f, bh), XriToggleOff, 26);
        UnityEventTools.AddFloatPersistentListener(up.onClick, scaler.ScaleBy, 1.25f);
        x -= 0.01f + 0.07f;
        var down = XriButton(ui, "Btn_ScaleDown", "−", Box(ui, x, by, 0.07f, bh), XriToggleOff, 26);
        UnityEventTools.AddFloatPersistentListener(down.onClick, scaler.ScaleBy, 0.8f);

        EnsureEventSystem();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[XRGarden] Shared Space scene built: " + SharedScenePath);
    }

    // --------------------------------------------------------- full space scene

    static void BuildFullSpaceScene()
    {
        Scene scene = File.Exists(FullScenePath)
            ? EditorSceneManager.OpenScene(FullScenePath, OpenSceneMode.Single)
            : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        DestroyIfExists("Environment");
        DestroyIfExists("FullSpaceUI");
        DestroyIfExists("EventSystem");
        DestroyIfExists("Directional Light");
        DestroyIfExists("XR Origin");
        DestroyIfExists(StageCameraBlockName);

        // Same construct the "Add Spatial Camera For Stage Space" building block creates
        var block = new GameObject(StageCameraBlockName);
        var camPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(StageCameraPrefab);
        if (camPrefab == null) throw new Exception("Stage camera prefab not found: " + StageCameraPrefab);
        var cam = UnityEngine.Object.Instantiate(camPrefab, block.transform);
        cam.name = camPrefab.name;
        cam.transform.localPosition = Vector3.zero;
        cam.transform.localRotation = Quaternion.identity;
        cam.transform.localScale = Vector3.one;

        // Editor preview only – PICO Spatial does its own lighting on device.
        var light = new GameObject("Directional Light").AddComponent<Light>();
        light.type = LightType.Directional;
        light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

        // XR Origin: required by PICO for tracking in Unconstrained mode (XR Hands data).
        // Its camera doubles as the scene's MainCamera (SpatialAdapter validation wants exactly one).
        BuildXROrigin();

        // Unconstrained: 1 unit = 1 m, stage origin at floor level. The garden grows as giant flowers in a ring around the user.
        var env = new GameObject("Environment");
        var plants = new GameObject("Plants");
        plants.transform.SetParent(env.transform, false);

        var manager = env.AddComponent<GardenManager>();
        manager.plantParent = plants.transform;
        manager.layout = GardenManager.Layout.Ring;
        manager.ringRadius = new Vector2(2f, 5f);
        manager.columns = Columns;
        manager.rows = Rows;
        manager.seedPrefab = Model("Seed");
        manager.seedScale = 0.7f * GiantScale;
        manager.plants = new List<PlantDefinition>
        {
            Def(PlantKind.Wildflower, GiantScale), // up to 2.1 m
            Def(PlantKind.Cornflower, GiantScale), // up to 1.9 m
            Def(PlantKind.Sunflower,  GiantScale), // up to 3.2 m
        };

        // No GardenBridge here: entering Full Space closes all other apps, so XRTodo can't send anything.
        var switcher = env.AddComponent<SceneSwitcher>();
        var fist = env.AddComponent<FistToExitFullSpace>();
        fist.switcher = switcher;

        LoadXriSprites();
        var ui = UIPanel("FullSpaceUI", new Vector3(0f, 1.3f, 1.2f), new Vector2(0.5f, 0.17f));
        var back = XriButton(ui, "Btn_Back", "Back to Shared Space", Box(ui, 0.03f, 0.025f, 0.44f, 0.07f), XriBlue, 22);
        UnityEventTools.AddVoidPersistentListener(back.onClick, switcher.LoadSharedSpace);
        var hint = NativeText(Box(ui, 0.03f, 0.11f, 0.44f, 0.04f), "Hint", "Right fist = back to Shared Space", 18,
                              TextJustification.Center, new Vector3(0f, 0f, TextZ));
        hint.TextColor = SubtleText;

        EnsureEventSystem();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, FullScenePath);
        Debug.Log("[XRGarden] Full Space scene built: " + FullScenePath);
    }

    static void RegisterScenes()
    {
        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene(SharedScenePath, true),
            new EditorBuildSettingsScene(FullScenePath, true),
        };
        Debug.Log("[XRGarden] Build settings: SampleScene (0), GardenFullSpace (1)");
    }

    // Minimal XR Origin as described in the PICO Spatial docs: the Unity camera stays disabled,
    // the SpatialCamera renders. Tracking origin = Floor (stage origin is at ground level).
    static GameObject BuildXROrigin()
    {
        var originGo = new GameObject("XR Origin");
        var offset = new GameObject("Camera Offset");
        offset.transform.SetParent(originGo.transform, false);
        var camGo = new GameObject("Main Camera");
        camGo.transform.SetParent(offset.transform, false);
        camGo.tag = "MainCamera";
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;

        var origin = originGo.AddComponent<XROrigin>();
        origin.CameraFloorOffsetObject = offset;
        origin.Camera = cam;
        origin.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Floor;
        return originGo;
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

    // XRI TextButton rebuilt for PICO Spatial: Transition = None, color baked into the Image,
    // collider for Spatial Input, PICO native text label (uGUI Text with dynamic fonts is rejected by the exporter).
    static Button XriButton(GameObject parent, string name, string label, GameObject go, Color color, int textSize)
    {
        go.name = name;
        var size = go.GetComponent<RectTransform>().sizeDelta;
        Sliced(go, s_Round, color, CardCorner);
        AddOutline(go, CardCorner);
        var btn = go.AddComponent<Button>();
        btn.transition = Selectable.Transition.None;
        var col = go.AddComponent<BoxCollider>();
        col.size = new Vector3(size.x, size.y, 0.01f);
        NativeText(go, "Label", label, textSize, TextJustification.Center, new Vector3(0f, 0f, TextZ));
        return btn;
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

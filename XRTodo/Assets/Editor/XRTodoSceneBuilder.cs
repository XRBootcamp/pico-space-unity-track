// Builds the XRTodo scene: paged task list on a world-space canvas in meters, a row prefab and the
// "new task" section with system-keyboard input and difficulty segments. Look follows the XR Interaction
// Toolkit Starter Assets UI (sprites + palette of TextButton / Text Toggle / Scroll UI Sample), rebuilt from
// parts because PICO Spatial does not support what the sample prefabs rely on (color-tint transitions,
// masks, TMP font styles). Requires the XRI "Starter Assets" sample. Menu: XRTodo/Build Scene
using System.IO;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using ByteDance.PICO.SpatialAdapter;
using ByteDance.PICO.SpatialAdapter.Component;
using XRTodo;

public static class XRTodoSceneBuilder
{
    const string ScenePath = "Assets/Scenes/SampleScene.unity";
    const string RowPrefabPath = "Assets/XRTodo/Prefabs/TaskRow.prefab";

    // All sizes in meters (canvas scale 1). The Constrained camera box is 1x1x1 around the origin.
    const float PanelWidth = 0.90f;
    const float Pad = 0.04f;
    const float InnerWidth = PanelWidth - 2f * Pad;
    const float RowHeight = 0.085f;
    const float RowSpacing = 0.012f;
    const int RowsPerPage = 4;
    const float ListTop = 0.205f;
    const float ListHeight = RowsPerPage * RowHeight + (RowsPerPage - 1) * RowSpacing;
    const float FormTop = ListTop + ListHeight + 0.02f;
    const float PanelHeight = FormTop + 0.23f + Pad;

    // Rounded corners: XRI sprites have an 8 px 9-slice border; pixelsPerUnitMultiplier maps it to meters.
    const float PanelCorner = 0.03f;
    const float CardCorner = 0.012f;
    const float OutlineGrow = 0.0008f;

    // Native text: left-justified text starts about this far left of its origin (measured in the PICO
    // Emulator); centered text is centered on the origin.
    const float LeftTextShift = 0.052f;
    const float TextInset = 0.025f;
    const float TextZ = -0.003f;

    // XRI Starter Assets palette (TextButton / Text Toggle / Scroll UI Sample)
    static readonly Color XriBlue = new Color(0.1254902f, 0.5882353f, 0.9529412f);
    static readonly Color XriToggleOff = new Color(0.1792453f, 0.1792453f, 0.1792453f);
    static readonly Color XriOutline = new Color(0.08235294f, 0.08235294f, 0.08235294f);
    static readonly Color XriPanel = new Color(0.09411765f, 0.09411765f, 0.09411765f, 0.92f);
    static readonly Color XriSeparator = new Color(0.9411765f, 0.9411765f, 0.9411765f, 0.5f);
    static readonly Color FieldColor = new Color(0.12f, 0.12f, 0.12f);
    static readonly Color DoneCardColor = new Color(0.14f, 0.3f, 0.18f);
    static readonly Color OffColor = new Color(0.3f, 0.3f, 0.3f);
    static readonly Color PagerOffColor = new Color(0.11f, 0.11f, 0.11f);
    static readonly Color SubtleText = new Color(0.78f, 0.82f, 0.88f);
    static readonly Color StarColor = new Color(0.98f, 0.78f, 0.25f);
    static readonly Color TextColor = Color.white;
    static readonly Color Transparent = new Color(0, 0, 0, 0);

    static readonly Vector2 Left = new Vector2(0f, 0.5f);
    static readonly Vector2 Right = new Vector2(1f, 0.5f);
    static readonly Vector2 Center = new Vector2(0.5f, 0.5f);

    static Sprite s_Round;
    static Sprite s_Outline;

    [MenuItem("XRTodo/Build Scene")]
    public static void BuildAll()
    {
        s_Round = FindXriSprite("Round Radius 4");
        s_Outline = FindXriSprite("Round Radius 4 Outline");
        if (s_Round == null || s_Outline == null)
        {
            Debug.LogError("[XRTodo] XRI Starter Assets sprites not found – import the sample " +
                           "'Starter Assets' of XR Interaction Toolkit first (Package Manager > Samples).");
            return;
        }
        var rowPrefab = BuildRowPrefab();
        BuildScene(rowPrefab);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        Debug.Log("[XRTodo] done");
    }

    // ------------------------------------------------------------------ row prefab

    static TaskRow BuildRowPrefab()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(RowPrefabPath));
        var row = new GameObject("TaskRow", typeof(RectTransform));
        var rt = row.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f); // TodoListController places rows top-down
        rt.pivot = Center;
        rt.sizeDelta = new Vector2(InnerWidth, RowHeight);

        var card = Card(row, "Card", XriToggleOff, CardCorner);
        Stretch(card.rectTransform);

        var title = NativeText(row, "Title", "Task", 28, TextJustification.Left,
            new Vector3(-InnerWidth * 0.5f + TextInset + LeftTextShift, 0f, TextZ));
        const float doneWidth = 0.15f;
        var stars = NativeText(row, "Stars", "★", 26, TextJustification.Center,
            new Vector3(InnerWidth * 0.5f - 0.02f - doneWidth - 0.075f, 0f, TextZ));
        stars.TextColor = StarColor;
        var done = XriButton(row, "DoneBtn", "Done", Right, new Vector2(-0.02f, 0f), new Vector2(doneWidth, 0.06f), XriBlue, 24);

        var comp = row.AddComponent<TaskRow>();
        comp.titleText = title;
        comp.starsText = stars;
        comp.doneLabel = done.GetComponentInChildren<SpatialAdapterNativeText>();
        comp.doneButton = done;
        comp.doneCard = Overlay(row, "DoneCard", DoneCardColor, siblingIndex: 1); // right above the card, below the texts
        comp.doneButtonOff = Overlay(done.gameObject, "Off", OffColor);

        var prefab = PrefabUtility.SaveAsPrefabAsset(row, RowPrefabPath);
        Object.DestroyImmediate(row);
        return prefab.GetComponent<TaskRow>();
    }

    // ------------------------------------------------------------------ scene

    static void BuildScene(TaskRow rowPrefab)
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        DestroyIfExists("TodoUI");
        DestroyIfExists("TodoList");
        DestroyIfExists("EventSystem");
        DestroyIfExists("Main Camera");
        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        camGo.AddComponent<Camera>().clearFlags = CameraClearFlags.SolidColor;
        camGo.transform.position = new Vector3(0f, 0f, -1.5f);

        // Canvas in meters, slightly towards the user inside the container
        var canvasGo = new GameObject("TodoUI", typeof(RectTransform));
        canvasGo.transform.position = new Vector3(0f, 0.0f, -0.1f);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvasGo.AddComponent<GraphicRaycaster>();
        canvasGo.GetComponent<RectTransform>().sizeDelta = new Vector2(PanelWidth, PanelHeight);

        var panel = Card(canvasGo, "Panel", XriPanel, PanelCorner, outline: false);
        Stretch(panel.rectTransform);

        var listGo = new GameObject("TodoList");
        var list = listGo.AddComponent<TodoListController>();
        list.rowPrefab = rowPrefab;
        list.rowsPerPage = RowsPerPage;
        list.rowHeight = RowHeight;
        list.rowSpacing = RowSpacing;

        // header: app name; below it the Open / Completed tabs (with counts) and the pager 1/2 ▲ ▼ on the right
        LeftText(canvasGo, "Header", "XRTodo", 40, Pad, 0.035f, 0.4f, 0.06f, TextColor);
        const float tabY = 0.11f, tabH = 0.05f, openW = 0.17f, completedW = 0.24f;
        var openTab = XriButton(canvasGo, "OpenTab", "Open", Box(canvasGo, Pad, tabY, openW, tabH), XriToggleOff, 20);
        var completedTab = XriButton(canvasGo, "CompletedTab", "Completed", Box(canvasGo, Pad + openW + 0.01f, tabY, completedW, tabH), XriToggleOff, 20);
        UnityEventTools.AddIntPersistentListener(openTab.onClick, list.ShowView, (int)TodoListController.View.Open);
        UnityEventTools.AddIntPersistentListener(completedTab.onClick, list.ShowView, (int)TodoListController.View.Completed);
        list.openTabLabel = openTab.GetComponentInChildren<SpatialAdapterNativeText>();
        list.completedTabLabel = completedTab.GetComponentInChildren<SpatialAdapterNativeText>();
        list.openTabSelected = Overlay(openTab.gameObject, "Selected", XriBlue);
        list.completedTabSelected = Overlay(completedTab.gameObject, "Selected", XriBlue);

        const float pagerW = 0.06f;
        var down = XriButton(canvasGo, "PageDown", "▼", Box(canvasGo, Pad + InnerWidth - pagerW, tabY, pagerW, tabH), XriToggleOff, 22);
        var up = XriButton(canvasGo, "PageUp", "▲", Box(canvasGo, Pad + InnerWidth - 2f * pagerW - 0.01f, tabY, pagerW, tabH), XriToggleOff, 22);
        UnityEventTools.AddIntPersistentListener(up.onClick, list.ChangePage, -1);
        UnityEventTools.AddIntPersistentListener(down.onClick, list.ChangePage, 1);
        list.pageUpOff = Overlay(up.gameObject, "Off", PagerOffColor);
        list.pageDownOff = Overlay(down.gameObject, "Off", PagerOffColor);
        var pageSlot = Box(canvasGo, Pad + InnerWidth - 2f * pagerW - 0.13f, tabY, 0.11f, tabH);
        pageSlot.name = "PageText";
        list.pageText = NativeText(pageSlot, "Label", "1 / 1", 20, TextJustification.Center, new Vector3(0f, 0f, TextZ));
        list.pageText.TextColor = SubtleText;

        Separator(canvasGo, "Separator", ListTop - 0.02f);

        // list area: rows are instantiated here and positioned by TodoListController
        var listArea = Box(canvasGo, Pad, ListTop, InnerWidth, ListHeight);
        listArea.name = "ListArea";
        list.listArea = listArea.GetComponent<RectTransform>();
        list.emptyText = NativeText(listArea, "EmptyText", "", 22, TextJustification.Center,
            new Vector3(0f, ListHeight * 0.5f - RowHeight * 0.5f, TextZ));
        list.emptyText.TextColor = SubtleText;

        Separator(canvasGo, "Separator", FormTop);

        // new task: name field (system keyboard), ★/★★/★★★ segments, "+ Add"
        LeftText(canvasGo, "FormLabel", "New task", 20, Pad, FormTop + 0.015f, 0.4f, 0.035f, SubtleText);
        var nameBtn = XriButton(canvasGo, "NameField", "", Box(canvasGo, Pad, FormTop + 0.055f, InnerWidth, 0.075f), FieldColor, 24);
        var nameDisplay = nameBtn.GetComponentInChildren<SpatialAdapterNativeText>();
        nameDisplay.Justification = TextJustification.Left;
        nameDisplay.transform.localPosition = new Vector3(-InnerWidth * 0.5f + TextInset + LeftTextShift, 0f, TextZ);
        list.nameDisplay = nameDisplay;
        UnityEventTools.AddVoidPersistentListener(nameBtn.onClick, list.OpenKeyboard);

        const float segW = 0.13f, segGap = 0.01f, rowY = FormTop + 0.145f, rowH = 0.07f;
        for (int d = 1; d <= 3; d++)
        {
            float x = Pad + (d - 1) * (segW + segGap);
            var b = XriButton(canvasGo, "Diff" + d, new string('★', d), Box(canvasGo, x, rowY, segW, rowH), XriToggleOff, 22);
            UnityEventTools.AddIntPersistentListener(b.onClick, list.SetDifficulty, d);
            list.difficultySelected[d - 1] = Overlay(b.gameObject, "Selected", XriBlue);
        }
        const float plusW = 0.26f;
        var plus = XriButton(canvasGo, "PlusBtn", "+  Add", Box(canvasGo, Pad + InnerWidth - plusW, rowY, plusW, rowH), XriBlue, 24);
        UnityEventTools.AddVoidPersistentListener(plus.onClick, list.AddFromInput);

        EnsureEventSystem();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    // ------------------------------------------------------------------ XRI-style elements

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

    // Rounded fill (XRI "Round Radius 4") plus the dark rim of the sample buttons ("Round Radius 4 Outline").
    static Image Card(GameObject parent, string name, Color color, float corner, bool outline = true)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent.transform, false);
        var img = Sliced(go, s_Round, color, corner);
        if (outline) AddOutline(go, corner);
        return img;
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

    // State layer (selected / done / disabled): PICO Spatial does not sync Image.color changes at runtime,
    // but it does sync SetActive. Built active so it is part of the export, the runtime scripts hide it on start.
    // It must be a sibling of the texts it lies under: PICO draws the UI level by level, and a layer one level
    // deeper than a text is drawn after it – the text's transparent box then cuts a hole into the layer.
    // Index 0 puts it under the button's outline and label.
    static GameObject Overlay(GameObject parent, string name, Color color, int siblingIndex = 0)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent.transform, false);
        go.transform.SetSiblingIndex(siblingIndex);
        var img = Sliced(go, s_Round, color, CardCorner);
        img.raycastTarget = false;
        Stretch(img.rectTransform);
        return go;
    }

    // XRI TextButton rebuilt for PICO Spatial: Transition = None (hover comes from the Spatial Adapter
    // UI hover effect), color baked into the Image, collider for Spatial Input, native text label.
    static Button XriButton(GameObject parent, string name, string label, Vector2 anchor, Vector2 offset, Vector2 size, Color color, int textSize)
        => XriButton(parent, name, label, Anchored(parent, name, anchor, offset, size), color, textSize);

    static Button XriButton(GameObject parent, string name, string label, GameObject go, Color color, int textSize)
    {
        go.name = name;
        var size = go.GetComponent<RectTransform>().sizeDelta;
        Sliced(go, s_Round, color, CardCorner);
        AddOutline(go, CardCorner);
        var btn = go.AddComponent<Button>();
        btn.transition = Selectable.Transition.None;
        Collider(go, size);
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

    static void Separator(GameObject parent, string name, float y)
    {
        var go = Box(parent, Pad, y, InnerWidth, 0.002f);
        go.name = name;
        go.AddComponent<Image>().color = XriSeparator;
    }

    // ------------------------------------------------------------------ helpers

    static void DestroyIfExists(string name)
    {
        foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
            if (go.name == name) Object.DestroyImmediate(go);
    }

    static void EnsureEventSystem()
    {
        if (Object.FindFirstObjectByType<EventSystem>() != null) return;
        var es = new GameObject("EventSystem");
        es.AddComponent<EventSystem>();
        es.AddComponent<InputSystemUIInputModule>();
    }

    static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
    }

    // PICO Spatial: UI elements need a collider to receive pinch/gaze events.
    static void Collider(GameObject go, Vector2 size)
    {
        var col = go.AddComponent<BoxCollider>();
        col.size = new Vector3(size.x, size.y, 0.01f);
    }

    // Element placed from the canvas' top-left corner (x right, y down, meters). Pivot stays centered so
    // labels and the BoxCollider (both at local origin) sit in the middle of the element.
    static GameObject Box(GameObject parent, float x, float y, float w, float h)
    {
        var go = new GameObject("Box", typeof(RectTransform));
        go.transform.SetParent(parent.transform, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = Center;
        rt.sizeDelta = new Vector2(w, h);
        rt.anchoredPosition = new Vector2(x + w * 0.5f, -(y + h * 0.5f));
        return go;
    }

    // RectTransform pinned to an edge/corner of its parent. Pivot stays centered; `offset` is measured from
    // the anchored edge to the element's nearest edge.
    static GameObject Anchored(GameObject parent, string name, Vector2 anchor, Vector2 offset, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent.transform, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchor; rt.anchorMax = anchor;
        rt.pivot = Center;
        rt.sizeDelta = size;
        rt.anchoredPosition = new Vector2(
            offset.x + (0.5f - anchor.x) * size.x,
            offset.y + (0.5f - anchor.y) * size.y);
        return go;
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
}

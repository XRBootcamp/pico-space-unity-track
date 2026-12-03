using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using ByteDance.PICO.SpatialAdapter.Component;

namespace XRTodo
{
    /// <summary>
    /// Paged to-do list with two views: "Open" (tasks still to do) and "Completed". New tasks are entered via
    /// the system keyboard (Unity TouchScreenKeyboard → Android IME), get a difficulty (1–3) and are appended.
    /// PICO Spatial does not clip UI masks, so instead of a ScrollRect only the rows of the current page are
    /// active; ▲/▼ switch pages. Image.color changes are not synced at runtime either, so selected/disabled
    /// states are coloured layers that get shown or hidden.
    /// Three sample tasks are created on start.
    /// </summary>
    public class TodoListController : MonoBehaviour
    {
        public enum View { Open, Completed }

        [Header("Wiring (set by the scene builder)")]
        [Tooltip("Rows are placed top-down inside this rect (anchored to its top edge).")]
        public RectTransform listArea;
        public TaskRow rowPrefab;
        public SpatialAdapterNativeText nameDisplay;
        public SpatialAdapterNativeText pageText;
        [Tooltip("Shown in the list area when the current view has no tasks.")]
        public SpatialAdapterNativeText emptyText;
        [Tooltip("Labels of the Open / Completed tabs (they show the counts).")]
        public SpatialAdapterNativeText openTabLabel;
        public SpatialAdapterNativeText completedTabLabel;
        [Tooltip("Blue layers over the Open / Completed tabs, shown on the selected one.")]
        public GameObject openTabSelected;
        public GameObject completedTabSelected;
        [Tooltip("Dark layers over ▲/▼, shown when there is no page in that direction.")]
        public GameObject pageUpOff;
        public GameObject pageDownOff;
        [Tooltip("Blue layers over ★ / ★★ / ★★★, shown on the selected one.")]
        public GameObject[] difficultySelected = new GameObject[3];

        [Header("Layout (meters, set by the scene builder)")]
        public int rowsPerPage = 4;
        public float rowHeight = 0.085f;
        public float rowSpacing = 0.012f;

        [Header("Look")]
        public Color placeholderColor = new Color(0.6f, 0.6f, 0.6f);
        public string placeholder = "Tap here to type a new task …";

        readonly List<TaskRow> m_Rows = new List<TaskRow>();
        TouchScreenKeyboard m_Keyboard;
        string m_PendingName = "";
        int m_Difficulty = 1;
        int m_NextId = 1;
        View m_View = View.Open;
        int m_Page;

        void Start()
        {
            AddTask("Buy groceries", 1);
            AddTask("Clean the flat", 2);
            AddTask("Do the taxes", 3);
            SetDifficulty(1);
            RefreshNameDisplay();
            ShowView((int)View.Open);
        }

        void Update()
        {
            if (m_Keyboard == null) return;
            m_PendingName = m_Keyboard.text;
            RefreshNameDisplay();
            if (m_Keyboard.status != TouchScreenKeyboard.Status.Visible)
                m_Keyboard = null; // Done / Canceled / LostFocus
        }

        /// <summary>Name field: opens the system keyboard.</summary>
        public void OpenKeyboard()
        {
            Debug.Log("[XRTodo] NameBtn clicked");
            if (TouchScreenKeyboard.isSupported)
            {
                m_Keyboard = TouchScreenKeyboard.Open(m_PendingName, TouchScreenKeyboardType.Default,
                    false, false, false, false, placeholder);
            }
            else
            {
                m_PendingName = "Task " + m_NextId; // editor fallback (no IME)
                RefreshNameDisplay();
            }
        }

        /// <summary>Difficulty segments ★ / ★★ / ★★★.</summary>
        public void SetDifficulty(int difficulty)
        {
            Debug.Log("[XRTodo] difficulty " + difficulty);
            m_Difficulty = Mathf.Clamp(difficulty, 1, 3);
            for (int i = 0; i < difficultySelected.Length; i++)
                if (difficultySelected[i] != null)
                    difficultySelected[i].SetActive(i + 1 == m_Difficulty);
        }

        /// <summary>"+ Add" button: adds the pending task and shows the last page of the Open view.</summary>
        public void AddFromInput()
        {
            Debug.Log("[XRTodo] Plus clicked, pending='" + m_PendingName + "'");
            string title = m_PendingName.Trim();
            if (title.Length == 0) { OpenKeyboard(); return; }
            AddTask(title, m_Difficulty);
            m_PendingName = "";
            RefreshNameDisplay();
            m_View = View.Open;
            ShowPage(int.MaxValue); // clamped to the last page
        }

        /// <summary>Open / Completed tabs: 0 = Open, 1 = Completed.</summary>
        public void ShowView(int view)
        {
            Debug.Log("[XRTodo] view " + (View)view);
            m_View = (View)view;
            ShowPage(0);
        }

        /// <summary>▲/▼ buttons: -1 = previous page, +1 = next page.</summary>
        public void ChangePage(int delta)
        {
            Debug.Log("[XRTodo] page " + delta);
            ShowPage(m_Page + delta);
        }

        public TaskRow AddTask(string title, int difficulty)
        {
            var row = Instantiate(rowPrefab, listArea);
            row.name = "Task_" + m_NextId;
            row.Init("t" + m_NextId++, title, difficulty);
            m_Rows.Add(row);
            ShowPage(m_Page); // place the new row (inactive if it is on another page)
            return row;
        }

        /// <summary>Rows of the current view. Nothing can be completed yet, so Completed stays empty.</summary>
        List<TaskRow> VisibleRows()
        {
            return m_View == View.Completed ? new List<TaskRow>() : m_Rows.ToList();
        }

        void ShowPage(int page)
        {
            var visible = VisibleRows();
            int pageCount = Mathf.Max(1, (visible.Count + rowsPerPage - 1) / rowsPerPage);
            m_Page = Mathf.Clamp(page, 0, pageCount - 1);
            int first = m_Page * rowsPerPage;

            foreach (var row in m_Rows)
            {
                int slot = visible.IndexOf(row) - first;
                bool shown = slot >= 0 && slot < rowsPerPage;
                if (row.gameObject.activeSelf != shown) row.gameObject.SetActive(shown);
                if (!shown) continue;
                // only move rows; the row prefab already has its final size (runtime resizing is not synced)
                var rt = (RectTransform)row.transform;
                rt.anchoredPosition = new Vector2(0f, -(rowHeight * 0.5f + slot * (rowHeight + rowSpacing)));
            }

            if (pageText != null) pageText.Text = (m_Page + 1) + " / " + pageCount;
            if (pageUpOff != null) pageUpOff.SetActive(m_Page == 0);
            if (pageDownOff != null) pageDownOff.SetActive(m_Page >= pageCount - 1);
            if (emptyText != null)
                emptyText.Text = visible.Count > 0 ? "" :
                    m_View == View.Open ? "All done – add a new task below" : "No completed tasks yet";
            RefreshTabs();
        }

        void RefreshTabs()
        {
            if (openTabLabel != null) openTabLabel.Text = "Open  " + m_Rows.Count;
            if (completedTabLabel != null) completedTabLabel.Text = "Completed  0";
            if (openTabSelected != null) openTabSelected.SetActive(m_View == View.Open);
            if (completedTabSelected != null) completedTabSelected.SetActive(m_View == View.Completed);
        }

        void RefreshNameDisplay()
        {
            if (nameDisplay == null) return;
            bool empty = string.IsNullOrEmpty(m_PendingName);
            nameDisplay.Text = empty ? placeholder : m_PendingName;
            nameDisplay.TextColor = empty ? placeholderColor : Color.white;
        }
    }
}

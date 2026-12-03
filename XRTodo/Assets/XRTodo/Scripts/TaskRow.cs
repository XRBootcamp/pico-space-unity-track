using System;
using UnityEngine;
using UnityEngine.UI;
using ByteDance.PICO.SpatialAdapter.Component;

namespace XRTodo
{
    /// <summary>One task card in the list. "Done" turns it green, reports it to the list and notifies XRGarden.</summary>
    public class TaskRow : MonoBehaviour
    {
        public SpatialAdapterNativeText titleText;
        public SpatialAdapterNativeText starsText;
        public SpatialAdapterNativeText doneLabel;
        public Button doneButton;

        [Tooltip("Green layer over the card, shown when done. PICO Spatial does not sync Image.color changes at runtime, so states are layers that get shown or hidden. It must sit on the same hierarchy level as the texts (see XRTodoSceneBuilder.Overlay).")]
        public GameObject doneCard;
        [Tooltip("Grey layer over the Done button, shown when done.")]
        public GameObject doneButtonOff;

        public Color doneTextColor = new Color(0.6f, 0.9f, 0.6f);
        [Tooltip("Native text does not clip, so long titles are shortened to stay left of the stars.")]
        public int maxTitleLength = 22;

        public string Id { get; private set; }
        public string Title { get; private set; }
        public int Difficulty { get; private set; }
        public bool Done { get; private set; }
        /// <summary>When the task was marked done, in UTC ticks (orders the Completed view, saved with the task).</summary>
        public long DoneAt { get; private set; }

        /// <summary>Raised once when the task is marked done (the list moves it to the Completed view).</summary>
        public event Action<TaskRow> Completed;

        public void Init(string id, string title, int difficulty)
        {
            Id = id;
            Title = title;
            Difficulty = Mathf.Clamp(difficulty, 1, 3);
            titleText.Text = Shorten(title);
            starsText.Text = new string('★', Difficulty);
            doneCard.SetActive(false);
            doneButtonOff.SetActive(false);
            doneButton.onClick.AddListener(MarkDone);
        }

        public void MarkDone()
        {
            Debug.Log("[XRTodo] Done clicked: " + Title + " (already done=" + Done + ")");
            if (Done) return;
            ShowDone(DateTime.UtcNow.Ticks);
            TaskBroadcaster.SendTaskDone(Id, Title, Difficulty);
            Completed?.Invoke(this);
        }

        /// <summary>A saved task that was already done: same look, but no event – it was reported when it was finished.</summary>
        public void RestoreDone(long doneAt) => ShowDone(doneAt);

        void ShowDone(long doneAt)
        {
            Done = true;
            DoneAt = doneAt;
            titleText.Text = "✓ " + Shorten(Title);
            titleText.TextColor = doneTextColor;
            doneCard.SetActive(true);
            doneButtonOff.SetActive(true);
            doneLabel.Text = "✓";
            doneButton.interactable = false;
        }

        string Shorten(string s) => s.Length <= maxTitleLength ? s : s.Substring(0, maxTitleLength - 1) + "…";
    }
}

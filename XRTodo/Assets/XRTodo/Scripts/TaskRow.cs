using UnityEngine;
using ByteDance.PICO.SpatialAdapter.Component;

namespace XRTodo
{
    /// <summary>One task card in the list: title and difficulty stars.</summary>
    public class TaskRow : MonoBehaviour
    {
        public SpatialAdapterNativeText titleText;
        public SpatialAdapterNativeText starsText;

        [Tooltip("Native text does not clip, so long titles are shortened to stay left of the stars.")]
        public int maxTitleLength = 22;

        public string Id { get; private set; }
        public string Title { get; private set; }
        public int Difficulty { get; private set; }

        public void Init(string id, string title, int difficulty)
        {
            Id = id;
            Title = title;
            Difficulty = Mathf.Clamp(difficulty, 1, 3);
            titleText.Text = Shorten(title);
            starsText.Text = new string('★', Difficulty);
        }

        string Shorten(string s) => s.Length <= maxTitleLength ? s : s.Substring(0, maxTitleLength - 1) + "…";
    }
}

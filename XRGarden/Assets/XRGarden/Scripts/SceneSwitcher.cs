using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace XRGarden
{
    /// <summary>
    /// Switches between the Shared Space scene (Constrained spatial camera) and the
    /// Full Space scene (Unconstrained spatial camera). Loading the scene opens the other
    /// scene's spatial camera, which makes PICO OS change the space – the official pattern.
    /// The garden itself lives in <see cref="GardenCycle.Current"/> and is shown by the next scene as it is.
    /// </summary>
    public class SceneSwitcher : MonoBehaviour
    {
        public const string SharedSpaceScene = "SampleScene";
        public const string FullSpaceScene = "GardenFullSpace";

        [Tooltip("Small delay so a button press animation / release can finish first.")]
        public float delay = 0.2f;

        bool m_Locked;

        public void LoadFullSpace() => StartCoroutine(Load(FullSpaceScene));
        public void LoadSharedSpace() => StartCoroutine(Load(SharedSpaceScene));

        IEnumerator Load(string sceneName)
        {
            if (m_Locked) yield break;
            m_Locked = true;
            yield return new WaitForSeconds(delay);
            SceneManager.LoadScene(sceneName);
        }
    }
}

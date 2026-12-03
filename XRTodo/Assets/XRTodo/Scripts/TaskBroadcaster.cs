using UnityEngine;

namespace XRTodo
{
    /// <summary>
    /// Sends a "task done" event to XRGarden as an explicit Android broadcast.
    /// PICO Spatial apps are Android activities, so plain Android IPC is the cross-app channel.
    /// No Java plugin needed on the sender side – Unity's AndroidJavaObject builds the Intent.
    /// </summary>
    public static class TaskBroadcaster
    {
        public const string Action = "mixed.world.xrgarden.TASK_DONE";
        public const string GardenPackage = "mixed.world.xrgarden";

        /// <param name="difficulty">1 = easy → wildflower, 2 = medium → cornflower, 3 = hard → sunflower (in XRGarden)</param>
        public static void SendTaskDone(string taskId, string title, int difficulty)
        {
            Debug.Log("[XRTodo] broadcast TASK_DONE '" + title + "' difficulty=" + difficulty);
#if UNITY_ANDROID && !UNITY_EDITOR
            using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
            using (var intent = new AndroidJavaObject("android.content.Intent", Action))
            {
                intent.Call<AndroidJavaObject>("setPackage", GardenPackage);   // explicit: only XRGarden receives it
                intent.Call<AndroidJavaObject>("putExtra", "taskId", taskId);
                intent.Call<AndroidJavaObject>("putExtra", "title", title);
                intent.Call<AndroidJavaObject>("putExtra", "difficulty", difficulty);
                activity.Call("sendBroadcast", intent);
            }
#else
            Debug.Log($"[XRTodo] (editor) would broadcast {Action}: '{title}' difficulty={difficulty}");
#endif
        }
    }
}

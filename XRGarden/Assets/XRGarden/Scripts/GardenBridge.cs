using System;
using System.Collections.Generic;
using UnityEngine;

namespace XRGarden
{
    /// <summary>
    /// Receives "task done" events from other apps. The Android side
    /// (Plugins/Android/TaskDoneReceiver.java) forwards a broadcast via
    /// UnityPlayer.UnitySendMessage("GardenBridge", "OnTaskDone", json).
    /// Events are queued and consumed in Update() – never spawn from a callback or Awake.
    /// </summary>
    public class GardenBridge : MonoBehaviour
    {
        [Serializable]
        public class TaskDoneEvent
        {
            public string taskId;
            public string title;
            public int difficulty; // 1 = easy → wildflower, 2 = medium → cornflower, 3 = hard → sunflower
        }

        public GardenManager garden;

        readonly Queue<TaskDoneEvent> m_Pending = new Queue<TaskDoneEvent>();

        /// <summary>Called from Android via UnitySendMessage. Also usable from tests/UI.</summary>
        public void OnTaskDone(string json)
        {
            try
            {
                var evt = JsonUtility.FromJson<TaskDoneEvent>(json);
                if (evt != null) m_Pending.Enqueue(evt);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[XRGarden] bad task event: " + json + " (" + e.Message + ")");
            }
        }

        void Update()
        {
            while (m_Pending.Count > 0)
            {
                var evt = m_Pending.Dequeue();
                if (garden != null) garden.TaskDone(evt.difficulty);
                Debug.Log("[XRGarden] task done: '" + evt.title + "' difficulty=" + evt.difficulty + " → " + GardenCycle.KindFor(evt.difficulty));
            }
        }
    }
}

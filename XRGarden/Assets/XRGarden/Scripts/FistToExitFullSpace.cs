using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Hands;

namespace XRGarden
{
    /// <summary>
    /// Full Space: hold the right hand as a fist → return to the Shared Space scene.
    /// Uses XR Hands joint data (supported by PICO Spatial in Full Space): a fist means all
    /// four fingertips are close to the palm.
    /// </summary>
    public class FistToExitFullSpace : MonoBehaviour
    {
        public SceneSwitcher switcher;
        public Handedness hand = Handedness.Right;
        [Tooltip("Max fingertip-to-palm distance (meters) for a closed finger.")]
        public float closedDistance = 0.06f;
        [Tooltip("How long the fist must be held before leaving.")]
        public float holdSeconds = 0.6f;

        static readonly List<XRHandSubsystem> s_Subsystems = new List<XRHandSubsystem>();
        static readonly XRHandJointID[] k_Tips =
        {
            XRHandJointID.IndexTip, XRHandJointID.MiddleTip, XRHandJointID.RingTip, XRHandJointID.LittleTip
        };

        XRHandSubsystem m_Subsystem;
        float m_HeldFor;
        bool m_Fired;

        void Update()
        {
            if (m_Subsystem == null || !m_Subsystem.running)
            {
                SubsystemManager.GetSubsystems(s_Subsystems);
                m_Subsystem = s_Subsystems.Count > 0 ? s_Subsystems[0] : null;
                if (m_Subsystem == null) return;
            }

            XRHand xrHand = hand == Handedness.Right ? m_Subsystem.rightHand : m_Subsystem.leftHand;
            bool fist = xrHand.isTracked && IsFist(xrHand);

            m_HeldFor = fist ? m_HeldFor + Time.deltaTime : 0f;
            if (!m_Fired && m_HeldFor >= holdSeconds)
            {
                m_Fired = true;
                switcher.LoadSharedSpace();
            }
        }

        bool IsFist(XRHand xrHand)
        {
            if (!xrHand.GetJoint(XRHandJointID.Palm).TryGetPose(out Pose palm)) return false;
            foreach (var id in k_Tips)
            {
                if (!xrHand.GetJoint(id).TryGetPose(out Pose tip)) return false;
                if (Vector3.Distance(tip.position, palm.position) > closedDistance) return false;
            }
            return true;
        }
    }
}

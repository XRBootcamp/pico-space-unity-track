using UnityEngine;

namespace XRGarden
{
    /// <summary>
    /// Scales the garden with the −/+ buttons (<see cref="ScaleBy"/>). The UI panel moves with the scale without
    /// being scaled itself. In Shared Space everything outside the volume is clipped, so <see cref="maxScale"/> must
    /// keep the garden inside it.
    /// </summary>
    public class GardenScaler : MonoBehaviour
    {
        [Tooltip("Transform that gets scaled. Defaults to this transform.")]
        public Transform target;
        public float minScale = 0.3f;
        public float maxScale = 3f;
        [Tooltip("Optional: object that moves with the garden's scale without being scaled itself (the UI panel).")]
        public Transform follower;
        [Tooltip("Where the follower sits, in the target's local space – it moves with the scale.")]
        public Vector3 followerAnchor;

        void OnEnable()
        {
            if (target == null) target = transform;
            UpdateFollower();
        }

        /// <summary>Multiplies the current scale, e.g. 1.25 or 0.8 from UI buttons.</summary>
        public void ScaleBy(float factor)
        {
            float uniform = Mathf.Clamp(target.localScale.x * factor, minScale, maxScale);
            target.localScale = Vector3.one * uniform;
            UpdateFollower();
        }

        void UpdateFollower()
        {
            if (follower != null) follower.position = target.TransformPoint(followerAnchor);
        }
    }
}

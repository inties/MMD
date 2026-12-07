// Drives the NPR directional key from one chosen scene point light; attach to the key and assign the character head.
using UnityEngine;
using UnityEngine.Rendering;

namespace MmdStudio
{
    [ExecuteAlways]
    [DefaultExecutionOrder(200)]
    [RequireComponent(typeof(Light))]
    public class CharacterKeyLight : MonoBehaviour
    {
        public Light source;
        public Transform subject;
        [Min(0)] public float maximumIntensity = 1;

        void OnEnable() => RenderPipelineManager.beginCameraRendering += BeforeCameraRender;
        void OnDisable() => RenderPipelineManager.beginCameraRendering -= BeforeCameraRender;
        void LateUpdate() => ApplyLighting();

        // Editor previews and explicit captures may render without a player-loop LateUpdate.
        void BeforeCameraRender(ScriptableRenderContext context, Camera camera) => ApplyLighting();

        // The existing shader needs a directional main light for its face SDF and character shadows.
        public void ApplyLighting()
        {
            if (!source || !subject) return;
            var key = GetComponent<Light>();
            key.enabled = source.enabled && source.gameObject.activeInHierarchy;
            key.color = source.color;

            Vector3 direction = subject.position - source.transform.position;
            float distanceSquared = direction.sqrMagnitude;
            float rangeSquared = Mathf.Max(source.range * source.range, 0.01f);
            float normalizedDistance = distanceSquared / rangeSquared;
            float fade = Mathf.Clamp01(1 - normalizedDistance * normalizedDistance);
            // Match URP point-light attenuation, then cap brightness to preserve the painted light/dark separation.
            key.intensity = Mathf.Min(maximumIntensity,
                source.intensity * fade * fade / Mathf.Max(distanceSquared, 0.01f));

            // A perfectly overhead light has no horizontal direction for the face SDF; retain the previous azimuth.
            if (new Vector2(direction.x, direction.z).sqrMagnitude < 0.0001f)
            {
                Vector3 horizontal = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
                if (horizontal.sqrMagnitude < 0.0001f) horizontal = -subject.forward;
                direction += horizontal * 0.01f;
            }
            Vector3 up = Mathf.Abs(Vector3.Dot(direction.normalized, Vector3.up)) > 0.99f ? Vector3.forward : Vector3.up;
            transform.SetPositionAndRotation(source.transform.position, Quaternion.LookRotation(direction, up));
        }
    }
}

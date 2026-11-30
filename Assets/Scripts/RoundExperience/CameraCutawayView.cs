using UnityEngine;

namespace Vodovorot.RoundExperience
{
    [DefaultExecutionOrder(100)]
    public sealed class CameraCutawayView : MonoBehaviour
    {
        [SerializeField] private Camera viewCamera;
        [SerializeField] private Transform target;
        [SerializeField] private GamingManager game;
        [SerializeField] private bool keepViewInsideMap = true;
        [SerializeField, Range(2f, 24f)] private float surroundingViewMargin = 16f;
        [SerializeField] private Renderer[] occluders = new Renderer[0];
        [SerializeField] private HoleParent player;
        [SerializeField] private MeshRenderer occludedRim;
        private Vector3 authoredLocalPosition;
        private bool haveCameraPosition;

        // Preserved for the existing visual lab's serialized control contract.
        public float ReleaseSeconds { get; set; }
        public float FadeOutSeconds { get; set; } = .14f;
        public float FadeInSeconds { get; set; } = .35f;

        private void Start()
        {
            // HoleParent applies the authored mobile offset in Start first.
            if (viewCamera == null)
                return;
            authoredLocalPosition = viewCamera.transform.localPosition;
            haveCameraPosition = true;
        }

        private void LateUpdate()
        {
            if (viewCamera == null || target == null)
                return;

            KeepGroundInView();
            if (occludedRim == null || player == null)
                return;

            Vector3 mouth = player.hole.transform.position;
            mouth.y = Mathf.Max(target.position.y, mouth.y) + .055f;
            float visualDiameter = Mathf.Max(player.size.x, player.size.z);
            occludedRim.transform.position = mouth;
            occludedRim.transform.localScale = new Vector3(visualDiameter * 1.12f, visualDiameter * 1.12f, 1f);
            occludedRim.enabled = visualDiameter > 0f && !game.HasRoundEnded && IsOccluded(mouth, visualDiameter);
        }

        private bool IsOccluded(Vector3 mouth, float visualDiameter)
        {
            Vector3 origin = viewCamera.transform.position;
            Vector3 lateral = viewCamera.transform.right * (visualDiameter * .37f);
            foreach (Renderer obstacle in occluders)
            {
                if (obstacle == null || !obstacle.enabled || obstacle.forceRenderingOff || !obstacle.gameObject.activeInHierarchy)
                    continue;
                Bounds bounds = obstacle.bounds;
                // The overlay depth test restricts the circle to pixels hidden by
                // the opaque world. The coarse check also excludes our own rim.
                if (Occludes(bounds, origin, mouth) || Occludes(bounds, origin, mouth + lateral) ||
                    Occludes(bounds, origin, mouth - lateral))
                    return true;
            }
            return false;
        }

        private static bool Occludes(Bounds bounds, Vector3 origin, Vector3 point)
        {
            Vector3 delta = point - origin;
            float distance = delta.magnitude;
            return distance > .001f && bounds.IntersectRay(new Ray(origin, delta / distance), out float hit)
                && hit < distance - .04f;
        }

        private void KeepGroundInView()
        {
            if (!keepViewInsideMap || !haveCameraPosition || game == null) return;
            Transform cameraTransform = viewCamera.transform;
            cameraTransform.localPosition = authoredLocalPosition;
            Plane ground = new Plane(Vector3.up, target.position);
            float left = float.PositiveInfinity, right = float.NegativeInfinity;
            float bottom = float.PositiveInfinity, top = float.NegativeInfinity;
            for (int corner = 0; corner < 4; corner++)
            {
                Ray ray = viewCamera.ViewportPointToRay(new Vector3(corner % 2, corner / 2, 0));
                if (!ground.Raycast(ray, out float distance)) return;
                Vector3 point = ray.GetPoint(distance);
                left = Mathf.Min(left, point.x);
                right = Mathf.Max(right, point.x);
                bottom = Mathf.Min(bottom, point.z);
                top = Mathf.Max(top, point.z);
            }
            Vector3 shift = new Vector3(
                // The saved perimeter now has paths and scenery. Reveal that
                // context while the frame constraint below still protects the player.
                InwardShift(left, right, game.minX - surroundingViewMargin, game.maxX + surroundingViewMargin), 0,
                InwardShift(bottom, top, game.minZ - surroundingViewMargin, game.maxZ + surroundingViewMargin));
            Vector3 originalPosition = cameraTransform.position;
            cameraTransform.position = originalPosition + shift;
            if (TargetFitsFrame()) return;
            // The ground footprint is a trapezoid. At a corner, clamping its
            // widest edge can push the player outside its narrower near edge.
            // Apply as much correction as possible while retaining the player.
            float low = 0f, high = 1f;
            for (int step = 0; step < 10; step++)
            {
                float amount = (low + high) * .5f;
                cameraTransform.position = originalPosition + shift * amount;
                if (TargetFitsFrame()) low = amount;
                else high = amount;
            }
            cameraTransform.position = originalPosition + shift * low;
        }

        private bool TargetFitsFrame()
        {
            Vector3 point = viewCamera.WorldToViewportPoint(target.position);
            return point.z > 0f && point.x >= .3f && point.x <= .7f && point.y >= .3f && point.y <= .7f;
        }

        private static float InwardShift(float low, float high, float minimum, float maximum)
        {
            if (maximum <= minimum) return 0;
            if (high - low >= maximum - minimum) return (minimum + maximum - low - high) * .5f;
            return Mathf.Clamp(0, minimum - low, maximum - high);
        }

        private void OnDisable()
        {
            if (viewCamera != null && haveCameraPosition)
                viewCamera.transform.localPosition = authoredLocalPosition;
            if (occludedRim != null)
                occludedRim.enabled = false;
        }
    }
}

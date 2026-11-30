using UnityEngine;

namespace Vodovorot.RoundExperience
{
    /// <summary>Short line tests use surrounding scenery without claiming or waking targets.</summary>
    public sealed class WorldTargetSight
    {
        private readonly RaycastHit[] hits = new RaycastHit[32];

        public bool Clear(Vector3 from, Vector3 to, HoleParent player, FallingObject target,
            FallingObject previous = null, float clearance = 0f, bool ignoreEdible = false)
        {
            Vector3 delta = to - from;
            float length = delta.magnitude;
            if (length <= .12f)
                return true;

            Vector3 direction = delta / length;
            int count = clearance > 0f
                ? Physics.SphereCastNonAlloc(from, clearance, direction, hits, length - .05f, ~0,
                    QueryTriggerInteraction.Ignore)
                : Physics.RaycastNonAlloc(from, direction, hits, length - .05f, ~0,
                    QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider obstruction = hits[i].collider;
                if (obstruction == null || player != null && obstruction.transform.IsChildOf(player.transform))
                    continue;
                FallingObject item = obstruction.GetComponentInParent<FallingObject>();
                if (item != null && (item == target || item == previous ||
                    ignoreEdible && item.CanBeEatenBy(player)))
                    continue;
                return false;
            }
            return count < hits.Length;
        }
    }
}

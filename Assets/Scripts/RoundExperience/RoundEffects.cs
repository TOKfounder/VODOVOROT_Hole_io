using UnityEngine;
using UnityEngine.UI;
using YG;

namespace Vodovorot.RoundExperience
{
    /// <summary>Temporary world presentation and limited suction for genuinely fitting props.</summary>
    public sealed class RoundEffects : MonoBehaviour
    {
        [SerializeField] private GamingManager game;
        [SerializeField] private HoleParent player;
        [SerializeField] private Camera viewCamera;
        [SerializeField] private RoundExperienceSettings settings;
        [SerializeField] private MeshRenderer vortex;
        [SerializeField] private Transform growthMarker;
        [SerializeField] private Text[] signals;
        [SerializeField] private RectTransform[] growthDirections;
        private readonly Collider[] nearby = new Collider[100];
        private readonly FallingObject[] considered = new FallingObject[100];
        private readonly FallingObject[] scoredInChain = new FallingObject[4];
        private readonly WorldTargetSight sight = new WorldTargetSight();
        private MaterialPropertyBlock vortexProperties;
        private const int TargetLayers = (1 << 7) | (1 << 30);
        private RoundExperienceValues values;
        private int chainCount, previousLevel, previousGrowthLevel;
        private float lastScoreAt, pulseUntil, nextChainAt, growthUntil, vortexNoticeUntil, nextSearch;
        private bool finalVortex, paused, focused = true;
        private FallingObject newFitTarget;

        private void Awake()
        {
            values = settings.CreateRuntimeValues();
            vortexProperties = new MaterialPropertyBlock();
        }

        private void OnEnable()
        {
            game.DirectPlayerAbsorbed += OnDirectAbsorption;
            player.GrowthProgressChanged += OnGrowth;
            YG2.onFocusWindowGame += OnApplicationFocus;
        }

        private void OnDisable()
        {
            if (game != null)
                game.DirectPlayerAbsorbed -= OnDirectAbsorption;
            if (player != null)
                player.GrowthProgressChanged -= OnGrowth;
            YG2.onFocusWindowGame -= OnApplicationFocus;
            ClearVisuals();
        }

        private bool Active => !game.HasRoundEnded && !game.PracticeActive && !game.IsRoundSuspended &&
            !paused && focused;

        private void OnApplicationFocus(bool hasFocus)
        {
            focused = hasFocus;
            if (!focused)
                chainCount = 0;
        }

        private void OnApplicationPause(bool isPaused)
        {
            paused = isPaused;
            if (paused)
                chainCount = 0;
        }

        private void OnDirectAbsorption(FallingObject item, int amount)
        {
            float now = Time.time;
            if (!Active || now < nextChainAt || amount <= 0 || values.ChainPulseSeconds <= 0f)
                return;
            if (now - lastScoreAt > values.ChainGapSeconds)
                chainCount = 0;
            for (int index = 0; index < chainCount; index++)
                if (ReferenceEquals(scoredInChain[index], item))
                    return;
            lastScoreAt = now;
            scoredInChain[chainCount++] = item;
            if (chainCount < scoredInChain.Length)
                return;

            chainCount = 0;
            pulseUntil = now + values.ChainPulseSeconds;
            nextChainAt = pulseUntil + values.ChainCooldownSeconds;
        }

        private void OnGrowth(HoleParent changed)
        {
            int level = changed.currentLevel;
            if (level > previousLevel && !game.PracticeActive && !game.HasRoundEnded && values.GrowthHintSeconds > 0f)
            {
                previousGrowthLevel = previousLevel;
                growthUntil = Time.time + values.GrowthHintSeconds;
                nextSearch = 0f;
                newFitTarget = null;
            }
            previousLevel = level;
        }

        private void FixedUpdate()
        {
            if (!Active)
                return;
            if (!finalVortex && game.IsTotalCleaningMode && values.FinalSeconds > 0f &&
                game.RemainingTime <= values.FinalSeconds && game.RemainingTime > 0f)
            {
                finalVortex = true;
                vortexNoticeUntil = Time.time + 2.4f;
            }

            bool pulse = Time.time < pulseUntil;
            if (!pulse && !finalVortex)
                return;

            float reach = Mathf.Max(pulse ? values.ChainReach : 1f, finalVortex ? values.FinalReach : 1f);
            float suction = Mathf.Max(pulse ? values.ChainSuction : 1f, finalVortex ? values.FinalSuction : 1f);
            ApplySuction(reach, suction);
        }

        private Vector3 Mouth()
        {
            Vector3 mouth = player.hole.transform.position;
            mouth.y = Mathf.Max(mouth.y, player.transform.position.y) + .07f;
            return mouth;
        }

        private void ApplySuction(float reach, float suction)
        {
            Vector3 mouth = Mouth();
            float radius = Mathf.Max(player.size.x, player.size.z) * .5f * reach;
            int count = Physics.OverlapSphereNonAlloc(mouth, radius + .22f, nearby, TargetLayers,
                QueryTriggerInteraction.Ignore);
            int seen = 0;
            for (int index = 0; index < count; index++)
            {
                FallingObject item = nearby[index].GetComponentInParent<FallingObject>();
                if (item == null || item.value <= 0 || item.isColon || !item.CanBeEatenBy(player) ||
                    item.CurrentHole != null && item.CurrentHole != player ||
                    System.Array.IndexOf(considered, item, 0, seen) >= 0)
                    continue;

                considered[seen++] = item;
                Bounds bounds = item.rend.bounds;
                Vector3 center = bounds.ClosestPoint(mouth);
                center.y = Mathf.Max(bounds.min.y + .18f, mouth.y + .18f);
                Vector3 start = mouth + Vector3.up * .18f;
                if (sight.Clear(start, center, player, item, clearance: .08f))
                    item.ApplyVortex(player, mouth, radius, suction);
            }
        }

        private void LateUpdate()
        {
            if (!Active)
            {
                chainCount = 0;
                ClearVisuals();
                return;
            }

            float now = Time.time;
            bool pulse = now < pulseUntil;
            bool growth = now < growthUntil;
            bool ru = YG2.saves.langRu;
            string notice = now < vortexNoticeUntil
                ? (ru ? "Финальный вихрь" : "Final vortex")
                : pulse ? (ru ? "Серия ×4" : "Chain ×4") : string.Empty;
            foreach (Text signal in signals)
            {
                signal.enabled = notice.Length > 0;
                signal.text = notice;
            }

            RefreshGrowthTarget(growth);
            vortex.enabled = pulse || finalVortex || growth;
            if (!vortex.enabled)
                return;

            float expansion = pulse ? 1f - (pulseUntil - now) / values.ChainPulseSeconds
                : growth ? 1f - (growthUntil - now) / values.GrowthHintSeconds : 0f;
            float diameter = Mathf.Max(player.size.x, player.size.z) * (1.10f + .62f * expansion);
            vortex.transform.position = Mouth();
            vortex.transform.localScale = new Vector3(diameter, diameter, 1f);
            vortexProperties.SetFloat("_Opacity", finalVortex ? .84f : 1f - expansion * .7f);
            vortexProperties.SetFloat("_Sweep", now * (finalVortex ? 10f : 4f));
            vortex.SetPropertyBlock(vortexProperties);
        }

        private void RefreshGrowthTarget(bool growth)
        {
            if (growth && !IsNewFit(newFitTarget) && Time.time >= nextSearch)
            {
                nextSearch = Time.time + .15f;
                newFitTarget = FindNewFit();
            }
            bool selected = growth && IsNewFit(newFitTarget);
            Vector3 point = selected ? viewCamera.WorldToViewportPoint(newFitTarget.rend.bounds.center) : Vector3.zero;
            bool inFrame = selected && point.z > 0f && point.x >= .05f && point.x <= .95f &&
                point.y >= .10f && point.y <= .78f;
            growthMarker.gameObject.SetActive(inFrame);
            if (inFrame)
                EdibleTargetHints.PositionMarker(growthMarker, newFitTarget);

            foreach (RectTransform arrow in growthDirections)
            {
                arrow.gameObject.SetActive(selected && !inFrame);
                if (!arrow.gameObject.activeInHierarchy)
                    continue;
                RectTransform frame = (RectTransform)arrow.parent;
                Vector2 direction = (Vector2)point - new Vector2(.5f, .45f);
                if (point.z <= 0f)
                    direction = -direction;
                Vector2 edge = direction / Mathf.Max(Mathf.Abs(direction.x) * 2f, Mathf.Abs(direction.y) * 2f, .01f);
                arrow.anchoredPosition = Vector2.Scale(edge, frame.rect.size - new Vector2(60f, 120f));
                arrow.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
            }
        }

        private bool IsNewFit(FallingObject item) =>
            item != null && item.IsAvailableTarget && !item.isColon &&
            (item.CurrentHole == null || item.CurrentHole == player) &&
            !Tool.CanFit2D(item.size, player.GetFitSizeAtLevel(previousGrowthLevel)) && item.CanBeEatenBy(player);

        private FallingObject FindNewFit()
        {
            Vector3 mouth = Mouth();
            float radius = Mathf.Max(values.TargetHintRadius * 2f, player.size.x * 1.5f);
            int count = Physics.OverlapSphereNonAlloc(mouth, radius, nearby, TargetLayers, QueryTriggerInteraction.Ignore);
            FallingObject best = null;
            float bestDistance = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                FallingObject candidate = nearby[i].GetComponentInParent<FallingObject>();
                if (!IsNewFit(candidate))
                    continue;
                Vector3 end = candidate.rend.bounds.ClosestPoint(mouth);
                end.y = mouth.y + .18f;
                float distance = (end - mouth).sqrMagnitude;
                if (distance >= bestDistance || !sight.Clear(mouth + Vector3.up * .18f, end, player, candidate))
                    continue;
                bestDistance = distance;
                best = candidate;
            }
            return best;
        }

        private void ClearVisuals()
        {
            if (vortex != null)
                vortex.enabled = false;
            if (growthMarker != null)
                growthMarker.gameObject.SetActive(false);
            foreach (Text signal in signals)
                if (signal != null)
                    signal.enabled = false;
            foreach (RectTransform arrow in growthDirections)
                if (arrow != null)
                    arrow.gameObject.SetActive(false);
        }
    }
}

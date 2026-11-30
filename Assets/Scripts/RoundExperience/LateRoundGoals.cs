using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using PinePie.SimpleJoystick.Examples.DemoScript;
using YG;

namespace Vodovorot.RoundExperience
{
    public sealed class LateRoundGoals : MonoBehaviour
    {
        [SerializeField] private GamingManager game;
        [SerializeField] private HoleParent player;
        [SerializeField] private MovementScript movement;
        [SerializeField] private Camera viewCamera;
        [SerializeField] private RoundExperienceSettings settings;
        [SerializeField] private RoundTargetGroup[] groups;
        [SerializeField] private GameObject panel;
        [SerializeField] private Text label;
        [SerializeField] private Image directionArrow;
        private readonly WorldTargetSight sight = new WorldTargetSight();
        private RoundGoalProgress[] progress;
        private float nextRefresh;
        private int lastShown = -1;
        private int lastCompleted = -1;
        public float RevealFraction { get; set; } = .5f;
        public int ActiveGroup { get; private set; } = -1;
        public RoundGoalProgress ProgressAt(int index) => progress[index];

        private void Awake()
        {
            if (movement == null && player != null)
                movement = player.GetComponentInChildren<MovementScript>();
            if (settings != null)
                RevealFraction = settings.CreateRuntimeValues().SecondaryGoalRevealFraction;
            progress = groups.Select(group => new RoundGoalProgress(Enumerable.Range(0, group.Targets.Length))).ToArray();
        }

        private void OnEnable()
        {
            game.DirectPlayerAbsorbed += OnAbsorbed;
            panel.SetActive(false);
        }

        private void OnDisable()
        {
            if (game != null)
                game.DirectPlayerAbsorbed -= OnAbsorbed;
            if (panel != null)
                panel.SetActive(false);
        }

        private void OnAbsorbed(FallingObject item, int amount)
        {
            for (int group = 0; group < groups.Length; group++)
                for (int index = 0; index < groups[group].Targets.Length; index++)
                    if (groups[group].Targets[index] == item && progress[group].Collect(index) &&
                        group == lastShown && progress[group].Complete)
                        lastCompleted = group;
            nextRefresh = 0f;
        }

        private void LateUpdate()
        {
            bool visible = !game.HasRoundEnded && !game.PracticeActive && !game.IsRoundSuspended &&
                game.timer >= game.totalCleaningDuration * Mathf.Clamp(RevealFraction, .35f, .8f);
            if (!visible)
            {
                panel.SetActive(false);
                return;
            }
            if (Time.unscaledTime < nextRefresh)
                return;
            nextRefresh = Time.unscaledTime + .22f;
            Refresh();
        }

        public string ResultSummary(bool ru)
        {
            int index = lastCompleted >= 0 ? lastCompleted : lastShown;
            if (index < 0)
                return string.Empty;
            RoundGoalProgress state = progress[index];
            return $"{groups[index].DisplayName(ru)} · {state.Gathered}/{state.Total}" +
                (state.Complete ? (ru ? " · Готово" : " · Complete") : "");
        }

        private void Refresh()
        {
            bool ru = YG2.saves == null || YG2.saves.langRu;
            for (int i = 0; i < groups.Length; i++)
                for (int index = 0; index < groups[i].Targets.Length; index++)
                    if (groups[i].Targets[index] == null || groups[i].Targets[index].value <= 0)
                        progress[i].MarkUnavailable(index);

            FallingObject nearest;
            float distanceToFirst;
            if (!TryRoute(ActiveGroup, out nearest, out distanceToFirst))
            {
                ActiveGroup = -1;
                float bestDistance = float.PositiveInfinity;
                for (int group = 0; group < groups.Length; group++)
                {
                    if (!TryRoute(group, out FallingObject first, out float distance) || distance >= bestDistance)
                        continue;
                    bestDistance = distance;
                    ActiveGroup = group;
                    nearest = first;
                    distanceToFirst = distance;
                }
            }
            if (ActiveGroup < 0)
            {
                panel.SetActive(lastCompleted >= 0);
                directionArrow.enabled = false;
                if (lastCompleted >= 0)
                    label.text = ResultSummary(ru);
                return;
            }

            lastShown = ActiveGroup;
            panel.SetActive(true);
            directionArrow.enabled = true;
            RoundTargetGroup groupInfo = groups[ActiveGroup];
            RoundGoalProgress groupProgress = progress[ActiveGroup];
            label.text = groupInfo.DisplayName(ru) + "\n" +
                $"{groupProgress.Gathered}/{groupProgress.Total}  ·  {Mathf.CeilToInt(distanceToFirst)} " + (ru ? "м" : "m");
            Vector3 delta = nearest.rend.bounds.center - player.transform.position;
            delta.y = 0f;
            Vector3 direction = viewCamera != null ? viewCamera.transform.InverseTransformDirection(delta) : delta;
            directionArrow.rectTransform.localRotation = Quaternion.Euler(0f, 0f,
                Mathf.Atan2(direction.z, direction.x) * Mathf.Rad2Deg);
        }

        private bool TryRoute(int index, out FallingObject first, out float toFirst)
        {
            first = null;
            toFirst = 0f;
            if (index < 0 || progress[index].Resolved || progress[index].Lost > 0)
                return false;

            RoundGoalProgress state = progress[index];
            FallingObject[] targets = groups[index].Targets;
            int pending = state.Total - state.Gathered;
            if (pending <= 0 || targets.Length > 30)
                return false;

            int visited = 0;
            float routeLength = 0f;
            float clearance = Mathf.Clamp(Mathf.Max(player.size.x, player.size.z) * .22f, .08f, .32f);
            float groundHeight = player.transform.position.y + clearance + .10f;
            Vector3 from = player.transform.position;
            from.y = groundHeight;
            FallingObject previous = null;
            for (int leg = 0; leg < pending; leg++)
            {
                int selected = -1;
                float shortest = float.PositiveInfinity;
                Vector3 end = default;
                for (int i = 0; i < targets.Length; i++)
                {
                    if ((visited & (1 << i)) != 0 || !state.IsPending(i))
                        continue;
                    FallingObject item = targets[i];
                    bool heldByPlayer = item != null && item.value > 0 && item.CurrentHole == player;
                    if (item == null || !heldByPlayer && !item.IsAvailableTarget || !item.CanBeEatenBy(player))
                        return false;
                    Vector3 point = item.rend.bounds.center;
                    point.y = groundHeight;
                    float distance = Vector3.Distance(from, point);
                    if (distance >= shortest || !sight.Clear(from, point, player, item, previous, clearance, ignoreEdible: true))
                        continue;
                    shortest = distance;
                    selected = i;
                    end = point;
                }

                if (selected < 0)
                    return false;
                if (leg == 0)
                {
                    first = targets[selected];
                    toFirst = shortest;
                }
                routeLength += shortest;
                visited |= 1 << selected;
                previous = targets[selected];
                from = end;
            }
            return routeLength / Mathf.Max(1f, movement != null ? movement.BaseSpeed : 3f) + 2f + .75f * pending <= game.RemainingTime;
        }
    }
}

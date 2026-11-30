using UnityEngine;

namespace Vodovorot.RoundExperience
{
    public sealed class RoundOpening : MonoBehaviour
    {
        [SerializeField] private FallingObject[] practiceTargets;
        public FallingObject[] PracticeTargets => practiceTargets;
    }
}

using System.Collections.Generic;

namespace Vodovorot.RoundExperience
{
    /// <summary>Only props with a live trigger contact need to choose a hole on each physics step.</summary>
    internal sealed class FallSelectionQueue
    {
        private readonly List<FallingObject> pending = new List<FallingObject>();

        public void Add(FallingObject item) => pending.Add(item);

        public void Advance()
        {
            int processed = pending.Count;
            int retained = 0;
            for (int i = 0; i < processed; i++)
            {
                FallingObject item = pending[i];
                if (item == null) continue;

                // An oversized candidate can become valid as the hole grows without leaving the trigger.
                if (item.AdvanceFallSelection())
                    pending[retained++] = item;
                else
                    item.ReleaseFallSelection();
            }

            pending.RemoveRange(retained, processed - retained);
        }
    }
}

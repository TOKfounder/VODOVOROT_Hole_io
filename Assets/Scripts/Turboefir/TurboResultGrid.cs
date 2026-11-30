using UnityEngine;
using UnityEngine.UI;

namespace Vodovorot.Turboefir
{
    /// <summary>An authored two-column summary that wraps to one column on a narrow viewport.</summary>
    public sealed class TurboResultGrid : GridLayoutGroup
    {
        private const float WideThreshold = 568f;
        private const float LandscapeMinimumWidth = 410f;
        private const float ReservedHeight = 114f;
        [SerializeField, Min(1f)] private float preferredCellHeight = 254f;

        public override void CalculateLayoutInputHorizontal()
        {
            base.CalculateLayoutInputHorizontal();
            // Let the saved sheet determine our width. GridLayoutGroup's usual
            // minimum comes from the previous columns and can prevent wrapping.
            SetLayoutInputForAxis(0f, LayoutUtility.DefaultMaxSize, 0f, 1f, 0);
        }

        public override void SetLayoutHorizontal()
        {
            float width = rectTransform.rect.width - padding.horizontal;
            var viewport = transform.parent?.parent as RectTransform;
            float height = viewport ? viewport.rect.height : 0f;
            bool compactLandscape = height > 0f && height < 465f && width >= LandscapeMinimumWidth;
            m_Constraint = Constraint.FixedColumnCount;
            m_ConstraintCount = width >= WideThreshold || compactLandscape ? 2 : 1;

            int rows = Mathf.Max(1, Mathf.CeilToInt((float)rectChildren.Count / m_ConstraintCount));
            float availableHeight = height - ReservedHeight - padding.vertical - spacing.y * (rows - 1);
            float cellHeight = height > 0f ? Mathf.Clamp(availableHeight / rows, 148f, preferredCellHeight) : preferredCellHeight;
            float cellWidth = (width - spacing.x * (m_ConstraintCount - 1)) / m_ConstraintCount;
            m_CellSize = new Vector2(Mathf.Max(1f, cellWidth), cellHeight);
            base.SetLayoutHorizontal();
        }
    }
}

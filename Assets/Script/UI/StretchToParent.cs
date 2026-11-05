using UnityEngine;

namespace ThatGameJam.UI
{
    /// <summary>
    /// Keeps a runtime-created UGUI rect exactly aligned to its parent. In edit
    /// mode this ensures newly added rects have a valid size immediately, before
    /// the Canvas has completed its first layout pass.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(RectTransform))]
    public sealed class StretchToParent : MonoBehaviour
    {
        [SerializeField] private bool _applyInset;
        [SerializeField] private float _inset = 1f;

        private void OnEnable() => Apply();
        private void OnRectTransformDimensionsChange() => Apply();

        private void Apply()
        {
            if (!(transform is RectTransform rect)) return;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            float inset = _applyInset ? _inset : 0f;
            rect.offsetMin = new Vector2(inset, inset);
            rect.offsetMax = new Vector2(-inset, -inset);
        }
    }
}

using UnityEngine;

/// <summary>Fits the pause artwork inside its HUD parent without changing the HUD scaler.</summary>
[ExecuteAlways]
[RequireComponent(typeof(RectTransform))]
public sealed class PauseContentFit : MonoBehaviour
{
    public Vector2 referenceSize = new Vector2(1672f, 941f);
    private RectTransform content;

    private void OnEnable() => Fit();
    private void OnRectTransformDimensionsChange() => Fit();
    private void LateUpdate() => Fit();

    private void Fit()
    {
        if (content == null) content = (RectTransform)transform;
        var parent = content.parent as RectTransform;
        if (parent == null || referenceSize.x <= 0f || referenceSize.y <= 0f) return;
        float scale = Mathf.Min(parent.rect.width / referenceSize.x,
            parent.rect.height / referenceSize.y);
        if (scale <= 0f) return;
        Vector3 target = new Vector3(scale, scale, 1f);
        if (content.localScale != target) content.localScale = target;
    }
}

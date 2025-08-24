// FixedWorldUnderMask.cs
// Keeps a UI child (your RawImage) fixed in world space while its parent (mask) moves.
using UnityEngine;

[ExecuteAlways]
[RequireComponent(typeof(RectTransform))]
public class FixedWorldUnderMask : MonoBehaviour {
    [Tooltip("The RectTransform that defines the desired fixed position/size (e.g., the root Canvas or a static placeholder).")]
    public RectTransform reference;

    [Tooltip("Also match the reference's size (recommended).")]
    public bool matchSize = true;

    [Tooltip("Also match the reference's rotation (usually off for UI).")]
    public bool matchRotation = false;

    Vector3 _targetWorldPos;
    Quaternion _targetWorldRot;
    Vector2 _targetSize;

    void OnEnable()  { CaptureReference(); }
    void OnValidate(){ CaptureReference(); }

    void LateUpdate(){ Apply(); }

    public void CaptureReference() {
        if (!reference) {
            var canvas = GetComponentInParent<Canvas>()?.rootCanvas;
            if (canvas) reference = canvas.GetComponent<RectTransform>();
            else return;
        }
        // Cache desired world-space center/rotation/size from the reference
        _targetWorldPos = reference.TransformPoint(reference.rect.center);
        _targetWorldRot = reference.rotation;
        _targetSize = reference.rect.size;
        Apply();
    }

    void Apply() {
        var rt = (RectTransform)transform;

        // 1) Keep the child at the cached world position (ignores parent's movement)
        rt.position = _targetWorldPos;

        // 2) (Optional) Keep same rotation as reference
        if (matchRotation) rt.rotation = _targetWorldRot;

        // 3) Keep same world size (compensate for parent's scale)
        if (matchSize) {
            var p = rt.parent ? ((RectTransform)rt.parent).lossyScale : Vector3.one;
            float sx = Mathf.Max(0.0001f, p.x);
            float sy = Mathf.Max(0.0001f, p.y);
            rt.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, _targetSize.x / sx);
            rt.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,  _targetSize.y / sy);
        }
    }
}

// ControlPointsToMasks.cs
using UnityEngine;

[ExecuteAlways]
public class ControlPointsToMasks : MonoBehaviour {
    [Header("UI")]
    public RectTransform container;            // The 7680x1080 panel (parent of the masks)
    public RectTransform[] masks = new RectTransform[5];   // 5 Mask rects (pivot 0.5,0.5, size 1080x1080)

    [Header("Control Points (world objects)")]
    public Transform[] controlPoints = new Transform[5];    // 5 spheres controlling each mask

    [Header("Mapping")]
    public float worldMinX = -30f;             // control point range in world space
    public float worldMaxX =  30f;
    public bool clampControlPoints = true;     // keep spheres within [-30,30]
    public bool useLocalX = false;             // set true if you want to use localPosition.x instead of world

    [Header("Mask Placement")]
    public bool lockMaskY = true;              // keep masks centered vertically
    public float fixedMaskY = 0f;              // anchored Y when locked
    public bool keepWithinContainer = true;    // ensure masks never leave container edges

    void LateUpdate() {
        if (!container) return;

        for (int i = 0; i < masks.Length && i < controlPoints.Length; i++) {
            var cp = controlPoints[i];
            var m  = masks[i];
            if (!cp || !m) continue;

            // 1) Read control point X (world or local)
            float x = useLocalX ? cp.localPosition.x : cp.position.x;

            // 2) Clamp control points to [-30,30] and enforce sideways-only movement
            if (clampControlPoints) {
                float clamped = Mathf.Clamp(x, worldMinX, worldMaxX);
                if (useLocalX) cp.localPosition = new Vector3(clamped, cp.localPosition.y, cp.localPosition.z);
                else           cp.position      = new Vector3(clamped, cp.position.y,      cp.position.z);
                x = clamped;
            }

            // 3) Map control range -> UI range
            // Allowed horizontal span so mask stays fully inside the container:
            float halfSpan = (container.rect.width - m.rect.width) * 0.5f;  // (7680 - 1080)/2 = 3300
            float t = Mathf.InverseLerp(worldMinX, worldMaxX, x);           // [-30..30] -> [0..1]
            float uiX = Mathf.Lerp(-halfSpan, halfSpan, t);                 // [0..1] -> [-3300..+3300]

            // 4) Apply to mask anchoredPosition
            var p = m.anchoredPosition;
            p.x = uiX;
            if (lockMaskY) p.y = fixedMaskY;
            m.anchoredPosition = p;

            // 5) Safety clamp to container bounds (optional)
            if (keepWithinContainer) {
                p = m.anchoredPosition;
                float minX = -halfSpan, maxX = +halfSpan;
                p.x = Mathf.Clamp(p.x, minX, maxX);

                if (lockMaskY) {
                    float halfSpanY = (container.rect.height - m.rect.height) * 0.5f; // (1080-1080)/2 = 0
                    p.y = Mathf.Clamp(p.y, -halfSpanY, +halfSpanY);
                }
                m.anchoredPosition = p;
            }
        }
    }
}

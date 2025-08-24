// FiveWindowInspectorSliders.cs
using UnityEngine;

public class FiveWindowInspectorSliders : MonoBehaviour {
    public StillWallNormalized wall;          // assign in Inspector

    [Header("Normalized frame (0 = start, 1 = end)")]
    [Range(0f, 1f)] public float w0 = 0.00f;
    [Range(0f, 1f)] public float w1 = 0.25f;
    [Range(0f, 1f)] public float w2 = 0.50f;
    [Range(0f, 1f)] public float w3 = 0.75f;
    [Range(0f, 1f)] public float w4 = 0.98f;

    float _p0 = -1f, _p1 = -1f, _p2 = -1f, _p3 = -1f, _p4 = -1f;

    void Start() {
        if (Application.isPlaying) ApplyAll(true);
    }

    void Update() {
        if (Application.isPlaying) ApplyAll(false);
    }

    void OnValidate() {
        // While playing, react to inspector edits immediately
        if (Application.isPlaying) ApplyAll(false);
    }

    void ApplyAll(bool force) {
        if (wall == null || !wall.IsReady) return;

        if (force || !Mathf.Approximately(w0, _p0)) { wall.SetWindow01(0, w0); _p0 = w0; }
        if (force || !Mathf.Approximately(w1, _p1)) { wall.SetWindow01(1, w1); _p1 = w1; }
        if (force || !Mathf.Approximately(w2, _p2)) { wall.SetWindow01(2, w2); _p2 = w2; }
        if (force || !Mathf.Approximately(w3, _p3)) { wall.SetWindow01(3, w3); _p3 = w3; }
        if (force || !Mathf.Approximately(w4, _p4)) { wall.SetWindow01(4, w4); _p4 = w4; }
    }
}

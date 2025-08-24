using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using RenderHeads.Media.AVProVideo;

public class StillWallNormalized : MonoBehaviour {
    [Header("AVPro")]
    public MediaPlayer player;                 // one shared player (Auto Open/Play OFF)
    public bool autoOpenOnStart = true;

    [Header("Windows")]
    public RenderTexture[] windows;            // assign or let demo create
    [Tooltip("Prevents seeking to exact duration edge.")]
    public float clampPaddingSeconds = 0.001f;

    // Internals
    readonly Queue<int> _queue = new Queue<int>();
    readonly HashSet<int> _pending = new HashSet<int>();
    double[] _uTargets;
    bool _metaReady, _workerRunning;
    double _durationSec;

    public bool IsReady => _metaReady;
    public double DurationSeconds => _durationSec;

    void Awake() {
        if (player == null) player = GetComponent<MediaPlayer>();
        if (player == null) Debug.LogError("StillWallNormalized needs a MediaPlayer.");
        if (windows == null || windows.Length == 0) {
            windows = new RenderTexture[5]; // default to 5 if not assigned
        }
        _uTargets = new double[windows.Length];
        player.Events.AddListener(OnMediaEvent);
    }

    IEnumerator Start() {
        if (autoOpenOnStart) {
            // Open using the component's current settings (works for v2/v3)
            if (player.MediaSource == MediaSource.Reference && player.MediaReference != null) {
                player.OpenMedia(player.MediaReference);
            } else {
                player.OpenMedia(player.MediaPath.PathType, player.MediaPath.Path, false);
            }
            while (!_metaReady) yield return null;
            player.Pause();
        }
    }

    void OnDestroy() {
        if (player) player.Events.RemoveListener(OnMediaEvent);
    }

    void OnMediaEvent(MediaPlayer p, MediaPlayerEvent.EventType et, ErrorCode ec) {
        if (et == MediaPlayerEvent.EventType.MetaDataReady) {
            _metaReady = true;

            // Duration in seconds (double)
            _durationSec = System.Math.Max(0.0, p.Info.GetDuration());

            // Auto-size RTs to the source dimensions
            int w = Mathf.Max(2, p.Info.GetVideoWidth());
            int h = Mathf.Max(2, p.Info.GetVideoHeight());
            for (int i = 0; i < windows.Length; i++) {
                if (windows[i] == null) {
                    windows[i] = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32) { name = $"StillWin_{i}" };
                    windows[i].Create();
                } else if (windows[i].width != w || windows[i].height != h) {
                    windows[i].Release(); windows[i].width = w; windows[i].height = h; windows[i].Create();
                }
            }
        }
    }

    // ---- Public API ---------------------------------------------------------

    // Set a single window's time using u in [0..1]
    public void SetWindow01(int windowIndex, double u01) {
        if (!_metaReady || windowIndex < 0 || windowIndex >= windows.Length) return;
        u01 = Mathf.Clamp01((float)u01);
        _uTargets[windowIndex] = u01;
        if (_pending.Add(windowIndex)) _queue.Enqueue(windowIndex);
        if (!_workerRunning) StartCoroutine(Worker());
    }

    // Convenience: set many at once
    public void SetAll01(params double[] u01s) {
        int n = Mathf.Min(u01s.Length, windows.Length);
        for (int i = 0; i < n; i++) SetWindow01(i, u01s[i]);
    }

    // Optional helpers
    public void SetWindowBySeconds(int windowIndex, double seconds) {
        if (!_metaReady) return;
        double u = (_durationSec <= 0.0) ? 0.0 : Mathf.Clamp01((float)(seconds / _durationSec));
        SetWindow01(windowIndex, u);
    }
    public void ReleaseDecoder() {
        player.CloseMedia();
        _metaReady = false;
    }

    // ---- Internals ----------------------------------------------------------

    double UToSeconds(double u01) {
        double pad = System.Math.Max(0.0, clampPaddingSeconds);
        double max = System.Math.Max(0.0, _durationSec - pad);
        return u01 * max;                        // 0 -> start, 1 -> ~end
    }

    IEnumerator Worker() {
        _workerRunning = true;
        if (!player.Control.IsPaused()) player.Pause();

        while (_queue.Count > 0) {
            int i = _queue.Dequeue();
            _pending.Remove(i);

            double t = UToSeconds(_uTargets[i]);
            player.Control.Seek(t);
            while (player.Control.IsSeeking()) yield return null;
            yield return null;                   // allow frame to present while paused

            var src = player.TextureProducer.GetTexture();
            if (src != null && windows[i] != null) {
                Graphics.Blit(src, windows[i]); // snapshot into that window
            }
        }
        _workerRunning = false;
    }
}

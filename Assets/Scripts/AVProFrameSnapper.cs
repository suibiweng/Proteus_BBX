using System.Collections;
using UnityEngine;
using RenderHeads.Media.AVProVideo;

public class AVProFrameSnapper : MonoBehaviour {
    public MediaPlayer player;                 // assign in Inspector
    public double[] timesSeconds = {0, .5, 1, 1.5, 2};
    public RenderTexture[] targets = new RenderTexture[5]; // assign 5 RTs (same size as video)

    IEnumerator Start() {
        // Ensure it's loaded but NOT auto-playing
        if (!player.OpenMedia(false)) yield break;

        // Wait until metadata is ready (duration, size, etc.)
        bool metaReady = false;
        player.Events.AddListener((p, ev, err) => {
            if (ev == MediaPlayerEvent.EventType.MetaDataReady) metaReady = true;
        });
        while (!metaReady) yield return null;

        player.Pause(); // we're capturing stills

        for (int i = 0; i < Mathf.Min(timesSeconds.Length, targets.Length); i++) {
            player.Control.Seek(timesSeconds[i]);                 // accurate seek
            // wait until seek finishes
            while (player.Control.IsSeeking()) yield return null;

            // Nudge a frame on platforms that require a render tick while paused
            yield return null;                                    // let AVPro present the frame
            // If a device won't show the frame while paused, uncomment:
            // player.Play(); yield return null; player.Pause();

            var src = player.TextureProducer.GetTexture();        // current video frame texture
            if (src != null && targets[i] != null) {
                Graphics.Blit(src, targets[i]);                   // copy into your RT
            }
        }

        player.CloseMedia(); // release decoder – you’re now just showing 5 textures
    }
}

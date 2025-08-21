using UnityEngine;

namespace Raymarcher.ExampleContent
{
    public sealed class RMSample_FPSTracker : MonoBehaviour
    {
        public bool showFPS = true;

        private readonly string displayFormat = "{0} FPS";

        private float timer;
        private float avgFPS;
        private string displayText;

        private void Awake()
        {
            Application.targetFrameRate = 300;
        }

        private void Update()
        {
            if (!showFPS)
                return;

            float timelapse = Time.smoothDeltaTime;
            timer = timer <= 0 ? 0 : timer -= timelapse;

            if (timer <= 0) avgFPS = (int)(1f / timelapse);
            displayText = string.Format(displayFormat, avgFPS.ToString());
        }

        private void OnGUI()
        {
            if (!showFPS)
                return;

            GUILayout.BeginArea(new Rect(Screen.width / 2, 20, 500, 300));
            GUILayout.Label(displayText);
            GUILayout.EndArea();
        }
    }
}
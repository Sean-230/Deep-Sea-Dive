using UnityEngine;

namespace DeepSeaDive.UI
{
    // End of the Tutorial (GDD 15.9, T13 and T14): the lines appear one by one, then the opening story. Space skips.
    public class SignalLostView : MonoBehaviour
    {
        public GameObject[] lines;
        public float step = 2.2f;
        float shownAt;

        void OnEnable()
        {
            shownAt = Time.unscaledTime;
            Reveal();
        }

        void Update()
        {
            Reveal();
            if (Time.unscaledTime - shownAt > step * (lines.Length + 1)) GetComponentInParent<UIManager>(true).StartStory();
        }

        void Reveal()
        {
            for (int i = 0; i < lines.Length; i++) lines[i].SetActive(Time.unscaledTime - shownAt >= step * i);
        }
    }
}

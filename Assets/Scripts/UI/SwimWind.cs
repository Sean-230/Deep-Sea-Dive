using UnityEngine;
using UnityEngine.UI;

namespace DeepSeaDive.UI
{
    // Fast swimming: thin water streaks rush out from the middle of the view, like wind. Built in code under the HUD.
    public class SwimWind : MonoBehaviour
    {
        const int Lines = 26;
        public float Target;        // 1 while swimming fast, else 0
        public float Strength { get; private set; }
        RectTransform[] lines;
        float[] angle, phase, speed;

        public static SwimWind Create(Transform hud)
        {
            var go = new GameObject("SwimWind", typeof(RectTransform));
            go.transform.SetParent(hud, false);
            go.transform.SetAsFirstSibling();       // behind the gauges and the prompts
            var rect = (RectTransform)go.transform;
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.sizeDelta = Vector2.zero;
            var wind = go.AddComponent<SwimWind>();
            wind.lines = new RectTransform[Lines]; wind.angle = new float[Lines]; wind.phase = new float[Lines]; wind.speed = new float[Lines];
            for (int i = 0; i < Lines; i++)
            {
                var line = new GameObject("Streak", typeof(RectTransform), typeof(Image));
                line.transform.SetParent(go.transform, false);
                var image = line.GetComponent<Image>();
                image.color = new Color(0.85f, 1f, 1f, 0.28f);
                image.raycastTarget = false;
                wind.lines[i] = (RectTransform)line.transform;
                wind.angle[i] = i * 360f / Lines + Random.Range(-6f, 6f);
                wind.phase[i] = Random.value;
                wind.speed[i] = Random.Range(1.4f, 2.4f);
            }
            return wind;
        }

        void Update()
        {
            Strength = Mathf.MoveTowards(Strength, Target, Time.unscaledDeltaTime * 4);
            bool on = Strength > 0.02f;
            for (int i = 0; i < Lines; i++)
            {
                lines[i].gameObject.SetActive(on);
                if (!on) continue;
                float t = (phase[i] + Time.unscaledTime * speed[i]) % 1;      // 0 near the middle, 1 at the edge
                float reach = Mathf.Max(Screen.width, Screen.height) * 0.62f;
                float r = Mathf.Lerp(0.3f, 1f, t * t) * reach;
                float length = (30 + 170 * t) * Strength;
                lines[i].localRotation = Quaternion.Euler(0, 0, angle[i]);
                lines[i].sizeDelta = new Vector2(length, 2.5f);
                lines[i].anchoredPosition = Quaternion.Euler(0, 0, angle[i]) * Vector3.right * r;
                var c = lines[i].GetComponent<Image>().color;
                c.a = 0.3f * Strength * Mathf.Sin(t * Mathf.PI);
                lines[i].GetComponent<Image>().color = c;
            }
        }
    }
}

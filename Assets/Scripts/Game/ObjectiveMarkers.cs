using System.Collections.Generic;
using UnityEngine;

namespace DeepSeaDive.Game
{
    // Arrows over the things the Tutorial points at; one for a thing out of view sits near the edge and points towards it.
    public class ObjectiveMarkers : MonoBehaviour
    {
        // Part of the screen an arrow stays in, clear of the meters, messages, prompt and slots.
        static readonly Rect Area = Rect.MinMaxRect(0.08f, 0.3f, 0.92f, 0.74f);
        public Camera view;
        public RectTransform[] arrows;      // the sprite points up

        public void Show(IReadOnlyList<Vector3> targets)
        {
            for (int i = 0; i < arrows.Length; i++)
            {
                bool used = i < targets.Count;
                arrows[i].gameObject.SetActive(used);
                if (!used) continue;
                var p = view.WorldToViewportPoint(targets[i]);
                var on = new Vector2(p.x, p.y);
                var towards = Vector2.down;     // over the thing, pointing down at it
                if (p.z <= 0 || !Area.Contains(on))
                {
                    Vector2 local = view.transform.InverseTransformPoint(targets[i]);
                    if (p.z <= 0) local = new Vector2(local.x < 0 ? -1 : 1, 0);     // behind: turn left or right
                    towards = local.sqrMagnitude > 1e-6f ? local.normalized : Vector2.right;
                    // From the middle towards the thing, as far as the area allows.
                    var step = new Vector2(towards.x / view.aspect, towards.y);
                    float reach = Mathf.Min((step.x > 0 ? Area.xMax - 0.5f : 0.5f - Area.xMin) / Mathf.Max(Mathf.Abs(step.x), 1e-4f),
                        (step.y > 0 ? Area.yMax - 0.5f : 0.5f - Area.yMin) / Mathf.Max(Mathf.Abs(step.y), 1e-4f));
                    on = new Vector2(0.5f, 0.5f) + step * reach;
                }
                arrows[i].anchorMin = arrows[i].anchorMax = on;
                arrows[i].anchoredPosition = towards * (Mathf.Sin(Time.time * 4) * 8);
                arrows[i].localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(towards.y, towards.x) * Mathf.Rad2Deg - 90);
            }
        }
    }
}

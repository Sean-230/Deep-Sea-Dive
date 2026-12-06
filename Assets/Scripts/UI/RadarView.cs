using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace DeepSeaDive.UI
{
    // The arm radar (GDD 17.6): the player is the centre, up is where the player faces.
    public class RadarView : MonoBehaviour
    {
        public const float Range = 35;      // metres from the centre to the rim; anything further sits on the rim

        public RectTransform sweep, ferry, fragment, rare;
        public GameObject signalKey, rareKey;     // the "Signal" and "Rare" words under the dial, shown only while that blip is on it
        public float radius = 180;
        public const int JunkDots = 12;
        public static readonly Color TrashColor = new Color(0.3f, 1f, 0.75f);     // the trash halo colour (WorldItem.TrashGlow)
        RectTransform[] junk;
        public int ActiveJunk => junk.Count(j => j.gameObject.activeSelf);

        void Awake()
        {
            junk = new RectTransform[JunkDots];
            for (int i = 0; i < JunkDots; i++)
            {
                junk[i] = Instantiate(rare, rare.parent);
                junk[i].name = "junk " + i;
                junk[i].GetComponent<Graphic>().color = TrashColor;
                junk[i].gameObject.SetActive(false);
            }
        }

        // heading: degrees clockwise from north. Offsets are metres (x east, y north) from the player; null hides the blip.
        public void Set(float heading, Vector2 toFerry, Vector2? toFragment, Vector2? toRare)
        {
            Place(ferry, heading, toFerry);
            Place(fragment, heading, toFragment);
            Place(rare, heading, toRare);
            if (signalKey) signalKey.SetActive(toFragment.HasValue);
            if (rareKey) rareKey.SetActive(toRare.HasValue);
        }

        // Loose trash still in the sea: one teal dot each, up to JunkDots, offsets as in Set.
        public void SetJunk(float heading, IList<Vector2> offsets)
        {
            for (int i = 0; i < junk.Length; i++) Place(junk[i], heading, i < offsets.Count ? offsets[i] : (Vector2?)null);
        }

        void Place(RectTransform blip, float heading, Vector2? offset)
        {
            blip.gameObject.SetActive(offset.HasValue);
            if (!offset.HasValue) return;
            Vector2 turned = Quaternion.Euler(0, 0, heading) * offset.Value;
            blip.anchoredPosition = Vector2.ClampMagnitude(turned * (radius / Range), radius);
        }

        void Update() => sweep.Rotate(0, 0, -90 * Time.deltaTime);
    }
}

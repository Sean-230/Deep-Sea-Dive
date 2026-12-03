using UnityEngine;

namespace DeepSeaDive.UI
{
    // The arm radar (GDD 17.6): the player is the centre, up is where the player faces.
    public class RadarView : MonoBehaviour
    {
        public const float Range = 60;      // metres from the centre to the rim; anything further sits on the rim

        public RectTransform sweep, ferry, fragment, rare;
        public GameObject signalKey, rareKey;     // the "Signal" and "Rare" words under the dial, shown only while that blip is on it
        public float radius = 180;

        // heading: degrees clockwise from north. Offsets are metres (x east, y north) from the player; null hides the blip.
        public void Set(float heading, Vector2 toFerry, Vector2? toFragment, Vector2? toRare)
        {
            Place(ferry, heading, toFerry);
            Place(fragment, heading, toFragment);
            Place(rare, heading, toRare);
            if (signalKey) signalKey.SetActive(toFragment.HasValue);
            if (rareKey) rareKey.SetActive(toRare.HasValue);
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

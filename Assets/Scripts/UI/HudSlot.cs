using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DeepSeaDive.UI
{
    // One inventory slot with its flare count badge and small tank or battery meter.
    public class HudSlot : MonoBehaviour
    {
        public Image frame, icon, meterFill;
        public GameObject badge, meter;
        public TMP_Text count;
        public Sprite normal, active;

        // number 0 hides the badge; charge below 0 hides the meter.
        public void Set(Sprite item, bool selected, int number, float charge)
        {
            frame.sprite = selected ? active : normal;
            icon.sprite = item;
            icon.enabled = item != null;
            badge.SetActive(number > 0);
            count.text = number.ToString();
            meter.SetActive(charge >= 0);
            meterFill.fillAmount = Mathf.Clamp01(charge);
        }
    }
}

using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DeepSeaDive.UI
{
    // "Ocean Fragment x/4": a faded picture without a tick is a fragment still missing (GDD 16).
    public class FragmentMeter : MonoBehaviour
    {
        public Image[] pieces;
        public GameObject[] marks;
        public TMP_Text count;

        public void Set(int collected)
        {
            count.text = UIStrings.FragmentStatus.Replace("{n}", collected.ToString());
            for (int i = 0; i < pieces.Length; i++)
            {
                pieces[i].color = new Color(1, 1, 1, i < collected ? 1 : 0.25f);
                marks[i].SetActive(i < collected);
            }
        }
    }
}

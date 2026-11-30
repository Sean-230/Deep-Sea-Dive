using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

namespace DeepSeaDive.UI
{
    // Day summary: trash brought back, estimated value, trash lost (GDD 15.2).
    public class SummaryView : MonoBehaviour
    {
        public UICard chipPrefab;
        public Transform brought, lost;
        public TMP_Text value;

        public void Set(IList<SellView.Item> broughtBack, IList<SellView.Item> lostItems)
        {
            Fill(brought, broughtBack);
            Fill(lost, lostItems);
            value.text = UIStrings.Value + ": " + broughtBack.Sum(i => i.price) + " " + UIStrings.Credits;
        }

        void Fill(Transform list, IList<SellView.Item> items)
        {
            for (int i = list.childCount - 1; i >= 0; i--)
            {
                var old = list.GetChild(i).gameObject;
                old.SetActive(false);
                old.transform.SetParent(null, false);
                Destroy(old);
            }
            // One chip per junk type, so all 13 types fit without scrolling.
            foreach (var group in items.GroupBy(i => i.name))
            {
                var chip = Instantiate(chipPrefab, list);
                chip.icon.sprite = group.First().icon;
                chip.title.text = group.Key;
                chip.detail.text = "x" + group.Count();
            }
        }
    }
}

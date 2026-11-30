using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DeepSeaDive.UI
{
    // Sell terminal: cargo list plus the one trash fact shown after each transaction (GDD 15.7).
    public class SellView : MonoBehaviour
    {
        [Serializable]
        public class Item
        {
            public string name;
            public Sprite icon;
            public int price;
        }

        public UICard rowPrefab;
        public Transform content;
        public Button sellAll;
        public TMP_Text value;
        public GameObject factBox;
        public Image factIcon;
        public TMP_Text factName, fact;

        public void SetCargo(IList<Item> cargo)
        {
            for (int i = content.childCount - 1; i >= 0; i--)
            {
                var old = content.GetChild(i).gameObject;
                old.SetActive(false);
                old.transform.SetParent(null, false);
                Destroy(old);
            }
            int total = 0;
            for (int i = 0; i < cargo.Count; i++)
            {
                var row = Instantiate(rowPrefab, content);
                row.icon.sprite = cargo[i].icon;
                row.title.text = cargo[i].name;
                row.detail.text = cargo[i].price + " " + UIStrings.Credits;
                row.button.GetComponent<UIButtonAction>().arg = i;
                total += cargo[i].price;
            }
            value.text = UIStrings.Value + ": " + total + " " + UIStrings.Credits;
            sellAll.interactable = cargo.Count > 0;
        }

        public void ShowFact(Item sold)
        {
            factBox.SetActive(sold != null);
            if (sold == null) return;
            factIcon.sprite = sold.icon;
            factName.text = sold.name;
            fact.text = UIStrings.Fact(sold.name);
        }
    }
}

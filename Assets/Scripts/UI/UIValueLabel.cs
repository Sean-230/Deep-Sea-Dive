using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DeepSeaDive.UI
{
    // A text (or bar) that mirrors one value held by UIManager.
    public class UIValueLabel : MonoBehaviour
    {
        public UIValue kind;
        public TMP_Text text;
        public Image fill;

        public void Apply(UIManager ui)
        {
            if (kind == UIValue.QuotaBar)
            {
                fill.fillAmount = ui.quota > 0 ? Mathf.Clamp01(ui.sold / (float)ui.quota) : 0;
                return;
            }
            int seconds = Mathf.Max(0, Mathf.CeilToInt(ui.secondsLeft));
            text.text = kind switch
            {
                UIValue.Money => ui.money + " " + UIStrings.Credits,
                UIValue.CreditsAmount => UIStrings.Credits + " " + ui.money,
                UIValue.Day => UIStrings.Day.Replace("{n}", ui.day.ToString()),
                UIValue.Cycle => UIStrings.Cycle.Replace("{n}", ui.cycle.ToString()),
                UIValue.Quota => UIStrings.Quota.Replace("{sold}", ui.sold.ToString()).Replace("{quota}", ui.quota.ToString()),
                UIValue.Time => UIStrings.Time.Replace("{time}", $"{seconds / 60:00}:{seconds % 60:00}"),
                UIValue.TotalTrash => UIStrings.TotalTrash + ": " + ui.totalTrash,
                _ => ""
            };
        }
    }
}

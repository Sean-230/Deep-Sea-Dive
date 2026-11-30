using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DeepSeaDive.UI
{
    // The six opening pages (GDD 15.9, C1 to C6). Space skips all of them; see UIManager.
    public class IntroView : MonoBehaviour
    {
        public Sprite[] pictures;       // one per page; two pages may share a picture
        public Image picture;
        public TMP_Text body, counter;
        int page;
        float shownAt, startScale = 1;

        public void Restart() => Show(0);

        // False when there is no next page.
        public bool Next()
        {
            if (page + 1 >= UIStrings.Opening.Length) return false;
            Show(page + 1);
            return true;
        }

        void Show(int index)
        {
            page = index;
            // A picture used twice keeps zooming on its second page instead of jumping back.
            startScale = index > 0 && pictures[index] == pictures[index - 1] ? 1.06f : 1;
            shownAt = Time.unscaledTime;
            picture.sprite = pictures[index];
            body.text = UIStrings.Opening[index];
            counter.text = index + 1 + " / " + UIStrings.Opening.Length;
        }

        void Update() => picture.rectTransform.localScale = Vector3.one * (startScale + Mathf.Min(0.06f, (Time.unscaledTime - shownAt) * 0.006f));
    }
}

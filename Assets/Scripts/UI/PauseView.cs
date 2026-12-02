using UnityEngine;

namespace DeepSeaDive.UI
{
    // Skip Tutorial is offered only while the Tutorial runs (GDD 15.2).
    public class PauseView : MonoBehaviour
    {
        public GameObject skip;

        void OnEnable()
        {
            var ui = GetComponentInParent<UIManager>(true);
            skip.SetActive(ui && ui.tutorial);
        }
    }
}

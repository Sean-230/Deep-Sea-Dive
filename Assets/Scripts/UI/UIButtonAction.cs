using UnityEngine;
using UnityEngine.UI;

namespace DeepSeaDive.UI
{
    // The click handler of every button: forwards to the UIManager above it, so screen prefabs stay self-contained.
    [RequireComponent(typeof(Button))]
    public class UIButtonAction : MonoBehaviour
    {
        public UIAction action;
        public int arg;

        void Awake() => GetComponent<Button>().onClick.AddListener(Press);

        void Press() => GetComponentInParent<UIManager>(true).Do(action, arg);
    }
}

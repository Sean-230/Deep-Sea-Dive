using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DeepSeaDive.UI
{
    // Settings (GDD 15.2). Stores the values; audio and camera code read them or listen to Changed.
    public class SettingsView : MonoBehaviour
    {
        public static readonly string[] Keys = { "ui.music", "ui.effects", "ui.sensitivity" };
        public static readonly float[] Defaults = { 0.8f, 0.8f, 0.5f };

        public Slider[] sliders;        // music, effects, mouse sensitivity, all 0..1
        public TMP_Text[] values;
        public Toggle fullscreen;
        public event Action Changed;
        public TMP_Text cameraLabel;
        public GameObject cameraRow;    // shown only when UIManager.thirdPersonReady

        // First or third person (GDD 4.1). Saved here; the player camera reads it and listens to CameraChanged.
        const string CameraKey = "ui.thirdPerson";
        public static event Action CameraChanged;
        public static bool ThirdPerson
        {
            get => PlayerPrefs.GetInt(CameraKey, 0) == 1;
            set { PlayerPrefs.SetInt(CameraKey, value ? 1 : 0); CameraChanged?.Invoke(); }
        }
        public static string CameraName => ThirdPerson ? UIStrings.ThirdPerson : UIStrings.FirstPerson;

        public void ShowCamera() => cameraLabel.text = CameraName;

        void OnEnable()
        {
            var ui = GetComponentInParent<UIManager>(true);
            cameraRow.SetActive(ui && ui.thirdPersonReady);
            ShowCamera();
        }

        void Awake()
        {
            for (int i = 0; i < sliders.Length; i++)
            {
                int n = i;
                sliders[n].SetValueWithoutNotify(PlayerPrefs.GetFloat(Keys[n], Defaults[n]));
                Show(n);
                sliders[n].onValueChanged.AddListener(v =>
                {
                    PlayerPrefs.SetFloat(Keys[n], v);
                    Show(n);
                    Changed?.Invoke();
                });
            }
            fullscreen.SetIsOnWithoutNotify(Screen.fullScreen);
            fullscreen.onValueChanged.AddListener(on =>
            {
                Screen.fullScreen = on;
                Changed?.Invoke();
            });
        }

        void Show(int i) => values[i].text = Mathf.RoundToInt(sliders[i].value * 100) + "%";

        void OnDisable() => PlayerPrefs.Save();
    }
}

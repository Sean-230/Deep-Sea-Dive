using System;
using TMPro;
using UnityEngine;

namespace DeepSeaDive.UI
{
    // The one confirmation box, used for quitting, submitting the quota and the special mission.
    public class ConfirmView : MonoBehaviour
    {
        public TMP_Text message, yesLabel, noLabel;
        Action onYes;

        public void Set(string text, string yes, string no, Action confirmed)
        {
            message.text = text;
            yesLabel.text = yes;
            noLabel.text = no;
            onYes = confirmed;
        }

        public void Accept()
        {
            var action = onYes;
            onYes = null;
            action?.Invoke();
        }
    }
}

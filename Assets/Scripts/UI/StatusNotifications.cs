using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Abyss.UI
{
    public sealed class StatusNotifications : MonoBehaviour
    {
        [SerializeField] private Text label;
        [SerializeField] private GameObject panel;
        [SerializeField] private float duration = 3f;
        private readonly List<(string text, float expires)> messages = new();

        public void Show(string message)
        {
            if (string.IsNullOrWhiteSpace(message)) return;
            messages.RemoveAll(item => item.text == message);
            if (messages.Count == 3) messages.RemoveAt(0);
            messages.Add((message, Time.unscaledTime + duration));
            Refresh();
        }

        public void ShowItemAcquired(string itemName, int count = 1)
        {
            Show($"{itemName} x{count} acquired");
        }

        private void Update()
        {
            if (messages.RemoveAll(item => item.expires <= Time.unscaledTime) > 0)
                Refresh();
        }

        private void OnDisable()
        {
            messages.Clear();
            if (panel != null) panel.SetActive(false);
        }

        private void Refresh()
        {
            label.text = string.Join("\n", messages.ConvertAll(item => item.text));
            panel.SetActive(messages.Count > 0);
        }
    }
}

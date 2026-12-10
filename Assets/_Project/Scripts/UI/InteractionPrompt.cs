using BillionCansFactory.Core;
using TMPro;
using UnityEngine;

namespace BillionCansFactory.UI
{
    /// <summary>
    /// Contextual interaction hint ("Press E — Sell cans") shown when the
    /// PlayerInteractor targets something (guide section 7).
    /// </summary>
    public class InteractionPrompt : MonoBehaviour
    {
        [SerializeField] private TextMeshProUGUI promptText;
        [SerializeField] private GameObject promptRoot;

        private void OnEnable() => GameEvents.OnInteractionPromptChanged += OnPromptChanged;
        private void OnDisable() => GameEvents.OnInteractionPromptChanged -= OnPromptChanged;

        private void OnPromptChanged(string text)
        {
            bool show = !string.IsNullOrEmpty(text);
            if (promptRoot != null) promptRoot.SetActive(show);
            if (show && promptText != null) promptText.text = text;
        }
    }
}

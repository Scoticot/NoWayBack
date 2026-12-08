using System.Collections;
using UnityEngine;
using TMPro;

namespace NoWayBack
{
    public class SubtitleUI : MonoBehaviour
    {
        public static SubtitleUI Instance { get; private set; }

        [SerializeField] private TextMeshProUGUI subtitleText;
        private Coroutine _routine;

        private void Awake()
        {
            Instance = this;
        }

        public void SetTextComponent(TextMeshProUGUI tmp)
        {
            subtitleText = tmp;
            if (subtitleText != null) subtitleText.text = "";
        }

        public void Show(string message, float duration = 4f)
        {
            if (subtitleText == null) return;
            if (_routine != null) StopCoroutine(_routine);
            _routine = StartCoroutine(ShowRoutine(message, duration));
        }

        private IEnumerator ShowRoutine(string message, float duration)
        {
            subtitleText.text = "";
            for (int i = 0; i < message.Length; i++)
            {
                subtitleText.text += message[i];
                yield return new WaitForSeconds(0.018f);
            }
            yield return new WaitForSeconds(duration);
            subtitleText.text = "";
            _routine = null;
        }
    }
}

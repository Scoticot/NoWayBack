using UnityEngine;

namespace NoWayBack
{
    /// <summary>
    /// Forester's hand-drawn paper map lying on the cabin table beside his diary.
    /// Picking it up unlocks the Map tab [M] in Daniel's notebook showing the way
    /// to the Forester's acquaintance at the lookout watchtower.
    /// </summary>
    public class ForesterMapPickup : MonoBehaviour, IInteractable
    {
        [SerializeField] private string prompt = "Снять карту со стены";
        [SerializeField] private string noteTitle = "Карта лесника";
        [TextArea(3, 8)]
        [SerializeField] private string noteBody =
            "Со стены в хижине снята потрёпанная карта лесника.\n\n" +
            "<mark=#4CAF5055>На ней отмечен маршрут от хижины до сторожевой вышки. Откройте [M], чтобы свериться с картой.</mark>";
        [SerializeField] private string subtitleWithCompass =
            "Карта лесника... Вместе с компасом можно найти дорогу к вышке. [M]";
        [SerializeField] private string subtitleWithoutCompass =
            "Карта лесника... На столе ещё лежит компас — с ним проще ориентироваться в лесу. [M]";

        private bool _picked;

        public string InteractionPrompt => prompt;

        private void Start()
        {
            if (NotebookUI.HasForesterMapSaved())
            {
                _picked = true;
                gameObject.SetActive(false);
            }
        }

        public void Interact()
        {
            if (_picked) return;
            _picked = true;

            ProceduralAudioManager.Instance?.PlayPageFlip();
            NotebookUI.Instance?.GiveMap();
            NotebookUI.Instance?.AddNote(noteTitle, noteBody);

            bool hasCompass = NotebookUI.Instance != null && NotebookUI.Instance.HasCompass;
            string line = hasCompass ? subtitleWithCompass : subtitleWithoutCompass;
            if (!string.IsNullOrEmpty(line))
                SubtitleUI.Instance?.Show(line, 5.5f);

            gameObject.SetActive(false);
        }
    }
}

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
        [SerializeField] private string prompt = "Взять карту лесника";
        [SerializeField] private string noteTitle = "Карта лесника";
        [TextArea(3, 8)]
        [SerializeField] private string noteBody =
            "На столе рядом с оборвавшимся дневником нашлась потрёпанная карта лесника.\n\n" +
            "<mark=#4CAF5055>На ней отмечена старая северная тропа к сторожевой вышке — там дежурит его знакомый, у которого есть связь. Откройте карту [M], чтобы сверить маршрут.</mark>";
        [SerializeField] private string subtitleAfterPickup =
            "Карта лесника... На ней отмечена дорога к его знакомому на сторожевой вышке. [M — открыть карту]";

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

            if (!string.IsNullOrEmpty(subtitleAfterPickup))
                SubtitleUI.Instance?.Show(subtitleAfterPickup, 5.5f);

            gameObject.SetActive(false);
        }
    }
}

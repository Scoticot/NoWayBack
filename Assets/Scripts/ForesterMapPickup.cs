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
        [SerializeField] private string prompt = "Взять карту и компас лесника";
        [SerializeField] private string noteTitle = "Карта и компас лесника";
        [TextArea(3, 8)]
        [SerializeField] private string noteBody =
            "На столе рядом с оборвавшимся дневником нашлись потрёпанная карта лесника и его латунный компас.\n\n" +
            "<mark=#4CAF5055>На карте отмечены развилки до сторожевой вышки: у сломанного столба брать левее (СЗ), а у камня с красной меткой — правее (СВ) в гору. Откройте [M], чтобы свериться с картой и компасом.</mark>";
        [SerializeField] private string subtitleAfterPickup =
            "Карта и компас лесника... На ней отмечены развилки до вышки. [M — открыть карту и компас]";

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

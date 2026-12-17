using UnityEngine;

namespace NoWayBack
{
    /// <summary>
    /// Forester's antique brass pocket compass lying on the cabin work table.
    /// Picking it up removes the 3D compass from the table and unlocks the live working
    /// brass compass on the right page of the [M] Map tab in Daniel's notebook.
    /// </summary>
    public class ForesterCompassPickup : MonoBehaviour, IInteractable
    {
        [SerializeField] private string prompt = "Взять компас лесника";
        [SerializeField] private string subtitleWithMap =
            "Латунный компас лесника... Теперь вместе с картой можно найти дорогу к вышке. [M]";
        [SerializeField] private string subtitleWithoutMap =
            "Латунный компас лесника... Красная стрелка показывает на север. На стене ещё висит карта. [M]";

        private bool _picked;

        public string InteractionPrompt => prompt;

        private void Start()
        {
            if (NotebookUI.HasForesterCompassSaved())
            {
                _picked = true;
                gameObject.SetActive(false);
            }
        }

        public void Interact()
        {
            if (_picked) return;
            _picked = true;

            ProceduralAudioManager.Instance?.PlayClueMarkerPing(0.32f);
            NotebookUI.Instance?.GiveCompass();

            bool hasMap = NotebookUI.Instance != null && NotebookUI.Instance.HasMap;
            string line = hasMap ? subtitleWithMap : subtitleWithoutMap;
            if (!string.IsNullOrEmpty(line))
                SubtitleUI.Instance?.Show(line, 5.0f);

            gameObject.SetActive(false);
        }
    }
}

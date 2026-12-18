using UnityEngine;

namespace NoWayBack
{
    public class NotePickup : MonoBehaviour, IInteractable
    {
        [SerializeField] private string prompt = "Прочитать записку";
        [SerializeField] private string noteTitle = "ЗАПИСЬ 03 — ДОМ ЛЕСНИЧЕГО";
        [TextArea] [SerializeField] private string noteBody = "";
        [SerializeField] private float madnessValue = 0.55f;

        private bool _picked;
        public string InteractionPrompt => _picked ? "Записка уже в блокноте" : prompt;

        public void Configure(string title, string body, float madness)
        {
            noteTitle = title;
            noteBody = body;
            madnessValue = madness;
        }

        public void Interact()
        {
            if (_picked)
            {
                NotebookUI.Instance?.ToggleNotebook(true, 0);
                return;
            }

            _picked = true;
            ProceduralAudioManager.Instance?.PlayNotebookWrite();
            NotebookUI.Instance?.AddNote(noteTitle, noteBody);
            SanityDirector.Instance?.SetTargetMadness(madnessValue);
            SubtitleUI.Instance?.Show("Чёрт... Я сам так пишу букву «д». Отметка оврага добавлена в блокнот [TAB].", 5f);
        }
    }
}

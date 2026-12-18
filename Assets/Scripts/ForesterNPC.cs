using UnityEngine;

namespace NoWayBack
{
    public class ForesterNPC : MonoBehaviour, IInteractable
    {
        public string InteractionPrompt => "Поговорить с Лесником";

        public void Interact()
        {
            DialogueManager.Instance?.StartForesterIntro();
        }
    }
}

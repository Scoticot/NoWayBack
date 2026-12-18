using UnityEngine;

namespace NoWayBack
{
    /// <summary>
    /// Personal diary of the lonely Forester lying on the cabin table.
    /// Entries recount his isolation and strange forest incidents, ending abruptly
    /// when he hears a sound outside and grabs his rifle to check.
    /// </summary>
    public class ForesterDiaryPickup : MonoBehaviour, IInteractable
    {
        [SerializeField] private string noteTitle = "Дневник лесника";
        [TextArea(4, 10)]
        [SerializeField] private string leftPageText =
            "<b>14 октября</b>\n" +
            "Третью неделю ни души. Рация сдохла ещё в сентябре — одна надежда на знакомого со сторожевой вышки. Пишу сюда, просто чтобы не одичать окончательно.\n\n" +
            "<b>17 октября</b>\n" +
            "На обходе лес вдруг стих — ни ветра, ни птиц. Будто кто-то бродит по моему участку по ночам, но следов на земле нет.";

        [SerializeField] private string rightPageHeader = "Последняя запись";
        [TextArea(4, 10)]
        [SerializeField] private string rightPageText =
            "<b>19 октября, ночь</b>\n" +
            "Печь топится, а по спине ледяной холод. Всё кажется, что из-за сосен кто-то смотрит прямо в окна.\n\n" +
            "Погоди... Я услышал какой-то звук снаружи. За крыльцом хрустнули ветки. Ружьё наготове, пойду проверю, что там—\n\n" +
            "<i>(Строчка резко обрывается, чернила смазаны по краю листа.)</i>";

        [SerializeField] private string subtitleOnRead =
            "Запись оборвалась на полуслове... Он услышал звук, взял ружьё и ушёл. На стене висит карта, а на столе лежит компас.";

        private bool _hasRead;

        public string InteractionPrompt => _hasRead
            ? "Перечитать дневник лесника"
            : "Прочитать дневник лесника";

        public void Interact()
        {
            if (!_hasRead)
            {
                _hasRead = true;
                NotebookUI.Instance?.AddNoteSpread(noteTitle, leftPageText, rightPageHeader, rightPageText, true);
                if (!string.IsNullOrEmpty(subtitleOnRead))
                    SubtitleUI.Instance?.Show(subtitleOnRead, 5.5f);
            }
            else
            {
                NotebookUI.Instance?.OpenNoteByTitle(noteTitle);
            }
        }
    }
}

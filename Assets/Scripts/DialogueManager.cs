using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace NoWayBack
{
    /// <summary>
    /// Mouthwashing-style dialogue box: typewriter text + per-speaker typing blips (no voice acting required).
    /// Implements the exact branching logic from Docs/Narrative/01_forester_intro.ink.
    /// </summary>
    public class DialogueManager : MonoBehaviour
    {
        public static DialogueManager Instance { get; private set; }

        [SerializeField] private GameObject dialogueRoot;
        [SerializeField] private TextMeshProUGUI speakerText;
        [SerializeField] private TextMeshProUGUI lineText;
        [SerializeField] private Button choice1Btn;
        [SerializeField] private Button choice2Btn;
        [SerializeField] private TextMeshProUGUI choice1Text;
        [SerializeField] private TextMeshProUGUI choice2Text;

        public bool IsDialogueOpen { get; private set; }
        public bool IntroCompleted { get; private set; }

        private PlayerController _player;
        private bool _pressedAboutCult;
        private Coroutine _typingRoutine;

        private void Awake()
        {
            Instance = this;
            _player = FindFirstObjectByType<PlayerController>();
        }

        public void BindUI(
            GameObject root,
            TextMeshProUGUI speaker,
            TextMeshProUGUI line,
            Button c1, TextMeshProUGUI c1Text,
            Button c2, TextMeshProUGUI c2Text)
        {
            dialogueRoot = root;
            speakerText = speaker;
            lineText = line;
            choice1Btn = c1;
            choice1Text = c1Text;
            choice2Btn = c2;
            choice2Text = c2Text;
            if (dialogueRoot != null) dialogueRoot.SetActive(false);
        }

        public void StartForesterIntro()
        {
            if (IsDialogueOpen) return;
            IsDialogueOpen = true;
            if (dialogueRoot != null) dialogueRoot.SetActive(true);
            if (_player != null) _player.ControlsLocked = true;
            PlayerController.LockCursor(false);

            if (IntroCompleted)
            {
                ShowNode(
                    "Лесник",
                    "Я тебе карту дал. Иди по тропе к вышке, пока туман совсем не затянул.",
                    "Понял. [Закрыть]", CloseDialogue,
                    null, null);
                return;
            }

            ShowNode(
                "Лесник",
                "Туман садится. Если за грибами — опоздал. Дорогу назад к ночи затянет так, что вытянутой руки не увидишь.",
                "«Я журналист. Приехал из-за пропавших людей.»", () =>
                {
                    _pressedAboutCult = false;
                    StepAfterIntroChoice("Пресса... Все вы приезжаете, когда уже поздно.");
                },
                "«Где тут старая вышка? Говорят, здесь секта.»", () =>
                {
                    _pressedAboutCult = true;
                    StepAfterIntroChoice("Секта? Меньше городских сплетен читай. В этом лесу и без сектантов голову потерять просто.");
                });
        }

        private void StepAfterIntroChoice(string foresterReply)
        {
            ShowNode(
                "Лесник",
                foresterReply + "\n\nВот, держи карту. Обвёл тебе постройки: вышка у тропы и мой старый дом. Отметок, где ты сам идёшь, на ней нет — головой крути.",
                "[Взять карту]", () =>
                {
                    NotebookUI.Instance?.GiveMap();
                    ProceduralAudioManager.Instance?.PlayAmbulanceSiren(0.55f);
                    StepSirenHeard();
                },
                null, null);
        }

        private void StepSirenHeard()
        {
            ShowNode(
                "Дэниел",
                "Стоп... Ты слышал? Откуда в этой глуши скорая?",
                "«На трассе кто-то разбился?»", () =>
                {
                    StepParting("Какая скорая... До трассы отсюда вёрст десять. Ветер с оврага тянет, вот и кажется всякое.");
                },
                "«Ладно, померещилось. Что искать у вышки?»", () =>
                {
                    StepParting("На стволе рядом вырезано кое-что. И побрякушка висит. Сфотографируешь — сам поймёшь, надо ли дальше лезть.");
                });
        }

        private void StepParting(string foresterAnswer)
        {
            string extra = _pressedAboutCult
                ? "\nИ вот что, журналист. Плёнку на пустые сосны не переводи. Смотри под ноги у оврага."
                : "\nФонарь береги, он у тебя еле живой. И не ходи к оврагу, если в ушах звенеть начнёт.";

            ShowNode(
                "Лесник",
                foresterAnswer + extra,
                "«Разберусь. Мне нужен этот материал.» [Уйти]", () =>
                {
                    IntroCompleted = true;
                    NotebookUI.Instance?.AddNote(
                        "ЗАПИСЬ 01 — ОПУШКА",
                        "Редакция дала мне последний шанс — нужен громкий материал. Местные боятся Чёрного Лога, говорят о пропажах.\n" +
                        "Лесник дал бумажную карту. Странный тип — я даже не могу разглядеть его лицо. И эта сирена вдалеке...\n\n" +
                        "<mark=#4CAF5055>Нужно дойти по тропе до старой охотничьей вышки и сфотографировать знак на дереве рядом.</mark>");
                    ProceduralAudioManager.Instance?.PlayNotebookWrite();
                    CloseDialogue();
                    SubtitleUI.Instance?.Show("Карта и запись добавлены в блокнот [TAB / M]. Фонарик — [F], Камера — [ПКМ / Q].", 5f);
                },
                null, null);
        }

        private void ShowNode(string speaker, string text, string c1Label, Action c1Action, string c2Label, Action c2Action)
        {
            if (speakerText != null) speakerText.text = speaker.ToUpperInvariant();
            if (_typingRoutine != null) StopCoroutine(_typingRoutine);

            SetupButton(choice1Btn, choice1Text, c1Label, c1Action);
            SetupButton(choice2Btn, choice2Text, c2Label, c2Action);

            bool isForester = speaker.Contains("Лесник");
            _typingRoutine = StartCoroutine(TypeRoutine(text, isForester));
        }

        private void SetupButton(Button btn, TextMeshProUGUI label, string text, Action action)
        {
            if (btn == null) return;
            btn.onClick.RemoveAllListeners();
            bool active = !string.IsNullOrEmpty(text) && action != null;
            btn.gameObject.SetActive(active);
            if (active)
            {
                if (label != null) label.text = text;
                btn.onClick.AddListener(() => action());
            }
        }

        private IEnumerator TypeRoutine(string text, bool isForester)
        {
            lineText.text = "";
            for (int i = 0; i < text.Length; i++)
            {
                lineText.text += text[i];
                if (i % 2 == 0 && !char.IsWhiteSpace(text[i]))
                    ProceduralAudioManager.Instance?.PlayTypeBlip(isForester);
                yield return new WaitForSeconds(0.018f);
            }
            _typingRoutine = null;
        }

        private void CloseDialogue()
        {
            IsDialogueOpen = false;
            if (dialogueRoot != null) dialogueRoot.SetActive(false);
            if (_player != null) _player.ControlsLocked = false;
            PlayerController.LockCursor(true);
        }
    }
}

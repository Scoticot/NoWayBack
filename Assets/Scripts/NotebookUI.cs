using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;

namespace NoWayBack
{
    /// <summary>
    /// 3D Open Leather Notebook with 5 left bookmark tabs, curved double-page spread,
    /// bottom-right page arrows (◀ 1 / N ▶), green-highlighted story clues, photos & Kholat map.
    /// </summary>
    public class NotebookUI : MonoBehaviour
    {
        public static NotebookUI Instance { get; private set; }

        public struct NoteEntry
        {
            public string Title;
            public string Body;
        }

        public struct PhotoEntry
        {
            public string Title;
            public string Comment;
            public Texture2D Texture;
            public bool IsTorn;
        }

        [Header("3D Book Model & Smooth Open Animation")]
        [SerializeField] private Transform book3DRoot;
        [SerializeField] private Vector3 openLocalPos = new Vector3(0.015f, -0.005f, 0.42f);
        [SerializeField] private Vector3 closedLocalPos = new Vector3(0.015f, -0.45f, 0.36f);
        [SerializeField] private Vector3 openLocalEuler = new Vector3(0f, 180f, 0f);
        [SerializeField] private Vector3 closedLocalEuler = new Vector3(35f, 180f, 0f);
        [SerializeField] private MeshRenderer[] tab3DRenderers;
        [SerializeField] private Material tabActiveMat;
        [SerializeField] private Material tabIdleMat;

        [Header("World-Space Spread UI")]
        [SerializeField] private GameObject panelRoot; // Close button overlay or legacy fallback
        [SerializeField] private GameObject worldCanvasRoot;
        [SerializeField] private TextMeshProUGUI leftHeaderText;
        [SerializeField] private TextMeshProUGUI leftBodyText;
        [SerializeField] private TextMeshProUGUI rightHeaderText;
        [SerializeField] private TextMeshProUGUI rightBodyText;
        [SerializeField] private TextMeshProUGUI pageNumberText;
        [SerializeField] private RawImage photoDisplay;
        [SerializeField] private GameObject tornOverlay;
        [SerializeField] private GameObject mapRoot;
        [SerializeField] private Button prevPageBtn;
        [SerializeField] private Button nextPageBtn;
        [SerializeField] private Button closeBtn;
        [SerializeField] private Button[] tabButtons;

        private readonly List<NoteEntry> _notes = new List<NoteEntry>();
        private readonly List<PhotoEntry> _photos = new List<PhotoEntry>();
        private bool _hasMap = true;
        private bool _isOpen;
        // 0 = Справочник, 1 = Заметки, 2 = Фотоулики, 3 = Карта, 4 = Управление
        private int _currentTab;
        private int _pageIndex;
        private float _openLerp;

        private PlayerController _player;
        private Vector3[] _tabBaseLocalPos;

        private void Awake()
        {
            Instance = this;
            _player = FindAnyObjectByType<PlayerController>();

            if (tab3DRenderers != null && tab3DRenderers.Length > 0)
            {
                _tabBaseLocalPos = new Vector3[tab3DRenderers.Length];
                for (int i = 0; i < tab3DRenderers.Length; i++)
                {
                    if (tab3DRenderers[i] != null)
                        _tabBaseLocalPos[i] = tab3DRenderers[i].transform.localPosition;
                }
            }

            WireButtons();

            if (book3DRoot != null)
            {
                book3DRoot.localPosition = closedLocalPos;
                book3DRoot.localRotation = Quaternion.Euler(closedLocalEuler);
                book3DRoot.gameObject.SetActive(false);
            }
            if (panelRoot != null) panelRoot.SetActive(false);
        }

        private void WireButtons()
        {
            if (tabButtons != null)
            {
                for (int i = 0; i < tabButtons.Length; i++)
                {
                    if (tabButtons[i] == null) continue;
                    int idx = i;
                    tabButtons[i].onClick.RemoveAllListeners();
                    tabButtons[i].onClick.AddListener(() => SwitchTab(idx));
                }
            }
            if (prevPageBtn != null)
            {
                prevPageBtn.onClick.RemoveAllListeners();
                prevPageBtn.onClick.AddListener(() => TurnPage(-1));
            }
            if (nextPageBtn != null)
            {
                nextPageBtn.onClick.RemoveAllListeners();
                nextPageBtn.onClick.AddListener(() => TurnPage(1));
            }
            if (closeBtn != null)
            {
                closeBtn.onClick.RemoveAllListeners();
                closeBtn.onClick.AddListener(() => ToggleNotebook(false, _currentTab));
            }
        }

        // Kept compatible with older scene builders (VerticalSliceSceneBuilder / ForestLocationBuilder)
        public void BindUI(
            GameObject root,
            TextMeshProUGUI header,
            TextMeshProUGUI body,
            TextMeshProUGUI pageNum,
            RawImage photoImg,
            GameObject torn,
            GameObject mapObj,
            Button tabNotes,
            Button tabPhotos,
            Button tabMap,
            Button prevBtn,
            Button nextBtn)
        {
            panelRoot = root;
            leftHeaderText = header;
            leftBodyText = body;
            pageNumberText = pageNum;
            photoDisplay = photoImg;
            tornOverlay = torn;
            mapRoot = mapObj;
            prevPageBtn = prevBtn;
            nextPageBtn = nextBtn;

            if (tabNotes != null) tabNotes.onClick.AddListener(() => SwitchTab(1));
            if (tabPhotos != null) tabPhotos.onClick.AddListener(() => SwitchTab(2));
            if (tabMap != null) tabMap.onClick.AddListener(() => SwitchTab(3));
            if (prevPageBtn != null) prevPageBtn.onClick.AddListener(() => TurnPage(-1));
            if (nextPageBtn != null) nextPageBtn.onClick.AddListener(() => TurnPage(1));

            if (panelRoot != null) panelRoot.SetActive(false);
        }

        public void GiveMap() => _hasMap = true;

        public void AddNote(string title, string body)
        {
            _notes.Add(new NoteEntry { Title = title, Body = body });
            if (_isOpen && _currentTab == 1) RefreshView();
        }

        public void AddPhoto(string title, string comment, Texture2D tex, bool isTorn)
        {
            _photos.Add(new PhotoEntry { Title = title, Comment = comment, Texture = tex, IsTorn = isTorn });
            if (_isOpen && _currentTab == 2) RefreshView();
        }

        private void Update()
        {
            // Animate 3D book raising/lowering smoothly in front of Main Camera
            if (book3DRoot != null)
            {
                _openLerp = Mathf.MoveTowards(_openLerp, _isOpen ? 1f : 0f, Time.deltaTime * 6.5f);
                float s = _openLerp * _openLerp * (3f - 2f * _openLerp);
                book3DRoot.localPosition = Vector3.Lerp(closedLocalPos, openLocalPos, s);
                book3DRoot.localRotation = Quaternion.Slerp(Quaternion.Euler(closedLocalEuler), Quaternion.Euler(openLocalEuler), s);

                bool visible = _openLerp > 0.01f;
                if (book3DRoot.gameObject.activeSelf != visible)
                    book3DRoot.gameObject.SetActive(visible);
            }

            var kb = Keyboard.current;
            if (kb == null) return;

            if (DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueOpen)
                return;

            // Tab or J toggles Notebook, M opens directly on Map tab (index 3)
            if (kb.tabKey.wasPressedThisFrame || kb.jKey.wasPressedThisFrame)
            {
                ToggleNotebook(!_isOpen, _currentTab);
            }
            else if (kb.mKey.wasPressedThisFrame)
            {
                if (_isOpen && _currentTab == 3)
                    ToggleNotebook(false, 3);
                else
                    ToggleNotebook(true, 3);
            }
            else if (_isOpen && kb.escapeKey.wasPressedThisFrame)
            {
                ToggleNotebook(false, _currentTab);
            }
        }

        public void ToggleNotebook(bool open, int tab)
        {
            _isOpen = open;
            _currentTab = Mathf.Clamp(tab, 0, 4);
            _pageIndex = 0;

            if (panelRoot != null) panelRoot.SetActive(_isOpen);
            if (book3DRoot != null && _isOpen) book3DRoot.gameObject.SetActive(true);
            if (_player != null) _player.ControlsLocked = _isOpen;
            PlayerController.LockCursor(!_isOpen);

            if (_isOpen)
            {
                PhotoCameraController.Instance?.StowCamera();
                ProceduralAudioManager.Instance?.PlayNotebookOpen();
                RefreshView();
            }
        }

        public void SwitchTab(int tab)
        {
            _currentTab = Mathf.Clamp(tab, 0, 4);
            _pageIndex = 0;
            ProceduralAudioManager.Instance?.PlayPageFlip();
            RefreshView();
        }

        public void TurnPage(int delta)
        {
            int count = GetCurrentTabPageCount();
            if (count <= 1) return;
            _pageIndex = Mathf.Clamp(_pageIndex + delta, 0, count - 1);
            ProceduralAudioManager.Instance?.PlayPageFlip();
            RefreshView();
        }

        private int GetCurrentTabPageCount()
        {
            switch (_currentTab)
            {
                case 0: return 2; // Справочник (2 страницы)
                case 1: return Mathf.Max(1, _notes.Count);
                case 2: return Mathf.Max(1, _photos.Count);
                case 3: return 1; // Карта
                case 4: return 1; // Управление
                default: return 1;
            }
        }

        private void UpdateTabVisuals()
        {
            if (tab3DRenderers == null) return;
            for (int i = 0; i < tab3DRenderers.Length; i++)
            {
                var r = tab3DRenderers[i];
                if (r == null) continue;
                bool active = (i == _currentTab);
                if (tabActiveMat != null && tabIdleMat != null)
                    r.sharedMaterial = active ? tabActiveMat : tabIdleMat;

                if (_tabBaseLocalPos != null && i < _tabBaseLocalPos.Length)
                {
                    // Stick active tab slightly further out to the left
                    Vector3 basePos = _tabBaseLocalPos[i];
                    r.transform.localPosition = basePos + (active ? new Vector3(0.010f, 0f, 0f) : Vector3.zero);
                }
            }
        }

        private void RefreshView()
        {
            UpdateTabVisuals();
            if (photoDisplay != null) photoDisplay.gameObject.SetActive(false);
            if (tornOverlay != null) tornOverlay.SetActive(false);
            if (mapRoot != null) mapRoot.SetActive(false);

            string lHead = "", lBody = "", rHead = "", rBody = "";

            if (_currentTab == 0) // СПРАВОЧНИК (2 страницы, как на референсе!)
            {
                if (_pageIndex == 0)
                {
                    lHead = "Справочник";
                    lBody = "Здесь собраны основные сведения о расследовании в Чёрном Логу.\n\n" +
                            "<b>Основные механики:</b>\n" +
                            "- Исследование ночного леса\n" +
                            "- Поиск скрытых улик\n" +
                            "- Фотоаппарат (видит скрытое)\n" +
                            "- Ведение записей в дневнике";

                    rHead = "Советы:";
                    rBody = "- Следите за окружением\n" +
                            "- Используйте бумажную карту\n" +
                            "- Прислушивайтесь к странным звукам рядом с уликами\n" +
                            "- <mark=#4CAF5055>Важные цели выделены зелёным маркером</mark>";
                }
                else
                {
                    lHead = "Фотоаппарат";
                    lBody = "Старый плёночный фотоаппарат — главный инструмент расследования.\n\n" +
                            "Наведите мини-экранчик на подозрительные места: через объектив можно увидеть то, чего не видно глазами.";

                    rHead = "Осторожнее:";
                    rBody = "- Берегите плёнку: снимайте только важное\n" +
                            "- Все удачные снимки автоматически вклеиваются во вкладку «Фотоулики»\n" +
                            "- Не гасите фонарик в глухой чаще";
                }
            }
            else if (_currentTab == 1) // ЗАМЕТКИ
            {
                if (_notes.Count == 0)
                {
                    lHead = "Заметки";
                    lBody = "Пока новых записей нет.\n\n" +
                            "<mark=#4CAF5055>Пройдите вперёд по тропе и осмотрите окружение через фотоаппарат [ПКМ / Q].</mark>";
                    rHead = "Дэниел Холлис";
                    rBody = "Редакция дала мне последний шанс — нужен громкий материал о пропажах в Чёрном Логу.\n\n" +
                            "За спиной остался закрытый шлагбаум. Путь только вперёд.";
                }
                else
                {
                    _pageIndex = Mathf.Clamp(_pageIndex, 0, _notes.Count - 1);
                    var n = _notes[_pageIndex];
                    lHead = n.Title;
                    lBody = n.Body;
                    rHead = "Пометки на полях";
                    rBody = $"Всего записей: {_notes.Count}\n\n" +
                            "Листайте страницы стрелками внизу, чтобы перечитать прошлые зацепки.";
                }
            }
            else if (_currentTab == 2) // ФОТОУЛИКИ
            {
                if (_photos.Count == 0)
                {
                    lHead = "Фотоулики";
                    lBody = "Здесь будут вклеены сделанные вами фотографии.\n\n" +
                            "Поднимите камеру [ПКМ / Q] и нажмите [ЛКМ], когда увидите в экранчике нечто важное.";
                    rHead = "Плёнка";
                    rBody = "Снимков пока нет.\n\nИщите аномалии и следы вдоль лесной тропы.";
                }
                else
                {
                    _pageIndex = Mathf.Clamp(_pageIndex, 0, _photos.Count - 1);
                    var p = _photos[_pageIndex];
                    lHead = p.Title;
                    lBody = "";
                    rHead = "Заметка к фото:";
                    rBody = p.Comment;
                    if (photoDisplay != null)
                    {
                        photoDisplay.texture = p.Texture;
                        photoDisplay.gameObject.SetActive(true);
                    }
                    if (tornOverlay != null) tornOverlay.SetActive(p.IsTorn);
                }
            }
            else if (_currentTab == 3) // КАРТА (Kholat style)
            {
                lHead = "Карта местности";
                if (!_hasMap)
                {
                    lBody = "У вас пока нет карты местности.";
                    rHead = "";
                    rBody = "";
                }
                else
                {
                    lBody = "Урочище Чёрный Лог.\nОнлайн-метки игрока нет — ориентируйтесь по тропам и обведённым постройкам.";
                    rHead = "Обозначения:";
                    rBody = "[x] Шлагбаум / Опушка (Старт)\n" +
                            "(O) Сторожевая вышка\n" +
                            "(O) Дом лесничего (Восток)\n" +
                            "(O) Овраг (Север, конец тропы)";
                    if (mapRoot != null) mapRoot.SetActive(true);
                }
            }
            else // УПРАВЛЕНИЕ
            {
                lHead = "Управление";
                lBody = "<b>WASD</b> — Ходьба\n" +
                        "<b>Shift</b> — Спринт\n" +
                        "<b>Ctrl / C</b> — Присесть\n" +
                        "<b>F</b> — Вкл/Выкл фонарик\n" +
                        "<b>Q</b> — Достать / убрать фотоаппарат\n" +
                        "<b>ПКМ</b> — Смотреть в экранчик камеры\n" +
                        "<b>ЛКМ</b> — Сделать фото\n" +
                        "<b>TAB / J</b> — Дневник\n" +
                        "<b>M</b> — Открыть карту\n" +
                        "<b>E</b> — Взаимодействие";

                rHead = "О игре";
                rBody = "<b>NO WAY BACK</b>\n\n" +
                        "Психологический хоррор от первого лица о журналисте Дэниеле Холлисе, оказавшемся в ночной лесной глуши.\n\n" +
                        "Разработчики: Anomali & Scoticot.";
            }

            if (leftHeaderText != null) leftHeaderText.text = lHead;
            if (leftBodyText != null) leftBodyText.text = lBody;
            if (rightHeaderText != null) rightHeaderText.text = rHead;
            if (rightBodyText != null) rightBodyText.text = rBody;

            SetArrows(_pageIndex, GetCurrentTabPageCount());
        }

        private void SetArrows(int index, int total)
        {
            if (pageNumberText != null)
                pageNumberText.text = $"{index + 1} / {total}";
            if (prevPageBtn != null) prevPageBtn.interactable = (total > 1 && index > 0);
            if (nextPageBtn != null) nextPageBtn.interactable = (total > 1 && index < total - 1);
        }
    }
}

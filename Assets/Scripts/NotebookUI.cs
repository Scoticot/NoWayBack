using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;

namespace NoWayBack
{
    /// <summary>
    /// 3D Open Leather Notebook with 5 left bookmark tabs, curved double-page spread,
    /// bottom-right page arrows (◀ 1 / N ▶), green-highlighted story clues, photos & unlockable Forester Map.
    /// </summary>
    public class NotebookUI : MonoBehaviour
    {
        public static NotebookUI Instance { get; private set; }
        public const string HasMapPrefKey = "NWB_HasForesterMap";

        public struct NoteEntry
        {
            public string Title;
            public string Body;
            public string RightHeader;
            public string RightBody;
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
        [SerializeField] private GameObject panelRoot;
        [SerializeField] private GameObject worldCanvasRoot;
        [SerializeField] private TextMeshProUGUI leftHeaderText;
        [SerializeField] private TextMeshProUGUI leftBodyText;
        [SerializeField] private TextMeshProUGUI rightHeaderText;
        [SerializeField] private TextMeshProUGUI rightBodyText;
        [SerializeField] private TextMeshProUGUI pageNumberText;
        [SerializeField] private RawImage photoDisplay;
        [SerializeField] private GameObject tornOverlay;
        [SerializeField] private GameObject mapRoot;
        [SerializeField] private RawImage mapDisplay;
        [SerializeField] private Texture2D foresterMapTexture;
        [Header("Live Brass Compass (Map Tab)")]
        [SerializeField] private GameObject compassRoot;
        [SerializeField] private RectTransform compassNeedleRect;
        [SerializeField] private TextMeshProUGUI compassBearingText;
        [SerializeField] private Button prevPageBtn;
        [SerializeField] private Button nextPageBtn;
        [SerializeField] private Button closeBtn;
        [SerializeField] private Button[] tabButtons;

        private readonly List<NoteEntry> _notes = new List<NoteEntry>();
        private readonly List<PhotoEntry> _photos = new List<PhotoEntry>();
        private bool _hasMap;
        private bool _isOpen;
        // 0 = Справочник, 1 = Заметки, 2 = Фотоулики, 3 = Карта, 4 = Управление
        private int _currentTab;
        private int _pageIndex;
        private float _openLerp;

        private PlayerController _player;
        private Vector3[] _tabBaseLocalPos;

        public bool HasMap => _hasMap;
        public static bool HasForesterMapSaved() => PlayerPrefs.GetInt(HasMapPrefKey, 0) == 1;

        private void Awake()
        {
            Instance = this;
            _player = FindAnyObjectByType<PlayerController>();
            _hasMap = HasForesterMapSaved();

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

        public void GiveMap()
        {
            _hasMap = true;
            PlayerPrefs.SetInt(HasMapPrefKey, 1);
            PlayerPrefs.Save();
            if (_isOpen && _currentTab == 3) RefreshView();
        }

        public void AddNote(string title, string body)
        {
            AddNoteSpread(title, body, null, null, false);
        }

        public void AddNoteSpread(string title, string leftBody, string rightHeader, string rightBody, bool openImmediately)
        {
            _notes.Add(new NoteEntry
            {
                Title = title,
                Body = leftBody,
                RightHeader = rightHeader,
                RightBody = rightBody
            });

            if (openImmediately)
            {
                ToggleNotebook(true, 1);
                _pageIndex = _notes.Count - 1;
                RefreshView();
            }
            else if (_isOpen && _currentTab == 1)
            {
                RefreshView();
            }
        }

        public void OpenNoteByTitle(string title)
        {
            int idx = _notes.FindIndex(n => n.Title == title);
            ToggleNotebook(true, 1);
            if (idx >= 0)
            {
                _pageIndex = idx;
                RefreshView();
            }
        }

        public void AddPhoto(string title, string comment, Texture2D tex, bool isTorn)
        {
            _photos.Add(new PhotoEntry { Title = title, Comment = comment, Texture = tex, IsTorn = isTorn });
            if (_isOpen && _currentTab == 2) RefreshView();
        }

        private void Update()
        {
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

            if (_isOpen && _currentTab == 3 && _hasMap && _player != null)
                UpdateLiveCompass();

            var kb = Keyboard.current;
            if (kb == null) return;

            if (DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueOpen)
                return;

            if (kb.tabKey.wasPressedThisFrame || kb.jKey.wasPressedThisFrame)
            {
                ToggleNotebook(!_isOpen, _currentTab);
            }
            else if (kb.mKey.wasPressedThisFrame)
            {
                if (_isOpen && _currentTab == 3)
                    ToggleNotebook(false, 3);
                else
                {
                    if (!_hasMap)
                        SubtitleUI.Instance?.Show("У меня нет карты этих мест... Нужно найти ориентиры.", 3.0f);
                    ToggleNotebook(true, 3);
                }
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
                case 0: return 2;
                case 1: return Mathf.Max(1, _notes.Count);
                case 2: return Mathf.Max(1, _photos.Count);
                case 3: return 1;
                case 4: return 1;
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
            if (mapDisplay != null) mapDisplay.gameObject.SetActive(false);
            if (compassRoot != null) compassRoot.SetActive(false);

            string lHead = "", lBody = "", rHead = "", rBody = "";

            if (_currentTab == 0) // СПРАВОЧНИК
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
                    rBody = "- Держитесь лесной тропы\n" +
                            "- Если фонарик начинает мерцать — проверьте место через фотоаппарат\n" +
                            "- Ищите карту и записи местных\n" +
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
                            "<mark=#4CAF5055>Держитесь лесной тропы и осматривайте подозрительные места через фотоаппарат [Q / ПКМ].</mark>";
                    rHead = "Дэниел Холлис";
                    rBody = "Редакция дала мне последний шанс — нужен громкий материал о пропажах в Чёрном Логу.\n\n" +
                            "Карты этих мест у меня нет, но впереди должна быть хижина местного лесника.";
                }
                else
                {
                    _pageIndex = Mathf.Clamp(_pageIndex, 0, _notes.Count - 1);
                    var n = _notes[_pageIndex];
                    lHead = n.Title;
                    lBody = n.Body;
                    if (!string.IsNullOrEmpty(n.RightBody))
                    {
                        rHead = string.IsNullOrEmpty(n.RightHeader) ? "Продолжение" : n.RightHeader;
                        rBody = n.RightBody;
                    }
                    else
                    {
                        rHead = "Пометки на полях";
                        rBody = $"Всего записей: {_notes.Count}\n\n" +
                                "Листайте страницы стрелками внизу, чтобы перечитать прошлые зацепки.";
                    }
                }
            }
            else if (_currentTab == 2) // ФОТОУЛИКИ
            {
                if (_photos.Count == 0)
                {
                    lHead = "Фотоулики";
                    lBody = "Здесь будут вклеены сделанные вами фотографии.\n\n" +
                            "Поднимите камеру [Q / ПКМ] и нажмите [ЛКМ], когда увидите в экранчике нечто важное.";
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
            else if (_currentTab == 3) // КАРТА ЛЕСНИКА (Kholat style — locked until picked up in cabin!)
            {
                if (!_hasMap)
                {
                    lHead = "Карты нет";
                    lBody = "У меня нет карты этих мест.\n\n" +
                            "В ночном лесу легко заблудиться — нужно держаться тропы и найти кого-то из местных, кто знает дорогу.";
                    rHead = "Ориентиры";
                    rBody = "<mark=#4CAF5055>Идите вперёд по узкой лесной тропе. Если удастся найти хижину лесника, там наверняка есть карта участка.</mark>";
                }
                else
                {
                    lHead = "Карта лесника";
                    rHead = "Компас и путь";
                    rBody = "<size=88%>Онлайн-метки нет — сверяйтесь с компасом:\n" +
                            "<b>(1) Столб</b> — <mark=#4CAF5055>левее (СЗ)</mark>, справа капканы\n" +
                            "<b>(2) Камень с меткой</b> — <mark=#4CAF5055>правее (СВ) в гору</mark>\n" +
                            "<b>(O) Вышка</b> — красный маяк наверху</size>";

                    if (mapDisplay != null && foresterMapTexture != null)
                    {
                        lBody = "";
                        mapDisplay.texture = foresterMapTexture;
                        mapDisplay.gameObject.SetActive(true);
                    }
                    else if (mapRoot != null)
                    {
                        lBody = "Чёрный Лог. Маршрут от хижины лесника на север — к его знакомому на сторожевой вышке.";
                        mapRoot.SetActive(true);
                    }

                    if (compassRoot != null)
                    {
                        compassRoot.SetActive(true);
                        UpdateLiveCompass(true);
                    }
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

        private void UpdateLiveCompass(bool instant = false)
        {
            if (_player == null) return;
            float yaw = Mathf.Repeat(_player.transform.eulerAngles.y, 360f);

            if (compassNeedleRect != null)
            {
                // World +Z = North (0 deg). Turning right (+yaw) puts North to the player's left (+Z CCW in UI).
                float wobble = instant ? 0f : Mathf.Sin(Time.unscaledTime * 3.4f) * 1.4f;
                Quaternion target = Quaternion.Euler(0f, 0f, yaw + wobble);
                compassNeedleRect.localRotation = instant
                    ? target
                    : Quaternion.Slerp(compassNeedleRect.localRotation, target, Time.unscaledDeltaTime * 9f);
            }

            if (compassBearingText != null)
            {
                string dirLabel = YawToRussianCompass(yaw);
                compassBearingText.text = $"Вы смотрите: <b>{dirLabel}</b> ({Mathf.RoundToInt(yaw)}°)\n<size=80%>Красная стрелка — на Север (С)</size>";
            }
        }

        private static string YawToRussianCompass(float yaw)
        {
            int sector = Mathf.RoundToInt(yaw / 45f) % 8;
            switch (sector)
            {
                case 0: return "С (Север)";
                case 1: return "СВ (Северо-Восток)";
                case 2: return "В (Восток)";
                case 3: return "ЮВ (Юго-Восток)";
                case 4: return "Ю (Юг)";
                case 5: return "ЮЗ (Юго-Запад)";
                case 6: return "З (Запад)";
                case 7: return "СЗ (Северо-Запад)";
                default: return "С";
            }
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

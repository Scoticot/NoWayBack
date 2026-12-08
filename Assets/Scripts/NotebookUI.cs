using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;

namespace NoWayBack
{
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

        [SerializeField] private GameObject panelRoot;
        [SerializeField] private TextMeshProUGUI headerText;
        [SerializeField] private TextMeshProUGUI bodyText;
        [SerializeField] private TextMeshProUGUI pageNumberText;
        [SerializeField] private RawImage photoDisplay;
        [SerializeField] private GameObject tornOverlay;
        [SerializeField] private GameObject mapRoot;
        [SerializeField] private Button prevPageBtn;
        [SerializeField] private Button nextPageBtn;

        private readonly List<NoteEntry> _notes = new List<NoteEntry>();
        private readonly List<PhotoEntry> _photos = new List<PhotoEntry>();
        private bool _hasMap;
        private bool _isOpen;
        private int _currentTab; // 0 = Notes, 1 = Photos, 2 = Map
        private int _pageIndex;

        private PlayerController _player;

        private void Awake()
        {
            Instance = this;
            _player = FindFirstObjectByType<PlayerController>();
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
            headerText = header;
            bodyText = body;
            pageNumberText = pageNum;
            photoDisplay = photoImg;
            tornOverlay = torn;
            mapRoot = mapObj;
            prevPageBtn = prevBtn;
            nextPageBtn = nextBtn;

            tabNotes.onClick.AddListener(() => SwitchTab(0));
            tabPhotos.onClick.AddListener(() => SwitchTab(1));
            tabMap.onClick.AddListener(() => SwitchTab(2));
            prevPageBtn.onClick.AddListener(() => TurnPage(-1));
            nextPageBtn.onClick.AddListener(() => TurnPage(1));

            if (panelRoot != null) panelRoot.SetActive(false);
        }

        public void GiveMap()
        {
            _hasMap = true;
        }

        public void AddNote(string title, string body)
        {
            _notes.Add(new NoteEntry { Title = title, Body = body });
            if (_isOpen && _currentTab == 0) RefreshView();
        }

        public void AddPhoto(string title, string comment, Texture2D tex, bool isTorn)
        {
            _photos.Add(new PhotoEntry { Title = title, Comment = comment, Texture = tex, IsTorn = isTorn });
            if (_isOpen && _currentTab == 1) RefreshView();
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;

            if (DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueOpen)
                return;

            // Tab or J toggles Notebook, M opens directly on Map tab
            if (kb.tabKey.wasPressedThisFrame || kb.jKey.wasPressedThisFrame)
            {
                ToggleNotebook(!_isOpen, _currentTab);
            }
            else if (kb.mKey.wasPressedThisFrame)
            {
                if (_isOpen && _currentTab == 2)
                    ToggleNotebook(false, 2);
                else
                    ToggleNotebook(true, 2);
            }
            else if (_isOpen && kb.escapeKey.wasPressedThisFrame)
            {
                ToggleNotebook(false, _currentTab);
            }
        }

        public void ToggleNotebook(bool open, int tab)
        {
            _isOpen = open;
            _currentTab = tab;
            _pageIndex = 0;

            if (panelRoot != null) panelRoot.SetActive(_isOpen);
            if (_player != null) _player.ControlsLocked = _isOpen;
            PlayerController.LockCursor(!_isOpen);

            if (_isOpen)
            {
                ProceduralAudioManager.Instance?.PlayNotebookOpen();
                RefreshView();
            }
        }

        private void SwitchTab(int tab)
        {
            _currentTab = tab;
            _pageIndex = 0;
            ProceduralAudioManager.Instance?.PlayPageFlip();
            RefreshView();
        }

        private void TurnPage(int delta)
        {
            int count = _currentTab == 0 ? _notes.Count : _photos.Count;
            if (count <= 1) return;
            _pageIndex = Mathf.Clamp(_pageIndex + delta, 0, count - 1);
            ProceduralAudioManager.Instance?.PlayPageFlip();
            RefreshView();
        }

        private void RefreshView()
        {
            if (photoDisplay != null) photoDisplay.gameObject.SetActive(false);
            if (tornOverlay != null) tornOverlay.SetActive(false);
            if (mapRoot != null) mapRoot.SetActive(false);

            if (_currentTab == 0) // Notes
            {
                if (_notes.Count == 0)
                {
                    headerText.text = "БЛОКНОТ — ЗАПИСИ";
                    bodyText.text = "Пока записей нет. Поговори с лесником на опушке.";
                    SetArrows(0, 0);
                    return;
                }
                _pageIndex = Mathf.Clamp(_pageIndex, 0, _notes.Count - 1);
                var note = _notes[_pageIndex];
                headerText.text = note.Title;
                bodyText.text = note.Body;
                SetArrows(_pageIndex, _notes.Count);
            }
            else if (_currentTab == 1) // Photos
            {
                if (_photos.Count == 0)
                {
                    headerText.text = "БЛОКНОТ — ФОТОУЛИКИ";
                    bodyText.text = "Сделанные важные снимки появятся здесь.\nПодними камеру [ПКМ / Q], сфотографируй улику [ЛКМ].";
                    SetArrows(0, 0);
                    return;
                }
                _pageIndex = Mathf.Clamp(_pageIndex, 0, _photos.Count - 1);
                var p = _photos[_pageIndex];
                headerText.text = p.Title;
                bodyText.text = p.Comment;
                if (photoDisplay != null)
                {
                    photoDisplay.texture = p.Texture;
                    photoDisplay.gameObject.SetActive(true);
                }
                if (tornOverlay != null) tornOverlay.SetActive(p.IsTorn);
                SetArrows(_pageIndex, _photos.Count);
            }
            else // Map (Kholat style - no player marker)
            {
                headerText.text = "БУМАЖНАЯ КАРТА (ЧЁРНЫЙ ЛОГ)";
                if (!_hasMap)
                {
                    bodyText.text = "У тебя пока нет карты местности. Поговори с Лесником на опушке.";
                }
                else
                {
                    bodyText.text = "Местный обвёл кружками ключевые места. Онлайн-метки нет — ориентируйся по тропам и ориентирам.";
                    if (mapRoot != null) mapRoot.SetActive(true);
                }
                SetArrows(0, 0);
            }
        }

        private void SetArrows(int index, int total)
        {
            if (pageNumberText != null)
                pageNumberText.text = total > 0 ? $"Стр. {index + 1} / {total}" : "";
            if (prevPageBtn != null) prevPageBtn.gameObject.SetActive(total > 1 && index > 0);
            if (nextPageBtn != null) nextPageBtn.gameObject.SetActive(total > 1 && index < total - 1);
        }
    }
}

using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace NoWayBack
{
    /// <summary>
    /// Controls the atmospheric Main Menu for NO WAY BACK:
    /// Continue, New Game, Settings, Extras, Exit — supporting mouse hover/click and W/S/Arrow/Enter keys.
    /// </summary>
    public class MainMenuController : MonoBehaviour
    {
        public const string SavedScenePrefKey = "NWB_SavedScene";
        public const string MasterVolumePrefKey = "NWB_MasterVolume";
        public const string MouseSensPrefKey = "NWB_MouseSens";

        [Header("Scene Flow")]
        [SerializeField] private string firstGameScene = "ForestLocation";
        [SerializeField] private float fadeDuration = 1.0f;
        [SerializeField] private MenuDrivingBackdrop backdrop;

        [Header("Menu Music (OST)")]
        [SerializeField] private AudioClip menuOstClip;
        [SerializeField] private float menuOstVolume = 0.72f;
        [SerializeField] private float ostFadeInDuration = 1.0f;

        [Header("Menu Items (Order: Continue, NewGame, Settings, Extras, Exit)")]
        [SerializeField] private Button[] menuButtons;
        [SerializeField] private TMP_Text[] menuLabels;
        [SerializeField] private TMP_Text[] menuArrows;
        [SerializeField] private Image[] menuHighlights;

        [Header("Sub-Panels")]
        [SerializeField] private GameObject settingsPanel;
        [SerializeField] private GameObject extrasPanel;
        [SerializeField] private Slider volumeSlider;
        [SerializeField] private TMP_Text volumeValueLabel;
        [SerializeField] private Slider sensSlider;
        [SerializeField] private TMP_Text sensValueLabel;
        [SerializeField] private Toggle fullscreenToggle;
        [SerializeField] private Image fadeOverlay;

        [Header("Colors")]
        [SerializeField] private Color activeTextColor = new Color(0.93f, 0.68f, 0.38f, 1f);
        [SerializeField] private Color normalTextColor = new Color(0.84f, 0.81f, 0.77f, 1f);
        [SerializeField] private Color exitIdleTextColor = new Color(0.52f, 0.50f, 0.48f, 1f);

        private int _selectedIndex;
        private bool _isTransitioning;
        private AudioSource _uiAudio;
        private AudioSource _ostSource;
        private AudioClip _hoverClip;
        private AudioClip _clickClip;
        private float _ostFadeMultiplier = 1f;

        public bool IsOstPlaying => _ostSource != null && _ostSource.isPlaying && _ostSource.clip != null;
        public AudioClip MenuOstClip => menuOstClip;

        private void Awake()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Time.timeScale = 1f;

            // Load saved audio & sensitivity settings
            float vol = PlayerPrefs.GetFloat(MasterVolumePrefKey, 0.85f);
            AudioListener.volume = vol;

            BuildUiAudio();
            SetupMenuOst();
        }

        private void Start()
        {
            if (settingsPanel != null) settingsPanel.SetActive(false);
            if (extrasPanel != null) extrasPanel.SetActive(false);

            // Wire menu buttons & hover triggers
            if (menuButtons != null)
            {
                for (int i = 0; i < menuButtons.Length; i++)
                {
                    int idx = i;
                    var btn = menuButtons[i];
                    if (btn == null) continue;

                    btn.onClick.RemoveAllListeners();
                    btn.onClick.AddListener(() => ActivateItem(idx));

                    var trigger = btn.GetComponent<EventTrigger>();
                    if (trigger == null) trigger = btn.gameObject.AddComponent<EventTrigger>();
                    var entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
                    entry.callback.AddListener(_ => SelectIndex(idx, true));
                    trigger.triggers.Add(entry);
                }
            }

            // Wire Settings controls
            if (volumeSlider != null)
            {
                float vol = PlayerPrefs.GetFloat(MasterVolumePrefKey, 0.85f);
                volumeSlider.SetValueWithoutNotify(vol);
                UpdateVolumeLabel(vol);
                volumeSlider.onValueChanged.AddListener(OnVolumeChanged);
            }
            if (sensSlider != null)
            {
                float sens = PlayerPrefs.GetFloat(MouseSensPrefKey, 0.16f);
                sensSlider.SetValueWithoutNotify(sens);
                UpdateSensLabel(sens);
                sensSlider.onValueChanged.AddListener(OnSensChanged);
            }
            if (fullscreenToggle != null)
            {
                fullscreenToggle.SetIsOnWithoutNotify(Screen.fullScreen);
                fullscreenToggle.onValueChanged.AddListener(OnFullscreenChanged);
            }

            // Start with item 0 ("ПРОДОЛЖИТЬ") highlighted, matching the reference
            SelectIndex(0, false);

            // Fade in cleanly from black on menu launch
            if (fadeOverlay != null)
                StartCoroutine(FadeInRoutine());

            if (_ostSource != null && menuOstClip != null)
                StartCoroutine(FadeInOstRoutine());
        }

        private void Update()
        {
            if (_isTransitioning) return;

            var kb = Keyboard.current;
            if (kb == null) return;

            bool subOpen = (settingsPanel != null && settingsPanel.activeSelf) ||
                           (extrasPanel != null && extrasPanel.activeSelf);

            if (kb.escapeKey.wasPressedThisFrame && subOpen)
            {
                CloseSubPanels();
                return;
            }

            if (subOpen || menuButtons == null || menuButtons.Length == 0) return;

            if (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame)
                SelectIndex((_selectedIndex + 1) % menuButtons.Length, true);
            else if (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame)
                SelectIndex((_selectedIndex - 1 + menuButtons.Length) % menuButtons.Length, true);
            else if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)
                ActivateItem(_selectedIndex);
        }

        public void SelectIndex(int idx, bool playSound)
        {
            if (menuButtons == null || menuButtons.Length == 0) return;
            idx = Mathf.Clamp(idx, 0, menuButtons.Length - 1);
            bool changed = idx != _selectedIndex;
            _selectedIndex = idx;

            for (int i = 0; i < menuButtons.Length; i++)
            {
                bool active = (i == _selectedIndex);
                if (menuHighlights != null && i < menuHighlights.Length && menuHighlights[i] != null)
                    menuHighlights[i].enabled = active;
                if (menuArrows != null && i < menuArrows.Length && menuArrows[i] != null)
                    menuArrows[i].enabled = active;
                if (menuLabels != null && i < menuLabels.Length && menuLabels[i] != null)
                {
                    bool isExit = (i == menuButtons.Length - 1);
                    menuLabels[i].color = active ? activeTextColor : (isExit ? exitIdleTextColor : normalTextColor);
                }
            }

            if (playSound && changed && _uiAudio != null && _hoverClip != null)
                _uiAudio.PlayOneShot(_hoverClip, 0.35f);
        }

        public void ActivateItem(int idx)
        {
            if (_isTransitioning) return;
            SelectIndex(idx, false);
            if (_uiAudio != null && _clickClip != null)
                _uiAudio.PlayOneShot(_clickClip, 0.55f);

            switch (idx)
            {
                case 0: // ПРОДОЛЖИТЬ
                {
                    string target = PlayerPrefs.GetString(SavedScenePrefKey, firstGameScene);
                    if (string.IsNullOrEmpty(target) || !Application.CanStreamedLevelBeLoaded(target))
                        target = firstGameScene;
                    StartCoroutine(LoadSceneRoutine(target));
                    break;
                }
                case 1: // НОВАЯ ИГРА
                {
                    PlayerPrefs.SetString(SavedScenePrefKey, firstGameScene);
                    PlayerPrefs.DeleteKey(NotebookUI.HasMapPrefKey);
                    PlayerPrefs.DeleteKey(NotebookUI.HasCompassPrefKey);
                    PlayerPrefs.Save();
                    StartCoroutine(LoadSceneRoutine(firstGameScene));
                    break;
                }
                case 2: // НАСТРОЙКИ
                {
                    if (extrasPanel != null) extrasPanel.SetActive(false);
                    if (settingsPanel != null) settingsPanel.SetActive(!settingsPanel.activeSelf);
                    break;
                }
                case 3: // ЭКСТРА
                {
                    if (settingsPanel != null) settingsPanel.SetActive(false);
                    if (extrasPanel != null) extrasPanel.SetActive(!extrasPanel.activeSelf);
                    break;
                }
                case 4: // ВЫХОД
                {
                    QuitGame();
                    break;
                }
            }
        }

        public void CloseSubPanels()
        {
            if (_uiAudio != null && _clickClip != null)
                _uiAudio.PlayOneShot(_clickClip, 0.4f);
            if (settingsPanel != null) settingsPanel.SetActive(false);
            if (extrasPanel != null) extrasPanel.SetActive(false);
        }

        private void OnVolumeChanged(float v)
        {
            AudioListener.volume = v;
            PlayerPrefs.SetFloat(MasterVolumePrefKey, v);
            PlayerPrefs.Save();
            UpdateVolumeLabel(v);
        }

        private void UpdateVolumeLabel(float v)
        {
            if (volumeValueLabel != null)
                volumeValueLabel.text = $"{Mathf.RoundToInt(v * 100f)}%";
        }

        private void OnSensChanged(float s)
        {
            PlayerPrefs.SetFloat(MouseSensPrefKey, s);
            PlayerPrefs.Save();
            UpdateSensLabel(s);
        }

        private void UpdateSensLabel(float s)
        {
            if (sensValueLabel != null)
                sensValueLabel.text = $"{s:F2}";
        }

        private void OnFullscreenChanged(bool isFull)
        {
            Screen.fullScreen = isFull;
        }

        private void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private IEnumerator FadeInRoutine()
        {
            fadeOverlay.gameObject.SetActive(true);
            fadeOverlay.color = Color.black;
            float t = 0f;
            while (t < 0.75f)
            {
                t += Time.unscaledDeltaTime;
                float a = 1f - Mathf.Clamp01(t / 0.75f);
                fadeOverlay.color = new Color(0f, 0f, 0f, a * a);
                yield return null;
            }
            fadeOverlay.color = new Color(0f, 0f, 0f, 0f);
            fadeOverlay.gameObject.SetActive(false);
        }

        private IEnumerator LoadSceneRoutine(string sceneName)
        {
            _isTransitioning = true;
            if (settingsPanel != null) settingsPanel.SetActive(false);
            if (extrasPanel != null) extrasPanel.SetActive(false);
            if (backdrop != null) backdrop.FadeOutAudio(fadeDuration);

            if (fadeOverlay != null)
            {
                fadeOverlay.gameObject.SetActive(true);
                float t = 0f;
                float dur = Mathf.Max(0.2f, fadeDuration);
                float startOstVol = _ostSource != null ? _ostSource.volume : 0f;
                while (t < dur)
                {
                    t += Time.unscaledDeltaTime;
                    float a = Mathf.Clamp01(t / dur);
                    fadeOverlay.color = new Color(0f, 0f, 0f, a * a * (3f - 2f * a));
                    if (_ostSource != null)
                        _ostSource.volume = Mathf.Lerp(startOstVol, 0f, a);
                    yield return null;
                }
                fadeOverlay.color = Color.black;
                if (_ostSource != null)
                {
                    _ostSource.volume = 0f;
                    _ostSource.Stop();
                }
            }
            else if (_ostSource != null)
            {
                _ostSource.Stop();
            }

            if (Application.CanStreamedLevelBeLoaded(sceneName))
                SceneManager.LoadScene(sceneName);
            else
            {
                Debug.LogError($"[MainMenuController] Scene '{sceneName}' is not in Build Settings!");
                _isTransitioning = false;
            }
        }

        private void SetupMenuOst()
        {
            if (menuOstClip == null) return;

            _ostSource = gameObject.AddComponent<AudioSource>();
            _ostSource.clip = menuOstClip;
            _ostSource.loop = true;
            _ostSource.spatialBlend = 0f;
            _ostSource.playOnAwake = false;
            _ostSource.volume = 0f;
            _ostSource.Play();
        }

        private IEnumerator FadeInOstRoutine()
        {
            if (_ostSource == null) yield break;
            float dur = Mathf.Max(0.05f, ostFadeInDuration);
            float t = 0f;
            while (t < dur && !_isTransitioning)
            {
                t += Time.unscaledDeltaTime;
                _ostFadeMultiplier = Mathf.Clamp01(t / dur);
                _ostSource.volume = menuOstVolume * _ostFadeMultiplier;
                yield return null;
            }
            if (!_isTransitioning && _ostSource != null)
            {
                _ostFadeMultiplier = 1f;
                _ostSource.volume = menuOstVolume;
            }
        }

        private void BuildUiAudio()
        {
            _uiAudio = gameObject.AddComponent<AudioSource>();
            _uiAudio.spatialBlend = 0f;

            // Crisp retro muted tick for hover & deep click for confirm
            _hoverClip = MakeTick(0.028f, 680f, 0.35f);
            _clickClip = MakeTick(0.055f, 420f, 0.55f);
        }

        private static AudioClip MakeTick(float sec, float freq, float amp)
        {
            const int sr = 22050;
            int n = Mathf.Max(16, (int)(sr * sec));
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float env = Mathf.Exp(-t * 55f);
                d[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * env * amp;
            }
            var c = AudioClip.Create("MenuTick", n, 1, sr, false);
            c.SetData(d, 0);
            return c;
        }
    }
}

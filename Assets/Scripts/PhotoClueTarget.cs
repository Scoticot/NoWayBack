using UnityEngine;

namespace NoWayBack
{
    /// <summary>
    /// Marks an important story object that Daniel can photograph.
    /// Emits a subtle periodic audio marker when player is nearby, can reveal a hidden spirit ONLY while aiming camera,
    /// and logs the photo + green-highlighted guidance into the Notebook.
    /// </summary>
    public class PhotoClueTarget : MonoBehaviour
    {
        [Header("Clue Info")]
        [SerializeField] private string photoTitle = "Улика";
        [TextArea] [SerializeField] private string photoComment = "";
        [SerializeField] private string unlockNoteTitle = "";
        [TextArea] [SerializeField] private string unlockNoteBody = "";
        [SerializeField] private string subtitleAfterPhoto = "";

        [Header("Special Horror Hooks")]
        [SerializeField] private bool showAccidentGlitch;
        [SerializeField] private bool tearsPhotoAndTriggersMadness;
        [SerializeField] private float madnessReward = 0.25f;
        [SerializeField] private GameObject hiddenSpiritObject;
        [SerializeField] private GameObject cameraOnlySpiritToVanish;
        [SerializeField] private bool requireExternalActivation;
        [SerializeField] private bool triggersCustomScreamer;
        [SerializeField] private bool suppressProximityHint;

        [Header("Special Photo Effects")]
        [SerializeField] private bool blurCapturedPhoto;
        [SerializeField] private float blurStrength = 1.0f;
        [SerializeField] private Texture2D anomalyRevealPhoto;
        [SerializeField] private bool playHeartMonitorOnReveal;
        [SerializeField] private bool revertAnomalyToRealPhoto;
        [SerializeField] private float anomalyHoldSeconds = 2.15f;
        [TextArea] [SerializeField] private string subtitleOnAnomalyRevert = "";

        [Header("Proximity Interference (Flashlight Flicker)")]
        [SerializeField] private float markerRadius = 12f;
        [SerializeField] private string customProximityHint = "";
        [SerializeField] private float photoStingerVolume = 0f;

        public bool AlreadyPhotographed { get; private set; }
        public bool IsClueActive => !requireExternalActivation || _externallyActivated;
        public bool ShowAccidentGlitch => showAccidentGlitch;
        public bool TearsPhotoAndTriggersMadness => tearsPhotoAndTriggersMadness;
        public bool TriggersCustomScreamer => triggersCustomScreamer;
        public bool BlurCapturedPhoto => blurCapturedPhoto;
        public float BlurStrength => blurStrength;
        public Texture2D AnomalyRevealPhoto => anomalyRevealPhoto;
        public bool PlayHeartMonitorOnReveal => playHeartMonitorOnReveal;
        public bool RevertAnomalyToRealPhoto => revertAnomalyToRealPhoto;
        public float AnomalyHoldSeconds => anomalyHoldSeconds;
        public string SubtitleOnAnomalyRevert => subtitleOnAnomalyRevert;

        public event System.Action<Texture2D> OnPhotographedEvent;

        private Transform _player;
        private bool _markerHintShown;
        private bool _externallyActivated;

        public void ActivateClue()
        {
            _externallyActivated = true;
        }

        public void Configure(
            string title, string comment,
            string noteTitle, string noteBody,
            string subtitle,
            bool glitch, bool triggersMadness, float madness,
            GameObject spirit = null,
            bool externalActivation = false,
            bool customScreamer = false,
            bool hideProximityHint = false)
        {
            photoTitle = title;
            photoComment = comment;
            unlockNoteTitle = noteTitle;
            unlockNoteBody = noteBody;
            subtitleAfterPhoto = subtitle;
            showAccidentGlitch = glitch;
            tearsPhotoAndTriggersMadness = triggersMadness;
            madnessReward = madness;
            hiddenSpiritObject = spirit;
            requireExternalActivation = externalActivation;
            triggersCustomScreamer = customScreamer;
            suppressProximityHint = hideProximityHint;
            if (hiddenSpiritObject != null) hiddenSpiritObject.SetActive(false);
        }

        private void Start()
        {
            var pc = FindFirstObjectByType<PlayerController>();
            if (pc != null) _player = pc.transform;
            if (hiddenSpiritObject != null) hiddenSpiritObject.SetActive(false);
            PhotoCameraController.Instance?.RegisterClue(this);
        }

        private void Update()
        {
            if (!IsClueActive || AlreadyPhotographed || _player == null) return;

            float dist = Vector3.Distance(_player.position, transform.position);
            if (dist <= markerRadius)
            {
                bool hasSpirit = cameraOnlySpiritToVanish != null || hiddenSpiritObject != null || gameObject.layer == 31;
                if (hasSpirit)
                {
                    // Smoothly ramp slow flashlight flicker as Daniel approaches the spirit
                    float proximity01 = Mathf.Clamp01(1f - Mathf.InverseLerp(2.5f, markerRadius, dist));
                    FlashlightController.Instance?.ReportSpiritProximity(proximity01);
                }

                if (!suppressProximityHint && !_markerHintShown && dist <= markerRadius * 0.65f)
                {
                    _markerHintShown = true;
                    string hint = !string.IsNullOrEmpty(customProximityHint)
                        ? customProximityHint
                        : (hasSpirit
                            ? "Фонарик барахлит... Здесь что-то есть. Надо проверить через фотоаппарат [Q / ПКМ]."
                            : "Здесь что-то важное. Надо достать фотоаппарат [Q / ПКМ].");
                    SubtitleUI.Instance?.Show(hint, 4.2f);
                }
            }
        }

        public void OnCameraAimChanged(bool raised)
        {
            if (!IsClueActive || hiddenSpiritObject == null) return;
            hiddenSpiritObject.SetActive(raised && !AlreadyPhotographed);
        }

        public void OnPhotographed(Texture2D capturedPhoto)
        {
            if (AlreadyPhotographed) return;
            AlreadyPhotographed = true;

            if (hiddenSpiritObject != null)
                hiddenSpiritObject.SetActive(false);

            if (cameraOnlySpiritToVanish != null)
                cameraOnlySpiritToVanish.SetActive(false);

            // If this clue itself is a camera-only ghost (Layer 31), vanish after being photographed!
            if (gameObject.layer == 31)
            {
                foreach (var r in GetComponentsInChildren<Renderer>()) r.enabled = false;
            }

            NotebookUI.Instance?.AddPhoto(photoTitle, photoComment, capturedPhoto, tearsPhotoAndTriggersMadness);

            if (!string.IsNullOrEmpty(unlockNoteTitle))
                NotebookUI.Instance?.AddNote(unlockNoteTitle, unlockNoteBody);

            if (!triggersCustomScreamer)
            {
                if (photoStingerVolume > 0.01f)
                    ProceduralAudioManager.Instance?.PlayHorrorStinger(photoStingerVolume);

                if (tearsPhotoAndTriggersMadness)
                {
                    SanityDirector.Instance?.TriggerMadnessEvent();
                }
                else
                {
                    SanityDirector.Instance?.SetTargetMadness(madnessReward);
                    if (!string.IsNullOrEmpty(subtitleAfterPhoto))
                        SubtitleUI.Instance?.Show(subtitleAfterPhoto, 4.5f);
                }
            }

            OnPhotographedEvent?.Invoke(capturedPhoto);
        }
    }
}

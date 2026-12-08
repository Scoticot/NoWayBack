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
        [SerializeField] private AudioClip voiceLineAfterPhoto;

        [Header("Special Horror Hooks")]
        [SerializeField] private bool showAccidentGlitch;
        [SerializeField] private bool tearsPhotoAndTriggersMadness;
        [SerializeField] private float madnessReward = 0.25f;
        [SerializeField] private GameObject hiddenSpiritObject;

        [Header("Audio Marker")]
        [SerializeField] private float markerRadius = 11f;
        [SerializeField] private float markerInterval = 4.5f;

        public bool AlreadyPhotographed { get; private set; }
        public bool ShowAccidentGlitch => showAccidentGlitch;
        public bool TearsPhotoAndTriggersMadness => tearsPhotoAndTriggersMadness;

        private Transform _player;
        private float _markerTimer;
        private bool _markerHintShown;

        public void Configure(
            string title, string comment,
            string noteTitle, string noteBody,
            string subtitle,
            bool glitch, bool triggersMadness, float madness,
            GameObject spirit = null)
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
            if (AlreadyPhotographed || _player == null) return;

            float dist = Vector3.Distance(_player.position, transform.position);
            if (dist <= markerRadius)
            {
                _markerTimer -= Time.deltaTime;
                if (_markerTimer <= 0f)
                {
                    _markerTimer = markerInterval;
                    float vol = Mathf.Lerp(0.45f, 0.12f, dist / markerRadius);
                    ProceduralAudioManager.Instance?.PlayClueMarkerPing(vol);

                    if (!_markerHintShown && dist <= markerRadius * 0.7f)
                    {
                        _markerHintShown = true;
                        SubtitleUI.Instance?.Show("Здесь что-то есть. Надо достать фотоаппарат [ПКМ / Q].", 3.5f);
                    }
                }
            }
        }

        public void OnCameraAimChanged(bool raised)
        {
            if (hiddenSpiritObject == null) return;
            hiddenSpiritObject.SetActive(raised && !AlreadyPhotographed);
        }

        public void OnPhotographed(Texture2D capturedPhoto)
        {
            if (AlreadyPhotographed) return;
            AlreadyPhotographed = true;

            if (hiddenSpiritObject != null)
                hiddenSpiritObject.SetActive(false);

            // If this clue itself is a camera-only ghost (Layer 31), vanish after being photographed!
            if (gameObject.layer == 31)
            {
                foreach (var r in GetComponentsInChildren<Renderer>()) r.enabled = false;
            }

            NotebookUI.Instance?.AddPhoto(photoTitle, photoComment, capturedPhoto, tearsPhotoAndTriggersMadness);

            if (!string.IsNullOrEmpty(unlockNoteTitle))
                NotebookUI.Instance?.AddNote(unlockNoteTitle, unlockNoteBody);

            if (tearsPhotoAndTriggersMadness)
            {
                SanityDirector.Instance?.TriggerMadnessEvent();
            }
            else
            {
                SanityDirector.Instance?.SetTargetMadness(madnessReward);
                bool hasVoice = voiceLineAfterPhoto != null;
                if (hasVoice)
                    ProceduralAudioManager.Instance?.PlayVoiceLine(voiceLineAfterPhoto, 1.0f);
                if (!string.IsNullOrEmpty(subtitleAfterPhoto))
                {
                    float dur = hasVoice ? Mathf.Max(3.5f, voiceLineAfterPhoto.length + 0.6f) : 4.5f;
                    SubtitleUI.Instance?.Show(subtitleAfterPhoto, dur, !hasVoice);
                }
            }
        }
    }
}

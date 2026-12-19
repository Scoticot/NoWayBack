using UnityEngine;

namespace NoWayBack
{
    /// <summary>
    /// Plays custom AudioClips if assigned in Inspector, otherwise falls back to lightweight procedural PS1-style SFX
    /// so the vertical slice is playable and atmospheric immediately in Greybox.
    /// </summary>
    public class ProceduralAudioManager : MonoBehaviour
    {
        public static ProceduralAudioManager Instance { get; private set; }

        [Header("Optional Custom Clips (Drop your .wav/.ogg here later)")]
        [SerializeField] private AudioClip ambientForestClip;
        [SerializeField] private AudioClip footstepClip;
        [SerializeField] private AudioClip flashlightClickClip;
        [SerializeField] private AudioClip flashlightOnClip;
        [SerializeField] private AudioClip flashlightOffClip;
        [SerializeField] private AudioClip cameraShutterClip;
        [SerializeField] private AudioClip notebookWriteClip;
        [SerializeField] private AudioClip notebookOpenClip;
        [SerializeField] private AudioClip pageFlipClip;
        [SerializeField] private AudioClip doorCreakClip;
        [SerializeField] private AudioClip doorSlamClip;
        [SerializeField] private AudioClip ambulanceSirenClip;
        [SerializeField] private AudioClip cluePingClip;
        [SerializeField] private AudioClip heartMonitorClip;
        [SerializeField] private AudioClip horrorStingerClip;
        [SerializeField] private AudioClip jumpscareScreamClip;
        [SerializeField] private AudioClip ghostSightingClip;

        private AudioSource _sfxSource;
        private AudioSource _ambientSource;
        private AudioSource _footstepLoopSource;
        private AudioLowPassFilter _ambientLowPass;

        private AudioClip _procFootstep;
        private AudioClip _procClick;
        private AudioClip _procShutter;
        private AudioClip _procWrite;
        private AudioClip _procPage;
        private AudioClip _procDoor;
        private AudioClip _procSlam;
        private AudioClip _procSiren;
        private AudioClip _procCluePing;
        private AudioClip _procTypeDaniel;
        private AudioClip _procTypeForester;
        private AudioClip _procAmbient;
        private AudioClip _procHeartBeep;
        private AudioClip _procHorrorStinger;
        private AudioClip _procPaperRustle;
        private AudioClip _procPaperCrumple;
        private AudioClip _procPaperToss;
        private AudioClip _procJumpscareScream;
        private AudioClip _procGhostSighting;
        private AudioClip _procCarDoorOpen;
        private AudioClip _procCarDoorSlam;
        private AudioClip _procPadlockRattle;
        private AudioClip _procPhotoEject;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.spatialBlend = 0f;

            _ambientSource = gameObject.AddComponent<AudioSource>();
            _ambientSource.loop = true;
            _ambientSource.spatialBlend = 0f;
            _ambientSource.volume = 0.28f;

            _footstepLoopSource = gameObject.AddComponent<AudioSource>();
            _footstepLoopSource.loop = true;
            _footstepLoopSource.spatialBlend = 0f;
            _footstepLoopSource.volume = 0.65f;
            _footstepLoopSource.playOnAwake = false;

            _ambientLowPass = gameObject.AddComponent<AudioLowPassFilter>();
            _ambientLowPass.cutoffFrequency = 4500f;

            GenerateFallbacks();

            // Play ambient only when a real audio clip is assigned (avoid synthetic wind creaking)
            if (ambientForestClip != null)
            {
                _ambientSource.clip = ambientForestClip;
                _ambientSource.Play();
            }
        }

        private void Update()
        {
            float madness = SanityDirector.Instance != null ? SanityDirector.Instance.Madness01 : 0f;
            // Distort forest ambient as Daniel's madness increases
            _ambientSource.pitch = Mathf.Lerp(1f, 0.58f, madness);
            _ambientLowPass.cutoffFrequency = Mathf.Lerp(4500f, 750f, madness);
            _ambientSource.volume = Mathf.Lerp(0.25f, 0.48f, madness);
        }

        public void SetFootstepClip(AudioClip clip) => footstepClip = clip;

        /// <summary>
        /// Drives continuous walking loop seamlessly when moving on the trail (scales pitch for crouch/walk/sprint).
        /// </summary>
        public void SetFootstepMoving(bool isMoving, bool isSprinting, bool isCrouching)
        {
            if (_footstepLoopSource == null) return;

            if (footstepClip == null)
            {
                if (_footstepLoopSource.isPlaying) _footstepLoopSource.Stop();
                return;
            }

            if (_footstepLoopSource.clip != footstepClip)
                _footstepLoopSource.clip = footstepClip;

            if (isMoving)
            {
                _footstepLoopSource.pitch = isSprinting ? 1.32f : (isCrouching ? 0.78f : 1.0f);
                _footstepLoopSource.volume = isCrouching ? 0.35f : (isSprinting ? 0.8f : 0.62f);
                if (!_footstepLoopSource.isPlaying)
                    _footstepLoopSource.Play();
            }
            else if (_footstepLoopSource.isPlaying)
            {
                _footstepLoopSource.Pause();
            }
        }

        public void PlayFootstep()
        {
            if (footstepClip != null) return; // Handled smoothly by SetFootstepMoving loop
            _sfxSource.pitch = Random.Range(0.85f, 1.15f);
            _sfxSource.PlayOneShot(_procFootstep, 0.35f);
        }

        public void PlayFlashlightClick(bool turnedOn = true)
        {
            _sfxSource.pitch = 1f;
            AudioClip clip = turnedOn ? flashlightOnClip : flashlightOffClip;
            if (clip == null) clip = flashlightClickClip != null ? flashlightClickClip : _procClick;
            _sfxSource.PlayOneShot(clip, 0.85f);
        }

        public void SetCameraShutterClip(AudioClip clip) => cameraShutterClip = clip;

        public void PlayCameraShutter()
        {
            _sfxSource.pitch = 1f;
            _sfxSource.PlayOneShot(cameraShutterClip != null ? cameraShutterClip : _procShutter, 0.85f);
        }

        public void PlayNotebookWrite()
        {
            _sfxSource.pitch = 1f;
            _sfxSource.PlayOneShot(notebookWriteClip != null ? notebookWriteClip : _procWrite, 0.7f);
        }

        public void SetNotebookOpenClip(AudioClip clip) => notebookOpenClip = clip;

        public void PlayNotebookOpen()
        {
            _sfxSource.pitch = Random.Range(0.96f, 1.04f);
            _sfxSource.PlayOneShot(notebookOpenClip != null ? notebookOpenClip : (pageFlipClip != null ? pageFlipClip : _procPage), 0.85f);
        }

        public void PlayPageFlip()
        {
            _sfxSource.pitch = Random.Range(0.92f, 1.08f);
            _sfxSource.PlayOneShot(pageFlipClip != null ? pageFlipClip : _procPage, 0.55f);
        }

        public void PlayDoorCreak()
        {
            _sfxSource.pitch = Random.Range(0.9f, 1.05f);
            _sfxSource.PlayOneShot(doorCreakClip != null ? doorCreakClip : _procDoor, 0.75f);
        }

        public void PlayDoorSlam()
        {
            _sfxSource.pitch = 0.85f;
            _sfxSource.PlayOneShot(doorSlamClip != null ? doorSlamClip : _procSlam, 1f);
        }

        public void PlayAmbulanceSiren(float volume = 0.5f)
        {
            if (ambulanceSirenClip == null) return; // Wait for real siren .wav/.ogg to avoid synthetic squeal
            _sfxSource.pitch = 1f;
            _sfxSource.PlayOneShot(ambulanceSirenClip, volume);
        }

        public void PlayClueMarkerPing(float volume = 0.35f)
        {
            _sfxSource.pitch = 1f;
            _sfxSource.PlayOneShot(cluePingClip != null ? cluePingClip : _procCluePing, volume);
        }

        public void PlayTypeBlip(bool isForester)
        {
            // Clean crisp typewriter click (no low hum/mumble)
            _sfxSource.pitch = isForester ? Random.Range(0.88f, 0.96f) : Random.Range(1.02f, 1.12f);
            _sfxSource.PlayOneShot(_procTypeDaniel, 0.22f);
        }

        public void PlayHeartMonitor()
        {
            _sfxSource.pitch = 1f;
            _sfxSource.PlayOneShot(heartMonitorClip != null ? heartMonitorClip : _procHeartBeep, 0.65f);
        }

        public void PlayHorrorStinger(float volume = 0.85f)
        {
            _sfxSource.pitch = 1f;
            _sfxSource.PlayOneShot(horrorStingerClip != null ? horrorStingerClip : _procHorrorStinger, volume);
        }

        public void PlayJumpscareScream(float volume = 1.0f)
        {
            _sfxSource.pitch = 1f;
            _sfxSource.PlayOneShot(jumpscareScreamClip != null ? jumpscareScreamClip : _procJumpscareScream, volume);
        }

        public void PlayGhostSightingCue(float volume = 0.72f)
        {
            _sfxSource.pitch = 1f;
            _sfxSource.PlayOneShot(ghostSightingClip != null ? ghostSightingClip : _procGhostSighting, volume);
        }

        public void PlayCarDoorOpen(float volume = 0.78f)
        {
            _sfxSource.pitch = 1f;
            _sfxSource.PlayOneShot(_procCarDoorOpen != null ? _procCarDoorOpen : _procDoor, volume);
        }

        public void PlayCarDoorSlam(float volume = 0.90f)
        {
            _sfxSource.pitch = 1f;
            _sfxSource.PlayOneShot(_procCarDoorSlam != null ? _procCarDoorSlam : _procSlam, volume);
        }

        public void PlayPadlockRattle(float volume = 0.88f)
        {
            _sfxSource.pitch = Random.Range(0.95f, 1.06f);
            _sfxSource.PlayOneShot(_procPadlockRattle != null ? _procPadlockRattle : _procClick, volume);
        }

        public void PlayPaperRustle(float volume = 0.72f, float pitch = -1f)
        {
            _sfxSource.pitch = pitch > 0f ? pitch : Random.Range(0.92f, 1.08f);
            _sfxSource.PlayOneShot(_procPaperRustle != null ? _procPaperRustle : _procPage, volume);
        }

        public void PlayPaperCrumple(float volume = 0.88f)
        {
            _sfxSource.pitch = Random.Range(0.95f, 1.06f);
            _sfxSource.PlayOneShot(_procPaperCrumple != null ? _procPaperCrumple : _procPage, volume);
        }

        public void PlayPaperToss(float volume = 0.65f)
        {
            _sfxSource.pitch = Random.Range(0.95f, 1.05f);
            _sfxSource.PlayOneShot(_procPaperToss != null ? _procPaperToss : _procPage, volume);
        }

        public void PlayPhotoEject(float volume = 0.72f)
        {
            _sfxSource.pitch = Random.Range(0.97f, 1.04f);
            _sfxSource.PlayOneShot(_procPhotoEject != null ? _procPhotoEject : _procPage, volume);
        }

        private void GenerateFallbacks()
        {
            _procFootstep = CreateNoiseClip("ProcFootstep", 0.09f, 120f, 0.7f);
            _procClick = CreateToneClip("ProcClick", 0.04f, 1400f, 600f, true);
            _procShutter = CreateNoiseClip("ProcShutter", 0.16f, 900f, 0.9f);
            _procWrite = CreateNoiseClip("ProcWrite", 0.22f, 2200f, 0.35f);
            _procPage = CreateNoiseClip("ProcPage", 0.14f, 1600f, 0.45f);
            _procDoor = CreateToneClip("ProcDoor", 0.45f, 190f, 130f, false);
            _procSlam = CreateNoiseClip("ProcSlam", 0.38f, 80f, 1f);
            _procSiren = CreateSirenClip("ProcSiren", 2.6f);
            _procCluePing = CreateToneClip("ProcCluePing", 0.45f, 740f, 520f, false);
            _procTypeDaniel = CreateNoiseClip("ProcTypeClick", 0.014f, 3800f, 0.55f);
            _procTypeForester = _procTypeDaniel;
            _procAmbient = CreateWindLoopClip("ProcWind", 4.0f);
            _procHeartBeep = CreateToneClip("ProcHeartBeep", 0.14f, 1050f, 1050f, false);
            _procHorrorStinger = CreateHorrorStingerClip("ProcHorrorStinger", 1.8f);
            _procPaperRustle = CreatePaperCrinkleClip("ProcPaperRustle", 0.28f, 3, 0.55f, 901);
            _procPaperCrumple = CreatePaperCrinkleClip("ProcPaperCrumple", 0.52f, 9, 0.82f, 902);
            _procPaperToss = CreateNoiseClip("ProcPaperToss", 0.18f, 650f, 0.55f);
            _procPhotoEject = CreatePhotoEjectClip("ProcPhotoEject", 0.42f);
            _procJumpscareScream = CreateJumpscareScreamClip("ProcJumpscareScream", 1.32f);
            _procGhostSighting = CreateGhostSightingClip("ProcGhostSighting", 0.85f);
            _procCarDoorOpen = CreateCarDoorOpenClip("ProcCarDoorOpen", 0.42f);
            _procCarDoorSlam = CreateCarDoorSlamClip("ProcCarDoorSlam", 0.34f);
            _procPadlockRattle = CreatePadlockRattleClip("ProcPadlockRattle", 0.38f);
        }

        private static AudioClip CreatePadlockRattleClip(string name, float duration)
        {
            int sr = 22050;
            int samples = Mathf.Max(1, Mathf.RoundToInt(sr * duration));
            float[] data = new float[samples];
            var rng = new System.Random(8421);
            float p1 = 0f, p2 = 0f, p3 = 0f;
            float prev = 0f;

            // Three short metallic chain/padlock clank bursts
            float[] burstTimes = new[] { 0.0f, 0.11f, 0.22f };
            float[] burstGains = new[] { 1.0f, 0.78f, 0.55f };

            for (int i = 0; i < samples; i++)
            {
                float sec = (float)i / sr;
                float env = 0f;
                for (int b = 0; b < burstTimes.Length; b++)
                {
                    float dt = sec - burstTimes[b];
                    if (dt >= 0f && dt < 0.11f)
                        env += Mathf.Exp(-dt * 42f) * burstGains[b];
                }

                // Inharmonic cold steel ringing frequencies + crisp metal click transient
                p1 += 2f * Mathf.PI * 1180f / sr;
                p2 += 2f * Mathf.PI * 2410f / sr;
                p3 += 2f * Mathf.PI * 3690f / sr;
                float raw = (float)(rng.NextDouble() * 2.0 - 1.0);
                float hp = raw - prev * 0.85f;
                prev = raw;

                float metal = Mathf.Sin(p1) * 0.42f + Mathf.Sin(p2) * 0.34f + Mathf.Sin(p3) * 0.22f + hp * 0.38f;
                data[i] = Mathf.Clamp(metal * env * 0.65f, -0.92f, 0.92f);
            }

            var clip = AudioClip.Create(name, samples, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateCarDoorOpenClip(string name, float duration)
        {
            int sr = 22050;
            int samples = Mathf.Max(1, Mathf.RoundToInt(sr * duration));
            float[] data = new float[samples];
            var rng = new System.Random(7101);
            float pClick = 0f, pCreak = 0f;
            float lp = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / samples;
                float sec = (float)i / sr;

                // Metallic door handle latch clack in first 65ms
                float latch = 0f;
                if (sec < 0.065f)
                {
                    float u = sec / 0.065f;
                    pClick += 2f * Mathf.PI * Mathf.Lerp(920f, 340f, u) / sr;
                    float raw = (float)(rng.NextDouble() * 2.0 - 1.0);
                    latch = (Mathf.Sin(pClick) * 0.65f + raw * 0.45f) * Mathf.Exp(-u * 6.5f);
                }

                // Subtle old rusty pickup hinge creak (0.08s..0.38s)
                float creak = 0f;
                if (sec > 0.07f)
                {
                    float u = Mathf.Clamp01((sec - 0.07f) / 0.32f);
                    float hz = Mathf.Lerp(210f, 285f, Mathf.Sin(u * Mathf.PI)) + Mathf.Sin(sec * 42f) * 14f;
                    pCreak += 2f * Mathf.PI * hz / sr;
                    float raw = (float)(rng.NextDouble() * 2.0 - 1.0);
                    lp = Mathf.Lerp(lp, raw, 0.12f);
                    creak = (Mathf.Sin(pCreak) * 0.25f + lp * 0.20f) * Mathf.Sin(u * Mathf.PI);
                }

                data[i] = Mathf.Clamp((latch * 0.85f + creak * 0.42f), -0.9f, 0.9f);
            }

            var clip = AudioClip.Create(name, samples, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateCarDoorSlamClip(string name, float duration)
        {
            int sr = 22050;
            int samples = Mathf.Max(1, Mathf.RoundToInt(sr * duration));
            float[] data = new float[samples];
            var rng = new System.Random(7102);
            float pThump = 0f, pLatch = 0f;
            float lp = 0f;

            for (int i = 0; i < samples; i++)
            {
                float sec = (float)i / sr;
                float t = (float)i / samples;

                // Heavy hollow steel car door thump (125Hz -> 48Hz)
                pThump += 2f * Mathf.PI * Mathf.Lerp(130f, 46f, Mathf.Pow(t, 0.45f)) / sr;
                float thump = Mathf.Sin(pThump) * Mathf.Exp(-sec * 16f) * 0.95f;

                // Crisp double-click latch lock right at impact
                pLatch += 2f * Mathf.PI * Mathf.Lerp(640f, 240f, t) / sr;
                float raw = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = Mathf.Lerp(lp, raw, 0.24f);
                float metallic = (Mathf.Sin(pLatch) * 0.35f + lp * 0.65f) * Mathf.Exp(-sec * 24f);

                float attack = Mathf.Clamp01(sec / 0.004f);
                data[i] = Mathf.Clamp((thump + metallic) * attack * 0.95f, -0.95f, 0.95f);
            }

            var clip = AudioClip.Create(name, samples, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateJumpscareScreamClip(string name, float duration)
        {
            int sr = 44100;
            int samples = Mathf.Max(1, Mathf.RoundToInt(sr * duration));
            float[] data = new float[samples];
            var rng = new System.Random(6661);

            float pSub = 0f, p1 = 0f, p2 = 0f, p3 = 0f, p4 = 0f, pMod = 0f;
            float prevNoise = 0f;
            float bpNoise = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / samples;
                float sec = (float)i / sr;

                // Instant chest-hitting sub-bass boom
                float subHz = Mathf.Lerp(112f, 34f, Mathf.Pow(t, 0.55f));
                pSub += 2f * Mathf.PI * subHz / sr;
                float subEnv = Mathf.Exp(-t * 4.5f);
                float subSig = Mathf.Sin(pSub) * subEnv * 0.85f;

                // Dissonant distorted horror shriek cluster (non-vocal metallic/demonic FM screech)
                pMod += 2f * Mathf.PI * Mathf.Lerp(175f, 118f, t) / sr;
                float fm = Mathf.Sin(pMod) * 2.1f;
                float flutter = 0.70f + 0.30f * Mathf.Sin(sec * 2f * Mathf.PI * 41f);

                float hz1 = Mathf.Lerp(690f, 520f, t) + Mathf.Sin(sec * 29f) * 35f;
                float hz2 = Mathf.Lerp(1140f, 980f, t) - Mathf.Sin(sec * 37f) * 48f;
                float hz3 = Mathf.Lerp(1860f, 1520f, t) + Mathf.Sin(sec * 53f) * 70f;
                float hz4 = Mathf.Lerp(2540f, 2050f, t);

                p1 += 2f * Mathf.PI * hz1 / sr;
                p2 += 2f * Mathf.PI * hz2 / sr;
                p3 += 2f * Mathf.PI * hz3 / sr;
                p4 += 2f * Mathf.PI * hz4 / sr;

                float shriek =
                    Mathf.Sin(p1 + fm * 0.7f) * 0.42f +
                    Mathf.Sin(p2 + fm * 1.15f) * 0.38f +
                    Mathf.Sin(p3 - fm * 0.85f) * 0.30f +
                    Mathf.Sin(p4 + fm * 0.5f) * 0.22f;

                // Harsh VHS static & metallic scrape burst
                float raw = (float)(rng.NextDouble() * 2.0 - 1.0);
                float hp = raw - prevNoise * 0.82f;
                prevNoise = raw;
                bpNoise = Mathf.Lerp(bpNoise, hp, 0.42f);
                float stutter = (Mathf.Sin(sec * 78f) > -0.65f) ? 1f : 0.28f;

                // Sharp 6ms attack, sustained terror, abrupt chilling cutoff at end
                float attack = Mathf.Clamp01(sec / 0.006f);
                float release = t < 0.84f ? 1f : Mathf.Clamp01((1f - t) / 0.16f);
                float env = attack * release;

                float combined = (subSig + shriek * flutter * 0.92f + bpNoise * stutter * 0.55f) * env;
                // Aggressive horror saturation (tanh-style soft clip)
                float driven = combined * 2.35f;
                data[i] = Mathf.Clamp(driven / (1f + Mathf.Abs(driven)) * 0.96f, -0.96f, 0.96f);
            }

            var clip = AudioClip.Create(name, samples, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateGhostSightingClip(string name, float duration)
        {
            int sr = 22050;
            int samples = Mathf.Max(1, Mathf.RoundToInt(sr * duration));
            float[] data = new float[samples];
            var rng = new System.Random(4242);

            float p1 = 0f, p2 = 0f, p3 = 0f;
            float smooth = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / samples;
                // Eerie glassy minor-second horror string shiver
                float hz1 = Mathf.Lerp(311.1f, 298f, t);
                float hz2 = Mathf.Lerp(329.6f, 322f, t); // tense dissonant beating
                float hz3 = Mathf.Lerp(1244f, 1185f, t);
                p1 += 2f * Mathf.PI * hz1 / sr;
                p2 += 2f * Mathf.PI * hz2 / sr;
                p3 += 2f * Mathf.PI * hz3 / sr;

                float raw = (float)(rng.NextDouble() * 2.0 - 1.0);
                smooth = Mathf.Lerp(smooth, raw, 0.14f);

                float attack = Mathf.Clamp01(t / 0.05f);
                float decay = Mathf.Pow(1f - t, 1.35f);
                float sig = (Mathf.Sin(p1) * 0.42f + Mathf.Sin(p2) * 0.38f + Mathf.Sin(p3) * 0.16f + smooth * 0.22f);
                data[i] = Mathf.Clamp(sig * attack * decay * 0.78f, -0.92f, 0.92f);
            }

            var clip = AudioClip.Create(name, samples, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreatePaperCrinkleClip(string name, float duration, int burstCount, float gain, int seed)
        {
            int sr = 22050;
            int samples = Mathf.Max(1, Mathf.RoundToInt(sr * duration));
            float[] data = new float[samples];
            var rng = new System.Random(seed);
            float lp = 0f;
            float prev = 0f;

            // Band-pass filtered multi-burst crackle for realistic dry folded paper sound
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / samples;
                float raw = (float)(rng.NextDouble() * 2.0 - 1.0);
                // High-pass difference + gentle low-pass smoothing
                float hp = raw - prev * 0.78f;
                prev = raw;
                lp = Mathf.Lerp(lp, hp, 0.34f);

                float bursts = 0.35f + 0.65f * Mathf.Pow(Mathf.Abs(Mathf.Sin(t * Mathf.PI * burstCount)), 1.6f);
                float env = Mathf.Sin(t * Mathf.PI) * (1f - t * 0.35f);
                data[i] = Mathf.Clamp(lp * bursts * env * gain, -0.92f, 0.92f);
            }
            var clip = AudioClip.Create(name, samples, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateHorrorStingerClip(string name, float duration)
        {
            int sr = 22050;
            int samples = Mathf.Max(1, Mathf.RoundToInt(sr * duration));
            float[] data = new float[samples];
            float p1 = 0f, p2 = 0f, p3 = 0f;
            var rng = new System.Random(1337);
            float smoothNoise = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / samples;
                // Deep ominous sub-bass impact + tense dissonant tritone swell
                float hz1 = Mathf.Lerp(78f, 44f, t);
                float hz2 = Mathf.Lerp(110f, 104f, t);
                float hz3 = Mathf.Lerp(155.5f, 146f, t); // dissonant minor/tritone tension
                p1 += 2f * Mathf.PI * hz1 / sr;
                p2 += 2f * Mathf.PI * hz2 / sr;
                p3 += 2f * Mathf.PI * hz3 / sr;

                float attack = Mathf.Clamp01(t / 0.03f);
                float decay = Mathf.Pow(1f - t, 1.45f);
                float raw = (float)(rng.NextDouble() * 2.0 - 1.0);
                smoothNoise = Mathf.Lerp(smoothNoise, raw, 0.08f);

                float sig = Mathf.Sin(p1) * 0.55f + Mathf.Sin(p2) * 0.28f + Mathf.Sin(p3) * 0.22f + smoothNoise * 0.18f;
                data[i] = Mathf.Clamp(sig * attack * decay * 0.85f, -0.95f, 0.95f);
            }
            var clip = AudioClip.Create(name, samples, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateToneClip(string name, float duration, float startHz, float endHz, bool sharp)
        {
            int sr = 22050;
            int samples = Mathf.Max(1, Mathf.RoundToInt(sr * duration));
            float[] data = new float[samples];
            float phase = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / samples;
                float hz = Mathf.Lerp(startHz, endHz, t);
                phase += 2f * Mathf.PI * hz / sr;
                float env = sharp ? (1f - t) * (1f - t) : Mathf.Sin(t * Mathf.PI);
                data[i] = Mathf.Sin(phase) * env * 0.5f;
            }
            var clip = AudioClip.Create(name, samples, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateNoiseClip(string name, float duration, float lowpassFactor, float gain)
        {
            int sr = 22050;
            int samples = Mathf.Max(1, Mathf.RoundToInt(sr * duration));
            float[] data = new float[samples];
            float smooth = 0f;
            float alpha = Mathf.Clamp01(lowpassFactor / (sr * 0.25f));
            var rng = new System.Random(name.GetHashCode());
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / samples;
                float raw = (float)(rng.NextDouble() * 2.0 - 1.0);
                smooth = Mathf.Lerp(smooth, raw, alpha);
                float env = (1f - t) * (1f - t);
                data[i] = smooth * env * gain;
            }
            var clip = AudioClip.Create(name, samples, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateSirenClip(string name, float duration)
        {
            int sr = 22050;
            int samples = Mathf.RoundToInt(sr * duration);
            float[] data = new float[samples];
            float phase = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / samples;
                float hz = Mathf.Lerp(620f, 880f, 0.5f + 0.5f * Mathf.Sin(t * Mathf.PI * 4f));
                phase += 2f * Mathf.PI * hz / sr;
                float env = Mathf.Sin(t * Mathf.PI);
                data[i] = Mathf.Sin(phase) * env * 0.35f;
            }
            var clip = AudioClip.Create(name, samples, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreatePhotoEjectClip(string name, float duration)
        {
            int sr = 22050;
            int samples = Mathf.Max(1, Mathf.RoundToInt(sr * duration));
            float[] data = new float[samples];
            float smooth = 0f;
            float phase = 0f;
            var rng = new System.Random(1337);
            for (int i = 0; i < samples; i++)
            {
                float tSec = (float)i / sr;
                float u = (float)i / samples;
                // Gentle vintage Polaroid motor/roller whir + soft glossy film slide
                float motorEnv = Mathf.Clamp01(tSec / 0.035f) * Mathf.Clamp01((0.34f - tSec) / 0.06f);
                float hz = Mathf.Lerp(155f, 205f, u) + 12f * Mathf.Sin(tSec * 95f);
                phase += 2f * Mathf.PI * hz / sr;
                float whir = (Mathf.Sin(phase) * 0.55f + Mathf.Sin(phase * 2.0f) * 0.25f) * motorEnv * 0.22f;

                float raw = (float)(rng.NextDouble() * 2.0 - 1.0);
                smooth = Mathf.Lerp(smooth, raw, 0.14f);
                float slide = (raw - smooth * 0.6f) * motorEnv * 0.20f;

                // Subtle latch snap right as the photo finishes sliding out
                float clickDt = tSec - 0.355f;
                float click = 0f;
                if (clickDt >= 0f && clickDt < 0.028f)
                {
                    float cEnv = Mathf.Exp(-clickDt * 180f);
                    click = (Mathf.Sin(clickDt * 2f * Mathf.PI * 1150f) * 0.5f + raw * 0.5f) * cEnv * 0.38f;
                }

                data[i] = Mathf.Clamp(whir + slide + click, -0.95f, 0.95f);
            }
            var clip = AudioClip.Create(name, samples, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateWindLoopClip(string name, float duration)
        {
            int sr = 22050;
            int samples = Mathf.RoundToInt(sr * duration);
            float[] data = new float[samples];
            float smooth = 0f;
            var rng = new System.Random(42);
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / samples;
                float raw = (float)(rng.NextDouble() * 2.0 - 1.0);
                smooth = Mathf.Lerp(smooth, raw, 0.025f);
                float swell = 0.65f + 0.35f * Mathf.Sin(t * Mathf.PI * 2f);
                data[i] = smooth * swell * 0.6f;
            }
            var clip = AudioClip.Create(name, samples, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}

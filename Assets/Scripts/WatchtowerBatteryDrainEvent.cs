using System.Collections;
using UnityEngine;

namespace NoWayBack
{
    /// <summary>
    /// Attached to Fire_Watchtower in DeepForestLocation.
    /// Lore-driven battery drain sequence so the player cannot illuminate the dark watchtower interior with the flashlight:
    ///   Stage 1 (approaching watchtower base): flashlight dims & sputters ("Чёрт... батарея садится...").
    ///   Stage 2 (climbing up toward top deck, well before reaching cabin door): flashlight sputters out & dies completely,
    ///   forcing the player to enter the pitch-dark room and use the wall light switch beside the door!
    /// </summary>
    public class WatchtowerBatteryDrainEvent : MonoBehaviour
    {
        [Header("Trigger Zones (relative to Watchtower)")]
        [SerializeField] private float warningRadius = 17.0f;
        [SerializeField] private float killRadius = 12.5f;
        [SerializeField] private float killHeightAboveBase = 7.4f;

        [Header("Dying Battery Levels & Subtitles")]
        [SerializeField] private float warningBatteryLevel = 0.42f;
        [SerializeField] private string warningSubtitle = "Чёрт... фонарик садится. Хоть бы батареи хватило подняться наверх...";
        [SerializeField] private string deadSubtitle = "Вот и всё... батарея села. Придётся искать свет внутри.";

        public bool WarningTriggered => _warningTriggered;
        public bool BatteryKilled => _batteryKilled;

        private bool _warningTriggered;
        private bool _batteryKilled;
        private float _baseY;
        private PlayerController _player;

        private void Awake()
        {
            var terrain = FindAnyObjectByType<Terrain>();
            _baseY = terrain != null
                ? terrain.SampleHeight(transform.position) + terrain.transform.position.y
                : transform.position.y;
        }

        private void Update()
        {
            if (_batteryKilled) return;

            if (_player == null)
                _player = FindAnyObjectByType<PlayerController>();
            if (_player == null) return;

            Vector3 pPos = _player.transform.position;
            float horizDist = Vector2.Distance(
                new Vector2(pPos.x, pPos.z),
                new Vector2(transform.position.x, transform.position.z));
            float relY = pPos.y - _baseY;

            // Stage 2: Kill battery completely once Daniel nears the top deck (before he can reach the cabin door!)
            if (horizDist <= killRadius && relY >= killHeightAboveBase)
            {
                TriggerBatteryDeathNow();
                return;
            }

            // Stage 1: Sputtering battery warning as Daniel approaches the watchtower base
            if (!_warningTriggered && horizDist <= warningRadius)
            {
                _warningTriggered = true;
                StartCoroutine(WarningSputterRoutine());
            }
        }

        public void TriggerBatteryDeathNow()
        {
            if (_batteryKilled) return;
            _warningTriggered = true;
            _batteryKilled = true;
            StartCoroutine(KillBatteryRoutine());
        }

        private IEnumerator WarningSputterRoutine()
        {
            var flash = FlashlightController.Instance;
            if (flash != null && !flash.IsBatteryDead)
            {
                flash.SetBatteryLevel(0.18f);
                yield return new WaitForSeconds(0.11f);
                flash.SetBatteryLevel(0.70f);
                yield return new WaitForSeconds(0.09f);
                flash.SetBatteryLevel(0.22f);
                yield return new WaitForSeconds(0.10f);
                if (!_batteryKilled)
                    flash.SetBatteryLevel(warningBatteryLevel);
            }

            if (!_batteryKilled && !string.IsNullOrEmpty(warningSubtitle))
                SubtitleUI.Instance?.Show(warningSubtitle, 3.8f);
        }

        private IEnumerator KillBatteryRoutine()
        {
            var flash = FlashlightController.Instance;
            if (flash != null && !flash.IsBatteryDead)
            {
                // Dying filament sputter sequence right before going completely dark!
                flash.SetBatteryLevel(0.32f);
                yield return new WaitForSeconds(0.10f);
                flash.SetBatteryLevel(0.08f);
                yield return new WaitForSeconds(0.12f);
                flash.SetBatteryLevel(0.24f);
                yield return new WaitForSeconds(0.08f);
                flash.SetBatteryLevel(0.04f);
                yield return new WaitForSeconds(0.10f);

                flash.KillBattery();
                ProceduralAudioManager.Instance?.PlayFlashlightClick(false);
            }

            if (!string.IsNullOrEmpty(deadSubtitle))
                SubtitleUI.Instance?.Show(deadSubtitle, 3.8f);
        }
    }
}

using UnityEngine;

namespace NoWayBack
{
    /// <summary>
    /// Pulses the watchtower's red aviation warning beacon light and billboards its soft red halo
    /// so the red glow is clearly visible above the dark forest canopy from afar.
    /// </summary>
    public class WatchtowerBeaconPulse : MonoBehaviour
    {
        [SerializeField] private Light beaconLight;
        [SerializeField] private Transform haloBillboard;
        [SerializeField] private float minIntensity = 58f;
        [SerializeField] private float maxIntensity = 125f;
        [SerializeField] private float pulseSpeed = 1.85f;
        [SerializeField] private float minHaloScale = 3.2f;
        [SerializeField] private float maxHaloScale = 4.6f;

        private void Awake()
        {
            if (beaconLight == null)
                beaconLight = GetComponent<Light>();
        }

        private void LateUpdate()
        {
            // Smooth eerie aviation beacon pulse (0..1)
            float wave = 0.5f + 0.5f * Mathf.Sin(Time.time * pulseSpeed);
            wave = wave * wave * (3f - 2f * wave);

            if (beaconLight != null)
                beaconLight.intensity = Mathf.Lerp(minIntensity, maxIntensity, wave);

            if (haloBillboard != null)
            {
                float s = Mathf.Lerp(minHaloScale, maxHaloScale, wave);
                haloBillboard.localScale = new Vector3(s, s, 1f);

                Camera cam = Camera.main;
                if (cam != null)
                    haloBillboard.rotation = cam.transform.rotation;
            }
        }
    }
}

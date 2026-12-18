using UnityEngine;

namespace NoWayBack
{
    /// <summary>
    /// Animates a single PS1 black crow circling overhead in the blood-red sky with realistic wing flapping and gliding.
    /// </summary>
    public class RedForestCrowFlock : MonoBehaviour
    {
        [SerializeField] private Transform wingL;
        [SerializeField] private Transform wingR;
        [SerializeField] private Vector3 orbitCenter = new Vector3(0f, 10.5f, 28f);
        [SerializeField] private float radiusX = 9.5f;
        [SerializeField] private float radiusZ = 18.0f;
        [SerializeField] private float orbitSpeed = 0.34f;
        [SerializeField] private float phaseOffset = 0f;
        [SerializeField] private float bobAmp = 0.85f;
        [SerializeField] private float flapSpeed = 9.5f;
        [SerializeField] private float flapAngle = 42f;
        [SerializeField] private bool clockwise = true;

        public void Configure(
            Transform leftWing,
            Transform rightWing,
            Vector3 center,
            float rx,
            float rz,
            float speed,
            float phase,
            float bob,
            bool cw)
        {
            wingL = leftWing;
            wingR = rightWing;
            orbitCenter = center;
            radiusX = rx;
            radiusZ = rz;
            orbitSpeed = speed;
            phaseOffset = phase;
            bobAmp = bob;
            clockwise = cw;
        }

        private void Start()
        {
            if (wingL == null) wingL = transform.Find("Crow_WingL");
            if (wingR == null) wingR = transform.Find("Crow_WingR");
        }

        private void Update()
        {
            float dirSign = clockwise ? 1f : -1f;
            float angle = phaseOffset + Time.time * orbitSpeed * dirSign;

            Vector3 pos = new Vector3(
                orbitCenter.x + Mathf.Cos(angle) * radiusX,
                orbitCenter.y + Mathf.Sin(angle * 2f + phaseOffset) * bobAmp,
                orbitCenter.z + Mathf.Sin(angle) * radiusZ);

            // Tangent direction of flight along ellipse
            Vector3 vel = new Vector3(
                -Mathf.Sin(angle) * radiusX * dirSign,
                Mathf.Cos(angle * 2f + phaseOffset) * bobAmp * 0.25f,
                Mathf.Cos(angle) * radiusZ * dirSign);

            transform.position = pos;
            if (vel.sqrMagnitude > 0.001f)
            {
                Quaternion look = Quaternion.LookRotation(vel.normalized, Vector3.up);
                // Bank naturally inward during turns
                transform.rotation = look * Quaternion.Euler(0f, 0f, clockwise ? 18f : -18f);
            }

            // Alternate between flapping bursts and brief ominous glides
            float glideWave = Mathf.Sin(Time.time * 0.9f + phaseOffset * 2.1f);
            float flapWeight = Mathf.Clamp01((glideWave + 0.35f) * 1.4f);
            float wingDeg = Mathf.Sin(Time.time * flapSpeed + phaseOffset * 4f) * flapAngle * flapWeight + 6f * (1f - flapWeight);

            if (wingL != null) wingL.localRotation = Quaternion.Euler(0f, 0f, -wingDeg);
            if (wingR != null) wingR.localRotation = Quaternion.Euler(0f, 0f,  wingDeg);
        }
    }
}

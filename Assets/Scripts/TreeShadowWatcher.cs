using UnityEngine;

namespace NoWayBack
{
    public class TreeShadowWatcher : MonoBehaviour
    {
        [SerializeField] private float vanishDistance = 9f;
        private Transform _player;
        private bool _spotted;

        private void Start()
        {
            var pc = FindFirstObjectByType<PlayerController>();
            if (pc != null) _player = pc.transform;
        }

        private void Update()
        {
            if (_player == null) return;

            Vector3 lookPos = _player.position - transform.position;
            lookPos.y = 0f;
            if (lookPos.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.LookRotation(lookPos);

            float dist = Vector3.Distance(_player.position, transform.position);
            if (!_spotted && dist < 18f)
            {
                _spotted = true;
                SubtitleUI.Instance?.Show("Кто там?! ...Два огонька за деревьями.", 3.5f);
            }

            if (dist < vanishDistance)
            {
                gameObject.SetActive(false);
            }
        }
    }
}

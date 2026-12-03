using UnityEngine;

namespace AIPlayground.Gameplay
{
    public class TopDownCamera : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private Vector3 offset = new(0f, 20f, -12f);
        [SerializeField] private float smoothTime = 0.15f;
        [SerializeField, Tooltip("Audio listener kept at the target's head, facing the camera's direction: "
                                 + "3D sounds then attenuate around the player, while left/right still match the screen")]
        private Transform listener;
        [SerializeField] private float listenerHeight = 1.6f;

        private Vector3 _velocity;

        public void SetTarget(Transform newTarget) => target = newTarget;

        public void SetListener(Transform audioListener) => listener = audioListener;

        private void LateUpdate()
        {
            if (target == null)
                return;

            var desired = target.position + offset;
            transform.position = Vector3.SmoothDamp(transform.position, desired, ref _velocity, smoothTime);
            transform.LookAt(target.position + Vector3.up);

            if (listener != null)
            {
                listener.position = target.position + Vector3.up * listenerHeight;
                listener.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            }
        }
    }
}

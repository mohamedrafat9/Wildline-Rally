using UnityEngine;

namespace Slipstream
{
    [RequireComponent(typeof(BoxCollider))]
    public sealed class RaceGate : MonoBehaviour
    {
        public bool finish;
        public RaceDirector Race { private get; set; }

        void OnTriggerEnter(Collider other)
        {
            var body = other.attachedRigidbody;
            if (!Race || !body || !body.TryGetComponent(out Racer racer)) return;
            if (Vector3.Dot(body.velocity, transform.forward) > 0f)
                Race.Cross(racer, this);
        }

        public Vector3 GridSlot(int player)
        {
            return transform.position + transform.right * (player == 1 ? -2.7f : 2.7f)
                + Vector3.up * .06f + transform.forward * 3f;
        }
    }
}

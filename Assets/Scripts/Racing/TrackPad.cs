using UnityEngine;

namespace Slipstream
{
    public enum PadKind { Boost, Jump, Slow, Shield }

    [RequireComponent(typeof(BoxCollider))]
    public sealed class TrackPad : MonoBehaviour
    {
        public PadKind kind;

        void OnTriggerEnter(Collider other)
        {
            var body = other.attachedRigidbody;
            if (!body || !body.TryGetComponent(out Racer racer)) return;
            if (Vector3.Dot(body.velocity, transform.forward) > 0f)
                racer.ApplyPad(kind);
        }
    }
}

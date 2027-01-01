using System;
using UnityEngine;

namespace Slipstream
{
    /// <summary>Lane racing on a straight course. Steering is relative to the last grid or gate.</summary>
    [RequireComponent(typeof(Rigidbody), typeof(BoxCollider), typeof(RacingEffects))]
    public sealed class Racer : MonoBehaviour
    {
        [Range(1, 2)] public int player = 1;
        [SerializeField, Min(1f)] float topSpeed = 35f;
        [SerializeField, Min(1f)] float acceleration = 18f;
        [SerializeField, Min(1f)] float fallDistance = 6f;

        public bool CanDrive { get; set; }
        public event Action<Racer> RecoveryRequested;
        public float SpeedKph { get; private set; }
        public Quaternion CourseRotation { get; private set; }
        public int ResetVersion { get; private set; }
        public bool Boosting => boost > 0f;
        public bool Drifting { get; private set; }
        public bool Shielded => shield > 0f;

        const float BoostTime = 2f, SlowTime = 1.7f, ShieldTime = 5f;
        const float JumpVelocity = 10.8f, Gravity = 26f;
        const float FlightTime = 2f * JumpVelocity / Gravity;
        const float GroundClearance = .04f;

        public string EffectLabel => slow > 0f ? "SLOW" : jump > 0f ? "JUMP" :
            Boosting ? "BOOST" : Shielded ? "SHIELD" : Drifting ? "DRIFT" : "";
        public float EffectFraction => slow > 0f ? slow / SlowTime : jump > 0f ? jump / FlightTime :
            Boosting ? boost / BoostTime : Shielded ? shield / ShieldTime : Drifting ? 1f : 0f;

        Rigidbody body;
        BoxCollider hull;
        RacingEffects effects;
        PhysicMaterial slide;
        float boost, slow, shield, jump, steer, floorHeight;
        bool recoveryRequested;
        Racer peer;
        float ghostUntil;
        readonly RaycastHit[] contacts = new RaycastHit[10];

        void Awake() => Prepare();

        // May be called from another component's Awake before ours.
        void Prepare()
        {
            if (body) return;
            body = GetComponent<Rigidbody>();
            hull = GetComponent<BoxCollider>();
            effects = GetComponent<RacingEffects>();
            if (!effects) effects = gameObject.AddComponent<RacingEffects>();
            body.mass = 1100f;
            body.useGravity = false;
            body.drag = 0f;
            body.constraints = RigidbodyConstraints.FreezeRotation;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            slide = new PhysicMaterial("Tyre glide")
            {
                dynamicFriction = 0f, staticFriction = 0f,
                frictionCombine = PhysicMaterialCombine.Minimum,
                bounceCombine = PhysicMaterialCombine.Minimum
            };
            hull.sharedMaterial = slide;
            CourseRotation = Quaternion.Euler(0, transform.eulerAngles.y, 0);
            floorHeight = body.position.y;
        }

        void Update()
        {
            if (!CanDrive || Time.timeScale == 0f) return;
            if (Input.GetKeyDown(player == 1 ? KeyCode.R : KeyCode.Backspace))
                RequestRecovery();
        }

        void RequestRecovery()
        {
            if (recoveryRequested || RecoveryRequested == null) return;
            recoveryRequested = true;
            RecoveryRequested(this);
        }

        public void ResetAt(Vector3 position, Quaternion rotation, float recoverySpeed = 0f)
        {
            Prepare();
            CourseRotation = Quaternion.Euler(0, rotation.eulerAngles.y, 0);
            body.position = position;
            body.rotation = CourseRotation;
            body.velocity = CourseRotation * Vector3.forward * Mathf.Clamp(recoverySpeed, 0f, topSpeed);
            body.angularVelocity = Vector3.zero;
            floorHeight = position.y;
            boost = slow = shield = jump = steer = SpeedKph = 0f;
            Drifting = recoveryRequested = false;
            effects.Clear();
            ResetVersion++;
            // Let a respawning racer safely clear a car already on the gate.
            ghostUntil = Time.time + 1f;
            if (!peer)
                foreach (var other in FindObjectsOfType<Racer>())
                    if (other != this) { peer = other; break; }
            if (peer) Physics.IgnoreCollision(hull, peer.GetComponent<BoxCollider>(), true);
        }

        public void ApplyPad(PadKind kind)
        {
            if (!CanDrive || recoveryRequested) return;
            var forward = CourseRotation * Vector3.forward;
            var velocity = body.velocity;
            var speed = Vector3.Dot(velocity, forward);
            switch (kind)
            {
                case PadKind.Boost:
                    slow = 0f;
                    boost = BoostTime;
                    velocity += forward * Mathf.Max(0f, topSpeed * 1.30f - speed);
                    break;
                case PadKind.Jump:
                    if (jump > 0f) return;
                    // Give a slow approach enough momentum to clear the gap as well.
                    velocity += forward * Mathf.Max(0f, 30f - speed);
                    velocity.y = JumpVelocity;
                    jump = FlightTime;
                    break;
                case PadKind.Shield:
                    slow = 0f;
                    shield = ShieldTime;
                    break;
                case PadKind.Slow:
                    if (Shielded)
                    {
                        shield = 0f;
                        effects.Pulse(PadKind.Shield);
                        return;
                    }
                    boost = 0f;
                    slow = SlowTime;
                    velocity -= forward * Mathf.Max(0f, speed - topSpeed * .38f);
                    break;
            }
            body.velocity = velocity;
            effects.Pulse(kind);
        }

        void FixedUpdate()
        {
            if (peer && peer.hull && Time.time >= ghostUntil && Time.time >= peer.ghostUntil &&
                Physics.GetIgnoreCollision(hull, peer.hull) && !hull.bounds.Intersects(peer.hull.bounds))
                Physics.IgnoreCollision(hull, peer.hull, false);

            if (CanDrive && body.position.y < floorHeight - fallDistance)
            {
                RequestRecovery();
                return;
            }

            float dt = Time.fixedDeltaTime;
            boost = Mathf.Max(0f, boost - dt);
            slow = Mathf.Max(0f, slow - dt);
            shield = Mathf.Max(0f, shield - dt);
            jump = Mathf.Max(0f, jump - dt);

            bool p1 = player == 1;
            bool throttle = CanDrive && Input.GetKey(p1 ? KeyCode.W : KeyCode.UpArrow);
            bool brake = CanDrive && Input.GetKey(p1 ? KeyCode.S : KeyCode.DownArrow);
            int turn = CanDrive ? (Input.GetKey(p1 ? KeyCode.D : KeyCode.RightArrow) ? 1 : 0)
                - (Input.GetKey(p1 ? KeyCode.A : KeyCode.LeftArrow) ? 1 : 0) : 0;

            var velocity = body.velocity;
            var forward = CourseRotation * Vector3.forward;
            var right = CourseRotation * Vector3.right;
            float speed = Vector3.Dot(velocity, forward);
            float lateral = Vector3.Dot(velocity, right);
            float vertical = velocity.y;
            bool grounded = Support(ref vertical, dt);
            if (grounded) floorHeight = body.position.y;

            Drifting = CanDrive && grounded && speed > 9f && turn != 0 &&
                Input.GetKey(p1 ? KeyCode.LeftShift : KeyCode.RightShift);
            float limit = topSpeed * (slow > 0f ? .4f : Boosting ? 1.38f : 1f);
            float targetSpeed = brake ? -10f : (throttle || Boosting) ? limit : 0f;
            float rate = !CanDrive || speed * targetSpeed < 0f ? 34f :
                targetSpeed == 0f ? 6f : brake ? 10f : acceleration;
            speed = Mathf.MoveTowards(speed, targetSpeed, rate * dt * (grounded ? 1f : .27f));

            // With no input the car faces down the current straight, not into the next lane.
            steer = Mathf.MoveTowards(steer, turn, dt * (turn == 0 ? 8f : 6f));
            float yaw = steer * (Drifting ? 23f : 14f) * Mathf.Clamp01(Mathf.Abs(speed) / 6f);
            float desired = Mathf.Clamp(speed * Mathf.Tan(yaw * Mathf.Deg2Rad), -13f, 13f);
            float grip = !grounded ? 4f : Drifting ? 5.5f : 13f;
            lateral = Mathf.Lerp(lateral, desired, 1f - Mathf.Exp(-grip * dt));
            body.MoveRotation(CourseRotation * Quaternion.Euler(0f, yaw, 0f));
            body.velocity = forward * speed + right * lateral + Vector3.up * vertical;
            SpeedKph = 3.6f * Mathf.Sqrt(speed * speed + lateral * lateral);
        }

        // A thin suspension probe keeps the box just above coplanar road seams.
        // Probe far enough for the next physics step so landings can't tunnel through the deck.
        bool Support(ref float vertical, float dt)
        {
            vertical = Mathf.Max(-75f, vertical - Gravity * dt);
            if (vertical > 0f) return false;
            var bounds = hull.bounds;
            var origin = bounds.center;
            origin.y = bounds.min.y + .35f;
            var size = Vector3.Scale(hull.size, transform.lossyScale);
            var half = new Vector3(size.x * .42f, .03f, size.z * .40f);
            float reach = .32f + GroundClearance + Mathf.Max(.06f, -vertical * dt);
            int count = Physics.BoxCastNonAlloc(origin, half, Vector3.down, contacts, body.rotation,
                reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float closest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var hit = contacts[i];
                if (hit.rigidbody || hit.normal.y < .82f || hit.distance <= 0f) continue;
                closest = Mathf.Min(closest, hit.distance);
            }
            if (float.IsInfinity(closest)) return false;
            vertical = (.32f + GroundClearance - closest) / dt;
            return true;
        }

        void OnDestroy()
        {
            if (slide) Destroy(slide);
        }
    }
}

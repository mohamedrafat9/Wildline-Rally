using UnityEngine;

namespace Slipstream
{
    /// <summary>Audio and particles only. No effect changes the car's physics.</summary>
    [DisallowMultipleComponent]
    public sealed class RacingEffects : MonoBehaviour
    {
        static readonly Color Cyan = new Color(.06f, .85f, 1f);
        static readonly Color Gold = new Color(1f, .51f, .08f);
        static readonly Color Mint = new Color(.21f, 1f, .54f);
        static readonly Color Red = new Color(1f, .14f, .16f);

        Racer racer;
        AudioSource engine, cues;
        AudioClip impact, pickup;
        ParticleSystem sparks;
        Material glow;
        BoxCollider hull;
        float lastImpact = -1f, ticks;
        MeshRenderer shell;
        MaterialPropertyBlock finish;
        Rigidbody vehicle;
        float wheelAngle;
        static readonly int Roll = Shader.PropertyToID("_WheelRoll");
        static readonly int Brake = Shader.PropertyToID("_Brake");

        void Awake()
        {
            racer = GetComponent<Racer>();
            shell = GetComponentInChildren<MeshRenderer>();
            finish = new MaterialPropertyBlock();
            vehicle = GetComponent<Rigidbody>();
            hull = GetComponent<BoxCollider>();
            engine = AddSource();
            engine.loop = true;
            engine.clip = Resources.Load<AudioClip>("Audio/Engine");
            engine.volume = 0f;
            cues = AddSource();
            impact = Resources.Load<AudioClip>("Audio/Impact");
            pickup = Resources.Load<AudioClip>("Audio/Pickup");

            sparks = gameObject.AddComponent<ParticleSystem>();
            sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = sparks.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 320;
            var emission = sparks.emission;
            emission.enabled = false;
            var shape = sparks.shape;
            shape.enabled = false;
            var size = sparks.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));
            var shader = Resources.Load<Shader>("Afterglow");
            if (shader)
            {
                glow = new Material(shader);
                sparks.GetComponent<ParticleSystemRenderer>().sharedMaterial = glow;
            }
            sparks.Play();
        }

        AudioSource AddSource()
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.panStereo = racer.player == 1 ? -.36f : .36f;
            return source;
        }

        public void Clear()
        {
            if (sparks) sparks.Clear();
            ticks = 0f;
        }

        void Update()
        {
            bool audible = racer.CanDrive && Time.timeScale > 0f;
            if (shell && vehicle && Time.timeScale > 0f)
            {
                bool braking = racer.CanDrive && Input.GetKey(racer.player == 1 ? KeyCode.S : KeyCode.DownArrow);
                wheelAngle = Mathf.Repeat(wheelAngle + Vector3.Dot(vehicle.velocity, transform.forward)
                    * Time.deltaTime / .387755f, Mathf.PI * 2f);
                finish.SetVector(Roll, new Vector4(Mathf.Sin(wheelAngle),Mathf.Cos(wheelAngle),1,0));
                finish.SetFloat(Brake, braking ? 1f : 0f);
                shell.SetPropertyBlock(finish);
            }
            cues.mute = !audible;
            if (engine.clip)
            {
                if (audible && !engine.isPlaying) engine.Play();
                if (!audible && engine.isPlaying) engine.Stop();
                float revs = Mathf.Clamp01(racer.SpeedKph / 169f);
                engine.pitch = Mathf.Lerp(engine.pitch, .78f + 1.05f * revs, Time.deltaTime * 9f);
                engine.volume = .09f + .13f * revs;
            }
            if (!audible) return;
            ticks = Mathf.Min(5f, ticks + Time.deltaTime * 55f);
            while (ticks >= 1f)
            {
                ticks--;
                if (racer.Drifting)
                {
                    Vector3 offset = new Vector3(hull.size.x * .43f, hull.size.y * -.42f, -hull.size.z * .48f);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        offset.x = Mathf.Abs(offset.x) * side;
                        Emit(hull.center + offset, new Vector3(side * .7f, .65f, -4f),
                            Gold, .21f, .22f);
                    }
                }
                if (racer.Shielded)
                    for (int i = 0; i < 3; i++)
                    {
                        float angle = Time.time * 5f + i * (Mathf.PI * 2f / 3f);
                        var ring = new Vector3(Mathf.Cos(angle) * hull.size.x * .67f, 0f,
                            Mathf.Sin(angle) * hull.size.z * .56f);
                        Emit(hull.center + ring, Vector3.up * 2.6f, Mint, .33f, .1f);
                    }
            }
            // Short, tapered jets stay attached to the outlets even at full speed.
            if (racer.Boosting)
            {
                float length = .72f + .14f * Mathf.Sin(Time.time * 37f);
                for (int side = -1; side <= 1; side += 2)
                    for (int i = 0; i < 13; i++)
                    {
                        float u = i / 13f;
                        var point = new Vector3(side * (.623f + u * .055f), .176f + u * .032f, -2.15f - length * u);
                        var tint = Color.Lerp(new Color(.48f, .93f, 1f, .86f), new Color(.018f,.15f,1f,.1f), u);
                        Emit(point, Vector3.back * 2f, tint, .236f - .12f * u, .051f);
                    }
            }
        }

        public void Pulse(PadKind kind)
        {
            bool hazard = kind == PadKind.Slow;
            var clip = hazard ? impact : pickup;
            if (clip) cues.PlayOneShot(clip, hazard ? .38f : .55f);

            // Jumps send a ring outward at the launch site. Other pads scatter sparks.
            bool launch = kind == PadKind.Jump;
            Color colour = launch ? Gold : hazard ? Red : kind == PadKind.Shield ? Mint : Cyan;
            Vector3 foot = hull.center - Vector3.up * hull.size.y * .36f;
            for (int i = 0; i < 36; i++)
            {
                float angle = i * (Mathf.PI * 2f / 36f);
                var radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                var impulse = radial * (launch ? 9f : 4f) + Vector3.up * (launch ? 1f : 1f + i % 6);
                Emit(foot + radial * .9f, impulse, colour, launch ? .64f : .38f, launch ? .5f : .38f);
            }
        }

        void Emit(Vector3 point, Vector3 direction, Color colour, float size, float lifetime)
        {
            var particle = new ParticleSystem.EmitParams
            {
                position = transform.TransformPoint(point),
                velocity = transform.TransformDirection(direction),
                startColor = colour,
                startSize = size,
                startLifetime = lifetime
            };
            sparks.Emit(particle, 1);
        }

        void OnCollisionEnter(Collision hit)
        {
            if (!racer.CanDrive || !impact || Time.time - lastImpact < .3f || hit.contactCount == 0)
                return;
            float strength = Mathf.Abs(Vector3.Dot(hit.relativeVelocity, hit.GetContact(0).normal));
            if (strength < 3f) return;
            lastImpact = Time.time;
            cues.PlayOneShot(impact, Mathf.Clamp(strength / 30f, .2f, .6f));
        }

        void OnDestroy()
        {
            if (glow) Destroy(glow);
        }
    }
}

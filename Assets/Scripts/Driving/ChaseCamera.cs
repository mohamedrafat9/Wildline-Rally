using UnityEngine;

namespace Slipstream
{
    [RequireComponent(typeof(Camera))]
    public sealed class ChaseCamera : MonoBehaviour
    {
        public Racer target;
        [SerializeField, Min(1f)] float distance = 7.5f;
        [SerializeField, Min(.5f)] float height = 3.8f;

        Camera view;
        Vector3 anchor;
        float speed;
        int lastReset = -1;
        Racer following;
        Camera mirror;
        RenderTexture roadReflection;
        Material lens;
        static readonly int Reflected = Shader.PropertyToID("_WetReflection");

        void Awake()
        {
            view = GetComponent<Camera>();
            var shader = Resources.Load<Shader>("NightLens");
            if (shader && shader.isSupported) lens = new Material(shader);
        }

        // Render this player's mirrored view below the existing asphalt plane.
        // The auxiliary camera is off-screen and has no listener or scene geometry.
        void OnPreCull()
        {
            if (!view || !target || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            if (!mirror)
            {
                var buffer = new GameObject("Wet asphalt reflection") { hideFlags = HideFlags.HideAndDontSave };
                mirror = buffer.AddComponent<Camera>();
                mirror.enabled = false;
            }
            int w = Mathf.Clamp(view.pixelWidth / 2, 128, 720);
            int h = Mathf.Clamp(view.pixelHeight / 2, 128, 810);
            if (!roadReflection || roadReflection.width != w || roadReflection.height != h)
            {
                if (roadReflection) Destroy(roadReflection);
                roadReflection = new RenderTexture(w,h,16,RenderTextureFormat.DefaultHDR)
                    { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            }
            mirror.CopyFrom(view);
            mirror.enabled = false;
            mirror.targetTexture = roadReflection;
            mirror.rect = new Rect(0,0,1,1);
            mirror.allowMSAA = false;
            mirror.useOcclusionCulling = false;
            mirror.cullingMask = view.cullingMask & ~(1 << 4);
            mirror.aspect = view.aspect;
            var p = transform.position;
            mirror.transform.SetPositionAndRotation(new Vector3(p.x,-p.y,p.z), transform.rotation);
            var reflectedView = view.worldToCameraMatrix * Matrix4x4.Scale(new Vector3(1,-1,1));
            mirror.worldToCameraMatrix = reflectedView;
            var n = reflectedView.MultiplyVector(Vector3.up);
            float dist = -Vector3.Dot(n,reflectedView.MultiplyPoint(Vector3.up*.055f));
            mirror.projectionMatrix = view.CalculateObliqueMatrix(new Vector4(n.x,n.y,n.z,dist));
            bool flip = GL.invertCulling;
            try { GL.invertCulling = !flip; mirror.Render(); }
            finally { GL.invertCulling = flip; }
            Shader.SetGlobalTexture(Reflected,roadReflection);
        }

        void OnRenderImage(RenderTexture src, RenderTexture dst)
        {
            if (!lens) { Graphics.Blit(src,dst); return; }
            int w = Mathf.Max(8,src.width/4), h = Mathf.Max(8,src.height/4);
            var a = RenderTexture.GetTemporary(w,h,0,RenderTextureFormat.DefaultHDR);
            var b = RenderTexture.GetTemporary(w,h,0,RenderTextureFormat.DefaultHDR);
            try
            {
                a.filterMode = b.filterMode = FilterMode.Bilinear;
                Graphics.Blit(src,a,lens,0);
                Graphics.Blit(a,b,lens,1);
                Graphics.Blit(b,a,lens,2);
                lens.SetTexture("_Highlights",a);
                lens.SetFloat("_Pace",speed);
                Graphics.Blit(src,dst,lens,3);
            }
            finally { RenderTexture.ReleaseTemporary(a); RenderTexture.ReleaseTemporary(b); }
        }

        void OnDestroy()
        {
            if (mirror) { mirror.targetTexture = null; Destroy(mirror.gameObject); }
            if (roadReflection) Destroy(roadReflection);
            if (lens) Destroy(lens);
        }

        void LateUpdate()
        {
            if (!target) return;
            var centre = target.transform.position;
            var forward = target.CourseRotation * Vector3.forward;
            float pace = Mathf.Clamp01(target.SpeedKph / 170f);
            if (following != target || lastReset != target.ResetVersion)
            {
                following = target;
                lastReset = target.ResetVersion;
                anchor = centre;
                speed = pace;
            }

            // Dampen lateral motion and takeoff while matching forward movement exactly.
            // Track the course heading rather than whipping across the split on each turn.
            float dt = Time.deltaTime;
            speed = Mathf.Lerp(speed, pace, 1f - Mathf.Exp(-4.2f * dt));
            anchor = Vector3.Lerp(anchor, centre, 1f - Mathf.Exp(-9f * dt));
            anchor += Vector3.Project(centre - anchor, forward);
            var eye = anchor + Vector3.up * height - forward * (distance + .7f * speed);
            var aim = Vector3.Lerp(anchor, centre, .58f) + Vector3.up * .72f + forward * 6f;
            transform.SetPositionAndRotation(eye, Quaternion.LookRotation(aim - eye, Vector3.up));
            view.fieldOfView = 54f + 9f * speed;
        }
    }
}

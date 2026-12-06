using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace FishTank
{
    /// <summary>
    /// Sets the mood of the water around the player: each zone tints it, and it gets darker with
    /// depth and inside the cave, where the player carries a soft glow so glowing things stand out.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class WaterMood : MonoBehaviour
    {
        public Light sun;
        public float sunIntensity = 1.4f;
        public Color brightAmbient = new Color(0.45f, 0.62f, 0.72f);
        public Color darkAmbient = new Color(0.05f, 0.07f, 0.14f);
        public Color darkWater = new Color(0.005f, 0.02f, 0.06f);

        [Tooltip("How far behind the swimming plane the sky backdrop hangs.")]
        public float skyDistance = 72f;

        Camera cam;
        Light lantern;
        Transform sky;
        float darkness;
        Color water;
        bool started;

        void Awake()
        {
            cam = GetComponent<Camera>();

            var go = new GameObject("Player Glow");
            lantern = go.AddComponent<Light>();
            lantern.type = LightType.Point;
            lantern.color = new Color(0.7f, 0.9f, 1f);
            lantern.shadows = LightShadows.None;
            lantern.intensity = 0f;

            MakeSky();
        }

        // Sea, sun, clouds and gulls above the water line; the shader keeps it clear of the underwater fog.
        void MakeSky()
        {
            var shader = Resources.Load<Shader>("FishTankSky");
            if (shader == null) return;

            // The sky reads the depth buffer to tell near scenery above the water (kept) from far-off
            // or underwater scenery seen from above (painted over).
            cam.GetUniversalAdditionalCameraData().requiresDepthTexture = true;

            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "Sky";
            Destroy(go.GetComponent<Collider>());
            var material = new Material(shader);
            material.SetFloat("_WaterY", World.TopY);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            sky = go.transform;
        }

        void PlaceSky()
        {
            if (sky == null) return;
            Vector3 c = transform.position;
            float distance = Mathf.Max(1f, skyDistance - c.z);
            float halfHeight = distance * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.3f;
            sky.SetPositionAndRotation(new Vector3(c.x, c.y, skyDistance), Quaternion.identity);
            sky.localScale = new Vector3(halfHeight * 2f * Mathf.Max(1f, cam.aspect), halfHeight * 2f, 1f);
        }

        void LateUpdate()
        {
            var gm = GameManager.Instance;
            Vector3 at = gm != null && gm.Player != null ? gm.Player.Position : transform.position;
            float size = gm != null && gm.Player != null ? gm.Player.Size : 1f;

            float wantDark = World.Darkness(at.x, at.y);
            Color wantWater = Color.Lerp(World.WaterTint(at.x), darkWater, wantDark);

            float k = started ? 1f - Mathf.Exp(-2.5f * Time.deltaTime) : 1f;
            started = true;
            darkness = Mathf.Lerp(darkness, wantDark, k);
            water = Color.Lerp(water, wantWater, k);

            RenderSettings.fogColor = water;
            cam.backgroundColor = water;
            RenderSettings.ambientLight = Color.Lerp(brightAmbient, darkAmbient, darkness);
            if (sun != null) sun.intensity = Mathf.Lerp(sunIntensity, 0.08f, darkness);

            lantern.transform.position = at + new Vector3(0f, 0.5f * size, -1.5f - size);
            lantern.range = 16f + 5f * size;
            lantern.intensity = darkness * (18f + 10f * size);

            PlaceSky();
        }
    }
}

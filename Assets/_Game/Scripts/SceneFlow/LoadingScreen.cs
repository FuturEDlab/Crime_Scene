// A black cover over the player's whole view while scenes load.
//
// It belongs to no scene (DontDestroyOnLoad) and centres itself on whichever
// camera is about to render. That keeps the view covered while the main
// menu's XR rig is swapped for the crime scene's rig: each rig's own BNG
// ScreenFader is tied to its camera, so it can't cover that swap.
//
// The cover is a sphere around the head (shader: Resources/LoadingCover),
// not a flat panel in front of the eyes: the headset pose is updated after
// the cover is placed, and a big panel close to the eyes that is even
// slightly tilted gets sliced by the near clip plane (flashing triangles).
// A sphere looks the same from any angle.

using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

public class LoadingScreen : MonoBehaviour
{
    private const string ShaderResource = "LoadingCover";
    // Metres. Well past the rig camera's 0.01 m near clip plane, and big
    // enough that the eyes stay inside it while the head moves a frame ahead.
    private const float Radius = 0.5f;

    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static LoadingScreen instance;

    private Material material;
    private float alpha;
    private Coroutine fade;

    // Fades the view to black over the given seconds (0 = at once).
    public static void Show(float seconds)
    {
        LoadingScreen screen = GetOrCreate();
        if (screen != null)
            screen.FadeTo(1f, seconds);
    }

    // Fades the black away over the given seconds, then removes the cover.
    public static void Hide(float seconds)
    {
        // Not while it's being torn down (quitting / leaving Play mode).
        if (instance != null && instance.isActiveAndEnabled)
            instance.FadeTo(0f, seconds);
    }

    private static LoadingScreen GetOrCreate()
    {
        if (instance != null)
            return instance;

        var shader = Resources.Load<Shader>(ShaderResource);
        if (shader == null || !shader.isSupported)
        {
            Debug.LogError("[LoadingScreen] Resources/LoadingCover shader is missing or unsupported.");
            return null;
        }

        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere); // radius 0.5 at scale 1
        go.name = "Loading Screen";
        // Immediately: for a frame it would push the player around.
        DestroyImmediate(go.GetComponent<Collider>());
        go.transform.localScale = Vector3.one * (Radius * 2f);
        DontDestroyOnLoad(go);

        var renderer = go.GetComponent<MeshRenderer>();
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;

        instance = go.AddComponent<LoadingScreen>();
        instance.material = new Material(shader) { name = "Loading Cover" };
        renderer.sharedMaterial = instance.material;
        instance.SetAlpha(0f);
        return instance;
    }

    private void OnEnable()
    {
        RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
    }

    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
    }

    private void OnDestroy()
    {
        if (instance == this)
            instance = null;
        if (material != null)
            Destroy(material);
    }

    private void LateUpdate()
    {
        Camera cam = Camera.main;
        if (cam != null)
            transform.position = cam.transform.position;
    }

    // Runs before each camera culls and draws, after the headset pose update.
    private void OnBeginCameraRendering(ScriptableRenderContext context, Camera cam)
    {
        if (cam.cameraType == CameraType.Game)
            transform.position = cam.transform.position;
    }

    private void SetAlpha(float value)
    {
        alpha = value;
        material.SetColor(ColorId, new Color(0f, 0f, 0f, value));
    }

    private void FadeTo(float target, float seconds)
    {
        if (fade != null)
            StopCoroutine(fade);
        fade = StartCoroutine(Fade(target, seconds));
    }

    // Unscaled time, so the fade runs the same whatever Time.timeScale is.
    private IEnumerator Fade(float target, float seconds)
    {
        float start = alpha;
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
        {
            SetAlpha(Mathf.Lerp(start, target, t / seconds));
            yield return null;
        }
        SetAlpha(target);
        fade = null;

        if (target <= 0f)
            Destroy(gameObject);
    }
}

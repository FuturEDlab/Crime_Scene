// Loads the crime scene's additive scenes on top of CrimeScene_Main.
//
// CrimeScene_Main only holds global systems (this loader, lighting, the XR rig
// and the tablet). The house shell, every room, the outside and the gameplay
// layer are separate scenes so the modeler and engineers can each own and save
// their own scene without merge conflicts. Every listed scene must be in the
// Build Profiles scene list.
//
// Scenes that are already open (e.g. you opened Main + Kitchen in the editor
// before pressing Play) are skipped, so editing workflows never double-load.
//
// Loading is asynchronous so the headset keeps rendering (no frozen frame).
// While it runs the view is held black by LoadingScreen, physics is paused and
// the player's gravity is off, so nobody falls through a floor that hasn't
// arrived yet. Once everything is in, the light probes are rebuilt once,
// physics resumes, and the view fades in only after the player has landed
// (the rig starts above the floor).
//
// Each stage is logged with a "[SceneLoad]" prefix (adb logcat -s Unity).

using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(-1000)]
public class CrimeSceneLoader : MonoBehaviour
{
    [Tooltip("Scene names (not paths) loaded additively when CrimeScene_Main starts.")]
    [SerializeField] private string[] additiveScenes =
    {
        "CrimeScene_HouseShell",
        "CrimeScene_Outside",
        "CrimeScene_Entryway",
        "CrimeScene_LivingRoom",
        "CrimeScene_Kitchen",
        "CrimeScene_DownstairsHallway",
        "CrimeScene_DownstairsCoatCloset",
        "CrimeScene_UnderStairsCloset",
        "CrimeScene_DownstairsBathroom",
        "CrimeScene_StairsUpstairsHallway",
        "CrimeScene_MainBedroom",
        "CrimeScene_UpstairsWalkInCloset",
        "CrimeScene_Bedroom2",
        "CrimeScene_UpstairsBathroom",
        "CrimeScene_UpstairsCloset",
        "CrimeScene_UpstairsOffice",
        "CrimeScene_Gameplay",
    };

    [Tooltip("Seconds the fade from black takes once every scene is loaded.")]
    [SerializeField] private float revealSeconds = 0.3f;

    // The probe rebuild normally takes a few frames; reveal anyway after this.
    private const float ProbeRebuildTimeout = 2f;
    // Longest wait for the player to land once physics resumes.
    private const float LandingTimeout = 1.5f;
    private const float LandedSpeed = 0.05f;   // m/s, vertical
    private const int LandedSteps = 5;          // physics steps in a row

    public string[] AdditiveScenes => additiveScenes;

    // True while the initial batch is loading: the probe network is rebuilt
    // once at the end instead of once per scene.
    private static bool batchLoading;

    private readonly List<AsyncOperation> loads = new List<AsyncOperation>();
    private readonly List<string> loadNames = new List<string>();

    private bool holding;
    private SimulationMode previousSimulationMode;
    private BNG.ScreenFader fader;
    private bool faderFadedOnSceneLoaded;
    private BNG.PlayerGravity[] gravity;
    private bool[] gravityWasEnabled;

    private void Awake()
    {
        // Main owns lighting/RenderSettings, so it must stay the active scene
        // (the editor may have another open scene marked active).
        Scene main = gameObject.scene;
        if (SceneManager.GetActiveScene() != main)
            SceneManager.SetActiveScene(main);

        SceneManager.sceneLoaded += OnAdditiveSceneLoaded;

        foreach (string sceneName in additiveScenes)
        {
            if (string.IsNullOrEmpty(sceneName) || SceneManager.GetSceneByName(sceneName).isLoaded)
                continue;

            if (!Application.CanStreamedLevelBeLoaded(sceneName))
            {
                Debug.LogError($"[CrimeSceneLoader] Scene \"{sceneName}\" is not in the Build Profiles scene list.");
                continue;
            }

            // Queued scene loads finish in request order, so the house shell
            // (floors) arrives first and the gameplay layer last.
            AsyncOperation load = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Additive);
            if (load != null)
            {
                loads.Add(load);
                loadNames.Add(sceneName);
            }
        }

        if (loads.Count == 0)
            return; // everything was already open: nothing to hide

        // Already black when coming from the menu; covers at once otherwise.
        LoadingScreen.Show(0f);
        Log($"CrimeScene_Main awake, loading {loads.Count} scenes");

        batchLoading = true;
        // Spend up to 50 ms a frame integrating loaded scenes instead of 10 ms:
        // the screen is black, so frame rate doesn't matter until the reveal.
        Application.backgroundLoadingPriority = ThreadPriority.High;
        HoldPlayer();
        StartCoroutine(FinishLoading());
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnAdditiveSceneLoaded;

        // Left mid-load (e.g. Play stopped): don't leave physics paused.
        if (batchLoading)
        {
            batchLoading = false;
            Application.backgroundLoadingPriority = ThreadPriority.Normal;
            LoadingScreen.Hide(0f);
        }
        ReleasePlayer();
    }

    private IEnumerator FinishLoading()
    {
        for (int i = 0; i < loads.Count; i++)
        {
            while (!loads[i].isDone)
            {
                KeepGravityOff();
                yield return null;
            }
            Log($"Loaded {loadNames[i]} ({i + 1}/{loads.Count})");
        }
        loads.Clear();

        batchLoading = false;
        Application.backgroundLoadingPriority = ThreadPriority.Normal;

        // The scenes are baked together (Tools > Crime Scene > Lighting > Bake
        // Crime Scene Lighting); light probes from additively loaded scenes are
        // only used once the probe network is rebuilt. One rebuild covers them
        // all; waiting for it means the player never sees the lighting pop.
        bool probesReady = false;
        System.Action onProbesReady = () => probesReady = true;
        LightProbes.tetrahedralizationCompleted += onProbesReady;
        LightProbes.TetrahedralizeAsync();
        for (float waited = 0f; !probesReady && waited < ProbeRebuildTimeout; waited += Time.unscaledDeltaTime)
        {
            KeepGravityOff();
            yield return null;
        }
        LightProbes.tetrahedralizationCompleted -= onProbesReady;
        Log(probesReady ? "Light probes rebuilt" : "Light probe rebuild timed out");

        // Let the last scene's Start methods run, then resume physics.
        yield return null;
        ReleasePlayer();
        yield return WaitForPlayerToLand();
        Log("Player landed");

        RepairRigFader();
        LoadingScreen.Hide(revealSeconds);
        Log("Fading in");
    }

    // The rig starts above the floor and drops onto it once physics resumes.
    // Wait (still black) until it has stopped moving vertically.
    private IEnumerator WaitForPlayerToLand()
    {
        Rigidbody body = null;
        foreach (BNG.PlayerGravity g in gravity)
        {
            if (g != null && g.TryGetComponent(out body))
                break;
        }

        float deadline = Time.realtimeSinceStartup + LandingTimeout;
        int stillSteps = 0;
        do
        {
            yield return new WaitForFixedUpdate(); // resumes after the physics step
            bool still = body == null || Mathf.Abs(body.linearVelocity.y) < LandedSpeed;
            stillSteps = still ? stillSteps + 1 : 0;
        }
        while (stillSteps < LandedSteps && Time.realtimeSinceStartup < deadline);
    }

    // The rig's ScreenFader (used by teleport fades) builds its black overlay
    // on Camera.main when it wakes up. Coming from the menu that can still be
    // the menu's camera, which is then unloaded and takes the overlay with it.
    // initialize() rebuilds a missing overlay on the right camera; the overlay
    // starts black, so clear it at once (LoadingScreen still covers the view).
    private void RepairRigFader()
    {
        if (fader == null)
            return;

        fader.SendMessage("initialize", SendMessageOptions.DontRequireReceiver);
        StartCoroutine(ClearRigFader(fader.FadeOutSpeed));
    }

    // The fade reads FadeOutSpeed every frame, so keep it fast until it's done.
    private IEnumerator ClearRigFader(float fadeOutSpeed)
    {
        fader.FadeOutSpeed = 1000f;
        fader.SetFadeLevel(0f);
        yield return null;
        yield return null;
        if (fader != null)
            fader.FadeOutSpeed = fadeOutSpeed;
    }

    private static void Log(string message)
    {
        Debug.Log($"[SceneLoad] {Time.realtimeSinceStartup:F2}s {message}");
    }

    // Keeps the screen black and the player in place while scenes stream in.
    // Only this scene's rig is touched (the menu's rig may still exist this frame).
    private void HoldPlayer()
    {
        var faders = new List<BNG.ScreenFader>();
        var gravities = new List<BNG.PlayerGravity>();
        foreach (GameObject root in gameObject.scene.GetRootGameObjects())
        {
            faders.AddRange(root.GetComponentsInChildren<BNG.ScreenFader>(true));
            gravities.AddRange(root.GetComponentsInChildren<BNG.PlayerGravity>(true));
        }

        // The fader starts fully black. Stop it fading in on its own after
        // each scene load (it would show a half-loaded house).
        if (faders.Count > 0)
        {
            fader = faders[0];
            faderFadedOnSceneLoaded = fader.FadeOnSceneLoaded;
            fader.FadeOnSceneLoaded = false;
        }

        // PlayerGravity adds force every FixedUpdate even while physics is
        // paused; that force would all be applied in the first step after.
        gravity = gravities.ToArray();
        gravityWasEnabled = new bool[gravity.Length];
        for (int i = 0; i < gravity.Length; i++)
            gravityWasEnabled[i] = gravity[i].GravityEnabled;
        KeepGravityOff();

        previousSimulationMode = Physics.simulationMode;
        Physics.simulationMode = SimulationMode.Script;
        holding = true;
    }

    private void KeepGravityOff()
    {
        if (gravity == null)
            return;
        foreach (BNG.PlayerGravity g in gravity)
        {
            if (g != null)
                g.GravityEnabled = false;
        }
    }

    private void ReleasePlayer()
    {
        if (!holding)
            return;
        holding = false;

        Physics.simulationMode = previousSimulationMode;

        for (int i = 0; i < gravity.Length; i++)
        {
            if (gravity[i] != null)
                gravity[i].GravityEnabled = gravityWasEnabled[i];
        }

        if (fader != null)
            fader.FadeOnSceneLoaded = faderFadedOnSceneLoaded;
    }

    // Scenes loaded additively later on also need their probes in the network.
    private static void OnAdditiveSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Additive && !batchLoading)
            LightProbes.TetrahedralizeAsync();
    }
}

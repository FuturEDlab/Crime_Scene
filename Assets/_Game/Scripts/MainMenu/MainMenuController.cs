// Main_Menu scene: shows one 2000x2000 panel at a time (Main Menu, Tutorial,
// Controls, Settings) and runs the main menu buttons. Built and wired by
// Tools > Crime Scene > Build Main Menu Scene (MainMenuSceneBuilder).
//
// The crime scene's main scene is read from disk in the background while the
// player is on the menu, so pressing Start only has to fade to black and
// switch scenes. CrimeSceneLoader then streams in the rest behind the black
// screen and fades in.

using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class MainMenuController : MonoBehaviour
{
    [SerializeField] private GameObject mainMenuPanel;
    [SerializeField] private GameObject tutorialPanel;
    [SerializeField] private GameObject controlsPanel;
    [SerializeField] private GameObject settingsPanel;
    [SerializeField] private MainMenuTutorial tutorial;

    [Tooltip("Scene loaded by Start. Must be in the Build Profiles scene list.")]
    [SerializeField] private string crimeSceneName = "CrimeScene_Main";

    [Tooltip("Seconds the fade to black takes after Start is pressed.")]
    [SerializeField] private float fadeToBlackSeconds = 0.25f;

    private AsyncOperation crimeSceneLoad;
    private bool starting;

    private void Start()
    {
        ShowMainMenu();
        PreloadCrimeScene();
    }

    // Loads the scene but holds it at 90% (not yet switched to) until Start.
    private void PreloadCrimeScene()
    {
        if (crimeSceneLoad != null || !Application.CanStreamedLevelBeLoaded(crimeSceneName))
            return; // a missing scene is reported when Start is pressed

        // Low: give the loading only ~2 ms of each frame, so the menu stays smooth.
        Application.backgroundLoadingPriority = ThreadPriority.Low;
        crimeSceneLoad = SceneManager.LoadSceneAsync(crimeSceneName, LoadSceneMode.Single);
        if (crimeSceneLoad != null)
            crimeSceneLoad.allowSceneActivation = false;
    }

    public void ShowMainMenu() => Show(mainMenuPanel);

    public void ShowTutorial()
    {
        if (tutorial != null)
            tutorial.ShowFirstPage();
        Show(tutorialPanel);
    }

    public void ShowControls() => Show(controlsPanel);

    // The Settings panel's own controls aren't wired yet (layout only, #188).
    public void ShowSettings() => Show(settingsPanel);

    public void StartGame()
    {
        if (!Application.CanStreamedLevelBeLoaded(crimeSceneName))
        {
            Debug.LogError($"[MainMenu] Scene \"{crimeSceneName}\" is not in the Build Profiles scene list.");
            return;
        }
        if (starting)
            return; // Start already pressed
        starting = true;
        StartCoroutine(FadeAndSwitchScene());
    }

    private IEnumerator FadeAndSwitchScene()
    {
        Debug.Log($"[SceneLoad] {Time.realtimeSinceStartup:F2}s Start pressed (crime scene preloaded: " +
                  $"{(crimeSceneLoad != null ? crimeSceneLoad.progress * 100f : 0f):F0}%)");
        PreloadCrimeScene();
        // The screen is about to go black: let the load use the whole frame.
        Application.backgroundLoadingPriority = ThreadPriority.High;

        // LoadingScreen, not the rig's ScreenFader: it stays over the view
        // while this scene's rig is replaced by the crime scene's.
        LoadingScreen.Show(fadeToBlackSeconds);
        yield return new WaitForSecondsRealtime(fadeToBlackSeconds);
        yield return null; // show one fully black frame before the switch

        Debug.Log($"[SceneLoad] {Time.realtimeSinceStartup:F2}s Faded to black, switching to {crimeSceneName}");
        if (crimeSceneLoad != null)
            crimeSceneLoad.allowSceneActivation = true;
        else
            SceneManager.LoadScene(crimeSceneName); // fallback
    }

    public void ExitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void Show(GameObject panel)
    {
        SetActive(mainMenuPanel, panel == mainMenuPanel);
        SetActive(tutorialPanel, panel == tutorialPanel);
        SetActive(controlsPanel, panel == controlsPanel);
        SetActive(settingsPanel, panel == settingsPanel);
    }

    private static void SetActive(GameObject go, bool active)
    {
        if (go != null && go.activeSelf != active)
            go.SetActive(active);
    }
}

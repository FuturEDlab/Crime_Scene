using BNG;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public class TabletRecallInScene : MonoBehaviour
{
    public static TabletRecallInScene Instance { get; private set; }
    public InputAction ToggleAction => toggleAction.action;
    public bool SuppressRecall { get; set; }

    [Header("References")]
    [SerializeField] private Transform headCamera;
    [SerializeField] private GameObject tabletRoot;
    [SerializeField] private InputActionProperty toggleAction;

    [Header("Placement")]
    [SerializeField, Min(0.08f)] private float forwardDistance = 0.4f;
    [SerializeField] private Vector3 rotationOffsetEuler = new Vector3(0f, -90f, 0f);

    private GameObject cachedRoot;
    private Rigidbody tabletBody;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        // Tablet_manager also embeds a recall listener under the screen. If it
        // wins Awake ordering, it must stay active even when the tablet is hidden.
        if (transform.parent != null)
        {
            var manager = GetComponentInParent<TabletPersist>();
            if (manager != null)
                tabletRoot = manager.gameObject;
            transform.SetParent(null);
        }

        DontDestroyOnLoad(gameObject);
        SceneManager.sceneLoaded += OnSceneLoaded;
        RefreshTabletCache();
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            Instance = null;
        }
    }

    private void Start()
    {
        RebindReferences();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        RebindReferences();
    }

    private void RebindReferences()
    {
        Camera main = Camera.main;
        if (main != null)
        {
            headCamera = main.transform;

            // Keep enough depth precision to avoid screen/UI z-fighting.
            if (main.nearClipPlane < 0.05f)
                main.nearClipPlane = 0.05f;
        }

        RefreshTabletCache();
    }

    private void RefreshTabletCache()
    {
        if (TabletPersist.Instance != null)
            tabletRoot = TabletPersist.Instance.gameObject;

        // BNG can temporarily parent the physical Tablet to a hand. Keep the
        // original body reference through those grabs and additive scene loads.
        if (tabletRoot != cachedRoot || tabletBody == null)
        {
            cachedRoot = tabletRoot;
            tabletBody = tabletRoot != null ? tabletRoot.GetComponentInChildren<Rigidbody>(true) : null;
        }
    }

    private void OnEnable()
    {
        if (Instance != this || ToggleAction == null)
            return;

        ToggleAction.performed += OnTogglePerformed;
        ToggleAction.Enable();
    }

    private void OnDisable()
    {
        if (Instance != this || ToggleAction == null)
            return;

        ToggleAction.performed -= OnTogglePerformed;
        ToggleAction.Disable();
    }

    private void OnTogglePerformed(InputAction.CallbackContext ctx)
    {
        if (!SuppressRecall)
            RecallNow();
    }

    private void RecallNow()
    {
        if (headCamera == null || !headCamera.gameObject.activeInHierarchy)
            RebindReferences();
        else
            RefreshTabletCache();

        if (tabletRoot == null || headCamera == null || tabletBody == null)
            return;

        tabletRoot.SetActive(true);
        tabletBody.gameObject.SetActive(true);
        ReleaseTablet();
        if (!tabletBody.transform.IsChildOf(tabletRoot.transform))
            tabletBody.transform.SetParent(tabletRoot.transform);

        // The screen faces local -X. Apply its correction in headset space,
        // which remains well-defined even when looking straight up or down.
        Quaternion rotation = headCamera.rotation * Quaternion.Euler(rotationOffsetEuler);
        Vector3 position = headCamera.position + headCamera.forward * GetClearDistance(rotation);

        if (!tabletBody.isKinematic)
        {
            tabletBody.linearVelocity = Vector3.zero;
            tabletBody.angularVelocity = Vector3.zero;
        }

        tabletBody.transform.SetPositionAndRotation(position, rotation);
        Physics.SyncTransforms();
    }

    private void ReleaseTablet()
    {
        if (!tabletBody.TryGetComponent(out Grabbable tablet))
            return;

        if (tablet.RemoteGrabbing)
        {
            // Clear both ends of the pull and require a fresh grip so BNG
            // cannot immediately start pulling the tablet back on Update.
            Grabber hand = tablet.FlyingToGrabber;
            if (hand != null && hand.RemoteGrabbingGrabbable == tablet && !hand.HoldingItem)
            {
                hand.FreshGrip = false;
                hand.TryRelease();
            }
            else
                tablet.ResetGrabbing();
        }

        if (tablet.BeingHeld)
        {
            Grabber hand = tablet.GetPrimaryGrabber();
            if (hand != null)
                hand.FreshGrip = false;
            tablet.DropItem(resetVelocity: false, resetParent: true);
        }
    }

    private float GetClearDistance(Quaternion rotation)
    {
        // Sweep the tablet's oriented grab box, padded for the slightly wider
        // bezel. Ignore the tablet itself without disabling its colliders.
        Vector3 halfExtents = new Vector3(0.012f, 0.2f, 0.12f);
        if (tabletBody.TryGetComponent(out BoxCollider box))
            halfExtents = Vector3.Scale(box.size, box.transform.lossyScale) * 0.5f;

        float distance = forwardDistance;
        Physics.SyncTransforms();
        foreach (RaycastHit hit in Physics.BoxCastAll(headCamera.position, halfExtents + Vector3.one * 0.015f,
                     headCamera.forward, rotation, forwardDistance, ~0, QueryTriggerInteraction.Ignore))
        {
            // The rig's head collider is a sibling of the player controller,
            // and physics hands can unparent themselves from the rig entirely.
            if (hit.rigidbody == tabletBody || hit.transform.root == headCamera.root ||
                hit.collider.GetComponentInParent<HandPhysics>() != null)
                continue;

            // An initial overlap has no reliable impact point. A nearby side
            // wall or object behind the head would pull the tablet to our face.
            if (hit.distance <= 0f)
                continue;

            // Keep the screen in front of the rig's 5 cm near clip plane.
            distance = Mathf.Min(distance, Mathf.Max(0.08f, hit.distance));
        }

        return distance;
    }
}

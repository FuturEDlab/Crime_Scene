#if UNITY_INCLUDE_TESTS
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class TabletRecallTests
{
    const string PrefabFolder = "Assets/_Game/Prefabs/Tablet/";
    // Unity skips SendMessage on EditMode objects. Invoke the same input handler directly.
    static readonly MethodInfo RecallNow = typeof(TabletRecallInScene)
        .GetMethod("RecallNow", BindingFlags.Instance | BindingFlags.NonPublic);

    GameObject manager;
    TabletRecallInScene recall;
    Rigidbody tablet;
    Transform head;
    BoxCollider wall;

    [SetUp]
    public void SetUp()
    {
        manager = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabFolder + "Tablet_manager.prefab"));
        tablet = manager.GetComponentInChildren<Rigidbody>();
        recall = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabFolder + "TabletRecall.prefab"))
            .GetComponent<TabletRecallInScene>();
        head = new GameObject("Head").transform;
        head.position = new Vector3(20f, 50f, -20f);

        // CrimeScene_Main supplies these two scene references.
        using var settings = new SerializedObject(recall);
        settings.FindProperty("headCamera").objectReferenceValue = head;
        settings.FindProperty("tabletRoot").objectReferenceValue = manager;
        settings.ApplyModifiedPropertiesWithoutUndo();
    }

    [TearDown]
    public void TearDown()
    {
        if (wall) Object.DestroyImmediate(wall.gameObject);
        if (head) Object.DestroyImmediate(head.gameObject);
        if (recall) Object.DestroyImmediate(recall.gameObject);
        if (tablet && !tablet.transform.IsChildOf(manager.transform)) Object.DestroyImmediate(tablet.gameObject);
        Object.DestroyImmediate(manager);
    }

    [TestCase(0f, 0f, 0f)]
    [TestCase(-35f, 117f, 12f)]
    [TestCase(60f, -90f, -10f)]
    [TestCase(-90f, 20f, 0f)]
    [TestCase(90f, 160f, 0f)]
    public void DisplacedTabletReturnsToCurrentView(float pitch, float yaw, float roll)
    {
        head.rotation = Quaternion.Euler(pitch, yaw, roll);
        tablet.transform.SetLocalPositionAndRotation(new Vector3(2f, -1f, 3f), Quaternion.Euler(80f, 45f, 30f));

        RecallNow.Invoke(recall, null);

        AssertCentered();
        Assert.That(tablet.isKinematic, Is.True);
        Assert.That(tablet.GetComponent<Collider>().enabled, Is.True);
    }

    [Test]
    public void RepeatedRecallIgnoresTabletAndUsesNewHeadPose()
    {
        RecallNow.Invoke(recall, null);
        RecallNow.Invoke(recall, null);
        AssertCentered();

        head.position += new Vector3(5f, -1f, 2f);
        head.rotation = Quaternion.Euler(20f, 160f, 0f);
        RecallNow.Invoke(recall, null);
        AssertCentered();
    }

    [Test]
    public void RecallFindsTheSameTabletAfterReparenting()
    {
        RecallNow.Invoke(recall, null);
        // BNG can move the body out of the persistent manager while grabbed.
        tablet.transform.SetParent(null);
        tablet.transform.position += Vector3.right;
        manager.SetActive(false);

        RecallNow.Invoke(recall, null);

        Assert.That(tablet.transform.parent, Is.EqualTo(manager.transform));
        Assert.That(tablet.gameObject.activeInHierarchy, Is.True);
        AssertCentered();
    }

    void PlaceWall(float distance)
    {
        wall = new GameObject("Wall").AddComponent<BoxCollider>();
        wall.size = new Vector3(2f, 2f, 0.02f);
        wall.transform.position = head.position + head.forward * distance;
        Physics.SyncTransforms();
    }

    [Test]
    public void InitialOverlapBehindHeadDoesNotShortenRecall()
    {
        // The wall overlaps the starting box but leaves the view unobstructed.
        PlaceWall(-0.02f);
        RecallNow.Invoke(recall, null);
        AssertCentered();
    }

    [Test]
    public void NearbyWallShortensDistanceWithoutShiftingTabletSideways()
    {
        PlaceWall(0.28f);
        RecallNow.Invoke(recall, null);

        var offset = tablet.transform.position - head.position;
        Assert.That(Vector3.Dot(offset.normalized, head.forward), Is.GreaterThan(0.9999f));
        Assert.That(tablet.GetComponent<Collider>().bounds.max.z, Is.LessThan(wall.bounds.min.z));
    }

    void AssertCentered()
    {
        Vector3 expected = head.position + head.forward * 0.4f;
        Assert.That(Vector3.Distance(tablet.transform.position, expected), Is.LessThan(0.001f));
        var screen = tablet.transform.Find("iPad_Screen_UI");
        Assert.That(Quaternion.Angle(screen.rotation, head.rotation), Is.LessThan(0.1f));
    }
}
#endif

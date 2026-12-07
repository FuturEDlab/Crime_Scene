// Splits ExtraHouse2's driveway out of the shared "Driveway" mesh in
// CrimeScene_Outside and fits it to ExtraHouse2 after the house was made 35%
// bigger.
//
// Run it from  Tools > Crime Scene > Split And Fit ExtraHouse2 Driveway  (Edit
// mode, with CrimeScene_Outside loaded).
//
// The Driveway.fbx model holds every driveway of the street as loose pieces of
// one mesh, so one piece can't be scaled on its own. The tool:
//   - saves two new mesh assets in Assets/_Game/Art/Environment/Generated:
//       Driveway_Others      the original mesh minus ExtraHouse2's piece
//                            (every other driveway keeps the exact same
//                            vertices, so nothing else moves);
//       Driveway_ExtraHouse2 just ExtraHouse2's piece, pivoted at the middle of
//                            its street end and aligned with the house;
//   - points the existing Driveway object at Driveway_Others;
//   - adds a "Driveway_ExtraHouse2" object next to it (same material, layer,
//     static flags and shadow settings) and scales/moves it so it is 35% wider,
//     stays centred on the bigger garage door, keeps its street end where it
//     was and ends at the garage again.
// Driveway.fbx itself is not changed. Only CrimeScene_Outside is modified and
// saved. Ctrl+Z undoes it (the generated mesh assets stay on disk).
//
// Afterwards the new driveway is an ordinary object: tweak its Scale X (width)
// or Scale Z (length, from the street end) and Position by hand if needed.

using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static class ExtraHouse2DrivewayTool
{
    const string ScenePath = "Assets/_Game/Scenes/Production/CrimeScene/CrimeScene_Outside.unity";
    const string DrivewayModelPath = "Assets/_Game/Art/Environment/Driveway.fbx";
    const string MeshFolderParent = "Assets/_Game/Art/Environment";
    const string MeshFolder = MeshFolderParent + "/Generated";
    const string OthersMeshPath = MeshFolder + "/Driveway_Others.asset";
    const string PieceMeshPath = MeshFolder + "/Driveway_ExtraHouse2.asset";

    const string HouseName = "ExtraHouse2";
    const string DrivewayName = "Driveway";
    const string PieceName = "Driveway_ExtraHouse2";

    // ExtraHouse2's garage door, in the house model's own space (as Unity
    // imports ExtraHouse2.fbx): left/right edge and the front face.
    const float GarageMinX = 0.1810f;
    const float GarageMaxX = 1.8860f;
    const float GarageFrontZ = 2.9340f;

    // The house's scale before it was made bigger; its driveway was fitted to it.
    static readonly Vector3 OldHouseScale = new Vector3(2.5397162f, 2.6064141f, 2.6064141f);
    const float Grow = 1.35f;

    [MenuItem("Tools/Crime Scene/Split And Fit ExtraHouse2 Driveway")]
    static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Fail("Leave Play mode first.");
            return;
        }

        Scene scene = SceneManager.GetSceneByPath(ScenePath);
        if (!scene.IsValid() || !scene.isLoaded)
        {
            Fail("Open CrimeScene_Outside (additively is fine) and run this again.");
            return;
        }

        Transform house = FindUnique(scene, HouseName);
        Transform driveway = FindUnique(scene, DrivewayName);
        if (house == null || driveway == null) return;

        if (FindAll(scene, PieceName).Count > 0)
        {
            Fail($"'{PieceName}' already exists in CrimeScene_Outside: the driveway was already split.");
            return;
        }

        Vector3 newScale = house.localScale;
        if (Mathf.Abs(newScale.x - OldHouseScale.x * Grow) > 0.01f ||
            Mathf.Abs(newScale.z - OldHouseScale.z * Grow) > 0.01f)
        {
            Fail($"ExtraHouse2's scale is {newScale}, not the 35%-bigger scale this tool expects " +
                 $"({OldHouseScale * Grow}). If you didn't reload CrimeScene_Outside after it changed " +
                 "on disk, reload it first (and don't save the old version over it).");
            return;
        }

        MeshFilter filter = driveway.GetComponent<MeshFilter>();
        MeshRenderer renderer = driveway.GetComponent<MeshRenderer>();
        if (filter == null || renderer == null || filter.sharedMesh == null)
        {
            Fail("The Driveway object has no MeshFilter/MeshRenderer with a mesh.");
            return;
        }
        Mesh source = filter.sharedMesh;
        if (AssetDatabase.GetAssetPath(source) != DrivewayModelPath)
        {
            Fail($"The Driveway object uses '{AssetDatabase.GetAssetPath(source)}', not Driveway.fbx: " +
                 "it looks like it was already split.");
            return;
        }

        Vector3[] vertices = source.vertices;
        if (vertices.Length == 0)
        {
            Fail("Couldn't read the Driveway mesh (enable Read/Write on Driveway.fbx and try again).");
            return;
        }

        // ---- Find the loose piece that belongs to ExtraHouse2 ----------------------
        int[][] subTriangles = Enumerable.Range(0, source.subMeshCount)
            .Select(s => source.GetTriangles(s)).ToArray();
        int[] piece = ConnectedPieces(vertices, subTriangles, out int pieceCount);

        Matrix4x4 meshToWorld = driveway.localToWorldMatrix;
        Matrix4x4 parentToWorld = house.parent != null ? house.parent.localToWorldMatrix : Matrix4x4.identity;
        Matrix4x4 oldHouseToWorld = parentToWorld * Matrix4x4.TRS(house.localPosition, house.localRotation, OldHouseScale);

        // A point 3 m in front of the old garage door: the driveway's middle.
        Vector3 oldGarageFront = oldHouseToWorld.MultiplyPoint3x4(
            new Vector3((GarageMinX + GarageMaxX) * 0.5f, 0f, GarageFrontZ));
        Vector3 front = house.rotation * Vector3.forward;
        Vector3 probe = oldGarageFront + front * 3f;

        var centres = new Vector3[pieceCount];
        var counts = new int[pieceCount];
        for (int i = 0; i < vertices.Length; i++)
        {
            centres[piece[i]] += meshToWorld.MultiplyPoint3x4(vertices[i]);
            counts[piece[i]]++;
        }
        int target = -1;
        float best = float.MaxValue;
        for (int p = 0; p < pieceCount; p++)
        {
            Vector3 c = centres[p] / counts[p];
            float d = new Vector2(c.x - probe.x, c.z - probe.z).magnitude;
            if (d < best) { best = d; target = p; }
        }
        if (target < 0 || best > 2.5f)
        {
            Fail($"Couldn't find ExtraHouse2's driveway piece (closest piece is {best:0.00} m away from where it should be).");
            return;
        }

        // ---- Build the two meshes --------------------------------------------------
        Mesh others = BuildOthers(source, subTriangles, piece, target);

        // The piece, in a frame aligned with the house, pivoted at its street end.
        Quaternion frame = house.rotation;
        Quaternion toFrame = Quaternion.Inverse(frame);
        Vector3 origin = house.position;

        var used = new SortedSet<int>();
        foreach (int[] tris in subTriangles)
            foreach (int v in tris)
                if (piece[v] == target) used.Add(v);

        float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
        foreach (int v in used)
        {
            Vector3 h = toFrame * (meshToWorld.MultiplyPoint3x4(vertices[v]) - origin);
            minX = Mathf.Min(minX, h.x); maxX = Mathf.Max(maxX, h.x);
            minZ = Mathf.Min(minZ, h.z); maxZ = Mathf.Max(maxZ, h.z);
        }
        // In this frame +Z points from the house towards the street.
        float centreX = (minX + maxX) * 0.5f;
        float streetZ = maxZ;
        float houseZ = minZ;
        Vector3 pivotInFrame = new Vector3(centreX, 0f, streetZ);

        Mesh pieceMesh = BuildPiece(source, subTriangles, piece, target, used, v =>
        {
            Vector3 h = toFrame * (meshToWorld.MultiplyPoint3x4(v) - origin);
            return h - pivotInFrame;
        }, n => toFrame * meshToWorld.inverse.transpose.MultiplyVector(n));

        // ---- Fit it to the bigger garage --------------------------------------------
        float oldGarageCentre = OldHouseScale.x * (GarageMinX + GarageMaxX) * 0.5f;
        float newGarageCentre = newScale.x * (GarageMinX + GarageMaxX) * 0.5f;
        float oldGarageFrontZ = OldHouseScale.z * GarageFrontZ;
        float newGarageFrontZ = newScale.z * GarageFrontZ;

        float newCentreX = newGarageCentre + (centreX - oldGarageCentre) * Grow;
        float newHouseZ = newGarageFrontZ + (houseZ - oldGarageFrontZ);
        float oldLength = streetZ - houseZ;
        float newLength = streetZ - newHouseZ;
        if (newLength < 0.5f)
        {
            Fail($"The bigger house now reaches past the driveway's street end (length would be {newLength:0.00} m). " +
                 "Move ExtraHouse2 back first.");
            return;
        }

        // ---- Apply ---------------------------------------------------------------------
        if (!AssetDatabase.IsValidFolder(MeshFolder))
            AssetDatabase.CreateFolder(MeshFolderParent, "Generated");
        others.name = "Driveway_Others";
        pieceMesh.name = "Driveway_ExtraHouse2";
        AssetDatabase.DeleteAsset(OthersMeshPath);
        AssetDatabase.DeleteAsset(PieceMeshPath);
        AssetDatabase.CreateAsset(others, OthersMeshPath);
        AssetDatabase.CreateAsset(pieceMesh, PieceMeshPath);
        AssetDatabase.SaveAssets();

        Undo.SetCurrentGroupName("Split And Fit ExtraHouse2 Driveway");
        int group = Undo.GetCurrentGroup();

        Undo.RecordObject(filter, "Split driveway");
        filter.sharedMesh = others;
        PrefabUtility.RecordPrefabInstancePropertyModifications(filter);

        var go = new GameObject(PieceName);
        SceneManager.MoveGameObjectToScene(go, scene);
        Undo.RegisterCreatedObjectUndo(go, "Split driveway");
        go.transform.SetParent(driveway.parent, false);
        go.transform.SetSiblingIndex(driveway.GetSiblingIndex() + 1);
        go.transform.position = origin + frame * new Vector3(newCentreX, 0f, streetZ);
        go.transform.rotation = frame;
        go.transform.localScale = new Vector3(Grow, 1f, newLength / oldLength);
        go.layer = driveway.gameObject.layer;
        go.tag = driveway.gameObject.tag;
        GameObjectUtility.SetStaticEditorFlags(go, GameObjectUtility.GetStaticEditorFlags(driveway.gameObject));

        go.AddComponent<MeshFilter>().sharedMesh = pieceMesh;
        var newRenderer = go.AddComponent<MeshRenderer>();
        newRenderer.sharedMaterials = renderer.sharedMaterials;
        newRenderer.shadowCastingMode = renderer.shadowCastingMode;
        newRenderer.receiveShadows = renderer.receiveShadows;
        newRenderer.lightProbeUsage = renderer.lightProbeUsage;
        newRenderer.reflectionProbeUsage = renderer.reflectionProbeUsage;
        newRenderer.motionVectorGenerationMode = renderer.motionVectorGenerationMode;
        newRenderer.renderingLayerMask = renderer.renderingLayerMask;

        Undo.CollapseUndoOperations(group);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        Selection.activeGameObject = go;
        EditorGUIUtility.PingObject(go);
        Debug.Log($"[ExtraHouse2DrivewayTool] Split piece {target} of {pieceCount} ({used.Count} vertices) out of the Driveway mesh. " +
                  $"New driveway: width x{Grow}, length {oldLength:0.00} m -> {newLength:0.00} m, " +
                  $"position {go.transform.position}. Saved CrimeScene_Outside.", go);
    }

    // Groups vertices into loose pieces: connected by triangles, or sharing a
    // position (the importer splits vertices along UV/normal seams).
    static int[] ConnectedPieces(Vector3[] vertices, int[][] subTriangles, out int count)
    {
        int n = vertices.Length;
        var parent = new int[n];
        for (int i = 0; i < n; i++) parent[i] = i;

        int Root(int a)
        {
            while (parent[a] != a) { parent[a] = parent[parent[a]]; a = parent[a]; }
            return a;
        }
        void Join(int a, int b) { parent[Root(a)] = Root(b); }

        foreach (int[] tris in subTriangles)
            for (int t = 0; t < tris.Length; t += 3)
            {
                Join(tris[t], tris[t + 1]);
                Join(tris[t], tris[t + 2]);
            }

        // Exact match only: the Driveway object is scaled ~460x, so even a tiny
        // tolerance would fuse pieces that merely touch (like the driveway and
        // the front walkway next to it). Seam duplicates have identical positions.
        var byPosition = new Dictionary<Vector3, int>();
        for (int i = 0; i < n; i++)
        {
            Vector3 key = vertices[i];
            if (byPosition.TryGetValue(key, out int other)) Join(i, other);
            else byPosition[key] = i;
        }

        var ids = new Dictionary<int, int>();
        var result = new int[n];
        for (int i = 0; i < n; i++)
        {
            int r = Root(i);
            if (!ids.TryGetValue(r, out int id)) { id = ids.Count; ids[r] = id; }
            result[i] = id;
        }
        count = ids.Count;
        return result;
    }

    // Same vertex data as the source, without the triangles of one piece.
    static Mesh BuildOthers(Mesh source, int[][] subTriangles, int[] piece, int target)
    {
        var mesh = new Mesh { indexFormat = source.indexFormat };
        mesh.vertices = source.vertices;
        CopyAttributes(source, mesh, null);
        mesh.subMeshCount = subTriangles.Length;
        for (int s = 0; s < subTriangles.Length; s++)
        {
            var kept = new List<int>();
            int[] tris = subTriangles[s];
            for (int t = 0; t < tris.Length; t += 3)
                if (piece[tris[t]] != target)
                {
                    kept.Add(tris[t]); kept.Add(tris[t + 1]); kept.Add(tris[t + 2]);
                }
            mesh.SetTriangles(kept, s);
        }
        mesh.RecalculateBounds();
        return mesh;
    }

    // Only the vertices of one piece, moved into the piece's own space.
    static Mesh BuildPiece(Mesh source, int[][] subTriangles, int[] piece, int target, SortedSet<int> used,
        System.Func<Vector3, Vector3> movePoint, System.Func<Vector3, Vector3> moveNormal)
    {
        int[] order = used.ToArray();
        var remap = new Dictionary<int, int>();
        for (int i = 0; i < order.Length; i++) remap[order[i]] = i;

        Vector3[] srcVerts = source.vertices;
        var mesh = new Mesh();
        mesh.vertices = order.Select(v => movePoint(srcVerts[v])).ToArray();
        CopyAttributes(source, mesh, order);

        Vector3[] srcNormals = source.normals;
        if (srcNormals.Length == srcVerts.Length)
            mesh.normals = order.Select(v => moveNormal(srcNormals[v]).normalized).ToArray();

        mesh.subMeshCount = subTriangles.Length;
        for (int s = 0; s < subTriangles.Length; s++)
        {
            var kept = new List<int>();
            int[] tris = subTriangles[s];
            for (int t = 0; t < tris.Length; t += 3)
                if (piece[tris[t]] == target)
                {
                    kept.Add(remap[tris[t]]); kept.Add(remap[tris[t + 1]]); kept.Add(remap[tris[t + 2]]);
                }
            mesh.SetTriangles(kept, s);
        }
        mesh.RecalculateBounds();
        if (source.tangents.Length == srcVerts.Length) mesh.RecalculateTangents();
        return mesh;
    }

    // Copies UVs and colours (and, for an unmoved mesh, normals and tangents).
    // order == null copies everything as is; otherwise only those vertices.
    static void CopyAttributes(Mesh source, Mesh mesh, int[] order)
    {
        int n = source.vertexCount;
        T[] Pick<T>(T[] all) => order == null ? all : order.Select(i => all[i]).ToArray();
        List<T> PickList<T>(List<T> all) => order == null ? all : order.Select(i => all[i]).ToList();

        if (order == null)
        {
            if (source.normals.Length == n) mesh.normals = source.normals;
            if (source.tangents.Length == n) mesh.tangents = source.tangents;
        }
        if (source.colors32.Length == n) mesh.colors32 = Pick(source.colors32);

        for (int c = 0; c < 8; c++)
        {
            var attr = VertexAttribute.TexCoord0 + c;
            if (!source.HasVertexAttribute(attr)) continue;
            switch (source.GetVertexAttributeDimension(attr))
            {
                case 2: { var l = new List<Vector2>(); source.GetUVs(c, l); mesh.SetUVs(c, PickList(l)); break; }
                case 3: { var l = new List<Vector3>(); source.GetUVs(c, l); mesh.SetUVs(c, PickList(l)); break; }
                default: { var l = new List<Vector4>(); source.GetUVs(c, l); mesh.SetUVs(c, PickList(l)); break; }
            }
        }
    }

    static Transform FindUnique(Scene scene, string name)
    {
        List<Transform> found = FindAll(scene, name);
        if (found.Count == 1) return found[0];
        Fail(found.Count == 0
            ? $"No object named '{name}' in CrimeScene_Outside."
            : $"{found.Count} objects are named '{name}' in CrimeScene_Outside; expected one.");
        return null;
    }

    static List<Transform> FindAll(Scene scene, string name) =>
        scene.GetRootGameObjects()
            .SelectMany(r => r.GetComponentsInChildren<Transform>(true))
            .Where(t => t.name == name)
            .ToList();

    static void Fail(string message)
    {
        Debug.LogError("[ExtraHouse2DrivewayTool] " + message);
        EditorUtility.DisplayDialog("Split And Fit ExtraHouse2 Driveway", message, "OK");
    }
}

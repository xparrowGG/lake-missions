using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Builds the whole prototype: textures, materials, terrain, props, prefabs and the 3 scenes.
// Menu: Lake Game > Build Everything. Safe to run again (it overwrites generated assets).
public static class LakeGameBuilder
{
    const string Art = "Assets/Art";
    const string Tex = Art + "/Textures";
    const string Mat = Art + "/Materials";
    const string Mesh_ = Art + "/Meshes";
    const string Pref = "Assets/Prefabs";
    const string ScenesDir = "Assets/Scenes";

    public const string BoatModel = "Assets/assets/Boat/Boat.fbx";
    public const string BoatTexture = "Assets/assets/Boat/Vedette2B_Diffuse.png";
    public const string PlaneModel = "Assets/assets/Viper_High_Poly.fbx";

    // Model orientation fixes (degrees around Y) so the nose points +Z.
    public static float BoatYaw = 90f;
    public static float PlaneYaw = 0f;

    // World layout
    const float LakeHalfWidth = 30f, LakeStartZ = -10f, LakeEndZ = 225f;
    const float GroundY = 2f, RunwayY = 1.9f, LakeBedY = -4f;
    const float TerrainX = -150f, TerrainZ = -130f, TerrainBaseY = -6f;
    static readonly Vector3 TerrainSize = new Vector3(300, 90, 440);

    static Dictionary<string, Material> mats = new Dictionary<string, Material>();

    [MenuItem("Lake Game/Build Everything")]
    public static void BuildAll()
    {
        EnsureFolders();
        BuildTexturesAndMaterials();
        var env = BuildEnvironmentPrefab();
        var boat = BuildPlayerBoatPrefab();
        var plane = BuildPlayerPlanePrefab();
        var npc = BuildNpcBoatPrefab();
        var traffic = BuildLakeTrafficPrefab(npc);
        var finish = BuildFinishLinePrefab();
        var rings = BuildRingsPrefab();
        BuildScenes(env, boat, plane, traffic, finish, rings);
        AssetDatabase.SaveAssets();
        Debug.Log("Lake Game: build finished.");
    }

    // ---------------------------------------------------------------- folders
    static void EnsureFolders()
    {
        foreach (var p in new[] { Art, Tex, Mat, Mesh_, Pref, ScenesDir })
            if (!AssetDatabase.IsValidFolder(p))
            {
                var parent = Path.GetDirectoryName(p).Replace('\\', '/');
                AssetDatabase.CreateFolder(parent, Path.GetFileName(p));
            }
    }

    // ---------------------------------------------------------------- noise helpers
    static float Fbm(float x, float y, int oct = 5)
    {
        float s = 0, a = 0.5f, f = 1;
        for (int i = 0; i < oct; i++) { s += a * Mathf.PerlinNoise(x * f + 31.7f * i, y * f + 17.3f * i); f *= 2; a *= 0.5f; }
        return s;
    }

    // Tileable fbm over a size x size texture with given base frequency (cells per tile).
    static float TileFbm(int px, int py, int size, float cells, int oct = 5)
    {
        float u = (float)px / size, v = (float)py / size;
        float x = u * cells, y = v * cells;
        float a = Fbm(x, y, oct), b = Fbm(x - cells, y, oct), c = Fbm(x, y - cells, oct), d = Fbm(x - cells, y - cells, oct);
        return Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, d, u), v);
    }

    static Texture2D SaveTex(string name, int size, System.Func<int, int, Color> f, bool normal = false)
    {
        var t = new Texture2D(size, size, TextureFormat.RGBA32, false);
        for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) t.SetPixel(x, y, f(x, y));
        t.Apply();
        string path = Tex + "/" + name + ".png";
        File.WriteAllBytes(path, t.EncodeToPNG());
        Object.DestroyImmediate(t);
        AssetDatabase.ImportAsset(path);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.wrapMode = TextureWrapMode.Repeat;
        imp.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        imp.mipmapEnabled = true;
        imp.anisoLevel = 4;
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static Color Mix(Color a, Color b, float t) => Color.Lerp(a, b, Mathf.Clamp01(t));

    // ---------------------------------------------------------------- textures + materials
    static Texture2D grassT, rockT, snowT, sandT, waterN, checkerT, asphaltT, woodT;

    static void BuildTexturesAndMaterials()
    {
        const int S = 512;
        grassT = SaveTex("T_Grass", S, (x, y) =>
        {
            float n = TileFbm(x, y, S, 8), m = TileFbm(x, y, S, 32, 3);
            return Mix(Mix(new Color(0.22f, 0.42f, 0.14f), new Color(0.36f, 0.55f, 0.2f), n * 1.4f - 0.2f), new Color(0.45f, 0.6f, 0.25f), (m - 0.55f) * 3f);
        });
        rockT = SaveTex("T_Rock", S, (x, y) =>
        {
            float n = TileFbm(x, y, S, 6), m = TileFbm(x, y, S, 24, 4);
            float g = 0.38f + (n - 0.5f) * 0.5f + (m - 0.5f) * 0.25f;
            return new Color(g, g * 0.97f, g * 0.93f);
        });
        snowT = SaveTex("T_Snow", S, (x, y) =>
        {
            float n = TileFbm(x, y, S, 10, 4);
            float g = 0.88f + (n - 0.5f) * 0.15f;
            return new Color(g * 0.97f, g * 0.99f, g);
        });
        sandT = SaveTex("T_Sand", S, (x, y) =>
        {
            float n = TileFbm(x, y, S, 16, 4);
            return Mix(new Color(0.62f, 0.55f, 0.4f), new Color(0.75f, 0.68f, 0.5f), n * 1.5f - 0.25f);
        });
        asphaltT = SaveTex("T_Asphalt", 256, (x, y) =>
        {
            float n = TileFbm(x, y, 256, 32, 3);
            float g = 0.2f + (n - 0.5f) * 0.12f;
            return new Color(g, g, g * 1.02f);
        });
        woodT = SaveTex("T_Wood", 256, (x, y) =>
        {
            float n = TileFbm(x, y, 256, 4, 3);
            float grain = Mathf.Sin((x / 256f * 40f) + n * 12f) * 0.5f + 0.5f;
            return Mix(new Color(0.36f, 0.24f, 0.13f), new Color(0.5f, 0.35f, 0.2f), grain);
        });
        checkerT = SaveTex("T_Checker", 256, (x, y) => ((x / 32 + y / 32) % 2 == 0) ? Color.white : new Color(0.05f, 0.05f, 0.05f));
        // Water normal map from tileable height
        waterN = SaveTex("T_WaterNormal", S, (x, y) =>
        {
            float h(int ix, int iy) => TileFbm((ix + S) % S, (iy + S) % S, S, 6, 4);
            float dx = (h(x + 1, y) - h(x - 1, y)) * 6f, dy = (h(x, y + 1) - h(x, y - 1)) * 6f;
            Vector3 n = new Vector3(-dx, -dy, 1).normalized;
            return new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1);
        }, true);

        mats.Clear();
        var water = MakeMat("M_Water", new Color(0.1f, 0.42f, 0.5f, 0.82f), 0.95f, 0f, null, Vector2.one, transparent: true);
        water.SetTexture("_BumpMap", waterN); water.SetTextureScale("_BumpMap", new Vector2(14, 48));
        water.SetFloat("_BumpScale", 0.6f); water.EnableKeyword("_NORMALMAP");
        MakeMat("M_Runway", Color.white, 0.25f, 0f, asphaltT, new Vector2(3, 18));
        MakeMat("M_Paint", new Color(0.95f, 0.95f, 0.92f), 0.3f);
        MakeMat("M_Grass", Color.white, 0.1f, 0f, grassT, new Vector2(4, 4));
        MakeMat("M_Rock", new Color(0.75f, 0.73f, 0.7f), 0.15f, 0f, rockT, new Vector2(2, 2));
        MakeMat("M_Wood", Color.white, 0.2f, 0f, woodT, Vector2.one);
        MakeMat("M_Trunk", new Color(0.35f, 0.24f, 0.15f), 0.1f);
        MakeMat("M_Pine", new Color(0.13f, 0.32f, 0.17f), 0.1f);
        MakeMat("M_PineLight", new Color(0.24f, 0.45f, 0.2f), 0.1f);
        MakeMat("M_BuoyRed", new Color(0.85f, 0.12f, 0.1f), 0.6f);
        MakeMat("M_BuoyWhite", new Color(0.95f, 0.95f, 0.95f), 0.6f);
        MakeMat("M_BuoyYellow", new Color(1f, 0.75f, 0.1f), 0.6f);
        MakeMat("M_Log", new Color(0.4f, 0.28f, 0.18f), 0.15f, 0f, woodT, new Vector2(1, 3));
        MakeMat("M_Pole", new Color(0.9f, 0.9f, 0.9f), 0.5f, 0.6f);
        MakeMat("M_Checker", Color.white, 0.2f, 0f, checkerT, new Vector2(8, 1));
        MakeMat("M_Cloud", new Color(1f, 1f, 1f, 0.85f), 0.0f, 0f, null, Vector2.one, transparent: true);
        MakeMat("M_Hangar", new Color(0.55f, 0.6f, 0.65f), 0.4f, 0.5f);
        MakeMat("M_HangarRoof", new Color(0.7f, 0.25f, 0.18f), 0.3f);
        MakeMat("M_Windsock", new Color(1f, 0.45f, 0.1f), 0.3f);
        var ring = MakeMat("M_Ring", new Color(0.95f, 0.45f, 0.1f), 0.7f, 0.2f);
        ring.EnableKeyword("_EMISSION"); ring.SetColor("_EmissionColor", Color.black);
        ring.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;

        var boatTex = AssetDatabase.LoadAssetAtPath<Texture2D>(BoatTexture);
        MakeMat("M_BoatHull", Color.white, 0.55f, 0f, boatTex, Vector2.one);
        MakeMat("M_BoatHull_Red", new Color(1f, 0.55f, 0.5f), 0.55f, 0f, boatTex, Vector2.one);
        MakeMat("M_BoatHull_Blue", new Color(0.55f, 0.7f, 1f), 0.55f, 0f, boatTex, Vector2.one);
        MakeMat("M_BoatHull_Yellow", new Color(1f, 0.9f, 0.45f), 0.55f, 0f, boatTex, Vector2.one);
        MakeMat("M_Glass", new Color(0.25f, 0.35f, 0.45f, 0.45f), 0.95f, 0f, null, Vector2.one, transparent: true);
        MakeMat("M_PlaneBody", new Color(0.78f, 0.8f, 0.83f), 0.65f, 0.55f);
        MakeMat("M_PlaneDark", new Color(0.22f, 0.24f, 0.27f), 0.5f, 0.4f);
        MakeMat("M_PlaneAccent", new Color(0.8f, 0.15f, 0.12f), 0.6f, 0.3f);
        MakeMat("M_Tire", new Color(0.07f, 0.07f, 0.07f), 0.25f);
        MakeMat("M_Thruster", new Color(0.12f, 0.12f, 0.13f), 0.7f, 0.9f);

        // Terrain layers
        MakeLayer("TL_Grass", grassT, 8);
        MakeLayer("TL_Rock", rockT, 10);
        MakeLayer("TL_Snow", snowT, 12);
        MakeLayer("TL_Sand", sandT, 6);
    }

    static Material MakeMat(string name, Color c, float smooth = 0.3f, float metal = 0f, Texture tex = null, Vector2 tile = default, bool transparent = false)
    {
        string path = Mat + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
        m.shader = Shader.Find("Universal Render Pipeline/Lit");
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Smoothness", smooth);
        m.SetFloat("_Metallic", metal);
        m.SetTexture("_BaseMap", tex);
        if (tile != default) m.SetTextureScale("_BaseMap", tile);
        if (transparent)
        {
            m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
        }
        EditorUtility.SetDirty(m);
        mats[name] = m;
        return m;
    }

    static Material M(string name) => mats[name];

    static Dictionary<string, TerrainLayer> layers = new Dictionary<string, TerrainLayer>();
    static void MakeLayer(string name, Texture2D t, float tile)
    {
        string path = Art + "/" + name + ".terrainlayer";
        var l = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
        if (!l) { l = new TerrainLayer(); AssetDatabase.CreateAsset(l, path); }
        l.diffuseTexture = t; l.tileSize = new Vector2(tile, tile); l.smoothness = 0.05f;
        EditorUtility.SetDirty(l);
        layers[name] = l;
    }

    // ---------------------------------------------------------------- procedural meshes
    static Mesh SaveMesh(Mesh m, string name)
    {
        string path = Mesh_ + "/" + name + ".asset";
        var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (old) { old.Clear(); EditorUtility.CopySerialized(m, old); return old; }
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static Mesh Torus(float R, float r, int seg = 48, int side = 16)
    {
        var v = new List<Vector3>(); var t = new List<int>();
        for (int i = 0; i <= seg; i++)
        {
            float a = i * Mathf.PI * 2 / seg;
            Vector3 c = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * R;
            for (int j = 0; j <= side; j++)
            {
                float b = j * Mathf.PI * 2 / side;
                Vector3 n = Mathf.Cos(b) * new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) + Mathf.Sin(b) * Vector3.forward;
                v.Add(c + n * r);
            }
        }
        for (int i = 0; i < seg; i++) for (int j = 0; j < side; j++)
            {
                int a0 = i * (side + 1) + j, a1 = a0 + side + 1;
                t.AddRange(new[] { a0, a1, a0 + 1, a1, a1 + 1, a0 + 1 });
            }
        var m = new Mesh { name = "Torus" }; m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    static Mesh Cone(int seg = 9)
    {
        var v = new List<Vector3>(); var t = new List<int>();
        for (int i = 0; i < seg; i++)
        {
            float a0 = i * Mathf.PI * 2 / seg, a1 = (i + 1) * Mathf.PI * 2 / seg;
            Vector3 p0 = new Vector3(Mathf.Cos(a0) * 0.5f, 0, Mathf.Sin(a0) * 0.5f), p1 = new Vector3(Mathf.Cos(a1) * 0.5f, 0, Mathf.Sin(a1) * 0.5f);
            int b = v.Count; v.Add(p0); v.Add(Vector3.up); v.Add(p1); t.AddRange(new[] { b, b + 1, b + 2 });
            b = v.Count; v.Add(p0); v.Add(p1); v.Add(Vector3.zero); t.AddRange(new[] { b, b + 1, b + 2 });
        }
        var m = new Mesh { name = "Cone" }; m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    static Mesh RockMesh(int seed)
    {
        var tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        var src = tmp.GetComponent<MeshFilter>().sharedMesh;
        Object.DestroyImmediate(tmp);
        var v = src.vertices;
        for (int i = 0; i < v.Length; i++)
        {
            Vector3 p = v[i];
            float n = Fbm(p.x * 2.3f + seed * 7.1f, p.y * 2.3f + p.z * 1.7f + seed * 3.3f, 3);
            v[i] = p * (0.7f + n * 0.7f);
            v[i].y *= 0.65f;
        }
        // Flat shading for a faceted low-poly look
        var tris = src.triangles;
        var fv = new Vector3[tris.Length]; var ft = new int[tris.Length];
        for (int i = 0; i < tris.Length; i++) { fv[i] = v[tris[i]]; ft[i] = i; }
        var m = new Mesh { name = "Rock" + seed }; m.vertices = fv; m.triangles = ft; m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    // ---------------------------------------------------------------- terrain
    static float Smooth(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }

    public static float HeightAt(float x, float z)
    {
        float ax = Mathf.Abs(x);
        float dLake = Mathf.Max(ax - LakeHalfWidth, Mathf.Max(LakeStartZ - z, z - LakeEndZ));
        float flat = Mathf.Lerp(LakeBedY, GroundY, Smooth(-7f, 1.5f, dLake));
        // runway pad stays perfectly flat
        bool runway = ax < 16f && z < LakeStartZ - 4f && z > -112f;
        float bumps = (Fbm(x * 0.05f, z * 0.05f, 3) - 0.5f) * 1.6f * Smooth(2f, 8f, dLake);
        float side = Smooth(0, 40, ax - 40f);
        float far = Smooth(0, 35, z - (LakeEndZ + 4f));
        float back = Smooth(0, 25, -z - 112f);
        float m = Mathf.Max(side, Mathf.Max(far, back));
        float ridge = Fbm(x * 0.012f + 5f, z * 0.012f + 9f, 5);
        float peaks = 1f - Mathf.Abs(Fbm(x * 0.02f, z * 0.02f, 3) * 2f - 1f);
        float mountain = m * (10f + 62f * Mathf.Pow(ridge, 1.6f) * (0.6f + 0.6f * peaks));
        if (runway) return RunwayY - 0.02f;
        return flat + bumps + mountain;
    }

    static GameObject BuildTerrain(Transform parent)
    {
        string path = Art + "/LakeTerrainData.asset";
        var data = AssetDatabase.LoadAssetAtPath<TerrainData>(path);
        if (!data) { data = new TerrainData(); AssetDatabase.CreateAsset(data, path); }
        data.heightmapResolution = 257;
        data.size = TerrainSize;
        int res = data.heightmapResolution;
        var h = new float[res, res];
        for (int iz = 0; iz < res; iz++) for (int ix = 0; ix < res; ix++)
            {
                float x = TerrainX + ix / (float)(res - 1) * TerrainSize.x;
                float z = TerrainZ + iz / (float)(res - 1) * TerrainSize.z;
                h[iz, ix] = Mathf.Clamp01((HeightAt(x, z) - TerrainBaseY) / TerrainSize.y);
            }
        data.SetHeights(0, 0, h);

        data.terrainLayers = new[] { layers["TL_Grass"], layers["TL_Rock"], layers["TL_Snow"], layers["TL_Sand"] };
        data.alphamapResolution = 256;
        int ar = data.alphamapResolution;
        var a = new float[ar, ar, 4];
        for (int iz = 0; iz < ar; iz++) for (int ix = 0; ix < ar; ix++)
            {
                float nx = ix / (float)(ar - 1), nz = iz / (float)(ar - 1);
                float x = TerrainX + nx * TerrainSize.x, z = TerrainZ + nz * TerrainSize.z;
                float y = data.GetInterpolatedHeight(nx, nz) + TerrainBaseY;
                float steep = data.GetSteepness(nx, nz);
                float noise = Fbm(x * 0.08f, z * 0.08f, 3);
                float sand = 1f - Smooth(0.6f, 1.5f, y + (noise - 0.5f) * 0.6f);
                float snow = Smooth(40f, 50f, y + (noise - 0.5f) * 8f) * (1f - Smooth(40f, 55f, steep));
                float rock = Mathf.Max(Smooth(33f, 46f, steep + (noise - 0.5f) * 10f), Smooth(30f, 42f, y) * 0.6f) * (1f - snow);
                float grass = Mathf.Max(0, 1f - sand - rock - snow);
                float sum = grass + rock + snow + sand + 1e-5f;
                a[iz, ix, 0] = grass / sum; a[iz, ix, 1] = rock / sum; a[iz, ix, 2] = snow / sum; a[iz, ix, 3] = sand / sum;
            }
        data.SetAlphamaps(0, 0, a);
        EditorUtility.SetDirty(data);

        var go = Terrain.CreateTerrainGameObject(data);
        go.name = "Terrain";
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(TerrainX, TerrainBaseY, TerrainZ);
        var terr = go.GetComponent<Terrain>();
        var tm = AssetDatabase.LoadAssetAtPath<Material>(Mat + "/M_Terrain.mat");
        if (!tm) { tm = new Material(Shader.Find("Universal Render Pipeline/Terrain/Lit")); AssetDatabase.CreateAsset(tm, Mat + "/M_Terrain.mat"); }
        terr.materialTemplate = tm;
        terr.basemapDistance = 400; terr.heightmapPixelError = 3;
        return go;
    }

    // ---------------------------------------------------------------- small helpers
    static GameObject Prim(PrimitiveType t, string name, Transform parent, Vector3 pos, Vector3 scale, Material m, bool collider = true, Vector3 euler = default)
    {
        var g = GameObject.CreatePrimitive(t);
        g.name = name;
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos; g.transform.localScale = scale; g.transform.localEulerAngles = euler;
        g.GetComponent<Renderer>().sharedMaterial = m;
        if (!collider) Object.DestroyImmediate(g.GetComponent<Collider>());
        return g;
    }

    static GameObject MeshObj(string name, Transform parent, Mesh mesh, Material m, Vector3 pos, Vector3 scale, Vector3 euler = default)
    {
        var g = new GameObject(name);
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos; g.transform.localScale = scale; g.transform.localEulerAngles = euler;
        g.AddComponent<MeshFilter>().sharedMesh = mesh;
        g.AddComponent<MeshRenderer>().sharedMaterial = m;
        return g;
    }

    static GameObject SavePrefab(GameObject g, string name)
    {
        var p = PrefabUtility.SaveAsPrefabAsset(g, Pref + "/" + name + ".prefab");
        Object.DestroyImmediate(g);
        return p;
    }

    static Bounds RenderBounds(GameObject g)
    {
        var rs = g.GetComponentsInChildren<Renderer>();
        var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    // Places a model under 'holder', turned by yaw, scaled so its length (Z) = length, centred, bottom at bottomY.
    public static GameObject FitModel(GameObject modelAsset, Transform holder, float yaw, float length, float bottomY)
    {
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset);
        inst.transform.SetParent(holder, false);
        inst.transform.localRotation = Quaternion.Euler(0, yaw, 0) * modelAsset.transform.localRotation;
        inst.transform.localPosition = Vector3.zero;
        inst.transform.localScale = Vector3.one;
        var b = RenderBounds(inst);
        float s = length / Mathf.Max(0.0001f, b.size.z);
        inst.transform.localScale = Vector3.one * s;
        b = RenderBounds(inst);
        inst.transform.position += new Vector3(holder.position.x - b.center.x, holder.position.y + bottomY - b.min.y, holder.position.z - b.center.z);
        foreach (var c in inst.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
        return inst;
    }

    // ---------------------------------------------------------------- environment
    static GameObject BuildEnvironmentPrefab()
    {
        var root = new GameObject("Env_Lake");
        BuildTerrain(root.transform);

        // Water (visual only, no collider)
        var water = Prim(PrimitiveType.Plane, "Water", root.transform, new Vector3(0, 0, 108), new Vector3(9, 1, 27), M("M_Water"), false);
        water.AddComponent<WaterScroll>();
        water.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

        // Landing field
        var field = new GameObject("LandingField"); field.transform.SetParent(root.transform, false);
        var runway = Prim(PrimitiveType.Cube, "Runway", field.transform, new Vector3(0, RunwayY - 0.1f, -64), new Vector3(14, 0.2f, 92), M("M_Runway"));
        runway.AddComponent<SafeSurface>();
        for (int i = 0; i < 14; i++)
            Prim(PrimitiveType.Cube, "CenterStripe", field.transform, new Vector3(0, RunwayY + 0.005f, -106 + i * 6.2f), new Vector3(0.5f, 0.02f, 3.2f), M("M_Paint"), false);
        foreach (float sx in new[] { -6.4f, 6.4f })
            Prim(PrimitiveType.Cube, "EdgeLine", field.transform, new Vector3(sx, RunwayY + 0.005f, -64), new Vector3(0.3f, 0.02f, 91), M("M_Paint"), false);
        for (int i = 0; i < 6; i++)
            Prim(PrimitiveType.Cube, "Threshold", field.transform, new Vector3(-4.5f + i * 1.8f, RunwayY + 0.005f, -106f), new Vector3(1f, 0.02f, 5f), M("M_Paint"), false);
        // Hangar + windsock
        var hangar = new GameObject("Hangar"); hangar.transform.SetParent(field.transform, false); hangar.transform.localPosition = new Vector3(22, GroundY, -84);
        Prim(PrimitiveType.Cube, "Walls", hangar.transform, new Vector3(0, 3, 0), new Vector3(14, 6, 18), M("M_Hangar"));
        Prim(PrimitiveType.Cylinder, "Roof", hangar.transform, new Vector3(0, 6, 0), new Vector3(14, 9, 14), M("M_HangarRoof"), true, new Vector3(90, 0, 0)).transform.localScale = new Vector3(14, 9.1f, 4f);
        var sock = new GameObject("Windsock"); sock.transform.SetParent(field.transform, false); sock.transform.localPosition = new Vector3(-12, GroundY, -40);
        Prim(PrimitiveType.Cylinder, "Pole", sock.transform, new Vector3(0, 3, 0), new Vector3(0.15f, 3, 0.15f), M("M_Pole"));
        Prim(PrimitiveType.Cylinder, "Sock", sock.transform, new Vector3(0.9f, 5.7f, 0), new Vector3(0.6f, 0.9f, 0.6f), M("M_Windsock"), false, new Vector3(0, 0, 80));

        // Dock at the boat start
        var dock = new GameObject("Dock"); dock.transform.SetParent(root.transform, false); dock.transform.localPosition = new Vector3(-10, 0, -2);
        var deck = Prim(PrimitiveType.Cube, "Deck", dock.transform, new Vector3(0, 0.6f, 0), new Vector3(4, 0.25f, 16), M("M_Wood"));
        deck.AddComponent<SafeSurface>();
        for (int i = 0; i < 4; i++) foreach (float sx in new[] { -1.8f, 1.8f })
                Prim(PrimitiveType.Cylinder, "Post", dock.transform, new Vector3(sx, -0.6f, -7 + i * 4.6f), new Vector3(0.3f, 1.4f, 0.3f), M("M_Trunk"), false);

        // Trees
        var treeRoot = new GameObject("Trees"); treeRoot.transform.SetParent(root.transform, false);
        var cone = SaveMesh(Cone(), "Cone");
        var rnd = new System.Random(7);
        int placed = 0, tries = 0;
        while (placed < 170 && tries < 6000)
        {
            tries++;
            float x = (float)(rnd.NextDouble() * 260 - 130), z = (float)(rnd.NextDouble() * 330 - 115);
            float y = HeightAt(x, z);
            if (y < 2.6f || y > 34f) continue;
            if (Mathf.Abs(x) < 18 && z < 0 && z > -115) continue;                  // runway corridor
            if (Mathf.Abs(x) > 8 && Mathf.Abs(x - 22) < 11 && Mathf.Abs(z + 84) < 13) continue; // hangar
            float slope = Mathf.Abs(HeightAt(x + 1, z) - HeightAt(x - 1, z)) + Mathf.Abs(HeightAt(x, z + 1) - HeightAt(x, z - 1));
            if (slope > 2.2f) continue;
            float s = 0.8f + (float)rnd.NextDouble() * 0.9f;
            var t = new GameObject("Pine"); t.transform.SetParent(treeRoot.transform, false);
            t.transform.localPosition = new Vector3(x, y - 0.2f, z); t.transform.localScale = Vector3.one * s;
            t.transform.localEulerAngles = new Vector3(0, (float)rnd.NextDouble() * 360, 0);
            Prim(PrimitiveType.Cylinder, "Trunk", t.transform, new Vector3(0, 1, 0), new Vector3(0.45f, 1, 0.45f), M("M_Trunk"), false);
            var foliage = rnd.NextDouble() > 0.5 ? M("M_Pine") : M("M_PineLight");
            MeshObj("Leaves1", t.transform, cone, foliage, new Vector3(0, 1.4f, 0), new Vector3(3.2f, 3.6f, 3.2f));
            MeshObj("Leaves2", t.transform, cone, foliage, new Vector3(0, 3.2f, 0), new Vector3(2.4f, 3f, 2.4f));
            MeshObj("Leaves3", t.transform, cone, foliage, new Vector3(0, 4.8f, 0), new Vector3(1.5f, 2.2f, 1.5f));
            var cc = t.AddComponent<CapsuleCollider>(); cc.center = new Vector3(0, 3.2f, 0); cc.height = 6.5f; cc.radius = 1.1f;
            placed++;
        }

        // Shore rocks
        var rocks = new GameObject("ShoreRocks"); rocks.transform.SetParent(root.transform, false);
        var rockMeshes = new Mesh[4];
        for (int i = 0; i < 4; i++) rockMeshes[i] = SaveMesh(RockMesh(i + 1), "Rock" + (i + 1));
        for (int i = 0; i < 26; i++)
        {
            float side = i % 2 == 0 ? -1 : 1;
            float z = LakeStartZ + 10 + (float)rnd.NextDouble() * (LakeEndZ - LakeStartZ - 20);
            float x = side * (LakeHalfWidth + 1f + (float)rnd.NextDouble() * 4f);
            float s = 1.5f + (float)rnd.NextDouble() * 2.5f;
            var r = MeshObj("Rock", rocks.transform, rockMeshes[i % 4], M("M_Rock"), new Vector3(x, HeightAt(x, z) - 0.3f, z), new Vector3(s, s, s), new Vector3(0, (float)rnd.NextDouble() * 360, 0));
            r.AddComponent<MeshCollider>();
        }

        // Clouds
        var clouds = new GameObject("Clouds"); clouds.transform.SetParent(root.transform, false);
        for (int i = 0; i < 9; i++)
        {
            var c = new GameObject("Cloud"); c.transform.SetParent(clouds.transform, false);
            c.transform.localPosition = new Vector3((float)rnd.NextDouble() * 280 - 140, 95 + (float)rnd.NextDouble() * 25, (float)rnd.NextDouble() * 340 - 110);
            for (int k = 0; k < 4; k++)
            {
                var p = Prim(PrimitiveType.Sphere, "Puff", c.transform, new Vector3(k * 6 - 9, (float)rnd.NextDouble() * 2, (float)rnd.NextDouble() * 6 - 3), new Vector3(12, 5, 9) * (0.7f + (float)rnd.NextDouble() * 0.6f), M("M_Cloud"), false);
                p.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        // Invisible bounds + ceiling
        var bounds = new GameObject("Bounds"); bounds.transform.SetParent(root.transform, false);
        void Wall(string n, Vector3 p, Vector3 s) { var w = new GameObject(n); w.transform.SetParent(bounds.transform, false); w.transform.localPosition = p; w.AddComponent<BoxCollider>().size = s; }
        Wall("Ceiling", new Vector3(0, 82, 90), new Vector3(300, 2, 440));
        Wall("WallLeft", new Vector3(-150, 40, 90), new Vector3(2, 100, 440));
        Wall("WallRight", new Vector3(150, 40, 90), new Vector3(2, 100, 440));
        Wall("WallBack", new Vector3(0, 40, -130), new Vector3(300, 100, 2));
        Wall("WallFront", new Vector3(0, 40, 300), new Vector3(300, 100, 2));

        return SavePrefab(root, "Env_Lake");
    }

    // ---------------------------------------------------------------- player boat
    static void SwapMaterials(GameObject g, string hull)
    {
        foreach (var r in g.GetComponentsInChildren<Renderer>())
        {
            var arr = r.sharedMaterials;
            for (int i = 0; i < arr.Length; i++)
            {
                string n = arr[i] ? arr[i].name.ToLower() : "";
                arr[i] = n.Contains("glass") ? M("M_Glass") : M(hull);
            }
            r.sharedMaterials = arr;
        }
    }

    static GameObject BuildPlayerBoatPrefab()
    {
        var root = new GameObject("PlayerBoat");
        var visual = new GameObject("Visual"); visual.transform.SetParent(root.transform, false);
        var model = FitModel(AssetDatabase.LoadAssetAtPath<GameObject>(BoatModel), visual.transform, BoatYaw, 7f, -0.45f);
        SwapMaterials(model, "M_BoatHull");
        var b = RenderBounds(model);
        var col = root.AddComponent<BoxCollider>();
        col.center = new Vector3(0, 0.4f, 0); col.size = new Vector3(b.size.x * 0.9f, 1.6f, b.size.z * 0.95f);
        var rb = root.AddComponent<Rigidbody>(); rb.mass = 800; rb.useGravity = false;
        root.AddComponent<BoatController>().visual = visual.transform;
        root.AddComponent<CrashDetector>();
        return SavePrefab(root, "PlayerBoat");
    }

    static GameObject BuildNpcBoatPrefab()
    {
        var root = new GameObject("NPCBoat");
        var visual = new GameObject("Visual"); visual.transform.SetParent(root.transform, false);
        var model = FitModel(AssetDatabase.LoadAssetAtPath<GameObject>(BoatModel), visual.transform, BoatYaw, 7.5f, -0.45f);
        SwapMaterials(model, "M_BoatHull_Red");
        var b = RenderBounds(model);
        var col = root.AddComponent<BoxCollider>();
        col.center = new Vector3(0, 0.5f, 0); col.size = new Vector3(b.size.x * 0.9f, 2f, b.size.z * 0.95f);
        root.AddComponent<Rigidbody>().isKinematic = true;
        root.AddComponent<NPCBoatMover>().visual = visual.transform;
        return SavePrefab(root, "NPCBoat");
    }

    // ---------------------------------------------------------------- player plane
    static GameObject BuildPlayerPlanePrefab()
    {
        var root = new GameObject("PlayerPlane");
        var visual = new GameObject("Visual"); visual.transform.SetParent(root.transform, false);
        const float G = 0.9f, WR = 0.32f;   // gear height, wheel radius
        var model = FitModel(AssetDatabase.LoadAssetAtPath<GameObject>(PlaneModel), visual.transform, PlaneYaw, 6.5f, G);
        foreach (var r in model.GetComponentsInChildren<Renderer>())
        {
            var arr = r.sharedMaterials;
            for (int i = 0; i < arr.Length; i++)
            {
                string n = arr[i] ? arr[i].name.ToLower() : "";
                arr[i] = n.Contains("glass") ? M("M_Glass") : n == "main" ? M("M_PlaneBody") : n.Contains("standardsurface3") ? M("M_Thruster") : M("M_PlaneDark");
            }
            r.sharedMaterials = arr;
        }
        var b = RenderBounds(model);

        // Landing gear: nose wheel + two main wheels on struts. Folds up once airborne.
        var gear = new GameObject("LandingGear"); gear.transform.SetParent(visual.transform, false);
        gear.transform.localPosition = new Vector3(0, G + 0.05f, 0);
        var wheels = new List<Transform>();
        foreach (var wp in new[] { new Vector3(0, 0, b.size.z * 0.28f), new Vector3(-b.size.x * 0.17f, 0, -b.size.z * 0.08f), new Vector3(b.size.x * 0.17f, 0, -b.size.z * 0.08f) })
        {
            float len = G + 0.05f - WR;
            Prim(PrimitiveType.Cylinder, "Strut", gear.transform, wp + new Vector3(0, -len / 2f, 0), new Vector3(0.09f, len / 2f, 0.09f), M("M_Pole"), false);
            Prim(PrimitiveType.Cube, "Axle", gear.transform, wp + new Vector3(0, -len, 0), new Vector3(0.32f, 0.07f, 0.07f), M("M_Pole"), false);
            var w = Prim(PrimitiveType.Cylinder, "Wheel", gear.transform, wp + new Vector3(0, -len, 0), new Vector3(WR * 2f, 0.11f, WR * 2f), M("M_Tire"), false, new Vector3(0, 0, 90));
            Prim(PrimitiveType.Cylinder, "Hub", w.transform, Vector3.zero, new Vector3(0.5f, 1.15f, 0.5f), M("M_Pole"), false);
            wheels.Add(w.transform);
        }

        var body = root.AddComponent<BoxCollider>();
        body.center = new Vector3(0, G + b.size.y * 0.45f, 0); body.size = new Vector3(Mathf.Min(1.4f, b.size.x), b.size.y * 0.8f, b.size.z * 0.95f);
        var wing = root.AddComponent<BoxCollider>();
        wing.center = new Vector3(0, G + b.size.y * 0.35f, -b.size.z * 0.1f); wing.size = new Vector3(b.size.x * 0.9f, 0.25f, b.size.z * 0.35f);
        var gearCol = root.AddComponent<BoxCollider>();
        gearCol.center = new Vector3(0, (G + 0.1f) / 2f, b.size.z * 0.1f); gearCol.size = new Vector3(b.size.x * 0.4f, G + 0.1f, b.size.z * 0.45f);
        var rb = root.AddComponent<Rigidbody>(); rb.mass = 1200; rb.useGravity = false;
        var ac = root.AddComponent<AircraftController>();
        ac.visual = visual.transform; ac.landingGear = gear.transform; ac.wheels = wheels.ToArray(); ac.wheelRadius = WR;
        root.AddComponent<CrashDetector>();
        return SavePrefab(root, "PlayerPlane");
    }

    // ---------------------------------------------------------------- lake traffic (NPC boats + obstacles)
    static GameObject Buoy(Transform parent, Vector3 pos, string top)
    {
        var g = new GameObject("Buoy"); g.transform.SetParent(parent, false); g.transform.localPosition = pos;
        var vis = new GameObject("Visual"); vis.transform.SetParent(g.transform, false);
        Prim(PrimitiveType.Cylinder, "Base", vis.transform, new Vector3(0, 0.2f, 0), new Vector3(1.3f, 0.5f, 1.3f), M("M_BuoyWhite"), false);
        Prim(PrimitiveType.Cylinder, "Body", vis.transform, new Vector3(0, 1.1f, 0), new Vector3(0.8f, 0.6f, 0.8f), M(top), false);
        Prim(PrimitiveType.Sphere, "Top", vis.transform, new Vector3(0, 1.9f, 0), new Vector3(0.6f, 0.6f, 0.6f), M(top), false);
        vis.AddComponent<Bobbing>();
        var c = g.AddComponent<CapsuleCollider>(); c.center = new Vector3(0, 1, 0); c.height = 3; c.radius = 0.75f;
        return g;
    }

    static GameObject BuildLakeTrafficPrefab(GameObject npc)
    {
        var root = new GameObject("LakeTraffic");
        void Npc(Vector3 p, Vector3 off, float spd, string hull)
        {
            var n = (GameObject)PrefabUtility.InstantiatePrefab(npc, root.transform);
            n.transform.localPosition = p;
            var m = n.GetComponent<NPCBoatMover>(); m.offset = off; m.speed = spd;
            SwapMaterials(n.transform.Find("Visual").gameObject, hull);
        }
        Npc(new Vector3(-16, 0, 78), new Vector3(32, 0, 0), 4f, "M_BoatHull_Red");
        Npc(new Vector3(16, 0, 100), new Vector3(-32, 0, 0), 5f, "M_BoatHull_Blue");
        Npc(new Vector3(-18, 0, 132), new Vector3(36, 0, 0), 2.5f, "M_BoatHull_Yellow");

        Buoy(root.transform, new Vector3(-6, 0, 25), "M_BuoyRed");
        Buoy(root.transform, new Vector3(9, 0, 36), "M_BuoyYellow");
        Buoy(root.transform, new Vector3(0.5f, 0, 58), "M_BuoyRed");
        Buoy(root.transform, new Vector3(-11, 0, 118), "M_BuoyYellow");
        Buoy(root.transform, new Vector3(11, 0, 142), "M_BuoyRed");

        var rockMesh = AssetDatabase.LoadAssetAtPath<Mesh>(Mesh_ + "/Rock2.asset");
        var r1 = MeshObj("Rock", root.transform, rockMesh, M("M_Rock"), new Vector3(13, -0.6f, 68), new Vector3(4.5f, 4f, 4.5f)); r1.AddComponent<MeshCollider>();
        var r2 = MeshObj("Rock", root.transform, AssetDatabase.LoadAssetAtPath<Mesh>(Mesh_ + "/Rock3.asset"), M("M_Rock"), new Vector3(-3, -0.6f, 96), new Vector3(4.5f, 4f, 4.5f)); r2.AddComponent<MeshCollider>();

        var log = new GameObject("FloatingLog"); log.transform.SetParent(root.transform, false); log.transform.localPosition = new Vector3(15, 0, 45);
        var lv = Prim(PrimitiveType.Cylinder, "Visual", log.transform, new Vector3(0, 0.1f, 0), new Vector3(0.9f, 3.5f, 0.9f), M("M_Log"), false, new Vector3(0, 30, 90));
        lv.AddComponent<Bobbing>().tilt = 2f;
        var lc = log.AddComponent<CapsuleCollider>(); lc.direction = 0; lc.height = 7.5f; lc.radius = 0.6f; lc.center = new Vector3(0, 0.3f, 0);
        log.transform.localEulerAngles = new Vector3(0, -30, 0);

        return SavePrefab(root, "LakeTraffic");
    }

    // ---------------------------------------------------------------- finish line
    static GameObject BuildFinishLinePrefab()
    {
        var root = new GameObject("FinishLine");
        foreach (float sx in new[] { -22f, 22f })
            Prim(PrimitiveType.Cylinder, "Pole", root.transform, new Vector3(sx, 4, 0), new Vector3(0.5f, 6, 0.5f), M("M_Pole"));
        var banner = Prim(PrimitiveType.Cube, "Banner", root.transform, new Vector3(0, 9, 0), new Vector3(44, 2.2f, 0.2f), M("M_Checker"), false);
        var line = Prim(PrimitiveType.Cube, "WaterLine", root.transform, new Vector3(0, 0.02f, 0), new Vector3(44, 0.05f, 1.2f), M("M_Checker"), false);
        var trig = root.AddComponent<BoxCollider>(); trig.isTrigger = true; trig.center = new Vector3(0, 2, 0); trig.size = new Vector3(60, 8, 3);
        root.AddComponent<FinishLine>();
        return SavePrefab(root, "FinishLine");
    }

    // ---------------------------------------------------------------- rings
    static GameObject BuildRingsPrefab()
    {
        var torus = SaveMesh(Torus(6f, 0.7f), "Torus");
        var root = new GameObject("Rings");
        var specs = new[] { new Vector4(0, 13, 40, 0), new Vector4(-10, 22, 90, 0), new Vector4(10, 18, 140, 0), new Vector4(0, 28, 190, 1) };
        for (int i = 0; i < specs.Length; i++)
        {
            var s = specs[i];
            var g = new GameObject("Ring_" + (i + 1)); g.transform.SetParent(root.transform, false);
            g.transform.localPosition = new Vector3(s.x, s.y, s.z);
            float scale = s.w > 0 ? 1.15f : 1f;
            var frame = MeshObj("Frame", g.transform, torus, M("M_Ring"), Vector3.zero, Vector3.one * scale);
            frame.AddComponent<MeshCollider>().sharedMesh = torus;
            var trig = g.AddComponent<SphereCollider>(); trig.isTrigger = true; trig.radius = 4.8f * scale;
            var ring = g.AddComponent<Ring>(); ring.ringIndex = i; ring.isFinalRing = s.w > 0; ring.frame = frame.GetComponent<Renderer>();
        }
        return SavePrefab(root, "Rings");
    }

    // ---------------------------------------------------------------- scenes
    static GameObject Inst(GameObject prefab, Transform parent = null)
    {
        var g = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        if (parent) g.transform.SetParent(parent, false);
        return g;
    }

    static VolumeProfile GetProfile()
    {
        string path = Art + "/PostFX.asset";
        var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if (p) return p;
        p = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(p, path);
        var bloom = p.Add<Bloom>(true); bloom.intensity.Override(0.5f); bloom.threshold.Override(1.0f);
        var tone = p.Add<Tonemapping>(true); tone.mode.Override(TonemappingMode.Neutral);
        var ca = p.Add<ColorAdjustments>(true); ca.saturation.Override(12f); ca.contrast.Override(8f); ca.postExposure.Override(0.15f);
        var vig = p.Add<Vignette>(true); vig.intensity.Override(0.22f);
        foreach (var c in p.components) AssetDatabase.AddObjectToAsset(c, p);
        EditorUtility.SetDirty(p);
        return p;
    }

    static Material GetSky()
    {
        string path = Mat + "/M_Sky.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m) { m = new Material(Shader.Find("Skybox/Procedural")); AssetDatabase.CreateAsset(m, path); }
        m.SetFloat("_SunSize", 0.035f); m.SetFloat("_AtmosphereThickness", 0.9f);
        m.SetColor("_SkyTint", new Color(0.45f, 0.58f, 0.8f)); m.SetColor("_GroundColor", new Color(0.62f, 0.72f, 0.8f));
        m.SetFloat("_Exposure", 1.25f);
        return m;
    }

    static (Camera, FollowCamera, GameManager) Common(GameObject env)
    {
        Inst(env);
        var lightGo = new GameObject("Sun");
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Directional; light.color = new Color(1f, 0.92f, 0.8f); light.intensity = 1.4f;
        light.shadows = LightShadows.Soft;
        lightGo.transform.rotation = Quaternion.Euler(32, -35, 0);
        RenderSettings.sun = light;
        RenderSettings.skybox = GetSky();
        RenderSettings.ambientMode = AmbientMode.Skybox;
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.68f, 0.78f, 0.86f); RenderSettings.fogStartDistance = 140; RenderSettings.fogEndDistance = 480;

        var vol = new GameObject("PostFX").AddComponent<Volume>(); vol.isGlobal = true; vol.sharedProfile = GetProfile();

        var camGo = new GameObject("Main Camera"); camGo.tag = "MainCamera";
        var cam = camGo.AddComponent<Camera>(); cam.farClipPlane = 1000; cam.nearClipPlane = 0.2f; cam.fieldOfView = 62;
        camGo.AddComponent<AudioListener>();
        var data = cam.GetUniversalAdditionalCameraData(); data.renderPostProcessing = true; data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        var follow = camGo.AddComponent<FollowCamera>();

        var gm = new GameObject("GameManager").AddComponent<GameManager>();
        return (cam, follow, gm);
    }

    static GameObject BoatMission(Transform parent, GameObject boat, GameObject finish, out Transform player)
    {
        var m = new GameObject("BoatMission"); if (parent) m.transform.SetParent(parent, false);
        var p = Inst(boat, m.transform); p.transform.position = new Vector3(0, 0, 0);
        var f = Inst(finish, m.transform); f.transform.position = new Vector3(0, 0, 150);
        player = p.transform;
        return m;
    }

    static GameObject AircraftMission(Transform parent, GameObject plane, GameObject rings, GameManager gm, out Transform player)
    {
        var m = new GameObject("AircraftMission"); if (parent) m.transform.SetParent(parent, false);
        var p = Inst(plane, m.transform); p.transform.position = new Vector3(0, RunwayY + 0.05f, -96);
        var r = Inst(rings, m.transform);
        gm.rings = new List<Ring>(r.GetComponentsInChildren<Ring>(true));
        player = p.transform;
        return m;
    }

    static void Save(string name)
    {
        string path = ScenesDir + "/" + name + ".unity";
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), path);
    }

    static void BuildScenes(GameObject env, GameObject boat, GameObject plane, GameObject traffic, GameObject finish, GameObject rings)
    {
        EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();

        // Boat
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var (cam, follow, gm) = Common(env);
        Inst(traffic);
        BoatMission(null, boat, finish, out var bp);
        follow.offset = new Vector3(0, 3, -9); follow.SnapTo(bp, follow.offset, false);
        Save("Scene_Boat");

        // Aircraft
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        (cam, follow, gm) = Common(env);
        Inst(traffic);
        AircraftMission(null, plane, rings, gm, out var ap);
        gm.showRings = true;
        follow.SnapTo(ap, new Vector3(0, 4, -13), true);
        Save("Scene_Aircraft");

        // Combined
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        (cam, follow, gm) = Common(env);
        Inst(traffic);
        var bm = BoatMission(null, boat, finish, out bp);
        var am = AircraftMission(null, plane, rings, gm, out ap);
        var sel = new GameObject("ModeSelector").AddComponent<ModeSelector>();
        sel.boatMission = bm; sel.aircraftMission = am; sel.followCamera = follow; sel.boatPlayer = bp; sel.aircraftPlayer = ap;
        cam.transform.position = new Vector3(0, 45, -10); cam.transform.LookAt(new Vector3(0, 8, 110));
        Save("Scene_Combined");

        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene(ScenesDir + "/Scene_Combined.unity", true),
            new EditorBuildSettingsScene(ScenesDir + "/Scene_Boat.unity", true),
            new EditorBuildSettingsScene(ScenesDir + "/Scene_Aircraft.unity", true),
        };

        PlayerSettings.runInBackground = true;
        if (GraphicsSettings.defaultRenderPipeline is UniversalRenderPipelineAsset urp) { urp.shadowDistance = 220; EditorUtility.SetDirty(urp); }
        if (QualitySettings.renderPipeline is UniversalRenderPipelineAsset q) { q.shadowDistance = 220; EditorUtility.SetDirty(q); }
    }
}

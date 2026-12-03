using System;
using System.Collections.Generic;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;

//[ExecuteInEditMode]
public class simplexCompute3DgizmoRenderer : MonoBehaviour
{
    private sealed class ColorMeshBucket
    {
        public readonly GameObject gameObject;
        public readonly MeshFilter meshFilter;
        public readonly MeshRenderer meshRenderer;
        public readonly Mesh mesh;
        public readonly List<Vector3> vertices = new List<Vector3>();
        public readonly List<int> triangles = new List<int>();
        public int markerCount;

        public ColorMeshBucket(Transform parent, Color color, Material material, int baseColorPropId, int colorPropId)
        {
            string hex = ColorUtility.ToHtmlStringRGBA(color);
            gameObject = new GameObject($"_ColoredIcospheres_{hex}");
            gameObject.transform.SetParent(parent, false);

            meshFilter = gameObject.AddComponent<MeshFilter>();
            meshRenderer = gameObject.AddComponent<MeshRenderer>();

            mesh = new Mesh
            {
                name = $"coloredIcospheresMesh_{hex}",
                indexFormat = UnityEngine.Rendering.IndexFormat.UInt32
            };
            mesh.MarkDynamic();
            meshFilter.sharedMesh = mesh;

            if (material != null)
            {
                meshRenderer.sharedMaterial = material;
            }

            MaterialPropertyBlock block = new MaterialPropertyBlock();
            meshRenderer.GetPropertyBlock(block);
            block.SetColor(baseColorPropId, color);
            block.SetColor(colorPropId, color);
            meshRenderer.SetPropertyBlock(block);
        }
    }

    [Range(1, 40)]
    public int n;

    [Range(1, 20)]
    public int gridSize;

    [Header("Grid size (Read-Only)")]
    public float nrGridPointsX;
    public float nrGridPointsY;
    public float nrGridPointsZ;

    [Range(0, 17)]
    public int pointX;
    [Range(0, 7)]
    public int pointY;
    [Range(0, 12)]
    public int pointZ;
    public int testStepX1;
    public int testStepY1;
    public int testStepZ1;
    public int testStepX2;
    public int testStepY2;
    public int testStepZ2;
    public int testStepX3;
    public int testStepY3;
    public int testStepZ3;

    public int testDir1;
    public int testDir2;
    public int testDir3;
    

    public GameObject pointPrefab;
    public Material coloredPointsMaterial;

    public float pointSize = 0.14f;
    float lastPointSize;
    public float zRotationStepDegrees = 25f;
    float lastZRotationStepDegrees;    
    public float zStackRadius = 0.03f;
    float lastZStackRadius;

    public Color axisBorderColorX = new Color(0.6f, 0.7f, 0f);
    public Color axisBorderColorY = new Color(0.6f, 0.7f, 0f);
    public Color axisBorderColorZ = new Color(0.6f, 0.7f, 0f);
    
    Color lastAxisBorderColorX;
    Color lastAxisBorderColorY;
    Color lastAxisBorderColorZ;
    

    public Color maxXColor = new Color(0f, 0.7f, 0f);
    Color lastMaxXColor;
    public Color maxYColor = new Color(0.7f, 0.2f, 0.1f);
    Color lastMaxYColor;
    public Color maxZAndRowColor = new Color(0f, 0.6f, 0.8f);
    Color lastMaxZAndRowColor;
    public Color highlightColor = Color.red;
    public Color mirrorColor = new Color(1f, 0.2f, 0f);
    Color lastHighlightColor;


    [Header("All-Points Gray Icosphere")]
    public bool drawAllPoints;
    public float allPointsIcosphereSize = 0.06f;
    public Color allPointsIcosphereColor = new Color(0.55f, 0.55f, 0.55f, 1f);
    public Material allPointsMaterial;
    

    [Header("Cylinder Edge Mesh")]
    [Min(0.001f)]
    public float edgeRadius = 0.015f;
    [Range(3, 24)]
    public int edgeSides = 6;
    public Material edgeMaterial;

    private readonly simplexCompute3DgizmoLogic logic = new simplexCompute3DgizmoLogic();

    private readonly Dictionary<Color, ColorMeshBucket> colorBuckets = new Dictionary<Color, ColorMeshBucket>();

    //private readonly List<GameObject> pool = new List<GameObject>();
    //private readonly List<Renderer> rendererPool =new List<Renderer>();
    private readonly List<simplexCompute3DgizmoLogic.gridEdge> edgesBuffer = new List<simplexCompute3DgizmoLogic.gridEdge>();
    private readonly List<simplexCompute3DgizmoLogic.coloredMarker> markersBuffer = new List<simplexCompute3DgizmoLogic.coloredMarker>();

    private MaterialPropertyBlock propBlock;
    private int activeCount;

    private bool lastDrawAllPoints;
    private float lastEdgeRadius = -1f;
    private int lastEdgeSides = -1;

    private static readonly int baseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int colorId = Shader.PropertyToID("_Color");

    // cylinder edge mesh data
    private Mesh edgeMesh;
    private MeshFilter edgeMeshFilter;
    private MeshRenderer edgeMeshRenderer;
    private readonly List<Vector3> edgeVertices = new List<Vector3>();
    private readonly List<int> edgeTriangles = new List<int>();

    // all points gray icosphere mesh data
    private Mesh allPointsMesh;
    private MeshFilter allPointsMeshFilter;
    private MeshRenderer allPointsMeshRenderer;
    private Mesh unitIcosphereMesh;
    private readonly List<Vector3> allPointsVertices = new List<Vector3>();
    private readonly List<int> allPointsTriangles = new List<int>();

    [Header("Repeating Unit Cuboid")]
    public bool drawRepeatingUnitCuboid = true;
    public Color cuboidColor = new Color(0.2f, 0.7f, 1f, 0.2f);
    public Material cuboidMaterial;

    private Mesh cuboidMesh;
    private MeshFilter cuboidMeshFilter;
    private MeshRenderer cuboidMeshRenderer;
    private bool lastDrawRepeatingUnitCuboid;
    private int lastPointX = -1;
    private int lastPointY = -1;
    private int lastPointZ = -1;
    private List<Vector3> lastHighlightedPoints;
    private List<Vector3> lastMirrorPoints;



    private void OnEnable()
    {
        lastHighlightedPoints = new List<Vector3>();
        lastMirrorPoints = new List<Vector3>();
        logic.initConstants();
        ensureMeshSetup();
        cleanupLegacyPoolChildren();

        //if (propBlock == null)
        //{
        //    propBlock = new MaterialPropertyBlock();
        //}

        //pool.Clear();
        //rendererPool.Clear();
        //for (int i = 0; i < transform.childCount; i++)
        //{
        //    GameObject child = transform.GetChild(i).gameObject;
        //    if (child.name == "_AllPointsIcospheres") continue;

        //    pool.Add(child);
        //    rendererPool.Add(child.GetComponentInChildren<Renderer>());
        //}

        rebuildAndRender();
    }

    private void OnDisable()
    {
        foreach (ColorMeshBucket bucket in colorBuckets.Values)
        {
            if (bucket != null && bucket.gameObject != null)
            {
                bucket.gameObject.SetActive(false);
            }
        }
    }

    private void OnDestroy()
    {
        foreach (ColorMeshBucket bucket in colorBuckets.Values)
        {
            if (bucket != null && bucket.gameObject != null)
            {
                if (Application.isPlaying)
                    Destroy(bucket.gameObject);
                else
                    DestroyImmediate(bucket.gameObject);
            }
        }
        colorBuckets.Clear();
    }

    private void Start()
    {
        logic.unskew = 1f;
        logic.initConstants();
        ensureMeshSetup();
    }

    private void Update()
    {
        rebuildAndRender();
    }

    private void cleanupLegacyPoolChildren()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            GameObject child = transform.GetChild(i).gameObject;
            if (child.name.StartsWith("Point_") || child.name.StartsWith("Sphere") || child.name.StartsWith("Icosphere"))
            {
                if (Application.isPlaying)
                    Destroy(child);
                else
                    DestroyImmediate(child);
            }
        }
    }

    

    private Material GetFallbackMaterial()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
        {
            shader = Shader.Find("Standard");
        }
        return shader != null ? new Material(shader) : null;
    }

    private Material GetColoredPointsMaterial()
    {
        if (coloredPointsMaterial != null)
        {
            return coloredPointsMaterial;
        }
        if (edgeMeshRenderer != null && edgeMeshRenderer.sharedMaterial != null)
        {
            return edgeMeshRenderer.sharedMaterial;
        }
        return GetFallbackMaterial();
    }

    private Material GetTransparentFallbackMaterial()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader != null)
        {
            Material mat = new Material(shader);
            mat.SetFloat("_Surface", 1f); // 1 = Transparent
            mat.SetFloat("_Blend", 0f);   // 0 = Alpha
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            return mat;
        }

        shader = Shader.Find("Standard");
        if (shader != null)
        {
            Material mat = new Material(shader);
            mat.SetFloat("_Mode", 3f); // 3 = Transparent
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.EnableKeyword("_ALPHABLEND_ON");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            return mat;
        }

        return null;
    }

    private void ensureMeshSetup()
    {
        if (edgeMeshFilter == null)
        {
            edgeMeshFilter = GetComponent<MeshFilter>();
            if (edgeMeshFilter == null)
            {
                edgeMeshFilter = gameObject.AddComponent<MeshFilter>();
            }
        }

        if (edgeMeshRenderer == null)
        {
            edgeMeshRenderer = GetComponent<MeshRenderer>();
            if (edgeMeshRenderer == null)
            {
                edgeMeshRenderer = gameObject.AddComponent<MeshRenderer>();
            }
        }

        if (edgeMaterial != null)
        {
            edgeMeshRenderer.sharedMaterial = edgeMaterial;
        }
        else if (edgeMeshRenderer.sharedMaterial == null)
        {
            edgeMeshRenderer.sharedMaterial = GetFallbackMaterial();
        }

        if (edgeMesh == null)
        {
            edgeMesh = new Mesh
            {
                name = "edgeCylenderGridMesh",
                indexFormat = UnityEngine.Rendering.IndexFormat.UInt32
            };
            edgeMesh.MarkDynamic();
        }
        edgeMeshFilter.sharedMesh = edgeMesh;

        Transform allPointsChild = transform.Find("_AllPointsIcospheres");
        if (allPointsChild == null)
        {
            GameObject go = new GameObject("_AllPointsIcospheres");
            go.transform.SetParent(transform, false);
            allPointsChild = go.transform;
        }

        if (allPointsMeshFilter == null)
        {
            allPointsMeshFilter = allPointsChild.GetComponent<MeshFilter>();
            if (allPointsMeshFilter == null)
            {
                allPointsMeshFilter = allPointsChild.gameObject.AddComponent<MeshFilter>();
            }
        }

        if (allPointsMeshRenderer == null)
        {
            allPointsMeshRenderer = allPointsChild.GetComponent<MeshRenderer>();
            if (allPointsMeshRenderer == null)
            {
                allPointsMeshRenderer = allPointsChild.gameObject.AddComponent<MeshRenderer>();
            }
        }

        Material icoMat = allPointsMaterial != null ? allPointsMaterial : edgeMeshRenderer.sharedMaterial;
        if (icoMat != null)
        {
            allPointsMeshRenderer.sharedMaterial = icoMat;
            MaterialPropertyBlock icoBlock = new MaterialPropertyBlock();
            allPointsMeshRenderer.GetPropertyBlock(icoBlock);
            icoBlock.SetColor(baseColorId, allPointsIcosphereColor);
            icoBlock.SetColor(colorId, allPointsIcosphereColor);
            allPointsMeshRenderer.SetPropertyBlock(icoBlock);
        }

        if (allPointsMesh == null)
        {
            allPointsMesh = new Mesh
            {
                name = "allPointsIcosphereMesh",
                indexFormat = UnityEngine.Rendering.IndexFormat.UInt32
            };
            allPointsMesh.MarkDynamic();
        }
        allPointsMeshFilter.sharedMesh = allPointsMesh;

        if (unitIcosphereMesh == null)
        {
            unitIcosphereMesh = createUnitIcosphere(1);
        }

        Transform cuboidChild = transform.Find("_RepeatingUnitCuboid");
        if (cuboidChild == null)
        {
            GameObject go = new GameObject("_RepeatingUnitCuboid");
            go.transform.SetParent(transform, false);
            cuboidChild = go.transform;
        }

        if (cuboidMeshFilter == null)
        {
            cuboidMeshFilter = cuboidChild.GetComponent<MeshFilter>();
            if (cuboidMeshFilter == null)
            {
                cuboidMeshFilter = cuboidChild.gameObject.AddComponent<MeshFilter>  ();
            }
        }

        if (cuboidMeshRenderer == null)
        {
            cuboidMeshRenderer = cuboidChild.GetComponent<MeshRenderer>();
            if (cuboidMeshRenderer == null)
            {
                cuboidMeshRenderer = cuboidChild.gameObject.    AddComponent<MeshRenderer>  ();
            }
        }

        if (cuboidMaterial != null)
        {
            cuboidMeshRenderer.sharedMaterial = cuboidMaterial;
        }
        else if (cuboidMeshRenderer.sharedMaterial == null || cuboidMeshRenderer.sharedMaterial.name != "RepeatingUnitCuboidTransparentMat")
        {
            cuboidMeshRenderer.sharedMaterial = EnsureTransparentMaterial(cuboidMaterial, cuboidColor);
            //lastCuboidMaterial = cuboidMaterial;
        }

        MaterialPropertyBlock cuboidBlock = new MaterialPropertyBlock();
        cuboidMeshRenderer.GetPropertyBlock(cuboidBlock);
        cuboidBlock.SetColor(baseColorId, cuboidColor);
        cuboidBlock.SetColor(colorId, cuboidColor);
        cuboidMeshRenderer.SetPropertyBlock(cuboidBlock);

        if (cuboidMesh == null)
        {
            cuboidMesh = new Mesh { name = "repeatingUnitCuboidMesh" };
            cuboidMesh.MarkDynamic();
        }
        cuboidMeshFilter.sharedMesh = cuboidMesh;

    }

    private Material CreateTransparentCuboidMaterial(Color color)
    {
        Shader urpUnlitOrLit = Shader.Find("Universal Render Pipeline/Lit");
        Shader fallback = urpUnlitOrLit != null ? urpUnlitOrLit : Shader.Find("Standard");
        Material mat = new Material(fallback);
        mat.name = "RepeatingUnitCuboidTransparentMat";

        if (fallback.name.Contains("Universal Render Pipeline"))
        {
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_AlphaClip", 0f);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }
        else
        {
            mat.SetFloat("_Mode", 3f);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_ALPHABLEND_ON");
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }

        if (mat.HasProperty(baseColorId)) mat.SetColor(baseColorId, color);
        if (mat.HasProperty(colorId)) mat.SetColor(colorId, color);
        return mat;
    }

    private Material EnsureTransparentMaterial(Material sourceMat, Color color)
    {
        Material mat;
        if (sourceMat != null)
        {
            // Avoid mutating a shared project asset unexpectedly, or use an instance
            mat = sourceMat.name.EndsWith("(Instance)") ? sourceMat : new Material(sourceMat);
        }
        else
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            mat = new Material(shader);
        }

        bool isUrp = mat.shader != null && mat.shader.name.Contains("Universal Render Pipeline");

        if (isUrp)
        {
            mat.SetFloat("_Surface", 1f); // 0 = Opaque, 1 = Transparent
            mat.SetFloat("_Blend", 0f);   // 0 = Alpha
            mat.SetFloat("_AlphaClip", 0f);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_SURFACE_TYPE_OPAQUE");
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }
        else if (mat.shader != null && mat.shader.name == "Standard")
        {
            mat.SetFloat("_Mode", 3f); // Transparent
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.EnableKeyword("_ALPHABLEND_ON");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }

        if (mat.HasProperty(baseColorId)) mat.SetColor(baseColorId, color);
        if (mat.HasProperty(colorId)) mat.SetColor(colorId, color);
        return mat;
    }

    private void rebuildRepeatingUnitCuboidMesh()
    {
        ensureMeshSetup();
        cuboidMesh.Clear();

        Vector3 size = logic.repeatingUnitSize;
        if (!drawRepeatingUnitCuboid || size.x <= 0f || size.y <= 0f || size.z <=   0f)
        {
            return;
        }

        Vector3 p000 = new Vector3(0f, 0f, 0f);
        Vector3 p100 = new Vector3(size.x, 0f, 0f);
        Vector3 p110 = new Vector3(size.x, size.y, 0f);
        Vector3 p010 = new Vector3(0f, size.y, 0f);
        Vector3 p001 = new Vector3(0f, 0f, size.z);
        Vector3 p101 = new Vector3(size.x, 0f, size.z);
        Vector3 p111 = new Vector3(size.x, size.y, size.z);
        Vector3 p011 = new Vector3(0f, size.y, size.z);

        Vector3[] vertices =
        {
            // Front (-Z)
            p000, p010, p110, p100,
            // Back (+Z)
            p101, p111, p011, p001,
            // Left (-X)
            p001, p011, p010, p000,
            // Right (+X)
            p100, p110, p111, p101,
            // Bottom (-Y)
            p001, p000, p100, p101,
            // Top (+Y)
            p010, p011, p111, p110
        };

        int[] triangles =
        {
            0, 1, 2, 0, 2, 3,
            4, 5, 6, 4, 6, 7,
            8, 9, 10, 8, 10, 11,
            12, 13, 14, 12, 14, 15,
            16, 17, 18, 16, 18, 19,
            20, 21, 22, 20, 22, 23
        };

        cuboidMesh.SetVertices(vertices);
        cuboidMesh.SetTriangles(triangles, 0, true);
        cuboidMesh.RecalculateNormals();
        cuboidMesh.RecalculateBounds();
    }

    private Mesh createUnitIcosphere(int subdivisions)
    {
        float t = (1f + Mathf.Sqrt(5f)) * 0.5f;

        List<Vector3> verts = new List<Vector3>
        {
            new Vector3(-1f,  t,  0f).normalized,
            new Vector3( 1f,  t,  0f).normalized,
            new Vector3(-1f, -t,  0f).normalized,
            new Vector3( 1f, -t,  0f).normalized,

            new Vector3( 0f, -1f,  t).normalized,
            new Vector3( 0f,  1f,  t).normalized,
            new Vector3( 0f, -1f, -t).normalized,
            new Vector3( 0f,  1f, -t).normalized,

            new Vector3( t,  0f, -1f).normalized,
            new Vector3( t,  0f,  1f).normalized,
            new Vector3(-t,  0f, -1f).normalized,
            new Vector3(-t,  0f,  1f).normalized
        };

        List<int> tris = new List<int>
        {
            0, 11, 5,   0, 5, 1,    0, 1, 7,    0, 7, 10,   0, 10, 11,
            1, 5, 9,    5, 11, 4,   11, 10, 2,  10, 7, 6,   7, 1, 8,
            3, 9, 4,    3, 4, 2,    3, 2, 6,    3, 6, 8,    3, 8, 9,
            4, 9, 5,    2, 4, 11,   6, 2, 10,   8, 6, 7,    9, 8, 1
        };

        Dictionary<long, int> midpointCache = new Dictionary<long, int>();

        int GetMidpoint(int i1, int i2)
        {
            long smaller = Math.Min(i1, i2);
            long greater = Math.Max(i1, i2);
            long key = (smaller << 32) + greater;

            if (midpointCache.TryGetValue(key, out int existing))
            {
                return existing;
            }

            Vector3 mid = ((verts[i1] + verts[i2]) * 0.5f).normalized;
            int idx = verts.Count;
            verts.Add(mid);
            midpointCache[key] = idx;
            return idx;
        }

        for (int s = 0; s < subdivisions; s++)
        {
            List<int> nextTris = new List<int>(tris.Count * 4);
            for (int i = 0; i < tris.Count; i += 3)
            {
                int a = tris[i];
                int b = tris[i + 1];
                int c = tris[i + 2];

                int ab = GetMidpoint(a, b);
                int bc = GetMidpoint(b, c);
                int ca = GetMidpoint(c, a);

                nextTris.AddRange(new[] { a, ab, ca });
                nextTris.AddRange(new[] { b, bc, ab });
                nextTris.AddRange(new[] { c, ca, bc });
                nextTris.AddRange(new[] { ab, bc, ca });
            }
            tris = nextTris;
        }

        Mesh mesh = new Mesh
        {
            name = "unitIcosphere"
        };
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private void rebuildAndRender()
    {
        int maxIndex = Mathf.Max(0, 2 * Mathf.Max(1, n) - 1);
        pointX = Mathf.Clamp(pointX, 0, maxIndex);
        pointY = Mathf.Clamp(pointY, 0, maxIndex);
        pointZ = Mathf.Clamp(pointZ, 0, maxIndex);
        testDir1 = Mathf.Clamp(testDir1, 0, maxIndex);
        testDir2 = Mathf.Clamp(testDir2, 0, maxIndex);
        testDir3 = Mathf.Clamp(testDir3, 0, maxIndex);

        logic.pointX = pointX;
        logic.pointY = pointY;
        logic.pointZ = pointZ;
        logic.testStepX1 = testStepX1;
        logic.testStepY1 = testStepY1;
        logic.testStepZ1 = testStepZ1;
        logic.testStepX2 = testStepX2;
        logic.testStepY2 = testStepY2;
        logic.testStepZ2 = testStepZ2;
        logic.testStepX3 = testStepX3;
        logic.testStepY3 = testStepY3;
        logic.testStepZ3 = testStepZ3;
        
        
        logic.testDir1 = testDir1;
        logic.testDir2 = testDir2;
        logic.testDir3 = testDir3;
        

        logic.updateGrid(n, gridSize, pointX, pointY, pointZ, out bool gridChanged, out bool logicBoundsChanged);

        logic.calculateMirroredPoints();

        n = logic.N;
        gridSize = logic.GridSize;
        logic.pointX = pointX;
        logic.pointY = pointY;
        logic.pointZ = pointZ;
        logic.testStepX1 = testStepX1;
        logic.testStepY1 = testStepY1;
        logic.testStepZ1 = testStepZ1;
        logic.testStepX2 = testStepX2;
        logic.testStepY2 = testStepY2;
        logic.testStepZ2 = testStepZ2;        
        
        logic.testDir1 = testDir1;
        logic.testDir2 = testDir2;
        
        nrGridPointsX = logic.nrGridPointsX;
        nrGridPointsY = logic.nrGridPointsY;
        nrGridPointsZ = logic.nrGridPointsZ;

        bool pointSelectionChanged =
            pointX != lastPointX ||
            pointY != lastPointY ||
            pointZ != lastPointZ ||
            logic.highlightedPoints != lastHighlightedPoints ||
            logic.mirrorPoints != lastMirrorPoints;

        bool edgeStyleChanged = !Mathf.Approximately(edgeRadius, lastEdgeRadius) || edgeSides != lastEdgeSides;
        bool allPointsToggleChanged = drawAllPoints != lastDrawAllPoints;
        bool cuboidToggleChanged = drawRepeatingUnitCuboid != lastDrawRepeatingUnitCuboid;
        bool markersChanged =
            logicBoundsChanged ||
            pointSelectionChanged || 
            !Mathf.Approximately(pointSize, lastPointSize) ||
            !Mathf.Approximately(zRotationStepDegrees, lastZRotationStepDegrees) ||
            !Mathf.Approximately(zStackRadius, lastZStackRadius) ||
            axisBorderColorX != lastAxisBorderColorX ||
            axisBorderColorY != lastAxisBorderColorY ||
            axisBorderColorZ != lastAxisBorderColorZ ||
            maxXColor != lastMaxXColor ||
            maxYColor != lastMaxYColor ||
            maxZAndRowColor != lastMaxZAndRowColor ||
            highlightColor != lastHighlightColor;
               

        if (markersChanged)
        {
            rebuildColoredMarkerMeshes();
            lastPointX = pointX;
            lastPointY = pointY;
            lastPointZ = pointZ;
            lastHighlightedPoints = logic.highlightedPoints;
            lastMirrorPoints = logic.mirrorPoints;
            lastPointSize = pointSize;
            lastZRotationStepDegrees = zRotationStepDegrees;
            lastZStackRadius = zStackRadius;
            lastAxisBorderColorX = axisBorderColorX;
            lastAxisBorderColorY = axisBorderColorY;
            lastAxisBorderColorZ = axisBorderColorZ;
            lastMaxXColor = maxXColor;
            lastMaxYColor = maxYColor;
            lastMaxZAndRowColor = maxZAndRowColor;
            lastHighlightColor = highlightColor;
        }

        if (logicBoundsChanged || edgeStyleChanged || allPointsToggleChanged || cuboidToggleChanged)
        {
            rebuildEdgeMesh();
            rebuildAllPointsIcosphereMesh();
            rebuildRepeatingUnitCuboidMesh();
            lastEdgeRadius = edgeRadius;
            lastEdgeSides = edgeSides;
            lastDrawAllPoints = drawAllPoints;
            lastDrawRepeatingUnitCuboid = drawRepeatingUnitCuboid;
        }
    }

    private void addEdgeCylinder(Vector3 a, Vector3 b)
    {
        Vector3 delta = b - a;
        float length = delta.magnitude;
        if (length < 1e-5f) return;
        
        Vector3 dir = delta / length;
        Quaternion rot = Quaternion.FromToRotation(Vector3.up, dir);

        int sides = Mathf.Max(3, edgeSides);
        int baseVertexCount = edgeVertices.Count;

        for (int ring = 0; ring < 2; ring++)
        {
            Vector3 center = ring == 0 ? a : b;
            for (int i = 0; i < sides; i++)
            {
                float angle = (i / (float)sides) * Mathf.PI * 2f;
                Vector3 localOffset = new Vector3(Mathf.Cos(angle) * edgeRadius, 0f, Mathf.Sin(angle) * edgeRadius);
                edgeVertices.Add(center + rot * localOffset);
            }
        }

        for (int i = 0; i < sides; i++)
        {
            int next = (i + 1) % sides;

            int b0 = baseVertexCount + i;
            int b1 = baseVertexCount + next;
            int t0 = baseVertexCount + sides + i;
            int t1 = baseVertexCount + sides + next;

            edgeTriangles.Add(b0);
            edgeTriangles.Add(t0);
            edgeTriangles.Add(t1);

            edgeTriangles.Add(b0);
            edgeTriangles.Add(t1);
            edgeTriangles.Add(b1);
        }
    }

    private void rebuildEdgeMesh()
    {
        ensureMeshSetup();
        edgeVertices.Clear();
        edgeTriangles.Clear();

        logic.calculateMirroredPoints();

        logic.collectEdges(edgesBuffer);
        for (int i = 0; i < edgesBuffer.Count; i++)
        {
            addEdgeCylinder(edgesBuffer[i].start, edgesBuffer[i].end);
        }

        edgeMesh.Clear();
        edgeMesh.SetVertices(edgeVertices);
        edgeMesh.SetTriangles(edgeTriangles, 0, true);
        edgeMesh.RecalculateNormals();
        edgeMesh.RecalculateBounds();
    }

    private void rebuildAllPointsIcosphereMesh()
    {
        ensureMeshSetup();
        allPointsVertices.Clear();
        allPointsTriangles.Clear();

        Vector3[,,] rotatedGridPoints = logic.rotatedGridPoints;
        if (rotatedGridPoints != null && unitIcosphereMesh != null && drawAllPoints)
        {
            Vector3[] srcVerts = unitIcosphereMesh.vertices;
            int[] srcTris = unitIcosphereMesh.triangles;
            float radius = allPointsIcosphereSize * 0.5f;

            int bound = 2 * logic.N;
            for (int x = 0; x < bound; x++)
            {
                for (int y = 0; y < bound; y++)
                {
                    for (int z = 0; z < bound; z++)
                    {
                        Vector3 center = rotatedGridPoints[x, y, z];
                        int vStart = allPointsVertices.Count;

                        for (int i = 0; i < srcVerts.Length; i++)
                        {
                            allPointsVertices.Add(center + srcVerts[i] * radius);
                        }

                        for (int t = 0; t < srcTris.Length; t++)
                        {
                            allPointsTriangles.Add(vStart + srcTris[t]);
                        }
                    }
                }
            }
        }

        allPointsMesh.Clear();
        allPointsMesh.SetVertices(allPointsVertices);
        allPointsMesh.SetTriangles(allPointsTriangles, 0, true);
        allPointsMesh.RecalculateNormals();
        allPointsMesh.RecalculateBounds();
    }

    private ColorMeshBucket getOrCreateBucket(Color color, Material sharedMat)
    {
        if (colorBuckets.TryGetValue(color, out ColorMeshBucket existing) && existing != null && existing.gameObject != null)
        {
            if (sharedMat != null && existing.meshRenderer.sharedMaterial != sharedMat)
            {
                existing.meshRenderer.sharedMaterial = sharedMat;
            }
            return existing;
        }

        ColorMeshBucket created = new ColorMeshBucket(transform, color, sharedMat, baseColorId, colorId);
        colorBuckets[color] = created;
        return created;
    }

    private void appendIcosphereToBucket(ColorMeshBucket bucket, Vector3 center, float diameter, Vector3[] srcVerts, int[] srcTris)
    {
        float radius = diameter * 0.5f;
        int vStart = bucket.vertices.Count;

        for (int i = 0; i < srcVerts.Length; i++)
        {
            bucket.vertices.Add(center + srcVerts[i] * radius);
        }

        for (int t = 0; t < srcTris.Length; t++)
        {
            bucket.triangles.Add(vStart + srcTris[t]);
        }

        bucket.markerCount++;
    }

    private void rebuildColoredMarkerMeshes()
    {
        ensureMeshSetup();
        if (unitIcosphereMesh == null) return;

        Material sharedMat = GetColoredPointsMaterial();
        Vector3[] srcVerts = unitIcosphereMesh.vertices;
        int[] srcTris = unitIcosphereMesh.triangles;

        foreach (ColorMeshBucket bucket in colorBuckets.Values)
        {
            if (bucket == null) continue;
            bucket.vertices.Clear();
            bucket.triangles.Clear();
            bucket.markerCount = 0;
        }

        logic.collectColoredMarkers(
            markersBuffer,
            pointSize,
            zRotationStepDegrees,
            zStackRadius,
            axisBorderColorX,
            axisBorderColorY,
            axisBorderColorZ,
            maxXColor,
            maxYColor,
            maxZAndRowColor);

        for (int i = 0; i < markersBuffer.Count; i++)
        {
            simplexCompute3DgizmoLogic.coloredMarker marker = markersBuffer[i];
            ColorMeshBucket bucket = getOrCreateBucket(marker.color, sharedMat);
            appendIcosphereToBucket(bucket, marker.position, marker.diameter, srcVerts, srcTris);
        }

        if (logic.rotatedGridPoints != null)
        {
            ColorMeshBucket highlightBucket = getOrCreateBucket(highlightColor, sharedMat);
            foreach (Vector3 p in logic.highlightedPoints)
            {
                appendIcosphereToBucket(highlightBucket, p, pointSize * 1.15f, srcVerts, srcTris);
            }
        }

        if (logic.mirrorPoints != null)
        {
            ColorMeshBucket mirrorBucket = getOrCreateBucket(mirrorColor, sharedMat);
            foreach (Vector3 p in logic.mirrorPoints)
            {
                appendIcosphereToBucket(mirrorBucket, p, pointSize * 1.1f, srcVerts, srcTris);
            }
        }

        foreach (ColorMeshBucket bucket in colorBuckets.Values)
        {
            if (bucket == null || bucket.mesh == null) continue;

            bool hasMarkers = bucket.markerCount > 0;
            if (bucket.gameObject.activeSelf != hasMarkers)
            {
                bucket.gameObject.SetActive(hasMarkers);
            }

            bucket.mesh.Clear();
            if (hasMarkers)
            {
                bucket.mesh.SetVertices(bucket.vertices);
                bucket.mesh.SetTriangles(bucket.triangles, 0, true);
                bucket.mesh.RecalculateNormals();
                bucket.mesh.RecalculateBounds();
            }
        }
    }

    /*
    private void updatePrefabInstances()
    {
        if (pointPrefab == null) return;

        if (propBlock == null)
        {
            propBlock = new MaterialPropertyBlock();
        }

        activeCount = 0;

        logic.collectColoredMarkers(markersBuffer, 
                                    pointSize, 
                                    zRotationStepDegrees, 
                                    zStackRadius, 
                                    axisBorderColor, 
                                    maxXColor, 
                                    maxYColor, 
                                    maxZAndRowColor);

        for (int i = 0; i < markersBuffer.Count; i++)
        {
            simplexCompute3DgizmoLogic.coloredMarker marker = markersBuffer[i];
            placePoint(marker.position, marker.diameter, marker.color);
        }

        for (int i = activeCount; i < pool.Count; i++)
        {
            if (pool[i] != null && pool[i].activeSelf)
            {
                pool[i].SetActive(false);
            }
        }
    }*/

    /*
    private void placePoint(Vector3 worldPos, float diameter, Color color)
    {
        GameObject obj;
        Renderer rend;

        if (activeCount < pool.Count && pool[activeCount] != null)
        {
            obj = pool[activeCount];
            rend = rendererPool[activeCount];
            if (!obj.activeSelf) obj.SetActive(true);
        }
        else
        {
            obj = Instantiate(pointPrefab, transform);
            rend = obj.GetComponentInChildren<Renderer>();
            if (activeCount < pool.Count)
            {
                pool[activeCount] = obj;
                rendererPool[activeCount] = rend;
            }
        }

        obj.transform.position = worldPos;
        obj.transform.localScale = Vector3.one * diameter;

        if (rend != null)
        {
            rend.GetPropertyBlock(propBlock);
            propBlock.SetColor(baseColorId, color);
            propBlock.SetColor(colorId, color);
            rend.SetPropertyBlock(propBlock);
        }

        activeCount++;
    }*/

}
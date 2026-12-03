using System;
using System.Collections.Generic;
using UnityEngine;

//[ExecuteInEditMode]
public class simplexCompute3Dgizmos : MonoBehaviour
{
    [Range(1, 20)]
    public int n;
    [Range(1, 6)]
    public int gridSize;
    public float nrGridPointsX;
    public float nrGridPointsY;
    public float nrGridPointsZ;
    int mirroredSizeX;
    int mirroredSizeY;
    int mirroredSizeZ;
    [Range(0, 17)]
    public int pointX;
    [Range(0, 7)]
    public int pointY;
    [Range(0, 12)]
    public int pointZ;
    int mirroredPointX_x;
    int mirroredPointX_y;
    int mirroredPointX_z;
    int mirroredPointY_x;
    int mirroredPointY_y;
    int mirroredPointY_z;
    int mirroredPointZ_x;
    int mirroredPointZ_y;
    int mirroredPointZ_z;

    Vector3 point;
    Vector3 mirroredPointX;
    Vector3 mirroredPointY;
    Vector3 mirroredPointZ;
    Vector3 mirroredPoint;

    float unskew;
    float F3;
    float G3;
    Vector3[,,] gridPoints;
    Vector3[,,] skewedGridPoints;
    Vector3[,,] unskewedGridPoints;
    Vector3[,,] rotatedGridPoints;

    static float invSqrt2;
    static float invSqrt3;
    static float invSqrt6;

    Vector3 row1;
    Vector3 row2;
    Vector3 row3;

    public GameObject pointPrefab;

    [Header("Point Colors & Layout")]
    public float pointSize = 0.14f;
    [Tooltip("Angle step around the Z axis (in degrees) when multiple colors share a point.")]
    public float zRotationStepDegrees = 25f;
    [Tooltip("Small radial offset in XY so rotated icospheres at the same point do not overlap.")]
    public float zStackRadius = 0.03f;

    public Color axisBorderColor = new Color(0.6f, 0.7f, 0f);
    public Color maxXColor = new Color(0f, 0.7f, 0f);
    public Color maxYColor = new Color(0.7f, 0.2f, 0.1f);
    public Color maxZAndRowColor = new Color(0f, 0.6f, 0.8f);
    public Color highlightColor = Color.red;

    [Header("All-Points Gray Icosphere")]
    public bool drawAllPoints;
    public float allPointsIcosphereSize = 0.06f;
    public Color allPointsIcosphereColor = new Color(0.55f, 0.55f, 0.55f, 1f);
    public Material allPointsMaterial;

    [Header("Cylinder Edge Mesh")]
    [Min(0.001f)]
    public float edgeRadius = 0.015f;
    [Range(3, 24)]
    public int edgeSides = 8;
    public Material edgeMaterial;

    private readonly List<GameObject> pool = new List<GameObject>();
    private readonly List<Renderer> rendererPool = new List<Renderer>();
    private MaterialPropertyBlock propBlock;
    private int activeCount;

    private int lastN = -1;
    private bool lastDrawAllPoints;
    private int lastGridSize = -1;
    private float lastUnskew = float.NaN;
    private float lastEdgeRadius = -1f;
    private int lastEdgeSides = -1;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    // Cylinder edge mesh data
    private Mesh edgeMesh;
    private MeshFilter edgeMeshFilter;
    private MeshRenderer edgeMeshRenderer;
    private readonly List<Vector3> edgeVertices = new List<Vector3>();
    private readonly List<int> edgeTriangles = new List<int>();

    // All-points gray icosphere mesh data
    private Mesh allPointsMesh;
    private MeshFilter allPointsMeshFilter;
    private MeshRenderer allPointsMeshRenderer;
    private Mesh unitIcosphereMesh;
    private readonly List<Vector3> allPointsVertices = new List<Vector3>();
    private readonly List<int> allPointsTriangles = new List<int>();

    private float gridDistanceX;
    private float gridDistanceY;
    private float gridDistanceZ;

    void OnEnable()
    {
        initConstants();
        ensureMeshSetup();

        if (propBlock == null)
        {
            propBlock = new MaterialPropertyBlock();
        }

        pool.Clear();
        rendererPool.Clear();
        for (int i = 0; i < transform.childCount; i++)
        {
            GameObject child = transform.GetChild(i).gameObject;
            if (child.name == "_AllPointsIcospheres") continue;

            pool.Add(child);
            rendererPool.Add(child.GetComponentInChildren<Renderer>());
        }

        RebuildAndRender();
    }

    void OnDisable()
    {
        for (int i = 0; i < pool.Count; i++)
        {
            if (pool[i] != null)
            {
                pool[i].SetActive(false);
            }
        }
        activeCount = 0;
    }

    void Start()
    {
        unskew = 1f;
        initConstants();
        ensureMeshSetup();
    }

    Material getFallbackMaterial()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
        {
            shader = Shader.Find("Standard");
        }
        return shader != null ? new Material(shader) : null;
    }

    void ensureMeshSetup()
    {
        // Edge MeshFilter + MeshRenderer on main object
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
            edgeMeshRenderer.sharedMaterial = getFallbackMaterial();
        }

        if (edgeMesh == null)
        {
            edgeMesh = new Mesh
            {
                name = "edgeCylinderGridMesh",
                indexFormat = UnityEngine.Rendering.IndexFormat.UInt32
            };
            edgeMesh.MarkDynamic();
        }
        edgeMeshFilter.sharedMesh = edgeMesh;

        // Dedicated child object for all-points gray icosphere mesh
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
            icoBlock.SetColor(BaseColorId, allPointsIcosphereColor);
            icoBlock.SetColor(ColorId, allPointsIcosphereColor);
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
    }

    Mesh createUnitIcosphere(int subdivisions)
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

    void initConstants()
    {
        F3 = 1f / 3f;
        G3 = 1f / 6f;
        invSqrt2 = 1f / MathF.Sqrt(2);
        invSqrt3 = 1f / MathF.Sqrt(3);
        invSqrt6 = 1f / MathF.Sqrt(6);
        row1 = new Vector3(5f / 3f * invSqrt3,
                          -1f / 3f * invSqrt3,
                          -1f / 3f * invSqrt3);

        row2 = new Vector3(1f / 3f * invSqrt2,
                           4f / 3f * invSqrt2,
                           1f / 3f * invSqrt2);

        row3 = new Vector3(1f / 3f * invSqrt6,
                          -2f / 3f * invSqrt6,
                           7f / 3f * invSqrt6);
        mirroredPointX = new Vector3(0f, 0f, 0f);
        mirroredPointY = new Vector3(0f, 0f, 0f);
        mirroredPointZ = new Vector3(0f, 0f, 0f);
    }

    Vector3 rotateByR(Vector3 v)
    {
        return new Vector3(
            Vector3.Dot(row1, v),
            Vector3.Dot(row2, v),
            Vector3.Dot(row3, v)
        );
    }

    void Update()
    {
        RebuildAndRender();
    }

    void computeGridMetrics()
    {
        if (n < 2 || rotatedGridPoints == null)
        {
            nrGridPointsX = 0f;
            nrGridPointsY = 0f;
            nrGridPointsZ = 0f;
            gridDistanceX = 0f;
            gridDistanceY = 0f;
            gridDistanceZ = 0f;
            return;
        }

        nrGridPointsX = MathF.Round(2f * gridSize * MathF.Sqrt(3f) / 2f);

        gridDistanceX = rotatedGridPoints[1, 1, 1].x - rotatedGridPoints[0, 0, 0].x;
        gridDistanceY = rotatedGridPoints[1, 1, 1].y - rotatedGridPoints[0, 0, 0].y;
        gridDistanceZ = rotatedGridPoints[1, 1, 1].z - rotatedGridPoints[0, 0, 0].z;

        nrGridPointsY = MathF.Round(2f * gridSize * MathF.Sqrt(3f) / 2f * gridDistanceX / gridDistanceY);
        nrGridPointsZ = MathF.Round(2f * gridSize * MathF.Sqrt(3f) / 2f * gridDistanceX / gridDistanceZ);
    }

    void RebuildAndRender()
    {
        if (n < 1)
        {
            n = 1;
        }
        if (2 * gridSize > n)
        {
            gridSize = n / 2;
        }
        int maxIndex = 2 * n - 1;
        pointX = Mathf.Clamp(pointX, 0, maxIndex);
        pointY = Mathf.Clamp(pointY, 0, maxIndex);
        pointZ = Mathf.Clamp(pointZ, 0, maxIndex);

        bool edgeStyleChanged = !Mathf.Approximately(edgeRadius, lastEdgeRadius) || edgeSides != lastEdgeSides;
        bool gridChanged = n != lastN || !Mathf.Approximately(unskew, lastUnskew) || rotatedGridPoints == null || drawAllPoints != lastDrawAllPoints;
        bool boundsChanged = gridChanged || gridSize != lastGridSize || edgeStyleChanged;

        if (gridChanged)
        {
            initConstants();
            int size = 2 * n;

            gridPoints = new Vector3[size, size, size];
            skewedGridPoints = new Vector3[size, size, size];
            unskewedGridPoints = new Vector3[size, size, size];
            rotatedGridPoints = new Vector3[size, size, size];

            for (int x = 0; x < n; x++)
            {
                for (int y = 0; y < n; y++)
                {
                    for (int z = 0; z < n; z++)
                    {
                        Vector3 p = new Vector3(x, y, z);
                        gridPoints[x, y, z] = p;
                        float s = (p.x + p.y + p.z) * G3;

                        unskewedGridPoints[x, y, z] = p - unskew * s * new Vector3(1f, 1f, 1f);
                        rotatedGridPoints[x, y, z] = rotateByR(unskewedGridPoints[x, y, z]);
                    }
                }
            }
            lastN = n;
            lastDrawAllPoints = drawAllPoints;
            lastUnskew = unskew;
        }

        if (boundsChanged)
        {
            computeGridMetrics();
            rebuildEdgeMesh();
            rebuildAllPointsIcosphereMesh();
            lastGridSize = gridSize;
            lastEdgeRadius = edgeRadius;
            lastEdgeSides = edgeSides;
        }

        highlightPoint();
        UpdatePrefabInstances();
    }

    void addEdgeCylinder(Vector3 a, Vector3 b)
    {
        Vector3 delta = b - a;
        float length = delta.magnitude;
        if (length < 1e-5f) return;

        Vector3 dir = delta / length;
        Quaternion rot = Quaternion.FromToRotation(Vector3.up, dir);

        int sides = Mathf.Max(3, edgeSides);
        int baseVertexCount = edgeVertices.Count;

        // Bottom ring (around a) and top ring (around b)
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

        // Side quads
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

    void rebuildEdgeMesh()
    {
        ensureMeshSetup();
        edgeVertices.Clear();
        edgeTriangles.Clear();

        if (n >= 2 && rotatedGridPoints != null)
        {
            int bound = 2 * n;
            float maxX = nrGridPointsX * gridDistanceX;
            float maxY = nrGridPointsX * gridDistanceY / 2.0f;
            float maxZ = nrGridPointsX * gridDistanceZ;

            for (int x = 0; x < bound; x++)
            {
                for (int y = 0; y < bound; y++)
                {
                    for (int z = 0; z < bound; z++)
                    {
                        Vector3 current = rotatedGridPoints[x, y, z];

                        if (x < 2 * n - 1)
                        {
                            Vector3 nextX = rotatedGridPoints[x + 1, y, z];
                            if (nextX.x > 0f &&
                                nextX.y > 0f &&
                                nextX.z > -0.01f &&
                                nextX.x <= maxX + 0.01f &&
                                nextX.y <= maxY + 0.01f &&
                                nextX.z <= maxZ + 0.01f)
                            {
                                addEdgeCylinder(current, nextX);
                            }
                        }

                        if (y < 2 * n - 1)
                        {
                            Vector3 nextY = rotatedGridPoints[x, y + 1, z];
                            if (nextY.x > 0f &&
                                nextY.y > 0f &&
                                nextY.z > -0.01f &&
                                nextY.x < maxX + 0.01f &&
                                nextY.y < maxY + 0.01f &&
                                nextY.z < maxZ + 0.01f)
                            {
                                addEdgeCylinder(current, nextY);
                            }
                        }

                        if (z < 2 * n - 1)
                        {
                            Vector3 nextZ = rotatedGridPoints[x, y, z + 1];
                            if (nextZ.x > 0f &&
                                nextZ.y > 0f &&
                                nextZ.z > -0.01f &&
                                nextZ.x < maxX + 0.01f &&
                                nextZ.y < maxY + 0.01f &&
                                nextZ.z < maxZ + 0.01f)
                            {
                                addEdgeCylinder(current, nextZ);
                            }
                        }
                    }
                }
            }
        }

        edgeMesh.Clear();
        edgeMesh.SetVertices(edgeVertices);
        edgeMesh.SetTriangles(edgeTriangles, 0, true);
        edgeMesh.RecalculateNormals();
        edgeMesh.RecalculateBounds();
    }

    void rebuildAllPointsIcosphereMesh()
    {
        ensureMeshSetup();
        allPointsVertices.Clear();
        allPointsTriangles.Clear();

        if (rotatedGridPoints != null && unitIcosphereMesh != null && drawAllPoints)
        {
            Vector3[] srcVerts = unitIcosphereMesh.vertices;
            int[] srcTris = unitIcosphereMesh.triangles;
            float radius = allPointsIcosphereSize * 0.5f;

            int bound = 2 * n;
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

    void highlightPoint()
    {
        point = rotatedGridPoints[pointX, pointY, pointZ];

        mirroredPointX_x = pointX;
        mirroredPointX_y = pointY;
        mirroredPointX_z = pointZ;
    }

    Vector3 getRotatedOffsetPos(Vector3 basePos, int zLayerIndex)
    {
        if (zLayerIndex <= 0) return basePos;

        float angleRad = zLayerIndex * zRotationStepDegrees * Mathf.Deg2Rad;
        Vector3 xyOffset = new Vector3(
            Mathf.Cos(angleRad) * zStackRadius,
            Mathf.Sin(angleRad) * zStackRadius,
            0f
        );
        return basePos + xyOffset;
    }

    void UpdatePrefabInstances()
    {
        if (pointPrefab == null) return;

        if (propBlock == null)
        {
            propBlock = new MaterialPropertyBlock();
        }

        activeCount = 0;
        bool onlyOnce = true;

        if (n >= 2)
        {
            nrGridPointsX = MathF.Round(2f * gridSize * MathF.Sqrt(3f) / 2f);

            float gridDistanceX = rotatedGridPoints[1, 1, 1].x - rotatedGridPoints[0, 0, 0].x;
            float gridDistanceY = rotatedGridPoints[1, 1, 1].y - rotatedGridPoints[0, 0, 0].y;
            float gridDistanceZ = rotatedGridPoints[1, 1, 1].z - rotatedGridPoints[0, 0, 0].z;

            nrGridPointsY = MathF.Round(2f * gridSize * MathF.Sqrt(3f) / 2f * gridDistanceX / gridDistanceY);
            nrGridPointsZ = MathF.Round(2f * gridSize * MathF.Sqrt(3f) / 2f * gridDistanceX / gridDistanceZ);

            int bound = 2 * n;

            for (int x = 0; x < bound; x++)
            {
                for (int y = 0; y < bound; y++)
                {
                    for (int z = 0; z < bound; z++)
                    {
                        Vector3 p = rotatedGridPoints[x, y, z];
                        if (p.x >= -0.01f &&
                            p.y >= -0.01f &&
                            p.z >= -0.01f &&
                            p.x <= (nrGridPointsX + 1) * gridDistanceX + 0.01f &&
                            p.y <= nrGridPointsY * gridDistanceY + 0.01f &&
                            p.z <= nrGridPointsZ * gridDistanceZ + 0.01f)
                        {
                            int colorLayer = 0;

                            if (p.x < 0.01f)
                            {
                                if (p != Vector3.zero || onlyOnce)
                                {
                                    placePoint(getRotatedOffsetPos(p, colorLayer++), pointSize, axisBorderColor);
                                    onlyOnce = false;
                                }
                            }

                            if (p.y < 0.01f)
                            {
                                if (p != Vector3.zero || onlyOnce)
                                {
                                    placePoint(getRotatedOffsetPos(p, colorLayer++), pointSize, axisBorderColor);
                                    onlyOnce = false;
                                }
                            }

                            if (p.z < 0.01f)
                            {
                                if (p != Vector3.zero)
                                {
                                    placePoint(getRotatedOffsetPos(p, colorLayer++), pointSize, axisBorderColor);
                                }
                            }

                            if (p.x > nrGridPointsX * gridDistanceX - 0.1f)
                            {
                                if (p != Vector3.zero)
                                {
                                    placePoint(getRotatedOffsetPos(p, colorLayer++), pointSize, maxXColor);
                                }
                            }

                            if (p.y > nrGridPointsY * gridDistanceY - 0.01f)
                            {
                                if (p != Vector3.zero)
                                {
                                    placePoint(getRotatedOffsetPos(p, colorLayer++), pointSize, maxYColor);
                                }
                            }

                            if (p.z > (nrGridPointsZ - 1) * gridDistanceZ - 0.1f)
                            {
                                if (p != Vector3.zero)
                                {
                                    placePoint(getRotatedOffsetPos(p, colorLayer++), pointSize, maxZAndRowColor);
                                }
                            }
                        }
                    }
                }
            }
        }

        for (int i = activeCount; i < pool.Count; i++)
        {
            if (pool[i] != null && pool[i].activeSelf)
            {
                pool[i].SetActive(false);
            }
        }
    }

    void placePoint(Vector3 worldPos, float diameter, Color color)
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
            else
            {
                pool.Add(obj);
                rendererPool.Add(rend);
            }
        }

        obj.transform.position = worldPos;
        obj.transform.localScale = Vector3.one * diameter;

        if (rend != null)
        {
            rend.GetPropertyBlock(propBlock);
            propBlock.SetColor(BaseColorId, color);
            propBlock.SetColor(ColorId, color);
            rend.SetPropertyBlock(propBlock);
        }

        activeCount++;
    }
}
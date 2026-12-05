using System;
using System.Collections.Generic;
using Unity.Mathematics;
using Unity.VectorGraphics;
using UnityEditor;
using UnityEngine;
using System.IO;
using System.Diagnostics.Contracts;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UIElements;
using System.IO.Compression;




// TODO: add edge cylinders
//
// TODO: cutoff points outside cube (rough cut: maxXdisplay, maxYdisplay, maxZdisplay)
// 
// TODO: -> highlight grid points of current cell !!!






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

    [HideInInspector]
    public int n;

    [Range(1, 20)]
    public int gridSize;

    [Range(1, 4)]
    public int nrRepeatingUnits;

    [Min(1)]
    public int resolution;

    [Header("Grid size (Read-Only)")]
    public float nrGridPointsX;
    public float nrGridPointsY;
    public float nrGridPointsZ;

    [Range(0, 20)]
    public int pointX;
    [Range(0, 20)]
    public int pointY;
    [Range(0, 20)]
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

    public Vector3 testPoint;
    public Vector3 testPointCellVector;
    public Vector3 testPoint1;
    public Vector3 testPoint2;
    public Vector3 testPoint3;
    public Vector3 testPointGradient;
    public Vector3 testPointGradient1;
    public Vector3 testPointGradient2;
    public Vector3 testPointGradient3;
    
    
    
    
    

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
    public Color highlightColor2 = Color.green;
    public Color mirrorColor = new Color(1f, 0.2f, 0f);
    public Color testPointColor = Color.yellow;
    private Color lastTestPointColor;
    private Vector3 lastTestPoint;
    private Vector3 lastCellVector;

    Color lastHighlightColor;
    Color lastHighlightColor2;


    [Header("All-Points Gray Icosphere")]
    public bool drawAllPoints;
    public bool drawGridLines;
    public bool drawAllGradients;
    public float allPointsIcosphereSize = 0.06f;
    public Color allPointsIcosphereColor = new Color(0.55f, 0.55f, 0.55f, 1f);
    public Material allPointsMaterial;
    [Range(1, 20)]
    public int maxPointDisplayIndex;
    

    [Header("Edge Mesh")]
    [Min(0.001f)]
    public float edgeRadius = 0.015f;
    [HideInInspector]
    public int edgeSides = 3;
    public Material edgeMaterial;

    [Header("Gradient Mesh")]
    [Min(0.001f)]
    public float gradientEdgeRadius = 0.015f;
    [HideInInspector]
    public int gradientEdgeSides = 3;
    public Material gradientEdgeMaterial;
    [Range(1, 20)]
    public float maxGradientDisplayIndex;

    [Header("Grid Line Mesh")]
    public Material gridLineMaterial;


    private readonly simplexCompute3DgizmoLogic logic = new simplexCompute3DgizmoLogic();

    private readonly Dictionary<Color, ColorMeshBucket> colorBuckets = new Dictionary<Color, ColorMeshBucket>();

    private ColorMeshBucket testVectorCylinderBucket;

    //private readonly List<GameObject> pool = new List<GameObject>();
    //private readonly List<Renderer> rendererPool =new List<Renderer>();
    private readonly List<simplexCompute3DgizmoLogic.gridEdge> edgesBuffer = new List<simplexCompute3DgizmoLogic.gridEdge>();
    private readonly List<simplexCompute3DgizmoLogic.coloredMarker> markersBuffer = new List<simplexCompute3DgizmoLogic.coloredMarker>();

    private MaterialPropertyBlock propBlock;
    private int activeCount;

    private bool lastDrawAllPoints;
    private bool lastDrawGridLines;
    private bool lastDrawAllGradients;
    private float lastEdgeRadius = -1f;
    private int lastEdgeSides = -1;

    private float lastGradientEdgeRadius = -1f;
    private int lastGradientEdgeSides = -1;
    private float lastMaxGradientIndex = 0f;
    private int lastMaxPointDisplayIndex;
    private int lastNrRepeatingUnits = 0;

    private static readonly int baseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int colorId = Shader.PropertyToID("_Color");

    // cylinder edge mesh data
    private Mesh edgeMesh;
    private MeshFilter edgeMeshFilter;
    private MeshRenderer edgeMeshRenderer;
    private Transform edgeChild;
    private readonly List<Vector3> edgeVertices = new List<Vector3>();
    private readonly List<int> edgeTriangles = new List<int>();

    // gradient cylinder mesh data
    private Mesh gradientMesh;
    private MeshFilter gradientMeshFilter;
    private MeshRenderer gradientMeshRenderer;
    private Transform gradientChild;
    private readonly List<Vector3> gradientVertices = new List<Vector3>();
    private readonly List<int> gradientTriangles = new List<int>();
    
    
    // grid line mesh
    private Mesh gridLineMesh;
    private MeshFilter gridLineMeshFilter;
    private MeshRenderer gridLineMeshRenderer;
    private Transform gridLineChild;
    private readonly List<Vector3> gridLineVertices = new List<Vector3>();
    private readonly List<int> gridLineTriangles = new List<int>();



    // all points gray icosphere mesh data
    private Mesh allPointsMesh;
    private MeshFilter allPointsMeshFilter;
    private MeshRenderer allPointsMeshRenderer;
    private Mesh unitIcosphereMesh;
    private readonly List<Vector3> allPointsVertices = new List<Vector3>();
    private readonly List<int> allPointsTriangles = new List<int>();

    private int lastPointX = -1;
    private int lastPointY = -1;
    private int lastPointZ = -1;
    private List<Vector3> lastHighlightedPoints;
    private List<Vector3> lastHighlightedPoints2;
    
    private List<Vector3> lastMirrorPoints;

    public ComputeShader gridPointsCompute3D;
    public int kernel;

    // compute buffers
    public ComputeBuffer gridPointsBuffer;
    public ComputeBuffer gradientsBuffer;
    public ComputeBuffer gradientTable3Buffer;
    public ComputeBuffer noiseBuffer;

    public float[][] noiseData;
    public Texture2D noiseTexture;

    public float mouseSpeed;
    public float speed;

   



    private void OnEnable()
    {
        lastHighlightedPoints = new List<Vector3>();
        lastHighlightedPoints2 = new List<Vector3>();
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
        if (testVectorCylinderBucket != null && testVectorCylinderBucket.gameObject != null)
        {
            testVectorCylinderBucket.gameObject.SetActive(false);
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

        if (testVectorCylinderBucket != null)
        {
            if (testVectorCylinderBucket.mesh != null)
            {
                if (Application.isPlaying)
                    Destroy(testVectorCylinderBucket.mesh);
                else
                    DestroyImmediate(testVectorCylinderBucket.mesh);
            }

            if (testVectorCylinderBucket.gameObject != null)
            {
                if (Application.isPlaying)
                    Destroy(testVectorCylinderBucket.gameObject);
                else
                    DestroyImmediate(testVectorCylinderBucket.gameObject);
            }

            testVectorCylinderBucket = null;
        }
    }

    private void Start()
    {
        UnityEngine.Cursor.lockState = CursorLockMode.Locked;
        logic.unskew = 1f;
        logic.initConstants();
        logic.updateGrid(n, gridSize, pointX, pointY, pointZ, out _, out _);
        n = logic.N;
        ensureMeshSetup();
        logic.mirrorGradients();

        kernel = gridPointsCompute3D.FindKernel("gridPointsSimplexNoise3D");
        initComputeShader();
    }

    private void Update()
    {
        var keyboard = Keyboard.current;
        var mouse = Mouse.current;

        if (keyboard != null)
        {
            if (keyboard.wKey.isPressed)
            {
                testPoint += speed * new Vector3(0f, 1f, 0f) * Time.deltaTime;
            }
            if (keyboard.sKey.isPressed)
            {
                testPoint -= speed * new Vector3(0f, 1f, 0f) * Time.deltaTime;
            }
            if (keyboard.aKey.isPressed)
            {
                testPoint -= speed * new Vector3(1f, 0f, 0f) * Time.deltaTime;
            }
            if (keyboard.dKey.isPressed)
            {
                testPoint += speed * new Vector3(1f, 0f, 0f) * Time.deltaTime;
            }
            if (keyboard.qKey.isPressed)
            {
                testPoint -= speed * new Vector3(0f, 0f, 1f) * Time.deltaTime;
            }
            if (keyboard.eKey.isPressed)
            {
                testPoint += speed * new Vector3(0f, 0f, 1f) * Time.deltaTime;
            }
            if (keyboard.cKey.isPressed)
            {
                testPoint = new Vector3(0f, 0f, 0f);
            }
        }

        Matrix4x4 rotationMatrix = Matrix4x4.identity;
        rotationMatrix.SetRow(0, new Vector4(logic.row1.x, logic.row1.y, logic.row1.z, 0f));
        rotationMatrix.SetRow(1, new Vector4(logic.row2.x, logic.row2.y, logic.row2.z, 0f));
        rotationMatrix.SetRow(2, new Vector4(logic.row3.x, logic.row3.y, logic.row3.z, 0f));

        Matrix4x4 inverseRotationMatrix = Matrix4x4.Transpose(rotationMatrix);

        // 1. Un-rotate world testPoint into unskewed simplex space
        Vector3 unskewedPoint = inverseRotationMatrix * testPoint;

        // 2. Skew into integer hypercube/simplex-cell coordinates
        float s = (unskewedPoint.x + unskewedPoint.y + unskewedPoint.z) * simplexCompute3DgizmoLogic.F3;

        Vector3 skewedTestPoint = unskewedPoint + s * new Vector3(1f, 1f, 1f);

        // 3. Floor to get the cell's integer origin in skewed space
        Vector3 skewedCellVector = new Vector3(MathF.Floor(skewedTestPoint.x), 
                                               MathF.Floor(skewedTestPoint.y), 
                                               MathF.Floor(skewedTestPoint.z));

        // 4. Unskew the integer cell origin and re-apply rotation
        float t = (skewedCellVector.x + skewedCellVector.y + skewedCellVector.z) * simplexCompute3DgizmoLogic.G3;

        Vector3 unskewedCellOrigin = skewedCellVector - t * new Vector3(1f, 1f, 1f);

        testPointCellVector = rotationMatrix * unskewedCellOrigin; // OK

        int testPointCellIndexX = (int)skewedCellVector.x;
        int testPointCellIndexY = (int)skewedCellVector.y;
        int testPointCellIndexZ = (int)skewedCellVector.z;
        
        testPointGradient = logic.gradients[testPointCellIndexX, testPointCellIndexY, testPointCellIndexZ];
        
        Vector3 t_value_0_cell = testPoint - testPointCellVector;

        Vector3 xyPlaneNormal = Vector3.Cross(logic.rotatedGridPoints[0, 0, 1], logic.rotatedGridPoints[1, 1, 0]);
        Vector3 yzPlaneNormal = Vector3.Cross(logic.rotatedGridPoints[1, 0, 0], logic.rotatedGridPoints[0, 1, 1]);
        Vector3 xzPlaneNormal = Vector3.Cross(logic.rotatedGridPoints[1, 0, 1], logic.rotatedGridPoints[0, 1, 0]);
        
        int i1; int j1; int k1;
        int i2; int j2; int k2;

        if (Vector3.Dot(t_value_0_cell, xyPlaneNormal) < 0f) // x > y  // < test!  // TODO..........................
        {
            if (Vector3.Dot(t_value_0_cell, yzPlaneNormal) < 0f) // y > z // < test
            {
                // X Y Z order
                i1=1; j1=0; k1=0; 
                i2=1; j2=1; k2=0;
            }
            else
            {
                if (Vector3.Dot(t_value_0_cell, xzPlaneNormal) < 0f) // x > z // < test
                {
                    // X Z Y order
                    i1=1; j1=0; k1=0; 
                    i2=1; j2=0; k2=1;
                }
                else
                {
                    // Z X Y order
                    i1=0; j1=0; k1=1; 
                    i2=1; j2=0; k2=1;
                }
            }
        }
        else
        {
            if (Vector3.Dot(t_value_0_cell, yzPlaneNormal) <= 0f) // y < z
            {
                // Z Y X order
                i1=0; j1=0; k1=1; 
                i2=0; j2=1; k2=1;
            }
            else
            {
                if (Vector3.Dot(t_value_0_cell, xzPlaneNormal) <= 0f) // x < z
                {
                    // Y Z X order
                    i1=0; j1=1; k1=0; 
                    i2=0; j2=1; k2=1;
                }
                else
                {
                    // Y X Z order
                    i1=0; j1=1; k1=0; 
                    i2=1; j2=1; k2=0;
                }
            }
        }

        testPoint1 = logic.rotatedGridPoints[testPointCellIndexX + i1, testPointCellIndexY + j1, testPointCellIndexZ + k1];
        testPoint2 = logic.rotatedGridPoints[testPointCellIndexX + i2, testPointCellIndexY + j2, testPointCellIndexZ + k2];
        testPoint3 = logic.rotatedGridPoints[testPointCellIndexX + 1, testPointCellIndexY + 1, testPointCellIndexZ + 1];

        testPointGradient1 = logic.gradients[testPointCellIndexX + i1, testPointCellIndexY + j1, testPointCellIndexZ + k1];
        testPointGradient2 = logic.gradients[testPointCellIndexX + i2, testPointCellIndexY + j2, testPointCellIndexZ + k2];
        testPointGradient3 = logic.gradients[testPointCellIndexX + 1, testPointCellIndexY + 1, testPointCellIndexZ + 1];




        // if (t_value_0_cell.x >= t_value_0_cell.y  ...) // TODO: (2D: if (t_value_0_cell_x * squishFactor * sqrt3 > t_value_0_cell_y)
        // {
        //     if (t_value_0_cell.y >= t_value_0_cell.z)
        //     {
        //         // X Y Z order
        //     }
        //     else
        //     {
        //         if (t_value_0_cell.x >= t_value_0_cell.z)
        //         {
        //             // X Z Y order
        //         }
        //         else
        //         {
        //             // Z X Y order
        //         }
        //     }
        // }
        // else // x < y
        // {
        //     if (t_value_0_cell.y < t_value_0_cell.z)
        //     {
        //         // Z Y X order
        //     }
        //     else
        //     {
        //         if (t_value_0_cell.x < t_value_0_cell.z)
        //         {
        //             // Y Z X order
        //         }
        //         else
        //         {
        //             // Y X Z order
        //         }
        //     }
        // }

        


        // float3 rotated = mul((float3x3)inverseRotationMatrix, p);


        /* float3 p = ((float3)id * imageSize) / (float)resolution;
    //float3 p = imageSize * (float3)(id.x * gridSizeX, id.y * gridSizeY, id.z * gridSizeZ) / (float)resolution;
 
    // un-rotate
    float3 rotated = mul((float3x3)inverseRotationMatrix, p);
    
    // unskew
    float s = (rotated.x + rotated.y + rotated.z) * F3;
    float3 skewed = rotated + s * float3(1.0, 1.0, 1.0);

    int cellIndexX = (int)floor(skewed.x);
    int cellIndexY = (int)floor(skewed.y);
    int cellIndexZ = (int)floor(skewed.z);*/

        //if (mouse != null)
        //{
        //    Vector2 mouseDelta = mouse.delta.ReadValue();
        //    testPoint += mouseSpeed * new Vector3(mouseDelta.x, 0f, mouseDelta.y) * Time.deltaTime;
        //}

        if (float.IsNaN(testPoint.x) == true || float.IsNaN(testPoint.y) == true || float.IsNaN(testPoint.z) == true)
        {
            testPoint = new Vector3(0f, 0f, 0f);
        }

        if (testPoint != lastTestPoint || testPointColor != lastTestPointColor)
        {
            lastTestPoint = testPoint;
            lastTestPointColor = testPointColor;
            rebuildColoredMarkerMeshes();
            rebuildTestVectorCylinderMesh();
        }

        if (testPointCellVector != lastCellVector || testPointColor != lastTestPointColor)
        {
            lastCellVector = testPointCellVector;
            rebuildColoredMarkerMeshes();
            rebuildTestVectorCylinderMesh();
        }



        rebuildAndRender();


    }

    private void initComputeShader()
    {
        gridPointsCompute3D.SetFloat("F3", simplexCompute3DgizmoLogic.F3);
        gridPointsCompute3D.SetFloat("G3", simplexCompute3DgizmoLogic.G3);

        Matrix4x4 rotationMatrix = Matrix4x4.identity;
        rotationMatrix.SetRow(0, new Vector4(logic.row1.x, logic.row1.y, logic.row1.z, 0f));
        rotationMatrix.SetRow(1, new Vector4(logic.row2.x, logic.row2.y, logic.row2.z, 0f));
        rotationMatrix.SetRow(2, new Vector4(logic.row3.x, logic.row3.y, logic.row3.z, 0f));

        Matrix4x4 inverseRotationMatrix = Matrix4x4.Transpose(rotationMatrix);

        gridPointsCompute3D.SetMatrix("inverseRotationMatrix", inverseRotationMatrix);

        if (logic.skewedGridPoints[1, 1, 1].x == 0f)
        {
            Debug.LogError("ERROR: skewedGridPoint111 is zero!");
        }
        Debug.Log("skewedGridPoint111: ( " + logic.skewedGridPoints[1, 1, 1].x + ", " + 
                                             logic.skewedGridPoints[1, 1, 1].y + ", " +  
                                             logic.skewedGridPoints[1, 1, 1].z + " )"); 
                                             // ERROR HERE
        Debug.Log("gridPoint111: ( " + logic.gridPoints[1, 1, 1].x + ", " + 
                                       logic.gridPoints[1, 1, 1].y + ", " +  
                                       logic.gridPoints[1, 1, 1].z + " )"); // ERROR HERE
        gridPointsCompute3D.SetFloat("skewedGridPoint111x", logic.skewedGridPoints[1, 1, 1].x);
        gridPointsCompute3D.SetFloat("skewedGridPoint111y", logic.skewedGridPoints[1, 1, 1].y);
        gridPointsCompute3D.SetFloat("skewedGridPoint111z", logic.skewedGridPoints[1, 1, 1].z);

        gridPointsCompute3D.SetFloat("imageSize", 10f);
        gridPointsCompute3D.SetInt("resolution", resolution);

        gridPointsCompute3D.SetFloat("gridSizeX", logic.nrGridPointsX);
        gridPointsCompute3D.SetFloat("gridSizeY", logic.nrGridPointsY);
        gridPointsCompute3D.SetFloat("gridSizeZ", logic.nrGridPointsZ);
        gridPointsCompute3D.SetInt("n", n);
        
        

        gradientTable3Buffer = new ComputeBuffer(4*3*3, GetStride<int>());
        gradientTable3Buffer.SetData(logic.gradientTable3);
        gridPointsCompute3D.SetBuffer(kernel, "gradientTable3", gradientTable3Buffer);

        // grid points: 2*N * 2*N * 2*N
        Vector3[] flatRotatedGridPoints = flatten3Darray(logic.rotatedGridPoints);

        Debug.Log("n: " + n);
        Debug.Log("flatRotatedGridPoints.Length: " + flatRotatedGridPoints.Length);

        gridPointsBuffer = new ComputeBuffer(2*n * 2*n * 2*n, GetStride<UnityEngine.Vector3>());
        gridPointsBuffer.SetData(flatRotatedGridPoints);
        gridPointsCompute3D.SetBuffer(kernel, "gridPoints", gridPointsBuffer);
        
        // gradients: 2*N * 2*N * 2*N
        Vector3[] flatGradients = flatten3Darray(logic.gradients);
        Debug.Log("flatGradients.Length: " + flatGradients.Length);

        gradientsBuffer = new ComputeBuffer(2*n * 2*n * 2*n, GetStride<UnityEngine.Vector3>());
        gradientsBuffer.SetData(flatGradients);
        gridPointsCompute3D.SetBuffer(kernel, "gradients", gradientsBuffer);

        if (resolution <= 0)
        {
            Debug.LogError("Error: invalid resolution");
            resolution = 10;
        }
        Debug.Log("resolution: " + resolution);
        noiseBuffer = new ComputeBuffer(resolution * resolution * resolution, GetStride<float>());

        int octave = 0;
        noiseData = new float[1][];
        noiseData[octave] = new float[resolution * resolution * resolution];

        noiseBuffer.SetData(noiseData[octave]);
        gridPointsCompute3D.SetBuffer(kernel, "noise", noiseBuffer);

        gridPointsCompute3D.Dispatch(kernel, resolution, resolution, resolution);
        noiseBuffer.GetData(noiseData[octave]);



        // ----
        int z = resolution / 5;
        Color[] colorData = new Color[resolution * resolution];
        

        
        float minNoise = float.MaxValue;
        float maxNoise = float.MinValue;

        for (int y = 0; y < resolution; y++)
        {
            for (int x = 0; x < resolution; x++)
            {
                if (noiseData[0][y * resolution + x] > maxNoise)
                {
                    maxNoise = noiseData[0][y * resolution + x];
                }
                if (noiseData[0][y * resolution + x] < minNoise)
                {
                    minNoise = noiseData[0][y * resolution + x];
                }
            }
        }
        float contrast = 1f / (maxNoise - minNoise);
        Debug.Log("maxNoise: " + maxNoise + ", minNoise: " +minNoise + ", contrast: " + contrast);
        
        for (int y = 0; y < resolution; y++)
        {
            for (int x = 0; x < resolution; x++)
            {
                float noiseValue = noiseData[0][z * resolution * resolution + y * resolution + x];
                colorData[y * resolution + x] = new Color(contrast * noiseValue + 0.5f, 
                                                          contrast * noiseValue + 0.5f, 
                                                          contrast * noiseValue + 0.5f);
            }
        }

        noiseTexture = new Texture2D(resolution, resolution);
        noiseTexture.SetPixels(colorData, 0);
        noiseTexture.Apply(false);

        //export PNG image
        byte[] bytes = noiseTexture.EncodeToPNG();
        var dirPath = Application.dataPath + "/../Assets/SaveImages/";
        if (!Directory.Exists(dirPath))
        {
            Directory.CreateDirectory(dirPath);
        }
        File.WriteAllBytes(dirPath + "3dNoiseSlice" + ".png", bytes);
        Debug.Log("image saved");

        gridPointsBuffer.Release();
        gradientsBuffer.Release();
        gradientTable3Buffer.Release();
        noiseBuffer.Release();
    }

    public static int GetStride<T>()
	{
		return System.Runtime.InteropServices.Marshal.SizeOf(typeof(T));
	}

    private Vector3[] flatten3Darray(Vector3[,,] g)
    {
        Vector3[] flatten = new Vector3[2*n * 2*n * 2*n];

        for (int x = 0; x < 2 * n; x++)
        {
            for (int y = 0; y < 2 * n; y++)
            {
                for (int z = 0; z < 2 * n; z++)
                {
                    flatten[z * 2*n * 2*n + y * 2*n + x] = g[x, y, z];
                }
            }
        }
        return flatten;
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
        

        

        

        


        // edge mesh
        if (edgeChild == null)
        {
            edgeChild = transform.Find("_EdgeCylinders");
            if (edgeChild == null)
            {
                GameObject go = new GameObject("_EdgeCylinders");
                go.transform.SetParent(transform, false);
                edgeChild = go.transform;
            }
        }        
        if (edgeMeshFilter == null)
        {
            edgeMeshFilter = edgeChild.GetComponent<MeshFilter>();
            if (edgeMeshFilter == null)
            {
                edgeMeshFilter = edgeChild.gameObject.AddComponent<MeshFilter>();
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

        // gradient mesh
        if (gradientChild == null)
        {
            gradientChild = transform.Find("_GradientCylinders");
            if (gradientChild == null)
            {
                GameObject go = new GameObject("_GradientCylinders");
                go.transform.SetParent(transform, false);
                gradientChild = go.transform;
            }
        }
        if (gradientMeshFilter == null)
        {
            gradientMeshFilter = gradientChild.GetComponent<MeshFilter>();
            if (gradientMeshFilter == null)
            {
                gradientMeshFilter = gradientChild.gameObject.AddComponent<MeshFilter>();
            }
        }
        if (gradientMeshRenderer == null)
        {
            gradientMeshRenderer = gradientChild.GetComponent<MeshRenderer>();
            if (gradientMeshRenderer == null)
            {
                gradientMeshRenderer = gradientChild.gameObject.AddComponent<MeshRenderer>();
            }
        }
        if (gradientEdgeMaterial != null)
        {
            gradientMeshRenderer.sharedMaterial = gradientEdgeMaterial;
        }
        else if (gradientMeshRenderer.sharedMaterial == null)
        {
            gradientMeshRenderer.sharedMaterial = GetFallbackMaterial();
        }
        if (gradientMesh == null)
        {
            gradientMesh = new Mesh
            {
                name = "gradientCylenderMesh",
                indexFormat = UnityEngine.Rendering.IndexFormat.UInt32
            };
            gradientMesh.MarkDynamic();
        }
        gradientMeshFilter.sharedMesh = gradientMesh;

        // grid line mesh
        if (gridLineChild == null)
        {
            gridLineChild = transform.Find("_GridLineCylinders");
            if (gridLineChild == null)
            {
                GameObject go = new GameObject("_GridLineCylinders");
                go.transform.SetParent(transform, false);
                gridLineChild = go.transform;
            }
        }
        if (gridLineMeshFilter == null)
        {
            gridLineMeshFilter = gridLineChild.GetComponent<MeshFilter>();
            if (gridLineMeshFilter == null)
            {
                gridLineMeshFilter = gridLineChild.gameObject.AddComponent<MeshFilter>();
            }
        }
        if (gridLineMeshRenderer == null)
        {
            gridLineMeshRenderer = gridLineChild.GetComponent<MeshRenderer>();
            if (gridLineMeshRenderer == null)
            {
                gridLineMeshRenderer = gridLineChild.gameObject.AddComponent<MeshRenderer>();
            }
        }
        if (gridLineMaterial != null)
        {
            gridLineMeshRenderer.sharedMaterial = gradientEdgeMaterial;
        }
        else if (gridLineMeshRenderer.sharedMaterial == null)
        {
            gridLineMeshRenderer.sharedMaterial = GetFallbackMaterial();
        }
        if (gridLineMesh == null)
        {
            gridLineMesh = new Mesh
            {
                name = "gridLineMesh",
                indexFormat = UnityEngine.Rendering.IndexFormat.UInt32
            };
            gridLineMesh.MarkDynamic();
        }
        gridLineMeshFilter.sharedMesh = gridLineMesh;
       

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

        logic.mirrorGradients();

        n = logic.N;
        logic.gridSize = gridSize;
        logic.nrRepeatingUnits = nrRepeatingUnits;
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
            logic.highlightedPoints2 != lastHighlightedPoints2 ||
            logic.mirrorPoints != lastMirrorPoints;

        bool edgeStyleChanged = !Mathf.Approximately(edgeRadius, lastEdgeRadius) || edgeSides != lastEdgeSides;
        
        bool gradientEdgeStyleChanged = !Mathf.Approximately(gradientEdgeRadius, lastGradientEdgeRadius) || gradientEdgeSides != lastGradientEdgeSides || maxGradientDisplayIndex != lastMaxGradientIndex || maxPointDisplayIndex != lastMaxPointDisplayIndex;

        bool allPointsToggleChanged = drawAllPoints != lastDrawAllPoints || drawAllGradients != lastDrawAllGradients || drawGridLines != lastDrawGridLines;

        bool markersChanged =
            gridChanged ||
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
            highlightColor != lastHighlightColor || 
            highlightColor2 != lastHighlightColor2 ||
            maxGradientDisplayIndex != lastMaxGradientIndex ||
            maxPointDisplayIndex != lastMaxPointDisplayIndex ||
            gradientEdgeSides != lastGradientEdgeSides || 
            gradientEdgeRadius != lastGradientEdgeRadius || 
            nrRepeatingUnits != lastNrRepeatingUnits;
               

        if (markersChanged)
        {
            rebuildColoredMarkerMeshes();
            lastPointX = pointX;
            lastPointY = pointY;
            lastPointZ = pointZ;
            lastHighlightedPoints = logic.highlightedPoints;
            lastHighlightedPoints2 = logic.highlightedPoints2;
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
            lastHighlightColor2 = highlightColor2;
            lastMaxGradientIndex = maxGradientDisplayIndex;
            lastMaxPointDisplayIndex = maxPointDisplayIndex;
            lastGradientEdgeSides = gradientEdgeSides;
            lastGradientEdgeRadius = gradientEdgeRadius;
            lastNrRepeatingUnits = nrRepeatingUnits;
        }

        if (gridChanged || logicBoundsChanged || edgeStyleChanged || allPointsToggleChanged)
        {
            rebuildEdgeMesh();
            rebuildGradientMesh();
            rebuildAllPointsIcosphereMesh();
            rebuildGridLineMesh();
            lastEdgeRadius = edgeRadius;
            lastEdgeSides = edgeSides;
            lastGradientEdgeRadius = gradientEdgeRadius;
            lastMaxGradientIndex = maxGradientDisplayIndex;
            lastGradientEdgeSides = gradientEdgeSides;
            lastDrawAllPoints = drawAllPoints;
            lastDrawAllGradients = drawAllGradients;
            lastDrawGridLines = drawGridLines;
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

    private void addGridEdgeCylinder(Vector3 a, Vector3 b)
    {
        Vector3 delta = b - a;
        float length = delta.magnitude;
        if (length < 1e-5f) return;
        
        Vector3 dir = delta / length;
        Quaternion rot = Quaternion.FromToRotation(Vector3.up, dir);

        int sides = Mathf.Max(3, edgeSides);
        int baseVertexCount = gridLineVertices.Count;

        for (int ring = 0; ring < 2; ring++)
        {
            Vector3 center = ring == 0 ? a : b;
            for (int i = 0; i < sides; i++)
            {
                float angle = (i / (float)sides) * Mathf.PI * 2f;
                Vector3 localOffset = new Vector3(Mathf.Cos(angle) * edgeRadius, 0f, Mathf.Sin(angle) * edgeRadius);
                gridLineVertices.Add(center + rot * localOffset);
            }
        }

        for (int i = 0; i < sides; i++)
        {
            int next = (i + 1) % sides;

            int b0 = baseVertexCount + i;
            int b1 = baseVertexCount + next;
            int t0 = baseVertexCount + sides + i;
            int t1 = baseVertexCount + sides + next;

            gridLineTriangles.Add(b0);
            gridLineTriangles.Add(t0);
            gridLineTriangles.Add(t1);

            gridLineTriangles.Add(b0);
            gridLineTriangles.Add(t1);
            gridLineTriangles.Add(b1);
        }
    }

    private void addGradientEdgeCylinder(Vector3 a, Vector3 b)
    {
        Vector3 delta = b - a;
        float length = delta.magnitude;
        if (length < 1e-5f) return;
        
        Vector3 dir = delta / length;
        Quaternion rot = Quaternion.FromToRotation(Vector3.up, dir);

        int sides = Mathf.Max(3, edgeSides);
        int baseVertexCount = gradientVertices.Count;

        for (int ring = 0; ring < 2; ring++)
        {
            Vector3 center = ring == 0 ? a : b;
            for (int i = 0; i < sides; i++)
            {
                float angle = (i / (float)sides) * Mathf.PI * 2f;
                Vector3 localOffset = new Vector3(Mathf.Cos(angle) * gradientEdgeRadius, 0f, Mathf.Sin(angle) * gradientEdgeRadius);
                gradientVertices.Add(center + rot * localOffset);
            }
        }

        for (int i = 0; i < sides; i++)
        {
            int next = (i + 1) % sides;

            int b0 = baseVertexCount + i;
            int b1 = baseVertexCount + next;
            int t0 = baseVertexCount + sides + i;
            int t1 = baseVertexCount + sides + next;

            gradientTriangles.Add(b0);
            gradientTriangles.Add(t0);
            gradientTriangles.Add(t1);

            gradientTriangles.Add(b0);
            gradientTriangles.Add(t1);
            gradientTriangles.Add(b1);
        }
    }

    private void rebuildEdgeMesh()
    {
        ensureMeshSetup();
        edgeVertices.Clear();
        edgeTriangles.Clear();

        logic.mirrorGradients();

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

    private void rebuildGradientMesh()
    {
        ensureMeshSetup();
        gradientVertices.Clear();
        gradientTriangles.Clear();
        

        Vector3[,,] rotatedGridPoints = logic.rotatedGridPoints;
        Vector3[,,] gradients = logic.gradients;
        if (rotatedGridPoints != null && gradients != null && drawAllGradients)
        {
            int bound = 2 * logic.N;
            if (bound > (int)maxGradientDisplayIndex)
            {
                bound = (int)maxGradientDisplayIndex;
            }
            for (int x = 0; x < bound; x++)
            {
                for (int y = 0; y < bound; y++)
                {
                    for (int z = 0; z < bound; z++)
                    {
                        Vector3 center = rotatedGridPoints[x, y, z];
                        addGradientEdgeCylinder(center, center + gradients[x, y, z] * 0.2f);
                    }
                }
            }
        }

        gradientMesh.Clear();
        gradientMesh.SetVertices(gradientVertices);
        gradientMesh.SetTriangles(gradientTriangles, 0, true);
        gradientMesh.RecalculateNormals();
        gradientMesh.RecalculateBounds();
    }

    private void rebuildGridLineMesh()
    {
        ensureMeshSetup();
        allPointsVertices.Clear();
        allPointsTriangles.Clear();

        gridLineVertices.Clear();
        gridLineTriangles.Clear();

        Vector3[,,] rotatedGridPoints = logic.rotatedGridPoints;
        if (rotatedGridPoints != null && unitIcosphereMesh != null && drawAllPoints)
        {
            int bound = 2 * logic.N;
            if (bound > maxGradientDisplayIndex)
            {
                bound = (int)maxGradientDisplayIndex;
            }
            for (int x = 0; x < bound; x++)
            {
                for (int y = 0; y < bound; y++)
                {
                    for (int z = 0; z < bound; z++)
                    {
                        Vector3 a = rotatedGridPoints[x, y, z];
                        if (x < bound - 1)
                        {
                            Vector3 b = rotatedGridPoints[x + 1, y, z];
                            addGridEdgeCylinder(a, b);
                        }
                        if (y < bound - 1)
                        {
                            Vector3 b = rotatedGridPoints[x, y + 1, z];
                            addGridEdgeCylinder(a, b);
                        }
                        if (z < bound - 1)
                        {
                            Vector3 b = rotatedGridPoints[x, y, z + 1];
                            addGridEdgeCylinder(a, b);
                        }
                    }
                }
            }
        }

        gridLineMesh.Clear();
        gridLineMesh.SetVertices(gridLineVertices);
        gridLineMesh.SetTriangles(gridLineTriangles, 0, true);
        gridLineMesh.RecalculateNormals();
        gridLineMesh.RecalculateBounds();

    }

    private void rebuildAllPointsIcosphereMesh()
    {
        ensureMeshSetup();
        allPointsVertices.Clear();
        allPointsTriangles.Clear();

        Vector3[,,] rotatedGridPoints = logic.rotatedGridPoints;
        Vector3[,,] gradients = logic.gradients;
        if (rotatedGridPoints != null && unitIcosphereMesh != null && drawAllPoints)
        {
            Vector3[] srcVerts = unitIcosphereMesh.vertices;
            int[] srcTris = unitIcosphereMesh.triangles;
            float radius = allPointsIcosphereSize * 0.5f;

            int bound = 2 * logic.N;
            if (bound > maxGradientDisplayIndex)
            {
                bound = (int)maxGradientDisplayIndex;
            }
            for (int x = 0; x < bound; x++)
            {
                for (int y = 0; y < bound; y++)
                {
                    for (int z = 0; z < bound; z++)
                    {
                        Vector3 center = rotatedGridPoints[x, y, z];
                        int vStart = allPointsVertices.Count;

                        addGradientEdgeCylinder(center, center + gradients[x, y, z] * 0.4f);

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

    private void appendCylinderToBucket(
    ColorMeshBucket bucket,
    Vector3 a,
    Vector3 b,
    float radius,
    int sides)
{
    Vector3 delta = b - a;
    float length = delta.magnitude;
    if (length < 1e-5f) return;

    Vector3 dir = delta / length;
    Quaternion rot = Quaternion.FromToRotation(Vector3.up, dir);

    int ringSides = Mathf.Max(3, sides);
    int baseVertexCount = bucket.vertices.Count;

    for (int ring = 0; ring < 2; ring++)
    {
        Vector3 center = ring == 0 ? a : b;
        for (int i = 0; i < ringSides; i++)
        {
            float angle = (i / (float)ringSides) * Mathf.PI * 2f;
            Vector3 localOffset = new Vector3(
                Mathf.Cos(angle) * radius,
                0f,
                Mathf.Sin(angle) * radius
            );
            bucket.vertices.Add(center + rot * localOffset);
        }
    }

    for (int i = 0; i < ringSides; i++)
    {
        int next = (i + 1) % ringSides;

        int b0 = baseVertexCount + i;
        int b1 = baseVertexCount + next;
        int t0 = baseVertexCount + ringSides + i;
        int t1 = baseVertexCount + ringSides + next;

        bucket.triangles.Add(b0);
        bucket.triangles.Add(t0);
        bucket.triangles.Add(t1);

        bucket.triangles.Add(b0);
        bucket.triangles.Add(t1);
        bucket.triangles.Add(b1);
    }

    bucket.markerCount++;
}

private void rebuildTestVectorCylinderMesh()
{
    ensureMeshSetup();
    Material sharedMat = GetColoredPointsMaterial();

    if (testVectorCylinderBucket == null ||
        testVectorCylinderBucket.gameObject == null ||
        !testVectorCylinderBucket.gameObject.name.EndsWith(ColorUtility.ToHtmlStringRGBA(testPointColor)))
    {
        if (testVectorCylinderBucket != null && testVectorCylinderBucket.gameObject != null)
        {
            if (Application.isPlaying)
                Destroy(testVectorCylinderBucket.gameObject);
            else
                DestroyImmediate(testVectorCylinderBucket.gameObject);
        }
        testVectorCylinderBucket = new ColorMeshBucket(
            transform,
            testPointColor,
            sharedMat,
            baseColorId,
            colorId
        );
    }
    else if (sharedMat != null && testVectorCylinderBucket.meshRenderer.sharedMaterial != sharedMat)
    {
        testVectorCylinderBucket.meshRenderer.sharedMaterial = sharedMat;
    }

    testVectorCylinderBucket.vertices.Clear();
    testVectorCylinderBucket.triangles.Clear();
    testVectorCylinderBucket.markerCount = 0;

    float cylinderRadius = edgeRadius > 0f ? edgeRadius : 0.015f;
    int sides = Mathf.Max(3, edgeSides);
    appendCylinderToBucket(testVectorCylinderBucket, testPointCellVector, testPoint, cylinderRadius, sides);
    //appendCylinderToBucket(testVectorCylinderBucket, testPointCellVector + logic.rotatedGridPoints[1, 0, 0], testPoint, cylinderRadius, sides);
    //appendCylinderToBucket(testVectorCylinderBucket, testPointCellVector + logic.rotatedGridPoints[0, 1, 0], testPoint, cylinderRadius, sides);
    //appendCylinderToBucket(testVectorCylinderBucket, testPointCellVector + logic.rotatedGridPoints[0, 0, 1], testPoint, cylinderRadius, sides);

    appendCylinderToBucket(testVectorCylinderBucket, testPoint1, testPoint, cylinderRadius, sides);
    appendCylinderToBucket(testVectorCylinderBucket, testPoint2, testPoint, cylinderRadius, sides);
    appendCylinderToBucket(testVectorCylinderBucket, testPoint3, testPoint, cylinderRadius, sides);
    
    

    bool hasCylinder = testVectorCylinderBucket.markerCount > 0;
    if (testVectorCylinderBucket.gameObject.activeSelf != hasCylinder)
    {
        testVectorCylinderBucket.gameObject.SetActive(hasCylinder);
    }

    testVectorCylinderBucket.mesh.Clear();
    if (hasCylinder)
    {
        testVectorCylinderBucket.mesh.SetVertices(testVectorCylinderBucket.vertices);
        testVectorCylinderBucket.mesh.SetTriangles(testVectorCylinderBucket.triangles, 0, true);
        testVectorCylinderBucket.mesh.RecalculateNormals();
        testVectorCylinderBucket.mesh.RecalculateBounds();
    }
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
            float maxPos = MathF.Max(marker.position.x, MathF.Max(marker.position.y, marker.position.z));
            if (maxPos < maxPointDisplayIndex)
            {
                appendIcosphereToBucket(bucket, marker.position, marker.diameter, srcVerts, srcTris);
            }
        }

        if (logic.rotatedGridPoints != null)
        {
            ColorMeshBucket highlightBucket = getOrCreateBucket(highlightColor, sharedMat);
            foreach (Vector3 p in logic.highlightedPoints)
            {
                float maxPos = MathF.Max(p.x, MathF.Max(p.y, p.z));
                if (maxPos < maxPointDisplayIndex)
                {
                    appendIcosphereToBucket(highlightBucket, p, pointSize * 2f, srcVerts,   srcTris);
                }
            }
            ColorMeshBucket highlightBucket2 = getOrCreateBucket(highlightColor2, sharedMat);
            foreach (Vector3 p in logic.highlightedPoints2)
            {
                float maxPos = MathF.Max(p.x, MathF.Max(p.y, p.z));
                if (maxPos < maxPointDisplayIndex)
                {
                    appendIcosphereToBucket(highlightBucket2, p, pointSize * 0.8f, srcVerts, srcTris);
                }
            }
        }

        if (logic.mirrorPoints != null)
        {
            ColorMeshBucket mirrorBucket = getOrCreateBucket(mirrorColor, sharedMat);
            foreach (Vector3 p in logic.mirrorPoints)
            {
                float maxPos = MathF.Max(p.x, MathF.Max(p.y, p.z));
                if (maxPos < maxPointDisplayIndex)
                {
                    appendIcosphereToBucket(mirrorBucket, p, pointSize * 1.1f, srcVerts, srcTris);
                }
            }
        }

        ColorMeshBucket testPointBucket = getOrCreateBucket(testPointColor, sharedMat);
        appendIcosphereToBucket(testPointBucket, testPoint, pointSize * 1.5f, srcVerts, srcTris);
        //appendIcosphereToBucket(testPointBucket, cellVector, pointSize * 1.5f, srcVerts, srcTris);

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
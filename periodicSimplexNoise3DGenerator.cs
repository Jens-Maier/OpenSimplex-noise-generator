using System;
using UnityEngine;
using System.IO;

public sealed class PeriodicSimplexNoise3DGenerator : MonoBehaviour
{
    private const int ThreadGroupSize = 8;
    private const int GradientTableSize = 256;

    private static readonly Vector3[] BaseGradients =
    {
        new( 1,  1,  0), new(-1,  1,  0), new( 1, -1,  0), new(-1, -1,  0),
        new( 1,  0,  1), new(-1,  0,  1), new( 1,  0, -1), new(-1,  0, -1),
        new( 0,  1,  1), new( 0, -1,  1), new( 0,  1, -1), new( 0, -1, -1),
        new( 1,  1,  1), new(-1,  1,  1), new( 1, -1,  1), new( 1,  1, -1)
    };

    [Header("Compute Assets")]
    [SerializeField] private ComputeShader computeShader;

    [Header("Cubic Domain & Period")]
    [Min(8)]
    [SerializeField] private int resolution = 64;

    [Tooltip("Lattice period (multiple of 6 recommended, e.g., 6, 12, 24).")]
    [SerializeField] private int period = 12;

    [Min(0.001f)]
    [SerializeField] private float domainLength = 1.0f;

    [SerializeField] private int seed = 1337;

    [Header("Output")]
    [SerializeField] private FilterMode filterMode = FilterMode.Bilinear;
    [SerializeField] private bool generateOnStart = true;

    public RenderTexture OutputTexture { get; private set; }

    private ComputeBuffer _gradientBuffer;
    private int _kernelIndex;

    private void Awake()
    {
        if (computeShader == null)
            throw new InvalidOperationException("Assign a ComputeShader on PeriodicSimplexNoise3DGenerator.");

        _kernelIndex = computeShader.FindKernel("CSMain");
        _gradientBuffer = new ComputeBuffer(GradientTableSize, sizeof(float) * 3);
        UploadGradients(seed);
    }

    private void Start()
    {
        if (generateOnStart)
        {
            Generate();

            SaveSliceToPng(Path.Combine(Application.dataPath, "Exports/slice_0.png"), sliceIndex: 0);

            // Or save all slices in an 8-column grid to Assets/Exports/volume_atlas.png
            //SaveAtlasToPng(Path.Combine(Application.dataPath, "Exports/volume_atlas.png"), columns: 8);
        }
    }

    private void OnValidate()
    {
        if (period < 6)
            period = 6;
        else if (period % 6 != 0)
            period = Mathf.Max(6, Mathf.RoundToInt(period / 6f) * 6);
    }

    public void Generate()
    {
        EnsureRenderTexture();
        UploadGradients(seed);

        computeShader.SetInt("_Resolution", resolution);
        computeShader.SetInt("_Period", period);
        computeShader.SetFloat("_DomainLength", domainLength);
        computeShader.SetBuffer(_kernelIndex, "_Gradients", _gradientBuffer);
        computeShader.SetTexture(_kernelIndex, "_Result", OutputTexture);

        int groups = Mathf.CeilToInt(resolution / (float)ThreadGroupSize);
        computeShader.Dispatch(_kernelIndex, groups, groups, groups);
    }

    private void EnsureRenderTexture()
    {
        if (OutputTexture != null &&
            (OutputTexture.width != resolution ||
             OutputTexture.height != resolution ||
             OutputTexture.volumeDepth != resolution))
        {
            OutputTexture.Release();
            Destroy(OutputTexture);
            OutputTexture = null;
        }

        if (OutputTexture == null)
        {
            OutputTexture = new RenderTexture(resolution, resolution, 0, RenderTextureFormat.RFloat)
            {
                dimension = UnityEngine.Rendering.TextureDimension.Tex3D,
                volumeDepth = resolution,
                enableRandomWrite = true,
                filterMode = filterMode,
                wrapMode = TextureWrapMode.Repeat,
                name = $"PeriodicSimplex3D_{resolution}_P{period}"
            };
            OutputTexture.Create();
        }
        else
        {
            OutputTexture.filterMode = filterMode;
            OutputTexture.wrapMode = TextureWrapMode.Repeat;
        }
    }

    private void UploadGradients(int currentSeed)
    {
        if (_gradientBuffer == null)
            return;

        var rng = new System.Random(currentSeed);
        var table = new Vector3[GradientTableSize];

        for (int i = 0; i < GradientTableSize; i++)
        {
            Vector3 g = BaseGradients[i % BaseGradients.Length].normalized;
            table[i] = g;
        }

        for (int i = GradientTableSize - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (table[i], table[j]) = (table[j], table[i]);
        }

        _gradientBuffer.SetData(table);
    }

    private void OnDestroy()
    {
        if (_gradientBuffer != null)
        {
            _gradientBuffer.Release();
            _gradientBuffer = null;
        }

        if (OutputTexture != null)
        {
            OutputTexture.Release();
            Destroy(OutputTexture);
            OutputTexture = null;
        }
    }

    public void SaveSliceToPng(string filePath, int sliceIndex = 0)
    {
        if (OutputTexture == null)
            Generate();

        int clampedZ = Mathf.Clamp(sliceIndex, 0, resolution - 1);
        var sliceTex = ReadSliceToTexture2D(clampedZ);

        WritePng(filePath, sliceTex);
        Destroy(sliceTex);
    }

    public void SaveAtlasToPng(string filePath, int columns = 8)
    {
        if (OutputTexture == null)
            Generate();

        int cols = Mathf.Max(1, columns);
        int rows = Mathf.CeilToInt(resolution / (float)cols);

        var atlasTex = new Texture2D(cols * resolution, rows * resolution, TextureFormat.RGBA32, false);

        for (int z = 0; z < resolution; z++)
        {
            Texture2D sliceTex = ReadSliceToTexture2D(z);

            int col = z % cols;
            int rowFromTop = z / cols;
            int destX = col * resolution;
            int destY = (rows - 1 - rowFromTop) * resolution;

            atlasTex.SetPixels(destX, destY, resolution, resolution, sliceTex.GetPixels());
            Destroy(sliceTex);
        }

        atlasTex.Apply();
        WritePng(filePath, atlasTex);
        Destroy(atlasTex);
    }

    private Texture2D ReadSliceToTexture2D(int zSlice)
    {
        // Copy one 2D slice out of the 3D RenderTexture into a 2D RenderTexture
        var temp2D = RenderTexture.GetTemporary(resolution, resolution, 0, RenderTextureFormat.RFloat);
        Graphics.CopyTexture(OutputTexture, zSlice, 0, temp2D, 0, 0);

        RenderTexture previousActive = RenderTexture.active;
        RenderTexture.active = temp2D;

        var readTex = new Texture2D(resolution, resolution, TextureFormat.RFloat, false);
        readTex.ReadPixels(new Rect(0, 0, resolution, resolution), 0, 0);
        readTex.Apply();

        RenderTexture.active = previousActive;
        RenderTexture.ReleaseTemporary(temp2D);

        // Remap [-1, 1] simplex values to [0, 1] grayscale for 8-bit PNG output
        Color[] rawPixels = readTex.GetPixels();
        var pngTex = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false);
        var outPixels = new Color[rawPixels.Length];

        for (int i = 0; i < rawPixels.Length; i++)
        {
            float v = Mathf.Clamp01(rawPixels[i].r * 0.5f + 0.5f);
            outPixels[i] = new Color(v, v, v, 1.0f);
        }

        Destroy(readTex);
        pngTex.SetPixels(outPixels);
        pngTex.Apply();
        return pngTex;
    }

    private static void WritePng(string filePath, Texture2D tex)
    {
        string fullPath = Path.GetFullPath(filePath);
        string directory = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        byte[] pngBytes = tex.EncodeToPNG();
        File.WriteAllBytes(fullPath, pngBytes);
        Debug.Log($"Saved periodic simplex noise PNG to: {fullPath}");
    }
}
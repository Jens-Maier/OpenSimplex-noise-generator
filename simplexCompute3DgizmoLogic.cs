using System;
using System.Collections.Generic;
using NUnit.Framework.Interfaces;
using UnityEngine;
using UnityEngine.AI;

public class simplexCompute3DgizmoLogic
{
    public readonly struct gridEdge
    {
        public readonly Vector3 start;
        public readonly Vector3 end;

        public gridEdge(Vector3 s, Vector3 e)
        {
            start = s;
            end = e;
        }
    }

    public readonly struct coloredMarker
    {
        public readonly Vector3 position;
        public readonly float diameter;
        public readonly Color color;

        public coloredMarker(Vector3 p, float d, Color c)
        {
            position = p;
            diameter = d;
            color = c;
        }
    }

    // TODO: mirror second layer xz plane!


    public int N;
    public int gridSize;
    public int nrRepeatingUnits;
    public float unskew = 1f;

    public float nrGridPointsX;
    public float nrGridPointsY;
    public float nrGridPointsZ;

    public float gridDistanceX;
    public float gridDistanceY;
    public float gridDistanceZ;
    
    public int pointX;
    public int pointY;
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
    
    public int point_100_x;
    public int point_100_y;
    public int point_100_z;
    public int mirrorPoint_010_x;
    public int mirrorPoint_010_y;
    public int mirrorPoint_010_z;
    public int point_001_x;
    public int point_001_y;
    public int point_001_z;
    
    public List<Vector3> highlightedPoints;
    public List<Vector3> highlightedPoints2;
    public List<Vector3> mirrorPoints;
    
    public Vector3 mirroredPointX;
    public Vector3 mirroredPointY;
    public Vector3 mirroredPointZ;

    public Vector3[,,] gridPoints;
    public Vector3[,,] skewedGridPoints;
    public Vector3[,,] unskewedGridPoints;
    public Vector3[,,] rotatedGridPoints;
    public Vector3[,,] gradients;

    public static float F3;
    public static float G3;
    public static float invSqrt2;
    public static float invSqrt3;
    public static float invSqrt6;

    public Vector3 row1;
    public Vector3 row2;
    public Vector3 row3;
    
    private int lastN = -1;
    private int lastGridSize = -1;
    private float lastUnskew = float.NaN;
    private int lastNrRepeatingUnits = -1;

    public uint seed;

    uint[] p;

    uint[] permutationTable;
        
    public int[] gradientTable3;

    public simplexCompute3DgizmoLogic()
    {
        initConstants();
    }

    public void initConstants()
    {
        F3 = 1f / 3f;
        G3 = 1f / 6f;
        invSqrt2 = 1f / MathF.Sqrt(2f);
        invSqrt3 = 1f / MathF.Sqrt(3f);
        invSqrt6 = 1f / MathF.Sqrt(6f);
        
        row1 = new Vector3( 5f / 3f * invSqrt3, 
                           -1f / 3f * invSqrt3, 
                           -1f / 3f * invSqrt3);

        row2 = new Vector3( 1f / 3f * invSqrt2, 
                            4f / 3f * invSqrt2, 
                            1f / 3f * invSqrt2);
        
        row3 = new Vector3( 1f / 3f * invSqrt6, 
                           -2f / 3f * invSqrt6, 
                            7f / 3f * invSqrt6);
        
        mirroredPointX = Vector3.zero;
        mirroredPointY = Vector3.zero;
        mirroredPointZ = Vector3.zero;

        //https://muugumuugu.github.io/bOOkshelF/generative%20art/simplexnoise.pdf
        p = new uint[] {151,160,137,91,90,15,
                131,13,201,95,96,53,194,233,7,225,140,36,103,30,69,142,8,99,37,240,21,10,23,
                190, 6,148,247,120,234,75,0,26,197,62,94,252,219,203,117,35,11,32,57,177,33,
                88,237,149,56,87,174,20,125,136,171,168, 68,175,74,165,71,134,139,48,27,166,
                77,146,158,231,83,111,229,122,60,211,133,230,220,105,92,41,55,46,245,40,244,
                102,143,54, 65,25,63,161, 1,216,80,73,209,76,132,187,208, 89,18,169,200,196,
                135,130,116,188,159,86,164,100,109,198,173,186, 3,64,52,217,226,250,124,123,
                5,202,38,147,118,126,255,82,85,212,207,206,59,227,47,16,58,17,182,189,28,42,
                223,183,170,213,119,248,152, 2,44,154,163, 70,221,153,101,155,167, 43,172,9,
                129,22,39,253, 19,98,108,110,79,113,224,232,178,185, 112,104,218,246,97,228,
                251,34,242,193,238,210,144,12,191,179,162,241, 81,51,145,235,249,14,239,107,
                49,192,214, 31,181,199,106,157,184, 84,204,176,115,121,50,45,127, 4,150,254,
                138,236,205,93,222,114,67,29,24,72,243,141,128,195,78,66,215,61,156,180};

        permutationTable = new uint[512];
        for(int i=0; i<512; i++) 
        {
            permutationTable[i]=p[i & 255]; 
        }

        gradientTable3 = new int[] {1,1,0, -1,1,0, 1,-1,0, -1,-1,0,
                                    1,0,1, -1,0,1, 1,0,-1, -1,0,-1,
                                    0,1,1, 0,-1,1, 0,1,-1,  0,-1,-1};
    }

    public Vector3 rotateByR(Vector3 v)
    {
        return new Vector3(Vector3.Dot(row1, v), 
                           Vector3.Dot(row2, v), 
                           Vector3.Dot(row3, v));
    }

    uint hash(uint a)
    {
        // uint32_t hash( uint32_t a)
         a = (a ^ 61) ^ (a >> 16);
         a = a + (a << 3);
         a = a ^ (a >> 4);
         a = a * 0x27d4eb2d;
         a = a ^ (a >> 15);
         return a; // https://burtleburtle.net/bob/hash/integer.html
    }

    public void updateGrid(int n, int gridSize, int pointX, int pointY, int pointZ, out bool gridChanged, out bool boundsChanged)
    {
        N = Mathf.Max(1, n);
        N = Mathf.Max(n, 3 * gridSize);

        int maxIndex = 2 * N - 1;
        pointX = Mathf.Clamp(pointX, 0, maxIndex);
        pointY = Mathf.Clamp(pointY, 0, maxIndex);
        pointZ = Mathf.Clamp(pointZ, 0, maxIndex);

        gridChanged = N != lastN || gridSize != lastGridSize || !Mathf.Approximately(unskew, lastUnskew) || rotatedGridPoints == null || nrRepeatingUnits != lastNrRepeatingUnits;
        boundsChanged = gridChanged || gridSize != lastGridSize;

        if (gridChanged)
        {
            initConstants();
            int size = 2 * N;

            gridPoints = new Vector3[size, size, size];
            skewedGridPoints = new Vector3[size, size, size];
            unskewedGridPoints = new Vector3[size, size, size];
            rotatedGridPoints = new Vector3[size, size, size];
            gradients = new Vector3[size, size, size];

            for (int x = 0; x <  N; x++)
            {
                for (int y = 0; y <  N; y++)
                {
                    for (int z = 0; z < N; z++) 
                    {
                        Vector3 p = new Vector3(x, y, z);
                        gridPoints[x, y, z] = p;
                        float s = (p.x + p.y + p.z) * G3;

                        skewedGridPoints[x, y, z] = p;
                        unskewedGridPoints[x, y, z] = p - unskew * s * Vector3.one;
                        rotatedGridPoints[x, y, z] = rotateByR(unskewedGridPoints[x, y, z]);

                        uint hashValue1 = hash(seed);
                        uint hashValue2 = hash(seed + hashValue1 + 432542323);
                        uint hashValue3 = hash(seed + hashValue2 + 383234263);

                        uint ii = ((uint)x + hashValue1) & 255;
                        uint jj = ((uint)y + hashValue2) & 255;
                        uint kk = ((uint)z + hashValue3) & 255;
                        uint gradientIndex0 = permutationTable[ii + permutationTable[jj + permutationTable[kk]]] % 12;

                        gradients[x, y, z] = new Vector3(gradientTable3[gradientIndex0 * 3 + 0], 
                                                         gradientTable3[gradientIndex0 * 3 + 1], 
                                                         gradientTable3[gradientIndex0 * 3 + 2]);
                    }
                }
            }

            lastN = N;
            lastUnskew = unskew;
        }

        if (boundsChanged)
        {
            computeGridMetrices();
            lastGridSize = gridSize;
        }

        highlightPoint();
    }

    public Vector3 repeatingUnitSize
    {
        get
        {

            float sx = 0f;
            float sy = 0f;
            float sz = 0f;
            
            return new Vector3(sx, sy, sz);
        }
    }

    public void computeGridMetrices()
    {
        if (N < 2 || rotatedGridPoints == null)
        {
            nrGridPointsX = 0f;
            nrGridPointsY = 0f;
            nrGridPointsZ = 0f;
            gridDistanceX = 0f;
            gridDistanceY = 0f;
            gridDistanceZ = 0f;
            return;
        }

        nrGridPointsX = gridSize * 3;
        nrGridPointsY = gridSize * 4;
        nrGridPointsZ = gridSize * 3;

        gridDistanceX = rotatedGridPoints[1, 1, 1].x - rotatedGridPoints[0, 0, 0].x;
        gridDistanceY = rotatedGridPoints[1, 1, 1].y - rotatedGridPoints[0, 0, 0].y;
        gridDistanceZ = rotatedGridPoints[1, 1, 1].z - rotatedGridPoints[0, 0, 0].z;

    }

    public void highlightPoint()
    {
        if (rotatedGridPoints == null) return;
        if (highlightedPoints == null) highlightedPoints = new List<Vector3>();
        highlightedPoints.Clear();

        if (highlightedPoints2 == null) highlightedPoints2 = new List<Vector3>();
        highlightedPoints2.Clear();

        highlightedPoints.Add(rotatedGridPoints[pointX, pointY, pointZ]);
        highlightedPoints.Add(rotatedGridPoints[0, 0, 0]);
        //mirroredPointX_x = pointX;
        //mirroredPointX_y = pointY;
        //mirroredPointX_z = pointZ;

        //int maxValid = N - 1;

        // for (int i = 0; i < 10; i++)
        // {
        //     int x1 = Mathf.Clamp(i * testStepX1, 0, maxValid);
        //     int y1 = Mathf.Clamp(i * testStepY1, 0, maxValid);
        //     int z1 = Mathf.Clamp(i * testStepZ1, 0, maxValid);
        //     highlightedPoints.Add(rotatedGridPoints[x1, y1, z1]);
        // 
        //     int x2 = Mathf.Clamp(i * testStepX2, 0, maxValid);
        //     int y2 = Mathf.Clamp(i * testStepY2, 0, maxValid);
        //     int z2 = Mathf.Clamp(i * testStepZ2, 0, maxValid);
        //     highlightedPoints.Add(rotatedGridPoints[x2, y2, z2]);
        // 
        //     int x3 = Mathf.Clamp(i * testStepX3, 0, maxValid);
        //     int y3 = Mathf.Clamp(i * testStepY3, 0, maxValid);
        //     int z3 = Mathf.Clamp(i * testStepZ3, 0, maxValid);
        //     highlightedPoints.Add(rotatedGridPoints[x3, y3, z3]);
        //     
        // }
        //highlightedPoint = rotatedGridPoints[
        //    testDir1 * testStepX1 + testDir2 * testStepX2 + testDir3 * testStepX3, 
        //    testDir1 * testStepY1 + testDir2 * testStepY2 + testDir3 * testStepY3, 
        //    testDir1 * testStepZ1 + testDir2 * testStepZ2 + testDir3 * testStepZ3];
    }

    public Vector3 getRotatedOffsetPos(Vector3 basePos, int zLayerIndex, float zRotationStepDegrees, float zStackRadius)
    {
        if (zLayerIndex <= 0) return basePos;

        float angleRad = zLayerIndex * zRotationStepDegrees * Mathf.Deg2Rad;
        Vector3 xyOffset = new Vector3(Mathf.Cos(angleRad) * zStackRadius, 
                                       Mathf.Sin(angleRad) * zStackRadius,
                                       0f);
        return basePos + xyOffset;
    }

    public void mirrorGradients()
    {
        if (mirrorPoints == null) mirrorPoints = new List<Vector3>();
        mirrorPoints.Clear();

        int maxValid = N - 1;

        int stepX_x = 2;
        int stepX_y = 0;
        int stepX_z = 0;

        int stepY_x = 1;
        int stepY_y = 2;
        int stepY_z = 1;

        int stepZ_x = 1;
        int stepZ_y = 0;
        int stepZ_z = 3;

        if (maxValid > 1)
        {
            int n = nrRepeatingUnits;
            Vector3 point100 = rotatedGridPoints[3 * n, 0, 0];
            Vector3 point010 = rotatedGridPoints[2 * n, 4 * n, 2 * n];
            Vector3 point001 = rotatedGridPoints[1 * n, 0, 3 * n];
            Vector3 point110 = rotatedGridPoints[(3 + 2) * n, (0 + 4) * n, (0 + 2) * n];
            Vector3 point101 = rotatedGridPoints[(3 + 1) * n, 0 + 0, (0 + 3) * n];
            Vector3 point011 = rotatedGridPoints[(2 + 1) * n, (4 + 0) * n, (2 + 3) * n];
            Vector3 point111 = rotatedGridPoints[(3 + 2 + 1) * n, 4 * n, (2 + 3) * n];
            
            int point100_x = 3 * n;
            int point100_y = 0;
            int point100_z = 0;
            int point010_x = 2 * n;
            int point010_y = 4 * n;
            int point010_z = 2 * n;
            int point001_x = 1 * n;
            int point001_y = 0;
            int point001_z = 3 * n;

            highlightedPoints.Add(point100);
            highlightedPoints.Add(point010);
            highlightedPoints.Add(point001);

            highlightedPoints.Add(point110);
            highlightedPoints.Add(point101);
            highlightedPoints.Add(point011);
            highlightedPoints.Add(point111);

            int bound = 2 * N;

            // xy plane
            for (int u = 0; u < N / 2; u++)
            {
                for (int v = 0; v < N / 2; v++)
                {
                    gradients[point001_x + u * stepX_x + v * stepY_x, 
                              point001_y + u * stepX_y + v * stepY_y, 
                              point001_z + u * stepX_z + v * stepY_z] = gradients[u * stepX_x + v * stepY_x, 
                                                                                  u * stepX_y + v * stepY_y, 
                                                                                  u * stepX_z + v * stepY_z];

                    highlightedPoints2.Add(rotatedGridPoints[point001_x + u * stepX_x + v * stepY_x, 
                                                             point001_y + u * stepX_y + v * stepY_y, 
                                                             point001_z + u * stepX_z + v * stepY_z]);
                    
                    highlightedPoints2.Add(rotatedGridPoints[u * stepX_x + v * stepY_x, 
                                                             u * stepX_y + v * stepY_y, 
                                                             u * stepX_z + v * stepY_z]);

                    gradients[point001_x + u * stepX_x + v * stepY_x + 1, 
                              point001_y + u * stepX_y + v * stepY_y, 
                              point001_z + u * stepX_z + v * stepY_z] = gradients[u * stepX_x + v * stepY_x + 1, 
                                                                                  u * stepX_y + v * stepY_y, 
                                                                                  u * stepX_z + v * stepY_z];

                    highlightedPoints2.Add(rotatedGridPoints[point001_x + u * stepX_x + v * stepY_x + 1, 
                                                             point001_y + u * stepX_y + v * stepY_y, 
                                                             point001_z + u * stepX_z + v * stepY_z]);
                    
                    highlightedPoints2.Add(rotatedGridPoints[u * stepX_x + v * stepY_x + 1, 
                                                             u * stepX_y + v * stepY_y, 
                                                             u * stepX_z + v * stepY_z]);

                    gradients[point001_x + u * stepX_x + v * stepY_x + 1, 
                              point001_y + u * stepX_y + v * stepY_y + 1, 
                              point001_z + u * stepX_z + v * stepY_z] = gradients[u * stepX_x + v * stepY_x + 1, 
                                                                                  u * stepX_y + v * stepY_y + 1, 
                                                                                  u * stepX_z + v * stepY_z];

                    highlightedPoints2.Add(rotatedGridPoints[point001_x + u * stepX_x + v * stepY_x + 1, 
                                                             point001_y + u * stepX_y + v * stepY_y + 1, 
                                                             point001_z + u * stepX_z + v * stepY_z]);
                    
                    highlightedPoints2.Add(rotatedGridPoints[u * stepX_x + v * stepY_x + 1, 
                                                             u * stepX_y + v * stepY_y + 1, 
                                                             u * stepX_z + v * stepY_z]);

                    gradients[point001_x + u * stepX_x + v * stepY_x, 
                              point001_y + u * stepX_y + v * stepY_y + 1, 
                              point001_z + u * stepX_z + v * stepY_z] = gradients[u * stepX_x + v * stepY_x, 
                                                                                  u * stepX_y + v * stepY_y + 1, 
                                                                                  u * stepX_z + v * stepY_z];

                    highlightedPoints2.Add(rotatedGridPoints[point001_x + u * stepX_x + v * stepY_x, 
                                                             point001_y + u * stepX_y + v * stepY_y + 1, 
                                                             point001_z + u * stepX_z + v * stepY_z]);
                    
                    highlightedPoints2.Add(rotatedGridPoints[u * stepX_x + v * stepY_x, 
                                                             u * stepX_y + v * stepY_y + 1, 
                                                             u * stepX_z + v * stepY_z]);

                    gradients[point001_x + u * stepX_x + v * stepY_x + 1, 
                              point001_y + u * stepX_y + v * stepY_y + 1, 
                              point001_z + u * stepX_z + v * stepY_z + 1] = gradients[u * stepX_x + v * stepY_x + 1, 
                                                                                      u * stepX_y + v * stepY_y + 1, 
                                                                                      u * stepX_z + v * stepY_z + 1];

                    highlightedPoints2.Add(rotatedGridPoints[point001_x + u * stepX_x + v * stepY_x + 1, 
                                                             point001_y + u * stepX_y + v * stepY_y + 1, 
                                                             point001_z + u * stepX_z + v * stepY_z + 1]);
                    
                    highlightedPoints2.Add(rotatedGridPoints[u * stepX_x + v * stepY_x + 1, 
                                                             u * stepX_y + v * stepY_y + 1, 
                                                             u * stepX_z + v * stepY_z + 1]);

                    gradients[point001_x + u * stepX_x + v * stepY_x + 2, 
                              point001_y + u * stepX_y + v * stepY_y + 1, 
                              point001_z + u * stepX_z + v * stepY_z + 1] = gradients[u * stepX_x + v * stepY_x + 2, 
                                                                                      u * stepX_y + v * stepY_y + 1, 
                                                                                      u * stepX_z + v * stepY_z + 1];

                    highlightedPoints2.Add(rotatedGridPoints[point001_x + u * stepX_x + v * stepY_x + 2, 
                                                             point001_y + u * stepX_y + v * stepY_y + 1, 
                                                             point001_z + u * stepX_z + v * stepY_z + 1]);
                    
                    highlightedPoints2.Add(rotatedGridPoints[u * stepX_x + v * stepY_x + 2, 
                                                             u * stepX_y + v * stepY_y + 1, 
                                                             u * stepX_z + v * stepY_z + 1]);
                }
            }

            // yz plane
            for (int u = 0; u < N / 2; u++)
            {
                for (int v = 0; v < N / 2; v++)
                {
                    gradients[point100_x + u * stepY_x + v * stepZ_x, 
                              point100_y + u * stepY_y + v * stepZ_y, 
                              point100_z + u * stepY_z + v * stepZ_z] = gradients[u * stepY_x + v * stepZ_x, 
                                                                                  u * stepY_y + v * stepZ_y, 
                                                                                  u * stepY_z + v * stepZ_z];

                    highlightedPoints2.Add(rotatedGridPoints[point100_x + u * stepY_x + v * stepZ_x, 
                                                             point100_y + u * stepY_y + v * stepZ_y, 
                                                             point100_z + u * stepY_z + v * stepZ_z]);
                    
                    highlightedPoints2.Add(rotatedGridPoints[u * stepY_x + v * stepZ_x, 
                                                             u * stepY_y + v * stepZ_y, 
                                                             u * stepY_z + v * stepZ_z]);

                    

                    // z + 1
                    gradients[point100_x + u * stepY_x + v * stepZ_x, 
                              point100_y + u * stepY_y + v * stepZ_y, 
                              point100_z + u * stepY_z + v * stepZ_z + 1] = gradients[u * stepY_x + v * stepZ_x, 
                                                                                      u * stepY_y + v * stepZ_y, 
                                                                                      u * stepY_z + v * stepZ_z + 1];

                    highlightedPoints2.Add(rotatedGridPoints[point100_x + u * stepY_x + v * stepZ_x, 
                                                             point100_y + u * stepY_y + v * stepZ_y, 
                                                             point100_z + u * stepY_z + v * stepZ_z + 1]);
                    
                    highlightedPoints2.Add(rotatedGridPoints[u * stepY_x + v * stepZ_x, 
                                                             u * stepY_y + v * stepZ_y, 
                                                             u * stepY_z + v * stepZ_z + 1]);

                    // z + 2
                    gradients[point100_x + u * stepY_x + v * stepZ_x, 
                              point100_y + u * stepY_y + v * stepZ_y, 
                              point100_z + u * stepY_z + v * stepZ_z + 2] = gradients[u * stepY_x + v * stepZ_x, 
                                                                                      u * stepY_y + v * stepZ_y, 
                                                                                      u * stepY_z + v * stepZ_z + 2];

                    highlightedPoints2.Add(rotatedGridPoints[point100_x + u * stepY_x + v * stepZ_x, 
                                                             point100_y + u * stepY_y + v * stepZ_y, 
                                                             point100_z + u * stepY_z + v * stepZ_z + 2]);
                    
                    highlightedPoints2.Add(rotatedGridPoints[u * stepY_x + v * stepZ_x, 
                                                             u * stepY_y + v * stepZ_y, 
                                                             u * stepY_z + v * stepZ_z + 2]);
                    
                    // y + 1
                    gradients[point100_x + u * stepY_x + v * stepZ_x, 
                              point100_y + u * stepY_y + v * stepZ_y + 1, 
                              point100_z + u * stepY_z + v * stepZ_z] = gradients[u * stepY_x + v * stepZ_x, 
                                                                                  u * stepY_y + v * stepZ_y + 1, 
                                                                                  u * stepY_z + v * stepZ_z];

                    highlightedPoints2.Add(rotatedGridPoints[point100_x + u * stepY_x + v * stepZ_x, 
                                                             point100_y + u * stepY_y + v * stepZ_y + 1, 
                                                             point100_z + u * stepY_z + v * stepZ_z]);
                    
                    highlightedPoints2.Add(rotatedGridPoints[u * stepY_x + v * stepZ_x, 
                                                             u * stepY_y + v * stepZ_y + 1, 
                                                             u * stepY_z + v * stepZ_z]);

                    // y + 1, z + 1
                    gradients[point100_x + u * stepY_x + v * stepZ_x, 
                              point100_y + u * stepY_y + v * stepZ_y + 1, 
                              point100_z + u * stepY_z + v * stepZ_z + 1] = gradients[u * stepY_x + v * stepZ_x, 
                                                                                      u * stepY_y + v * stepZ_y + 1, 
                                                                                      u * stepY_z + v * stepZ_z + 1];

                    highlightedPoints2.Add(rotatedGridPoints[point100_x + u * stepY_x + v * stepZ_x, 
                                                             point100_y + u * stepY_y + v * stepZ_y + 1, 
                                                             point100_z + u * stepY_z + v * stepZ_z + 1]);
                    
                    highlightedPoints2.Add(rotatedGridPoints[u * stepY_x + v * stepZ_x, 
                                                             u * stepY_y + v * stepZ_y + 1, 
                                                             u * stepY_z + v * stepZ_z + 1]);

                    // x + 1, y + 1, z + 2
                    gradients[point100_x + u * stepY_x + v * stepZ_x + 1, 
                              point100_y + u * stepY_y + v * stepZ_y + 1, 
                              point100_z + u * stepY_z + v * stepZ_z + 2] = gradients[u * stepY_x + v * stepZ_x + 1, 
                                                                                      u * stepY_y + v * stepZ_y + 1, 
                                                                                      u * stepY_z + v * stepZ_z + 2];

                    highlightedPoints2.Add(rotatedGridPoints[point100_x + u * stepY_x + v * stepZ_x + 1, 
                                                             point100_y + u * stepY_y + v * stepZ_y + 1, 
                                                             point100_z + u * stepY_z + v * stepZ_z + 2]);
                    
                    highlightedPoints2.Add(rotatedGridPoints[u * stepY_x + v * stepZ_x + 1, 
                                                             u * stepY_y + v * stepZ_y + 1, 
                                                             u * stepY_z + v * stepZ_z + 2]);
                }
            }

            // xz plane    // TODO: mirror second layer!
            for (int u = 0; u < N / 2; u++)
            {
                for (int v = 0; v < N / 2; v++)
                {
                    // first layer
                    gradients[point010_x + u * stepX_x + v * stepZ_x, 
                              point010_y + u * stepX_y + v * stepZ_y, 
                              point010_z + u * stepX_z + v * stepZ_z] = gradients[u * stepX_x + v * stepZ_x, 
                                                                                  u * stepX_y + v * stepZ_y, 
                                                                                  u * stepX_z + v * stepZ_z];

                    highlightedPoints2.Add(rotatedGridPoints[point010_x + u * stepX_x + v * stepZ_x, 
                                                             point010_y + u * stepX_y + v * stepZ_y, 
                                                             point010_z + u * stepX_z + v * stepZ_z]);
                    
                    highlightedPoints2.Add(rotatedGridPoints[u * stepX_x + v * stepZ_x, 
                                                             u * stepX_y + v * stepZ_y, 
                                                             u * stepX_z + v * stepZ_z]);

                    gradients[point010_x + u * stepX_x + v * stepZ_x + 1, 
                              point010_y + u * stepX_y + v * stepZ_y, 
                              point010_z + u * stepX_z + v * stepZ_z] = gradients[u * stepX_x + v * stepZ_x + 1, 
                                                                                  u * stepX_y + v * stepZ_y, 
                                                                                  u * stepX_z + v * stepZ_z];

                    highlightedPoints2.Add(rotatedGridPoints[point010_x + u * stepX_x + v * stepZ_x + 1, 
                                                             point010_y + u * stepX_y + v * stepZ_y, 
                                                             point010_z + u * stepX_z + v * stepZ_z]);
                    
                    highlightedPoints2.Add(rotatedGridPoints[u * stepX_x + v * stepZ_x + 1, 
                                                             u * stepX_y + v * stepZ_y, 
                                                             u * stepX_z + v * stepZ_z]);

                    gradients[point010_x + u * stepX_x + v * stepZ_x, 
                              point010_y + u * stepX_y + v * stepZ_y, 
                              point010_z + u * stepX_z + v * stepZ_z + 1] = gradients[u * stepX_x + v * stepZ_x, 
                                                                                      u * stepX_y + v * stepZ_y, 
                                                                                      u * stepX_z + v * stepZ_z + 1];

                    highlightedPoints2.Add(rotatedGridPoints[point010_x + u * stepX_x + v * stepZ_x, 
                                                             point010_y + u * stepX_y + v * stepZ_y, 
                                                             point010_z + u * stepX_z + v * stepZ_z + 1]);
                    
                    highlightedPoints2.Add(rotatedGridPoints[u * stepX_x + v * stepZ_x, 
                                                             u * stepX_y + v * stepZ_y, 
                                                             u * stepX_z + v * stepZ_z + 1]);

                    gradients[point010_x + u * stepX_x + v * stepZ_x + 1, 
                              point010_y + u * stepX_y + v * stepZ_y, 
                              point010_z + u * stepX_z + v * stepZ_z + 1] = gradients[u * stepX_x + v * stepZ_x + 1, 
                                                                                      u * stepX_y + v * stepZ_y, 
                                                                                      u * stepX_z + v * stepZ_z + 1];

                    highlightedPoints2.Add(rotatedGridPoints[point010_x + u * stepX_x + v * stepZ_x + 1, 
                                                             point010_y + u * stepX_y + v * stepZ_y, 
                                                             point010_z + u * stepX_z + v * stepZ_z + 1]);
                    
                    highlightedPoints2.Add(rotatedGridPoints[u * stepX_x + v * stepZ_x + 1, 
                                                             u * stepX_y + v * stepZ_y, 
                                                             u * stepX_z + v * stepZ_z + 1]);

                    gradients[point010_x + u * stepX_x + v * stepZ_x, 
                              point010_y + u * stepX_y + v * stepZ_y, 
                              point010_z + u * stepX_z + v * stepZ_z + 2] = gradients[u * stepX_x + v * stepZ_x, 
                                                                                      u * stepX_y + v * stepZ_y, 
                                                                                      u * stepX_z + v * stepZ_z + 2];

                    highlightedPoints2.Add(rotatedGridPoints[point010_x + u * stepX_x + v * stepZ_x, 
                                                             point010_y + u * stepX_y + v * stepZ_y, 
                                                             point010_z + u * stepX_z + v * stepZ_z + 2]);
                    
                    highlightedPoints2.Add(rotatedGridPoints[u * stepX_x + v * stepZ_x, 
                                                             u * stepX_y + v * stepZ_y, 
                                                             u * stepX_z + v * stepZ_z + 2]);

                    gradients[point010_x + u * stepX_x + v * stepZ_x + 1, 
                              point010_y + u * stepX_y + v * stepZ_y, 
                              point010_z + u * stepX_z + v * stepZ_z + 2] = gradients[u * stepX_x + v * stepZ_x + 1, 
                                                                                      u * stepX_y + v * stepZ_y, 
                                                                                      u * stepX_z + v * stepZ_z + 2];

                    highlightedPoints2.Add(rotatedGridPoints[point010_x + u * stepX_x + v * stepZ_x + 1, 
                                                             point010_y + u * stepX_y + v * stepZ_y, 
                                                             point010_z + u * stepX_z + v * stepZ_z + 2]);
                    
                    highlightedPoints2.Add(rotatedGridPoints[u * stepX_x + v * stepZ_x + 1, 
                                                             u * stepX_y + v * stepZ_y, 
                                                             u * stepX_z + v * stepZ_z + 2]);

                    // second layer
                    gradients[point010_x + u * stepX_x + v * stepZ_x, 
                              point010_y + u * stepX_y + v * stepZ_y + 1, 
                              point010_z + u * stepX_z + v * stepZ_z] = gradients[u * stepX_x + v * stepZ_x, 
                                                                                  u * stepX_y + v * stepZ_y + 1, 
                                                                                  u * stepX_z + v * stepZ_z];

                    highlightedPoints2.Add(rotatedGridPoints[point010_x + u * stepX_x + v * stepZ_x, 
                                                             point010_y + u * stepX_y + v * stepZ_y + 1, 
                                                             point010_z + u * stepX_z + v * stepZ_z]);
                    
                    highlightedPoints2.Add(rotatedGridPoints[u * stepX_x + v * stepZ_x, 
                                                             u * stepX_y + v * stepZ_y + 1, 
                                                             u * stepX_z + v * stepZ_z]);

                    gradients[point010_x + u * stepX_x + v * stepZ_x + 1, 
                              point010_y + u * stepX_y + v * stepZ_y + 1, 
                              point010_z + u * stepX_z + v * stepZ_z] = gradients[u * stepX_x + v * stepZ_x + 1, 
                                                                                  u * stepX_y + v * stepZ_y + 1, 
                                                                                  u * stepX_z + v * stepZ_z];

                    highlightedPoints2.Add(rotatedGridPoints[point010_x + u * stepX_x + v * stepZ_x + 1, 
                                                             point010_y + u * stepX_y + v * stepZ_y + 1, 
                                                             point010_z + u * stepX_z + v * stepZ_z]);
                    
                    highlightedPoints2.Add(rotatedGridPoints[u * stepX_x + v * stepZ_x + 1, 
                                                             u * stepX_y + v * stepZ_y + 1, 
                                                             u * stepX_z + v * stepZ_z]);

                    gradients[point010_x + u * stepX_x + v * stepZ_x, 
                              point010_y + u * stepX_y + v * stepZ_y + 1, 
                              point010_z + u * stepX_z + v * stepZ_z + 1] = gradients[u * stepX_x + v * stepZ_x, 
                                                                                      u * stepX_y + v * stepZ_y + 1, 
                                                                                      u * stepX_z + v * stepZ_z + 1];

                    highlightedPoints2.Add(rotatedGridPoints[point010_x + u * stepX_x + v * stepZ_x, 
                                                             point010_y + u * stepX_y + v * stepZ_y + 1, 
                                                             point010_z + u * stepX_z + v * stepZ_z + 1]);
                    
                    highlightedPoints2.Add(rotatedGridPoints[u * stepX_x + v * stepZ_x, 
                                                             u * stepX_y + v * stepZ_y + 1, 
                                                             u * stepX_z + v * stepZ_z + 1]);

                    gradients[point010_x + u * stepX_x + v * stepZ_x + 1, 
                              point010_y + u * stepX_y + v * stepZ_y + 1, 
                              point010_z + u * stepX_z + v * stepZ_z + 1] = gradients[u * stepX_x + v * stepZ_x + 1, 
                                                                                      u * stepX_y + v * stepZ_y + 1, 
                                                                                      u * stepX_z + v * stepZ_z + 1];

                    highlightedPoints2.Add(rotatedGridPoints[point010_x + u * stepX_x + v * stepZ_x + 1, 
                                                             point010_y + u * stepX_y + v * stepZ_y + 1, 
                                                             point010_z + u * stepX_z + v * stepZ_z + 1]);
                    
                    highlightedPoints2.Add(rotatedGridPoints[u * stepX_x + v * stepZ_x + 1, 
                                                             u * stepX_y + v * stepZ_y + 1, 
                                                             u * stepX_z + v * stepZ_z + 1]);

                    gradients[point010_x + u * stepX_x + v * stepZ_x, 
                              point010_y + u * stepX_y + v * stepZ_y + 1, 
                              point010_z + u * stepX_z + v * stepZ_z + 2] = gradients[u * stepX_x + v * stepZ_x, 
                                                                                      u * stepX_y + v * stepZ_y + 1, 
                                                                                      u * stepX_z + v * stepZ_z + 2];

                    highlightedPoints2.Add(rotatedGridPoints[point010_x + u * stepX_x + v * stepZ_x, 
                                                             point010_y + u * stepX_y + v * stepZ_y + 1, 
                                                             point010_z + u * stepX_z + v * stepZ_z + 2]);
                    
                    highlightedPoints2.Add(rotatedGridPoints[u * stepX_x + v * stepZ_x, 
                                                             u * stepX_y + v * stepZ_y + 1, 
                                                             u * stepX_z + v * stepZ_z + 2]);

                    gradients[point010_x + u * stepX_x + v * stepZ_x + 1, 
                              point010_y + u * stepX_y + v * stepZ_y + 1, 
                              point010_z + u * stepX_z + v * stepZ_z + 2] = gradients[u * stepX_x + v * stepZ_x + 1, 
                                                                                      u * stepX_y + v * stepZ_y + 1, 
                                                                                      u * stepX_z + v * stepZ_z + 2];

                    highlightedPoints2.Add(rotatedGridPoints[point010_x + u * stepX_x + v * stepZ_x + 1, 
                                                             point010_y + u * stepX_y + v * stepZ_y + 1, 
                                                             point010_z + u * stepX_z + v * stepZ_z + 2]);
                    
                    highlightedPoints2.Add(rotatedGridPoints[u * stepX_x + v * stepZ_x + 1, 
                                                             u * stepX_y + v * stepZ_y + 1, 
                                                             u * stepX_z + v * stepZ_z + 2]);

                    // end second layer
                }
            }

            
            

            float maxX = nrGridPointsX;
            float maxY = nrGridPointsY; 
            float maxZ = nrGridPointsZ;

            for (int a = 0; a < bound; a++)
            {
                for (int b = 0; b < bound; b++)
                {
                    int X = Mathf.Clamp(stepX_x * a + stepY_x * b, 0, maxValid - 1);
                    int Y = Mathf.Clamp(stepX_y * a + stepY_y * b, 0, maxValid - 1);
                    int Z = Mathf.Clamp(stepX_z * a + stepY_z * b, 0, maxValid);
                    
                    if (X <= maxX + 0.01f && Y <= maxY + 0.01f)
                    {
                        // xy plane
                        mirrorPoints.Add(rotatedGridPoints[X, Y, Z]);
                        mirrorPoints.Add(rotatedGridPoints[X + 1, Y, Z]);
                        mirrorPoints.Add(rotatedGridPoints[X, Y + 1, Z]);
                        mirrorPoints.Add(rotatedGridPoints[X + 1, Y + 1, Z]);
                        //mirrorPoints.Add(rotatedGridPoints[X + 1, Y + 1, Z + 1]);// TEST NEW!
                        //mirrorPoints.Add(rotatedGridPoints[X + 2, Y + 1, Z + 1]);// TEST NEW!
                        
                    }

                    if (X <= maxX + 0.01f && Z <  maxZ + 0.01f)
                    {
                        // xz plane
                        X = Mathf.Clamp(stepX_x * a + stepZ_x * b, 0, maxValid);
                        Y = Mathf.Clamp(stepX_y * a + stepZ_y * b, 0, maxValid);
                        Z = Mathf.Clamp(stepX_z * a + stepZ_z * b, 0, maxValid);
                        mirrorPoints.Add(rotatedGridPoints[X, Y, Z]);
                        mirrorPoints.Add(rotatedGridPoints[X + 1, Y, Z]);
                        mirrorPoints.Add(rotatedGridPoints[X + 1, Y, Z + 1]);
                        mirrorPoints.Add(rotatedGridPoints[X + 2, Y, Z + 1]);
                        mirrorPoints.Add(rotatedGridPoints[X + 1, Y, Z + 2]);
                        mirrorPoints.Add(rotatedGridPoints[X + 2, Y, Z + 2]);
                    }

                    if (Y <= maxY + 0.01f && Z <  maxZ + 0.01f)
                    {
                        // yz plane
                        X = Mathf.Clamp(stepY_x * a + stepZ_x * b, 0, maxValid - 1);
                        Y = Mathf.Clamp(stepY_y * a + stepZ_y * b, 0, maxValid - 1);
                        Z = Mathf.Clamp(stepY_z * a + stepZ_z * b, 0, maxValid - 2);
                        mirrorPoints.Add(rotatedGridPoints[X, Y, Z]);// 1
                        mirrorPoints.Add(rotatedGridPoints[X, Y + 1, Z]); // 2
                        mirrorPoints.Add(rotatedGridPoints[X, Y + 1, Z + 1]); // 3
                        mirrorPoints.Add(rotatedGridPoints[X + 1, Y + 1, Z + 2]); // 4
                        mirrorPoints.Add(rotatedGridPoints[X, Y, Z + 1]); // 5
                        mirrorPoints.Add(rotatedGridPoints[X, Y, Z + 2]); // 6
                    }
                }
            }
        }
    }

    public void collectEdges(List<gridEdge> results)
    {
        results.Clear();
        if (N < 2 || rotatedGridPoints == null) return;

        int bound = 2 * N;
        float maxX = nrGridPointsX * gridDistanceX;
        float maxY = nrGridPointsX * gridDistanceY / 2f;
        float maxZ = nrGridPointsX * gridDistanceZ;

        for (int x = 0; x < bound; x++)
        {
            for (int y = 0; y < bound; y++)
            {
                for (int z = 0; z < bound; z++)
                {
                    Vector3 current = rotatedGridPoints[x, y, z];

                    if (x < 2 * N - 1)
                    {
                        Vector3 nextX = rotatedGridPoints[x + 1, y, z];
                        if (nextX.x > 0f && 
                            nextX.y > 0f && 
                            nextX.z > -0.01f && // TODO (x ???)
                            nextX.x <= maxX + 0.01f &&
                            nextX.y <= maxY + 0.01f &&
                            nextX.z <  maxZ + 0.01f)
                        {
                            results.Add(new gridEdge(current, nextX));
                        }
                    }

                    if (y < 2 * N - 1)
                    {
                        Vector3 nextY = rotatedGridPoints[x, y + 1, z];
                        if (nextY.x > 0f && 
                            nextY.y > 0f && 
                            nextY.z > -0.01f && // TODO (y ???)
                            nextY.x <= maxX + 0.01f &&
                            nextY.y <= maxY + 0.01f &&
                            nextY.z <  maxZ + 0.01f)
                        {
                            results.Add(new gridEdge(current, nextY));
                        }
                    }

                    if (z < 2 * N - 1)
                    {
                        Vector3 nextZ = rotatedGridPoints[x, y, z + 1];
                        if (nextZ.x > 0f && 
                            nextZ.y > 0f && 
                            nextZ.z > -0.01f &&
                            nextZ.x <= maxX + 0.01f &&
                            nextZ.y <= maxY + 0.01f &&
                            nextZ.z <  maxZ + 0.01f)
                        {
                            results.Add(new gridEdge(current, nextZ));
                        }
                    }
                }
            }
        }
    }

    public void collectColoredMarkers(
        List<coloredMarker> results, 
        float pointSize, 
        float zRotationStepDegrees, 
        float zStackRadius,
        Color axisBorderColorX,
        Color axisBorderColorY,
        Color axisBorderColorZ, 
        Color maxXColor, 
        Color maxYColor,
        Color maxZAndRowColor)
    {
        results.Clear();
        if (N < 2 || rotatedGridPoints == null) return;

        int bound = 2 * N;

        int colorLayer = 0;
        
        for (int x = 0; x < nrGridPointsX; x++)
        {
            Vector3 p = rotatedGridPoints[x, 0, 0];
            results.Add(new coloredMarker(getRotatedOffsetPos(p, colorLayer++, 
                                          zRotationStepDegrees, zStackRadius),
                                          pointSize, maxYColor));
        }
        
        
        
        
    }
    
}
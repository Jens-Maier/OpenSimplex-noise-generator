using System;
using System.Collections.Generic;
using NUnit.Framework.Interfaces;
using UnityEngine;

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


    public int N;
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
    public List<Vector3> mirrorPoints;
    
    public Vector3 mirroredPointX;
    public Vector3 mirroredPointY;
    public Vector3 mirroredPointZ;

    public Vector3[,,] gridPoints;
    public Vector3[,,] skewedGridPoints;
    public Vector3[,,] unskewedGridPoints;
    public Vector3[,,] rotatedGridPoints;
    public Vector3[,,] gradients;

    private static float F3;
    private static float G3;
    private static float invSqrt2;
    private static float invSqrt3;
    private static float invSqrt6;

    private Vector3 row1;
    private Vector3 row2;
    private Vector3 row3;
    
    private int lastN = -1;
    private int lastNrRepeatingUnits = -1;
    private float lastUnskew = float.NaN;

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
    }

    public Vector3 rotateByR(Vector3 v)
    {
        return new Vector3(Vector3.Dot(row1, v), 
                           Vector3.Dot(row2, v), 
                           Vector3.Dot(row3, v));
    }

    public void updateGrid(int n, int nrRepeatingUnits, int pointX, int pointY, int pointZ, out bool gridChanged, out bool boundsChanged)
    {
        N = Mathf.Max(1, n);
        N = Mathf.Max(n, 3 * nrRepeatingUnits);

        int maxIndex = 2 * N - 1;
        pointX = Mathf.Clamp(pointX, 0, maxIndex);
        pointY = Mathf.Clamp(pointY, 0, maxIndex);
        pointZ = Mathf.Clamp(pointZ, 0, maxIndex);

        gridChanged = N != lastN || nrRepeatingUnits != lastNrRepeatingUnits || !Mathf.Approximately(unskew, lastUnskew) || rotatedGridPoints == null;
        boundsChanged = gridChanged || nrRepeatingUnits != lastNrRepeatingUnits;

        if (gridChanged)
        {
            initConstants();
            int size = 2 * N;

            gridPoints = new Vector3[size, size, size];
            skewedGridPoints = new Vector3[size, size, size];
            unskewedGridPoints = new Vector3[size, size, size];
            rotatedGridPoints = new Vector3[size, size, size];
            gradients = new Vector3[size, size, size];

            for (int x = 0; x < N; x++)
            {
                for (int y = 0; y < N; y++)
                {
                    for (int z = 0; z < N; z++)
                    {
                        Vector3 p = new Vector3(x, y, z);
                        gridPoints[x, y, z] = p;
                        float s = (p.x + p.y + p.z) * G3;

                        unskewedGridPoints[x, y, z] = p - unskew * s * Vector3.one;
                        rotatedGridPoints[x, y, z] = rotateByR(unskewedGridPoints[x, y, z]);

                        // TODO: hash function...
                        gradients[x, y, z] = new Vector3(MathF.Sin((float)x * 2.421f) * MathF.Sin((float)y * 1.211f + 2.63f) * MathF.Sin((float)z * 2.124f + 0.421f), 
                                                         MathF.Sin((float)x * 1.433f) * MathF.Sin((float)y * 0.611f + 5.12f) * MathF.Sin((float)z * 1.253f + 0.9012f), 
                                                         MathF.Sin((float)x * 0.231f) * MathF.Sin((float)y * 1.211f + 9.73f) * MathF.Sin((float)z * 0.132f + 0.652f)).normalized;
                    }
                }
            }

            lastN = N;
            lastUnskew = unskew;
        }

        if (boundsChanged)
        {
            computeGridMetrices();
            lastNrRepeatingUnits = nrRepeatingUnits;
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

        Vector3 point100 = 3f * rotatedGridPoints[1, 0, 0];
        Vector3 point010 = 2f * rotatedGridPoints[1, 2, 1];
        Vector3 point001 = 1f * rotatedGridPoints[1, 0, 3];

        nrGridPointsX = nrRepeatingUnits * 3;
        nrGridPointsY = nrRepeatingUnits * 4;
        nrGridPointsZ = nrRepeatingUnits * 3;

        gridDistanceX = rotatedGridPoints[1, 1, 1].x - rotatedGridPoints[0, 0, 0].x;
        gridDistanceY = rotatedGridPoints[1, 1, 1].y - rotatedGridPoints[0, 0, 0].y;
        gridDistanceZ = rotatedGridPoints[1, 1, 1].z - rotatedGridPoints[0, 0, 0].z;

    }

    public void highlightPoint()
    {
        if (rotatedGridPoints == null) return;
        if (highlightedPoints == null) highlightedPoints = new List<Vector3>();
        highlightedPoints.Clear();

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

    public void calculateMirroredPoints()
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
            Vector3 point100 = 3f * rotatedGridPoints[1, 0, 0];
            Vector3 point010 = 2f * rotatedGridPoints[1, 2, 1];
            Vector3 point001 = 1f * rotatedGridPoints[1, 0, 3];



            // point_010
            //mirrorPoint_010_x = ;
            //mirrorPoint_010_y = stepY_y * ;
            //mirrorPoint_010_z = ;

            highlightedPoints.Add(point100);
            highlightedPoints.Add(point010);
            highlightedPoints.Add(point001);
            
            

            float maxX = nrGridPointsX;
            float maxY = nrGridPointsY; // TODO -> approximate cubic grid dimensions 
            float maxZ = nrGridPointsZ; // TODO -> approximate cubic grid dimensions 

            int bound = 2 * N;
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
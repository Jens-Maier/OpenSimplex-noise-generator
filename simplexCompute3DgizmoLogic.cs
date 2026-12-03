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
    public int GridSize;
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
    
    public int mirroredPointX_x;
    public int mirroredPointX_y;
    public int mirroredPointX_z;
    
    public Vector3 highlightedPoint;
    public Vector3 mirroredPointX;
    public Vector3 mirroredPointY;
    public Vector3 mirroredPointZ;

    public Vector3[,,] gridPoints;
    public Vector3[,,] skewedGridPoints;
    public Vector3[,,] unskewedGridPoints;
    public Vector3[,,] rotatedGridPoints;

    private static float F3;
    private static float G3;
    private static float invSqrt2;
    private static float invSqrt3;
    private static float invSqrt6;

    private Vector3 row1;
    private Vector3 row2;
    private Vector3 row3;
    
    private int lastN = -1;
    private int lastGridSize = -1;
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

    public void updateGrid(int n, int gridSize, int pointX, int pointY, int pointZ, out bool gridChanged, out bool boundsChanged)
    {
        N = Mathf.Max(1, n);
        GridSize = 2 * gridSize > N ? N / 2 : Mathf.Max(0, gridSize);

        int maxIndex = 2 * N - 1;
        pointX = Mathf.Clamp(pointX, 0, maxIndex);
        pointY = Mathf.Clamp(pointY, 0, maxIndex);
        pointZ = Mathf.Clamp(pointZ, 0, maxIndex);

        gridChanged = N != lastN || !Mathf.Approximately(unskew, lastUnskew) || rotatedGridPoints == null;
        boundsChanged = gridChanged || gridSize != lastGridSize;

        if (gridChanged)
        {
            initConstants();
            int size = 2 * N;

            gridPoints = new Vector3[size, size, size];
            skewedGridPoints = new Vector3[size, size, size];
            unskewedGridPoints = new Vector3[size, size, size];
            rotatedGridPoints = new Vector3[size, size, size];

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

        nrGridPointsX = MathF.Round(2f * GridSize * MathF.Sqrt(3f) / 2f);

        gridDistanceX = rotatedGridPoints[1, 1, 1].x - rotatedGridPoints[0, 0, 0].x;
        gridDistanceY = rotatedGridPoints[1, 1, 1].y - rotatedGridPoints[0, 0, 0].y;
        gridDistanceZ = rotatedGridPoints[1, 1, 1].z - rotatedGridPoints[0, 0, 0].z;

        nrGridPointsY = MathF.Round(2f * GridSize * MathF.Sqrt(3f) / 2f * gridDistanceX / gridDistanceY);
        nrGridPointsZ = MathF.Round(2f * GridSize * MathF.Sqrt(3f) / 2f * gridDistanceX / gridDistanceZ);
    }

    public void highlightPoint()
    {
        if (rotatedGridPoints == null) return;

        highlightedPoint = rotatedGridPoints[pointX, pointY, pointZ];
        mirroredPointX_x = pointX;
        mirroredPointX_y = pointY;
        mirroredPointX_z = pointZ;        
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
                            nextX.z < maxZ + 0.01f)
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
                            nextY.z < maxZ + 0.01f)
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
                            nextZ.z < maxZ + 0.01f)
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

        bool onlyOnce = true;
        int bound = 2 * N;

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

                        if (p.x < gridDistanceX + 0.01f)
                        {
                            // border x = 0
                            if (p != Vector3.zero || onlyOnce)
                            {
                                results.Add(new coloredMarker(
                                    getRotatedOffsetPos(p, colorLayer++, zRotationStepDegrees, zStackRadius),
                                    pointSize, 
                                    axisBorderColorX
                                ));
                                onlyOnce = false;
                            }
                        }

                        if (p.y < 0.01f)
                        {
                            // border y = 0
                            if (p != Vector3.zero || onlyOnce)
                            {
                                results.Add(new coloredMarker(
                                    getRotatedOffsetPos(p, colorLayer++, zRotationStepDegrees, zStackRadius),
                                    pointSize, 
                                    axisBorderColorY
                                ));
                                onlyOnce = false;
                            }
                        }

                        if (p.z < 0.01f)
                        {
                            // border z = 0
                            if (p != Vector3.zero || onlyOnce)
                            {
                                results.Add(new coloredMarker(
                                    getRotatedOffsetPos(p, colorLayer++, zRotationStepDegrees, zStackRadius),
                                    pointSize, 
                                    axisBorderColorZ
                                ));
                                onlyOnce = false;
                            }
                        }

                        if (p.x > nrGridPointsX * gridDistanceX - 0.1f)
                        {
                            // border x = nrGridPointsX
                            if (p != Vector3.zero)
                            {
                                results.Add(new coloredMarker(
                                    getRotatedOffsetPos(p, colorLayer++, zRotationStepDegrees, zStackRadius),
                                    pointSize, 
                                    maxXColor
                                ));
                            }
                        }

                        if (p.y > nrGridPointsY * gridDistanceY - 0.1f)
                        {
                            // border y = nrGridPointsY
                            if (p != Vector3.zero)
                            {
                                results.Add(new coloredMarker(
                                    getRotatedOffsetPos(p, colorLayer++, 
                                    zRotationStepDegrees, zStackRadius),
                                    pointSize, 
                                    maxYColor
                                ));
                            }
                        }
                    
                        if (p.z > (nrGridPointsZ - 1) * gridDistanceZ - 0.1f)
                        {
                            // border z = nrGridPointsZ
                            if (p != Vector3.zero)
                            {
                                results.Add(new coloredMarker(
                                    getRotatedOffsetPos(p, colorLayer++, zRotationStepDegrees, zStackRadius), 
                                    pointSize, 
                                    maxZAndRowColor
                                ));
                            }
                        }
                    
                    }
                }
            }
        }
    }
    
}
using System;
using System.Collections.Generic;
using TriLibCore;
using TriLibCore.Geometries;
using TriLibCore.Interfaces;
using UnityEngine;

namespace LibTessDotNet
{
    public static class Helpers
    {
        //private static Vec3 ToVec3(Vector3 vertex)
        //{
        //    return new Vec3(vertex.x, vertex.y, vertex.z);
        //}

        //private static Vector3 ToVector3(Vec3 vertex)
        //{
        //    return new Vector3(vertex.X, vertex.Y, vertex.Z);
        //}

        /// <summary>
        /// Tessellates a polygon and adds the resulting triangles to the given geometry.
        /// </summary>
        /// <param name="pool">Pool the tessellator takes its working set from.
        /// thread. When null, a pool is created for this call alone.</param>
        public static void Tesselate(IList<ContourVertex> contourVertices, AssetLoaderContext assetLoaderContext, IGeometry geometry, IGeometryGroup geometryGroup, bool counterClockwise = false, IPool pool = null)
        {
            if (assetLoaderContext.Options.DisableTesselation)
            {
                return;
            }
            if (contourVertices.Count == 3)
            {
                AddTriangle(assetLoaderContext,
                    geometry,
                    geometryGroup,
                    (IVertexData)contourVertices[0].Data,
                    (IVertexData)contourVertices[1].Data,
                    (IVertexData)contourVertices[2].Data,
                    counterClockwise);
                return;
            }
            var tess = new Tess(pool ?? new DefaultPool());
            tess.AddContour(contourVertices);
            tess.Tessellate(WindingRule.EvenOdd, ElementType.Polygons, 3, CombineCallback);
            for (var j = 0; j < tess.ElementCount; j++)
            {
                var baseIndex = j * 3;
                AddTriangle(assetLoaderContext,
                    geometry,
                    geometryGroup,
                    (IVertexData)tess.Vertices[tess.Elements[baseIndex]].Data,
                    (IVertexData)tess.Vertices[tess.Elements[baseIndex + 1]].Data,
                    (IVertexData)tess.Vertices[tess.Elements[baseIndex + 2]].Data,
                    counterClockwise);
            }
        }

        private static void AddTriangle(AssetLoaderContext assetLoaderContext, IGeometry geometry, IGeometryGroup geometryGroup, IVertexData v1, IVertexData v2, IVertexData v3, bool counterClockwise)
        {
            if (counterClockwise)
            {
                AddVertex(assetLoaderContext, geometry, geometryGroup, v3);
                AddVertex(assetLoaderContext, geometry, geometryGroup, v2);
                AddVertex(assetLoaderContext, geometry, geometryGroup, v1);
            }
            else
            {
                AddVertex(assetLoaderContext, geometry, geometryGroup, v1);
                AddVertex(assetLoaderContext, geometry, geometryGroup, v2);
                AddVertex(assetLoaderContext, geometry, geometryGroup, v3);
            }
        }

        private static void AddVertex(AssetLoaderContext assetLoaderContext, IGeometry geometry, IGeometryGroup geometryGroup, IVertexData vertexData)
        {
            geometry.AddVertex(assetLoaderContext,
                originalVertexIndex: vertexData.GetVertexIndex(geometryGroup),
                position: vertexData.GetPosition(geometryGroup),
                normal: vertexData.GetNormal(geometryGroup),
                tangent: vertexData.GetTangent(geometryGroup),
                color: vertexData.GetColor(geometryGroup),
                uv0: vertexData.GetUV1(geometryGroup),
                uv1: vertexData.GetUV2(geometryGroup),
                uv2: vertexData.GetUV3(geometryGroup),
                uv3: vertexData.GetUV4(geometryGroup), boneWeight: vertexData.GetBoneWeight(geometryGroup));
        }

        private static object CombineCallback(Vec3 position, object[] data, float[] weights)
        {
            Vector3 finalPosition = default;
            Vector3 finalNormal = default;
            Vector4 finalTangent = default;
            Color finalColor = default;
            Vector2 finalUV0 = default;
            Vector2 finalUV1 = default;
            Vector2 finalUV2 = default;
            Vector2 finalUV3 = default;
            int finalVertexIndex = 0;
            for (var i = 0; i < data.Length; i++)
            {
                var vertexData = (IVertexData)data[i];
                if (i == 0)
                {
                    finalVertexIndex = vertexData.GetVertexIndex(null);
                }
                finalPosition += weights[i] * vertexData.GetPosition(null);
                finalNormal += weights[i] * vertexData.GetNormal(null);
                finalTangent += weights[i] * vertexData.GetTangent(null);
                finalColor += weights[i] * vertexData.GetColor(null);
                finalUV0 += weights[i] * vertexData.GetUV1(null);
                finalUV1 += weights[i] * vertexData.GetUV2(null);
                finalUV2 += weights[i] * vertexData.GetUV3(null);
                finalUV3 += weights[i] * vertexData.GetUV4(null);
            }
            var interpolatedVertex = new InterpolatedVertex(finalPosition);
            interpolatedVertex.SetNormal(finalNormal, null);
            interpolatedVertex.SetTangent(finalTangent, null);
            interpolatedVertex.SetColor(finalColor, null);
            interpolatedVertex.SetUV1(finalUV0, null);
            interpolatedVertex.SetUV2(finalUV1, null);
            interpolatedVertex.SetUV3(finalUV2, null);
            interpolatedVertex.SetUV4(finalUV3, null);
            interpolatedVertex.SetVertexIndex(finalVertexIndex, null);
            return interpolatedVertex;
        }
    }
}

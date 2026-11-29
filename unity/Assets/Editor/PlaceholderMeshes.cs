// Meshes generated in code: the thin hex cap for the fogged and contested looks, and the sea plane.
// UVs are in world units times a texel scale, so the pixel textures keep one density everywhere.
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace KnowledgeEmpire.EditorTools
{
    internal static class PlaceholderMeshes
    {
        public const string Folder = "Assets/Placeholders/Meshes/";

        /// <summary>A pointy-top hexagonal prism, base at y = 0. Submesh 0 is the top, submesh 1 the sides.</summary>
        public static Mesh HexPrism(string name, float radius, float height, float uvPerUnit)
        {
            var corners = new Vector3[6];
            for (var i = 0; i < 6; i++)
            {
                var a = Mathf.Deg2Rad * (60 * i - 30);
                corners[i] = new Vector3(radius * Mathf.Cos(a), 0f, radius * Mathf.Sin(a));
            }
            var ring = new List<Vector3>();
            for (var i = 0; i < 6; i++) ring.Add(corners[i]);
            return Save(name, Prism(ring, 0f, height, uvPerUnit, centreTop: true));
        }

        /// <summary>A flat pointy-top hexagonal ring at y = 0; u runs round the rim, v from the inner edge (0) to the outer (1).</summary>
        public static Mesh HexRing(string name, float inner, float outer, float uvPerUnit)
        {
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            var u = 0f;
            for (var i = 0; i < 6; i++)
            {
                Vector3 Corner(int k, float r)
                {
                    var a = Mathf.Deg2Rad * (60 * k - 30);
                    return new Vector3(r * Mathf.Cos(a), 0f, r * Mathf.Sin(a));
                }
                var length = Vector3.Distance(Corner(i, outer), Corner(i + 1, outer)) * uvPerUnit;
                var start = vertices.Count;
                vertices.AddRange(new[] { Corner(i, inner), Corner(i, outer), Corner(i + 1, outer), Corner(i + 1, inner) });
                uvs.AddRange(new[] { new Vector2(u, 0f), new Vector2(u, 1f), new Vector2(u + length, 1f), new Vector2(u + length, 0f) });
                // Counter-clockwise corners seen from above, so this winding faces up.
                triangles.AddRange(new[] { start, start + 2, start + 1, start, start + 3, start + 2 });
                u += length;
            }
            var mesh = new Mesh();
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return Save(name, mesh);
        }

        public static Mesh Plane(float size, float uvPerUnit)
        {
            var h = size / 2f;
            var mesh = new Mesh
            {
                vertices = new[] { new Vector3(-h, 0, -h), new Vector3(-h, 0, h), new Vector3(h, 0, h), new Vector3(h, 0, -h) },
                uv = new[] { new Vector2(0, 0), new Vector2(0, size * uvPerUnit), new Vector2(size * uvPerUnit, size * uvPerUnit), new Vector2(size * uvPerUnit, 0) },
                triangles = new[] { 0, 1, 2, 0, 2, 3 },
            };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return Save("sea", mesh);
        }

        // Corners must run clockwise seen from above (Unity's front faces).
        private static Mesh Prism(IReadOnlyList<Vector3> ring, float bottom, float height, float uvPerUnit, bool centreTop)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var top = new List<int>();
            var sides = new List<int>();
            var topY = bottom + height;
            var n = ring.Count;

            vertices.Add(new Vector3(0, topY, 0));
            normals.Add(Vector3.up);
            uvs.Add(Vector2.zero);
            for (var i = 0; i < n; i++)
            {
                vertices.Add(new Vector3(ring[i].x, topY, ring[i].z));
                normals.Add(Vector3.up);
                uvs.Add(new Vector2(ring[i].x, ring[i].z) * uvPerUnit);
            }
            for (var i = 0; i < n; i++) top.AddRange(new[] { 0, 1 + (i + 1) % n, 1 + i });

            var u = 0f;
            for (var i = 0; i < n; i++)
            {
                var a = ring[i];
                var b = ring[(i + 1) % n];
                var normal = Vector3.Cross(b - a, Vector3.up).normalized * -1f;
                var start = vertices.Count;
                var length = Vector3.Distance(a, b) * uvPerUnit;
                vertices.AddRange(new[] { new Vector3(a.x, topY, a.z), new Vector3(b.x, topY, b.z), new Vector3(b.x, bottom, b.z), new Vector3(a.x, bottom, a.z) });
                normals.AddRange(new[] { normal, normal, normal, normal });
                uvs.AddRange(new[] { new Vector2(u, height * uvPerUnit), new Vector2(u + length, height * uvPerUnit), new Vector2(u + length, 0), new Vector2(u, 0) });
                sides.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
                u += length;
            }

            var mesh = new Mesh { subMeshCount = 2 };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(top, 0);
            mesh.SetTriangles(sides, 1);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }

        private static Mesh Save(string name, Mesh mesh)
        {
            System.IO.Directory.CreateDirectory(Folder);
            var path = Folder + name + ".asset";
            mesh.name = name;
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            EditorUtility.CopySerialized(mesh, existing);
            return existing;
        }
    }
}

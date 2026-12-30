using System;
using NUnit.Framework;
using UnityEngine;

namespace LastCrate.Tests
{
    public sealed class ProceduralExhibitTests
    {
        [TestCase("Bird", false, 44)]
        [TestCase("Wing", true, 8)]
        [TestCase("Wing", false, 8)]
        [TestCase("Sculpture", false, 32)]
        public void FacetsFitCell(string method, bool left, int faces)
        {
            // An asmdef cannot reference Assembly-CSharp directly.
            var factory = Type.GetType("LastCrate.ProceduralExhibits, Assembly-CSharp", true);
            var args = method == "Wing" ? new object[] { left } : Array.Empty<object>();
            var mesh = (Mesh)factory.GetMethod(method).Invoke(null, args);
            try
            {
                var vertices = mesh.vertices;
                var normals = mesh.normals;
                var uv = mesh.uv;
                var indices = mesh.triangles;
                Assert.AreEqual(faces*3, indices.Length);
                Assert.AreEqual(indices.Length, vertices.Length);
                Assert.AreEqual(vertices.Length, normals.Length);
                Assert.AreEqual(vertices.Length, uv.Length);
                for (int i = 0; i < indices.Length; i++)
                {
                    int j = indices[i];
                    Assert.That(j, Is.InRange(0, vertices.Length-1));
                    Assert.That(normals[j].magnitude, Is.EqualTo(1f).Within(.0001f));
                    Assert.That(uv[j].x, Is.InRange(0f, 1f));
                    Assert.That(uv[j].y, Is.InRange(0f, 1f));
                    var v = vertices[j];
                    if (method == "Wing")
                    {
                        float h = (float)factory.GetField("Hinge").GetRawConstantValue();
                        v += new Vector3(left ? -h : h, -h, 0);
                    }
                    Assert.That(v.x, Is.InRange(-.455f, .455f));
                    Assert.That(v.y, Is.InRange(-.455f, .455f));
                    Assert.That(v.z, Is.InRange(-.455f, .455f));
                }
                for (int i = 0; i < indices.Length; i += 3)
                {
                    int a = indices[i], b = indices[i+1], c = indices[i+2];
                    var face = Vector3.Cross(vertices[b]-vertices[a], vertices[c]-vertices[a]);
                    Assert.Greater(face.sqrMagnitude, 1e-10f);
                    Assert.Greater(Vector3.Dot(face.normalized, normals[a]), .999f);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(mesh);
            }
        }
    }
}

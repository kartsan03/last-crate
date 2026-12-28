using System.Collections.Generic;
using UnityEngine;

namespace LastCrate
{
    // Coordinates are in cells. Each fold owns its vertices so lighting stays flat across creases.
    public static class ProceduralExhibits
    {
        public const float Hinge = .09f;
        public const float Spread = 55f;

        sealed class Facets
        {
            readonly List<Vector3> vertices = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<int> indices = new List<int>();

            public void Face(Vector3 a, Vector3 b, Vector3 c)
            {
                int i = vertices.Count;
                vertices.Add(a);
                vertices.Add(b);
                vertices.Add(c);
                uv.Add(Vector2.zero);
                uv.Add(Vector2.right);
                uv.Add(Vector2.up);
                indices.Add(i);
                indices.Add(i+1);
                indices.Add(i+2);
            }

            // Both sides of a paper fold must be visible with Lit's back-face culling.
            public void Paper(Vector3 a, Vector3 b, Vector3 c)
            {
                Face(a, b, c);
                Face(c, b, a);
            }

            public Mesh Build(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(vertices);
                mesh.SetUVs(0, uv);
                mesh.SetTriangles(indices, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateTangents();
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        public static Mesh Bird()
        {
            var f = new Facets();
            var keel = new Vector3(0, -.305f, .04f);
            var breast = new Vector3(0, -.15f, -.26f);
            var back = new Vector3(0, .035f, .02f);
            var tail = new Vector3(0, .17f, .445f);
            var crown = new Vector3(0, .39f, -.29f);
            var throat = new Vector3(0, .26f, -.29f);
            var beak = new Vector3(0, .235f, -.45f);
            for (int side = -1; side <= 1; side += 2)
            {
                var shoulder = new Vector3(side*.145f, -.10f, -.125f);
                var hip = new Vector3(side*.12f, -.115f, .17f);
                var cheek = new Vector3(side*.052f, .29f, -.205f);
                f.Paper(keel, breast, shoulder);
                f.Paper(keel, shoulder, hip);
                f.Paper(keel, hip, tail);
                f.Paper(back, tail, hip);
                f.Paper(back, hip, shoulder);
                f.Paper(back, shoulder, cheek);
                f.Paper(shoulder, breast, throat);
                f.Paper(shoulder, throat, cheek);
                f.Paper(back, cheek, crown);
                f.Paper(crown, cheek, beak);
                f.Paper(cheek, throat, beak);
            }
            return f.Build("Folded bird");
        }

        // Separate hinge-local meshes avoid mirrored transforms and a skinned renderer.
        public static Mesh Wing(bool left)
        {
            float s = left ? -1 : 1;
            var f = new Facets();
            var root = new Vector3(0, 0, -.14f);
            var heel = new Vector3(0, 0, .16f);
            var ridge = new Vector3(.20f*s, .26f, .075f);
            var tip = new Vector3(.29f*s, .52f, .26f);
            var notch = new Vector3(.09f*s, .18f, .31f);
            f.Paper(root, heel, ridge);
            f.Paper(root, ridge, tip);
            f.Paper(ridge, notch, tip);
            f.Paper(heel, notch, ridge);
            return f.Build(left ? "Left wing" : "Right wing");
        }

        public static Mesh Sculpture()
        {
            var f = new Facets();
            Vector3 Ring(int i, float y, float radius)
            {
                float a = i * Mathf.PI / 4;
                return new Vector3(radius*Mathf.Cos(a), y, radius*Mathf.Sin(a));
            }
            for (int i = 0; i < 8; i++)
            {
                var a = Ring(i, -.305f, .17f);
                var b = Ring(i+1, -.305f, .17f);
                var c = Ring(i, .04f, .36f);
                var d = Ring(i+1, .04f, .36f);
                f.Face(Vector3.down*.305f, a, b);
                f.Face(a, c, b);
                f.Face(b, c, d);
                f.Face(c, Vector3.up*.42f, d);
            }
            return f.Build("Cut crystal");
        }
    }
}

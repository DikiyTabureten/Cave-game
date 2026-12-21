using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace CaveGame.Tests
{
    public class VectorRopeTests
    {
        private Transform _root;
        private KnotInkRenderer _ink;
        private LineRenderer Line(string name, int order, params Vector3[] points)
        {
            var line = LineFactory.Create(_root, name, null, .2f, Color.yellow, order);
            line.positionCount = points.Length;
            line.SetPositions(points);
            return line;
        }

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("Test").transform;
            var shader = Resources.Load<Shader>("VectorRope");
            Assert.IsNotNull(shader);
            Assert.IsTrue(shader.isSupported);
            _ink = new KnotInkRenderer(_root, null, null, null, null, .01f, shader);
        }

        [TearDown]
        public void TearDown()
        {
            _ink?.Dispose();
            Object.DestroyImmediate(_root.gameObject);
        }

        private Mesh Mesh(string name) => _root.Find(name).GetComponent<MeshFilter>().sharedMesh;

        [Test]
        public void SleevesOnlyAtExposedEndsAndReappearOnUndo()
        {
            var a = Line("First", 1, Vector3.zero, Vector3.zero, Vector3.right);
            var b = Line("Second", 1, Vector3.right, Vector3.right * 2);
            _ink.Sync();
            Assert.IsTrue(a.forceRenderingOff);
            var mesh = Mesh("VectorRope");
            Assert.IsTrue(mesh.uv2.Any(u => u.x == 1 && u.y == 0));
            Assert.IsTrue(mesh.uv2.Any(u => u.x == 0 && u.y == 1));
            Assert.IsFalse(mesh.uv2.Any(u => u.x == 1 && u.y == 1));
            b.enabled = false;
            _ink.Sync();
            Assert.IsTrue(mesh.uv2.Any(u => u.x == 1 && u.y == 1));
            a.positionCount = 1;
            _ink.Sync();
            Assert.AreEqual(0, mesh.vertexCount);
        }

        [Test]
        public void CrossingFollowsBraidDistanceAndIsDrawnAboveSupports()
        {
            Line("Main", 1, Vector3.zero, Vector3.right * 3);
            var bridge = Line("Top", KnotSorting.CrossingTopOrder(1), Vector3.right, Vector3.right * 2);
            var grip = Line("Grip", KnotSorting.OverlayOrder, Vector3.zero, Vector3.up);
            _ink.Sync();
            var top = Mesh("VectorBridges");
            Assert.IsFalse(grip.forceRenderingOff);
            Assert.IsTrue(top.uv2.All(u => u == Vector2.zero));
            Assert.AreEqual(5, top.uv3[0].x, .001f);
            Assert.Greater(_root.Find("VectorBridges").GetComponent<Renderer>().sortingOrder,
                KnotInkStyle.SortingOrder(9, KnotInkStyle.Layer.Highlight));
            bridge.enabled = false;
            _ink.Sync();
            Assert.AreEqual(0, top.vertexCount);
        }

        [Test]
        public void ExtendingTheTipDoesNotStretchTheExistingBraid()
        {
            var line = Line("Pull", 1, Vector3.zero, Vector3.right, 2 * Vector3.right);
            _ink.Sync();
            var mesh = Mesh("VectorRope");
            var before = mesh.uv;
            line.SetPosition(2, 4 * Vector3.right);
            _ink.Sync();
            Assert.AreEqual(5, before[4].x, .001f);
            Assert.AreEqual(before[4], mesh.uv[4]);
            Assert.AreEqual(20, mesh.uv[6].x, .001f);
        }

        [Test]
        public void FoldIsContinuousAndFiniteEvenWithRepeatedPoints()
        {
            Line("Loop", 1, Vector3.zero, Vector3.up, Vector3.up, Vector3.zero);
            _ink.Sync();
            var mesh = Mesh("VectorRope");
            Assert.Greater(mesh.vertexCount, 0);
            Assert.IsTrue(mesh.uv2.All(u => u == Vector2.zero));
            Assert.IsTrue(mesh.vertices.All(v => v.sqrMagnitude < 4));
        }
    }
}

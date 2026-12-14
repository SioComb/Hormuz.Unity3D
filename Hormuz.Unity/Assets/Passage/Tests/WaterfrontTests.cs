using NUnit.Framework;
using UnityEngine;

namespace Passage.Tests
{
    public class WaterfrontTests
    {
        [Test]
        public void BuildingsFaceWaterAndRemainClearOfGuide()
        {
            var chart = new Coast(Resources.Load<TextAsset>("Coastline").text);
            foreach (var site in Waterfront.Sites)
            {
                for (int x = -600; x <= 600; x += 200)
                {
                    Assert.IsTrue(chart.IsLand(site.Point(x, -150)), $"Inland {site.Position}, x={x}");
                    Assert.IsFalse(chart.IsLand(site.Point(x, 150)), $"Seaward {site.Position}, x={x}");
                }
                for (int i = 1; i < Voyage.Guide.Length; ++i)
                {
                    var leg = new Coast.Edge(Voyage.Guide[i - 1], Voyage.Guide[i]);
                    Assert.Greater(leg.DistanceSquared(site.Position), 2000 * 2000);
                }
            }
        }

        [Test]
        public void TravelCullsDistantDistrictsAndReusesTheSameMeshesOnReturn()
        {
            var land = new GameObject("Waterfront test");
            var data = new Relief(Resources.Load<TextAsset>("Relief"));
            var terrain = new Material(Resources.Load<Shader>("Solid"));
            var ports = new Waterfront(land.transform, data, terrain);
            try
            {
                ports.Refresh(Voyage.Start, Vector3.up);
                var terminal = land.transform.GetChild(0).GetComponent<MeshFilter>();
                var mesh = terminal.sharedMesh;
                Assert.IsTrue(terminal.gameObject.activeSelf);
                Assert.AreEqual(2, terrain.GetInt("_DistrictCount"));
                Assert.IsFalse(terminal.transform.GetChild(0).gameObject.activeInHierarchy);
                Assert.AreEqual(Waterfront.Sites.Length, land.transform.childCount);
                Assert.IsEmpty(land.GetComponentsInChildren<Collider>(true));
                foreach (Transform district in land.transform)
                {
                    var model = district.GetComponent<MeshFilter>().sharedMesh;
                    Assert.That(model.vertexCount, Is.InRange(1000, 65535));
                    Assert.Less(model.bounds.extents.magnitude, 1500);
                }
                var origin = terminal.transform.position;
                ports.Refresh(Voyage.Guide[6], Vector3.down);
                Assert.IsFalse(terminal.gameObject.activeSelf);
                Assert.IsNotEmpty(land.GetComponentsInChildren<MeshRenderer>());
                ports.Refresh(Vector2.right * 900000, Vector3.down);
                Assert.Zero(terrain.GetInt("_DistrictCount"));
                ports.Refresh(Voyage.Start, Vector3.down);
                Assert.AreEqual(2, terrain.GetInt("_DistrictCount"));
                Assert.IsTrue(terminal.gameObject.activeSelf);
                Assert.AreSame(mesh, terminal.sharedMesh);
                Assert.IsTrue(terminal.transform.GetChild(0).gameObject.activeInHierarchy);
                Assert.AreEqual(origin, terminal.transform.position);
                var paint = terminal.GetComponent<Renderer>().sharedMaterial;
                Assert.AreEqual(-1, paint.GetVector("_Sun").y);
            }
            finally
            {
                ports.Dispose();
                Object.Destroy(land);
                Object.Destroy(terrain);
            }
        }
    }
}

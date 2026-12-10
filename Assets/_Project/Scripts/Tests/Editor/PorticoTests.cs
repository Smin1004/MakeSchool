using System.Linq;
using MakeSchool.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace MakeSchool.Tests
{
    /// <summary>보류(hold) 포르티코 블록은 속이 찬 매스가 아니라 지붕판(top_y까지)과 기둥으로 생성되고, 그 밑을 지나갈 수 있다.</summary>
    public class PorticoTests
    {
        [Test]
        public void HeldPorticoBecomesRoofPlateAndColumns()
        {
            var m = CampusMenu.LoadModel();
            foreach (var b in m.buildings)
                foreach (var k in b.heldBlocks.Where(k => k.kind == "portico"))
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ProjectPaths.BuildingPrefab(b.code));
                    if (prefab == null) Assert.Ignore("외관 프리팹 없음: 전체 재생성 먼저");
                    string name = k.id.Replace('#', '_') + "_Portico";
                    var go = prefab.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);
                    Assert.IsNotNull(go, $"{k.id}: 포르티코 오브젝트");
                    Assert.IsNull(prefab.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == k.id.Replace('#', '_')), "속이 찬 매스는 없음");
                    var mesh = go.GetComponent<MeshFilter>().sharedMesh; float py = prefab.transform.position.y;
                    Assert.AreEqual(k.TopY, mesh.bounds.max.y + py, 0.01f, "지붕판 윗면 = top_y");
                    Assert.IsNotNull(go.GetComponent<MeshCollider>());
                    // 1층 바닥 + 1.7 m 높이에서 블록 가운데는 비어 있어야 한다 (기둥은 가장자리)
                    var c = MakeSchool.Geo.Polygon2D.Centroid(k.Outline());
                    var ray = new Ray(new Vector3(c.x, k.groundFloorY + 1.7f, c.y) - prefab.transform.position, Vector3.up);
                    var verts = mesh.vertices; var tris = mesh.triangles; float lowest = float.MaxValue;
                    for (int i = 0; i < tris.Length; i += 3)
                    {
                        Vector3 a = verts[tris[i]], bb = verts[tris[i + 1]], cc = verts[tris[i + 2]];
                        if (Mathf.Min(a.y, bb.y, cc.y) < lowest && Mathf.Max(a.y, bb.y, cc.y) < k.groundFloorY + 1.7f - py && Inside2D(ray.origin, a, bb, cc)) lowest = Mathf.Min(a.y, bb.y, cc.y);
                    }
                    Assert.AreEqual(float.MaxValue, lowest, "가운데 1.7 m 아래에 막는 면 없음");
                }
        }

        static bool Inside2D(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
        {
            float d1 = (p.x - b.x) * (a.z - b.z) - (a.x - b.x) * (p.z - b.z), d2 = (p.x - c.x) * (b.z - c.z) - (b.x - c.x) * (p.z - c.z), d3 = (p.x - a.x) * (c.z - a.z) - (c.x - a.x) * (p.z - a.z);
            return !((d1 < 0 || d2 < 0 || d3 < 0) && (d1 > 0 || d2 > 0 || d3 > 0));
        }
    }
}

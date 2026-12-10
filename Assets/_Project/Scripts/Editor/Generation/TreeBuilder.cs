using System.Collections.Generic;
using UnityEngine;

namespace MakeSchool.EditorTools.Generation
{
    /// <summary>
    /// 23단계 절차 생성 나무(모양은 모두 추정(임시)). 줄기(위로 가늘어지는 각기둥) + 가지 몇 개 + 겹친 수관 덩어리 3~5개(흔들린 타원체, 부드러운 법선).
    /// 종류: broadleaf(활엽, 둥근 덩어리를 가운데와 둘레에), conifer(침엽, 아래가 넓고 위로 좁아지는 납작한 덩어리 층), shrub(관목, 줄기 없이 땅에 붙은 덩어리).
    /// 수관 지름과 높이는 넘겨받은 값(데이터 지름, 높이 = 지름 × 비율)에 정확히 맞춘다: 수관의 가장 먼 점 = 지름/2, 꼭대기 = 높이.
    /// 서브메시: 0 줄기·가지, 1 활엽 잎, 2 침엽 잎, 3 관목 잎. UV는 m 단위(텍스처 size_m로 반복).
    /// </summary>
    public class TreeBuilder
    {
        public const int SubTrunk = 0, SubBroad = 1, SubConifer = 2, SubShrub = 3, Subs = 4;
        public enum Kind { Broadleaf, Conifer, Shrub }
        readonly List<Vector3> v = new(); readonly List<Vector3> n = new(); readonly List<Vector2> uv = new();
        readonly List<int>[] tris; public Vector3 origin;
        public TreeBuilder() { tris = new List<int>[Subs]; for (int i = 0; i < Subs; i++) tris[i] = new List<int>(); }
        public int TriangleCount { get { int s = 0; foreach (var t in tris) s += t.Count / 3; return s; } }

        public Mesh ToMesh(string name)
        {
            var m = new Mesh { name = name, indexFormat = v.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.subMeshCount = Subs;
            for (int i = 0; i < Subs; i++) m.SetTriangles(tris[i], i);
            m.RecalculateBounds(); m.RecalculateTangents(); return m;
        }

        /// <summary>at = 밑동(지면), d = 수관 지름, h = 높이, trunkH = 줄기가 드러난 높이(수관 밑), trunkR = 밑동 반지름, detail 0 = 가까이(가지·고해상), 1 = 멀리/숲 안쪽.</summary>
        public void Tree(Vector3 at, Kind kind, float d, float h, float trunkH, float trunkR, int seed, int detail)
        {
            var rnd = new System.Random(seed);
            float Rf(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            float R = d / 2;
            // 줄기: 관목은 없음. 침엽은 꼭대기 가까이까지, 활엽은 수관 가운데까지
            if (kind != Kind.Shrub)
            {
                float top = kind == Kind.Conifer ? h * 0.85f : trunkH + (h - trunkH) * 0.55f;
                Limb(at + Vector3.down * 0.3f, at + Vector3.up * top + new Vector3(Rf(-0.1f, 0.1f), 0, Rf(-0.1f, 0.1f)) * R, trunkR, trunkR * 0.35f, detail == 0 ? 7 : 4);
                if (detail == 0 && kind == Kind.Broadleaf)
                {
                    int nb = rnd.Next(3, 5); float a0 = Rf(0, Mathf.PI * 2);
                    for (int i = 0; i < nb; i++)
                    {
                        float ang = a0 + i * Mathf.PI * 2 / nb + Rf(-0.4f, 0.4f), y = trunkH + Rf(0.0f, 0.35f) * (h - trunkH), up = Rf(0.6f, 1.0f);
                        var dir = new Vector3(Mathf.Cos(ang), up, Mathf.Sin(ang)).normalized;
                        float len = R * Rf(0.55f, 0.8f) / Mathf.Max(0.3f, new Vector2(dir.x, dir.z).magnitude) * 0.8f;
                        Limb(at + Vector3.up * y, at + Vector3.up * y + dir * len, trunkR * 0.45f, trunkR * 0.15f, 5);
                    }
                }
            }
            // 수관 덩어리 (중심 c, 가로 반지름 rx, 세로 반지름 ry)
            var blobs = new List<(Vector3 c, float rx, float ry)>();
            int nBlob = rnd.Next(3, 6); float phase = Rf(0, Mathf.PI * 2);
            float ch = h - trunkH; // 수관 높이
            switch (kind)
            {
                case Kind.Broadleaf:
                {
                    blobs.Add((new Vector3(0, trunkH + ch * 0.55f, 0), R * 0.62f, ch * 0.45f));
                    for (int i = 1; i < nBlob; i++)
                    {
                        float ang = phase + i * Mathf.PI * 2 / (nBlob - 1) + Rf(-0.3f, 0.3f), off = R * Rf(0.3f, 0.45f), rx = R * Rf(0.42f, 0.55f);
                        blobs.Add((new Vector3(Mathf.Cos(ang) * off, trunkH + ch * Rf(0.3f, 0.6f), Mathf.Sin(ang) * off), rx, rx * Rf(0.7f, 0.85f)));
                    }
                    break;
                }
                case Kind.Conifer:
                {
                    for (int i = 0; i < nBlob; i++)
                    {
                        float t = (i + 0.5f) / nBlob, rx = R * Mathf.Lerp(0.95f, 0.3f, t) * Rf(0.9f, 1.05f);
                        blobs.Add((new Vector3(Rf(-0.08f, 0.08f) * R, trunkH + ch * Mathf.Lerp(0.15f, 0.85f, t), Rf(-0.08f, 0.08f) * R), rx, Mathf.Max(ch / nBlob * 0.9f, rx * 0.45f)));
                    }
                    break;
                }
                default:
                {
                    for (int i = 0; i < nBlob; i++)
                    {
                        float ang = phase + i * Mathf.PI * 2 / nBlob, off = i == 0 ? 0 : R * Rf(0.25f, 0.45f), rx = R * Rf(0.45f, 0.6f);
                        blobs.Add((new Vector3(Mathf.Cos(ang) * off, h * Rf(0.35f, 0.5f), Mathf.Sin(ang) * off), rx, h * Rf(0.4f, 0.5f)));
                    }
                    break;
                }
            }
            int sub = kind == Kind.Broadleaf ? SubBroad : kind == Kind.Conifer ? SubConifer : SubShrub;
            int lon = detail == 0 ? 9 : 6, lat = detail == 0 ? 6 : 4;
            int first = v.Count;
            var crownC = new Vector3(0, trunkH + ch * 0.5f, 0);
            foreach (var (c, rx, ry) in blobs) Blob(at, c, rx, ry, crownC, lon, lat, sub, rnd);
            // 수관을 데이터 치수에 맞춘다: 가장 먼 수평 거리 = R, 꼭대기 = h, 밑동 축 기준 (밑은 줄기 위로)
            float maxR = 0, maxY = float.MinValue, minY = float.MaxValue;
            for (int i = first; i < v.Count; i++) { var q = v[i] - at; maxR = Mathf.Max(maxR, new Vector2(q.x, q.z).magnitude); maxY = Mathf.Max(maxY, q.y); minY = Mathf.Min(minY, q.y); }
            float baseY = kind == Kind.Shrub ? Mathf.Max(0.05f, minY) : Mathf.Max(trunkH * 0.85f, minY), sxz = R / Mathf.Max(1e-3f, maxR), sy = (h - baseY) / Mathf.Max(1e-3f, maxY - minY);
            for (int i = first; i < v.Count; i++)
            {
                var q = v[i] - at; v[i] = at + new Vector3(q.x * sxz, baseY + (q.y - minY) * sy, q.z * sxz);
                var nn = n[i]; n[i] = new Vector3(nn.x / sxz, nn.y / sy, nn.z / sxz).normalized;
            }
        }

        /// <summary>a에서 b로 가늘어지는 각기둥(ra → rb).</summary>
        void Limb(Vector3 a, Vector3 b, float ra, float rb, int seg)
        {
            var ax = (b - a).normalized; var s1 = Vector3.Cross(ax, Mathf.Abs(ax.y) > 0.9f ? Vector3.right : Vector3.up).normalized; var s2 = Vector3.Cross(ax, s1);
            float len = (b - a).magnitude; int b0 = v.Count;
            for (int i = 0; i <= seg; i++)
            {
                float t = i * Mathf.PI * 2 / seg; var dir = s1 * Mathf.Cos(t) + s2 * Mathf.Sin(t);
                v.Add(a + dir * ra); n.Add(dir); uv.Add(new Vector2(t * ra, 0));
                v.Add(b + dir * rb); n.Add(dir); uv.Add(new Vector2(t * ra, len));
            }
            for (int i = 0; i < seg; i++) { int k = b0 + i * 2; tris[SubTrunk].AddRange(new[] { k, k + 3, k + 1, k, k + 2, k + 3 }); }
        }

        /// <summary>흔들린 타원체. 법선은 덩어리 법선과 수관 전체 중심에서 바깥 방향을 반씩 섞음(잎 덩어리가 하나의 수관처럼 밝아지게).</summary>
        void Blob(Vector3 at, Vector3 c, float rx, float ry, Vector3 crownC, int lon, int lat, int sub, System.Random rnd)
        {
            int b0 = v.Count; var noise = new float[(lat + 1) * lon];
            for (int i = 0; i < noise.Length; i++) noise[i] = 1f + ((float)rnd.NextDouble() * 2 - 1) * 0.14f;
            for (int j = 0; j <= lat; j++)
            {
                float th = Mathf.PI * j / lat - Mathf.PI / 2;
                for (int i = 0; i <= lon; i++)
                {
                    float ph = Mathf.PI * 2 * i / lon; float k = (j == 0 || j == lat) ? 1f : noise[j * lon + i % lon];
                    var dir = new Vector3(Mathf.Cos(th) * Mathf.Cos(ph), Mathf.Sin(th), Mathf.Cos(th) * Mathf.Sin(ph));
                    var p = c + new Vector3(dir.x * rx, dir.y * ry, dir.z * rx) * k;
                    var bn = new Vector3(dir.x / rx, dir.y / ry, dir.z / rx).normalized; var cn = (p - crownC).normalized;
                    v.Add(at + p); n.Add((bn + cn).normalized); uv.Add(new Vector2(ph * rx, (th + Mathf.PI / 2) * ry));
                }
            }
            for (int j = 0; j < lat; j++)
                for (int i = 0; i < lon; i++)
                {
                    int a = b0 + j * (lon + 1) + i, b = a + lon + 1;
                    tris[sub].AddRange(new[] { a, b, b + 1, a, b + 1, a + 1 });
                }
        }
    }
}

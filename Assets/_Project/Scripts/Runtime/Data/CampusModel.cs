using System;
using System.Collections.Generic;
using UnityEngine;

namespace MakeSchool.Data
{
    /// <summary>
    /// campus_local.json을 정규화한 모델. 모든 Y는 프로젝트 기준(해발 − 40.0)으로 변환된 값.
    /// 값이 없으면 float.NaN.
    /// </summary>
    [Serializable]
    public class CampusModel
    {
        public float dataDatumM = float.NaN;          // 데이터 파일의 elevation_datum_m
        public float yCorrection;                     // 데이터 *_y 값에 더한 보정 (dataDatum − 40)
        public List<BuildingSpec> buildings = new();  // B01~B11 (+ 병합된 U 동)
        public List<BuildingSpec> unidentified = new();
        public List<SurroundingSpec> surroundings = new();
        public List<AreaSpec> areas = new();
        public List<LineSpec> lines = new();
        public List<SpotElevation> spots = new();      // VWorld 주요 지점 표고
        public List<SpotElevation> profilePoints = new(); // VWorld 단면 점
        /// <summary>environment.json의 관측 지형점: 도로·보도·계단의 OSM 점 위치에서 읽은 지형 Y, 급경사 점의 위·아래 Y.</summary>
        public List<SpotElevation> envPoints = new();
        /// <summary>environment.json의 도로·보도·계단 선 (위치 OSM, 높이 관측 지형).</summary>
        public List<PathSpec> paths = new();
        /// <summary>environment.json에서 located=false라 만들지 않는 항목 이름.</summary>
        public List<string> unlocated = new();
        /// <summary>로드뷰 촬영점의 관측 지면 (compare_views.json ground_y, VWorld).</summary>
        public List<SpotElevation> viewGround = new();
        public List<TreeSpec> trees = new();
        public List<ForestSpec> forests = new();
        /// <summary>environment.json ground_cover(항공사진 판독, 목록 순서 = 칠하는 순서). ref가 있으면 그 항목의 외곽선.</summary>
        public List<GroundCoverSpec> groundCover = new();
        public string groundCoverRule = "";
        public List<LineFeatureSpec> retainingWalls = new();
        /// <summary>P0 environment.json raised_terraces(9d8cc4a): 지형 격자에 없거나 번진 단.</summary>
        public List<RaisedTerraceSpec> raisedTerraces = new();
        public List<FenceSpec> fences = new();
        public List<GatePartSpec> gateParts = new();
        /// <summary>외부 환경 중 만들지 않는 것(hold, 크기 미확보 등)과 이유.</summary>
        public List<(string id, string name, string why)> skippedOutdoor = new();
        /// <summary>위치가 관측된 길가 시설물(environment.json street_furniture: 전신주 등). 크기는 미확보.</summary>
        public List<(string id, string kind, string name, Vector2 pos, float y, string note)> furniture = new();
        public DemGrid dem;                             // 30 m DEM (보조)
        public List<string> warnings = new();

        public BuildingSpec Find(string code) => buildings.Find(b => b.code == code);
    }

    [Serializable]
    public class BuildingSpec
    {
        public string code, name, nameEn;
        public string schema;                 // "blocks" | "legacy"
        public List<BlockSpec> blocks = new();
        /// <summary>mass_status = "hold": 매스를 만들지 않고 보고서에만 남기는 블록.</summary>
        public List<BlockSpec> heldBlocks = new();
        public List<Vector2> footprintOsm = new();
        public List<Vector2> footprintCorrected = new();
        public List<EntranceSpec> entrances = new();
        public Vector2 marker = new(float.NaN, float.NaN);
        public float groundFloorY = float.NaN;
        public float lowestExposedY = float.NaN;
        public string notes;
        public bool HasMass => blocks.Count > 0;
    }

    [Serializable]
    public class BlockSpec
    {
        public string id, name, kind, shape = "prism", conf, basis;
        public List<Vector2> footprint = new();
        /// <summary>P0가 정리하기 전 측정 외곽선(1.5 m 칸 경계). 검증 보고서의 거리 비교에만 쓰고 생성에는 쓰지 않는다.</summary>
        public List<Vector2> footprintMeasured = new();
        public string footprintStatus;
        public Vector2 center; public float radius;
        /// <summary>고리(shape = ring) 안쪽 반지름. -1 = 미확보. 바깥 반지름은 radius.</summary>
        public float innerRadius = -1;
        /// <summary>박공지붕. null이면 평지붕.</summary>
        [NonSerialized] public RoofSpec roof;
        public List<RecessBand> recessBands = new();
        /// <summary>흙에 묻히는 벽 변 (earth_bermed). 변 좌표와 벽 앞 지형의 1층 바닥 위 높이.</summary>
        public List<BermEdge> bermed = new();
        public bool IsRing => shape == "ring";
        public float groundFloorY = float.NaN;
        public int floorsAbove, floorsBelow;
        public float floorHeight = float.NaN, basementFloorHeight = float.NaN;
        public float parapet = float.NaN;
        /// <summary>관측 최고점(파라펫 상단) Y. 없으면 NaN.</summary>
        public float topY = float.NaN;
        /// <summary>관측 최고점(박공·돌출 포함) Y. 참고용.</summary>
        public float topMaxY = float.NaN;
        /// <summary>블록 아래 가장 낮은 지면 Y (관측). 기초 스커트 깊이에 사용.</summary>
        public float lowestGroundY = float.NaN;
        public float areaM2 = float.NaN;
        /// <summary>이 블록을 받치는 블록의 id (옥탑·계단실). 없으면 null.</summary>
        public string supportedBy;
        public string massStatus = "include", holdReason;

        public float Parapet => roof != null || float.IsNaN(parapet) ? 0f : parapet;
        public float BasementH => float.IsNaN(basementFloorHeight) ? floorHeight : basementFloorHeight;

        /// <summary>지붕 슬래브 상면 Y.</summary>
        public float RoofSlabY
        {
            get
            {
                if (roof != null) return roof.eaveY;
                if (!float.IsNaN(topY)) return topY - Parapet;
                return groundFloorY + floorsAbove * floorHeight;
            }
        }
        public float TopY => roof != null ? roof.ridgeY : float.IsNaN(topY) ? RoofSlabY + Parapet : topY;
        /// <summary>가장 아래 층 바닥 Y (지하층 포함).</summary>
        public float BottomY => groundFloorY - floorsBelow * (float.IsNaN(BasementH) ? 0f : BasementH);

        /// <summary>층 바닥 Y 목록 (최하층부터, 지붕 슬래브 제외).</summary>
        public List<float> FloorLevels()
        {
            var l = new List<float>();
            for (int k = floorsBelow; k >= 1; k--) l.Add(groundFloorY - k * BasementH);
            if (floorsAbove <= 0) { l.Add(groundFloorY); return l; }
            // 관측 지붕고가 있으면 위층 층고를 관측 지붕에 맞춘다 (마지막 층이 흡수하지 않고 균등 배분).
            float fh = floorHeight;
            if ((roof != null || !float.IsNaN(topY)) && floorsAbove > 0) fh = (RoofSlabY - groundFloorY) / floorsAbove;
            for (int i = 0; i < floorsAbove; i++) l.Add(groundFloorY + i * fh);
            return l;
        }

        public List<Vector2> Outline()
        {
            if ((shape == "cylinder" || shape == "ring") && radius > 0) return Geo.Polygon2D.Circle(center, radius, 32);
            return footprint;
        }
    }

    /// <summary>박공: 지붕 슬래브 = eaveY, 최고 = ridgeY.</summary>
    [Serializable]
    public class RoofSpec { public string type, conf; public float eaveY, ridgeY; public Vector2 ridgeFrom, ridgeTo; }

    /// <summary>물린 층: 적힌 변의 벽을 Y 구간만 안으로 물린다. inset ≤ 0이면 미확보.</summary>
    [Serializable]
    public class RecessBand
    {
        public float y0, y1, inset = -1; public string conf, source, use = "", openEdges = "", innerWall = "", insetConf = "";
        /// <summary>기둥만 있는 열린 층(use에 "필로티" 또는 "기둥 회랑", P0 099c097).</summary>
        public bool IsPilotis => (use ?? "").Contains("필로티") || (use ?? "").Contains("회랑");
        public List<EdgeRef> edges = new();
        [Serializable] public class EdgeRef { public string label; public Vector2 a, b; }
    }

    [Serializable] public class BermEdge { public Vector2 a, b; public float aboveFloorMin, aboveFloorMax; }

    [Serializable]
    public class EntranceSpec
    {
        public Vector2 pos; public float groundY = float.NaN; public string source, conf, note, status;
        /// <summary>문이 있는 층 ("1F", "B1", "2F"…). 없거나 "미확인"이면 null.</summary>
        public string floor, floorConf;
        /// <summary>후보 출입구: 마커만 만들고 지형 제어점·보행 목적지로 쓰지 않는다.</summary>
        public bool IsCandidate => status == "candidate";
        /// <summary>28단계: 차량 출입구(P0 use에 "차량", 예: 지하주차장). 보행 문·실내 진입에 쓰지 않는다.</summary>
        public string use = "";
        public bool IsVehicle => use != null && use.Contains("차량");
        /// <summary>벽에서 떨어진 출입구의 실제 문(P0 door_*): 문이 있는 블록, 벽 위 점, 문 층과 그 바닥 높이, 출입구 지면에서 오르는 높이. 없으면 doorBlock = null.</summary>
        public string doorBlock, doorFloor, doorBasis, doorConf, doorNote; public int doorEdge = -1; public Vector2 doorPos; public float doorFloorY = float.NaN, doorRise = float.NaN;
        public bool HasDoor => !string.IsNullOrEmpty(doorBlock);
        /// <summary>문 위치: door_*가 있으면 벽 위 문 점, 없으면 출입구 점.</summary>
        public Vector2 DoorPoint => HasDoor ? doorPos : pos;
    }

    [Serializable]
    public class SurroundingSpec
    {
        public string id, name, kind, role, heightSource;
        public List<Vector2> footprint = new();
        public float heightM = float.NaN; public float levels = float.NaN;
        /// <summary>30단계: 생성 출처. "osm"(OSM·P0 자료) / "procedural_villa"(OSM에 빠진 빌라 지역을 채운 절차 생성, 추정 — 다른 자료가 오면 이것만 바꿈).</summary>
        public string origin = "osm";
        /// <summary>P0 neighborhood.json ground_y(SRTM, ±5 m). 쓰지 않고 비교용으로만 둠(모델 지형·원경 고리 높이에 앉힘).</summary>
        public float p0GroundY = float.NaN;
    }

    [Serializable]
    public class AreaSpec { public string id, role, name, kind; public List<Vector2> footprint = new(); }

    [Serializable]
    public class LineSpec { public string id, role, name, kind; public List<Vector2> points = new(); }

    [Serializable]
    public class PathSpec
    {
        public string id, group, kind, name, zone, note;   // group: roads | paths | stairs
        public List<Vector3> points = new();
        public bool crossing, oneway;
        public float widthM = -1, riseM = float.NaN; public int stepCount = -1; // -1 = 미확보
        public Vector2 P(int i) => new(points[i].x, points[i].z);
    }

    [Serializable] public class TreeSpec { public string id, leaf, note; public Vector2 pos; public float y, crownD; }
    [Serializable] public class ForestSpec { public string id, name; public List<Vector2> outline = new(); }
    [Serializable] public class GroundCoverSpec { public string id, cover, name, refId, outlineFrom; public List<Vector2> outline = new(); }
    [Serializable] public class LineFeatureSpec { public string id, name, note; public List<Vector2> points = new(); public float dropMin, dropMax, heightM = -1;
        /// <summary>29단계 P0 fa23ee9 낮은 옹벽(단): 점마다 위·아래 지면 Y(관측), 높은 쪽 방향</summary>
        public bool step; public List<float> topY = new(), bottomY = new(); public Vector2 highDir; }
    [Serializable] public class RaisedTerraceSpec { public string id, topConf; public float topY; public List<Vector2> outline = new(); public List<int> wallEdges = new(); }
    [Serializable] public class FenceSpec { public string id, name; public List<Vector2> outline = new(); public float heightM = -1; }
    [Serializable] public class GatePartSpec { public string name; public Vector2 pos; }

    [Serializable]
    public class SpotElevation { public string name; public Vector2 pos; public float y; }

    [Serializable]
    public class DemGrid
    {
        public float x0, z0, step; public int nx, nz; public float[] y; // 프로젝트 Y
        public float Sample(float x, float z)
        {
            float fx = Mathf.Clamp((x - x0) / step, 0, nx - 1.001f), fz = Mathf.Clamp((z - z0) / step, 0, nz - 1.001f);
            int ix = (int)fx, iz = (int)fz; float tx = fx - ix, tz = fz - iz;
            float a = y[iz * nx + ix], b = y[iz * nx + ix + 1], c = y[(iz + 1) * nx + ix], d = y[(iz + 1) * nx + ix + 1];
            return Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(c, d, tx), tz);
        }
        /// <summary>가우시안 평활 사본 (가장자리는 남은 가중치로 정규화).</summary>
        public DemGrid Smoothed(float sigma)
        {
            var g = new DemGrid { x0 = x0, z0 = z0, step = step, nx = nx, nz = nz, y = new float[y.Length] };
            int r = Mathf.CeilToInt(3f * sigma / step);
            var tmp = new float[y.Length];
            for (int pass = 0; pass < 2; pass++)
            {
                var src = pass == 0 ? y : tmp; var dst = pass == 0 ? tmp : g.y;
                for (int iz = 0; iz < nz; iz++)
                    for (int ix = 0; ix < nx; ix++)
                    {
                        float s = 0, w = 0;
                        for (int k = -r; k <= r; k++)
                        {
                            int jx = pass == 0 ? ix + k : ix, jz = pass == 0 ? iz : iz + k;
                            if (jx < 0 || jz < 0 || jx >= nx || jz >= nz) continue;
                            float q = k * step / sigma, e = Mathf.Exp(-0.5f * q * q);
                            s += e * src[jz * nx + jx]; w += e;
                        }
                        dst[iz * nx + ix] = s / w;
                    }
            }
            return g;
        }
        public bool Covers(float x, float z) => x >= x0 && z >= z0 && x <= x0 + (nx - 1) * step && z <= z0 + (nz - 1) * step;
    }
}

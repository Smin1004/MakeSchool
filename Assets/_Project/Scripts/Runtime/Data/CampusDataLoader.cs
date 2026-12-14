using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using MakeSchool.Geo;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace MakeSchool.Data
{
    /// <summary>
    /// Reference 데이터(campus_local.json, vworld_measurements.json, terrain_dem30m.json)를 읽어 CampusModel로 정규화.
    /// P0 스키마가 바뀌는 중이라 필드 이름 별칭을 허용하고, 기준고도가 40.0이 아니면 Y를 보정한다.
    /// 해발(*_elev_m) 필드가 있으면 그것을 우선해 Y = 해발 − 40.0으로 직접 계산한다.
    /// </summary>
    public static class CampusDataLoader
    {
        public static CampusModel Load(string campusJson, string vworldJson = null, string demJson = null, string environmentJson = null)
        {
            var m = new CampusModel();
            var root = JObject.Parse(campusJson);
            var meta = root["meta"] as JObject;
            m.dataDatumM = F(meta, "elevation_datum_m");
            if (float.IsNaN(m.dataDatumM))
            {
                m.dataDatumM = CampusGeo.DatumM;
                m.warnings.Add("meta.elevation_datum_m 없음 → 40.0으로 가정");
            }
            m.yCorrection = m.dataDatumM - CampusGeo.DatumM;
            if (Mathf.Abs(m.yCorrection) > 1e-3f)
                m.warnings.Add($"데이터 기준고도 {m.dataDatumM} ≠ 프로젝트 40.0 → *_y 값에 {m.yCorrection:+0.0;-0.0} 보정 (해발 필드가 있으면 해발 우선)");

            foreach (var b in Arr(root, "buildings")) m.buildings.Add(ParseBuilding((JObject)b, m));
            foreach (var b in Arr(root, "unidentified_buildings")) m.unidentified.Add(ParseBuilding((JObject)b, m));
            MergeLegacyUnidentified(m);

            foreach (JObject s in Arr(root, "surrounding_buildings"))
            {
                m.surroundings.Add(new SurroundingSpec
                {
                    id = S(s, "osm_id", "id"), name = S(s, "name"), kind = S(s, "kind"), role = S(s, "role"),
                    heightSource = S(s, "height_source"),
                    footprint = Pts(s["footprint"]), heightM = F(s, "height_m"), levels = F(s, "levels"),
                });
            }
            foreach (JObject a in Arr(root, "areas"))
                m.areas.Add(new AreaSpec { id = S(a, "osm_id", "id"), role = S(a, "role"), name = S(a, "name"), kind = S(a, "kind"), footprint = Pts(a["footprint"]) });
            foreach (JObject l in Arr(root, "lines"))
                m.lines.Add(new LineSpec { id = S(l, "osm_id", "id"), role = S(l, "role"), name = S(l, "name"), kind = S(l, "kind"), points = Pts(l["points"]) });

            if (!string.IsNullOrEmpty(vworldJson)) ParseVWorld(JObject.Parse(vworldJson), m);
            if (!string.IsNullOrEmpty(demJson)) ParseDem(JObject.Parse(demJson), m);
            if (!string.IsNullOrEmpty(environmentJson)) ParseEnvironment(JObject.Parse(environmentJson), m);
            return m;
        }

        // ------------------------------------------------------------------ buildings

        static BuildingSpec ParseBuilding(JObject o, CampusModel m)
        {
            var b = new BuildingSpec
            {
                code = S(o, "code"), name = S(o, "name"), nameEn = S(o, "name_en"),
                footprintOsm = Pts(o["footprint"]),
                footprintCorrected = Pts(o["footprint_corrected"]),
                groundFloorY = Y(o, m, new[] { "ground_floor_y" }, new[] { "ground_floor_elev_m", "ground_elev_m" }),
                lowestExposedY = Y(o, m, new[] { "lowest_exposed_y" }, new[] { "lowest_exposed_elev_m" }),
                notes = S(o, "roof_notes"),
            };
            var mk = o["official_marker"] as JObject;
            if (mk != null) b.marker = new Vector2(F(mk, "x"), F(mk, "z"));
            foreach (JObject e in Arr(o, "entrances"))
                b.entrances.Add(new EntranceSpec
                {
                    pos = new Vector2(F(e, "x"), F(e, "z")),
                    groundY = Y(e, m, new[] { "ground_y", "y" }, new[] { "ground_elev_m", "elev_m" }),
                    source = S(e, "source"), conf = S(e, "conf"), note = S(e, "note"), status = S(e, "status"), use = S(e, "use") ?? "", floor = S(e, "floor"), floorConf = S(e, "floor_conf"),
                    doorBlock = S(e, "door_block_id"), doorFloor = S(e, "door_floor"), doorBasis = S(e, "door_basis"), doorConf = S(e, "door_conf"), doorNote = S(e, "door_note"),
                    doorEdge = e["door_edge"] != null ? (int)e["door_edge"] : -1,
                    doorPos = e["door_x"] != null ? new Vector2(F(e, "door_x"), F(e, "door_z")) : default,
                    doorFloorY = e["door_floor_y"] != null ? F(e, "door_floor_y") : float.NaN,
                    doorRise = e["door_rise_m"] != null ? F(e, "door_rise_m") : float.NaN,
                });

            // 건물 단위 기본값 (블록이 생략하면 상속)
            var def = new BlockSpec
            {
                groundFloorY = b.groundFloorY,
                floorsAbove = I(o, "floors_above", "floors"),
                floorsBelow = I(o, "floors_below"),
                floorHeight = F(o, "floor_height_m"),
                basementFloorHeight = F(o, "basement_floor_height_m"),
                parapet = F(o, "parapet_m"),
            };

            var blocks = o["blocks"] as JArray;
            if (blocks != null && blocks.Count > 0)
            {
                b.schema = "blocks";
                int i = 0;
                foreach (JObject bo in blocks)
                {
                    var k = ParseBlock(bo, def, b, m, i++);
                    (k.massStatus == "hold" ? b.heldBlocks : b.blocks).Add(k);
                }
            }
            else
            {
                b.schema = "legacy";
                var fp = b.footprintCorrected.Count >= 3 ? b.footprintCorrected : b.footprintOsm;
                if (fp.Count >= 3)
                {
                    var blk = Clone(def);
                    blk.id = "main"; blk.name = b.name; blk.kind = "main";
                    blk.footprint = Polygon2D.Clean(fp);
                    blk.topY = Y(o, m, new[] { "roof_main_y" }, new[] { "roof_main_elev_m" });
                    if (float.IsNaN(blk.topY))
                    {
                        float h = F(o, "height_above_ground_floor_m", "height_m");
                        if (!float.IsNaN(h) && h > 0) blk.topY = blk.groundFloorY + h;
                    }
                    blk.conf = S(o, "height_conf");
                    if (float.IsNaN(blk.groundFloorY)) blk.groundFloorY = Y(o, m, new string[0], new[] { "ground_elev_m" });
                    if (!float.IsNaN(blk.groundFloorY) && !float.IsNaN(blk.topY) && blk.topY - blk.groundFloorY > 1f)
                        b.blocks.Add(blk);
                }
            }
            return b;
        }

        static BlockSpec ParseBlock(JObject o, BlockSpec def, BuildingSpec b, CampusModel m, int index)
        {
            var k = Clone(def);
            k.id = S(o, "id", "block_id", "code") ?? $"block{index}";
            k.name = S(o, "name", "label") ?? k.id;
            k.kind = S(o, "kind", "type") ?? "main";
            k.shape = S(o, "shape") ?? "prism";
            k.conf = S(o, "conf", "height_conf");
            k.basis = S(o, "basis", "note");

            var fpTok = o["footprint"] ?? o["outline"] ?? o["footprint_xz"] ?? o["footprint_corrected"] ?? o["polygon"];
            k.footprint = Polygon2D.Clean(Pts(fpTok));
            k.footprintMeasured = Pts(o["footprint_measured"]);
            k.footprintStatus = S(o, "footprint_status");
            var c = o["center"] as JObject;
            if (c != null) k.center = new Vector2(F(c, "x"), F(c, "z"));
            k.radius = F(o, "radius_m", "radius", "outer_radius_m");
            if (float.IsNaN(k.radius) && !float.IsNaN(F(o, "diameter_m"))) k.radius = F(o, "diameter_m") * 0.5f;
            float ir = F(o, "inner_radius_m"); k.innerRadius = float.IsNaN(ir) ? -1 : ir;
            if (k.IsRing && (float.IsNaN(k.radius) || k.radius <= 0 || c == null)) m.warnings.Add($"{b.code}/{k.id}: ring인데 center나 outer_radius_m 없음");
            if (k.IsRing && k.innerRadius >= k.radius) { m.warnings.Add($"{b.code}/{k.id}: inner_radius_m {k.innerRadius}이 바깥 반지름 {k.radius} 이상 → 미확보로 처리"); k.innerRadius = -1; }
            if (k.shape != "prism" && k.shape != "cylinder" && !k.IsRing) m.warnings.Add($"{b.code}/{k.id}: 알 수 없는 shape '{k.shape}' → 외곽선 압출로 처리");
            if (k.shape == "cylinder" && k.footprint.Count == 0 && float.IsNaN(k.radius))
                m.warnings.Add($"{b.code}/{k.id}: cylinder인데 radius 없음");

            float gf = Y(o, m, new[] { "ground_floor_y", "floor_y", "base_floor_y", "base_y", "bottom_y" },
                               new[] { "ground_floor_elev_m", "floor_elev_m", "base_elev_m", "base_floor_elev_m" });
            if (!float.IsNaN(gf)) k.groundFloorY = gf;
            int fa = I(o, "floors_above", "floors", "levels"); if (o["floors_above"] != null || o["floors"] != null || o["levels"] != null) k.floorsAbove = fa;
            if (o["floors_below"] != null) k.floorsBelow = I(o, "floors_below");
            float fh = F(o, "floor_height_m", "floor_h_m"); if (!float.IsNaN(fh)) k.floorHeight = fh;
            float bh = F(o, "basement_floor_height_m"); if (!float.IsNaN(bh)) k.basementFloorHeight = bh;
            float pp = F(o, "parapet_m"); if (!float.IsNaN(pp)) k.parapet = pp;

            k.topY = Y(o, m, new[] { "top_y", "roof_top_y", "roof_y", "parapet_top_y" },
                             new[] { "top_elev_m", "roof_elev_m", "roof_m", "roof_top_elev_m", "roof_main_elev_m" });
            if (float.IsNaN(k.topY))
            {
                float h = F(o, "height_m", "height_above_ground_floor_m");
                if (!float.IsNaN(h) && !float.IsNaN(k.groundFloorY)) k.topY = k.groundFloorY + h;
            }
            k.topMaxY = Y(o, m, new[] { "top_max_y" }, new[] { "top_max_elev_m", "roof_max_m" });
            k.lowestGroundY = Y(o, m, new[] { "lowest_ground_y" }, new[] { "lowest_ground_elev_m" });
            k.areaM2 = F(o, "area_m2");
            k.supportedBy = S(o, "supported_by");
            k.massStatus = S(o, "mass_status") ?? "include";
            k.holdReason = S(o, "hold_reason");
            if (k.massStatus != "include" && k.massStatus != "hold")
            {
                m.warnings.Add($"{b.code}/{k.id}: 알 수 없는 mass_status '{k.massStatus}' → include로 처리");
                k.massStatus = "include";
            }
            ParseRoof(o["roof"] as JObject, k, b, m);
            foreach (JObject be in Arr(o, "earth_bermed"))
                k.bermed.Add(new BermEdge { a = new Vector2(F(be, "x0"), F(be, "z0")), b = new Vector2(F(be, "x1"), F(be, "z1")), aboveFloorMin = F(be, "ground_above_floor_min_m"), aboveFloorMax = F(be, "ground_above_floor_max_m") });
            foreach (JObject r in Arr(o, "recess_bands"))
            {
                float inset = F(r, "inset_m");
                var band = new RecessBand { y0 = F(r, "y0") + m.yCorrection, y1 = F(r, "y1") + m.yCorrection, inset = float.IsNaN(inset) ? -1 : inset, conf = S(r, "conf"), source = S(r, "source"), use = S(r, "use") ?? "", openEdges = S(r, "open_edges") ?? "", innerWall = S(r, "inner_wall") ?? "", insetConf = S(r, "inset_conf") ?? "" };
                foreach (JObject e in Arr(r, "edges"))
                    band.edges.Add(new RecessBand.EdgeRef { label = S(e, "edge"), a = new Vector2(F(e, "x0"), F(e, "z0")), b = new Vector2(F(e, "x1"), F(e, "z1")) });
                k.recessBands.Add(band);
            }
            if (float.IsNaN(k.floorHeight) && k.floorsAbove > 0 && !float.IsNaN(k.topY))
                k.floorHeight = (k.RoofSlabY - k.groundFloorY) / k.floorsAbove;
            if (!float.IsNaN(k.topY) && !float.IsNaN(k.floorHeight) && k.floorsAbove > 0)
            {
                float sum = k.groundFloorY + k.floorsAbove * k.floorHeight + k.Parapet;
                if (k.roof != null)
                {
                    if (Mathf.Abs(sum - k.roof.eaveY) > 0.1f)
                        m.warnings.Add($"{b.code}/{k.id}: 높이 값이 서로 안 맞음 — 1층 Y + 층수 × 층고 = {sum:0.00}, roof.eave_y = {k.roof.eaveY:0.00}. 생성기는 eave_y를 씀");
                }
                else if (Mathf.Abs(sum - k.topY) > 0.1f)
                    m.warnings.Add($"{b.code}/{k.id}: 높이 값이 서로 안 맞음 — 1층 Y + 층수 × 층고 + 파라펫 = {sum:0.00}, top_y = {k.topY:0.00}. 생성기는 top_y를 쓰고 층을 균등하게 나눔 (층고·층수를 고쳤다면 top_y도 고쳐야 함)");
            }
            if (float.IsNaN(k.groundFloorY)) m.warnings.Add($"{b.code}/{k.id}: 1층 바닥 Y 없음");
            if (float.IsNaN(k.topY) && (k.floorsAbove <= 0 || float.IsNaN(k.floorHeight)))
                m.warnings.Add($"{b.code}/{k.id}: 높이 정보 없음 (top_y, floors×floor_height 모두 없음)");
            return k;
        }

        static void ParseRoof(JObject r, BlockSpec k, BuildingSpec b, CampusModel m)
        {
            if (r == null) return;
            string type = S(r, "type");
            if (type == "flat") return;
            var f = r["ridge_from"] as JObject; var t = r["ridge_to"] as JObject;
            var roof = new RoofSpec
            {
                type = type, conf = S(r, "conf"), eaveY = F(r, "eave_y") + m.yCorrection, ridgeY = F(r, "ridge_y") + m.yCorrection,
                ridgeFrom = new Vector2(F(f, "x"), F(f, "z")), ridgeTo = new Vector2(F(t, "x"), F(t, "z")),
            };
            if (type != "gable" || float.IsNaN(roof.eaveY + roof.ridgeY)) { m.warnings.Add($"{b.code}/{k.id}: 알 수 없는 지붕 '{type}' 또는 처마·용마루 높이 없음 → 평지붕"); return; }
            k.roof = roof;
            if (!float.IsNaN(k.parapet) && k.parapet > 0.01f) m.warnings.Add($"{b.code}/{k.id}: 박공인데 parapet_m = {k.parapet} → 0으로 처리");
            if (!float.IsNaN(k.topY) && Mathf.Abs(k.topY - roof.ridgeY) > 0.1f) m.warnings.Add($"{b.code}/{k.id}: 높이 값이 서로 안 맞음 — top_y = {k.topY:0.00}, roof.ridge_y = {roof.ridgeY:0.00}. 생성기는 ridge_y를 씀");
        }

        /// <summary>blocks[] 이전 스키마: belongs_to가 있는 미확인 동은 그 건물의 블록으로, U02는 B11로.</summary>
        static void MergeLegacyUnidentified(CampusModel m)
        {
            foreach (var u in m.unidentified)
            {
                if (u.schema != "legacy") continue;
                if (u.code != null && u.code.StartsWith("U02") && m.Find("B11_Kindergarten") == null)
                {
                    u.code = "B11_Kindergarten";
                    m.buildings.Add(u);
                    m.warnings.Add("legacy: U02_Kindergarten → B11_Kindergarten (브레인 결정, P0 blocks[] 반영 전 임시 매핑)");
                }
            }
            // U01 → B06: belongs_to 필드는 원본 JObject에만 있으므로 코드로 판단 (P0 노트: U01 = 누리관 주동)
            var u01 = m.unidentified.Find(x => x.code != null && x.code.StartsWith("U01"));
            var b06 = m.Find("B06_Nuri");
            if (u01 != null && b06 != null && b06.schema == "legacy" && u01.blocks.Count > 0)
            {
                var blk = u01.blocks[0]; blk.id = "main_7f"; blk.name = "주동 (U01)";
                if (blk.floorsAbove <= 0 && b06.blocks.Count > 0) { blk.floorsAbove = b06.blocks[0].floorsAbove; blk.floorHeight = b06.blocks[0].floorHeight; blk.parapet = b06.blocks[0].parapet; }
                b06.blocks.Add(blk);
                m.warnings.Add("legacy: U01 → B06_Nuri 블록으로 병합 (브레인 결정). 저층 날개 높이는 blocks[] 반영 후 정확해짐");
            }
        }

        static BlockSpec Clone(BlockSpec d) => new BlockSpec
        {
            groundFloorY = d.groundFloorY, floorsAbove = d.floorsAbove, floorsBelow = d.floorsBelow,
            floorHeight = d.floorHeight, basementFloorHeight = d.basementFloorHeight, parapet = d.parapet,
        };

        // ------------------------------------------------------------------ vworld / dem

        static void ParseVWorld(JObject v, CampusModel m)
        {
            if (v["spot_elevations"] is JObject spots)
                foreach (var p in spots.Properties())
                {
                    var o = p.Value as JObject; if (o == null) continue;
                    float y = Y(o, m, new[] { "y" }, new[] { "elev_m" });
                    m.spots.Add(new SpotElevation { name = p.Name, pos = new Vector2(F(o, "x"), F(o, "z")), y = y });
                }
            if (v["profiles"] is JObject profs)
                foreach (var p in profs.Properties())
                {
                    // 키 "x=0 (남북)" → x 고정, 항목 [z, elev] / "z=60 (...)" → z 고정, 항목 [x, elev]
                    string key = p.Name.Trim();
                    bool fixX = key.StartsWith("x=");
                    if (!fixX && !key.StartsWith("z=")) { m.warnings.Add($"profile 키 해석 불가: {key}"); continue; }
                    int sp = key.IndexOf(' '); string num = key.Substring(2, (sp < 0 ? key.Length : sp) - 2);
                    if (!float.TryParse(num, NumberStyles.Float, CultureInfo.InvariantCulture, out float fixedV)) continue;
                    foreach (var it in p.Value as JArray ?? new JArray())
                    {
                        var a = it as JArray; if (a == null || a.Count < 2) continue;
                        float t = a[0].Value<float>(), e = a[1].Value<float>();
                        m.profilePoints.Add(new SpotElevation
                        {
                            name = key, pos = fixX ? new Vector2(fixedV, t) : new Vector2(t, fixedV), y = CampusGeo.ElevToY(e),
                        });
                    }
                }
        }

        static void ParseEnvironment(JObject e, CampusModel m)
        {
            float datum = F(e["meta"] as JObject, "elevation_datum_m");
            if (float.IsNaN(datum)) { m.warnings.Add("environment.json: 기준고도 없음 → 지형점을 쓰지 않음"); return; }
            float corr = datum - CampusGeo.DatumM;
            // P0 e8c5d78: OSM에 없는 이웃 건물(향군회관 등) → 주변 건물로(높이·층수 추정, 창 격자 아틀라스는 주변 건물과 같게)
            foreach (JObject nb in Arr(e, "neighbor_buildings"))
            {
                if (nb["located"]?.Value<bool>() != true) continue;
                m.surroundings.Add(new SurroundingSpec
                {
                    id = S(nb, "id"), name = S(nb, "name"), kind = "neighbor", role = "neighbor", heightSource = "environment.json neighbor_buildings (" + (S(nb, "height_conf") ?? "") + ")",
                    footprint = Pts(nb["footprint"]), heightM = F(nb, "height_m"), levels = F(nb, "floors_above"),
                });
            }
            foreach (string group in new[] { "roads", "paths", "stairs" })
                foreach (JObject l in Arr(e, group))
                {
                    // 관측이 아닌 높이는 지형 제어점으로 쓰지 않는다
                    if (!(S(l, "y_conf") ?? "").StartsWith("관측")) continue;
                    string id = S(l, "osm_id", "id");
                    foreach (JObject p in Arr(l, "points"))
                        m.envPoints.Add(new SpotElevation { name = $"{group} {id}", pos = new Vector2(F(p, "x"), F(p, "z")), y = F(p, "y") + corr });
                }
            foreach (string group in new[] { "roads", "paths", "stairs" })
                foreach (JObject l in Arr(e, group))
                {
                    var ps = new PathSpec
                    {
                        id = S(l, "osm_id", "id"), group = group, kind = S(l, "kind") ?? group, name = S(l, "name"), zone = S(l, "zone"), note = S(l, "note"),
                        crossing = (bool?)l["crossing"] ?? false, oneway = (bool?)l["oneway"] ?? false, widthM = F(l, "width_m"), riseM = F(l, "rise_m"), stepCount = l["step_count"] != null ? I(l, "step_count") : -1,
                    };
                    foreach (JObject p in Arr(l, "points")) ps.points.Add(new Vector3(F(p, "x"), F(p, "y") + corr, F(p, "z")));
                    if (ps.points.Count >= 2) m.paths.Add(ps);
                }
            foreach (JObject t in Arr(e, "trees"))
                m.trees.Add(new TreeSpec { id = S(t, "id"), pos = new Vector2(F(t, "x"), F(t, "z")), y = F(t, "y") + corr, crownD = F(t, "crown_d_m"), leaf = S(t, "leaf") ?? "", note = S(t, "note") ?? "" });
            foreach (JObject f in Arr(e, "forest_areas"))
                m.forests.Add(new ForestSpec { id = S(f, "id"), name = S(f, "name"), outline = Pts(f["outline"]) });
            // 지면 피복: ref = "pitch"(environment.json pitch.footprint) 또는 forest_areas id면 그 외곽선
            m.groundCoverRule = S(e, "ground_cover_rule") ?? "";
            var pitchFp = e["pitch"] is JObject pj ? Pts(pj["footprint"]) : new List<Vector2>();
            foreach (JObject g in Arr(e, "ground_cover"))
            {
                var gc = new GroundCoverSpec { id = S(g, "id"), cover = S(g, "cover") ?? "", name = S(g, "name") ?? "", refId = S(g, "ref") ?? "" };
                List<Vector2> o = null;
                if (gc.refId == "pitch") { o = pitchFp; gc.outlineFrom = "pitch.footprint"; }
                else if (gc.refId != "") { o = m.forests.Find(f => f.id == gc.refId)?.outline; gc.outlineFrom = gc.refId; }
                if (o == null || o.Count < 3) { o = Pts(g["outline"]); gc.outlineFrom = "outline"; }
                gc.outline = o;
                if (gc.outline.Count >= 3) m.groundCover.Add(gc); else m.warnings.Add($"ground_cover {gc.id}: 외곽선 없음 → 칠하지 않음");
            }
            foreach (JObject r in Arr(e, "raised_terraces"))
                if ((bool?)r["located"] == true && Pts(r["outline"]).Count >= 3)
                    m.raisedTerraces.Add(new RaisedTerraceSpec { id = S(r, "id"), topY = F(r, "top_y"), topConf = S(r, "top_y_conf"), outline = Pts(r["outline"]), wallEdges = Arr(r, "retaining_edges").Select(x => x["edge"].Value<int>()).ToList() });
            foreach (JObject w in Arr(e, "walls"))
                if ((bool?)w["located"] != false && Pts(w["points"]).Count >= 2)
                    m.retainingWalls.Add(new LineFeatureSpec { id = S(w, "id"), name = S(w, "name"), note = S(w, "note"), points = Pts(w["points"]), dropMin = F(w, "terrain_drop_min_m"), dropMax = F(w, "terrain_drop_max_m"), heightM = F(w, "height_m") });
            foreach (var w in m.retainingWalls)
            {
                var src = Arr(e, "walls").Cast<JObject>().First(x => S(x, "id") == w.id);
                if (S(src, "kind") != "낮은 옹벽(단)") continue;
                var ps = Arr(src, "points").Cast<JObject>().ToList();
                if (ps.Any(q => q["top_y"] == null || q["bottom_y"] == null)) { m.warnings.Add($"{w.id}: 낮은 옹벽인데 top_y·bottom_y 없음"); continue; }
                string hs = S(src, "high_side") ?? "";
                w.highDir = hs.StartsWith("서") ? Vector2.left : hs.StartsWith("동") ? Vector2.right : hs.StartsWith("북") ? Vector2.up : hs.StartsWith("남") ? Vector2.down : Vector2.zero;
                if (w.highDir == Vector2.zero) { m.warnings.Add($"{w.id}: high_side 방향 해석 불가"); continue; }
                w.step = true; w.topY = ps.Select(q => F(q, "top_y") + corr).ToList(); w.bottomY = ps.Select(q => F(q, "bottom_y") + corr).ToList();
            }
            foreach (JObject f in Arr(e, "fences"))
                if ((bool?)f["located"] != false && Pts(f["outline"]).Count >= 3)
                    m.fences.Add(new FenceSpec { id = S(f, "id"), name = S(f, "name"), outline = Pts(f["outline"]), heightM = F(f, "height_m") });
            foreach (JObject f in Arr(e, "fences"))
                if ((bool?)f["located"] == false) m.unlocated.Add(S(f, "name", "id"));
            foreach (JObject f in Arr(e, "street_furniture"))
                if ((bool?)f["located"] != false && f["x"] != null) m.furniture.Add((S(f, "id"), S(f, "kind"), S(f, "name"), new Vector2(F(f, "x"), F(f, "z")), F(f, "y") + corr, S(f, "note")));
                else m.unlocated.Add(S(f, "name", "id"));
            foreach (JObject p in Arr(e["gate"] as JObject, "part_points"))
                if ((bool?)p["located"] != false) m.gateParts.Add(new GatePartSpec { name = S(p, "name"), pos = new Vector2(F(p, "x"), F(p, "z")) });
            foreach (JObject s in Arr(e, "structures"))
            {
                string why = S(s, "mass_status") == "hold" ? "mass_status hold" : (bool?)s["located"] == false ? "위치 미확보" : "크기 미확보(위치·높이만 있음)";
                m.skippedOutdoor.Add((S(s, "id"), S(s, "name"), why));
            }
            foreach (string group in new[] { "walls", "structures", "parking" })
                foreach (JObject l in Arr(e, group))
                    if ((bool?)l["located"] == false) m.unlocated.Add(S(l, "name", "id"));
            // 급경사 점: low_y/high_y는 경사 방향 앞뒤 4.5 m 지점의 지형 Y (environment.json slope_edges_note). 건물이 덮은 단차는 제외.
            foreach (JObject s in Arr(e, "slope_edges"))
            {
                if (S(s, "under_building") != null) continue;
                float az = F(s, "downhill_azimuth_deg") * Mathf.Deg2Rad;
                Vector2 c = new Vector2(F(s, "x"), F(s, "z")), d = new Vector2(Mathf.Sin(az), Mathf.Cos(az)) * 4.5f;
                m.envPoints.Add(new SpotElevation { name = "slope_edge 아래", pos = c + d, y = F(s, "low_y") + corr });
                m.envPoints.Add(new SpotElevation { name = "slope_edge 위", pos = c - d, y = F(s, "high_y") + corr });
            }
        }

        static void ParseDem(JObject d, CampusModel m)
        {
            var g = d["meta"]?["grid"] as JObject; var s = d["srtm30m"]?["grid"] as JArray;
            if (g == null || s == null) { m.warnings.Add("DEM 형식 해석 불가"); return; }
            var xs = (JArray)g["x_values"]; var zs = (JArray)g["z_values"];
            var dem = new DemGrid
            {
                x0 = xs[0].Value<float>(), z0 = zs[0].Value<float>(), step = F(g, "step_m"),
                nx = xs.Count, nz = zs.Count,
            };
            dem.y = new float[dem.nx * dem.nz];
            for (int iz = 0; iz < dem.nz; iz++)
            {
                var row = (JArray)s[iz];
                for (int ix = 0; ix < dem.nx; ix++) dem.y[iz * dem.nx + ix] = CampusGeo.ElevToY(row[ix].Value<float>());
            }
            m.dem = dem;
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>
        /// 30단계: P0 neighborhood.json(반경 800 m OSM 건물, 높이 규칙: OSM height → 층수 × 3 m → 유형 기본값(추정)).
        /// campus_local surrounding_buildings와 osm_id가 같은 것은 이것으로 바꾸고(높이가 채워짐), 없는 것은 더한다. 손배치 이웃 건물(neighbor)은 그대로.
        /// </summary>
        public static (int replaced, int added) ParseNeighborhood(string json, CampusModel m)
        {
            var root = JObject.Parse(json);
            var byId = new Dictionary<string, int>();
            for (int i = 0; i < m.surroundings.Count; i++)
                if (!string.IsNullOrEmpty(m.surroundings[i].id) && m.surroundings[i].role != "neighbor") byId[m.surroundings[i].id] = i;
            int rep = 0, add = 0;
            foreach (JObject b in Arr(root, "buildings"))
            {
                var spec = new SurroundingSpec
                {
                    id = S(b, "osm_id"), name = S(b, "name"), kind = S(b, "kind"), role = "neighborhood",
                    heightSource = "neighborhood.json " + (S(b, "height_conf") ?? ""),
                    footprint = Pts(b["footprint"]), heightM = F(b, "height_m"), levels = F(b, "levels"), p0GroundY = F(b, "ground_y"), origin = "osm",
                };
                if (spec.id != null && byId.TryGetValue(spec.id, out int at)) { m.surroundings[at] = spec; rep++; }
                else { m.surroundings.Add(spec); add++; }
            }
            return (rep, add);
        }

        static IEnumerable<JToken> Arr(JObject o, string name) => (o?[name] as JArray) ?? new JArray();

        static string S(JObject o, params string[] names)
        {
            foreach (var n in names)
            {
                var t = o?[n];
                if (t != null && t.Type != JTokenType.Null) { var s = t.ToString(); if (s.Length > 0) return s; }
            }
            return null;
        }

        static float F(JObject o, params string[] names)
        {
            foreach (var n in names)
            {
                var t = o?[n];
                if (t == null || t.Type == JTokenType.Null) continue;
                if (t.Type == JTokenType.Float || t.Type == JTokenType.Integer) return t.Value<float>();
                if (t.Type == JTokenType.String && float.TryParse((string)t, NumberStyles.Float, CultureInfo.InvariantCulture, out float f)) return f;
            }
            return float.NaN;
        }

        static int I(JObject o, params string[] names)
        {
            float f = F(o, names);
            return float.IsNaN(f) ? 0 : Mathf.RoundToInt(f);
        }

        /// <summary>해발 필드 우선(Y = 해발 − 40), 없으면 데이터 Y + 기준고도 보정.</summary>
        static float Y(JObject o, CampusModel m, string[] yNames, string[] elevNames)
        {
            float e = F(o, elevNames);
            if (!float.IsNaN(e)) return CampusGeo.ElevToY(e);
            float y = F(o, yNames);
            if (!float.IsNaN(y)) return y + m.yCorrection;
            return float.NaN;
        }

        public static List<Vector2> Pts(JToken t)
        {
            var r = new List<Vector2>();
            if (t is not JArray a) return r;
            foreach (var it in a)
            {
                if (it is JObject p) r.Add(new Vector2(F(p, "x"), F(p, "z")));
                else if (it is JArray q && q.Count >= 2) r.Add(new Vector2(q[0].Value<float>(), q[1].Value<float>()));
            }
            return r;
        }
    }
}

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using ColossalFramework;
using ColossalFramework.Globalization;
using ColossalFramework.IO;
using ICities;
using UnityEngine;

namespace CslGoogleMapExporter
{
    public class ModInfo : IUserMod
    {
        public string Name => "CSL G-Map Like Exporter";
        public string Description => "Exports city roads, custom road names, railways, transit lines, traffic lights, landmarks, elevation, and 81-tile terrain as an interactive web map HTML file.";

        public void OnSettingsUI(UIHelperBase helper)
        {
            bool isJa = ExportOverlayBehaviour.IsJapaneseLocale();
            string groupTitle = isJa ? "G-Map風HTML出力設定" : "CSL G-Map Like Exporter Settings";
            string btnLabel = isJa
                ? "今すぐマップをHTML出力して開く (F10キーでも可)"
                : "Export and Open Map HTML Now (or press F10 in-game)";

            UIHelperBase group = helper.AddGroup(groupTitle);
            group.AddButton(btnLabel, () =>
            {
                ExporterLoadingExtension.TriggerExport();
            });
        }
    }

    public class ExporterLoadingExtension : LoadingExtensionBase
    {
        private static GameObject _uiObj;

        public override void OnLevelLoaded(LoadMode mode)
        {
            if (mode != LoadMode.LoadGame && mode != LoadMode.NewGame) return;
            if (_uiObj == null)
            {
                _uiObj = new GameObject("CslGMapLikeExporterUI");
                _uiObj.AddComponent<ExportOverlayBehaviour>();
            }
        }

        public override void OnLevelUnloading()
        {
            if (_uiObj != null)
            {
                UnityEngine.Object.Destroy(_uiObj);
                _uiObj = null;
            }
        }

        public static void TriggerExport()
        {
            if (_uiObj != null)
            {
                ExportOverlayBehaviour comp = _uiObj.GetComponent<ExportOverlayBehaviour>();
                if (comp != null) comp.ExportAndOpen();
            }
        }
    }

    public class ExportOverlayBehaviour : MonoBehaviour
    {
        private string _statusText = "";
        private float _statusTimer = 0f;

        public static bool IsJapaneseLocale()
        {
            try
            {
                if (LocaleManager.exists && LocaleManager.instance != null)
                {
                    return LocaleManager.instance.language == "ja";
                }
            }
            catch { }
            return CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ja";
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.F10) ||
               ((Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)) &&
                (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) &&
                Input.GetKeyDown(KeyCode.G)))
            {
                ExportAndOpen();
            }

            if (_statusTimer > 0f)
            {
                _statusTimer -= Time.unscaledDeltaTime;
                if (_statusTimer <= 0f) _statusText = "";
            }
        }

        private void OnGUI()
        {
            if (!string.IsNullOrEmpty(_statusText))
            {
                GUI.Box(new Rect(20f, 80f, 460f, 34f), _statusText);
            }
        }

        public void ExportAndOpen()
        {
            bool isJa = IsJapaneseLocale();
            try
            {
                _statusText = isJa
                    ? "CSL G-Map Like Exporter: HTMLを生成中..."
                    : "CSL G-Map Like Exporter: Generating HTML map...";
                _statusTimer = 10f;

                string cityName = SimulationManager.instance.m_metaData.m_CityName;
                if (string.IsNullOrEmpty(cityName)) cityName = "City";

                string safeCity = SanitizeFileName(cityName);
                string dir = GetExportDirectory();
                string filePath = Path.Combine(dir, string.Format("{0}_{1:yyyyMMdd_HHmmss}.html", safeCity, DateTime.Now));

                string json = BuildCityJson(cityName, isJa);
                string html = BuildHtmlDocument(cityName, json);

                File.WriteAllText(filePath, html, new UTF8Encoding(false));
                UnityEngine.Debug.Log("[CSL G-Map Like Exporter] Exported to: " + filePath);

                _statusText = isJa
                    ? "CSL G-Map Like Exporter: HTMLを出力しました！"
                    : "CSL G-Map Like Exporter: Export completed!";
                _statusTimer = 5f;

                Process.Start(filePath);
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError("[CSL G-Map Like Exporter] Export failed: " + ex);
                _statusText = isJa
                    ? "出力エラー: output_log.txtを確認してください"
                    : "Export failed: Please check output_log.txt";
                _statusTimer = 8f;
            }
        }

        private static string GetExportDirectory()
        {
            string baseDir = DataLocation.localApplicationData;
            string exportDir = Path.Combine(baseDir, "GMapLikeExport");
            if (!Directory.Exists(exportDir)) Directory.CreateDirectory(exportDir);
            return exportDir;
        }

        private static string SanitizeFileName(string name)
        {
            char[] invalid = Path.GetInvalidFileNameChars();
            string res = name;
            for (int i = 0; i < invalid.Length; i++) res = res.Replace(invalid[i], '_');
            return res;
        }

        private static string EscapeJson(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "").Replace("\n", "\\n").Replace("\t", "\\t");
        }

        private static string EscapeHtml(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");
        }

        private static string F(float v) { return v.ToString("0.#", CultureInfo.InvariantCulture); }
        private static string F3(float v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }

        private static float SampleMaxWaterDepth(TerrainManager tm, float cx, float cz, float halfStep, float seaLevel, out float centerGroundH)
        {
            Vector3 cPos = new Vector3(cx, 0f, cz);
            centerGroundH = tm.SampleRawHeightSmooth(cPos);

            float off = halfStep * 0.72f;
            float maxDepth = -999f;

            for (int i = 0; i < 5; i++)
            {
                float px = cx;
                float pz = cz;
                if (i == 1) { px -= off; pz -= off; }
                else if (i == 2) { px += off; pz -= off; }
                else if (i == 3) { px -= off; pz += off; }
                else if (i == 4) { px += off; pz += off; }

                Vector3 p = new Vector3(px, 0f, pz);
                float gh = (i == 0) ? centerGroundH : tm.SampleRawHeightSmooth(p);
                float wh = tm.WaterLevel(p);

                if (seaLevel > 0f && (Mathf.Abs(px) > 4200f || Mathf.Abs(pz) > 4200f || (wh <= 0.1f && gh < seaLevel)))
                {
                    wh = seaLevel;
                }

                float d = wh - gh;
                if (d > maxDepth) maxDepth = d;
            }
            return maxDepth;
        }

        private string BuildCityJson(string cityName, bool isJa)
        {
            CultureInfo inv = CultureInfo.InvariantCulture;
            StringBuilder sb = new StringBuilder(2 * 1024 * 1024);

            // 1. 水域＆標高グリッド（81タイル全域・30m間隔）
            const float mapSize = 17280f;
            const int gridN = 576;
            string defaultLang = isJa ? "ja" : "en";
            sb.AppendFormat(inv, "{{\"city\":\"{0}\",\"lang\":\"{1}\",\"gridN\":{2},\"mapSize\":{3},",
                EscapeJson(cityName), defaultLang, gridN, F(mapSize));

            TerrainManager tm = TerrainManager.instance;
            float half = mapSize * 0.5f;
            float step = mapSize / gridN;
            float halfStep = step * 0.5f;

            float seaLevel = 0f;
            List<float> landSamples = new List<float>(2000);

            for (int sz = -8000; sz <= 8000; sz += 320)
            {
                for (int sx = -8000; sx <= 8000; sx += 320)
                {
                    Vector3 sp = new Vector3(sx, 0f, sz);
                    float gh = tm.SampleRawHeightSmooth(sp);
                    float wh = (Mathf.Abs(sx) <= 4000 && Mathf.Abs(sz) <= 4000) ? tm.WaterLevel(sp) : 0f;

                    if (wh > 0.5f && wh > gh + 0.5f)
                    {
                        if (seaLevel == 0f || wh < seaLevel) seaLevel = wh;
                    }
                    else
                    {
                        landSamples.Add(gh);
                    }
                }
            }

            landSamples.Sort();
            float p15 = (landSamples.Count > 0) ? landSamples[(int)(landSamples.Count * 0.15f)] : 0f;
            float p95 = (landSamples.Count > 0) ? landSamples[(int)(landSamples.Count * 0.95f)] : 150f;
            float baseGroundH = (seaLevel > 0f) ? seaLevel : p15;
            float effectiveTopH = Mathf.Max(baseGroundH + 45f, p95);
            float heightSpan = effectiveTopH - baseGroundH;

            int totalCells = gridN * gridN;
            byte[] waterLevels = new byte[totalCells];
            byte[] elevLevels = new byte[totalCells];

            for (int gz = 0; gz < gridN; gz++)
            {
                float z = -half + (gz + 0.5f) * step;
                for (int gx = 0; gx < gridN; gx++)
                {
                    float x = -half + (gx + 0.5f) * step;
                    float groundH;
                    float depth = SampleMaxWaterDepth(tm, x, z, halfStep, seaLevel, out groundH);

                    int wLvl = 0;
                    if (depth > -1.2f)
                    {
                        float normW = Mathf.Clamp01((depth + 1.2f) / 3.0f);
                        wLvl = (int)(normW * 9f);
                    }
                    waterLevels[gz * gridN + gx] = (byte)wLvl;

                    int eLvl = 0;
                    float relH = groundH - baseGroundH;
                    if (relH > 6f && depth <= 0.1f)
                    {
                        float normE = Mathf.Clamp01((relH - 6f) / heightSpan);
                        normE = Mathf.Pow(normE, 0.62f);
                        eLvl = Mathf.Clamp((int)Mathf.Round(normE * 9f), 1, 9);
                    }
                    elevLevels[gz * gridN + gx] = (byte)eLvl;
                }
            }

            sb.Append("\"water\":[");
            for (int i = 0; i < totalCells; i++) { if (i > 0) sb.Append(','); sb.Append(waterLevels[i]); }
            sb.Append("],\"elev\":[");
            for (int i = 0; i < totalCells; i++) { if (i > 0) sb.Append(','); sb.Append(elevLevels[i]); }
            sb.Append("],");

            // 2. 建物・駅・名称変更済みランドマーク抽出
            sb.Append("\"buildings\":[");
            StringBuilder stSb = new StringBuilder();
            stSb.Append("\"stations\":[");
            StringBuilder lmSb = new StringBuilder();
            lmSb.Append("\"landmarks\":[");

            BuildingManager bm = BuildingManager.instance;
            HashSet<ushort> stationBuildingIds = new HashSet<ushort>();
            bool firstBldg = true;
            bool firstSt = true;
            bool firstLm = true;

            for (ushort i = 1; i < bm.m_buildings.m_buffer.Length; i++)
            {
                Building b = bm.m_buildings.m_buffer[i];
                if ((b.m_flags & Building.Flags.Created) == 0) continue;
                if ((b.m_flags & Building.Flags.Deleted) != 0) continue;
                if (b.m_parentBuilding == 0 && (b.m_flags & Building.Flags.Untouchable) != 0) continue;

                BuildingInfo info = b.Info;
                if (info == null) continue;
                if (IsPillarOrIgnoredStructure(info.name)) continue;

                if (IsRailOrTransitStation(info) && !(info.m_buildingAI is DepotAI))
                {
                    ushort rootId = Building.FindParentBuilding(i);
                    if (rootId == 0) rootId = i;

                    if (!stationBuildingIds.Contains(rootId))
                    {
                        Building rootB = bm.m_buildings.m_buffer[rootId];
                        BuildingInfo rootInfo = rootB.Info ?? info;
                        if (IsPillarOrIgnoredStructure(rootInfo.name)) continue;

                        string stName = GetBuildingName(rootId, rootInfo);
                        if (string.IsNullOrEmpty(stName) || IsPillarOrIgnoredStructure(stName)) continue;

                        stationBuildingIds.Add(rootId);
                        ItemClass.SubService sub = (info.m_class != null) ? info.m_class.m_subService : ItemClass.SubService.None;
                        string stType = (sub == ItemClass.SubService.PublicTransportMetro) ? "metro" : "train";
                        if (!firstSt) stSb.Append(',');
                        stSb.AppendFormat(inv, "{{\"n\":\"{0}\",\"x\":{1},\"z\":{2},\"t\":\"{3}\"}}",
                            EscapeJson(stName), F(rootB.m_position.x), F(rootB.m_position.z), stType);
                        firstSt = false;
                    }
                }
            }

            for (ushort i = 1; i < bm.m_buildings.m_buffer.Length; i++)
            {
                Building b = bm.m_buildings.m_buffer[i];
                if ((b.m_flags & Building.Flags.Created) == 0) continue;
                if ((b.m_flags & Building.Flags.Deleted) != 0) continue;

                BuildingInfo info = b.Info;
                if (info == null) continue;

                int zoneType = ClassifyBuildingZone(info);
                if (zoneType > 0)
                {
                    if (!firstBldg) sb.Append(',');
                    sb.AppendFormat(inv, "[{0},{1},{2},{3},{4},{5}]",
                        F(b.m_position.x), F(b.m_position.z),
                        F(b.Width * 8f), F(b.Length * 8f),
                        F3(b.m_angle), zoneType);
                    firstBldg = false;
                }

                if (b.m_parentBuilding == 0 && !stationBuildingIds.Contains(i) && !IsPillarOrIgnoredStructure(info.name))
                {
                    string customName = GetCustomBuildingNameOnly(i);
                    if (!string.IsNullOrEmpty(customName) && !IsPillarOrIgnoredStructure(customName))
                    {
                        if (!firstLm) lmSb.Append(',');
                        lmSb.AppendFormat(inv, "{{\"n\":\"{0}\",\"x\":{1},\"z\":{2}}}",
                            EscapeJson(customName), F(b.m_position.x), F(b.m_position.z));
                        firstLm = false;
                    }
                }
            }

            sb.Append("],");
            stSb.Append("],");
            lmSb.Append("],");
            sb.Append(stSb.ToString());
            sb.Append(lmSb.ToString());

            // 3. 地区名（Districts）
            sb.Append("\"districts\":[");
            DistrictManager dm = DistrictManager.instance;
            bool firstDist = true;
            for (byte i = 1; i < dm.m_districts.m_buffer.Length; i++)
            {
                District d = dm.m_districts.m_buffer[i];
                if ((d.m_flags & District.Flags.Created) == 0) continue;
                string dName = dm.GetDistrictName(i);
                if (string.IsNullOrEmpty(dName)) continue;

                if (!firstDist) sb.Append(',');
                sb.AppendFormat(inv, "{{\"n\":\"{0}\",\"x\":{1},\"z\":{2}}}",
                    EscapeJson(dName), F(d.m_nameLocation.x), F(d.m_nameLocation.z));
                firstDist = false;
            }
            sb.Append("],");

            // 4. 信号交差点（TrafficLightsフラグ付きの道路ノード）抽出
            sb.Append("\"signals\":[");
            NetManager nm = NetManager.instance;
            bool firstSig = true;
            for (ushort i = 1; i < nm.m_nodes.m_buffer.Length; i++)
            {
                NetNode node = nm.m_nodes.m_buffer[i];
                if ((node.m_flags & NetNode.Flags.Created) == 0) continue;
                if ((node.m_flags & NetNode.Flags.TrafficLights) == 0) continue;

                NetInfo nInfo = node.Info;
                if (nInfo == null || nInfo.m_class == null || nInfo.m_class.m_service != ItemClass.Service.Road) continue;
                if (nInfo.m_netAI != null && nInfo.m_netAI.IsUnderground()) continue;

                if (!firstSig) sb.Append(',');
                sb.AppendFormat(inv, "[{0},{1}]", F(node.m_position.x), F(node.m_position.z));
                firstSig = false;
            }
            sb.Append("],");

            // 5. 道路・鉄道ネットワーク＆カスタム道路名（プレイヤーが名称変更したもののみ）抽出
            List<string> roadNameList = new List<string>();
            Dictionary<string, int> roadNameMap = new Dictionary<string, int>();

            sb.Append("\"nets\":[");
            bool firstNet = true;

            for (ushort i = 1; i < nm.m_segments.m_buffer.Length; i++)
            {
                NetSegment seg = nm.m_segments.m_buffer[i];
                if ((seg.m_flags & NetSegment.Flags.Created) == 0) continue;
                if ((seg.m_flags & NetSegment.Flags.Deleted) != 0) continue;

                NetInfo info = seg.Info;
                if (info == null) continue;

                int kind = ClassifyNetInfo(info);
                if (kind == 0) continue;

                NetNode startNode = nm.m_nodes.m_buffer[seg.m_startNode];
                NetNode endNode = nm.m_nodes.m_buffer[seg.m_endNode];
                if ((startNode.m_flags & NetNode.Flags.Created) == 0 || (endNode.m_flags & NetNode.Flags.Created) == 0) continue;

                RoadBaseAI roadAI = info.m_netAI as RoadBaseAI;
                bool isHighway = (roadAI != null && roadAI.m_highwayRules);

                Vector3 p0 = startNode.m_position;
                Vector3 p3 = endNode.m_position;
                Vector3 p1, p2;
                NetSegment.CalculateMiddlePoints(p0, seg.m_startDirection, p3, seg.m_endDirection, isHighway, info.m_hasPedestrianLanes, out p1, out p2);

                int isUnderground = (info.m_netAI != null && info.m_netAI.IsUnderground()) ? 1 : 0;
                float width = info.m_halfWidth * 2f;

                int nameIdx = -1;
                if (kind >= 1 && kind <= 3 && isUnderground == 0)
                {
                    string rName = GetCustomSegmentNameOnly(i);
                    if (!string.IsNullOrEmpty(rName))
                    {
                        rName = rName.Trim();
                        if (rName.Length > 0 && !IsPillarOrIgnoredStructure(rName))
                        {
                            if (!roadNameMap.TryGetValue(rName, out nameIdx))
                            {
                                nameIdx = roadNameList.Count;
                                roadNameList.Add(rName);
                                roadNameMap[rName] = nameIdx;
                            }
                        }
                    }
                }

                if (!firstNet) sb.Append(',');
                sb.AppendFormat(inv, "[{0},{1},{2},{3},{4},{5},{6},{7},{8},{9},{10},{11}]",
                    kind, F(width), isUnderground, F(p0.x), F(p0.z), F(p1.x), F(p1.z), F(p2.x), F(p2.z), F(p3.x), F(p3.z), nameIdx);
                firstNet = false;
            }
            sb.Append("],");

            sb.Append("\"roadNames\":[");
            for (int i = 0; i < roadNameList.Count; i++)
            {
                if (i > 0) sb.Append(',');
                sb.AppendFormat(inv, "\"{0}\"", EscapeJson(roadNameList[i]));
            }
            sb.Append("],");

            // 6. 路線図（鉄道・地下鉄・モノレール・トラムのみ）
            sb.Append("\"lines\":[");
            TransportManager trm = TransportManager.instance;
            PathManager pm = PathManager.instance;
            bool firstLine = true;

            for (ushort i = 1; i < trm.m_lines.m_buffer.Length; i++)
            {
                TransportLine line = trm.m_lines.m_buffer[i];
                if ((line.m_flags & TransportLine.Flags.Created) == 0) continue;
                if ((line.m_flags & TransportLine.Flags.Temporary) != 0) continue;
                if (line.m_stops == 0) continue;

                TransportInfo tInfo = line.Info;
                if (tInfo == null) continue;

                if (tInfo.m_transportType != TransportInfo.TransportType.Train &&
                    tInfo.m_transportType != TransportInfo.TransportType.Metro &&
                    tInfo.m_transportType != TransportInfo.TransportType.Monorail &&
                    tInfo.m_transportType != TransportInfo.TransportType.Tram)
                {
                    continue;
                }

                string tType = tInfo.m_transportType.ToString().ToLowerInvariant();
                string lineName = GetLineName(i);
                Color32 col = trm.GetLineColor(i);
                string hexColor = string.Format(inv, "#{0:X2}{1:X2}{2:X2}", col.r, col.g, col.b);

                List<Vector2> stopPoints;
                List<Vector2> pathPoints = ExtractLineCurveAndStops(line.m_stops, nm, pm, out stopPoints);
                if (pathPoints.Count < 2) continue;

                if (!firstLine) sb.Append(',');
                sb.AppendFormat(inv, "{{\"id\":{0},\"n\":\"{1}\",\"c\":\"{2}\",\"t\":\"{3}\",\"p\":[",
                    i, EscapeJson(lineName), hexColor, EscapeJson(tType));

                for (int k = 0; k < pathPoints.Count; k++)
                {
                    if (k > 0) sb.Append(',');
                    sb.AppendFormat(inv, "[{0},{1}]", F(pathPoints[k].x), F(pathPoints[k].y));
                }
                sb.Append("],\"s\":[");
                for (int k = 0; k < stopPoints.Count; k++)
                {
                    if (k > 0) sb.Append(',');
                    sb.AppendFormat(inv, "[{0},{1}]", F(stopPoints[k].x), F(stopPoints[k].y));
                }
                sb.Append("]}");
                firstLine = false;
            }
            sb.Append("]}");

            return sb.ToString();
        }

        private static bool IsPillarOrIgnoredStructure(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            return name.IndexOf("Pillar", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   name.IndexOf("Pylon", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   name.IndexOf("Vanilla_Narrow", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   name.IndexOf("Parking", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsRailOrTransitStation(BuildingInfo info)
        {
            if (info == null) return false;
            ItemClass.SubService sub = (info.m_class != null) ? info.m_class.m_subService : ItemClass.SubService.None;
            if (sub == ItemClass.SubService.PublicTransportPlane ||
                sub == ItemClass.SubService.PublicTransportShip ||
                sub == ItemClass.SubService.PublicTransportBus ||
                sub == ItemClass.SubService.PublicTransportTaxi)
            {
                return false;
            }

            return (info.m_buildingAI is TransportStationAI);
        }

        private static List<Vector2> ExtractLineCurveAndStops(ushort firstStop, NetManager nm, PathManager pm, out List<Vector2> stops)
        {
            List<Vector2> pts = new List<Vector2>();
            stops = new List<Vector2>();
            ushort stop = firstStop;
            int guard = 0;

            do
            {
                NetNode stopNode = nm.m_nodes.m_buffer[stop];
                Vector3 stopPos = stopNode.m_position;
                stops.Add(new Vector2(stopPos.x, stopPos.z));
                AddPointIfFar(pts, stopPos.x, stopPos.z, 2f);

                uint pathId = 0;
                ushort nextStop = 0;
                for (int s = 0; s < 8; s++)
                {
                    ushort segId = stopNode.GetSegment(s);
                    if (segId == 0) continue;
                    NetSegment lineSeg = nm.m_segments.m_buffer[segId];
                    if ((lineSeg.m_flags & NetSegment.Flags.Created) == 0) continue;
                    if (lineSeg.m_startNode == stop && lineSeg.Info != null && lineSeg.Info.m_netAI is TransportLineAI)
                    {
                        pathId = lineSeg.m_path;
                        nextStop = lineSeg.m_endNode;
                        break;
                    }
                }

                int pathGuard = 0;
                while (pathId != 0 && pathGuard < 512)
                {
                    PathUnit unit = pm.m_pathUnits.m_buffer[pathId];
                    if ((unit.m_pathFindFlags & PathUnit.FLAG_READY) == 0) break;

                    for (int pIdx = 0; pIdx < unit.m_positionCount; pIdx++)
                    {
                        PathUnit.Position pos;
                        if (unit.GetPosition(pIdx, out pos) && pos.m_segment != 0)
                        {
                            NetSegment seg = nm.m_segments.m_buffer[pos.m_segment];
                            if ((seg.m_flags & NetSegment.Flags.Created) != 0 && seg.Info != null)
                            {
                                RoadBaseAI segRoadAI = seg.Info.m_netAI as RoadBaseAI;
                                bool segHighway = (segRoadAI != null && segRoadAI.m_highwayRules);

                                Vector3 a = nm.m_nodes.m_buffer[seg.m_startNode].m_position;
                                Vector3 d = nm.m_nodes.m_buffer[seg.m_endNode].m_position;
                                Vector3 b, c;
                                NetSegment.CalculateMiddlePoints(a, seg.m_startDirection, d, seg.m_endDirection, segHighway, seg.Info.m_hasPedestrianLanes, out b, out c);

                                bool reverse = (pos.m_offset < 128);
                                for (int s = 1; s <= 3; s++)
                                {
                                    float t = s / 4f;
                                    if (reverse) t = 1f - t;
                                    Vector3 bp = EvalBezier(a, b, c, d, t);
                                    AddPointIfFar(pts, bp.x, bp.z, 8f);
                                }
                            }
                        }
                    }
                    pathId = unit.m_nextPathUnit;
                    pathGuard++;
                }

                stop = (nextStop != 0) ? nextStop : TransportLine.GetNextStop(stop);
                guard++;
            }
            while (stop != 0 && stop != firstStop && guard < 256);

            if (stop == firstStop && firstStop != 0)
            {
                Vector3 firstPos = nm.m_nodes.m_buffer[firstStop].m_position;
                AddPointIfFar(pts, firstPos.x, firstPos.z, 2f);
            }

            return pts;
        }

        private static Vector3 EvalBezier(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float u = 1f - t;
            return (u * u * u) * p0 + (3f * u * u * t) * p1 + (3f * u * t * t) * p2 + (t * t * t) * p3;
        }

        private static void AddPointIfFar(List<Vector2> list, float x, float z, float minDist)
        {
            if (list.Count == 0) { list.Add(new Vector2(x, z)); return; }
            Vector2 last = list[list.Count - 1];
            float dx = x - last.x;
            float dz = z - last.y;
            if (dx * dx + dz * dz >= minDist * minDist) list.Add(new Vector2(x, z));
        }

        private static int ClassifyNetInfo(NetInfo info)
        {
            if (info == null || info.m_class == null) return 0;
            if (info.m_netAI is FlightPathAI || info.m_netAI is ShipPathAI || info.m_netAI is TransportLineAI) return 0;

            string netName = info.name ?? "";
            if (netName.IndexOf("Airplane", StringComparison.OrdinalIgnoreCase) >= 0 ||
                netName.IndexOf("Flight", StringComparison.OrdinalIgnoreCase) >= 0 ||
                netName.IndexOf("Ship", StringComparison.OrdinalIgnoreCase) >= 0 ||
                netName.IndexOf("Ferry", StringComparison.OrdinalIgnoreCase) >= 0) return 0;

            ItemClass.Service srv = info.m_class.m_service;
            ItemClass.SubService sub = info.m_class.m_subService;
            if (sub == ItemClass.SubService.PublicTransportPlane || sub == ItemClass.SubService.PublicTransportShip) return 0;

            if (srv == ItemClass.Service.Road)
            {
                RoadBaseAI roadAI = info.m_netAI as RoadBaseAI;
                if (roadAI == null) return 0;
                if (roadAI.m_highwayRules) return 3;
                if (info.m_halfWidth >= 10f) return 2;
                return 1;
            }

            if (srv == ItemClass.Service.PublicTransport)
            {
                if (sub == ItemClass.SubService.PublicTransportTrain || sub == ItemClass.SubService.PublicTransportMonorail) return 4;
                if (sub == ItemClass.SubService.PublicTransportMetro) return 5;
                if (sub == ItemClass.SubService.PublicTransportTram) return 6;
                return 0;
            }
            return 0;
        }

        private static int ClassifyBuildingZone(BuildingInfo info)
        {
            if (info.m_class == null) return 0;
            switch (info.m_class.m_service)
            {
                case ItemClass.Service.Commercial: return 1;
                case ItemClass.Service.Industrial:
                case ItemClass.Service.Office: return 2;
                case ItemClass.Service.Beautification: return 3;
                case ItemClass.Service.Residential:
                case ItemClass.Service.PublicTransport:
                case ItemClass.Service.Education:
                case ItemClass.Service.HealthCare:
                case ItemClass.Service.FireDepartment:
                case ItemClass.Service.PoliceDepartment:
                case ItemClass.Service.Monument: return 4;
                default: return 0;
            }
        }

        private static string GetCustomSegmentNameOnly(ushort id)
        {
            InstanceID inst = default(InstanceID);
            inst.NetSegment = id;
            return InstanceManager.instance.GetName(inst);
        }

        private static string GetCustomBuildingNameOnly(ushort id)
        {
            InstanceID inst = default(InstanceID);
            inst.Building = id;
            return InstanceManager.instance.GetName(inst);
        }

        private static string GetBuildingName(ushort id, BuildingInfo info)
        {
            string custom = GetCustomBuildingNameOnly(id);
            if (!string.IsNullOrEmpty(custom)) return custom;
            return info.GetUncheckedLocalizedTitle();
        }

        private static string GetLineName(ushort lineId)
        {
            InstanceID inst = default(InstanceID);
            inst.TransportLine = lineId;
            string custom = InstanceManager.instance.GetName(inst);
            if (!string.IsNullOrEmpty(custom)) return custom;
            return TransportManager.instance.GetLineName(lineId);
        }

        private static string BuildHtmlDocument(string cityName, string jsonData)
        {
            StringBuilder h = new StringBuilder(16384);
            h.AppendLine("<!DOCTYPE html><html><head><meta charset=\"UTF-8\">");
            h.AppendLine("<title>" + EscapeHtml(cityName) + " - CSL G-Map Like Exporter (81 Tiles)</title>");
            h.AppendLine("<style>");
            h.AppendLine("* { box-sizing: border-box; margin: 0; padding: 0; }");
            h.AppendLine("body { font-family: 'Segoe UI', 'Meiryo', 'Hiragino Kaku Gothic ProN', sans-serif; overflow: hidden; background: #e5e3df; }");
            h.AppendLine("#mapCanvas { display: block; width: 100vw; height: 100vh; cursor: grab; }");
            h.AppendLine("#mapCanvas:active { cursor: grabbing; }");
            h.AppendLine(".panel { position: fixed; top: 16px; left: 16px; width: 332px; max-height: calc(100vh - 32px); display: flex; flex-direction: column; background: #fff; border-radius: 8px; box-shadow: 0 2px 10px rgba(0,0,0,0.2); padding: 12px 14px; z-index: 10; }");
            h.AppendLine(".title { font-size: 16px; font-weight: bold; color: #202124; margin-bottom: 8px; display: flex; justify-content: space-between; align-items: center; gap: 6px; }");
            h.AppendLine(".lang-btn { flex: 0 0 auto; padding: 3px 8px; border: 1px solid #dadce0; border-radius: 12px; background: #f8f9fa; color: #1a73e8; font-size: 11px; font-weight: bold; cursor: pointer; }");
            h.AppendLine(".lang-btn:hover { background: #e8f0fe; }");
            h.AppendLine(".search-box { width: 100%; padding: 8px 10px; border: 1px solid #dadce0; border-radius: 6px; font-size: 13px; margin-bottom: 6px; outline: none; }");
            h.AppendLine(".search-box:focus { border-color: #1a73e8; }");
            h.AppendLine(".search-results { max-height: 130px; overflow-y: auto; margin-bottom: 6px; border-radius: 4px; }");
            h.AppendLine(".search-item { padding: 6px 8px; font-size: 12px; cursor: pointer; border-bottom: 1px solid #f1f3f4; }");
            h.AppendLine(".search-item:hover { background: #e8f0fe; color: #1967d2; }");
            h.AppendLine(".toggles { display: grid; grid-template-columns: 1fr 1fr; gap: 6px; font-size: 12px; color: #3c4043; margin-bottom: 10px; }");
            h.AppendLine(".toggles label { display: flex; align-items: center; gap: 5px; cursor: pointer; }");
            h.AppendLine(".btn-row { display: flex; gap: 6px; margin-bottom: 8px; }");
            h.AppendLine("button.act { flex: 1; padding: 7px 6px; border: none; border-radius: 6px; background: #1a73e8; color: #fff; font-size: 11px; font-weight: bold; cursor: pointer; }");
            h.AppendLine("button.sec { background: #f1f3f4; color: #3c4043; }");
            h.AppendLine("button.green { background: #188038; color: #fff; }");
            h.AppendLine("button:hover { opacity: 0.9; }");
            h.AppendLine(".legend-title { font-size: 11px; font-weight: bold; color: #5f6368; margin-top: 4px; margin-bottom: 4px; display: flex; justify-content: space-between; }");
            h.AppendLine(".legend-list { overflow-y: auto; border-top: 1px solid #f1f3f4; padding-top: 4px; flex: 1; min-height: 60px; }");
            h.AppendLine(".legend-item { display: flex; align-items: center; gap: 7px; padding: 4px 6px; font-size: 12px; color: #202124; border-radius: 4px; cursor: pointer; }");
            h.AppendLine(".legend-item:hover { background: #f1f3f4; }");
            h.AppendLine(".legend-item.active { background: #e8f0fe; font-weight: bold; color: #1967d2; }");
            h.AppendLine(".legend-dot { width: 12px; height: 12px; border-radius: 3px; flex-shrink: 0; }");
            h.AppendLine(".zoom-ctrl { position: fixed; right: 16px; bottom: 24px; display: flex; flex-direction: column; gap: 4px; z-index: 10; }");
            h.AppendLine(".zoom-btn { width: 36px; height: 36px; border: none; border-radius: 8px; background: #fff; color: #3c4043; font-size: 18px; box-shadow: 0 2px 6px rgba(0,0,0,0.2); cursor: pointer; }");
            h.AppendLine("</style></head><body>");
            h.AppendLine("<canvas id=\"mapCanvas\"></canvas>");
            h.AppendLine("<div class=\"panel\">");
            h.AppendLine("  <div class=\"title\"><span id=\"cityTitle\" style=\"overflow:hidden;text-overflow:ellipsis;white-space:nowrap;\"></span><button id=\"langToggleBtn\" class=\"lang-btn\" onclick=\"toggleLanguage()\">EN / 日本語</button></div>");
            h.AppendLine("  <input type=\"text\" id=\"searchInput\" class=\"search-box\">");
            h.AppendLine("  <div id=\"searchResults\" class=\"search-results\"></div>");
            h.AppendLine("  <div class=\"toggles\">");
            h.AppendLine("    <label><input type=\"checkbox\" id=\"chkElev\" checked> <span id=\"lblElev\"></span></label>");
            h.AppendLine("    <label><input type=\"checkbox\" id=\"chkBuildings\" checked> <span id=\"lblBuildings\"></span></label>");
            h.AppendLine("    <label><input type=\"checkbox\" id=\"chkTransit\" checked> <span id=\"lblTransit\"></span></label>");
            h.AppendLine("    <label><input type=\"checkbox\" id=\"chkSignals\" checked> <span id=\"lblSignals\"></span></label>");
            h.AppendLine("    <label><input type=\"checkbox\" id=\"chkRoadNames\" checked> <span id=\"lblRoadNames\"></span></label>");
            h.AppendLine("    <label><input type=\"checkbox\" id=\"chkUnderground\"> <span id=\"lblUnderground\"></span></label>");
            h.AppendLine("    <label><input type=\"checkbox\" id=\"chkLabels\" checked> <span id=\"lblLabels\"></span></label>");
            h.AppendLine("  </div>");
            h.AppendLine("  <div class=\"btn-row\">");
            h.AppendLine("    <button id=\"btnReset\" class=\"act sec\" onclick=\"resetView()\"></button>");
            h.AppendLine("    <button id=\"btnSaveView\" class=\"act\" onclick=\"saveViewPng()\"></button>");
            h.AppendLine("    <button id=\"btnSaveFull\" class=\"act green\" onclick=\"saveFullMapPng()\"></button>");
            h.AppendLine("  </div>");
            h.AppendLine("  <div class=\"legend-title\"><span id=\"lblLegendTitle\"></span><span id=\"clearHighlight\" style=\"color:#1a73e8;cursor:pointer;display:none;\" onclick=\"setHighlight(null)\"></span></div>");
            h.AppendLine("  <div id=\"legendList\" class=\"legend-list\"></div>");
            h.AppendLine("</div>");
            h.AppendLine("<div class=\"zoom-ctrl\"><button class=\"zoom-btn\" onclick=\"zoomBy(1.35)\">+</button><button class=\"zoom-btn\" onclick=\"zoomBy(0.74)\">-</button></div>");
            h.AppendLine("<script>");
            h.Append("const MAP_DATA = ");
            h.Append(jsonData);
            h.AppendLine(";");
            h.AppendLine(@"
const canvas = document.getElementById('mapCanvas');
const ctx = canvas.getContext('2d');
document.getElementById('cityTitle').textContent = MAP_DATA.city;

const I18N = {
    ja: {
        searchPlaceholder: '駅名・施設名・地区名を検索...',
        elev: '山の緑地',
        buildings: '建物',
        transit: '路線図',
        signals: '信号交差点',
        roadNames: '道路名',
        underground: '地下鉄道',
        labels: '駅・施設・地区',
        reset: '全体表示',
        saveView: '表示中を保存',
        saveFull: '全体図を保存',
        legendTitle: '鉄道路線一覧 (クリックで強調)',
        clear: '解除'
    },
    en: {
        searchPlaceholder: 'Search stations, landmarks, districts...',
        elev: 'Elevation',
        buildings: 'Buildings',
        transit: 'Transit Lines',
        signals: 'Traffic Lights',
        roadNames: 'Road Names',
        underground: 'Subway Tunnels',
        labels: 'Labels',
        reset: 'Reset View',
        saveView: 'Save View',
        saveFull: 'Save Full Map',
        legendTitle: 'Transit Lines (Click to highlight)',
        clear: 'Clear'
    }
};

let currentLang = (MAP_DATA.lang === 'ja') ? 'ja' : 'en';

function applyLanguage() {
    const t = I18N[currentLang];
    document.documentElement.lang = currentLang;
    document.getElementById('searchInput').placeholder = t.searchPlaceholder;
    document.getElementById('lblElev').textContent = t.elev;
    document.getElementById('lblBuildings').textContent = t.buildings;
    document.getElementById('lblTransit').textContent = t.transit;
    document.getElementById('lblSignals').textContent = t.signals;
    document.getElementById('lblRoadNames').textContent = t.roadNames;
    document.getElementById('lblUnderground').textContent = t.underground;
    document.getElementById('lblLabels').textContent = t.labels;
    document.getElementById('btnReset').textContent = t.reset;
    document.getElementById('btnSaveView').textContent = t.saveView;
    document.getElementById('btnSaveFull').textContent = t.saveFull;
    document.getElementById('lblLegendTitle').textContent = t.legendTitle;
    document.getElementById('clearHighlight').textContent = t.clear;
    document.getElementById('langToggleBtn').textContent = (currentLang === 'ja') ? 'English' : '日本語';
}

function toggleLanguage() {
    currentLang = (currentLang === 'ja') ? 'en' : 'ja';
    applyLanguage();
}

let camX = 0, camZ = 0, scale = 0.05;
let isDragging = false, lastX = 0, lastY = 0;
let highlightedLineId = null;

// 同じ道路名で繋がったセグメントを連続ポリラインに事前連結（カーブ道路名描画用）
const ROAD_CHAINS = (() => {
    if (!MAP_DATA.roadNames || MAP_DATA.roadNames.length === 0) return [];
    const byName = new Map();
    for (let i = 0; i < MAP_DATA.nets.length; i++) {
        const n = MAP_DATA.nets[i];
        const nameIdx = n[11];
        if (nameIdx === undefined || nameIdx < 0) continue;
        if (!byName.has(nameIdx)) byName.set(nameIdx, []);
        byName.get(nameIdx).push(n);
    }

    const chains = [];
    const keyOf = (x, z) => Math.round(x * 2) + ',' + Math.round(z * 2);

    function sampleSeg(n, reverse) {
        const pts = [];
        const steps = 4;
        for (let s = 0; s <= steps; s++) {
            let t = s / steps;
            if (reverse) t = 1 - t;
            const u = 1 - t;
            const x = u*u*u*n[3] + 3*u*u*t*n[5] + 3*u*t*t*n[7] + t*t*t*n[9];
            const z = u*u*u*n[4] + 3*u*u*t*n[6] + 3*u*t*t*n[8] + t*t*t*n[10];
            pts.push([x, z]);
        }
        return pts;
    }

    byName.forEach((segs, nameIdx) => {
        const name = MAP_DATA.roadNames[nameIdx];
        const used = new Uint8Array(segs.length);
        const adj = new Map();
        for (let i = 0; i < segs.length; i++) {
            const k1 = keyOf(segs[i][3], segs[i][4]);
            const k2 = keyOf(segs[i][9], segs[i][10]);
            if (!adj.has(k1)) adj.set(k1, []);
            if (!adj.has(k2)) adj.set(k2, []);
            adj.get(k1).push({ idx: i, end: 0 });
            adj.get(k2).push({ idx: i, end: 1 });
        }

        for (let i = 0; i < segs.length; i++) {
            if (used[i]) continue;
            used[i] = 1;
            const kind = segs[i][0];
            let pts = sampleSeg(segs[i], false);

            // 前方へ連結
            let curKey = keyOf(segs[i][9], segs[i][10]);
            while (true) {
                const list = adj.get(curKey) || [];
                const next = list.find(e => !used[e.idx]);
                if (!next) break;
                used[next.idx] = 1;
                const rev = (next.end === 1);
                const sub = sampleSeg(segs[next.idx], rev);
                pts.push(...sub.slice(1));
                curKey = rev ? keyOf(segs[next.idx][3], segs[next.idx][4]) : keyOf(segs[next.idx][9], segs[next.idx][10]);
            }

            // 後方へ連結
            curKey = keyOf(segs[i][3], segs[i][4]);
            while (true) {
                const list = adj.get(curKey) || [];
                const prev = list.find(e => !used[e.idx]);
                if (!prev) break;
                used[prev.idx] = 1;
                const rev = (prev.end === 0);
                const sub = sampleSeg(segs[prev.idx], rev);
                pts = sub.slice(0, -1).concat(pts);
                curKey = rev ? keyOf(segs[prev.idx][9], segs[prev.idx][10]) : keyOf(segs[prev.idx][3], segs[prev.idx][4]);
            }

            let len = 0;
            for (let k = 1; k < pts.length; k++) {
                len += Math.hypot(pts[k][0] - pts[k - 1][0], pts[k][1] - pts[k - 1][1]);
            }
            if (len >= 45) {
                chains.push({ name, kind, pts, len });
            }
        }
    });

    // 高速道路・幹線道路・長い道路から優先して配置
    chains.sort((a, b) => (b.kind - a.kind) || (b.len - a.len));
    return chains;
})();

function buildWorldContourPath(grid, iso) {
    const path = new Path2D();
    const gn = MAP_DATA.gridN;
    const step = MAP_DATA.mapSize / gn;
    const half = MAP_DATA.mapSize / 2;

    function getCorner(ix, iz) {
        let sum = 0, cnt = 0;
        for (let dz = -1; dz <= 0; dz++) {
            const cz = iz + dz;
            if (cz < 0 || cz >= gn) continue;
            for (let dx = -1; dx <= 0; dx++) {
                const cx = ix + dx;
                if (cx < 0 || cx >= gn) continue;
                sum += grid[cz * gn + cx];
                cnt++;
            }
        }
        return cnt > 0 ? (sum / cnt) : 0;
    }

    function lerpPos(p1, p2, v1, v2) {
        if (Math.abs(v2 - v1) < 0.001) return (p1 + p2) * 0.5;
        const t = Math.max(0, Math.min(1, (iso - v1) / (v2 - v1)));
        return p1 + t * (p2 - p1);
    }

    for (let gz = 0; gz < gn; gz++) {
        const z0 = -half + gz * step;
        const yBot = -z0;
        const yTop = -(z0 + step);

        for (let gx = 0; gx < gn; gx++) {
            const xL = -half + gx * step;
            const xR = xL + step;

            const bl = getCorner(gx, gz), br = getCorner(gx + 1, gz);
            const tr = getCorner(gx + 1, gz + 1), tl = getCorner(gx, gz + 1);
            const code = (tl >= iso ? 8 : 0) | (tr >= iso ? 4 : 0) | (br >= iso ? 2 : 0) | (bl >= iso ? 1 : 0);
            if (code === 0) continue;

            if (code === 15) {
                path.rect(xL - 1.2, yTop - 1.2, step + 2.4, step + 2.4);
                continue;
            }

            const poly = [];
            if (code & 8) poly.push([xL, yTop]);
            if (((code >> 3) & 1) !== ((code >> 2) & 1)) poly.push([lerpPos(xL, xR, tl, tr), yTop]);
            if (code & 4) poly.push([xR, yTop]);
            if (((code >> 2) & 1) !== ((code >> 1) & 1)) poly.push([xR, lerpPos(yTop, yBot, tr, br)]);
            if (code & 2) poly.push([xR, yBot]);
            if (((code >> 1) & 1) !== (code & 1)) poly.push([lerpPos(xL, xR, bl, br), yBot]);
            if (code & 1) poly.push([xL, yBot]);
            if ((code & 1) !== ((code >> 3) & 1)) poly.push([xL, lerpPos(yTop, yBot, tl, bl)]);

            if (poly.length >= 3) {
                path.moveTo(poly[0][0], poly[0][1]);
                for (let k = 1; k < poly.length; k++) path.lineTo(poly[k][0], poly[k][1]);
                path.closePath();
            }
        }
    }
    return path;
}

const CACHED_ELEV_PATHS = MAP_DATA.elev ? [
    { path: buildWorldContourPath(MAP_DATA.elev, 1.4), color: '#eef6ec' },
    { path: buildWorldContourPath(MAP_DATA.elev, 4.4), color: '#dfeedc' },
    { path: buildWorldContourPath(MAP_DATA.elev, 7.2), color: '#cfe5cb' }
] : [];
const CACHED_WATER_PATH = buildWorldContourPath(MAP_DATA.water, 4.2);

const legendList = document.getElementById('legendList');
const clearBtn = document.getElementById('clearHighlight');
function buildLegend() {
    legendList.innerHTML = '';
    MAP_DATA.lines.forEach(ln => {
        const item = document.createElement('div');
        item.className = 'legend-item' + (highlightedLineId === ln.id ? ' active' : '');
        item.innerHTML = '<span class=""legend-dot"" style=""background:' + ln.c + ';""></span><span>' + ln.n + '</span>';
        item.onclick = () => {
            setHighlight(highlightedLineId === ln.id ? null : ln.id);
        };
        legendList.appendChild(item);
    });
}
function setHighlight(id) {
    highlightedLineId = id;
    clearBtn.style.display = id !== null ? 'inline' : 'none';
    buildLegend();
    render();
}
buildLegend();
applyLanguage();

function resize() {
    canvas.width = window.innerWidth * window.devicePixelRatio;
    canvas.height = window.innerHeight * window.devicePixelRatio;
    ctx.setTransform(window.devicePixelRatio, 0, 0, window.devicePixelRatio, 0, 0);
    render();
}
window.addEventListener('resize', resize);

function resetView() {
    camX = 0; camZ = 0;
    scale = Math.min(window.innerWidth, window.innerHeight) / MAP_DATA.mapSize;
    render();
}

function zoomBy(factor, cx = window.innerWidth / 2, cy = window.innerHeight / 2) {
    const wx = (cx - window.innerWidth / 2) / scale + camX;
    const wz = -(cy - window.innerHeight / 2) / scale + camZ;
    scale = Math.max(0.02, Math.min(6.0, scale * factor));
    camX = wx - (cx - window.innerWidth / 2) / scale;
    camZ = wz + (cy - window.innerHeight / 2) / scale;
    render();
}

canvas.addEventListener('mousedown', e => { isDragging = true; lastX = e.clientX; lastY = e.clientY; });
window.addEventListener('mouseup', () => { isDragging = false; });
window.addEventListener('mousemove', e => {
    if (!isDragging) return;
    camX -= (e.clientX - lastX) / scale;
    camZ += (e.clientY - lastY) / scale;
    lastX = e.clientX; lastY = e.clientY;
    render();
});
canvas.addEventListener('wheel', e => {
    e.preventDefault();
    zoomBy(e.deltaY < 0 ? 1.2 : 0.83, e.clientX, e.clientY);
}, { passive: false });

['chkElev','chkBuildings','chkTransit','chkSignals','chkRoadNames','chkUnderground','chkLabels'].forEach(id => {
    document.getElementById(id).addEventListener('change', render);
});

const searchInput = document.getElementById('searchInput');
const searchResults = document.getElementById('searchResults');
searchInput.addEventListener('input', () => {
    const q = searchInput.value.trim().toLowerCase();
    searchResults.innerHTML = '';
    if (!q) return;
    const items = [];
    MAP_DATA.stations.forEach(s => { if (s.n.toLowerCase().includes(q)) items.push({ label: '🚉 ' + s.n, x: s.x, z: s.z }); });
    if (MAP_DATA.landmarks) MAP_DATA.landmarks.forEach(l => { if (l.n.toLowerCase().includes(q)) items.push({ label: '🏛️ ' + l.n, x: l.x, z: l.z }); });
    MAP_DATA.districts.forEach(d => { if (d.n.toLowerCase().includes(q)) items.push({ label: '📍 ' + d.n, x: d.x, z: d.z }); });
    items.slice(0, 15).forEach(it => {
        const div = document.createElement('div');
        div.className = 'search-item';
        div.textContent = it.label;
        div.onclick = () => { camX = it.x; camZ = it.z; if (scale < 0.35) scale = 0.45; searchResults.innerHTML = ''; render(); };
        searchResults.appendChild(div);
    });
});

function drawTrafficSignalIcon(targetCtx, x, y, sc) {
    const s = Math.max(0.85, Math.min(1.4, sc * 3.2));
    const w = 13 * s, h = 6.5 * s, r = 2 * s;
    targetCtx.save();
    targetCtx.translate(x, y);

    targetCtx.fillStyle = '#3c4043';
    targetCtx.strokeStyle = '#ffffff';
    targetCtx.lineWidth = 1.2 * s;
    targetCtx.beginPath();
    targetCtx.roundRect(-w / 2, -h / 2, w, h, r);
    targetCtx.fill();
    targetCtx.stroke();

    const dotR = 1.35 * s;
    const cols = ['#ea4335', '#fbbc04', '#34a853'];
    for (let i = 0; i < 3; i++) {
        targetCtx.beginPath();
        targetCtx.arc((-3.6 + i * 3.6) * s, 0, dotR, 0, Math.PI * 2);
        targetCtx.fillStyle = cols[i];
        targetCtx.fill();
    }
    targetCtx.restore();
}

// 道路カーブに沿って1文字ずつ回転配置する描画関数
function drawCurvedRoadLabel(targetCtx, screenPts, cumDist, startDist, text, charWidths, fontScale, canPlace) {
    const totalW = charWidths.reduce((a, b) => a + b, 0);
    const endDist = startDist + totalW;
    if (startDist < 0 || endDist > cumDist[cumDist.length - 1]) return false;

    function pointAt(d) {
        let idx = 1;
        while (idx < cumDist.length - 1 && cumDist[idx] < d) idx++;
        const d0 = cumDist[idx - 1], d1 = cumDist[idx];
        const segL = Math.max(0.001, d1 - d0);
        const t = (d - d0) / segL;
        const p0 = screenPts[idx - 1], p1 = screenPts[idx];
        return {
            x: p0[0] + (p1[0] - p0[0]) * t,
            y: p0[1] + (p1[1] - p0[1]) * t,
            angle: Math.atan2(p1[1] - p0[1], p1[0] - p0[0])
        };
    }

    const pStart = pointAt(startDist);
    const pEnd = pointAt(endDist);
    // 左から右へ自然に読める向きに揃える（逆さま防止）
    const flip = (pEnd.x < pStart.x - 1) || (Math.abs(pEnd.x - pStart.x) <= 1 && pEnd.y < pStart.y);

    // 急カーブすぎる箇所は文字が潰れるためスキップ
    const chord = Math.hypot(pEnd.x - pStart.x, pEnd.y - pStart.y);
    if (chord < totalW * 0.72) return false;

    const minX = Math.min(pStart.x, pEnd.x) - 8 * fontScale;
    const maxX = Math.max(pStart.x, pEnd.x) + 8 * fontScale;
    const minY = Math.min(pStart.y, pEnd.y) - 8 * fontScale;
    const maxY = Math.max(pStart.y, pEnd.y) + 8 * fontScale;
    if (!canPlace(minX, minY, maxX - minX, maxY - minY)) return false;

    targetCtx.save();
    targetCtx.textAlign = 'center';
    targetCtx.textBaseline = 'middle';

    let cursor = flip ? endDist : startDist;
    for (let c = 0; c < text.length; c++) {
        const cw = charWidths[c];
        const midD = flip ? (cursor - cw * 0.5) : (cursor + cw * 0.5);
        const pt = pointAt(midD);
        let ang = pt.angle;
        if (flip) ang += Math.PI;

        targetCtx.save();
        targetCtx.translate(pt.x, pt.y);
        targetCtx.rotate(ang);
        targetCtx.strokeText(text[c], 0, 0);
        targetCtx.fillText(text[c], 0, 0);
        targetCtx.restore();

        cursor += flip ? -cw : cw;
    }
    targetCtx.restore();
    return true;
}

function renderScene(targetCtx, W, H, cX, cZ, sc, isFullExport) {
    const toX = x => (x - cX) * sc + W / 2;
    const toY = z => -(z - cZ) * sc + H / 2;

    targetCtx.fillStyle = '#f8f9fa';
    targetCtx.fillRect(0, 0, W, H);

    // 1. 山の緑地（3段階）＆水域
    targetCtx.save();
    targetCtx.translate(W / 2 - cX * sc, H / 2 + cZ * sc);
    targetCtx.scale(sc, sc);
    if (document.getElementById('chkElev').checked) {
        for (let i = 0; i < CACHED_ELEV_PATHS.length; i++) {
            targetCtx.fillStyle = CACHED_ELEV_PATHS[i].color;
            targetCtx.fill(CACHED_ELEV_PATHS[i].path);
        }
    }
    targetCtx.fillStyle = '#aadaff';
    targetCtx.fill(CACHED_WATER_PATH);
    targetCtx.restore();

    // 2. 建物フットプリント
    if (document.getElementById('chkBuildings').checked && sc > 0.07) {
        for (let i = 0; i < MAP_DATA.buildings.length; i++) {
            const b = MAP_DATA.buildings[i];
            const sx = toX(b[0]), sy = toY(b[1]);
            if (sx < -40 || sx > W + 40 || sy < -40 || sy > H + 40) continue;
            const sw = b[2] * sc, sl = b[3] * sc;
            if (sw < 1.1 && sl < 1.1) continue;

            targetCtx.save();
            targetCtx.translate(sx, sy);
            targetCtx.rotate(-b[4]);
            targetCtx.fillStyle = b[5] === 1 ? '#fef0e6' : (b[5] === 2 ? '#eceff1' : (b[5] === 3 ? '#e6f4ea' : '#e8eaed'));
            targetCtx.fillRect(-sw / 2, -sl / 2, sw, sl);
            if (sc > 0.25) {
                targetCtx.strokeStyle = '#dadce0';
                targetCtx.lineWidth = 0.6;
                targetCtx.strokeRect(-sw / 2, -sl / 2, sw, sl);
            }
            targetCtx.restore();
        }
    }

    const showUG = document.getElementById('chkUnderground').checked;
    const visibleNets = [];
    for (let i = 0; i < MAP_DATA.nets.length; i++) {
        const n = MAP_DATA.nets[i];
        if (n[0] >= 4 && n[2] === 1 && !showUG) continue;
        if (n[0] === 1 && sc < 0.055) continue;
        if (n[0] === 6 && sc < 0.16) continue;
        visibleNets.push(n);
    }

    // 3. 道路（トンネル区間は破線＆半透明）
    targetCtx.lineCap = 'round';
    targetCtx.lineJoin = 'round';
    for (let pass = 0; pass < 2; pass++) {
        for (let kind = 1; kind <= 3; kind++) {
            for (let i = 0; i < visibleNets.length; i++) {
                const n = visibleNets[i];
                if (n[0] !== kind) continue;
                const isTunnel = (n[2] === 1);
                const baseW = Math.max(kind === 3 ? 3.2 : (kind === 2 ? 2.4 : 1.3), n[1] * sc * 0.65);

                targetCtx.save();
                targetCtx.beginPath();
                targetCtx.moveTo(toX(n[3]), toY(n[4]));
                targetCtx.bezierCurveTo(toX(n[5]), toY(n[6]), toX(n[7]), toY(n[8]), toX(n[9]), toY(n[10]));

                if (isTunnel) {
                    targetCtx.setLineDash([Math.max(4, baseW * 1.4), Math.max(3, baseW * 1.1)]);
                    targetCtx.globalAlpha = 0.62;
                }

                if (pass === 0) {
                    targetCtx.lineWidth = baseW + (kind === 3 ? 2.6 : 1.8);
                    targetCtx.strokeStyle = kind === 3 ? '#e37400' : (kind === 2 ? '#f29900' : '#dadce0');
                } else {
                    targetCtx.lineWidth = baseW;
                    targetCtx.strokeStyle = kind === 3 ? '#f9ab00' : (kind === 2 ? '#fdd663' : '#ffffff');
                }
                targetCtx.stroke();
                targetCtx.restore();
            }
        }
    }

    // 3.5 信号交差点アイコン
    if (document.getElementById('chkSignals').checked && MAP_DATA.signals && sc > 0.18 && !isFullExport) {
        const sigBoxes = [];
        for (let i = 0; i < MAP_DATA.signals.length; i++) {
            const sg = MAP_DATA.signals[i];
            const sx = toX(sg[0]), sy = toY(sg[1]);
            if (sx < -20 || sx > W + 20 || sy < -20 || sy > H + 20) continue;

            let tooClose = false;
            for (let k = 0; k < sigBoxes.length; k++) {
                const dx = sx - sigBoxes[k][0], dy = sy - sigBoxes[k][1];
                if (dx * dx + dy * dy < 320) { tooClose = true; break; }
            }
            if (tooClose) continue;
            sigBoxes.push([sx, sy]);
            drawTrafficSignalIcon(targetCtx, sx, sy, sc);
        }
    }

    // 4. 鉄道・地下鉄・トラム線路
    for (let i = 0; i < visibleNets.length; i++) {
        const n = visibleNets[i];
        if (n[0] < 4 || n[0] > 6) continue;
        targetCtx.save();
        targetCtx.beginPath();
        targetCtx.moveTo(toX(n[3]), toY(n[4]));
        targetCtx.bezierCurveTo(toX(n[5]), toY(n[6]), toX(n[7]), toY(n[8]), toX(n[9]), toY(n[10]));
        if (n[2] === 1) targetCtx.setLineDash([4, 4]);
        targetCtx.lineWidth = n[0] === 4 ? 2.6 : 2.0;
        targetCtx.strokeStyle = n[0] === 4 ? '#70757a' : (n[0] === 5 ? '#1a73e8' : '#0f9d58');
        targetCtx.stroke();

        if (n[0] === 4 && sc > 0.12) {
            targetCtx.setLineDash([5, 5]);
            targetCtx.lineWidth = 1.4;
            targetCtx.strokeStyle = '#ffffff';
            targetCtx.stroke();
        }
        targetCtx.restore();
    }

    // 5. 路線図＆停車駅◯マーカー
    let activeStops = null;
    if (document.getElementById('chkTransit').checked) {
        const orderedLines = MAP_DATA.lines.slice().sort((a, b) => {
            if (a.id === highlightedLineId) return 1;
            if (b.id === highlightedLineId) return -1;
            return 0;
        });

        for (let i = 0; i < orderedLines.length; i++) {
            const ln = orderedLines[i];
            if (!ln.p || ln.p.length < 2) continue;

            const isHighlighted = (highlightedLineId === ln.id);
            const isDimmed = (highlightedLineId !== null && !isHighlighted);
            if (isHighlighted && ln.s) activeStops = ln.s;

            targetCtx.save();
            targetCtx.beginPath();
            targetCtx.moveTo(toX(ln.p[0][0]), toY(ln.p[0][1]));
            for (let k = 1; k < ln.p.length; k++) {
                targetCtx.lineTo(toX(ln.p[k][0]), toY(ln.p[k][1]));
            }
            targetCtx.lineJoin = 'round';
            targetCtx.lineCap = 'round';
            const baseLineW = Math.max(2.6, 4.2 * Math.min(1.5, sc * 4));
            targetCtx.lineWidth = isHighlighted ? baseLineW * 1.55 : baseLineW;
            targetCtx.strokeStyle = ln.c;
            targetCtx.globalAlpha = isDimmed ? 0.14 : 0.9;
            targetCtx.stroke();

            if (ln.s) {
                const r = Math.max(3.2, Math.min(5.2, sc * 16)) * (isHighlighted ? 1.25 : 1.0);
                targetCtx.globalAlpha = isDimmed ? 0.18 : 1.0;
                targetCtx.fillStyle = '#ffffff';
                targetCtx.strokeStyle = ln.c;
                targetCtx.lineWidth = isHighlighted ? 2.6 : 2.0;
                for (let k = 0; k < ln.s.length; k++) {
                    const sx = toX(ln.s[k][0]), sy = toY(ln.s[k][1]);
                    if (sx < -10 || sx > W + 10 || sy < -10 || sy > H + 10) continue;
                    targetCtx.beginPath();
                    targetCtx.arc(sx, sy, r, 0, Math.PI * 2);
                    targetCtx.fill();
                    targetCtx.stroke();
                }
            }
            targetCtx.restore();
        }
    }

    // 6. 駅名・リネーム施設名・地区名・道路名ラベル
    const placedBoxes = [];
    function canPlace(x, y, w, h) {
        for (let i = 0; i < placedBoxes.length; i++) {
            const b = placedBoxes[i];
            if (x < b.x + b.w && x + w > b.x && y < b.y + b.h && y + h > b.y) return false;
        }
        placedBoxes.push({ x, y, w, h });
        return true;
    }

    const fontScale = isFullExport ? 1.35 : 1.0;

    if (document.getElementById('chkLabels').checked) {
        function isStationOnActiveLine(st) {
            if (!activeStops) return true;
            for (let k = 0; k < activeStops.length; k++) {
                const dx = st.x - activeStops[k][0];
                const dz = st.z - activeStops[k][1];
                if (dx * dx + dz * dz <= 140 * 140) return true;
            }
            return false;
        }

        targetCtx.textBaseline = 'middle';

        const stationsOrdered = MAP_DATA.stations.map(st => ({
            st: st,
            active: isStationOnActiveLine(st)
        })).sort((a, b) => (a.active === b.active ? 0 : (a.active ? -1 : 1)));

        for (let i = 0; i < stationsOrdered.length; i++) {
            const st = stationsOrdered[i].st;
            const isActiveSt = stationsOrdered[i].active;
            const sx = toX(st.x), sy = toY(st.z);
            if (sx < 0 || sx > W || sy < 0 || sy > H) continue;

            targetCtx.save();
            targetCtx.globalAlpha = isActiveSt ? 1.0 : 0.22;

            targetCtx.beginPath();
            targetCtx.arc(sx, sy, (st.t === 'train' ? 4.4 : 3.6) * fontScale, 0, Math.PI * 2);
            targetCtx.fillStyle = '#ffffff';
            targetCtx.fill();
            targetCtx.lineWidth = 2.2 * fontScale;
            targetCtx.strokeStyle = st.t === 'train' ? '#202124' : '#1a73e8';
            targetCtx.stroke();

            if (sc > 0.03 || isFullExport) {
                const fSize = Math.round((isActiveSt && activeStops ? 13 : 12) * fontScale);
                targetCtx.font = 'bold ' + fSize + 'px ""Segoe UI"", Meiryo, sans-serif';
                const tw = targetCtx.measureText(st.n).width;
                if (canPlace(sx + 7 * fontScale, sy - fSize * 0.65, tw + 6, fSize * 1.3)) {
                    targetCtx.lineWidth = 3 * fontScale;
                    targetCtx.strokeStyle = 'rgba(255,255,255,0.95)';
                    targetCtx.strokeText(st.n, sx + 8 * fontScale, sy);
                    targetCtx.fillStyle = '#202124';
                    targetCtx.fillText(st.n, sx + 8 * fontScale, sy);
                }
            }
            targetCtx.restore();
        }

        if (MAP_DATA.landmarks && (sc > 0.06 || isFullExport)) {
            const fSize = Math.round(11 * fontScale);
            targetCtx.save();
            targetCtx.globalAlpha = activeStops ? 0.25 : 1.0;
            for (let i = 0; i < MAP_DATA.landmarks.length; i++) {
                const lm = MAP_DATA.landmarks[i];
                const sx = toX(lm.x), sy = toY(lm.z);
                if (sx < 0 || sx > W || sy < 0 || sy > H) continue;

                targetCtx.beginPath();
                targetCtx.arc(sx, sy, 3.2 * fontScale, 0, Math.PI * 2);
                targetCtx.fillStyle = '#ea4335';
                targetCtx.fill();
                targetCtx.lineWidth = 1.4 * fontScale;
                targetCtx.strokeStyle = '#ffffff';
                targetCtx.stroke();

                targetCtx.font = 'bold ' + fSize + 'px ""Segoe UI"", Meiryo, sans-serif';
                const tw = targetCtx.measureText(lm.n).width;
                if (canPlace(sx + 6 * fontScale, sy - fSize * 0.65, tw + 6, fSize * 1.3)) {
                    targetCtx.lineWidth = 2.8 * fontScale;
                    targetCtx.strokeStyle = 'rgba(255,255,255,0.94)';
                    targetCtx.strokeText(lm.n, sx + 7 * fontScale, sy);
                    targetCtx.fillStyle = '#b31412';
                    targetCtx.fillText(lm.n, sx + 7 * fontScale, sy);
                }
            }
            targetCtx.restore();
        }

        const dSize = Math.round(12 * fontScale);
        targetCtx.save();
        targetCtx.globalAlpha = activeStops ? 0.32 : 1.0;
        for (let i = 0; i < MAP_DATA.districts.length; i++) {
            const d = MAP_DATA.districts[i];
            const sx = toX(d.x), sy = toY(d.z);
            if (sx < 0 || sx > W || sy < 0 || sy > H) continue;
            targetCtx.font = 'bold ' + dSize + 'px ""Segoe UI"", Meiryo, sans-serif';
            const tw = targetCtx.measureText(d.n).width;
            if (canPlace(sx - tw / 2, sy - dSize * 0.65, tw + 8, dSize * 1.35)) {
                targetCtx.lineWidth = 3 * fontScale;
                targetCtx.strokeStyle = 'rgba(255,255,255,0.9)';
                targetCtx.strokeText(d.n, sx - tw / 2, sy);
                targetCtx.fillStyle = '#5f6368';
                targetCtx.fillText(d.n, sx - tw / 2, sy);
            }
        }
        targetCtx.restore();
    }

    // 7. 道路に沿って文字配置されるカスタム道路名（Googleマップ風カーブテキスト）
    if (document.getElementById('chkRoadNames').checked && ROAD_CHAINS.length > 0 && (sc > 0.08 || isFullExport)) {
        const rSize = Math.round(10.5 * fontScale);
        targetCtx.save();
        targetCtx.font = 'bold ' + rSize + 'px ""Segoe UI"", Meiryo, sans-serif';
        targetCtx.lineJoin = 'round';
        targetCtx.lineWidth = 2.8 * fontScale;
        targetCtx.strokeStyle = 'rgba(255, 255, 255, 0.92)';
        targetCtx.fillStyle = '#3c4043';

        const repeatInterval = 340 * fontScale;

        for (let i = 0; i < ROAD_CHAINS.length; i++) {
            const ch = ROAD_CHAINS[i];
            if (ch.kind === 1 && sc < 0.16 && !isFullExport) continue;

            const pFirst = ch.pts[0];
            const pMid = ch.pts[ch.pts.length >> 1];
            const pLast = ch.pts[ch.pts.length - 1];
            const sx0 = toX(pFirst[0]), sy0 = toY(pFirst[1]);
            const sxM = toX(pMid[0]), syM = toY(pMid[1]);
            const sx1 = toX(pLast[0]), sy1 = toY(pLast[1]);
            const minSx = Math.min(sx0, sxM, sx1), maxSx = Math.max(sx0, sxM, sx1);
            const minSy = Math.min(sy0, syM, sy1), maxSy = Math.max(sy0, syM, sy1);
            if (maxSx < -100 || minSx > W + 100 || maxSy < -100 || minSy > H + 100) continue;

            const screenPts = new Array(ch.pts.length);
            const cumDist = new Float32Array(ch.pts.length);
            screenPts[0] = [sx0, sy0];
            cumDist[0] = 0;
            for (let k = 1; k < ch.pts.length; k++) {
                const px = toX(ch.pts[k][0]);
                const py = toY(ch.pts[k][1]);
                screenPts[k] = [px, py];
                cumDist[k] = cumDist[k - 1] + Math.hypot(px - screenPts[k - 1][0], py - screenPts[k - 1][1]);
            }

            const totalPx = cumDist[cumDist.length - 1];
            const charWidths = new Array(ch.name.length);
            let totalW = 0;
            for (let c = 0; c < ch.name.length; c++) {
                const cw = targetCtx.measureText(ch.name[c]).width + 0.6 * fontScale;
                charWidths[c] = cw;
                totalW += cw;
            }
            if (totalPx < totalW + 18 * fontScale) continue;

            const count = Math.max(1, Math.floor(totalPx / repeatInterval));
            const stepPx = totalPx / count;
            for (let m = 0; m < count; m++) {
                const centerD = stepPx * (m + 0.5);
                drawCurvedRoadLabel(targetCtx, screenPts, cumDist, centerD - totalW * 0.5, ch.name, charWidths, fontScale, canPlace);
            }
        }
        targetCtx.restore();
    }
}

function render() {
    renderScene(ctx, window.innerWidth, window.innerHeight, camX, camZ, scale, false);
}

function getTimestampString() {
    const now = new Date();
    const pad = n => String(n).padStart(2, '0');
    return now.getFullYear() + pad(now.getMonth() + 1) + pad(now.getDate()) + '_' +
           pad(now.getHours()) + pad(now.getMinutes()) + pad(now.getSeconds());
}

function saveViewPng() {
    const link = document.createElement('a');
    link.download = MAP_DATA.city + '_gmap_detail_' + getTimestampString() + '.png';
    link.href = canvas.toDataURL('image/png');
    link.click();
}

function saveFullMapPng() {
    let minX = Infinity, maxX = -Infinity, minZ = Infinity, maxZ = -Infinity;
    function expand(x, z) {
        if (x < minX) minX = x; if (x > maxX) maxX = x;
        if (z < minZ) minZ = z; if (z > maxZ) maxZ = z;
    }
    MAP_DATA.nets.forEach(n => { expand(n[3], n[4]); expand(n[9], n[10]); });
    MAP_DATA.stations.forEach(s => expand(s.x, s.z));
    if (!isFinite(minX)) { minX = -4320; maxX = 4320; minZ = -4320; maxZ = 4320; }

    const pad = 800;
    minX -= pad; maxX += pad; minZ -= pad; maxZ += pad;
    const spanW = Math.max(2000, maxX - minX);
    const spanH = Math.max(2000, maxZ - minZ);
    const centerX = (minX + maxX) * 0.5;
    const centerZ = (minZ + maxZ) * 0.5;

    const maxDim = 3600;
    const expScale = maxDim / Math.max(spanW, spanH);
    const expW = Math.round(spanW * expScale);
    const expH = Math.round(spanH * expScale);

    const offCanvas = document.createElement('canvas');
    offCanvas.width = expW;
    offCanvas.height = expH;
    const offCtx = offCanvas.getContext('2d');

    renderScene(offCtx, expW, expH, centerX, centerZ, expScale, true);

    const link = document.createElement('a');
    link.download = MAP_DATA.city + '_gmap_fullmap_' + getTimestampString() + '.png';
    link.href = offCanvas.toDataURL('image/png');
    link.click();
}

resize();
resetView();
</script>
</body>
</html>");
            return h.ToString();
        }
    }
}
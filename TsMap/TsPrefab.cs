using System;
using System.Collections.Generic;
using System.Linq;
using TsMap.FileSystem;
using TsMap.Helpers;
using TsMap.Helpers.Logger;

namespace TsMap
{
    public struct TsPrefabNode
    {
        public float X;
        public float Z;
        public float RotX;
        public float RotZ;
        public int LaneCount;
    }

    public struct TsMapPoint
    {
        public float X;
        public float Z;
        public int LaneOffset;
        public int LaneCount;
        public bool Hidden;
        public byte PrefabColorFlags;
        public int NeighbourCount;
        public List<int> Neighbours;
        public sbyte ControlNodeIndex;
    }

    /// <summary>A lane-level AI/navigation curve inside a prefab (prefab-local coordinates, metres).</summary>
    public class TsNavCurve
    {
        public float StartX, StartY, StartZ, EndX, EndY, EndZ;
        /// <summary>Rotation quaternions (w, x, y, z) at both ends.</summary>
        public float[] StartRot, EndRot;
        public float Length;
        public List<int> Next = new List<int>();
        public List<int> Prev = new List<int>();
        public ulong TrafficRule;
        public int SemaphoreId;
    }

    /// <summary>
    /// The prefab's own navigation graph (ppd v25+): from an entry node, which exit can be reached, how far, along
    /// which curves. "Physical" nav nodes are prefab nodes (connections to the outside); "AI" ones end at an AI
    /// curve inside the prefab (company yards, parking spots).
    /// </summary>
    public class TsNavNode
    {
        public bool IsPhysical;
        /// <summary>Prefab node index (physical) or AI curve index.</summary>
        public int Index;
        public List<TsNavConnection> Connections = new List<TsNavConnection>();
    }

    public class TsNavConnection
    {
        public int TargetNavNode;
        public float Length;
        public List<int> CurveIndices = new List<int>();
    }

    public class TsSpawnPoint
    {
        public float X;
        public float Z;
        public TsSpawnPointType Type;
        public uint Unk; /* from version 24 */
    }

    public class TsTriggerPoint
    {
        public uint TriggerId;
        public ulong TriggerActionToken;
        public float X;
        public float Z;
    }

    public class TsPrefab
    {
        private const int NodeBlockSize = 0x68;
        private const int MapPointBlockSize = 0x30;
        private const int SpawnPointBlockSize = 0x20;
        private const int SpawnPointV24BlockSize = 0x24;
        private const int TriggerPointBlockSize = 0x30;

        public string FilePath { get; }
        public ulong Token { get; }
        public string Category { get; }

        private byte[] _stream;

        public bool ValidRoad { get; private set; }

        public List<TsPrefabNode> PrefabNodes { get; private set; }
        public List<TsSpawnPoint> SpawnPoints { get; private set; }
        public List<TsMapPoint> MapPoints { get; private set; }
        public List<TsTriggerPoint> TriggerPoints { get; private set; }
        public List<TsNavCurve> NavCurves { get; private set; } = new List<TsNavCurve>();
        public List<TsNavNode> NavNodes { get; private set; } = new List<TsNavNode>();
        /// <summary>Per prefab node: indices of nav curves entering / leaving the prefab there.</summary>
        public List<List<int>> NodeInputLanes { get; } = new List<List<int>>();
        public List<List<int>> NodeOutputLanes { get; } = new List<List<int>>();
        public int Version { get; private set; }

        private const int NavCurveBlockSize = 0x84;  // 132 bytes
        private const int NavNodeBlockSize = 188;     // type u8, index u16, count u8, 8 x (u16, f32, u8, 8 x u16)

        public TsPrefab(string filePath, ulong token, string category)
        {
            FilePath = filePath;
            Token = token;
            Category = category;

            var file = UberFileSystem.Instance.GetFile(FilePath);

            if (file == null) return;

            _stream = file.Entry.Read();

            Parse();
        }

        private void Parse()
        {
            PrefabNodes = new List<TsPrefabNode>();
            SpawnPoints = new List<TsSpawnPoint>();
            MapPoints = new List<TsMapPoint>();
            TriggerPoints = new List<TsTriggerPoint>();

            var fileOffset = 0x0;

            var version = MemoryHelper.ReadInt32(_stream, fileOffset);

            if (version < 0x15)
            {
                Logger.Instance.Error($"{FilePath} file version ({version}) too low, min. is {0x15}");
                return;
            }

            var nodeCount = BitConverter.ToInt32(_stream, fileOffset += 0x04);
            var navCurveCount = BitConverter.ToInt32(_stream, fileOffset += 0x04);
            ValidRoad = navCurveCount != 0;
            var spawnPointCount = BitConverter.ToInt32(_stream, fileOffset += 0x0C);
            var mapPointCount = BitConverter.ToInt32(_stream, fileOffset += 0x0C);
            var triggerPointCount = BitConverter.ToInt32(_stream, fileOffset += 0x04);

            if (version > 0x15) fileOffset += 0x04; // http://modding.scssoft.com/wiki/Games/ETS2/Modding_guides/1.30#Prefabs

            var nodeOffset = MemoryHelper.ReadInt32(_stream, fileOffset += 0x08);
            var spawnPointOffset = MemoryHelper.ReadInt32(_stream, fileOffset += 0x10);
            var mapPointOffset = MemoryHelper.ReadInt32(_stream, fileOffset += 0x10);
            var triggerPointOffset = MemoryHelper.ReadInt32(_stream, fileOffset += 0x04);

            for (var i = 0; i < nodeCount; i++)
            {
                var nodeBaseOffset = nodeOffset + (i * NodeBlockSize);
                var node = new TsPrefabNode
                {
                    X = MemoryHelper.ReadSingle(_stream, nodeBaseOffset + 0x10),
                    Z = MemoryHelper.ReadSingle(_stream, nodeBaseOffset + 0x18),
                    RotX = MemoryHelper.ReadSingle(_stream, nodeBaseOffset + 0x1C),
                    RotZ = MemoryHelper.ReadSingle(_stream, nodeBaseOffset + 0x24),
                };

                int laneCount = 0;
                var nodeFileOffset = nodeBaseOffset + 0x24;
                var inputLanes = new List<int>();
                var outputLanes = new List<int>();
                for (var j = 0; j < 8; j++)
                {
                    var lane = MemoryHelper.ReadInt32(_stream, nodeFileOffset += 0x04);
                    if (lane != -1) { laneCount++; inputLanes.Add(lane); }
                }

                for (var j = 0; j < 8; j++)
                {
                    var lane = MemoryHelper.ReadInt32(_stream, nodeFileOffset += 0x04);
                    if (lane != -1) { laneCount++; outputLanes.Add(lane); }
                }
                node.LaneCount = laneCount;
                NodeInputLanes.Add(inputLanes);
                NodeOutputLanes.Add(outputLanes);

                PrefabNodes.Add(node);
            }

            var spawnPointBlockSize = version >= 24 ? SpawnPointV24BlockSize : SpawnPointBlockSize;

            for (var i = 0; i < spawnPointCount; i++)
            {
                var spawnPointBaseOffset = spawnPointOffset + (i * spawnPointBlockSize);
                var spawnPoint = new TsSpawnPoint
                {
                    X = MemoryHelper.ReadSingle(_stream, spawnPointBaseOffset),
                    Z = MemoryHelper.ReadSingle(_stream, spawnPointBaseOffset + 0x08),
                    Type = (TsSpawnPointType)MemoryHelper.ReadUInt32(_stream, spawnPointBaseOffset + 0x1C)
                };
                SpawnPoints.Add(spawnPoint);
                // Log.Msg($"Spawn point of type: {spawnPoint.Type} in {_filePath}");
            }

            for (var i = 0; i < mapPointCount; i++)
            {
                var mapPointBaseOffset = mapPointOffset + (i * MapPointBlockSize);
                var roadLookFlags = MemoryHelper.ReadUint8(_stream, mapPointBaseOffset + 0x01);
                var laneTypeFlags = (byte) (roadLookFlags & 0x0F);
                var laneOffsetFlags = (byte)(roadLookFlags >> 4);
                var controlNodeIndexFlags = MemoryHelper.ReadInt8(_stream, mapPointBaseOffset + 0x04);
                int laneOffset;
                switch (laneOffsetFlags)
                {
                    case 1: laneOffset = 1; break;
                    case 2: laneOffset = 2; break;
                    case 3: laneOffset = 5; break;
                    case 4: laneOffset = 10; break;
                    case 5: laneOffset = 15; break;
                    case 6: laneOffset = 20; break;
                    case 7: laneOffset = 25; break;
                    default: laneOffset = 0; break;

                }
                int laneCount;
                switch (laneTypeFlags) // TODO: Change these (not really used atm)
                {
                    case 0: laneCount = 1; break;
                    case 1: laneCount = 2; break;
                    case 2: laneCount = 4; break;
                    case 3: laneCount = 6; break;
                    case 4: laneCount = 8; break;
                    case 5: laneCount = 5; break;
                    case 6: laneCount = 7; break;
                    case 8: laneCount = 3; break;
                    case 13: laneCount = -1; break;
                    case 14: laneCount = -2; break; // auto
                    default:
                        laneCount = 1;
                        // Log.Msg($"Unknown LaneType: {laneTypeFlags}");
                        break;
                }
                sbyte controlNodeIndex = -1;
                switch (controlNodeIndexFlags)
                {
                    case 1: controlNodeIndex = 0; break;
                    case 2: controlNodeIndex = 1; break;
                    case 4: controlNodeIndex = 2; break;
                    case 8: controlNodeIndex = 3; break;
                    case 16: controlNodeIndex = 4; break;
                    case 32: controlNodeIndex = 5; break;
                }
                var prefabColorFlags = MemoryHelper.ReadUint8(_stream, mapPointBaseOffset + 0x02);

                var navFlags = MemoryHelper.ReadUint8(_stream, mapPointBaseOffset + 0x05);
                var hidden = (navFlags & 0x02) != 0; // Map Point is Control Node

                var point = new TsMapPoint
                {
                    LaneCount = laneCount,
                    LaneOffset = laneOffset,
                    Hidden = hidden,
                    PrefabColorFlags = prefabColorFlags,
                    X = MemoryHelper.ReadSingle(_stream, mapPointBaseOffset + 0x08),
                    Z = MemoryHelper.ReadSingle(_stream, mapPointBaseOffset + 0x10),
                    Neighbours = new List<int>(),
                    NeighbourCount = MemoryHelper.ReadInt32(_stream, mapPointBaseOffset + 0x14 + (0x04 * 6)),
                    ControlNodeIndex = controlNodeIndex
                };

                for (var x = 0; x < point.NeighbourCount; x++)
                {
                    point.Neighbours.Add(MemoryHelper.ReadInt32(_stream, mapPointBaseOffset + 0x14 + (x * 0x04)));
                }

                MapPoints.Add(point);
            }

            for (var i = 0; i < triggerPointCount; i++)
            {
                var triggerPointBaseOffset = triggerPointOffset + (i * TriggerPointBlockSize);
                var triggerPoint = new TsTriggerPoint
                {
                    TriggerId = MemoryHelper.ReadUInt32(_stream, triggerPointBaseOffset),
                    TriggerActionToken = MemoryHelper.ReadUInt64(_stream, triggerPointBaseOffset + 0x04),
                    X = MemoryHelper.ReadSingle(_stream, triggerPointBaseOffset + 0x1C),
                    Z = MemoryHelper.ReadSingle(_stream, triggerPointBaseOffset + 0x24),
                };
                TriggerPoints.Add(triggerPoint);
            }

            Version = version;
            try
            {
                ParseNavigation(version, navCurveCount);
            }
            catch (Exception e)
            {
                Logger.Instance.Error($"Could not read navigation data of {FilePath} (ppd v{version}): {e.Message}");
                NavCurves.Clear();
                NavNodes.Clear();
            }

            _stream = null;

            ResolveAutoLaneCounts();
        }

        /// <summary>
        /// Nav curves (all versions with the 12-count header) and nav nodes (ppd v25+, the prefab's own routing graph).
        /// Header: 12 x u32 counts (version, nodes, navCurves, signs, semaphores, spawnPoints, terrainPoints,
        /// terrainPointVariants, mapPoints, triggerPoints, intersections, navNodes) then 12 x u32 offsets in that order
        /// (nodes at 0x30, navCurves 0x34, ..., navNodes 0x5C).
        /// </summary>
        private void ParseNavigation(int version, int navCurveCount)
        {
            if (version < 0x18) return; // older layouts: no reliable offsets, the exporter falls back to "any to any"

            var navCurveOffset = MemoryHelper.ReadInt32(_stream, 0x34);
            for (var i = 0; i < navCurveCount; i++)
            {
                var o = navCurveOffset + i * NavCurveBlockSize;
                var c = new TsNavCurve
                {
                    StartX = MemoryHelper.ReadSingle(_stream, o + 16),
                    StartY = MemoryHelper.ReadSingle(_stream, o + 20),
                    StartZ = MemoryHelper.ReadSingle(_stream, o + 24),
                    EndX = MemoryHelper.ReadSingle(_stream, o + 28),
                    EndY = MemoryHelper.ReadSingle(_stream, o + 32),
                    EndZ = MemoryHelper.ReadSingle(_stream, o + 36),
                    StartRot = ReadFloats(o + 40, 4),
                    EndRot = ReadFloats(o + 56, 4),
                    Length = MemoryHelper.ReadSingle(_stream, o + 72),
                    SemaphoreId = MemoryHelper.ReadInt32(_stream, o + 116),
                    TrafficRule = BitConverter.ToUInt64(_stream, o + 120),
                };
                var countNext = MemoryHelper.ReadInt32(_stream, o + 108);
                var countPrev = MemoryHelper.ReadInt32(_stream, o + 112);
                for (var j = 0; j < Math.Min(4, countNext); j++) c.Next.Add(MemoryHelper.ReadInt32(_stream, o + 76 + j * 4));
                for (var j = 0; j < Math.Min(4, countPrev); j++) c.Prev.Add(MemoryHelper.ReadInt32(_stream, o + 92 + j * 4));
                NavCurves.Add(c);
            }

            if (version < 25) return;
            var navNodeCount = MemoryHelper.ReadInt32(_stream, 0x2C);
            var navNodeOffset = MemoryHelper.ReadInt32(_stream, 0x5C);
            if (navNodeCount <= 0 || navNodeOffset <= 0 || navNodeOffset + navNodeCount * NavNodeBlockSize > _stream.Length) return;
            for (var i = 0; i < navNodeCount; i++)
            {
                var o = navNodeOffset + i * NavNodeBlockSize;
                var n = new TsNavNode
                {
                    IsPhysical = _stream[o] == 0,
                    Index = BitConverter.ToUInt16(_stream, o + 1),
                };
                var connectionCount = Math.Min(8, (int)_stream[o + 3]);
                for (var j = 0; j < connectionCount; j++)
                {
                    var co = o + 4 + j * 23;
                    var conn = new TsNavConnection
                    {
                        TargetNavNode = BitConverter.ToUInt16(_stream, co),
                        Length = BitConverter.ToSingle(_stream, co + 2),
                    };
                    var curveCount = Math.Min(8, (int)_stream[co + 6]);
                    for (var k = 0; k < curveCount; k++) conn.CurveIndices.Add(BitConverter.ToUInt16(_stream, co + 7 + k * 2));
                    n.Connections.Add(conn);
                }
                NavNodes.Add(n);
            }
        }

        private float[] ReadFloats(int offset, int count)
        {
            var r = new float[count];
            for (var i = 0; i < count; i++) r[i] = MemoryHelper.ReadSingle(_stream, offset + i * 4);
            return r;
        }

        /// <summary>
        /// Map points with lane type "auto" (-2) take their lane count from their control node.
        /// Points without a (valid) control node inherit it from connected road points.
        /// Done once at load time so the renderer never has to guess per frame.
        /// </summary>
        private void ResolveAutoLaneCounts()
        {
            var unresolved = new List<int>();
            for (var i = 0; i < MapPoints.Count; i++)
            {
                var point = MapPoints[i];
                if (point.LaneCount != -2) continue;

                var ctrl = point.ControlNodeIndex;
                if (ctrl >= 0 && ctrl < PrefabNodes.Count && PrefabNodes[ctrl].LaneCount > 0)
                {
                    point.LaneCount = PrefabNodes[ctrl].LaneCount;
                    MapPoints[i] = point;
                }
                else
                {
                    unresolved.Add(i);
                }
            }

            // Propagate through road neighbours until nothing changes.
            bool changed;
            do
            {
                changed = false;
                for (var u = unresolved.Count - 1; u >= 0; u--)
                {
                    var i = unresolved[u];
                    var point = MapPoints[i];
                    foreach (var n in point.Neighbours)
                    {
                        if (n < 0 || n >= MapPoints.Count) continue;
                        var lanes = MapPoints[n].LaneCount;
                        if (lanes <= 0) continue; // -1 = polygon point, -2 = still unresolved
                        point.LaneCount = lanes;
                        MapPoints[i] = point;
                        unresolved.RemoveAt(u);
                        changed = true;
                        break;
                    }
                }
            } while (changed && unresolved.Count > 0);

            if (unresolved.Count == 0) return;

            // Points without neighbours and hidden hub points are not drawn, and control nodes without lane data
            // (lanes=0, e.g. depot entrances) have nothing to inherit: both get the 1-lane default.
            // Only log when a drawn segment had no lane information at all.
            var logged = unresolved.Where(i => MapPoints[i].Neighbours.Count > 0 && !MapPoints[i].Hidden &&
                                               !(MapPoints[i].ControlNodeIndex >= 0 &&
                                                 MapPoints[i].ControlNodeIndex < PrefabNodes.Count &&
                                                 PrefabNodes[MapPoints[i].ControlNodeIndex].LaneCount == 0)).ToList();
            if (logged.Count > 0)
                Logger.Instance.Debug($"Could not resolve lane count for map points [{string.Join(",", logged)}] in {FilePath}, defaulting to 1");
            foreach (var i in unresolved)
            {
                var point = MapPoints[i];
                point.LaneCount = 1;
                MapPoints[i] = point;
            }
        }
    }
}

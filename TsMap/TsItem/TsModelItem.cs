using System.IO;
using TsMap.Helpers;
using TsMap.Helpers.Logger;

namespace TsMap.TsItem
{
    /// <summary>
    /// A placed 3D model (houses, warehouses, ...). Read for building footprints: which model, where (node) and
    /// how it is scaled. The model's size comes from its .pmg bounding box (see TsMapper.ModelBoxes).
    /// </summary>
    public class TsModelItem : TsItem
    {
        public ulong ModelToken { get; private set; }
        public ulong NodeUid { get; private set; }
        public float ScaleX { get; private set; } = 1;
        public float ScaleY { get; private set; } = 1;
        public float ScaleZ { get; private set; } = 1;

        public TsModelItem(TsSector sector, int startOffset) : base(sector, startOffset)
        {
            Valid = false;

            if (Sector.Version >= 895)
                TsModelItem895(startOffset);
            else
                Logger.Instance.Error($"Unknown base file version ({Sector.Version}) for item {Type} " +
                    $"in file '{Path.GetFileName(Sector.FilePath)}' @ {startOffset} from '{Sector.GetUberFile().Entry.GetArchiveFile().GetPath()}'");
        }

        public void TsModelItem895(int startOffset)
        {
            var fileOffset = startOffset + 0x34; // Set position at start of flags
            DlcGuard = MemoryHelper.ReadUint8(Sector.Stream, fileOffset + 0x01);
            ModelToken = MemoryHelper.ReadUInt64(Sector.Stream, fileOffset + 0x05); // 0x05(flags)
            var addPartsCount = MemoryHelper.ReadInt32(Sector.Stream, fileOffset += 0x05 + 0x18); // 0x05(flags) + 0x18(modelToken, model_look, model_variant)
            fileOffset += 0x04 + (0x08 * addPartsCount); // 0x04(addPartsCount) + partTokens
            NodeUid = MemoryHelper.ReadUInt64(Sector.Stream, fileOffset);
            ScaleX = MemoryHelper.ReadSingle(Sector.Stream, fileOffset + 0x08);
            ScaleY = MemoryHelper.ReadSingle(Sector.Stream, fileOffset + 0x0C);
            ScaleZ = MemoryHelper.ReadSingle(Sector.Stream, fileOffset + 0x10);
            fileOffset += 0x24; // 0x24(node_uid + vec3 scale + terrain_mat + terrain_col + terrain_rot)
            BlockSize = fileOffset - startOffset;
            Valid = true;
        }
    }
}

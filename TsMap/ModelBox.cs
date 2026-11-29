using System;
using TsMap.FileSystem;
using TsMap.Helpers.Logger;

namespace TsMap
{
    /// <summary>Axis-aligned bounding box of a model (model space: X right, Y up, Z back), from its .pmg header.</summary>
    public class ModelBox
    {
        public float CenterX, CenterZ, StartX, StartZ, EndX, EndZ, Height;

        /// <summary>
        /// .pmg header: version u8 (21), "gmP", 5 x u32 counts, u64 skeleton hash, bbox centre f32x3 (0x20),
        /// bbox diagonal f32 (0x2C), bbox start f32x3 (0x30), bbox end f32x3 (0x3C).
        /// </summary>
        public static ModelBox FromPmg(string path)
        {
            var file = UberFileSystem.Instance.GetFile(path);
            if (file == null) return null;
            try
            {
                var d = file.Entry.Read();
                if (d.Length < 0x48 || d[1] != 'g' || d[2] != 'm' || d[3] != 'P') return null;
                return new ModelBox
                {
                    CenterX = BitConverter.ToSingle(d, 0x20),
                    CenterZ = BitConverter.ToSingle(d, 0x28),
                    StartX = BitConverter.ToSingle(d, 0x30),
                    StartZ = BitConverter.ToSingle(d, 0x38),
                    EndX = BitConverter.ToSingle(d, 0x3C),
                    EndZ = BitConverter.ToSingle(d, 0x44),
                    Height = BitConverter.ToSingle(d, 0x40) - BitConverter.ToSingle(d, 0x34),
                };
            }
            catch (Exception e)
            {
                Logger.Instance.Debug($"Could not read {path}: {e.Message}");
                return null;
            }
        }
    }
}

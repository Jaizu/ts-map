using System.Drawing;

namespace TsMap.Map.Overlays
{
    /// <summary>Snapshot of a map overlay (icon) exposed to code outside TsMap.</summary>
    public class MapOverlayInfo
    {
        public string Name { get; set; }
        public string TypeName { get; set; }
        public OverlayType Kind { get; set; }
        public float X { get; set; }
        public float Z { get; set; }
        public byte ZoomLevelVisibility { get; set; }
        public byte DlcGuard { get; set; }
        public bool IsSecret { get; set; }
        public Bitmap Bitmap { get; set; }
    }

    internal class MapOverlay
    {
        private readonly OverlayImage _overlayImage;

        internal readonly string OverlayName;

        internal bool IsSecret { get; private set; }

        public byte ZoomLevelVisibility { get; private set; }

        public byte DlcGuard { get; private set; }

        public OverlayType OverlayType { get; }

        internal MapOverlay(OverlayImage overlayImage, OverlayType overlayType, string overlayName)
        {
            _overlayImage = overlayImage;
            OverlayType = overlayType;
            OverlayName = overlayName;
        }

        internal string TypeName { get; private set; }

        internal PointF Position { get; private set; }

        internal bool IsValid()
        {
            return _overlayImage.Valid;
        }

        internal void SetPosition(float x, float y)
        {
            Position = new PointF(x, y);
        }

        internal void SetSecret(bool secret)
        {
            IsSecret = secret;
        }

        internal void SetTypeName(string name)
        {
            TypeName = name;
        }

        internal void SetZoomLevelVisibility(byte flags)
        {
            ZoomLevelVisibility = flags;
        }

        internal void SetDlcGuard(byte dlcGuard)
        {
            DlcGuard = dlcGuard;
        }

        internal Bitmap GetBitmap()
        {
            return _overlayImage.GetBitmap();
        }
    }
}
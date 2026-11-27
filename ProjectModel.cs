using System.Collections.Generic;

namespace Kubeczki
{
    public class AppSettings
    {
        public bool IsDark { get; set; } = true;
        public string Language { get; set; } = "PL";
    }

    public class KubekProject
    {
        public string Version { get; set; } = "4.0.0";
        public string Model { get; set; } = "Classic330";
        public string Lighting { get; set; } = "Studio";
        public string HexOuter { get; set; } = "#FFFFFF";
        public string HexInner { get; set; } = "#FFFFFF";
        public string HexRim { get; set; } = "#FFFFFF";
        public string HexHandle { get; set; } = "#FFFFFF";
        public string HexWrapBg { get; set; } = "#FFFFFF";
        public string HexSceneBg { get; set; } = "#1E2430";
        public double Gloss { get; set; } = 0.65;
        public List<SavedLayer> Layers { get; set; } = new();
    }

    public class SavedLayer
    {
        public string Name { get; set; } = "";
        public string Kind { get; set; } = "Text";
        public double Left { get; set; }
        public double Top { get; set; }
        public double Width { get; set; }
        public double Height { get; set; }
        public double ScaleX { get; set; } = 1.0;
        public double ScaleY { get; set; } = 1.0;
        public bool FlipX { get; set; }
        public double Rotate { get; set; }
        public double Opacity { get; set; } = 1.0;
        public string? Text { get; set; }
        public string? FontFamily { get; set; }
        public double FontSize { get; set; } = 34;
        public bool IsBold { get; set; }
        public bool HasShadow { get; set; }
        public string? ColorHex { get; set; }
        public string? ImageBase64 { get; set; }
        public double Brightness { get; set; }
        public double Contrast { get; set; }
        public double Saturation { get; set; }
        public bool Grayscale { get; set; }
        public bool Sepia { get; set; }
        public bool RemoveWhiteBg { get; set; }
        public string Mask { get; set; } = "None";
        public string? ShapeType { get; set; }
    }
}

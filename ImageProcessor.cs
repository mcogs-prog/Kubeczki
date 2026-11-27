using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Kubeczki
{
    public static class ImageProcessor
    {
        public static BitmapSource ApplyFilters(BitmapSource source, double brightness, double contrast, double saturation, bool grayscale, bool sepia, bool removeWhiteBg)
        {
            if (Math.Abs(brightness) < 0.01 && Math.Abs(contrast) < 0.01 && Math.Abs(saturation) < 0.01 && !grayscale && !sepia && !removeWhiteBg)
                return source;

            var conv = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
            int w = conv.PixelWidth, h = conv.PixelHeight, stride = w * 4;
            byte[] px = new byte[h * stride];
            conv.CopyPixels(px, stride, 0);

            double bOff = brightness * 2.55;
            double cFac = Math.Pow((contrast + 100.0) / 100.0, 2.0);
            double sFac = (saturation + 100.0) / 100.0;

            for (int i = 0; i < px.Length; i += 4)
            {
                double b = px[i], g = px[i + 1], r = px[i + 2];
                byte a = px[i + 3];

                if (removeWhiteBg && a > 0)
                {
                    if (r > 235 && g > 235 && b > 235) a = 0;
                    else if (r > 210 && g > 210 && b > 210)
                    {
                        double minC = Math.Min(r, Math.Min(g, b));
                        a = (byte)(a * Math.Clamp((235.0 - minC) / 25.0, 0, 1));
                    }
                }

                r = ((r - 128.0) * cFac) + 128.0 + bOff;
                g = ((g - 128.0) * cFac) + 128.0 + bOff;
                b = ((b - 128.0) * cFac) + 128.0 + bOff;

                if (Math.Abs(saturation) > 0.01)
                {
                    double luma = 0.299 * r + 0.587 * g + 0.114 * b;
                    r = luma + (r - luma) * sFac;
                    g = luma + (g - luma) * sFac;
                    b = luma + (b - luma) * sFac;
                }
                if (grayscale) { double luma = 0.299 * r + 0.587 * g + 0.114 * b; r = g = b = luma; }
                if (sepia)
                {
                    double tr = 0.393 * r + 0.769 * g + 0.189 * b;
                    double tg = 0.349 * r + 0.686 * g + 0.168 * b;
                    double tb = 0.272 * r + 0.534 * g + 0.131 * b;
                    r = tr; g = tg; b = tb;
                }

                px[i] = (byte)Math.Clamp(b, 0, 255);
                px[i + 1] = (byte)Math.Clamp(g, 0, 255);
                px[i + 2] = (byte)Math.Clamp(r, 0, 255);
                px[i + 3] = a;
            }

            var wb = new WriteableBitmap(w, h, 96, 96, PixelFormats.Bgra32, null);
            wb.WritePixels(new Int32Rect(0, 0, w, h), px, stride, 0);
            wb.Freeze();
            return wb;
        }

        public static BitmapSource GenerateTiledPattern(BitmapSource tile, int cols = 6, int rows = 3)
        {
            int outW = 1386, outH = 627;
            double cellW = (double)outW / cols, cellH = (double)outH / rows, pad = 12;

            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                double imgRatio = (double)tile.PixelWidth / Math.Max(1, tile.PixelHeight);
                double drawW = cellW - pad * 2, drawH = drawW / imgRatio;
                if (drawH > cellH - pad * 2) { drawH = cellH - pad * 2; drawW = drawH * imgRatio; }

                for (int r = 0; r < rows; r++)
                {
                    double xOffset = (r % 2 == 1) ? cellW * 0.5 : 0;
                    for (int c = -1; c <= cols; c++)
                        dc.DrawImage(tile, new Rect(c * cellW + xOffset + (cellW - drawW) / 2.0, r * cellH + (cellH - drawH) / 2.0, drawW, drawH));
                }
            }
            var rtb = new RenderTargetBitmap(outW, outH, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv); rtb.Freeze();
            return rtb;
        }

        public static Geometry? BuildMaskGeometry(string maskName, double w, double h)
        {
            if (w <= 0 || h <= 0) return null;
            switch (maskName)
            {
                case "Circle":
                    double r = Math.Min(w, h) / 2.0;
                    return new EllipseGeometry(new Point(w / 2.0, h / 2.0), r, r);
                case "Rounded":
                    double rad = Math.Min(w, h) * 0.18;
                    return new RectangleGeometry(new Rect(0, 0, w, h), rad, rad);
                case "Heart":
                    var g = Geometry.Parse("M 50,92 C 20,70 0,48 0,28 C 0,12 12,0 28,0 C 38,0 46,6 50,15 C 54,6 62,0 72,0 C 88,0 100,12 100,28 C 100,48 80,70 50,92 Z").Clone();
                    double s = Math.Min(w, h) / 100.0;
                    var tg = new TransformGroup();
                    tg.Children.Add(new ScaleTransform(s, s));
                    tg.Children.Add(new TranslateTransform((w - 100 * s) / 2.0, (h - 92 * s) / 2.0));
                    g.Transform = tg;
                    return g;
                default: return null;
            }
        }
    }
}

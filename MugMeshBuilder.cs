using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace Kubeczki
{
    public enum MugPreset
    {
        Classic330, FullPrint330, Large420, Latte350, Espresso150, Enamel, BeerMug500, Tumbler360, Bidon600
    }

    public class MugMeshes
    {
        public MeshGeometry3D PrintWrap { get; set; } = new();
        public MeshGeometry3D OuterBase { get; set; } = new();
        public MeshGeometry3D Rim { get; set; } = new();
        public MeshGeometry3D InnerWall { get; set; } = new();
        public MeshGeometry3D Handle { get; set; } = new();
    }

    public static class MugMeshBuilder
    {
        public static MugMeshes Build(MugPreset preset)
        {
            double rBot = 1.0, rTop = 1.0, height = 2.35, wall = 0.095, printMarginY = 0.14;
            double handleGapRad = 0.34, handleWidth = 0.72, handleHeight = 0.76;
            double handleTubeX = 0.11, handleTubeY = 0.14, rimBulge = 0.0;
            bool hasHandle = true, hasBottleNeck = false;

            switch (preset)
            {
                case MugPreset.FullPrint330: printMarginY = 0.03; break;
                case MugPreset.Large420: rBot = 1.02; rTop = 1.02; height = 2.85; handleHeight = 0.92; break;
                case MugPreset.Latte350: rBot = 0.76; rTop = 1.10; height = 2.65; wall = 0.085; printMarginY = 0.16; handleWidth = 0.70; handleHeight = 0.80; break;
                case MugPreset.Espresso150: rBot = 0.68; rTop = 0.84; height = 1.55; wall = 0.075; printMarginY = 0.12; handleWidth = 0.52; handleHeight = 0.48; handleTubeX = 0.085; handleTubeY = 0.105; break;
                case MugPreset.Enamel: rBot = 1.02; rTop = 1.02; height = 2.15; wall = 0.065; rimBulge = 0.055; printMarginY = 0.18; handleWidth = 0.66; handleHeight = 0.68; handleTubeX = 0.08; handleTubeY = 0.11; break;
                case MugPreset.BeerMug500: rBot = 1.08; rTop = 1.08; height = 3.10; wall = 0.13; printMarginY = 0.25; handleWidth = 0.85; handleHeight = 1.05; handleTubeX = 0.15; handleTubeY = 0.18; break;
                case MugPreset.Tumbler360: rBot = 0.92; rTop = 0.92; height = 3.05; wall = 0.08; printMarginY = 0.12; handleGapRad = 0.0; hasHandle = false; break;
                case MugPreset.Bidon600: rBot = 0.90; rTop = 0.90; height = 2.45; wall = 0.07; printMarginY = 0.14; handleGapRad = 0.0; hasHandle = false; hasBottleNeck = true; break;
            }

            double yBot = -height / 2.0, yTop = height / 2.0;
            double yPrintBot = yBot + printMarginY, yPrintTop = yTop - printMarginY;
            double rPrintBot = Lerp(rBot, rTop, (yPrintBot - yBot) / height) + 0.0028;
            double rPrintTop = Lerp(rBot, rTop, (yPrintTop - yBot) / height) + 0.0028;
            double innerRBot = Math.Max(0.2, rBot - wall), innerRTop = Math.Max(0.2, rTop - wall);
            double innerBotY = yBot + wall * 1.4;

            var result = new MugMeshes();
            result.PrintWrap = CreateTaperedBand(rPrintBot, rPrintTop, yPrintBot, yPrintTop, -Math.PI + handleGapRad, Math.PI - handleGapRad, 96, true, true);

            var baseMesh = new MeshGeometry3D();
            AppendTaperedBand(baseMesh, rBot, rTop, yBot, yTop, -Math.PI, Math.PI, 96, true, false);
            AppendDisk(baseMesh, rBot, yBot, 64, false);

            if (hasBottleNeck)
            {
                AppendTaperedBand(baseMesh, rTop, 0.38, yTop, yTop + 0.55, -Math.PI, Math.PI, 72, true, false);
                AppendTaperedBand(baseMesh, 0.38, 0.38, yTop + 0.55, yTop + 0.80, -Math.PI, Math.PI, 64, true, false);
                var capMesh = new MeshGeometry3D();
                AppendTaperedBand(capMesh, 0.42, 0.40, yTop + 0.78, yTop + 1.12, -Math.PI, Math.PI, 64, true, false);
                AppendDisk(capMesh, 0.40, yTop + 1.12, 48, true);
                result.Rim = capMesh;
            }
            else
            {
                result.Rim = CreateRim(innerRTop, rTop + rimBulge, yTop, wall * 0.55 + rimBulge * 0.5, 96, 12);
                var innerMesh = new MeshGeometry3D();
                AppendTaperedBand(innerMesh, innerRBot, innerRTop, innerBotY, yTop, -Math.PI, Math.PI, 72, false, false);
                AppendDisk(innerMesh, innerRBot, innerBotY, 64, true);
                result.InnerWall = innerMesh;
            }
            result.OuterBase = baseMesh;

            if (hasHandle)
                result.Handle = CreateHandle((rBot + rTop) * 0.5, 0.0, handleWidth, handleHeight, handleTubeX, handleTubeY, 40, 20);

            return result;
        }

        private static double Lerp(double a, double b, double t) => a + (b - a) * t;

        private static MeshGeometry3D CreateTaperedBand(double r0, double r1, double y0, double y1, double a0, double a1, int segs, bool outward, bool mapUv)
        {
            var mesh = new MeshGeometry3D();
            AppendTaperedBand(mesh, r0, r1, y0, y1, a0, a1, segs, outward, mapUv);
            return mesh;
        }

        private static void AppendTaperedBand(MeshGeometry3D mesh, double r0, double r1, double y0, double y1, double a0, double a1, int segs, bool outward, bool mapUv)
        {
            int baseIdx = mesh.Positions.Count;
            double dy = y1 - y0, dr = r0 - r1;
            for (int i = 0; i <= segs; i++)
            {
                double t = (double)i / segs, a = a0 + (a1 - a0) * t, sin = Math.Sin(a), cos = Math.Cos(a);
                Vector3D n = outward ? new Vector3D(sin * dy, dr, cos * dy) : new Vector3D(-sin * dy, -dr, -cos * dy); n.Normalize();
                mesh.Positions.Add(new Point3D(r0 * sin, y0, r0 * cos)); mesh.Normals.Add(n); mesh.TextureCoordinates.Add(mapUv ? new Point(t, 1.0) : new Point(0, 0));
                mesh.Positions.Add(new Point3D(r1 * sin, y1, r1 * cos)); mesh.Normals.Add(n); mesh.TextureCoordinates.Add(mapUv ? new Point(t, 0.0) : new Point(0, 0));
            }
            for (int i = 0; i < segs; i++)
            {
                int i00 = baseIdx + i * 2, i01 = i00 + 1, i10 = i00 + 2, i11 = i00 + 3;
                if (outward) { mesh.TriangleIndices.Add(i00); mesh.TriangleIndices.Add(i10); mesh.TriangleIndices.Add(i11); mesh.TriangleIndices.Add(i00); mesh.TriangleIndices.Add(i11); mesh.TriangleIndices.Add(i01); }
                else { mesh.TriangleIndices.Add(i00); mesh.TriangleIndices.Add(i11); mesh.TriangleIndices.Add(i10); mesh.TriangleIndices.Add(i00); mesh.TriangleIndices.Add(i01); mesh.TriangleIndices.Add(i11); }
            }
        }

        private static void AppendDisk(MeshGeometry3D mesh, double r, double y, int segs, bool faceUp)
        {
            int centerIdx = mesh.Positions.Count;
            Vector3D n = faceUp ? new Vector3D(0, 1, 0) : new Vector3D(0, -1, 0);
            mesh.Positions.Add(new Point3D(0, y, 0)); mesh.Normals.Add(n); mesh.TextureCoordinates.Add(new Point(0.5, 0.5));
            for (int i = 0; i <= segs; i++)
            {
                double a = (double)i / segs * Math.PI * 2.0;
                mesh.Positions.Add(new Point3D(r * Math.Sin(a), y, r * Math.Cos(a))); mesh.Normals.Add(n); mesh.TextureCoordinates.Add(new Point(0.5, 0.5));
            }
            for (int i = 0; i < segs; i++)
            {
                int p1 = centerIdx + 1 + i, p2 = centerIdx + 2 + i;
                if (faceUp) { mesh.TriangleIndices.Add(centerIdx); mesh.TriangleIndices.Add(p2); mesh.TriangleIndices.Add(p1); }
                else { mesh.TriangleIndices.Add(centerIdx); mesh.TriangleIndices.Add(p1); mesh.TriangleIndices.Add(p2); }
            }
        }

        private static MeshGeometry3D CreateRim(double innerR, double outerR, double yTop, double rimHeight, int radialSegs, int profileSegs)
        {
            var mesh = new MeshGeometry3D();
            double midR = (innerR + outerR) / 2.0, halfW = (outerR - innerR) / 2.0;
            for (int i = 0; i <= radialSegs; i++)
            {
                double a = (double)i / radialSegs * Math.PI * 2.0, sinA = Math.Sin(a), cosA = Math.Cos(a);
                for (int j = 0; j <= profileSegs; j++)
                {
                    double p = (double)j / profileSegs * Math.PI, r = midR + Math.Cos(p) * halfW, y = yTop + Math.Sin(p) * rimHeight;
                    Vector3D n = new Vector3D(sinA * Math.Cos(p), Math.Sin(p), cosA * Math.Cos(p)); n.Normalize();
                    mesh.Positions.Add(new Point3D(r * sinA, y, r * cosA)); mesh.Normals.Add(n); mesh.TextureCoordinates.Add(new Point(0, 0));
                }
            }
            int stride = profileSegs + 1;
            for (int i = 0; i < radialSegs; i++)
                for (int j = 0; j < profileSegs; j++)
                {
                    int i00 = i * stride + j, i10 = (i + 1) * stride + j, i01 = i00 + 1, i11 = i10 + 1;
                    mesh.TriangleIndices.Add(i00); mesh.TriangleIndices.Add(i10); mesh.TriangleIndices.Add(i11);
                    mesh.TriangleIndices.Add(i00); mesh.TriangleIndices.Add(i11); mesh.TriangleIndices.Add(i01);
                }
            return mesh;
        }

        private static MeshGeometry3D CreateHandle(double mugR, double yCenter, double width, double halfHeight, double rx, double ry, int pathSegs, int tubeSegs)
        {
            var mesh = new MeshGeometry3D();
            for (int i = 0; i <= pathSegs; i++)
            {
                double phi = -Math.PI / 2.0 + (double)i / pathSegs * Math.PI;
                double cy = yCenter + halfHeight * Math.Sin(phi), cz = -(mugR - 0.12) - width * Math.Cos(phi);
                Vector3D tangent = new Vector3D(0, halfHeight * Math.Cos(phi), width * Math.Sin(phi)); tangent.Normalize();
                Vector3D n1 = new Vector3D(1, 0, 0), n2 = Vector3D.CrossProduct(tangent, n1); n2.Normalize();
                for (int j = 0; j <= tubeSegs; j++)
                {
                    double alpha = (double)j / tubeSegs * Math.PI * 2.0, ca = Math.Cos(alpha), sa = Math.Sin(alpha);
                    Vector3D offset = n1 * (rx * ca) + n2 * (ry * sa), norm = n1 * (ca / rx) + n2 * (sa / ry); norm.Normalize();
                    mesh.Positions.Add(new Point3D(offset.X, cy + offset.Y, cz + offset.Z)); mesh.Normals.Add(norm); mesh.TextureCoordinates.Add(new Point(0, 0));
                }
            }
            int stride = tubeSegs + 1;
            for (int i = 0; i < pathSegs; i++)
                for (int j = 0; j < tubeSegs; j++)
                {
                    int i00 = i * stride + j, i01 = i00 + 1, i10 = (i + 1) * stride + j, i11 = i10 + 1;
                    mesh.TriangleIndices.Add(i00); mesh.TriangleIndices.Add(i01); mesh.TriangleIndices.Add(i11);
                    mesh.TriangleIndices.Add(i00); mesh.TriangleIndices.Add(i11); mesh.TriangleIndices.Add(i10);
                }
            return mesh;
        }
    }
}

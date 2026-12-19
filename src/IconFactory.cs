using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
#if !ICON_GEN_TOOL
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
#endif

namespace Koma
{
    public static class IconFactory
    {
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DestroyIcon(IntPtr hIcon);

#if ICON_GEN_TOOL
        public static int Main(string[] args)
        {
            if (args == null || args.Length == 0)
            {
                Console.Error.WriteLine("Usage: KomaIconGen <output.ico>");
                return 1;
            }
            GenerateIcoFile(args[0]);
            return 0;
        }
#endif

        public static void GenerateIcoFile(string outputPath)
        {
            int[] sizes = new int[] { 16, 32, 48, 256 };
            List<byte[]> pngFrames = new List<byte[]>();

            for (int i = 0; i < sizes.Length; i++)
            {
                using (Bitmap bmp = RenderKomaBitmap(sizes[i], false))
                using (MemoryStream ms = new MemoryStream())
                {
                    bmp.Save(ms, ImageFormat.Png);
                    pngFrames.Add(ms.ToArray());
                }
            }

            string dir = System.IO.Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            using (FileStream fs = new FileStream(outputPath, FileMode.Create, FileAccess.Write))
            using (BinaryWriter bw = new BinaryWriter(fs))
            {
                // ICONDIR header
                bw.Write((ushort)0);
                bw.Write((ushort)1); // Type: ICO
                bw.Write((ushort)sizes.Length);

                int dataOffset = 6 + (16 * sizes.Length);
                for (int i = 0; i < sizes.Length; i++)
                {
                    int sz = sizes[i];
                    byte[] data = pngFrames[i];
                    bw.Write((byte)(sz >= 256 ? 0 : sz));
                    bw.Write((byte)(sz >= 256 ? 0 : sz));
                    bw.Write((byte)0);
                    bw.Write((byte)0);
                    bw.Write((ushort)1);  // Color planes
                    bw.Write((ushort)32); // Bits per pixel
                    bw.Write((uint)data.Length);
                    bw.Write((uint)dataOffset);
                    dataOffset += data.Length;
                }

                for (int i = 0; i < pngFrames.Count; i++)
                {
                    bw.Write(pngFrames[i]);
                }
            }
        }

        public static Icon CreateTrayIcon(bool isDarkTheme, bool isSleeping)
        {
            using (Bitmap bmp = RenderKomaBitmap(32, isSleeping))
            {
                IntPtr hIcon = bmp.GetHicon();
                try
                {
                    using (Icon temp = Icon.FromHandle(hIcon))
                    {
                        return (Icon)temp.Clone();
                    }
                }
                finally
                {
                    DestroyIcon(hIcon);
                }
            }
        }

        /// <summary>
        /// Renders the Koma (manga-panel grid) emblem inside an Obsidian ink squircle.
        /// Asymmetric Swiss-Japanese koma panels separated by crisp ink gutters:
        /// - Top wide header panel (Swiss Vermilion #D95D39)
        /// - Lower-left tall narrative panel (Alabaster #F4F2EE)
        /// - Lower-right stacked dual panels (Cobalt #3B82F6 + Sage #10B981)
        /// Crisp & unmistakable even at 16x16 taskbar/tray size.
        /// </summary>
        private static Bitmap RenderKomaBitmap(int size, bool isSleeping)
        {
            Bitmap bmp = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.Clear(System.Drawing.Color.Transparent);

                float s = size;
                float pad = Math.Max(0.8f, s * 0.04f);
                float outerSize = s - pad * 2f;
                float outerRadius = outerSize * 0.24f;

                // Outer Ink Squircle (#18181B gradient for architectural depth)
                System.Drawing.Color bgTop = isSleeping
                    ? System.Drawing.Color.FromArgb(255, 76, 79, 88)
                    : System.Drawing.Color.FromArgb(255, 32, 33, 38);
                System.Drawing.Color bgBot = isSleeping
                    ? System.Drawing.Color.FromArgb(255, 50, 52, 60)
                    : System.Drawing.Color.FromArgb(255, 20, 20, 24);

                using (GraphicsPath outerPath = CreateRoundedRect(pad, pad, outerSize, outerSize, outerRadius))
                using (System.Drawing.Drawing2D.LinearGradientBrush bgBrush =
                    new System.Drawing.Drawing2D.LinearGradientBrush(
                        new RectangleF(pad, pad, outerSize, outerSize), bgTop, bgBot, 90f))
                {
                    g.FillPath(bgBrush, outerPath);

                    if (size >= 32)
                    {
                        using (System.Drawing.Pen rimPen = new System.Drawing.Pen(
                            System.Drawing.Color.FromArgb(56, 255, 255, 255), Math.Max(1f, s * 0.015f)))
                        {
                            g.DrawPath(rimPen, outerPath);
                        }
                    }
                }

                // Inner Manga Page Frame (Koma Grid)
                float pagePad = pad + outerSize * 0.145f;
                float pageSize = s - pagePad * 2f;
                float gutter = Math.Max(1.15f, pageSize * 0.095f);
                float tileR = Math.Max(0.9f, pageSize * 0.075f);

                // Row heights: Top Vermilion panel (32%) + Lower Split Story panels (68%)
                float topH = (pageSize - gutter) * 0.33f;
                float lowerY = pagePad + topH + gutter;
                float lowerH = (pageSize - gutter) - topH;

                // Colors
                System.Drawing.Color vermilion = isSleeping
                    ? System.Drawing.Color.FromArgb(255, 150, 154, 164)
                    : System.Drawing.Color.FromArgb(255, 217, 93, 57);  // #D95D39
                System.Drawing.Color alabaster = isSleeping
                    ? System.Drawing.Color.FromArgb(255, 212, 214, 220)
                    : System.Drawing.Color.FromArgb(255, 245, 243, 238); // #F5F3EE
                System.Drawing.Color cobalt = isSleeping
                    ? System.Drawing.Color.FromArgb(255, 168, 172, 182)
                    : System.Drawing.Color.FromArgb(255, 59, 130, 246);  // #3B82F6
                System.Drawing.Color sage = isSleeping
                    ? System.Drawing.Color.FromArgb(255, 140, 144, 154)
                    : System.Drawing.Color.FromArgb(255, 16, 185, 129);  // #10B981

                // 1. Top Wide Manga Panel (Vermilion)
                FillRoundRect(g, pagePad, pagePad, pageSize, topH, tileR, vermilion);

                // 2. Lower Left Tall Feature Panel (53% width, Alabaster)
                float leftW = (pageSize - gutter) * 0.52f;
                float rightX = pagePad + leftW + gutter;
                float rightW = (pageSize - gutter) - leftW;
                FillRoundRect(g, pagePad, lowerY, leftW, lowerH, tileR, alabaster);

                // 3. Lower Right Stacked Koma Panels (Cobalt top + Sage bottom, slight asymmetry)
                float rightTopH = (lowerH - gutter) * 0.56f;
                float rightBotY = lowerY + rightTopH + gutter;
                float rightBotH = (lowerH - gutter) - rightTopH;
                FillRoundRect(g, rightX, lowerY, rightW, rightTopH, tileR, cobalt);
                FillRoundRect(g, rightX, rightBotY, rightW, rightBotH, tileR, sage);
            }
            return bmp;
        }

        private static void FillRoundRect(Graphics g, float x, float y, float w, float h, float r, System.Drawing.Color color)
        {
            if (w <= 0.5f || h <= 0.5f) return;
            float clampedR = Math.Min(r, Math.Min(w, h) * 0.45f);
            using (GraphicsPath path = CreateRoundedRect(x, y, w, h, clampedR))
            using (SolidBrush brush = new SolidBrush(color))
            {
                g.FillPath(brush, path);
            }
        }

        private static GraphicsPath CreateRoundedRect(float x, float y, float w, float h, float r)
        {
            GraphicsPath path = new GraphicsPath();
            if (r <= 0.2f)
            {
                path.AddRectangle(new RectangleF(x, y, w, h));
                return path;
            }
            float d = r * 2f;
            path.AddArc(x, y, d, d, 180, 90);
            path.AddArc(x + w - d, y, d, d, 270, 90);
            path.AddArc(x + w - d, y + h - d, d, d, 0, 90);
            path.AddArc(x, y + h - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

#if !ICON_GEN_TOOL
        public static UIElement CreateBrandMark(double size)
        {
            Border outer = new Border();
            outer.Width = size;
            outer.Height = size;
            outer.CornerRadius = new CornerRadius(size * 0.26);
            outer.Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(24, 24, 27));
            outer.BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(44, 255, 255, 255));
            outer.BorderThickness = new Thickness(0.75);
            outer.SnapsToDevicePixels = true;

            Canvas canvas = new Canvas();
            canvas.Width = 24;
            canvas.Height = 24;

            // Top Wide Vermilion Koma Panel
            System.Windows.Shapes.Rectangle rTop = new System.Windows.Shapes.Rectangle();
            rTop.Width = 15.6;
            rTop.Height = 4.7;
            rTop.RadiusX = 1.25;
            rTop.RadiusY = 1.25;
            rTop.Fill = new SolidColorBrush(System.Windows.Media.Color.FromRgb(217, 93, 57));
            Canvas.SetLeft(rTop, 4.2);
            Canvas.SetTop(rTop, 4.2);
            canvas.Children.Add(rTop);

            // Lower Left Tall Alabaster Panel
            System.Windows.Shapes.Rectangle rLeft = new System.Windows.Shapes.Rectangle();
            rLeft.Width = 7.4;
            rLeft.Height = 9.4;
            rLeft.RadiusX = 1.25;
            rLeft.RadiusY = 1.25;
            rLeft.Fill = new SolidColorBrush(System.Windows.Media.Color.FromRgb(245, 243, 238));
            Canvas.SetLeft(rLeft, 4.2);
            Canvas.SetTop(rLeft, 10.4);
            canvas.Children.Add(rLeft);

            // Lower Right Top Cobalt Panel
            System.Windows.Shapes.Rectangle rRightTop = new System.Windows.Shapes.Rectangle();
            rRightTop.Width = 6.7;
            rRightTop.Height = 4.6;
            rRightTop.RadiusX = 1.15;
            rRightTop.RadiusY = 1.15;
            rRightTop.Fill = new SolidColorBrush(System.Windows.Media.Color.FromRgb(59, 130, 246));
            Canvas.SetLeft(rRightTop, 13.1);
            Canvas.SetTop(rRightTop, 10.4);
            canvas.Children.Add(rRightTop);

            // Lower Right Bottom Sage/Emerald Panel
            System.Windows.Shapes.Rectangle rRightBot = new System.Windows.Shapes.Rectangle();
            rRightBot.Width = 6.7;
            rRightBot.Height = 3.4;
            rRightBot.RadiusX = 1.1;
            rRightBot.RadiusY = 1.1;
            rRightBot.Fill = new SolidColorBrush(System.Windows.Media.Color.FromRgb(16, 185, 129));
            Canvas.SetLeft(rRightBot, 13.1);
            Canvas.SetTop(rRightBot, 16.4);
            canvas.Children.Add(rRightBot);

            Viewbox vb = new Viewbox();
            vb.Child = canvas;
            vb.Stretch = Stretch.Uniform;
            outer.Child = vb;
            return outer;
        }
#endif
    }
}

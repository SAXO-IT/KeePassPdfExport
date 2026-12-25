// Copyright (C) 2026 Stefan Hartung
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace KeePassPdfExport
{
    internal static class ToolbarIconFactory
    {
        public static Image CreatePdfIcon(Size requestedSize)
        {
            Size size = NormalizeSize(requestedSize);
            Bitmap bitmap = CreateBitmap(size);
            using (Graphics g = Graphics.FromImage(bitmap))
            {
                PrepareGraphics(g);
                float sx = size.Width / 16f;
                float sy = size.Height / 16f;
                using (Matrix m = new Matrix())
                {
                    m.Scale(sx, sy);
                    g.Transform = m;
                    DrawPdfBadge(g, 4.5f, 3.0f);
                }
            }
            return bitmap;
        }

        public static Image CreateGroupPdfIcon(Size requestedSize)
        {
            Size size = NormalizeSize(requestedSize);
            Bitmap bitmap = CreateBitmap(size);
            using (Graphics g = Graphics.FromImage(bitmap))
            {
                PrepareGraphics(g);
                float sx = size.Width / 16f;
                float sy = size.Height / 16f;
                using (Matrix m = new Matrix())
                {
                    m.Scale(sx, sy);
                    g.Transform = m;
                    DrawFolder(g);
                    DrawPdfBadge(g, 8.0f, 6.0f);
                }
            }
            return bitmap;
        }

        public static Image CreateEntriesPdfIcon(Size requestedSize)
        {
            Size size = NormalizeSize(requestedSize);
            Bitmap bitmap = CreateBitmap(size);
            using (Graphics g = Graphics.FromImage(bitmap))
            {
                PrepareGraphics(g);
                float sx = size.Width / 16f;
                float sy = size.Height / 16f;
                using (Matrix m = new Matrix())
                {
                    m.Scale(sx, sy);
                    g.Transform = m;
                    DrawEntryStack(g);
                    DrawPdfBadge(g, 8.0f, 6.0f);
                }
            }
            return bitmap;
        }

        private static Size NormalizeSize(Size size)
        {
            int width = (size.Width >= 12 && size.Width <= 64) ? size.Width : 16;
            int height = (size.Height >= 12 && size.Height <= 64) ? size.Height : 16;
            return new Size(width, height);
        }

        private static Bitmap CreateBitmap(Size size)
        {
            Bitmap bitmap = new Bitmap(size.Width, size.Height,
                System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            bitmap.SetResolution(96f, 96f);
            return bitmap;
        }

        private static void PrepareGraphics(Graphics g)
        {
            g.Clear(Color.Transparent);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        }

        private static void DrawFolder(Graphics g)
        {
            using (GraphicsPath path = new GraphicsPath())
            {
                path.AddPolygon(new PointF[]
                {
                    new PointF(1.0f, 4.0f),
                    new PointF(5.0f, 4.0f),
                    new PointF(6.4f, 5.4f),
                    new PointF(13.8f, 5.4f),
                    new PointF(13.8f, 13.7f),
                    new PointF(1.0f, 13.7f)
                });
                using (SolidBrush fill = new SolidBrush(Color.FromArgb(244, 183, 54)))
                using (Pen border = new Pen(Color.FromArgb(145, 103, 25), 1.0f))
                {
                    g.FillPath(fill, path);
                    g.DrawPath(border, path);
                }
            }

            using (SolidBrush tab = new SolidBrush(Color.FromArgb(255, 207, 86)))
                g.FillRectangle(tab, 1.7f, 4.7f, 5.0f, 2.0f);
        }

        private static void DrawEntryStack(Graphics g)
        {
            using (SolidBrush shadow = new SolidBrush(Color.FromArgb(190, 213, 232)))
            using (Pen border = new Pen(Color.FromArgb(67, 108, 143), 0.9f))
            using (SolidBrush line = new SolidBrush(Color.FromArgb(73, 125, 169)))
            {
                for (int i = 0; i < 3; ++i)
                {
                    float y = 2.0f + (i * 3.5f);
                    RectangleF r = new RectangleF(1.0f, y, 11.4f, 2.7f);
                    g.FillRectangle(shadow, r);
                    g.DrawRectangle(border, r.X, r.Y, r.Width, r.Height);
                    g.FillRectangle(line, 2.0f, y + 0.8f, 5.8f, 0.8f);
                }
            }
        }

        private static void DrawPdfBadge(Graphics g, float x, float y)
        {
            RectangleF page = new RectangleF(x, y, 7.0f, 8.5f);
            using (SolidBrush fill = new SolidBrush(Color.White))
            using (Pen border = new Pen(Color.FromArgb(92, 92, 92), 0.85f))
            {
                g.FillRectangle(fill, page);
                g.DrawRectangle(border, page.X, page.Y, page.Width, page.Height);
            }

            using (SolidBrush red = new SolidBrush(Color.FromArgb(201, 48, 44)))
                g.FillRectangle(red, x + 0.7f, y + 4.6f, 5.6f, 2.7f);

            using (Pen mark = new Pen(Color.White, 0.85f))
            {
                mark.StartCap = LineCap.Round;
                mark.EndCap = LineCap.Round;
                g.DrawLine(mark, x + 1.6f, y + 6.2f, x + 2.6f, y + 5.5f);
                g.DrawLine(mark, x + 2.6f, y + 5.5f, x + 3.6f, y + 6.3f);
                g.DrawLine(mark, x + 3.6f, y + 6.3f, x + 5.3f, y + 5.4f);
            }
        }
    }
}

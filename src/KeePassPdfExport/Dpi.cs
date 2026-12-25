// Copyright (C) 2026 Stefan Hartung
// SPDX-License-Identifier: GPL-3.0-or-later

using KeePass.UI;

namespace KeePassPdfExport
{
    /// <summary>Rechnet Maße von 96 dpi auf die Bildschirmskalierung um.</summary>
    internal static class Dpi
    {
        public static int X(int value)
        {
            return DpiUtil.ScaleIntX(value);
        }

        public static int Y(int value)
        {
            return DpiUtil.ScaleIntY(value);
        }

        public static System.Drawing.Size Size(int width, int height)
        {
            return new System.Drawing.Size(X(width), Y(height));
        }

        public static System.Windows.Forms.Padding Padding(int all)
        {
            return Padding(all, all, all, all);
        }

        public static System.Windows.Forms.Padding Padding(int left, int top, int right, int bottom)
        {
            return new System.Windows.Forms.Padding(X(left), Y(top), X(right), Y(bottom));
        }
    }
}

// Shortwave DSP
// Copyright (c) 2026 Jürgen Häfele
// Licensed under the GPL-3.0 license
// See LICENSE file in the project root.

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ShortwaveDSP
{
    internal static class SsbTheme
    {
        public static readonly Color WindowBackground = Color.FromArgb(243, 243, 243);
        public static readonly Color Surface = Color.White;
        public static readonly Color SurfaceAlt = Color.FromArgb(249, 249, 249);
        public static readonly Color Border = Color.FromArgb(229, 229, 229);
        public static readonly Color BorderStrong = Color.FromArgb(203, 203, 203);
        public static readonly Color TextPrimary = Color.FromArgb(32, 32, 32);
        public static readonly Color TextSecondary = Color.FromArgb(96, 96, 96);
        public static readonly Color Accent = Color.FromArgb(0, 103, 192);
        public static readonly Color AccentHover = Color.FromArgb(32, 122, 205);
        public static readonly Color AccentPressed = Color.FromArgb(0, 84, 158);
        public static readonly Color DisabledText = Color.FromArgb(160, 160, 160);
        public static readonly Color Ok = Color.FromArgb(22, 122, 58);
        public static readonly Color Warning = Color.FromArgb(157, 93, 0);
        public static readonly Color Danger = Color.FromArgb(196, 43, 28);
        public static readonly Color TerminalBack = Color.FromArgb(24, 24, 24);
        public static readonly Color TerminalHeaderBack = Color.FromArgb(37, 37, 37);
        public static readonly Color TerminalSilver = Color.FromArgb(190, 195, 200);
        public static readonly Font Ui = new Font("Segoe UI", 9F);
        public static readonly Font UiBold = new Font("Segoe UI Semibold", 9F);
        public static readonly Font Title = new Font("Segoe UI Semibold", 12.5F);
        public static readonly Font Small = new Font("Segoe UI", 8.25F);

        public static void PaintSurface(
            Graphics graphics,
            Rectangle bounds,
            int radius,
            Color fill,
            Color border)
        {
            SmoothingMode previous = graphics.SmoothingMode;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rectangle = new Rectangle(
                bounds.X,
                bounds.Y,
                Math.Max(1, bounds.Width - 1),
                Math.Max(1, bounds.Height - 1));

            using (GraphicsPath path = RoundedRect(rectangle, radius))
            {
                using (var brush = new SolidBrush(fill))
                    graphics.FillPath(brush, path);

                if (border != Color.Transparent)
                {
                    using (var pen = new Pen(border))
                        graphics.DrawPath(pen, path);
                }
            }

            graphics.SmoothingMode = previous;
        }

        public static void DrawCenteredText(
            Graphics graphics,
            string text,
            Font font,
            Rectangle bounds,
            Color color)
        {
            TextRenderer.DrawText(
                graphics,
                text,
                font,
                bounds,
                color,
                TextFormatFlags.HorizontalCenter |
                TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPrefix |
                TextFormatFlags.SingleLine);
        }

        private static GraphicsPath RoundedRect(Rectangle bounds, int radius)
        {
            var path = new GraphicsPath();
            if (radius <= 0 || bounds.Width < 2 || bounds.Height < 2)
            {
                path.AddRectangle(bounds);
                path.CloseFigure();
                return path;
            }

            int diameter = Math.Min(
                radius * 2,
                Math.Min(bounds.Width, bounds.Height) - 1);
            path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180, 90);
            path.AddArc(
                bounds.Right - diameter, bounds.Y, diameter, diameter, 270, 90);
            path.AddArc(
                bounds.Right - diameter, bounds.Bottom - diameter,
                diameter, diameter, 0, 90);
            path.AddArc(
                bounds.X, bounds.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    internal sealed class SsbCardPanel : Panel
    {
        public SsbCardPanel()
        {
            SetStyle(
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.ResizeRedraw,
                true);
            BackColor = SsbTheme.WindowBackground;
            Padding = new Padding(10);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            SsbTheme.PaintSurface(
                e.Graphics,
                ClientRectangle,
                6,
                SsbTheme.Surface,
                SsbTheme.Border);
        }
    }

    internal sealed class SsbStripPanel : Panel
    {
        public bool TopBorder { get; set; }
        public bool BottomBorder { get; set; }

        public SsbStripPanel()
        {
            SetStyle(
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.ResizeRedraw,
                true);
            BackColor = SsbTheme.Surface;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var pen = new Pen(SsbTheme.Border))
            {
                if (TopBorder)
                    e.Graphics.DrawLine(pen, 0, 0, Width, 0);
                if (BottomBorder)
                    e.Graphics.DrawLine(pen, 0, Height - 1, Width, Height - 1);
            }
        }
    }

    internal sealed class SsbRoundButton : Button
    {
        private bool hovered;
        private bool pressed;

        public bool Accent { get; set; }

        public SsbRoundButton()
        {
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.SupportsTransparentBackColor |
                ControlStyles.StandardClick |
                ControlStyles.Selectable |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.ResizeRedraw,
                true);
            Height = 34;
            Font = SsbTheme.Ui;
            ForeColor = SsbTheme.TextPrimary;
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            UseMnemonic = false;
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            hovered = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hovered = false;
            pressed = false;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            pressed = true;
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            pressed = false;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Color fill;
            Color border;
            Color text;
            if (!Enabled)
            {
                fill = SsbTheme.SurfaceAlt;
                border = SsbTheme.Border;
                text = SsbTheme.DisabledText;
            }
            else if (Accent)
            {
                fill = pressed
                    ? SsbTheme.AccentPressed
                    : hovered ? SsbTheme.AccentHover : SsbTheme.Accent;
                border = fill;
                text = Color.White;
            }
            else
            {
                fill = pressed
                    ? Color.FromArgb(235, 235, 235)
                    : hovered ? Color.FromArgb(246, 246, 246) : SsbTheme.Surface;
                border = SsbTheme.BorderStrong;
                text = SsbTheme.TextPrimary;
            }

            SsbTheme.PaintSurface(e.Graphics, ClientRectangle, 5, fill, border);
            SsbTheme.DrawCenteredText(
                e.Graphics,
                Text,
                Font,
                new Rectangle(8, 0, Math.Max(0, Width - 16), Height),
                text);

            if (Focused && ShowFocusCues)
            {
                var focus = new Rectangle(4, 4, Width - 9, Height - 9);
                using (var pen = new Pen(text))
                {
                    pen.DashStyle = DashStyle.Dot;
                    e.Graphics.DrawRectangle(pen, focus);
                }
            }
        }
    }

    internal sealed class SsbLevelMeter : Control
    {
        private const int SegmentCount = 26;
        private const double FloorDb = -48.0;
        private double fraction;
        private double peakFraction;

        public SsbLevelMeter()
        {
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.SupportsTransparentBackColor |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.ResizeRedraw,
                true);
            BackColor = Color.Transparent;
            Size = new Size(240, 24);
            MinimumSize = new Size(160, 24);
            AccessibleName = "Audio input level in dBFS";
        }

        public void SetLevel(double db)
        {
            double level = db <= FloorDb
                ? 0.0
                : Math.Min(1.0, (db - FloorDb) / -FloorDb);

            fraction = level;
            if (fraction > peakFraction)
                peakFraction = fraction;
            else
                peakFraction = Math.Max(fraction, peakFraction - 0.012);

            Invalidate();
        }

        public void Clear()
        {
            fraction = 0.0;
            peakFraction = 0.0;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            SsbTheme.PaintSurface(
                e.Graphics,
                ClientRectangle,
                4,
                SsbTheme.TerminalBack,
                SsbTheme.Border);

            Rectangle inner = new Rectangle(2, 3, Width - 4, Height - 6);
            if (inner.Width <= SegmentCount || inner.Height <= 0)
                return;

            float step = inner.Width / (float)SegmentCount;
            int lit = (int)Math.Round(fraction * SegmentCount);
            int peakIndex = (int)Math.Round(peakFraction * SegmentCount);

            for (int i = 0; i < SegmentCount; i++)
            {
                var segment = new Rectangle(
                    inner.Left + (int)(i * step) + 1,
                    inner.Top,
                    Math.Max(1, (int)step - 2),
                    inner.Height);

                Color color;
                if (i < lit)
                {
                    if (i >= SegmentCount - 3)
                        color = SsbTheme.Danger;
                    else if (i >= SegmentCount - 8)
                        color = SsbTheme.Warning;
                    else
                        color = SsbTheme.Ok;
                }
                else if (i == peakIndex - 1)
                {
                    color = SsbTheme.TerminalSilver;
                }
                else
                {
                    color = SsbTheme.TerminalHeaderBack;
                }

                using (var brush = new SolidBrush(color))
                    e.Graphics.FillRectangle(brush, segment);
            }
        }
    }
}

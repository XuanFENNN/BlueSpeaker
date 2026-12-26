using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace BlueSpeaker
{
    // Keep the native NotifyIcon/ContextMenuStrip event and keyboard handling.
    // Dimensions are measured in the same 96-dpi units as docs/tray.svg.
    sealed class TrayMenu : ContextMenuStrip
    {
        [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(Point point, uint flags);
        [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint x, out uint y);

        readonly TrayRenderer theme = new TrayRenderer();
        Font regular, bold;
        float scale;
        public TrayMenu()
        {
            AutoSize = false;
            ShowImageMargin = false;
            ShowCheckMargin = false;
            BackColor = TrayRenderer.Surface;
            ForeColor = TrayRenderer.Label;
            Renderer = theme;
            LayoutStyle = ToolStripLayoutStyle.Flow;
            var layout = (FlowLayoutSettings)LayoutSettings;
            layout.FlowDirection = FlowDirection.TopDown;
            layout.WrapContents = false;
            CanOverflow = false;
        }

        protected override void OnOpening(CancelEventArgs e)
        {
            PrepareForTray();
            base.OnOpening(e);
        }

        internal void PrepareForTray()
        {
            var point = Cursor.Position;
            var area = Screen.FromPoint(point).WorkingArea;
            uint dx,dy;
            float factor = GetDpiForMonitor(MonitorFromPoint(point, 2), 0, out dx, out dy) == 0 ? dx / 96f : 1f;
            float fit = Math.Min((area.Width - 8) / 326f, (area.Height - 8) / 314f);
            ApplyScale(Math.Max(0.25f, Math.Min(factor, fit)));
        }

        internal void ApplyScale(float factor)
        {
            if (scale == factor && Width == theme.Px(326) && Height == theme.Px(314)) return;
            var oldRegular = regular;
            var oldBold = bold;
            if (scale != factor) {
                scale = theme.Scale = factor;
                regular = new Font("Microsoft YaHei UI", 18 * scale, FontStyle.Regular, GraphicsUnit.Pixel);
                bold = new Font("Microsoft YaHei UI", 19 * scale, FontStyle.Bold, GraphicsUnit.Pixel);
            }
            SuspendLayout();
            try {
                int left = theme.Px(12), width = theme.Px(326);
                int y = 12;
                foreach (ToolStripItem item in Items) {
                    bool exit = item.Name == "Exit";
                    int height = item is ToolStripSeparator ? 9 : exit ? 44 : 38;
                    if (item == Items[0]) height += 2;
                    item.AutoSize = false;
                    item.Margin = new Padding(left, item == Items[0] ? theme.Px(y) - Padding.Top : 0, 0, 0);
                    item.Padding = Padding.Empty;
                    item.Font = exit ? bold : regular;
                    item.Size = new Size(width-2*left,theme.Px(y+height)-theme.Px(y));
                    y += height;
                }
                Size = new Size(width,theme.Px(y+10));
                using (var shape = TrayRenderer.Rounded(0,0,Width,Height,18*scale))
                    Region = new Region(shape);
            } finally {
                ResumeLayout(true);
                if (oldRegular != null && oldRegular != regular) oldRegular.Dispose();
                if (oldBold != null && oldBold != bold) oldBold.Dispose();
            }
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing) {
                if (regular != null) regular.Dispose();
                if (bold != null) bold.Dispose();
                regular = bold = null;
            }
        }
    }

    sealed class TrayRenderer : ToolStripRenderer
    {
        internal static readonly Color Surface = Color.FromArgb(0x1d,0x21,0x31);
        internal static readonly Color Label = Color.FromArgb(0xf4,0xf6,0xff);
        static readonly Color Muted = Color.FromArgb(0xb6,0xbf,0xd7);
        static readonly Color Line = Color.FromArgb(0x38,0x3e,0x56);
        static readonly Color Mint = Color.FromArgb(0x80,0xe8,0xc4);
        static readonly Color Focus = Color.FromArgb(0xb4,0xc1,0xff);
        static readonly Color Active = Color.FromArgb(0x32,0x3a,0x64);
        internal float Scale = 1;
        internal int Px(int value) { return (int)Math.Round(value * Scale,MidpointRounding.AwayFromZero); }

        internal static GraphicsPath Rounded(float x,float y,float w,float h,float radius)
        {
            var path = new GraphicsPath();
            float d = Math.Min(radius * 2,Math.Min(w,h));
            path.AddArc(x,y,d,d,180,90);
            path.AddArc(x+w-d,y,d,d,270,90);
            path.AddArc(x+w-d,y+h-d,d,d,0,90);
            path.AddArc(x,y+h-d,d,d,90,90);
            path.CloseFigure();
            return path;
        }
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            e.Graphics.Clear(Surface);
        }
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = Rounded(Scale/2,Scale/2,e.ToolStrip.Width-Scale,e.ToolStrip.Height-Scale,18*Scale))
            using (var line = new Pen(Line,Scale)) g.DrawPath(line,path);
        }
        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            int inset = Px(22)-e.Item.Bounds.X;
            using (var pen = new Pen(Line,Scale))
                e.Graphics.DrawLine(pen,inset,e.Item.Height/2,e.Item.Width-inset,e.Item.Height/2);
        }
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            var item = (ToolStripMenuItem)e.Item;
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (item.Enabled && (item.Selected || item.Pressed)) {
                using (var path = Rounded(Scale,Scale,item.Width-2*Scale,item.Height-2*Scale,10*Scale))
                using (var fill = new SolidBrush(Active))
                using (var stroke = new Pen(Focus,2*Scale)) {
                    g.FillPath(fill,path);
                    g.DrawPath(stroke,path);
                }
            }
            if (item.Checked) {
                float x = 18 * Scale, y = item.Height/2f;
                using (var pen = new Pen(item.Enabled ? Mint : Muted,3*Scale)) {
                    pen.StartCap = pen.EndCap = LineCap.Round;
                    pen.LineJoin = LineJoin.Round;
                    g.DrawLines(pen,new[] { new PointF(x-8*Scale,y), new PointF(x-3*Scale,y+6*Scale),
                        new PointF(x+9*Scale,y-7*Scale) });
                }
            }
        }
        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e) {}
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            var rect = new Rectangle(Px(44),0,e.Item.Width-Px(54),e.Item.Height);
            TextRenderer.DrawText(e.Graphics,e.Item.Text,e.Item.Font,rect,e.Item.Enabled ? Label : Muted,
                TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine |
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }
}

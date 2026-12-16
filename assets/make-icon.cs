// make-icon.cs - 生成多尺寸 .ico（黑底卡片 + 白色 1/2，含 256px PNG 帧）
// 由 build/make-icon.ps1 调用
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

class MakeIcon
{
    [STAThread]
    static void Main(string[] args)
    {
        string outPath = args.Length > 0 ? args[0] : "app.ico";
        int[] sizes = { 16, 24, 32, 48, 64, 128, 256 };
        var frames = new List<byte[]>();
        foreach (int s in sizes)
        {
            using (var bmp = Render(s))
            using (var ms = new MemoryStream())
            {
                if (s >= 256) bmp.Save(ms, ImageFormat.Png);
                else bmp.Save(ms, ImageFormat.Png); // PNG 压缩帧，Vista+ 均支持
                frames.Add(ms.ToArray());
            }
        }

        using (var fs = File.Create(outPath))
        using (var w = new BinaryWriter(fs))
        {
            w.Write((short)0);        // reserved
            w.Write((short)1);        // type = icon
            w.Write((short)sizes.Length);
            int offset = 6 + 16 * sizes.Length;
            for (int i = 0; i < sizes.Length; i++)
            {
                int s = sizes[i];
                w.Write((byte)(s >= 256 ? 0 : s));
                w.Write((byte)(s >= 256 ? 0 : s));
                w.Write((byte)0);     // colors
                w.Write((byte)0);     // reserved
                w.Write((short)1);    // planes
                w.Write((short)32);   // bpp
                w.Write(frames[i].Length);
                w.Write(offset);
                offset += frames[i].Length;
            }
            foreach (var f in frames) w.Write(f);
        }
        Console.WriteLine("icon written: " + outPath);
    }

    static Bitmap Render(int size)
    {
        var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            g.Clear(Color.Transparent);

            float pad = Math.Max(0.5f, size * 0.07f);
            float gap = Math.Max(1f, size * 0.07f);
            float w = size - pad * 2;
            float h = (size - pad * 2 - gap) / 2f;
            float rad = size * 0.07f;

            var top = new RectangleF(pad, pad, w, h);
            var bot = new RectangleF(pad, pad + h + gap, w, h);

            using (var path = RoundRect(top, rad, 0))
            using (var br = new LinearGradientBrush(top, Color.FromArgb(255, 60, 60, 66), Color.FromArgb(255, 44, 44, 49), 90f))
                g.FillPath(br, path);
            using (var path = RoundRect(bot, 0, rad))
            using (var br = new LinearGradientBrush(bot, Color.FromArgb(255, 41, 41, 46), Color.FromArgb(255, 32, 32, 37), 90f))
                g.FillPath(br, path);

            if (size >= 32)
            {
                using (var pen = new Pen(Color.FromArgb(200, 0, 0, 0), Math.Max(1f, size * 0.01f)))
                    g.DrawLine(pen, pad, top.Bottom + gap / 2f, pad + w, top.Bottom + gap / 2f);
            }

            using (var font = new Font("Segoe UI", size * 0.70f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var white = new SolidBrush(Color.FromArgb(255, 246, 246, 248)))
            {
                var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                g.DrawString("12", font, white, new RectangleF(0, size * 0.02f, size, size * 0.96f), sf);
            }
        }
        return bmp;
    }

    static GraphicsPath RoundRect(RectangleF r, float top, float bottom)
    {
        var p = new GraphicsPath();
        if (top > 0)
        {
            p.AddArc(r.X, r.Y, top * 2, top * 2, 180, 90);
            p.AddArc(r.Right - top * 2, r.Y, top * 2, top * 2, 270, 90);
        }
        else
        {
            p.AddLine(r.X, r.Y, r.Right, r.Y);
        }
        if (bottom > 0)
        {
            p.AddArc(r.Right - bottom * 2, r.Bottom - bottom * 2, bottom * 2, bottom * 2, 0, 90);
            p.AddArc(r.X, r.Bottom - bottom * 2, bottom * 2, bottom * 2, 90, 90);
        }
        else
        {
            p.AddLine(r.Right, r.Bottom, r.X, r.Bottom);
        }
        p.CloseFigure();
        return p;
    }
}

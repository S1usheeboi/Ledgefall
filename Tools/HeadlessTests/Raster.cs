using System;
using System.IO;
using Ledgefall.Client;

/// <summary>Draws one mesh command into an RGBA image, with the same depth test and lighting as the game.</summary>
internal static class Raster
{
    /// <summary>Writes the pixels and returns their place on the screen in scaled pixels: left, top, width, height.</summary>
    public static int[] Write(DrawList list, in DrawCmd c, string file, float scale)
    {
        int screenW = (int)(DrawList.Width * scale), screenH = (int)(DrawList.Height * scale), x0 = screenW, y0 = screenH, x1 = 0, y1 = 0;
        float SX(in Vert v) => (v.X + DrawList.Width / 2) * scale;
        float SY(in Vert v) => (DrawList.Height / 2 - v.Y) * scale;
        for (int i = 0; i < c.VertCount; i++)
        {
            var v = list.Verts[c.VertStart + i];
            x0 = Math.Min(x0, (int)SX(v)); x1 = Math.Max(x1, (int)SX(v) + 1); y0 = Math.Min(y0, (int)SY(v)); y1 = Math.Max(y1, (int)SY(v) + 1);
        }
        x0 = Math.Max(0, x0); y0 = Math.Max(0, y0); x1 = Math.Min(screenW, x1); y1 = Math.Min(screenH, y1);
        int w = x1 - x0, h = y1 - y0;
        if (w <= 0 || h <= 0) return new[] { 0, 0, 0, 0 };
        var depth = new float[w * h];
        Array.Fill(depth, 9);
        var pixels = new byte[w * h * 4];
        for (int t = 0; t < c.IndexCount; t += 3)
        {
            var a = list.Verts[c.VertStart + list.Indices[c.IndexStart + t]]; var b = list.Verts[c.VertStart + list.Indices[c.IndexStart + t + 1]]; var d = list.Verts[c.VertStart + list.Indices[c.IndexStart + t + 2]];
            float ax = SX(a) - x0, ay = SY(a) - y0, bx = SX(b) - x0, by = SY(b) - y0, dx = SX(d) - x0, dy = SY(d) - y0;
            float area = (bx - ax) * (dy - ay) - (by - ay) * (dx - ax);
            if (Math.Abs(area) < 1e-4f) continue;
            int left = Math.Max(0, (int)Math.Min(ax, Math.Min(bx, dx))), right = Math.Min(w - 1, (int)Math.Max(ax, Math.Max(bx, dx)) + 1), top = Math.Max(0, (int)Math.Min(ay, Math.Min(by, dy))), bottom = Math.Min(h - 1, (int)Math.Max(ay, Math.Max(by, dy)) + 1);
            for (int y = top; y <= bottom; y++)
                for (int x = left; x <= right; x++)
                {
                    float px = x + 0.5f, py = y + 0.5f;
                    float wb = ((px - ax) * (dy - ay) - (py - ay) * (dx - ax)) / area, wd = ((bx - ax) * (py - ay) - (by - ay) * (px - ax)) / area, wa = 1 - wb - wd;
                    if (wa < 0 || wb < 0 || wd < 0) continue;
                    float z = a.Z * wa + b.Z * wb + d.Z * wd;
                    int p = y * w + x;
                    if (z > depth[p]) continue;
                    depth[p] = z;
                    var v = a;
                    v.NX = a.NX * wa + b.NX * wb + d.NX * wd; v.NY = a.NY * wa + b.NY * wb + d.NY * wd; v.NZ = a.NZ * wa + b.NZ * wb + d.NZ * wd;
                    var col = DrawList.Light(v);
                    byte B(float f) => (byte)Math.Max(0, Math.Min(255, f * 255));
                    pixels[p * 4] = B(col.R); pixels[p * 4 + 1] = B(col.G); pixels[p * 4 + 2] = B(col.B); pixels[p * 4 + 3] = B(col.A);
                }
        }
        File.WriteAllBytes(file, pixels);
        return new[] { x0, y0, w, h };
    }
}

using System;

namespace AdAspera
{
    /// <summary>
    /// Enlarges a picture that repeats, with soft curves in place of square pixels (Mitchell and Netravali's cubic). The edges
    /// still join, and colour is weighed by how solid it is, so that see-through cloud gets no dark rim. RGBA bytes.
    /// </summary>
    internal static class Enlarge
    {
        internal static byte[] Repeating(byte[] from, int w, int h, int times)
        {
            int W = w * times, H = h * times;
            float[] wide = new float[W * h * 4];
            float[][] weight = new float[times][];
            for (int k = 0; k < times; k++)
            {
                double f = (k + 0.5) / times - 0.5;                   // from the middle of the old pixel
                double t = f < 0 ? f + 1 : f;
                weight[k] = new[] { Cubic(1 + t), Cubic(t), Cubic(1 - t), Cubic(2 - t) };
            }
            for (int y = 0; y < h; y++)
                for (int x = 0; x < W; x++)
                {
                    int k = x % times, first = x / times + (2 * k + 1 < times ? -2 : -1), o = (y * W + x) * 4;
                    for (int i = 0; i < 4; i++)
                    {
                        int p = (y * w + (first + i + w) % w) * 4;
                        float a = from[p + 3] * weight[k][i];
                        wide[o] += from[p] * a; wide[o + 1] += from[p + 1] * a; wide[o + 2] += from[p + 2] * a; wide[o + 3] += a;
                    }
                }
            byte[] to = new byte[W * H * 4];
            for (int y = 0; y < H; y++)
            {
                int k = y % times, first = y / times + (2 * k + 1 < times ? -2 : -1);
                int r0 = (first + h) % h * W * 4, r1 = (first + 1 + h) % h * W * 4, r2 = (first + 2 + h) % h * W * 4, r3 = (first + 3 + h) % h * W * 4;
                float w0 = weight[k][0], w1 = weight[k][1], w2 = weight[k][2], w3 = weight[k][3];
                int o = y * W * 4;
                for (int x = 0; x < W * 4; x += 4, o += 4)
                {
                    float a = wide[r0 + x + 3] * w0 + wide[r1 + x + 3] * w1 + wide[r2 + x + 3] * w2 + wide[r3 + x + 3] * w3;
                    if (!(a > 0.25f)) continue;
                    for (int c = 0; c < 3; c++) to[o + c] = Byte((wide[r0 + x + c] * w0 + wide[r1 + x + c] * w1 + wide[r2 + x + c] * w2 + wide[r3 + x + c] * w3) / a);
                    to[o + 3] = Byte(a);
                }
            }
            return to;
        }

        private static byte Byte(float v) { return (byte)(v <= 0f ? 0f : v >= 255f ? 255f : v + 0.5f); }

        private static float Cubic(double x)
        {
            x = Math.Abs(x);
            return (float)(x < 1 ? (7 * x * x * x - 12 * x * x + 16.0 / 3) / 6 : x < 2 ? (-7.0 / 3 * x * x * x + 12 * x * x - 20 * x + 32.0 / 3) / 6 : 0);
        }
    }
}

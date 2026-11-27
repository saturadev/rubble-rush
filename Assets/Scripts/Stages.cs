using System.Collections.Generic;
using UnityEngine;

namespace Rubble
{
    /// One block of a building: grid position (x, z may be half steps), layer y, colour index.
    public struct Vox { public float x, z; public int y, c; public Vox(float x, int y, float z, int c) { this.x = x; this.y = y; this.z = z; this.c = c; } }

    /// The eight buildings, made from code. Colour indices: 0 pink, 1 mint, 2 lemon, 3 sky, 4 lilac,
    /// 5 coral, 6 cream, 7 red, 8 white, 9 navy, 10 gold.
    public static class Stages
    {
        public const int Gold = 10, Count = 8;
        public static readonly string[] Names = { "TOY TOWER", "STEP PYRAMID", "BIG BRIDGE", "CANDY CASTLE", "BLOCKBOT", "LIGHTHOUSE", "SKYLINE", "RUBBER DUCK" };

        public static List<Vox> Build(int index, int loop)
        {
            var l = new List<Vox>();
            switch (index % Count)
            {
                case 0: Tower(l); break;
                case 1: Pyramid(l); break;
                case 2: Bridge(l); break;
                case 3: Castle(l); break;
                case 4: Robot(l); break;
                case 5: Lighthouse(l); break;
                case 6: Skyline(l); break;
                default: Duck(l); break;
            }
            // later loops shift the candy colours so the buildings look new
            if (loop > 0)
                for (int i = 0; i < l.Count; i++) { var v = l[i]; if (v.c < 7) v.c = (v.c + loop * 2) % 7; l[i] = v; }
            // hide gold blocks in the building: visible ones in the upper two thirds
            var rng = new System.Random(index * 7919 + loop * 31 + 3);
            int maxY = 0; foreach (var v in l) maxY = Mathf.Max(maxY, v.y);
            int want = 3 + Mathf.Min(index, 4);
            for (int tries = 0; tries < 400 && want > 0; tries++)
            {
                int k = rng.Next(l.Count); var v = l[k];
                if (v.c == Gold || v.y < maxY / 4) continue;
                v.c = Gold; l[k] = v; want--;
            }
            return l;
        }

        static void Add(List<Vox> l, float x, int y, float z, int c) => l.Add(new Vox(x, y, z, c));

        static void Tower(List<Vox> l)
        {
            int[] band = { 0, 3, 2, 1, 4, 5 };
            for (int y = 0; y < 12; y++)
            for (float x = -1.5f; x <= 1.5f; x += 1f)
            for (float z = -1.5f; z <= 1.5f; z += 1f)
            {
                bool edge = Mathf.Abs(x) > 1f || Mathf.Abs(z) > 1f;
                if (!edge) continue;
                Add(l, x, y, z, band[(y / 2) % band.Length]);
            }
            // crown
            for (float x = -1.5f; x <= 1.5f; x += 1f)
            for (float z = -1.5f; z <= 1.5f; z += 1f)
            {
                bool edge = Mathf.Abs(x) > 1f || Mathf.Abs(z) > 1f;
                if (edge && (Mathf.RoundToInt(x + z + 10f) % 2 == 0)) Add(l, x, 12, z, 6);
            }
        }

        static void Pyramid(List<Vox> l)
        {
            int[] col = { 5, 2, 0, 4, 3, 6 };
            for (int y = 0; y < 6; y++)
            {
                int h = 5 - y, d = Mathf.Min(h, 2);
                for (int x = -h; x <= h; x++)
                for (int z = -d; z <= d; z++)
                    Add(l, x, y, z, (x + z + 20) % 2 == 0 ? col[y] : 6);
            }
            Add(l, 0, 6, 0, 2);
        }

        static void Bridge(List<Vox> l)
        {
            foreach (float px in new[] { -3f, 3f })
            for (int y = 0; y < 7; y++)
            for (float x = px - 0.5f; x <= px + 0.5f; x += 1f)
            for (float z = -0.5f; z <= 0.5f; z += 1f)
                Add(l, x, y, z, y % 2 == 0 ? 7 : 6);
            for (int y = 7; y < 9; y++)
            for (float x = -4.5f; x <= 4.5f; x += 1f)
            for (float z = -0.5f; z <= 0.5f; z += 1f)
                Add(l, x, y, z, y == 7 ? 3 : 1);
            for (float x = -4.5f; x <= 4.5f; x += 1f)
            {
                if (Mathf.RoundToInt(x + 10.5f) % 2 == 0) { Add(l, x, 9, -0.5f, 0); Add(l, x, 9, 0.5f, 0); }
            }
            // a little arch hanging under the deck
            foreach (float x in new[] { -1.5f, -0.5f, 0.5f, 1.5f })
            {
                Add(l, x, 6, -0.5f, 2); Add(l, x, 6, 0.5f, 2);
            }
        }

        static void Castle(List<Vox> l)
        {
            // outer wall ring (7 x 5 cells) without the corner turret cells
            for (int y = 0; y < 4; y++)
            for (int x = -3; x <= 3; x++)
            for (int z = -2; z <= 2; z++)
            {
                bool ring = Mathf.Abs(x) == 3 || Mathf.Abs(z) == 2;
                bool corner = Mathf.Abs(x) >= 2 && Mathf.Abs(z) >= 1;
                if (!ring || corner) continue;
                bool gate = z == -2 && x == 0 && y < 2;
                if (gate) continue;
                Add(l, x, y, z, y == 3 ? 0 : 6);
            }
            // battlements
            for (int x = -1; x <= 1; x += 2) { Add(l, x, 4, -2, 0); Add(l, x, 4, 2, 0); }
            // corner turrets 2 x 2, 7 high with pink caps
            foreach (int sx in new[] { -1, 1 })
            foreach (int sz in new[] { -1, 1 })
            {
                for (int y = 0; y < 7; y++)
                for (int x = 2; x <= 3; x++)
                for (int z = 1; z <= 2; z++)
                    Add(l, x * sx, y, z * sz, y >= 6 ? 0 : 4);
                Add(l, (sx > 0 ? 2.5f : -2.5f), 7, (sz > 0 ? 1.5f : -1.5f), 5);
            }
            // keep in the middle
            for (int y = 0; y < 8; y++)
            for (int x = -1; x <= 1; x++)
            for (int z = -1; z <= 1; z++)
            {
                if (x == 0 && z == 0) continue;
                Add(l, x, y, z, y >= 7 ? 5 : 3);
            }
            Add(l, 0, 8, 0, 2);
        }

        static void Robot(List<Vox> l)
        {
            // legs
            foreach (float lx in new[] { -1.5f, 1.5f })
            for (int y = 0; y < 4; y++)
            for (float x = lx - 0.5f; x <= lx + 0.5f; x += 1f)
            for (float z = -0.5f; z <= 0.5f; z += 1f)
                Add(l, x, y, z, y == 0 ? 9 : 3);
            // body
            for (int y = 4; y < 9; y++)
            for (float x = -2.5f; x <= 2.5f; x += 1f)
            for (float z = -0.5f; z <= 0.5f; z += 1f)
            {
                int c = 8;
                if (y == 6 && Mathf.Abs(x) < 1f) c = 7;          // chest light
                if (y == 4) c = 4;
                Add(l, x, y, z, c);
            }
            // arms
            foreach (float ax in new[] { -3.5f, 3.5f })
            for (int y = 4; y < 8; y++)
            for (float z = -0.5f; z <= 0.5f; z += 1f)
                Add(l, ax, y, z, y == 4 ? 5 : 3);
            // head
            for (int y = 9; y < 12; y++)
            for (float x = -1.5f; x <= 1.5f; x += 1f)
            for (float z = -0.5f; z <= 0.5f; z += 1f)
            {
                int c = 8;
                if (y == 10 && Mathf.Abs(x) > 1f && z < 0) c = 9;   // eyes look at you
                Add(l, x, y, z, c);
            }
            Add(l, -0.5f, 12, -0.5f, 7);
            Add(l, -0.5f, 13, -0.5f, 2);
        }

        static void Lighthouse(List<Vox> l)
        {
            for (int y = 0; y < 16; y++)
            {
                float r = y < 13 ? 2.1f - y * 0.04f : 1.5f;
                for (int x = -3; x <= 3; x++)
                for (int z = -3; z <= 3; z++)
                {
                    float d = Mathf.Sqrt(x * x + z * z);
                    if (Mathf.Abs(d - r) > 0.55f) continue;
                    int c = y < 13 ? ((y / 2) % 2 == 0 ? 7 : 8) : (y == 15 ? 7 : 2);
                    Add(l, x, y, z, c);
                }
            }
        }

        static void Skyline(List<Vox> l)
        {
            int[] h = { 9, 14, 7 };
            int[] c0 = { 4, 3, 0 };
            int[] c1 = { 6, 8, 2 };
            for (int t = 0; t < 3; t++)
            {
                float cx = (t - 1) * 3f;
                for (int y = 0; y < h[t]; y++)
                for (float x = cx - 0.5f; x <= cx + 0.5f; x += 1f)
                for (float z = -0.5f; z <= 0.5f; z += 1f)
                    Add(l, x, y, z, y % 3 == 1 ? c1[t] : c0[t]);
                Add(l, cx - 0.5f, h[t], -0.5f, 5);
            }
            // sky walks between towers
            foreach (float x in new[] { -1.5f, 1.5f }) { Add(l, x, 6, -0.5f, 1); Add(l, x, 6, 0.5f, 1); }
        }

        static void Duck(List<Vox> l)
        {
            for (int y = 0; y < 9; y++)
            for (int x = -5; x <= 5; x++)
            for (int z = -3; z <= 3; z++)
            {
                float bx = x / 3.8f, by = (y - 2.0f) / 2.3f, bz = z / 2.5f;
                bool body = bx * bx + by * by + bz * bz <= 1f;
                float hx = (x - 2.2f) / 1.9f, hy = (y - 5.4f) / 1.9f, hz = z / 1.7f;
                bool head = hx * hx + hy * hy + hz * hz <= 1f;
                bool tail = x <= -3 && y == 4 && Mathf.Abs(z) <= 1;
                if (!(body || head || tail)) continue;
                int c = 2;
                if (head && y == 6 && x == 3 && Mathf.Abs(z) == 1) c = 9;
                if (y == 0) c = 5;
                Add(l, x, y, z, c);
            }
            // beak
            for (int z = -1; z <= 1; z++) { Add(l, 4, 5, z, 5); Add(l, 5, 5, z, 5); }
        }
    }
}

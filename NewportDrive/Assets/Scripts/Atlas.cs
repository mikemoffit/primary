using UnityEngine;

namespace Newport
{
    /// <summary>One generated texture holding every wall, roof and flat colour used by buildings, cars and props.</summary>
    public static class Atlas
    {
        public const int N = 8, Rows = 9, Px = 64;
        public static Texture2D Tex;
        static Color32[] px;

        // rows: 0 house+window, 1 house plain, 2 brick+window / storefront, 3 brick plain / industrial, 4 roofs, 5-7 flat colours
        public const int HouseStyles = 8, BrickStyles = 4, RoofStyles = 8;
        static readonly Color[] House = { C(238, 236, 228), C(232, 222, 196), C(226, 214, 160), C(176, 196, 210), C(164, 180, 150), C(150, 152, 156), C(142, 56, 48), C(196, 176, 146) };
        static readonly Color[] Brick = { C(150, 78, 60), C(170, 104, 78), C(188, 172, 150), C(120, 66, 54) };
        static readonly Color[] Metal = { C(176, 180, 184), C(142, 152, 160), C(196, 190, 172), C(110, 124, 116) };
        static readonly Color[] Roof = { C(70, 72, 76), C(94, 70, 56), C(58, 92, 72), C(134, 50, 44), C(120, 116, 108), C(176, 176, 172), C(84, 92, 104), C(40, 40, 44) };

        public enum Flat
        {
            Trunk, Leaf1, Leaf2, Leaf3, Leaf4, Pine1, Pine2, Wood,
            Car1, Car2, Car3, Car4, Car5, Car6, Car7, Car8,
            Tire, Glass, Chrome, Head, Tail, Concrete, Steel, Skin,
            Shirt1, Shirt2, Pants, Hair, Yellow, Gravel, White, Rust
        }
        static readonly Color[] Flats =
        {
            C(92, 68, 48), C(72, 122, 52), C(92, 138, 58), C(60, 106, 50), C(120, 148, 62), C(38, 82, 54), C(48, 94, 62), C(138, 108, 76),
            C(196, 40, 40), C(34, 74, 140), C(236, 236, 232), C(40, 42, 46), C(150, 154, 160), C(52, 104, 72), C(214, 162, 46), C(110, 48, 36),
            C(26, 26, 28), C(58, 76, 92), C(190, 194, 198), C(250, 246, 220), C(200, 30, 30), C(168, 166, 160), C(96, 100, 106), C(226, 178, 148),
            C(196, 60, 52), C(62, 110, 170), C(52, 60, 84), C(70, 48, 34), C(232, 196, 40), C(128, 122, 112), C(244, 244, 240), C(132, 84, 56)
        };

        static Color C(int r, int g, int b) { return new Color(r / 255f, g / 255f, b / 255f); }

        public static Vector2 Solid(Flat f) { int i = (int)f; return new Vector2((i % N + 0.5f) / N, (5 + i / N + 0.5f) / Rows); }
        public static Vector2 RoofUV(int style) { return new Vector2((style % N + 0.5f) / N, 4.5f / Rows); }

        /// <summary>UV corners (bl, br, tr, tl) of a tile, inset so neighbours do not bleed in.</summary>
        public static void Tile(int col, int row, out Vector2 bl, out Vector2 br, out Vector2 tr, out Vector2 tl)
        {
            float i = 2.5f / (N * Px), j = 2.5f / (Rows * Px), x0 = (float)col / N + i, x1 = (col + 1f) / N - i, y0 = (float)row / Rows + j, y1 = (row + 1f) / Rows - j;
            bl = new Vector2(x0, y0); br = new Vector2(x1, y0); tr = new Vector2(x1, y1); tl = new Vector2(x0, y1);
        }

        public static void Build()
        {
            int S = N * Px, SH = Rows * Px;
            px = new Color32[S * SH];
            for (int c = 0; c < N; c++)
            {
                Color h = House[c];
                Siding(c, 0, h); Window(c, 0, C(250, 250, 246), 22, 14, 42, 48);
                Siding(c, 1, h);
                if (c < BrickStyles)
                {
                    Bricks(c, 2, Brick[c]); Window(c, 2, C(226, 222, 212), 18, 12, 46, 50);
                    Bricks(c, 3, Brick[c]);
                }
                else
                {
                    Bricks(c, 2, Brick[c - 4]); Shopfront(c, 2, Flats[8 + (c * 3) % 8]);
                    Panels(c, 3, Metal[c - 4]);
                }
                Seams(c, 4, Roof[c]);
            }
            for (int i = 0; i < Flats.Length; i++) Fill(i % N, 5 + i / N, 0, 0, Px, Px, Flats[i]);
            Tex = new Texture2D(S, SH, TextureFormat.RGBA32, 4, false) { name = "Atlas", filterMode = FilterMode.Trilinear, anisoLevel = 4, wrapMode = TextureWrapMode.Clamp };
            Tex.SetPixels32(px);
            Tex.Apply(true, true);
            px = null;
        }

        static void Fill(int col, int row, int x0, int y0, int x1, int y1, Color c)
        {
            int S = N * Px; Color32 k = c;
            for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++) px[(row * Px + y) * S + col * Px + x] = k;
        }
        static void Siding(int col, int row, Color c)
        {
            Fill(col, row, 0, 0, Px, Px, c);
            for (int y = 3; y < Px - 2; y += 6) Fill(col, row, 3, y, Px - 3, y + 1, c * 0.9f);
        }
        static void Bricks(int col, int row, Color c)
        {
            Fill(col, row, 0, 0, Px, Px, c);
            for (int y = 3; y < Px - 3; y += 5)
            {
                Fill(col, row, 3, y, Px - 3, y + 1, c * 0.82f);
                for (int x = 5 + (y % 10 == 3 ? 5 : 0); x < Px - 4; x += 10) Fill(col, row, x, y + 1, x + 1, y + 5, c * 0.86f);
            }
        }
        static void Panels(int col, int row, Color c)
        {
            Fill(col, row, 0, 0, Px, Px, c);
            for (int x = 5; x < Px - 3; x += 7) Fill(col, row, x, 3, x + 1, Px - 3, c * 0.88f);
        }
        static void Seams(int col, int row, Color c)
        {
            Fill(col, row, 0, 0, Px, Px, c);
            for (int x = 6; x < Px - 4; x += 8) Fill(col, row, x, 0, x + 1, Px, c * 1.18f);
        }
        static void Window(int col, int row, Color frame, int x0, int y0, int x1, int y1)
        {
            Fill(col, row, x0 - 2, y0 - 2, x1 + 2, y1 + 2, frame);
            Fill(col, row, x0, y0, x1, y1, C(52, 68, 84));
            Fill(col, row, x0, (y0 + y1) / 2 + 1, x1, y1, C(70, 90, 108));
            Fill(col, row, x0, (y0 + y1) / 2, x1, (y0 + y1) / 2 + 1, frame);
            Fill(col, row, (x0 + x1) / 2, y0, (x0 + x1) / 2 + 1, y1, frame);
        }
        static void Shopfront(int col, int row, Color sign)
        {
            Fill(col, row, 4, 48, Px - 4, 58, sign);
            Fill(col, row, 6, 6, Px - 6, 44, C(40, 44, 48));
            Fill(col, row, 8, 8, Px - 8, 42, C(74, 98, 114));
            Fill(col, row, 8, 26, Px - 8, 42, C(92, 118, 134));
        }
    }
}

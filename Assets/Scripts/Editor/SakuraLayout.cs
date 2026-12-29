#if UNITY_EDITOR
using UnityEngine;

/// <summary>
/// Hand-measured layout of 'Assets/Art/Sakura Waterfall Lake in Bloom.png' (1671x941), shared by SakuraArtSetup (cuts,
/// masks), SakuraFallsBuilder (colliders, placement) and the collider overlay. All point lists are in SOURCE pixels,
/// top-down (x right, y down), pixel-edge coordinates; PixelToWorld converts them for the centred background sprite.
/// Measured from Temp/sakura_measure crops (Tools/Sakura/Write Measure Crops).
/// </summary>
public static class SakuraLayout
{
    /// <summary>Plateau steps are ~85 px wide (1.77 u) and the entrance steps ~105 px (2.19 u) at 48 px per unit.</summary>
    public const int Ppu = 48;
    public const int ImageW = 1671, ImageH = 941;

    public static Vector2 PixelToWorld(Vector2 px) => new Vector2((px.x - ImageW * 0.5f) / Ppu, (ImageH * 0.5f - px.y) / Ppu);
    public static Vector2 PixelToWorld(float x, float y) => PixelToWorld(new Vector2(x, y));

    public static Vector2[] ToWorld(Vector2[] px)
    {
        var w = new Vector2[px.Length];
        for (int i = 0; i < px.Length; i++) w[i] = PixelToWorld(px[i]);
        return w;
    }

    /// <summary>The whole image in world units (camera clamp).</summary>
    public static Rect CamBounds => new Rect(-ImageW * 0.5f / Ppu, -ImageH * 0.5f / Ppu, (float)ImageW / Ppu, (float)ImageH / Ppu);

    static Vector2[] P(params float[] xy)
    {
        var r = new Vector2[xy.Length / 2];
        for (int i = 0; i < r.Length; i++) r[i] = new Vector2(xy[i * 2], xy[i * 2 + 1]);
        return r;
    }

    public struct Named
    {
        public string name; public Vector2[] points;
        public Named(string n, Vector2[] p) { name = n; points = p; }
    }

    public struct Occluder
    {
        public string name; public Vector2[] polygon; public Vector2 ground;
        /// <summary>Keep only warm pixels (r &gt; b - 8) inside the polygon, plus a 1 px outline ring: cuts blossoms and
        /// trunks off the blue water / purple rock behind them.</summary>
        public bool warmKey;
        /// <summary>Optional area inside the polygon kept whatever its colour (the purple-brown trunk fails the warm key).</summary>
        public Vector2[] keepAll;
        public Occluder(string n, Vector2[] p, Vector2 g, bool key, Vector2[] keep = null) { name = n; polygon = p; ground = g; warmKey = key; keepAll = keep; }
    }

    /// <summary>Closed loop along the inner edge of the rock walls (clockwise on screen, from the top-left island).
    /// Encloses the lake, the left island tops, the bottom banks and steps, the bottom-right path and the plateau top.</summary>
    public static readonly Vector2[] WalkableBoundary = P(
        165, 160, 240, 145, 300, 140, 303, 95, 305, 32, 340, 22, 440, 18, 470, 28, 478, 70, 515, 78, 540, 65, 548, 95,
        578, 95, 605, 82, 650, 88, 690, 92, 702, 135, 740, 142, 788, 138, 790, 60, 866, 60, 868, 138, 900, 135, 935, 150,
        958, 175, 962, 250, 990, 275, 1050, 280, 1120, 272, 1160, 258, 1240, 262, 1300, 240, 1380, 232, 1400, 300,
        1490, 302, 1560, 300, 1620, 310, 1668, 320, 1668, 612, 1610, 625, 1602, 690, 1550, 740, 1520, 790, 1495, 835,
        1470, 865, 1400, 876, 1355, 870, 1340, 835, 1320, 822, 1260, 822, 1228, 840, 1222, 890, 1150, 895, 1140, 936,
        750, 936, 745, 880, 550, 878, 500, 876, 300, 876, 180, 870, 172, 800, 260, 805, 300, 842, 380, 842, 405, 800,
        408, 760, 395, 700, 340, 680, 302, 660, 300, 615, 260, 617, 190, 614, 178, 580, 180, 552, 162, 510, 160, 480,
        175, 460, 205, 450, 205, 370, 205, 340, 200, 320, 205, 280, 230, 270, 275, 268, 300, 248, 310, 240, 345, 225,
        340, 205, 250, 208, 165, 205);

    /// <summary>Solid obstacles (PolygonCollider2D each).</summary>
    public static readonly Named[] Obstacles =
    {
        new Named("WaterfallColumn", P(788, 0, 868, 0, 870, 138, 850, 148, 808, 148, 786, 138)),
        new Named("TopRightCliff", P(958, 150, 1000, 128, 1060, 125, 1120, 128, 1168, 150, 1172, 200, 1160, 255, 1120, 272,
            1050, 280, 990, 276, 962, 250, 955, 200)),
        new Named("BigTreeTrunk", P(1398, 300, 1490, 300, 1520, 360, 1552, 402, 1532, 428, 1450, 430, 1405, 418, 1428, 380, 1428, 340)),
        new Named("Lantern", P(1272, 395, 1316, 395, 1322, 430, 1268, 430)),
        new Named("TreeLeftTrunk", P(135, 465, 170, 465, 175, 500, 135, 505)),
        new Named("TreeBottomLeftTrunk", P(90, 770, 170, 775, 175, 820, 95, 822)),
        new Named("Rock_TopMid", P(540, 105, 560, 98, 576, 110, 578, 140, 555, 148, 538, 138)),
        new Named("Rock_BottomRight", P(1170, 720, 1195, 700, 1260, 698, 1295, 720, 1298, 765, 1260, 778, 1190, 775, 1168, 750)),
        // Rock bands of the right plateau between its grass top and the water / lower path (the steps are the gap).
        new Named("Cliff_PlateauW", P(1205, 432, 1250, 454, 1300, 469, 1350, 489, 1395, 512, 1430, 547, 1432, 648, 1410, 620,
            1380, 592, 1300, 577, 1205, 602, 1198, 520)),
        new Named("Cliff_PlateauE", P(1522, 500, 1560, 492, 1600, 487, 1668, 482, 1668, 610, 1600, 615, 1530, 622, 1522, 650)),
    };

    /// <summary>Open polylines on the plateau edge (EdgeCollider2D each). The steps (x 1434-1520, y 545-650) are the only way up.</summary>
    public static readonly Named[] PlateauFaces =
    {
        new Named("Face_NorthWest", P(1398, 300, 1340, 312, 1290, 322, 1258, 345, 1225, 385, 1205, 430)),
        new Named("Face_StepsWest", P(1205, 430, 1250, 452, 1300, 467, 1350, 487, 1395, 510, 1432, 545, 1434, 650)),
        new Named("Face_StepsEast", P(1520, 650, 1520, 545, 1520, 500, 1560, 490, 1600, 485, 1668, 480)),
    };

    /// <summary>Water outline (trigger). Follows the walls, the plateau lip/foot and the bottom shoreline.</summary>
    public static readonly Vector2[] Lake = P(
        305, 32, 340, 22, 440, 18, 470, 28, 478, 70, 515, 78, 540, 65, 548, 95, 578, 95, 605, 82, 650, 88, 690, 92,
        702, 135, 740, 142, 788, 140, 868, 140, 900, 135, 935, 150, 958, 175, 962, 250, 990, 275, 1050, 280, 1120, 272,
        1160, 258, 1240, 262, 1300, 240, 1380, 232, 1398, 300, 1340, 312, 1290, 322, 1258, 345, 1225, 385, 1205, 430,
        1200, 520, 1205, 600, 1300, 577, 1380, 592, 1410, 620, 1405, 700, 1340, 722, 1300, 760, 1225, 782, 1200, 795,
        1150, 805, 1130, 815, 1040, 812, 1000, 790, 941, 772, 894, 760, 836, 760, 748, 763, 648, 796, 601, 802, 578, 813,
        549, 851, 502, 848, 449, 807, 405, 796, 408, 760, 395, 700, 340, 680, 302, 660, 300, 615, 260, 617, 190, 614,
        178, 580, 180, 552, 162, 510, 160, 480, 175, 460, 205, 450, 205, 370, 205, 340, 200, 320, 205, 280, 230, 270,
        275, 268, 300, 248, 310, 240, 345, 225, 340, 205, 250, 208, 165, 205, 165, 160, 240, 145, 300, 140, 303, 95);

    /// <summary>Grass tops of the left rock islands: inside the lake outline but not water (exclusion triggers, walkable).</summary>
    public static readonly Named[] Islands =
    {
        new Named("Island_TopLeft", P(165, 160, 240, 145, 300, 140, 335, 150, 348, 190, 345, 215, 250, 210, 165, 208)),
        new Named("Island_Ledge", P(205, 278, 232, 268, 272, 270, 285, 295, 275, 325, 240, 332, 205, 325)),
        new Named("Island_Petals", P(205, 368, 240, 360, 300, 362, 330, 380, 335, 420, 315, 448, 260, 452, 205, 448)),
        new Named("Island_Lower", P(180, 552, 240, 550, 278, 568, 290, 600, 262, 616, 200, 614, 178, 580)),
    };

    /// <summary>Foreground cuts (Default layer, pivot at the ground point, Y-sorted against the player).</summary>
    public static readonly Occluder[] Occluders =
    {
        new Occluder("Occ_BigTree", P(1080, 0, 1600, 0, 1600, 300, 1565, 330, 1565, 432, 1370, 432, 1385, 300, 1330, 265,
            1200, 272, 1120, 265, 1080, 180), new Vector2(1470, 428), true,
            P(1394, 225, 1450, 225, 1470, 270, 1500, 320, 1525, 360, 1560, 400, 1565, 432, 1375, 432, 1405, 405, 1425, 370,
                1415, 320, 1404, 280)),
        new Occluder("Occ_TreeBottomLeft", P(0, 595, 200, 600, 300, 640, 350, 700, 355, 800, 345, 880, 240, 880, 160, 850, 0, 850),
            new Vector2(135, 818), true),
        new Occluder("Occ_TreeLeft", P(75, 370, 245, 370, 262, 420, 250, 470, 215, 490, 170, 505, 130, 505, 80, 470),
            new Vector2(152, 500), true),
        new Occluder("Occ_TopRightCliff", P(955, 95, 1060, 95, 1140, 105, 1172, 150, 1176, 200, 1162, 258, 1120, 274, 1050, 282,
            990, 278, 960, 252, 952, 200), new Vector2(1060, 280), false),
        new Occluder("Occ_BottomRim", P(0, 870, 545, 872, 750, 876, 752, 935, 1140, 935, 1150, 895, 1222, 890, 1228, 900,
            1350, 895, 1470, 868, 1671, 868, 1671, 941, 0, 941), new Vector2(835, 941), false),
        new Occluder("Occ_Lantern", P(1265, 322, 1324, 322, 1326, 432, 1264, 432), new Vector2(1294, 430), false),
        new Occluder("Occ_WaterfallTop", P(786, 0, 870, 0, 872, 140, 850, 150, 808, 150, 784, 140), new Vector2(828, 150), false),
    };

    /// <summary>Falling water (mask for the streak overlay; brightness inside).</summary>
    public static readonly Vector2[] WaterfallColumnMask = P(786, 0, 870, 0, 872, 130, 890, 150, 880, 165, 776, 165, 768, 150, 784, 130);

    /// <summary>Painted falling-water column (measured on a 3x crop): water x 790..867 from the image top down to the
    /// foam band (y ~125..170, x ~757..897); the falling water meets the lake at y ~162.</summary>
    public const float FallsLeft = 790f, FallsRight = 867f, FallsBaseY = 162f;
    /// <summary>Sort point of the animated waterfall: just south of Occ_WaterfallTop's ground point (y 150), so the
    /// animation draws over that painted cut, while the player (feet never north of y ~152 beside the column) stays in front.</summary>
    public const float FallsSortY = 150.5f;

    /// <summary>Light shaft from the top-left opening.</summary>
    public static readonly Vector2[] LightShafts = P(322, 16, 472, 16, 625, 400, 540, 425);

    // Anchors (source px).
    public static readonly Vector2 EntrancePortal = new Vector2(1085, 900);   // bottom-centre steps (x 1030-1135, y 815-941)
    public static readonly Vector2 EntranceSpawn = new Vector2(1085, 824);    // top of the steps, 1.58 u north of the portal
    public static readonly Vector2 LanternPos = new Vector2(1295, 370);       // lantern light box
    public static readonly Vector2 WaterfallBase = new Vector2(828, 150);     // foam line under the column
    public static readonly Vector2 ShrineKeeper = new Vector2(1352, 400);     // east of the lantern (the strip west/south of it is too narrow)
    public static readonly Vector2 LightRaysPos = new Vector2(430, 140);

    // Named check points (source px) used by the play-mode verification.
    public static readonly Vector2 LakeCentre = new Vector2(700, 450);
    public static readonly Vector2 FarShore = new Vector2(320, 120);          // top-left water under the light shaft
    public static readonly Vector2 PlateauTop = new Vector2(1610, 400);
    public static readonly Vector2 LanternFront = new Vector2(1294, 448);    // the painted strip south of the lantern is ~37 px
}
#endif

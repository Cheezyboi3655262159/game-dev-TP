using UnityEngine;

/// <summary>Scenery silhouettes traced in pixels on the 1670 by 941 Level 1 artwork.</summary>
internal static class JunglePlacementScenery
{
    private static readonly Vector2[][] PermanentObstacles =
    {
        // Temple and foliage in the upper left.
        Polygon(0,0, 436,0, 441,15, 496,11, 527,53, 516,91, 475,102, 465,137,
            442,150, 460,188, 436,213, 400,230, 351,222, 320,211, 199,218,
            168,212, 145,200, 111,211, 74,213, 44,231, 0,235),

        // Broad flower bed near the top center.
        Polygon(828,66, 844,31, 867,0, 1108,0, 1131,34, 1109,73, 1150,84,
            1182,104, 1177,126, 1148,148, 1094,139, 1072,164, 1010,159, 979,143,
            944,130, 923,106, 883,114, 848,98),

        // Upper right forest, waterfall, and rocks around the upper river.
        Polygon(1158,45, 1184,19, 1226,11, 1254,26, 1282,21, 1302,0, 1670,0,
            1670,316, 1629,318, 1611,333, 1568,358, 1513,353, 1471,354, 1435,377,
            1344,383, 1298,359, 1310,342, 1266,338, 1241,321, 1244,285, 1280,263,
            1319,247, 1333,225, 1311,206, 1303,184, 1263,187, 1227,167, 1216,137,
            1241,106, 1253,92, 1221,103, 1187,86, 1162,77),

        // Bridge deck and both sets of posts.
        Polygon(1286,370, 1291,353, 1308,350, 1318,362, 1443,362, 1450,351,
            1467,353, 1476,366, 1475,491, 1461,499, 1444,488, 1318,488,
            1304,499, 1287,491),

        // West wall of trees, bushes, flowers, and rocks.
        Polygon(0,343, 50,349, 65,365, 116,361, 138,380, 146,416, 164,444,
            156,469, 182,487, 205,505, 210,534, 234,547, 261,576, 268,619,
            258,648, 231,668, 218,685, 245,704, 252,732, 229,754, 211,747,
            214,765, 190,780, 163,796, 150,824, 145,862, 122,868, 104,848,
            80,845, 66,831, 42,842, 0,844),

        // Upper plants, main rock, and thick vegetation on the inside of the bends.
        Polygon(700,517, 716,489, 735,473, 763,470, 771,451, 790,435, 796,413,
            830,405, 860,387, 850,359, 857,326, 875,309, 901,300, 937,304,
            957,324, 969,348, 958,376, 983,390, 1011,405, 1022,432, 1008,463,
            995,490, 978,519, 948,551, 911,572, 860,593, 833,590, 813,568,
            769,563, 735,551, 707,550),

        // Lower river, lily pads, and the rocks and bushes on its banks.
        Polygon(804,561, 834,538, 875,512, 926,506, 966,472, 1007,462, 1040,443,
            1073,432, 1125,455, 1178,464, 1229,467, 1282,463, 1292,487,
            1266,496, 1294,509, 1313,529, 1310,552, 1286,562, 1260,555,
            1240,539, 1216,549, 1191,559, 1174,579, 1194,583, 1211,608,
            1210,635, 1190,647, 1157,643, 1131,665, 1090,668, 1057,672,
            1005,676, 953,668, 911,654, 873,632, 844,609, 821,589),

        // East edge foliage and the lower right ruins.
        Polygon(1670,296, 1670,941, 1262,941, 1255,909, 1264,880, 1280,855,
            1306,837, 1324,823, 1330,792, 1351,780, 1372,795, 1371,818,
            1410,806, 1490,804, 1533,775, 1578,746, 1582,708, 1604,678,
            1618,653, 1615,623, 1636,584, 1626,556, 1642,530, 1631,506,
            1633,468, 1615,438, 1612,400, 1586,379, 1580,359, 1598,338,
            1624,332, 1641,310),

        // Plants along the bottom edge, plus isolated bushes that remain.
        Polygon(0,884, 67,887, 114,889, 161,887, 211,892, 263,894,
            279,907, 298,941, 0,941),
        Polygon(508,880, 516,863, 538,839, 578,840, 602,860, 611,881,
            598,910, 574,922, 548,921, 525,905),
        Polygon(707,909, 718,889, 724,872, 748,849, 755,824, 768,800, 790,774, 811,782,
            835,795, 860,779, 895,779, 919,795, 953,784, 982,798, 1002,786,
            1038,793, 1062,781, 1081,800, 1089,824, 1117,823, 1136,829,
            1160,829, 1175,851, 1199,883, 1208,911, 1187,941, 715,941)
    };

    private static readonly Vector2[][] OriginalClearingPlants =
    {
        Polygon(609,94, 626,63, 650,47, 673,29, 694,48, 721,47, 753,60,
            770,94, 756,131, 724,149, 694,165, 658,163, 624,140),
        Polygon(239,443, 248,426, 261,410, 293,409, 310,421, 326,440,
            321,459, 303,477, 274,480, 246,466),
        Polygon(687,744, 699,717, 716,702, 726,691, 751,707, 773,700,
            790,719, 807,743, 795,771, 766,790, 732,794, 707,779),
        Polygon(636,889, 642,867, 661,849, 675,834, 700,828, 722,842,
            748,849, 763,874, 759,904, 720,925, 670,921, 647,910),
        Polygon(1333,605, 1350,575, 1374,567, 1390,540, 1415,535, 1434,546,
            1459,534, 1484,553, 1499,588, 1494,623, 1473,650, 1438,664,
            1392,665, 1359,646)
    };

    public static bool IsBlocked(Vector2 artworkPixel, bool hasClearedBushes)
    {
        return Contains(PermanentObstacles, artworkPixel) ||
            (!hasClearedBushes && Contains(OriginalClearingPlants, artworkPixel));
    }

    private static bool Contains(Vector2[][] polygons, Vector2 point)
    {
        foreach (Vector2[] polygon in polygons)
        {
            bool inside = false;
            for (int i = 0, j = polygon.Length - 1; i < polygon.Length; j = i++)
            {
                Vector2 a = polygon[i];
                Vector2 b = polygon[j];
                if ((a.y > point.y) == (b.y > point.y)) continue;

                float crossing = a.x + (b.x - a.x) * (point.y - a.y) / (b.y - a.y);
                if (point.x < crossing) inside = !inside;
            }
            if (inside) return true;
        }
        return false;
    }

    private static Vector2[] Polygon(params int[] coordinates)
    {
        var vertices = new Vector2[coordinates.Length / 2];
        for (int i = 0; i < vertices.Length; i++)
            vertices[i] = new Vector2(coordinates[i * 2], coordinates[i * 2 + 1]);

        return vertices;
    }
}

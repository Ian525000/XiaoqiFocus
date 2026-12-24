using System;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Xiaoqi
{
    // The original sprite is drawn on a 48 by 48 grid. Rasterize at 3x for fractional DPI.
    public static class Kitty
    {
        private const int Frames = 8;
        private const int Outfits = 14;
        private static readonly ImageSource[,,,] cache = new ImageSource[6, Outfits, 2, Frames];

        public static ImageSource Draw(int pose, int accessory, bool blink)
        {
            return Draw(pose, accessory, blink, 0);
        }

        public static ImageSource Draw(int pose, int accessory, bool blink, int motion)
        {
            int p = pose < 0 || pose > 5 ? 0 : pose;
            int a = accessory < 0 || accessory >= Outfits ? 0 : accessory;
            int b = blink && p != 2 ? 1 : 0;
            // Quarter-second ticks. One cycle takes four seconds, or six during a nap.
            int frame = Math.Max(0, motion) / (p == 2 ? 3 : 2) % Frames;
            lock (cache)
            {
                if (cache[p, a, b, frame] == null)
                    cache[p, a, b, frame] = new Sprite().Render(p, a, b != 0, frame);
                return cache[p, a, b, frame];
            }
        }

        private sealed class Sprite
        {
            // Offsets in sprite pixels. The lower tail stays anchored to the body.
            private static readonly int[] TailTip = { 0, -1, -2, -2, -1, 0, 1, 1 };
            private static readonly int[] TailBend = { 0, -1, -1, -1, 0, 0, 0, 1 };
            private static readonly int[] SmallZ = { 0, -1, -1, 0, 0, 1, 1, 0 };
            private static readonly int[] LargeZ = { 0, 0, -1, -1, 0, 0, 1, 1 };
            const int Zoom = 3;
            const int Size = Zoom * 48;
            private readonly uint[] pixels = new uint[Size * Size];

            // Each non-dot letter denotes one swatch. Transparent dots leave lower layers unchanged.
            private static uint Ink(char key)
            {
                switch (key)
                {
                    case '#': return 0xff533931;
                    case 'b': return 0xff966049;
                    case 'W': return 0xfffff6e1;
                    case 'w': return 0xffffdda1;
                    case 'a': return 0xffebaf74;
                    case 'O': return 0xffffad5c;
                    case 'o': return 0xffec803a;
                    case 'y': return 0xfff69c3f;
                    case 'p': return 0xffff9d91;
                    case 'P': return 0xffffb0b1;
                    case 'R': return 0xffff7480;
                    case 'r': return 0xffcf485c;
                    case '*': return 0xffffffff;
                    case 'E': return 0xff432e2b;
                    case 'M': return 0xff8bc5a7;
                    case 'm': return 0xff579782;
                    case 'H': return 0xffd9f2c9;
                    case 'L': return 0xff97db58;
                    case 'l': return 0xff62b859;
                    case 'g': return 0xff376047;
                    case 'd': return 0xff975224;
                    case 'Y': return 0xffffd259;
                    case 'T': return 0xfffff3a1;
                    case 'B': return 0xff343458;
                    case 'N': return 0xff4963a5;
                    case 'U': return 0xff799bea;
                    case 'D': return 0xff934150;
                    case 't': return 0xffacd7dc;
                    case 'C': return 0xff21595e;
                    case 'c': return 0xff44bcb2;
                    case 'k': return 0xffb4f9e0;
                    case 'V': return 0xff6a4c9d;
                    case 'v': return 0xff9973cf;
                    case 'i': return 0xffd9c1ff;
                    case 's': return 0x205f3920;
                    default: return 0;
                }
            }

            private void Tile(int x, int y, params string[] rows)
            {
                for (int v = 0; v < rows.Length; v++)
                    for (int u = 0; u < rows[v].Length; u++)
                    {
                        uint c = Ink(rows[v][u]);
                        if (c == 0) continue;
                        for (int j = 0; j < Zoom; j++)
                        {
                            int i = ((y + v) * Zoom + j) * Size + (x + u) * Zoom;
                            for (int k = 0; k < Zoom; k++)
                                pixels[i + k] = c;
                        }
                    }
            }

            internal ImageSource Render(int pose, int accessory, bool blink, int frame)
            {
                bool nap = pose == 2, happy = pose == 3;
                int dy = nap ? 10 : 0;
                Tile(5, 42,
                    "....ssssssssssssssssssssssssssssss....",
                    ".ssssssssssssssssssssssssssssssssssss.",
                    "ssssssssssssssssssssssssssssssssssssss",
                    "..ssssssssssssssssssssssssssssssssss..",
                    ".......ssssssssssssssssssssssss.......");
                int tailY = nap ? 28 : 26;
                Tile(30 + TailTip[frame], tailY,
                    "..........#####..",
                    ".........##OOO##.",
                    "........##OwwwO##",
                    "........##oOOOo##",
                    "........##ooooo##");
                Tile(30 + TailBend[frame], tailY + 5,
                    ".........##OOOo##",
                    ".........##OOOo##",
                    ".........##OOOo##",
                    ".........##oooO##");
                Tile(30, tailY + 9,
                    "........##oOOoo##",
                    ".......##oOOOO##.",
                    ".....###ooOOOo##.",
                    ".####OOOoOOOo##..",
                    "#OOOOOOOoOOo##...",
                    "#oooooooOo###....",
                    ".#########.......");
                if (!nap)
                    Tile(8, 30,
                        "....###################....",
                        "...##OOOowaaaaaaawwwww##...",
                        "...##OOOowwwwwwwwwwwww##...",
                        "..##oooowwwwwwwwwwwwwww##..",
                        "..##WwwWWWWWWWWWWWWWWWW##..",
                        "..##WWWWWWWWWWWWWWWWWWW##..",
                        ".##WWWwWWWWWWWWWWWWWwWWW##.",
                        ".##WWwaWWWWWWWWWWWWWawWW##.",
                        "##WWwaWWWWWaWWWaWWWWWawWW##",
                        "##WWwaWWWWWaWWWaWWWWWawWW##",
                        "##WWwaWWWWWaWWWaWWWWWawWW##",
                        "##wwwawWWWwaWWWawWWWwawww##",
                        ".####awwWWwaWWwawWWwwa####.",
                        "....##wwwwwaaaaawwwww##....",
                        ".....########.########.....");
                else
                    Tile(11, 39, "##wwwwwwwwwwwwwwwwwwww##", "##wwwwwwwwwwwwwwwwwwww##", "###aaaaaaaaaaaaaaaaaa###", "..####################..");
                Tile(4, 5 + dy,
                    "...####.....................####...",
                    "..######...................######..",
                    "..##WWW##.................##oOO##..",
                    "..##WWWW##...#########...##oOOO##..",
                    "..##WwWWW#################oOOoO##..",
                    "..##WaawWW####wwwwwoo####OoaaOO##..",
                    "..##WappawWWWWWWWWWWwoOOOappaoO##..",
                    "..##WapppawWWWWWWWWWwoOOapppaoO##..",
                    "..##WappppwWWWWWWWWWWoOOppppaoO##..",
                    "..##WappywWWWWWWWWWWWwOOOyppaoO##..",
                    ".##WWwywWWWWWWWWWWWWWWoOOOOOooOo##.",
                    ".##WWWWWWWWWWWWWWWWWWWWooOOOoOOo##.",
                    ".##WWWWWWWWWWWWWWWWWWWWWooooOOOo##.",
                    "##WWWWWWWWWWWWWWWWWWWWWWWWooooOOo##",
                    "##WWWWWWWWWWWWWWWWWWWWWWWWWWWoooO##",
                    "##WWWWWWWWWWWWWWWWWWWWWWWWWWWWWWw##",
                    "##WWWWWWWWWWWWWWWWWWWWWWWWWWWWWWw##",
                    "##WWWWWWWWWWWWWWWWWWWWWWWWWWWWWWw##",
                    "##WWWWWWWWWWWWWWWWWWWWWWWWWWWWWWw##",
                    "##wWWWWWWWWWWWWWWWWWWWWWWWWWWWWww##",
                    ".##wWWWWWWWWWWWWWWWWWWWWWWWWWWww##.",
                    ".##wwWWWWWWWWWWWWWWWWWWWWWWWWWww##.",
                    "..##wwwWWWWWWWWWWWWWWWWWWWWWwwa##..",
                    "...###wwwWWWWWWWWWWWWWWWWWwww###...",
                    ".....###wwwwwwwwwwwwwwwwwww###.....",
                    ".......####aaaaaaaaaaaaa####.......",
                    "..........###############..........");
                Tile(1, 22 + dy, "bbb", "...bb", ".....", "..bbb", "bb");
                Tile(37, 22 + dy, "..bbb", "bb", ".....", "bbb", "...bb");
                Tile(8, 24 + dy, ".pppp.", "pppppp", ".pppp.");
                Tile(29, 24 + dy, ".pppp.", "pppppp", ".pppp.");
                if (nap || blink)
                {
                    Tile(11, 21 + dy, "E...E", "EEEEE", ".EEE.");
                    Tile(27, 21 + dy, "E...E", "EEEEE", ".EEE.");
                }
                else if (happy)
                {
                    Tile(11, 20, ".EEE.", "EEEEE", "E...E");
                    Tile(27, 20, ".EEE.", "EEEEE", "E...E");
                }
                else
                {
                    int eye = pose == 1 ? 21 : 20;
                    Tile(12, eye, "EEE", "*EE", "EEE", "EEE");
                    Tile(28, eye, "EEE", "*EE", "EEE", "EEE");
                }

                if (happy)
                    Tile(18, 23, "E..E..E", ".EEEEE.", ".ERRRE.", "..EPE..", "...E...");
                else
                    Tile(18, 23 + dy, "..bbb..", "E..E..E", ".EE.EE.");

                if (nap)
                {
                    Tile(7, 38, "..#####..", ".##WWW##.", "##WWWWW##", "##WWWWW##", ".#aWaWw#.", "..#####..");
                    Tile(27, 38, "..#####..", ".##WWW##.", "##WWWWW##", "##WWWWW##", ".#aWaWw#.", "..#####..");
                    Tile(36, 9 + SmallZ[frame], ".mmmmm", "....mm", "...mm.", "..mm..", ".mmmmm");
                    Tile(41, 1 + LargeZ[frame], "mmmmmm", "....mm", "...mm.", "..mm..", ".mm...", "mmmmmm");
                }
                else if (pose == 1)
                    Tile(6, 29,
                        "..###########################..",
                        ".##MMMMMMMMMMMMMMMMMMMMMMMMM##.",
                        ".##MHHHHHHHHHHHHHHHHHHHHHHHM##.",
                        ".##MMMMMMMMMMMMMMMMMMMMMMMMM##.",
                        ".##MMMMMMMMMWWMMWWMMMMMMMMMM##.",
                        ".##MMMMMMMMWWWWWWWWMMMMMMMMM##.",
                        ".##MMMMMMMMWWWWWWWWMMMMMMMMM##.",
                        ".##MMMMMMMMMWWWWWWMMMMMMMMMM##.",
                        ".##MMMMMMMMMMWWWWMMMMMMMMMMM##.",
                        ".##MMMMMMMMMMMWWMMMMMMMMMMMM##.",
                        ".##MMMMMMMMMMMMMMMMMMMMMMMMM##.",
                        ".##mmmmmmmmmmmmmmmmmmmmmmmmm##.",
                        "###############################",
                        "#MHHHHHHHHHHmmmmmmmHHHHHHHHHHM#",
                        "##MMMMMMMMMMMMMMMMMMMMMMMMMMM##",
                        ".#############################.");
                else
                {
                    Tile(14, 31, "ggggggggggggggg", ".mmmmdddddmmmm.", "....dYTTYYd....", "....dYYYYyd....", ".....ddddd.....");
                    if (happy)
                    {
                        Tile(1, 26,
                            "...#####...",
                            "..##WWW##..",
                            ".##WWWWW##.",
                            ".#WpWpWpW##",
                            ".#WWWWWWWW#",
                            ".##WppppWW#",
                            "..##WppWWW#",
                            "...##WWWWW#",
                            "....##wwWW#",
                            ".....##wwW#",
                            "......###..");
                        Tile(31, 26,
                            "...#####...",
                            "..##WWW##..",
                            ".##WWWWW##.",
                            "##WpWpWpW#.",
                            "#WWWWWWWW#.",
                            "#WWppppW##.",
                            "#WWWppW##..",
                            "#WWWWW##...",
                            "#WWww##....",
                            "#Www##.....",
                            "..###......");
                        Tile(0, 9, "..y..", ".yYy.", "yYTYy", ".yYy.", "..y..");
                        Tile(38, 6, "...y...", "..yYy..", ".yYYYy.", "yYYTYYy", ".yYYYy.", "..yYy..", "...y...");
                        Tile(42, 17, ".Y.", "YTY", ".Y.");
                        Tile(1, 3, ".R.", ".R.");
                    }
                }

                if(pose==1 && (accessory==4 || accessory==6 || accessory==7))
                {
                    // The laptop hides the collar and gets a matching enamel pin.
                    if(accessory==4)
                        Tile(29,36, "R..R","RRRR",".RR.");
                    else
                        Tile(28,35,"..Y..",".YTY.","YT*TY",".YTY.","..Y..");
                }
                else if(accessory==4 || accessory==6 || accessory==7)
                {
                    // A scarf at the neck, or a star-embroidered mantle.
                    if(accessory==4)
                    {
                        if(!nap && pose!=1)
                            Tile(9,34,"..DDDDrD.","..DrRRrD.",".DrPPRrD.",".DrRRrD..","DrPPRrD..","DrRRrD...","DrrrD....",".D.D.....");
                        Tile(11,nap?39:30,
                            "DDDDDDDDDDDDDDDDDDDDD",
                            "DrRRRPPPPPPPPPRRRRrrD",
                            ".DrrRRRRRRRRRRRrrrrD.",
                            "..DDrrrrrrrrrrrrDDD..",
                            "....DDDDDDDDDDDD.....");
                    }
                    else
                    {
                        if(!nap && pose!=1)
                            Tile(6,32,
                            ".....BBUUUUNNNNNNNNNUUUUBB.....",
                            "....BUUUUNUUNNNNNNNUUNUUUUB....",
                            "...BUNNNUNNNUNNNNNUNNNUNNNUB...",
                            "..BUNYNNNNNNNBNNNBNNNNNNNYNUB..",
                            "..BNTYTNNNNNB.....BNNNNNTYTNB..",
                            ".BNNNYNNNNNB.......BNNNNNYNNNB.",
                            ".BNNNNNNUNB.........BNUNNNNNNB.",
                            "BYNNUNNNYB...........BYNNNUNNYB",
                            "BYYYYYYYB.............BYYYYYYYB",
                            ".BBBBBBB...............BBBBBBB.");
                        Tile(10,nap?39:30,
                            "BBBNBBBBBBBBBBBBBBBNBBB",
                            "BUUUUNNNNNNYNNNNNNUUUUB",
                            ".BNNNUNNNNYTYNNUUNNNNB.",
                            "..BBBBBNNYT*TYNNBBBBB..",
                            ".......BBBYTYBBB.......",
                            "..........BYB..........",
                            "...........B...........");
                    }
                }
                if(pose==4)
                {
                    Tile(9,32,
                       "ddddddddddddddddddddddddd",
                       "dWWWWWWWWWWWWWWWWWWWWWWTd",
                       "dWaWWWWWWWWWWWWWWWWWWwaad",
                       "dWWaaWWWWWWWWWWWWWWaaWWTd",
                       "dWaWWaaWWWppWWppWWaWWWaTd",
                       "dWWaaWWaaPRRppRRPWWWaWWTd",
                       "dWWWWaaWWPRRRRRRPWWaWWWTd",
                       "dWWWWWWaWWPRRRRPWWaWWWWTd",
                       "dWWWWaaWWWWPRRPWWWWaaWWTd",
                       "dWWaaWWWWWWWppWWWWWWWaaTd",
                       "daaWWWWWWWWWWWWWWWWWWWWad",
                       "dTTTTTTTTTTTTTTTTTTTTTTTd",
                       "ddddddddddddddddddddddddd");
                    Tile(6,33,"..#####..",".##WWW##.","##WWWWW##","##WWWWW##",".#aWaWw#.","..#####..");
                    Tile(29,33,"..#####..",".##WWW##.","##WWWWW##","##WWWWW##",".#aWaWw#.","..#####..");
                }
                if(pose==5)
                {
                    Tile(0,29,
                        "..####.........", ".##WWW###......", "##WWWWWW###....",
                        "#WpWpWpWWW##...", "#WWWWWWWWWW##..", "#WWpppWWWWWW##.",
                        ".#WppppWWWWWW#.", "..##WWWwwWWWw#.", "....####aawwa#.", "........#####..");
                    Tile(28,29,
                        ".........####..", "......###WWW##.", "....###WWWWWW##",
                        "...##WWWpWpWpW#", "..##WWWWWWWWWW#", ".##WWWWWWpppWW#",
                        ".#WWWWWWppppW#.", ".#wWWWwwWWW##..", ".#awwaa####....", "..#####........");
                    Tile(1,9,".R..R.","RPRRPR","RRRRRR",".RRRR.","..RR..");
                }
                if (accessory == 1)
                    Tile(14, 1 + dy,
                        "..........ggggg.",
                        ".........gHHLLLg",
                        ".ggggg..gHLLLLgg",
                        "gHLLLLg.gLLLlgg.",
                        "ggLLLLLggllgg...",
                        "..gglllgggg.....",
                        "....ggggg.......",
                        "......ggg.......",
                        ".......gg.......");
                if (accessory == 2)
                    Tile(14, 2 + dy,
                        "..###.....###..",
                        ".#rRP##.##PRr#.",
                        "#rRwwRR#RRwwRr#",
                        "#rRPR#####RPRr#",
                        "#rRR#PPPRR#RRr#",
                        "#rRr#RRRRr#rRr#",
                        "#rRRr#####rRRr#",
                        "#rRrr##.##rrRr#",
                        ".####.....####.");
                if(accessory==5)
                {
                    Tile(7,17+dy,
                        "....BBBBB...........BBBBB....",
                        "...Btt...B.........Btt...B...",
                        "..Bt..*...B.......Bt..*...B..",
                        "BBBt.*....B.......Bt.*....BBB",
                        "..B.......BBBBBBBBB.......B..",
                        "..B.......B.......B.......B..",
                        "..B.......B.......B.......B..",
                        "...B.....B.........B.....B...",
                        "....BBBBB...........BBBBB....");
                }
                if (accessory == 3 || accessory==7)
                    Tile(14, dy,
                        ".......d.......",
                        "......dYd......",
                        "d....dYTYd....d",
                        "dYd..dYTYd..dYd",
                        "dYYddYTTTYddYYd",
                        ".dYYYYYYYYYYYd.",
                        ".dYTYTYRYTYTYd.",
                        ".dyyyyyyyyyyyd.",
                        ".dYYYYYYYYYYYd.",
                        "..ddddddddddd..");
                if(accessory==8)
                {
                    // Three daisies, linked by a garland. The lower ends follow both ears.
                    Tile(6,8+dy,
                        ".......ggggggggggggggg.........",
                        "gg...ggllLHHHLLLLLHLLllgg....gg",
                        "gHgggllLHLlllgggggllLHHLlggggHg",
                        ".glLlLlgggggg.....gggggllLLHlg.",
                        "..glllgg...............gglllg..",
                        "..gggg...................gggg..");
                    Blossom(10,7+dy);
                    Blossom(24,7+dy);
                    Blossom(17,4+dy);
                }
                if(accessory==9)
                {
                    Tile(3,1+dy,
                        ".............CCCCCCCCCCC.............",
                        "..........CCCkkkkkkkkkkkCCC..........",
                        ".......CCCkkkccccccccccckkkCCC.......",
                        "......CkkccccCCCCCCCCCCCcccckkC......",
                        ".....CkcccCCC...........CCCccckC.....",
                        "....CkccCC.................CCcckC....",
                        "...CkccC.....................CcckC...",
                        "...CccC.......................CccC...",
                        "..CkcC.........................CckC..",
                        "..CccC.........................CccC..",
                        ".CkcC...........................CckC.",
                        ".CccC...........................CccC.",
                        ".CkcC...........................CckC.",
                        ".CccC...........................CccC.",
                        ".CcC.............................CcC.",
                        ".CcC.............................CcC.");
                    Tile(1,16+dy,
                        "..CCCCC...........................CCCCC..",
                        ".CkkkccC.........................CcckkkC.",
                        "CkccccCcC.......................CcCcccckC",
                        "CkccccCcC.......................CcCcccckC",
                        "CkcTccCcC.......................CcCccTckC",
                        "CcTTTcCcC.......................CcCcTTTcC",
                        "CccTccCcC.......................CcCccTccC",
                        "CcccccCcC.......................CcCcccccC",
                        "CcccccCcC.......................CcCcccccC",
                        ".CccccCC.........................CCccccC.",
                        "..CCCCC...........................CCCCC..");
                }
                if(accessory==12)
                {
                    Tile(9,dy,
                        "...........BBBBBBBBB........",
                        "........BBBiiivvvvvvBBB.....",
                        "......BBiivvvvvvvvvvVVVBB...",
                        ".....BivvvvvvvvYvvvVVVVVVB..",
                        "....BivvvTTvvvYTYvVVVBVVVVB.",
                        "...BivvvTTvvvvvYvVVVBBBBVVB.",
                        "..BivvvvTTvvvvvvVVVVVB..BVB.",
                        "..BvvvvvvTTTTvvvVVVVVVB..BB.",
                        ".BvYvvvvvvvvvvvVVVVYVVB.....",
                        ".BBBBBBBBBBBBBBBBBBBBBBB....",
                        "B*iiiiiiiiiiiiiiiiiiiii*B...",
                        "Bi*iiiiiiiiiiiiiiiiiii*iB...",
                        ".BBBBBBBBBBBBBBBBBBBBBBB....");
                    Tile(31,7+dy,"..BBB..",".B*iiB.","B***iiB","B**iiiB","BiiiiVB",".BiiVB.","..BBB..");
                }
                if(accessory==13)
                {
                    Tile(5,dy,
                        "..............#####..............",
                        "...........###NNNNN###...........",
                        "........###NNNNNNNNNNN###........",
                        ".....###NNNNNNNNNNNNNNNNN###.....",
                        "..###NNNNNNNNNNdYdNNNNNNNNN###..",
                        "##NNNNNNNNNNNNdYTYdNNNNNNNNNNNN##",
                        ".###BBBBBBBBBBBddYYYYYYYYYYYBB##.",
                        "....###BBBBBBBBBBBBBBBBBBBBd##...",
                        ".......####################d.....",
                        ".......#BBBBBBBBBBBBBBBBB#.Y.....",
                        ".......#NNNNNNNNNNNNNNNNN#.Y.....",
                        ".......###################.Y.....");
                    Tile(30,11+dy, "..d..",".dYd.","dYTYd","dYTYd","dYTYd","ddddd");
                    if(!nap && pose!=1 && pose!=4)
                        Tile(15,31,"DDD.......DDD","DRRD.....DRRD","DRRrDDDDDrRRD","DrrrDPRPDrrrD","DRRrDDDDDrRRD","DRRD.....DRRD","DDD.......DDD");
                }
                BitmapSource source = BitmapSource.Create(Size, Size, 96 * Zoom, 96 * Zoom,
                    PixelFormats.Bgra32, null, pixels, Size * 4);
                source.Freeze();
                return source;
            }

            private void Blossom(int x,int y)
            {
                Tile(x,y,"...ggg...","..g***g..",".gg***gg.","g**dYd**g","g**YTY**g","g**dYd**g",".gg***gg.","..g***g..","...ggg...");
            }
        }
    }
}

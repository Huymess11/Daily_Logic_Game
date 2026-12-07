using System.Collections.Generic;
using System.Linq;
using DailyLogic.Core;

namespace DailyLogic.Games.Pixel
{
    /// <summary>Một bức tranh trong bộ sưu tập: hình vẽ tay 10×10 ('#' = ô tô) và màu hiện ra khi giải xong.</summary>
    public sealed class PixelPicture
    {
        public string Id { get; }
        public string Name { get; }
        public string Tint { get; }
        public string[] Rows { get; }

        public PixelPicture(string id, string name, string tint, params string[] rows)
        {
            Id = id;
            Name = name;
            Tint = tint;
            Rows = rows;
        }

        public int Size => Rows.Length;

        public PixelLevel ToLevel()
        {
            var solution = Rows.SelectMany(r => r.Select(ch => ch == '#')).ToArray();
            var level = PixelGenerator.Build(Size, 0, solution);
            level.Tint = Tint;
            return level;
        }
    }

    /// <summary>
    /// Bộ sưu tập tranh (tương ứng PictureQuest/Collection trong bản phân tích), vẽ riêng cho project này.
    /// Mỗi bức phải giải được hoàn toàn bằng suy luận từng hàng/cột: PixelPicturesTests kiểm tra điều đó.
    /// </summary>
    public static class PixelPictures
    {
        public static IReadOnlyList<PixelPicture> All => new[]
        {
            new PixelPicture("heart", Loc.T("Trái tim"), "E5484D",
                "..........",
                ".##....##.",
                "####..####",
                "##########",
                "##########",
                ".########.",
                "..######..",
                "...####...",
                "....##....",
                ".........."),
            new PixelPicture("house", Loc.T("Ngôi nhà"), "E0663A",
                "....##....",
                "...####...",
                "..######..",
                ".########.",
                "##########",
                ".########.",
                ".##.##.##.",
                ".##.##.##.",
                ".########.",
                ".###..###."),
            new PixelPicture("tree", Loc.T("Cái cây"), "2BA36B",
                "....##....",
                "...####...",
                "..######..",
                ".########.",
                "..######..",
                ".########.",
                "##########",
                "....##....",
                "....##....",
                "...####..."),
            new PixelPicture("cat", Loc.T("Chú mèo"), "C28A3A",
                ".#......#.",
                ".##....##.",
                ".########.",
                "##########",
                "##.####.##",
                "##########",
                "###.##.###",
                ".########.",
                "..######..",
                ".........."),
            new PixelPicture("mushroom", Loc.T("Cây nấm"), "D64545",
                "...####...",
                ".########.",
                "##..##..##",
                "##..##..##",
                "##########",
                "..######..",
                "...####...",
                "...####...",
                "...####...",
                "..######.."),
            new PixelPicture("boat", Loc.T("Thuyền buồm"), "3D5AFE",
                "....#.....",
                "....##....",
                "....###...",
                "....####..",
                "....#####.",
                "....#.....",
                "##########",
                ".########.",
                "..######..",
                ".........."),
            new PixelPicture("fish", Loc.T("Con cá"), "2E8FA8",
                "..........",
                "...###...#",
                ".######.##",
                "###.######",
                "##########",
                ".#########",
                "...###..##",
                ".........#",
                "..........",
                ".........."),
            new PixelPicture("umbrella", Loc.T("Chiếc ô"), "9B59B6",
                "....##....",
                "..######..",
                ".########.",
                "##########",
                "#.#.##.#.#",
                "....##....",
                "....##....",
                "....##....",
                ".#..##....",
                "..###....."),
        };
    }
}

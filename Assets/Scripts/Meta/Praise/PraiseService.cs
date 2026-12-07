using DailyLogic.Core;
using System;
using DailyLogic.Core.Storage;

namespace DailyLogic.Meta.Praise
{
    public enum PraiseContext
    {
        Blazing,
        NewRecord,
        Flawless,
        NoHints,
        LongStruggle,
        Normal,
    }

    public readonly struct Praise
    {
        public readonly PraiseContext Context;
        public readonly string Title;
        public readonly string Statement;

        public Praise(PraiseContext context, string title, string statement)
        {
            Context = context;
            Title = title;
            Statement = statement;
        }
    }

    [Serializable]
    public sealed class PraiseData
    {
        public int[] LastIndex = new int[6];
    }

    /// <summary>
    /// Lời khen theo ngữ cảnh ván chơi (tương ứng GamesPraiseService trong bản phân tích):
    /// chọn ngữ cảnh theo thời gian so với "thời gian chuẩn", kỷ lục, số gợi ý và hoàn tác,
    /// rồi xoay vòng câu chữ để không lặp lại câu vừa dùng.
    /// Bản gốc so với phân vị của người chơi khác (cần server); ở đây so với chính mình và thời gian chuẩn.
    /// </summary>
    public sealed class PraiseService
    {
        private const string StorageKey = "praise";

        // Thuộc tính để câu chữ theo ngôn ngữ hiện tại.
        private static string[][] Titles => new[]
        {
            new[] { Loc.T("Thần tốc!"), Loc.T("Nhanh như chớp!"), Loc.T("Không thể nhanh hơn!") },
            new[] { Loc.T("Kỷ lục mới!"), Loc.T("Vượt chính mình!") },
            new[] { Loc.T("Không tì vết!"), Loc.T("Hoàn hảo!") },
            new[] { Loc.T("Tự lực!"), Loc.T("Đầu óc sắc bén!") },
            new[] { Loc.T("Kiên trì!"), Loc.T("Không bỏ cuộc!") },
            new[] { Loc.T("Hoàn thành!"), Loc.T("Xong rồi!"), Loc.T("Làm tốt lắm!") },
        };

        private static string[][] Statements => new[]
        {
            new[] { Loc.T("Chưa tới một nửa thời gian chuẩn {par}."), Loc.T("Nhanh gấp đôi thời gian chuẩn {par}.") },
            new[] { Loc.T("Nhanh hơn kỷ lục cũ {best}."), Loc.T("Bỏ xa kỷ lục cũ {best}.") },
            new[] { Loc.T("Không gợi ý, không hoàn tác."), Loc.T("Mọi nước đi đều chắc chắn.") },
            new[] { Loc.T("Không cần một gợi ý nào."), Loc.T("Tự suy ra từ đầu tới cuối.") },
            new[] { Loc.T("Đề khó, nhưng bạn đã giải được."), Loc.T("Lâu hơn thường lệ, nhưng vẫn về đích.") },
            new[] { Loc.T("Thời gian chuẩn cho lưới này là {par}."), Loc.T("Mai lại có đề mới.") },
        };

        private readonly IStorage _storage;
        private readonly PraiseData _data;

        public PraiseService(IStorage storage)
        {
            _storage = storage;
            _data = storage.Load<PraiseData>(StorageKey);
            if (_data.LastIndex == null || _data.LastIndex.Length != Titles.Length) _data.LastIndex = new int[Titles.Length];
        }

        /// <summary>Thời gian chuẩn: khoảng 2,5 giây mỗi ô (lưới 8×8 = 2:40).</summary>
        public static float ParSeconds(int cells) => cells * 2.5f;

        public static PraiseContext Resolve(int cells, float seconds, float? previousBest, int hints, int undos)
        {
            var par = ParSeconds(cells);
            if (hints == 0 && seconds <= par * 0.5f) return PraiseContext.Blazing;
            if (previousBest.HasValue && seconds < previousBest.Value) return PraiseContext.NewRecord;
            if (hints == 0 && undos == 0) return PraiseContext.Flawless;
            if (hints == 0) return PraiseContext.NoHints;
            if (seconds > par * 2f) return PraiseContext.LongStruggle;
            return PraiseContext.Normal;
        }

        public Praise For(int cells, float seconds, float? previousBest, int hints, int undos)
        {
            var context = Resolve(cells, seconds, previousBest, hints, undos);
            var c = (int)context;
            // Xoay vòng: lần này dùng câu tiếp theo so với lần trước của cùng ngữ cảnh.
            var index = _data.LastIndex[c] = (_data.LastIndex[c] + 1) % 1000;
            _storage.Save(StorageKey, _data);

            var title = Titles[c][index % Titles[c].Length];
            var statement = Statements[c][index % Statements[c].Length]
                .Replace("{par}", Format(ParSeconds(cells)))
                .Replace("{best}", previousBest.HasValue ? Format(previousBest.Value) : "");
            return new Praise(context, title, statement);
        }

        private static string Format(float seconds) => TimeSpan.FromSeconds(Math.Round(seconds)).ToString(@"mm\:ss");
    }
}

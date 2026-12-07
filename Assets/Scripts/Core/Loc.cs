using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace DailyLogic.Core
{
    /// <summary>
    /// Đa ngôn ngữ kiểu gettext: câu tiếng Việt trong code chính là khóa.
    ///   Loc.T("Chơi")                         → "Play" khi ngôn ngữ là en
    ///   Loc.F("Đã giải trong {0}", time)      → "Solved in 01:23"
    /// Bảng dịch là file Resources/Localization/&lt;mã&gt;.txt, mỗi dòng "câu gốc|bản dịch" (dòng bắt đầu bằng # là chú thích).
    /// Câu chưa có bản dịch thì trả về chính câu gốc, nên không bao giờ hiện chuỗi rỗng.
    /// Dùng lớp tĩnh vì chữ cần ở khắp nơi, kể cả code C# thuần như bộ giải thích gợi ý.
    /// </summary>
    public static class Loc
    {
        public const string Vietnamese = "vi";
        public const string English = "en";

        private static Dictionary<string, string> _table = new();

        public static string Language { get; private set; } = Vietnamese;

        public static IReadOnlyList<string> Languages { get; } = new[] { Vietnamese, English };

        public static string NameOf(string language) => language == English ? "English" : "Tiếng Việt";

        public static void SetLanguage(string language)
        {
            Language = language == English ? English : Vietnamese;
            _table = Language == Vietnamese ? new Dictionary<string, string>() : LoadTable(Language);
        }

        /// <summary>Lời theo chủ đề của skin đang dùng: câu gốc → câu theo chủ đề (vẫn là tiếng Việt).</summary>
        private static Dictionary<string, string> _skin = new();

        /// <summary>Nạp bảng lời theo chủ đề (Resources/Localization/&lt;resource&gt;.txt); null = bỏ lời theo chủ đề.</summary>
        public static void SetSkinText(string resource) =>
            _skin = string.IsNullOrEmpty(resource) ? new Dictionary<string, string>() : LoadTable(resource);

        public static string T(string source)
        {
            if (source == null) return null;
            // Đổi sang lời theo chủ đề trước, rồi mới dịch: bản dịch của câu theo chủ đề nằm trong en.txt như mọi câu khác.
            if (_skin.TryGetValue(source, out var themed)) source = themed;
            return _table.TryGetValue(source, out var translated) ? translated : source;
        }

        public static string F(string format, params object[] args) => string.Format(T(format), args);

        public static bool HasTranslation(string source) => _table.ContainsKey(source);

        public static Dictionary<string, string> LoadTable(string language)
        {
            var table = new Dictionary<string, string>();
            var asset = Resources.Load<TextAsset>("Localization/" + language);
            if (asset == null) return table;
            foreach (var raw in asset.text.Split('\n'))
            {
                var line = raw.TrimEnd('\r');
                if (line.Length == 0 || line.StartsWith("#")) continue;
                var bar = line.IndexOf('|');
                if (bar <= 0) continue;
                var source = Unescape(line.Substring(0, bar));
                table[source] = KeepEdgeSpaces(source, Unescape(line.Substring(bar + 1)));
            }
            return table;
        }

        /// <summary>
        /// Nhiều câu là mảnh ghép ("Đã giải trong " + thời gian). Trình soạn thảo hay xóa khoảng trắng cuối dòng,
        /// nên bản dịch tự nhận lại khoảng trắng đầu/cuối của câu gốc.
        /// </summary>
        private static string KeepEdgeSpaces(string source, string translated)
        {
            if (translated.Length == 0) return translated;
            var lead = source.Length - source.TrimStart(' ').Length;
            var trail = source.Length - source.TrimEnd(' ').Length;
            return new string(' ', lead) + translated.Trim(' ') + new string(' ', trail);
        }

        /// <summary>Trong file dịch, xuống dòng viết là \n (giống trong code C#).</summary>
        public static string Unescape(string text)
        {
            if (text.IndexOf('\\') < 0) return text;
            var sb = new StringBuilder(text.Length);
            for (var i = 0; i < text.Length; i++)
            {
                if (text[i] == '\\' && i + 1 < text.Length)
                {
                    var next = text[++i];
                    sb.Append(next switch { 'n' => '\n', 't' => '\t', _ => next });
                }
                else sb.Append(text[i]);
            }
            return sb.ToString();
        }
    }
}

using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using DailyLogic.Core;
using DailyLogic.Core.Ui;
using NUnit.Framework;
using UnityEngine;

namespace DailyLogic.Tests
{
    /// <summary>
    /// Giữ cho bản dịch luôn đủ: test đọc thẳng mã nguồn, nên thêm câu mới mà quên dịch hay quên bọc Loc.T sẽ bị bắt ngay.
    /// </summary>
    public class LocalizationTests
    {
        private static readonly Regex Wrapped = new(@"Loc\.(?:T|F)\(\s*""((?:[^""\\]|\\.)*)""");
        private static readonly Regex Literal = new(@"\$?""((?:[^""\\]|\\.)*)""");
        private static readonly Regex Vietnamese = new(@"[À-ỹĐđ]");
        private static readonly Regex Placeholder = new(@"\{(\d+)(?::[^}]*)?\}");

        private static IEnumerable<string> SourceFiles() =>
            Directory.GetFiles(Path.Combine(Application.dataPath, "Scripts"), "*.cs", SearchOption.AllDirectories)
                .Where(f => Path.GetFileName(f) != "Loc.cs" && Path.GetFileName(f) != "AutoPlayDemo.cs"); // công cụ chơi thử chỉ dùng trong Editor, không cần dịch

        /// <summary>Khóa trong file .cs viết theo kiểu C# (\n, \"), giống hệt cách viết trong file dịch.</summary>
        private static HashSet<string> KeysInCode()
        {
            var keys = new HashSet<string>();
            foreach (var file in SourceFiles())
                foreach (Match m in Wrapped.Matches(File.ReadAllText(file)))
                    keys.Add(Loc.Unescape(m.Groups[1].Value));
            return keys;
        }

        [Test]
        public void Every_text_in_code_has_an_english_translation()
        {
            var english = Loc.LoadTable(Loc.English);
            var missing = KeysInCode().Where(k => !english.ContainsKey(k)).OrderBy(k => k).ToList();
            Assert.IsEmpty(missing, "Chưa dịch:\n" + string.Join("\n", missing));
        }

        [Test]
        public void No_vietnamese_text_is_left_unwrapped()
        {
            var problems = new List<string>();
            foreach (var file in SourceFiles())
            {
                var lines = File.ReadAllLines(file);
                for (var i = 0; i < lines.Length; i++)
                {
                    var line = lines[i];
                    var trimmed = line.TrimStart();
                    if (trimmed.StartsWith("//") || trimmed.StartsWith("*")) continue;
                    if (Regex.IsMatch(line, @"Debug\.Log|throw new|Assert\.")) continue;
                    var code = Regex.Replace(line, @"\s//[^""]*$", ""); // bỏ comment cuối dòng
                    foreach (Match m in Literal.Matches(code))
                    {
                        if (!Vietnamese.IsMatch(m.Groups[1].Value)) continue;
                        var before = code.Substring(0, m.Index).TrimEnd();
                        if (before.EndsWith("Loc.T(") || before.EndsWith("Loc.F(")) continue;
                        problems.Add($"{Path.GetFileName(file)}:{i + 1}: {m.Value}");
                    }
                }
            }
            Assert.IsEmpty(problems, "Chuỗi tiếng Việt chưa bọc Loc.T/Loc.F:\n" + string.Join("\n", problems));
        }

        [Test]
        public void Translations_keep_the_same_placeholders()
        {
            var bad = new List<string>();
            foreach (var (source, translated) in Loc.LoadTable(Loc.English))
            {
                var a = Placeholder.Matches(source).Select(m => m.Groups[1].Value).OrderBy(x => x);
                var b = Placeholder.Matches(translated).Select(m => m.Groups[1].Value).OrderBy(x => x);
                if (!a.SequenceEqual(b)) bad.Add($"{source} → {translated}");
                if (source.Contains("{par}") != translated.Contains("{par}") || source.Contains("{best}") != translated.Contains("{best}"))
                    bad.Add($"{source} → {translated}");
            }
            Assert.IsEmpty(bad, "Bản dịch lệch chỗ điền số:\n" + string.Join("\n", bad));
        }

        /// <summary>
        /// Lời theo chủ đề của mọi skin: câu gốc phải còn trong code, giữ nguyên chỗ điền số, có bản dịch tiếng Anh,
        /// và không dùng ký tự mà font của skin không có (ví dụ font viết tay không có mũi tên).
        /// </summary>
        [Test]
        public void Skin_text_matches_code_and_is_translated()
        {
            var keys = KeysInCode();
            var english = Loc.LoadTable(Loc.English);
            var problems = new List<string>();
            foreach (var style in UiStyles.All.Where(s => s.CopyResource != null))
            {
                var table = Loc.LoadTable(style.CopyResource);
                Assert.IsNotEmpty(table, style.Id + ": không đọc được " + style.CopyResource);
                foreach (var (source, themed) in table)
                {
                    if (!keys.Contains(source)) problems.Add($"{style.Id}: câu gốc không còn trong code: {source}");
                    if (!english.ContainsKey(themed)) problems.Add($"{style.Id}: chưa dịch câu theo chủ đề: {themed}");
                    var a = Placeholder.Matches(source).Select(m => m.Value).OrderBy(x => x);
                    var b = Placeholder.Matches(themed).Select(m => m.Value).OrderBy(x => x);
                    if (!a.SequenceEqual(b)) problems.Add($"{style.Id}: lệch chỗ điền số: {source} → {themed}");
                    if (style.FontResource != null && themed.Contains('→')) problems.Add($"{style.Id}: font không có mũi tên: {themed}");
                }
                // Câu gốc có mũi tên thì skin dùng font riêng phải viết lại (font viết tay không có ký tự này).
                if (style.FontResource != null)
                    foreach (var key in keys.Where(k => k.Contains('→') && !table.ContainsKey(k)))
                        problems.Add($"{style.Id}: cần viết lại câu có mũi tên: {key}");
            }
            Assert.IsEmpty(problems, string.Join("\n", problems));

            try
            {
                Loc.SetSkinText("skin_notebook");
                Assert.AreEqual("Nhắc bài", Loc.T("Gợi ý"), "tiếng Việt: dùng câu theo chủ đề");
                Loc.SetLanguage(Loc.English);
                Assert.AreEqual("Hint", Loc.T("Gợi ý"), "tiếng Anh: dịch câu theo chủ đề");
                Assert.AreEqual("Report card", Loc.T("Thống kê"));
                Assert.AreEqual("Working on it · ", Loc.T("Đang dở · "), "giữ khoảng trắng cuối");
            }
            finally
            {
                Loc.SetSkinText(null);
                Loc.SetLanguage(Loc.Vietnamese);
            }
        }

        [Test]
        public void Switching_language_changes_text_and_falls_back_to_vietnamese()
        {
            try
            {
                Loc.SetSkinText(null);
                Loc.SetLanguage(Loc.English);
                Assert.AreEqual("Play", Loc.T("Chơi"));
                Assert.AreEqual("3 challenges won", Loc.F("Đã thắng {0} thử thách", 3));
                Assert.AreEqual("1. Each row has exactly one star.\n", Loc.T("1. Mỗi hàng có đúng một ngôi sao.\n"));
                Assert.AreEqual("Câu chưa dịch", Loc.T("Câu chưa dịch"), "thiếu bản dịch thì giữ câu gốc");
                Assert.AreEqual("Solved in ", Loc.T("Đã giải trong "), "mảnh ghép giữ khoảng trắng cuối");
                Assert.AreEqual(" (locked)", Loc.T(" (khóa)"), "mảnh ghép giữ khoảng trắng đầu");

                Loc.SetLanguage(Loc.Vietnamese);
                Assert.AreEqual("Chơi", Loc.T("Chơi"));
            }
            finally
            {
                Loc.SetLanguage(Loc.Vietnamese);
            }
        }
    }
}

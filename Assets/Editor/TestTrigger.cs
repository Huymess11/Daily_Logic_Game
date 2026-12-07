using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace DailyLogic.EditorTools
{
    /// <summary>
    /// Chạy test ngay trong Editor đang mở (không cần tắt Unity để chạy batch): tạo file Logs/run_tests.trigger
    /// với nội dung "edit", "play" hoặc "all". Editor sẽ thoát Play mode nếu đang chơi, chạy test (người xem thấy
    /// PlayMode test chạy trong cửa sổ Game), rồi ghi kết quả vào Logs/inside_results.txt.
    /// Lệnh "autoplay" thì mở lại chế độ tự chơi thử (AutoPlayDemo).
    /// </summary>
    [InitializeOnLoad]
    public static class TestTrigger
    {
        private const string PendingKey = "DailyLogic.TestTrigger.Pending";
        private static double _next;

        static TestTrigger()
        {
            ScriptableObject.CreateInstance<TestRunnerApi>().RegisterCallbacks(new Callbacks());
            EditorApplication.update += Poll;
        }

        private static string LogsDir => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs"));

        private static void Poll()
        {
            if (EditorApplication.timeSinceStartup < _next) return;
            _next = EditorApplication.timeSinceStartup + 2;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;

            var trigger = Path.Combine(LogsDir, "run_tests.trigger");
            if (!File.Exists(trigger)) return;
            if (EditorApplication.isPlaying && SessionState.GetString(PendingKey, "") == "")
            {
                EditorApplication.isPlaying = false; // thoát Play mode trước, lần kiểm tra sau mới chạy
                return;
            }
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            var mode = File.ReadAllText(trigger).Trim().ToLowerInvariant();
            File.Delete(trigger);
            AssetDatabase.Refresh();
            if (EditorApplication.isCompiling) { File.WriteAllText(trigger, mode); return; } // chờ biên dịch xong rồi chạy

            if (mode == "autoplay")
            {
                DevLauncher.OpenAndAutoPlay();
                return;
            }
            Run(mode == "play" ? "play" : mode == "all" ? "edit+play" : "edit");
        }

        private static void Run(string pending)
        {
            SessionState.SetString(PendingKey, pending);
            var first = pending.StartsWith("play") ? TestMode.PlayMode : TestMode.EditMode;
            var results = Path.Combine(LogsDir, "inside_results.txt");
            if (pending == "play" && File.Exists(results)) File.AppendAllText(results, "running play\n");
            else File.WriteAllText(results, $"running {pending}\n");
            ScriptableObject.CreateInstance<TestRunnerApi>().Execute(new ExecutionSettings(new Filter { testMode = first }));
        }

        private sealed class Callbacks : ICallbacks
        {
            public void RunStarted(ITestAdaptor testsToRun) { }
            public void TestStarted(ITestAdaptor test) { }
            public void TestFinished(ITestResultAdaptor result) { }

            public void RunFinished(ITestResultAdaptor result)
            {
                var pending = SessionState.GetString(PendingKey, "");
                if (pending == "") return;
                var current = pending.StartsWith("play") ? "PLAY" : "EDIT";
                var sb = new StringBuilder();
                sb.AppendLine($"{current} total {result.PassCount + result.FailCount + result.SkipCount} passed {result.PassCount} failed {result.FailCount}");
                foreach (var fail in Leaves(result).Where(r => r.TestStatus == TestStatus.Failed))
                    sb.AppendLine($"FAIL {fail.Name}: {fail.Message}\n{fail.StackTrace}");
                File.AppendAllText(Path.Combine(LogsDir, "inside_results.txt"), sb.ToString());

                if (pending == "edit+play")
                {
                    Run("play");
                    return;
                }
                SessionState.SetString(PendingKey, "");
                File.AppendAllText(Path.Combine(LogsDir, "inside_results.txt"), "done\n");
            }

            private static System.Collections.Generic.IEnumerable<ITestResultAdaptor> Leaves(ITestResultAdaptor r)
            {
                if (!r.HasChildren) { yield return r; yield break; }
                foreach (var c in r.Children)
                    foreach (var leaf in Leaves(c)) yield return leaf;
            }
        }
    }
}

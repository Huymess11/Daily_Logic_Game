using DailyLogic.Core;
using System;
using UnityEngine;

namespace DailyLogic.Games
{
    /// <summary>
    /// Điều kiện thua của một ván, tách khỏi trò chơi (tương ứng LoseConditionModel trong bản phân tích).
    /// Cùng một trò có thể chơi không giới hạn, có hẹn giờ, hoặc có số mạng — trò chơi không cần biết.
    /// </summary>
    public interface ILoseCondition
    {
        /// <summary>Có hiển thị gì trên thanh trên không (đồng hồ đếm ngược, số mạng).</summary>
        bool IsActive { get; }

        /// <summary>Chữ hiển thị trên thanh trên, ví dụ "01:23" hoặc "Mạng 2/3".</summary>
        string HudText { get; }

        bool IsLost { get; }
        string LostTitle { get; }

        bool CanRevive { get; }
        string ReviveLabel { get; }

        event Action Changed;
        event Action Lost;

        /// <summary>Gọi mỗi frame khi ván đang chạy (đồng hồ chỉ trôi khi người chơi đang nhìn bàn).</summary>
        void Tick(float deltaTime);

        /// <summary>Cứu một lần: thêm giờ hoặc thêm mạng.</summary>
        void Revive();
    }

    /// <summary>Chơi tự do: không bao giờ thua.</summary>
    public sealed class NoLoseCondition : ILoseCondition
    {
        public bool IsActive => false;
        public string HudText => "";
        public bool IsLost => false;
        public string LostTitle => "";
        public bool CanRevive => false;
        public string ReviveLabel => "";
        public event Action Changed { add { } remove { } }
        public event Action Lost { add { } remove { } }
        public void Tick(float deltaTime) { }
        public void Revive() { }
    }

    /// <summary>Hẹn giờ: hết giờ là thua. Cứu được một lần, thêm 30 giây.</summary>
    public sealed class TimeLimitCondition : ILoseCondition
    {
        public const float ReviveSeconds = 30f;
        private float _remaining;
        private bool _revived;

        public TimeLimitCondition(float seconds) => _remaining = seconds;

        public float Remaining => _remaining;
        public bool IsActive => true;
        public string HudText => TimeSpan.FromSeconds(Mathf.Ceil(Mathf.Max(0, _remaining))).ToString(@"mm\:ss");
        public bool IsLost { get; private set; }
        public string LostTitle => Loc.T("Hết giờ!");
        public bool CanRevive => !_revived;
        public string ReviveLabel => Loc.F("Thêm {0:0} giây", ReviveSeconds);

        public event Action Changed;
        public event Action Lost;

        public void Tick(float deltaTime)
        {
            if (IsLost) return;
            _remaining -= deltaTime;
            Changed?.Invoke();
            if (_remaining > 0) return;
            _remaining = 0;
            IsLost = true;
            Lost?.Invoke();
        }

        public void Revive()
        {
            if (!CanRevive) return;
            _revived = true;
            _remaining = ReviveSeconds;
            IsLost = false;
            Changed?.Invoke();
        }

        /// <summary>Thời gian cho phép theo kích thước lưới: khoảng 3,75 giây mỗi ô (8×8 = 4 phút).</summary>
        public static float LimitFor(int size) => Mathf.Round(size * size * 3.75f / 5f) * 5f;
    }

    /// <summary>Một lượt Đua: nhiều đề nối nhau, đồng hồ và lượt cứu dùng chung cho cả lượt.</summary>
    public sealed class RaceRun
    {
        public int Goal { get; }
        public float SecondsPerLevel { get; }
        public int Solved { get; set; }
        public float Remaining { get; set; }
        public bool Revived { get; set; }

        /// <summary>Tổng thời gian đã chơi qua các đề.</summary>
        public float Elapsed { get; set; }

        public RaceRun(int goal, float secondsPerLevel)
        {
            Goal = goal;
            SecondsPerLevel = secondsPerLevel;
            Remaining = secondsPerLevel;
        }

        /// <summary>Xong một đề: cộng thời gian của đề kế tiếp vào đồng hồ.</summary>
        public void LevelSolved(float seconds)
        {
            Solved++;
            Elapsed += seconds;
            if (Solved < Goal) Remaining += SecondsPerLevel;
        }

        public bool IsComplete => Solved >= Goal;
    }

    /// <summary>Đồng hồ của thử thách Đua: đếm ngược trên RaceRun, hiện kèm số đề đã giải.</summary>
    public sealed class RaceCondition : ILoseCondition
    {
        private readonly RaceRun _run;
        private readonly float _reviveSeconds;

        public RaceCondition(RaceRun run, float reviveSeconds)
        {
            _run = run;
            _reviveSeconds = reviveSeconds;
        }

        public bool IsActive => true;
        public string HudText => TimeSpan.FromSeconds(Mathf.Ceil(Mathf.Max(0, _run.Remaining))).ToString(@"mm\:ss");
        public bool IsLost { get; private set; }
        public string LostTitle => Loc.T("Hết giờ!");
        public bool CanRevive => !_run.Revived;
        public string ReviveLabel => Loc.F("Thêm {0:0} giây", _reviveSeconds);

        public event Action Changed;
        public event Action Lost;

        public void Tick(float deltaTime)
        {
            if (IsLost) return;
            _run.Remaining -= deltaTime;
            Changed?.Invoke();
            if (_run.Remaining > 0) return;
            _run.Remaining = 0;
            IsLost = true;
            Lost?.Invoke();
        }

        public void Revive()
        {
            if (!CanRevive) return;
            _run.Revived = true;
            _run.Remaining = _reviveSeconds;
            IsLost = false;
            Changed?.Invoke();
        }
    }

    /// <summary>
    /// Ba mạng: bật chế độ nghiêm ngặt của bàn; mỗi nước đi phạm luật bị hủy và mất một mạng.
    /// Cứu được một lần, thêm 1 mạng.
    /// </summary>
    public sealed class LivesCondition : ILoseCondition, IDisposable
    {
        public const int StartLives = 3;
        private readonly IPuzzleBoard _board;
        private bool _revived;

        public LivesCondition(IPuzzleBoard board)
        {
            _board = board;
            _board.StrictMistakes = true;
            _board.MistakeMade += HandleMistake;
            Lives = StartLives;
        }

        public int Lives { get; private set; }
        public bool IsActive => true;
        public string HudText => Loc.F("Mạng {0}/{1}", Lives, StartLives);
        public bool IsLost => Lives <= 0;
        public string LostTitle => Loc.T("Hết mạng!");
        public bool CanRevive => !_revived;
        public string ReviveLabel => Loc.T("Thêm 1 mạng");

        public event Action Changed;
        public event Action Lost;

        public void Tick(float deltaTime) { }

        public void Revive()
        {
            if (!CanRevive) return;
            _revived = true;
            Lives = 1;
            Changed?.Invoke();
        }

        private void HandleMistake(int index)
        {
            if (IsLost) return;
            Lives--;
            Changed?.Invoke();
            if (IsLost) Lost?.Invoke();
        }

        public void Dispose() => _board.MistakeMade -= HandleMistake;
    }
}

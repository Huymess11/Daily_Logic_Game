using System;
using DailyLogic.Core.Storage;
using DailyLogic.Games;

namespace DailyLogic.Meta.Games
{
    [Serializable]
    public sealed class SavedSession
    {
        public int[] Cells;
        public float Elapsed;
        public int Hints;
        public int Undos;
    }

    /// <summary>
    /// Lưu ván đang chơi dở theo (trò, đề) — đề là một ngày hoặc một màn luyện tập —
    /// để thoát ra hoặc tắt app rồi vào lại vẫn chơi tiếp được. Lưu sau mỗi nước đi; xóa khi giải xong.
    /// </summary>
    public sealed class SessionSaveService
    {
        private readonly IStorage _storage;

        public SessionSaveService(IStorage storage) => _storage = storage;

        public bool Has(string gameId, LevelRequest request) => _storage.Exists(Key(gameId, request));

        public bool TryLoad(string gameId, LevelRequest request, out SavedSession saved)
        {
            saved = null;
            if (!Has(gameId, request)) return false;
            saved = _storage.Load<SavedSession>(Key(gameId, request));
            return saved.Cells != null && saved.Cells.Length > 0;
        }

        public void Save(string gameId, LevelRequest request, IPuzzleBoard board, float elapsed)
        {
            if (board.IsSolved)
            {
                Delete(gameId, request);
                return;
            }
            _storage.Save(Key(gameId, request), new SavedSession
            {
                Cells = board.Snapshot(),
                Elapsed = elapsed,
                Hints = board.HintCount,
                Undos = board.UndoCount,
            });
        }

        public void Delete(string gameId, LevelRequest request) => _storage.Delete(Key(gameId, request));

        private static string Key(string gameId, LevelRequest request) => $"session_{gameId}_{request.Key}";
    }
}

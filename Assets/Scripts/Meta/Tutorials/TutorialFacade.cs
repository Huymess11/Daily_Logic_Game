using System;
using System.Collections.Generic;
using DailyLogic.Core.Storage;

namespace DailyLogic.Meta.Tutorials
{
    [Serializable]
    public sealed class TutorialData
    {
        public List<string> Completed = new();
    }

    /// <summary>Nhớ trò nào người chơi đã xem hướng dẫn (hoặc đã bỏ qua) để không hiện lại.</summary>
    public sealed class TutorialFacade
    {
        private const string StorageKey = "tutorials";
        private readonly IStorage _storage;
        private readonly TutorialData _data;

        public TutorialFacade(IStorage storage)
        {
            _storage = storage;
            _data = storage.Load<TutorialData>(StorageKey);
        }

        public bool IsCompleted(string gameId) => _data.Completed.Contains(gameId);

        public void MarkCompleted(string gameId)
        {
            if (IsCompleted(gameId)) return;
            _data.Completed.Add(gameId);
            _storage.Save(StorageKey, _data);
        }

        /// <summary>Lần tới mở mỗi trò sẽ hiện lại hướng dẫn.</summary>
        public void ResetAll()
        {
            _data.Completed.Clear();
            _storage.Save(StorageKey, _data);
        }
    }
}

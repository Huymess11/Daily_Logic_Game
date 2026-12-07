using System;
using System.Collections.Generic;
using System.Linq;
using DailyLogic.Core;
using DailyLogic.Core.Storage;
using DailyLogic.Games;

namespace DailyLogic.Meta.Selection
{
    [Serializable]
    public sealed class SelectionData
    {
        public bool OnboardingDone;

        /// <summary>Rỗng nghĩa là chưa chọn gì: mặc định là tất cả các trò.</summary>
        public List<string> Selected = new();
    }

    public readonly struct SelectionChangedEvent : IEvent { }

    /// <summary>
    /// Những trò người chơi muốn có trong đề hằng ngày (tương ứng DailySelectionCustomization trong bản phân tích).
    /// Màn hình chính chỉ hiện các trò này và chuỗi "giải hết" chỉ tính theo chúng. Luôn giữ ít nhất một trò.
    /// </summary>
    public sealed class SelectionFacade
    {
        private const string StorageKey = "selection";

        private readonly IStorage _storage;
        private readonly EventBus _events;
        private readonly IReadOnlyList<IPuzzleGame> _games;
        private readonly SelectionData _data;

        public SelectionFacade(IStorage storage, EventBus events, IReadOnlyList<IPuzzleGame> games)
        {
            _storage = storage;
            _events = events;
            _games = games;
            _data = storage.Load<SelectionData>(StorageKey);
        }

        public bool OnboardingDone => _data.OnboardingDone;

        public IReadOnlyList<IPuzzleGame> SelectedGames
        {
            get
            {
                var chosen = _games.Where(g => _data.Selected.Contains(g.Id)).ToList();
                return chosen.Count > 0 ? chosen : _games.ToList();
            }
        }

        public IReadOnlyList<string> SelectedIds => SelectedGames.Select(g => g.Id).ToList();

        public bool IsSelected(string gameId) => SelectedGames.Any(g => g.Id == gameId);

        /// <summary>Bật/tắt một trò. Trả về false nếu đó là trò cuối cùng (không cho bỏ hết).</summary>
        public bool Toggle(string gameId)
        {
            var current = SelectedIds.ToList();
            if (current.Contains(gameId))
            {
                if (current.Count == 1) return false;
                current.Remove(gameId);
            }
            else current.Add(gameId);

            _data.Selected = current;
            Save();
            return true;
        }

        public void CompleteOnboarding()
        {
            _data.OnboardingDone = true;
            Save();
        }

        private void Save()
        {
            _storage.Save(StorageKey, _data);
            _events.Fire(new SelectionChangedEvent());
        }
    }
}

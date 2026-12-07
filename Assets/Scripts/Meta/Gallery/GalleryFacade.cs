using System;
using System.Collections.Generic;
using DailyLogic.Core;
using DailyLogic.Core.Storage;
using DailyLogic.Games.Pixel;

namespace DailyLogic.Meta.Gallery
{
    [Serializable]
    public sealed class GalleryRecord
    {
        public string Id;
        public float Seconds;
    }

    [Serializable]
    public sealed class GalleryData
    {
        public List<GalleryRecord> Completed = new();
    }

    public readonly struct GalleryProgressEvent : IEvent { }

    /// <summary>
    /// Bộ sưu tập tranh: các bức mở lần lượt, giải xong bức trước mới mở bức sau.
    /// Lưu bức nào đã hoàn thành và thời gian tốt nhất.
    /// </summary>
    public sealed class GalleryFacade
    {
        private const string StorageKey = "gallery";
        private readonly IStorage _storage;
        private readonly EventBus _events;
        private readonly GalleryData _data;

        public GalleryFacade(IStorage storage, EventBus events)
        {
            _storage = storage;
            _events = events;
            _data = storage.Load<GalleryData>(StorageKey);
        }

        public IReadOnlyList<PixelPicture> Pictures => PixelPictures.All;

        public int CompletedCount => _data.Completed.Count;

        public bool IsCompleted(string id) => _data.Completed.Exists(r => r.Id == id);

        public bool IsUnlocked(int index) => index == 0 || IsCompleted(Pictures[index - 1].Id);

        public bool TryGetTime(string id, out float seconds)
        {
            var record = _data.Completed.Find(r => r.Id == id);
            seconds = record?.Seconds ?? 0;
            return record != null;
        }

        public void RecordCompleted(string id, float seconds)
        {
            var record = _data.Completed.Find(r => r.Id == id);
            if (record == null) _data.Completed.Add(new GalleryRecord { Id = id, Seconds = seconds });
            else record.Seconds = Math.Min(record.Seconds, seconds);
            _storage.Save(StorageKey, _data);
            _events.Fire(new GalleryProgressEvent());
        }
    }
}

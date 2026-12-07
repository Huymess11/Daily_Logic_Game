using System;
using System.Collections.Generic;

namespace DailyLogic.Core
{
    /// <summary>Marker cho mọi sự kiện toàn cục.</summary>
    public interface IEvent { }

    /// <summary>
    /// Bus sự kiện đơn giản: mô-đun này phát, mô-đun khác nghe, không cần biết nhau.
    /// Dùng cho sự kiện "đã xảy ra" (giải xong một ngày, đổi theme...).
    /// </summary>
    public sealed class EventBus
    {
        private readonly Dictionary<Type, List<Delegate>> _handlers = new();

        public IDisposable Subscribe<T>(Action<T> handler) where T : IEvent
        {
            if (!_handlers.TryGetValue(typeof(T), out var list))
            {
                list = new List<Delegate>();
                _handlers[typeof(T)] = list;
            }
            list.Add(handler);
            return new Subscription(() => list.Remove(handler));
        }

        public void Fire<T>(T evt) where T : IEvent
        {
            if (!_handlers.TryGetValue(typeof(T), out var list)) return;
            // Copy để handler có thể tự hủy đăng ký trong lúc chạy.
            foreach (var handler in list.ToArray())
                ((Action<T>)handler).Invoke(evt);
        }

        private sealed class Subscription : IDisposable
        {
            private Action _dispose;
            public Subscription(Action dispose) => _dispose = dispose;
            public void Dispose()
            {
                _dispose?.Invoke();
                _dispose = null;
            }
        }
    }
}

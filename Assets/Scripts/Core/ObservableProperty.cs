using System;
using System.Collections.Generic;

namespace DailyLogic.Core
{
    /// <summary>Giá trị có thể theo dõi: UI đăng ký một lần, tự cập nhật khi giá trị đổi.</summary>
    public sealed class ObservableProperty<T>
    {
        private T _value;
        private event Action<T> Changed;

        public ObservableProperty(T initial = default) => _value = initial;

        public T Value
        {
            get => _value;
            set
            {
                if (EqualityComparer<T>.Default.Equals(_value, value)) return;
                _value = value;
                Changed?.Invoke(value);
            }
        }

        /// <summary>Đăng ký và gọi ngay một lần với giá trị hiện tại.</summary>
        public IDisposable Subscribe(Action<T> handler)
        {
            Changed += handler;
            handler(_value);
            return new Unsubscriber(() => Changed -= handler);
        }

        private sealed class Unsubscriber : IDisposable
        {
            private Action _action;
            public Unsubscriber(Action action) => _action = action;
            public void Dispose()
            {
                _action?.Invoke();
                _action = null;
            }
        }
    }
}

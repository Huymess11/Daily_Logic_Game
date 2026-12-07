using System.Collections;
using UnityEngine;

namespace DailyLogic.Core.Ui
{
    /// <summary>
    /// Lớp gốc của mọi cửa sổ. Vòng đời: Build (một lần) → OnShow → OnHide.
    /// Cửa sổ không tự mở nhau trực tiếp mà đi qua UiService để stack luôn đúng.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public abstract class UiWindow : MonoBehaviour
    {
        protected UiFactory Ui { get; private set; }
        protected UiService Windows { get; private set; }
        protected RectTransform Root => (RectTransform)transform;
        private CanvasGroup _group;

        /// <summary>Popup không che cửa sổ bên dưới và không làm nó ẩn đi.</summary>
        public virtual bool IsPopup => false;

        internal void Initialize(UiFactory ui, UiService windows)
        {
            Ui = ui;
            Windows = windows;
            _group = GetComponent<CanvasGroup>();
            UiFactory.Stretch(Root);
            Build();
            gameObject.SetActive(false);
        }

        /// <summary>Dựng toàn bộ hierarchy của cửa sổ. Gọi đúng một lần.</summary>
        protected abstract void Build();

        protected virtual void OnShow() { }
        protected virtual void OnHide() { }

        internal void Show()
        {
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            OnShow();
            StartCoroutine(AnimateIn());
        }

        internal void Hide()
        {
            OnHide();
            gameObject.SetActive(false);
        }

        private IEnumerator AnimateIn()
        {
            _group.alpha = 0f;
            yield return Tween.Run(IsPopup ? 0.25f : 0.18f, x =>
            {
                _group.alpha = x;
                var s = Mathf.Lerp(IsPopup ? 0.9f : 0.98f, 1f, x);
                transform.localScale = new Vector3(s, s, 1f);
            }, IsPopup ? Tween.EaseOutBack : Tween.EaseOutCubic);
        }
    }

    /// <summary>Cửa sổ nhận tham số kiểu an toàn khi mở (ví dụ dữ liệu ván chơi).</summary>
    public abstract class UiWindow<TParams> : UiWindow
    {
        protected TParams Params { get; private set; }

        internal void SetParams(TParams parameters) => Params = parameters;
    }
}

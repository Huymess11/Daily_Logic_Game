using System.Collections.Generic;
using DailyLogic.Core;
using DailyLogic.Core.Ui;
using UnityEngine;
using VContainer;

namespace DailyLogic.Games
{
    /// <summary>
    /// Mô tả một trò chơi cho phần meta: tên, luật, kích thước theo ngày và cách dựng một ván.
    /// Thêm trò mới = viết một lớp IPuzzleGame rồi đăng ký vào MetaScope. Không phải sửa meta.
    /// </summary>
    public interface IPuzzleGame
    {
        string Id { get; }
        string DisplayName { get; }

        /// <summary>Luật tóm tắt một câu, hiện trên thẻ ở màn hình chính.</summary>
        string Summary { get; }

        /// <summary>Luật đầy đủ cho popup Luật chơi.</summary>
        string Rules { get; }

        /// <summary>Hướng dẫn thao tác, hiện dưới bàn chơi.</summary>
        string ControlsHint { get; }

        int SizeFor(DateId date);

        /// <summary>Các màn giới thiệu đầu hướng dẫn: (tiêu đề, nội dung).</summary>
        IReadOnlyList<(string title, string text)> TutorialIntro { get; }

        /// <summary>Câu hướng dẫn thao tác để đưa một ô về giá trị (ví dụ "đặt sao (chạm 2 lần)").</summary>
        string TutorialMoveHint(int value);

        /// <summary>
        /// Trò có chơi được ở chế độ nghiêm ngặt (thử thách Ba mạng) không. Trò mà mỗi thao tác buộc phải đi qua
        /// trạng thái tạm sai (ví dụ xoay ống 90° mỗi lần chạm) thì không có thử thách Ba mạng.
        /// </summary>
        bool SupportsStrictMistakes => true;

        /// <summary>Số đề mỗi ngày (game gốc: 4, riêng Sudoku và Arrows 1).</summary>
        int DailyPuzzles => 4;

        /// <summary>Bậc độ khó của đề phụ thứ <paramref name="index"/> (1..3): khó dần theo các bậc luyện tập.</summary>
        int DailyTier(int index) => TrainingTiers.Count == 0 ? 0 : System.Math.Min(index, TrainingTiers.Count - 1);

        /// <summary>Có hiện trong màn Luyện tập không (game gốc: Sudoku chỉ có gói đề, không có Journey).</summary>
        bool InTraining => TrainingTiers.Count > 0;

        /// <summary>Hướng dẫn bằng thao tác kéo (bàn tay trượt qua các ô) thay vì chạm từng ô.</summary>
        bool TutorialDrag => false;

        /// <summary>Kéo từ góc này sang góc kia (Rects): bàn tay chỉ trượt giữa ô đầu và ô cuối thay vì qua mọi ô.</summary>
        bool TutorialDragCorners => false;

        /// <summary>Cỡ lưới của thử thách Khổng lồ; 0 = trò không có thử thách này (game gốc: chỉ Pipes).</summary>
        int BigSize => 0;

        /// <summary>Các bậc của chế độ luyện tập, từ dễ tới khó.</summary>
        IReadOnlyList<TrainingTier> TrainingTiers { get; }

        /// <summary>
        /// Đăng ký mọi thứ của một ván vào scope con (tương đương QueensGameScope trong bản phân tích).
        /// Bắt buộc đăng ký một IPuzzleBoard và một IBoardViewFactory.
        /// </summary>
        void ConfigureSession(IContainerBuilder builder, LevelRequest request);
    }

    /// <summary>Tạo view bàn chơi bên trong vùng vuông mà GameWindow chuẩn bị sẵn.</summary>
    public interface IBoardViewFactory
    {
        void Create(UiFactory ui, RectTransform parent);
    }
}

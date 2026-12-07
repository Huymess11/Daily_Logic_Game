using System;
using System.Collections;
using System.Collections.Generic;
using DailyLogic.Core;
using DailyLogic.Core.Ui;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using VContainer;

namespace DailyLogic.Games.Plumb
{
    /// <summary>Plumb: thể loại Net (xoay ống nối thành mạng), tương ứng trò Pipes của game gốc.</summary>
    public sealed class PlumbGame : IPuzzleGame
    {
        public const string GameId = "plumb";

        public string Id => GameId;
        public string DisplayName => "Plumb";

        public string Summary =>
            Loc.T("Xoay các đoạn ống để nối tất cả thành một mạng liền: không đầu ống nào hở, không có vòng kín.");

        public string Rules =>
            Loc.T("1. Chạm một ô để xoay đoạn ống 90°.\n") +
            Loc.T("2. Mọi đầu ống phải nối khớp với ô bên cạnh; không đầu nào chĩa ra mép lưới.\n") +
            Loc.T("3. Tất cả ô nối thành một mạng duy nhất, không có vòng kín.\n\n") +
            Loc.T("Nước chảy từ ô nguồn ở giữa theo các ống đã nối khớp, nên ống có nước là phần đã liền với nguồn. ") +
            Loc.T("Mẹo: bắt đầu từ mép và góc, nơi nhiều hướng bị loại ngay.");

        public string ControlsHint => Loc.T("Chạm một ô để xoay, giữ lâu để khóa hoặc mở khóa ô. Ô có ống màu là đã nối tới nguồn nước.");

        /// <summary>Xoay ống bắt buộc đi qua các hướng tạm sai, nên không có thử thách Ba mạng.</summary>
        public bool SupportsStrictMistakes => false;

        public int SizeFor(DateId date) => date.DayOfWeek switch
        {
            DayOfWeek.Monday or DayOfWeek.Tuesday => 5,
            DayOfWeek.Wednesday or DayOfWeek.Thursday => 6,
            _ => 7,
        };

        public IReadOnlyList<(string title, string text)> TutorialIntro { get; } = new[]
        {
            (Loc.T("Chào mừng tới Plumb"), Loc.T("Mục tiêu: xoay các đoạn ống để tất cả nối thành một mạng liền.")),
            (Loc.T("Luật nối"), Loc.T("Mọi đầu ống phải khớp với ô bên cạnh, không chĩa ra mép lưới, và mạng không được có vòng kín.")),
            (Loc.T("Cách thao tác"), Loc.T("Chạm một ô để xoay 90°. Ống có màu là ống đã có nước chảy tới từ nguồn ở giữa.")),
            (Loc.T("Cùng giải thử"), Loc.T("Ở mỗi bước, các ô tô đậm là ô bạn cần xoay cho đúng hướng.")),
        };

        /// <summary>
        /// <paramref name="value"/> là giá trị "đúng hướng và khóa" (4 + số lần xoay từ hướng lúc bắt đầu, xem SolvedValue);
        /// trong hướng dẫn ô chưa xoay lần nào nên đó cũng là số lần cần chạm.
        /// </summary>
        public string TutorialMoveHint(int value)
        {
            var taps = value % 4;
            return taps switch
            {
                0 => Loc.T("chạm để xoay cho đúng hướng"), // ô đã bị xoay lệch khỏi hướng ban đầu: không biết còn bao nhiêu lần
                1 => Loc.T("chạm 1 lần để xoay đúng hướng"),
                _ => Loc.F("chạm {0} lần để xoay đúng hướng", taps),
            };
        }

        /// <summary>Số màn mỗi bậc theo Journey của trò Pipes trong game gốc: 300 × 4.</summary>
        public IReadOnlyList<TrainingTier> TrainingTiers { get; } = new[]
        {
            new TrainingTier(Loc.T("Dễ"), Loc.T("Lưới 5×5, chỉ cần khớp mép và ô bên cạnh"), 5, 1, 1, 300),
            new TrainingTier(Loc.T("Vừa"), Loc.T("Lưới 6×6, cần tránh nối hai đầu cụt"), 6, 1, 2, 300),
            new TrainingTier(Loc.T("Khó"), Loc.T("Lưới 7×7, cần tránh vòng kín và cụm bị cô lập"), 7, 2, 3, 300),
            new TrainingTier(Loc.T("Chuyên gia"), Loc.T("Lưới 8×8, cần thử và loại trừ"), 8, 3, 5, 300),
        };

        /// <summary>Thử thách Khổng lồ của game gốc chỉ có Pipes: một đề lưới lớn mỗi ngày.</summary>
        public int BigSize => 12;

        private static readonly TrainingTier TutorialTier = new(Loc.T("Hướng dẫn"), "", 4, 1, 1);

        public PlumbLevel LevelFor(LevelRequest request)
        {
            if (request.Mode == PlayMode.Daily) return PlumbGenerator.Generate(SizeFor(request.Date), request.Date.Value * 59 + 13);
            if (request.Mode == PlayMode.Big) return PlumbGenerator.Generate(BigSize, request.Date.Value * 61 + 7);
            var tier = request.Mode == PlayMode.Tutorial ? TutorialTier : TrainingTiers[request.Tier];
            var seed = request.Mode == PlayMode.Tutorial ? 2026 : PuzzleGrader.SeedFor(Id, request);
            return PuzzleGrader.FindLevel(tier, seed, s => PlumbGenerator.Generate(tier.Size, s), level => new PlumbBoardModel(level));
        }

        public void ConfigureSession(IContainerBuilder builder, LevelRequest request)
        {
            builder.RegisterInstance(LevelFor(request));
            builder.Register<PlumbBoardModel>(Lifetime.Scoped).AsSelf().As<IPuzzleBoard>();
            builder.Register<PlumbViewFactory>(Lifetime.Scoped).As<IBoardViewFactory>();
        }
    }

    public sealed class PlumbViewFactory : IBoardViewFactory
    {
        private readonly PlumbBoardModel _model;

        public PlumbViewFactory(PlumbBoardModel model) => _model = model;

        public void Create(UiFactory ui, RectTransform parent)
        {
            var rt = UiFactory.Stretch(UiFactory.Rect("PlumbBoard", parent), 6, 6, 6, 6);
            rt.gameObject.AddComponent<PlumbBoardView>().Build(ui, _model);
        }
    }

    /// <summary>
    /// Bàn Plumb: mỗi ô vẽ đoạn ống (các thanh từ tâm ra mép + khớp tròn ở giữa) trong một khung xoay được.
    /// Ống có nước (nối liền tới nguồn) tô màu nhấn; ô đã khóa có nền đậm hơn.
    /// </summary>
    public sealed class PlumbBoardView : MonoBehaviour
    {
        private const float ArmWidth = 0.26f;

        /// <summary>Có ảnh vẽ tay (Resources/Art/Plumb) thì vẽ ống đồng thật, van vặn, máy bơm và nền đá.</summary>
        private bool _art;
        private Sprite _armArt, _jointArt, _valveArt, _pumpArt, _floorArt;
        private const float ArtArmWidth = 0.36f;
        private static readonly Color WaterColor = new(0.25f, 0.62f, 0.92f);

        private UiFactory _ui;
        private PlumbBoardModel _model;
        private PlumbTileView[] _tiles;
        private IDisposable _themeSubscription;

        /// <summary>
        /// Khóa do người chơi đặt (giữ lâu một ô). Giữ ở phía view chứ không ghi vào ô của bàn: trạng thái khóa của bàn
        /// là "chắc chắn đúng" (gợi ý chiến thuật suy luận từ đó, ValueAt coi ô khóa là đã chốt), còn người chơi có thể khóa nhầm hướng.
        /// Lưu kèm hướng ống lúc khóa: nếu ô bị đổi hướng từ bên ngoài (undo, xóa hết, gợi ý) thì khóa tự bỏ.
        /// </summary>
        private bool[] _playerLocks = Array.Empty<bool>();
        private int[] _lockedMasks = Array.Empty<int>();

        public void Build(UiFactory ui, PlumbBoardModel model)
        {
            _ui = ui;
            _model = model;
            var n = model.Size;
            _armArt = ArtResources.Sprite("Art/Plumb/pipe_arm");
            _jointArt = ArtResources.Sprite("Art/Plumb/pipe_joint");
            _valveArt = ArtResources.Sprite("Art/Plumb/pipe_valve");
            _pumpArt = ArtResources.Sprite("Art/Plumb/pump");
            _floorArt = ui.CellTile;
            _art = ui.GameArt && _armArt != null && _jointArt != null && _valveArt != null && _pumpArt != null;

            var background = _ui.Panel("Lines", transform, ColorRole.Border, rounded: false);
            UiFactory.Stretch(background.rectTransform, -4, -4, -4, -4);

            _playerLocks = new bool[n * n];
            _lockedMasks = new int[n * n];
            _tiles = new PlumbTileView[n * n];
            for (var i = 0; i < _tiles.Length; i++) _tiles[i] = CreateTile(i, n);

            _model.TileChanged += HandleTileChanged;
            _model.Changed += RenderAll;
            _model.Solved += HandleSolved;
            _model.Hinted += HandleHinted;
            _model.TacticPreviewChanged += RenderAll;
            _themeSubscription = _ui.Theme.IsDark.Subscribe(_ => RenderAll());
        }

        private PlumbTileView CreateTile(int index, int n)
        {
            int row = index / n, col = index % n;
            var rt = UiFactory.Rect($"Cell_{row}_{col}", transform);
            rt.anchorMin = new Vector2((float)col / n, 1f - (row + 1f) / n);
            rt.anchorMax = new Vector2((col + 1f) / n, 1f - (float)row / n);
            rt.offsetMin = new Vector2(1.5f, 1.5f);
            rt.offsetMax = new Vector2(-1.5f, -1.5f);

            var tile = rt.gameObject.AddComponent<PlumbTileView>();
            tile.Background = rt.gameObject.AddComponent<Image>();
            if (_art && _floorArt != null) tile.Background.sprite = _floorArt;
            tile.Overlay = UiFactory.Stretch(UiFactory.Rect("Overlay", rt)).gameObject.AddComponent<Image>();
            tile.Overlay.raycastTarget = false;

            // Dấu khóa của người chơi: chấm tròn ở góc trên bên phải, chỉ hiện khi người chơi khóa ô.
            var marker = UiFactory.Rect("LockMarker", rt);
            marker.anchorMin = new Vector2(0.72f, 0.72f);
            marker.anchorMax = new Vector2(0.94f, 0.94f);
            marker.offsetMin = marker.offsetMax = Vector2.zero;
            tile.LockMarker = marker.gameObject.AddComponent<Image>();
            tile.LockMarker.sprite = _ui.Circle;
            tile.LockMarker.preserveAspect = true;
            tile.LockMarker.raycastTarget = false;
            tile.LockMarker.enabled = false;

            // Khung xoay chứa ống vẽ theo hướng lúc bắt đầu; xoay khung = xoay ống.
            tile.Pipe = UiFactory.Stretch(UiFactory.Rect("Pipe", rt));
            var mask = _model.Level.Start[index];
            if (_art) return CreateArtTile(tile, index, mask);
            var parts = new List<Image>();
            for (var dir = 0; dir < 4; dir++)
            {
                if ((mask & Pipe.Bit(dir)) == 0) continue;
                var arm = UiFactory.Rect("Arm", tile.Pipe);
                float lo = 0.5f - ArmWidth / 2, hi = 0.5f + ArmWidth / 2;
                (arm.anchorMin, arm.anchorMax) = dir switch
                {
                    0 => (new Vector2(lo, 0.5f), new Vector2(hi, 1f)),
                    1 => (new Vector2(0.5f, lo), new Vector2(1f, hi)),
                    2 => (new Vector2(lo, 0f), new Vector2(hi, 0.5f)),
                    _ => (new Vector2(0f, lo), new Vector2(0.5f, hi)),
                };
                arm.offsetMin = arm.offsetMax = Vector2.zero;
                parts.Add(arm.gameObject.AddComponent<Image>());
            }

            // Khớp giữa: đầu cụt to hơn (như vòi), ô nguồn có vòng ngoài.
            var hubSize = index == _model.Level.Source ? 0.5f : Pipe.Degree(mask) == 1 ? 0.42f : ArmWidth;
            var hub = UiFactory.Rect("Hub", tile.Pipe);
            hub.anchorMin = new Vector2(0.5f - hubSize / 2, 0.5f - hubSize / 2);
            hub.anchorMax = new Vector2(0.5f + hubSize / 2, 0.5f + hubSize / 2);
            hub.offsetMin = hub.offsetMax = Vector2.zero;
            var hubImage = hub.gameObject.AddComponent<Image>();
            hubImage.sprite = index == _model.Level.Source ? _ui.Ring : _ui.Circle;
            parts.Add(hubImage);
            foreach (var part in parts) part.raycastTarget = false;
            tile.Parts = parts.ToArray();

            tile.Turns = _model.Turns(index);
            tile.Snap();
            tile.Index = index;
            tile.Board = this;
            return tile;
        }

        /// <summary>
        /// Ô vẽ bằng ảnh: mỗi nhánh là một đoạn ống đồng (khung cả ô xoay theo hướng nhánh), bên trong có dòng nước
        /// hiện ra khi ống thông tới nguồn; giữa ô là khớp nối, đầu cụt là van vặn, ô nguồn là máy bơm.
        /// </summary>
        private PlumbTileView CreateArtTile(PlumbTileView tile, int index, int mask)
        {
            var parts = new List<Image>();
            var water = new List<Image>();
            for (var dir = 0; dir < 4; dir++)
            {
                if ((mask & Pipe.Bit(dir)) == 0) continue;
                var frame = UiFactory.Stretch(UiFactory.Rect("Arm", tile.Pipe));
                frame.localEulerAngles = new Vector3(0, 0, -90f * dir);
                var arm = UiFactory.Rect("Copper", frame);
                arm.anchorMin = new Vector2(0.5f - ArtArmWidth / 2, 0.5f);
                arm.anchorMax = new Vector2(0.5f + ArtArmWidth / 2, 1.04f);
                arm.offsetMin = arm.offsetMax = Vector2.zero;
                var armImage = arm.gameObject.AddComponent<Image>();
                armImage.sprite = _armArt;
                parts.Add(armImage);

                var flow = UiFactory.Rect("Water", frame);
                flow.anchorMin = new Vector2(0.5f - ArtArmWidth * 0.17f, 0.5f);
                flow.anchorMax = new Vector2(0.5f + ArtArmWidth * 0.17f, 0.98f);
                flow.offsetMin = flow.offsetMax = Vector2.zero;
                var flowImage = flow.gameObject.AddComponent<Image>();
                flowImage.sprite = _ui.Rounded;
                flowImage.type = Image.Type.Sliced;
                flowImage.color = WaterColor;
                water.Add(flowImage);
            }

            var source = index == _model.Level.Source;
            var dead = Pipe.Degree(mask) == 1;
            var hubSize = source ? 0.66f : dead ? 0.56f : 0.46f;
            var hub = UiFactory.Rect("Hub", tile.Pipe);
            hub.anchorMin = new Vector2(0.5f - hubSize / 2, 0.5f - hubSize / 2);
            hub.anchorMax = new Vector2(0.5f + hubSize / 2, 0.5f + hubSize / 2);
            hub.offsetMin = hub.offsetMax = Vector2.zero;
            var hubImage = hub.gameObject.AddComponent<Image>();
            hubImage.sprite = source ? _pumpArt : dead ? _valveArt : _jointArt;
            hubImage.preserveAspect = true;
            parts.Add(hubImage);
            if (!source)
            {
                // Khớp nối có giọt nước ở giữa khi thông nước.
                var drop = UiFactory.Rect("Drop", hub);
                drop.anchorMin = new Vector2(0.36f, 0.36f);
                drop.anchorMax = new Vector2(0.64f, 0.64f);
                drop.offsetMin = drop.offsetMax = Vector2.zero;
                var dropImage = drop.gameObject.AddComponent<Image>();
                dropImage.sprite = _ui.Circle;
                dropImage.color = WaterColor;
                water.Add(dropImage);
            }

            foreach (var part in parts) part.raycastTarget = false;
            foreach (var part in water) part.raycastTarget = false;
            tile.Parts = parts.ToArray();
            tile.Water = water.ToArray();
            tile.Turns = _model.Turns(index);
            tile.Snap();
            tile.Index = index;
            tile.Board = this;
            return tile;
        }

        private void RenderAll()
        {
            if (_tiles == null) return;
            var wet = _model.Flow();
            for (var i = 0; i < _tiles.Length; i++) Render(i, wet[i]);
        }

        private void Render(int index, bool wet)
        {
            var theme = _ui.Theme;
            var tile = _tiles[index];
            // Ô bị đổi từ bên ngoài (undo, xóa hết, khôi phục, gợi ý khóa hẳn) thì bỏ khóa của người chơi.
            if (_playerLocks[index] && (_model.IsLocked(index) || _model.MaskAt(index) != _lockedMasks[index]))
                _playerLocks[index] = false;
            var playerLocked = _playerLocks[index];
            tile.LockMarker.enabled = playerLocked && !_model.IsSolved;
            tile.LockMarker.color = theme.Get(ColorRole.Accent);
            tile.LockMarker.transform.SetAsLastSibling();
            if (_art)
            {
                // Ảnh đã có màu: ô khóa tối hơn một chút, ống giữ màu đồng; nước hiện khi thông tới nguồn.
                var locked = _model.IsLocked(index) || playerLocked;
                var dark = theme.IsDark.Value;
                tile.Background.color = _floorArt != null
                    ? (dark ? new Color(0.45f, 0.47f, 0.5f) : Color.white) * (locked ? 0.82f : 1f)
                    : theme.Get(locked ? ColorRole.SurfaceAlt : ColorRole.Surface);
                tile.Background.color = new Color(tile.Background.color.r, tile.Background.color.g, tile.Background.color.b, 1f);
                foreach (var part in tile.Parts) part.color = Color.white;
                var flowing = wet || _model.IsSolved;
                foreach (var part in tile.Water) part.enabled = flowing;
                // Vừa thông nước: nước dâng dần trong ống thay vì hiện ra đột ngột.
                if (flowing && !tile.Wet && isActiveAndEnabled)
                    tile.StartCoroutine(Tween.Run(0.35f, t =>
                    {
                        foreach (var part in tile.Water) part.color = new Color(WaterColor.r, WaterColor.g, WaterColor.b, t);
                    }));
                tile.Wet = flowing;
            }
            else
            {
                tile.Background.color = theme.Get(_model.IsLocked(index) || playerLocked ? ColorRole.SurfaceAlt : ColorRole.Surface);
                var pipe = wet || _model.IsSolved ? theme.Get(ColorRole.AccentInk) : theme.Get(ColorRole.TextSecondary);
                foreach (var part in tile.Parts) part.color = pipe;
            }

            var overlay = Color.clear;
            var tactic = _model.PreviewedTactic;
            if (tactic != null && tactic.IsTarget(index)) overlay = WithAlpha(theme.Get(ColorRole.Accent), 0.55f);
            tile.Overlay.color = overlay;

            // Undo, gợi ý, khôi phục ván: xoay khung tới đúng số lần xoay hiện tại.
            var turns = _model.Turns(index);
            if (turns != tile.Turns)
            {
                var delta = ((turns - tile.Turns) % 4 + 4) % 4;
                tile.Turns = turns;
                tile.Rotate(delta == 3 ? 90f : -90f * delta);
            }
        }

        private static Color WithAlpha(Color c, float a) => new(c.r, c.g, c.b, a);

        private void HandleTileChanged(int index) => RenderAll();

        private void HandleHinted(int index) => _tiles[index].StartCoroutine(Tween.Pop(_tiles[index].transform, 1.1f, 0.25f));

        private void HandleSolved() => StartCoroutine(PlayWinWave());

        private IEnumerator PlayWinWave()
        {
            RenderAll();
            var n = _model.Size;
            var source = _model.Level.Source;
            for (var i = 0; i < _tiles.Length; i++)
            {
                var distance = Mathf.Abs(i / n - source / n) + Mathf.Abs(i % n - source % n);
                _tiles[i].StartCoroutine(Tween.Delay(distance * 0.05f, Tween.Pop(_tiles[i].transform, 1.12f, 0.3f)));
            }
            yield break;
        }

        internal void Click(int index)
        {
            if (_model.IsSolved || _model.Frozen) return;
            if (_model.IsLocked(index) || _playerLocks[index])
            {
                // Ô đã khóa: báo "chưa được" bằng tiếng bụp và lắc nhẹ thay vì im lặng.
                Refuse(index);
                return;
            }
            _model.Tap(index);
        }

        /// <summary>Giữ lâu một ô: bật/tắt khóa của người chơi (ô khóa do gợi ý thì khóa vĩnh viễn, không mở được).</summary>
        internal void LongPress(int index)
        {
            if (_model.IsSolved || _model.Frozen) return;
            if (_model.IsLocked(index))
            {
                Refuse(index);
                return;
            }
            _playerLocks[index] = !_playerLocks[index];
            _lockedMasks[index] = _model.MaskAt(index);
            FeedbackService.Current?.Play(FeedbackEvent.Tap);
            _tiles[index].StartCoroutine(Tween.Pop(_tiles[index].transform, 1.08f, 0.2f));
            RenderAll();
        }

        private void Refuse(int index)
        {
            FeedbackService.Current?.Play(FeedbackEvent.Nope);
            Wobble.Play(_tiles[index].transform, 6f);
        }

        private void OnDestroy()
        {
            _themeSubscription?.Dispose();
            if (_model == null) return;
            _model.TileChanged -= HandleTileChanged;
            _model.Changed -= RenderAll;
            _model.Solved -= HandleSolved;
            _model.Hinted -= HandleHinted;
            _model.TacticPreviewChanged -= RenderAll;
        }
    }

    public sealed class PlumbTileView : MonoBehaviour, IPointerClickHandler, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        /// <summary>Giữ bao lâu (giây) thì tính là giữ lâu để khóa / mở khóa ô.</summary>
        private const float LongPressSeconds = 0.4f;

        internal int Index;
        internal int Turns;
        internal PlumbBoardView Board;
        internal Image Background;
        internal Image Overlay;
        internal RectTransform Pipe;
        internal Image[] Parts;
        internal Image[] Water = Array.Empty<Image>();
        internal bool Wet;
        internal Image LockMarker;

        private Coroutine _rotation;
        private Coroutine _press;
        private bool _longPressed;
        private float _angle;

        public void OnPointerDown(PointerEventData eventData)
        {
            _longPressed = false;
            CancelPress();
            if (isActiveAndEnabled) _press = StartCoroutine(WaitLongPress());
        }

        public void OnPointerUp(PointerEventData eventData) => CancelPress();

        public void OnPointerExit(PointerEventData eventData) => CancelPress();

        public void OnPointerClick(PointerEventData eventData)
        {
            // Vừa giữ lâu để khóa / mở khóa thì lần nhả tay không tính là chạm xoay.
            if (_longPressed)
            {
                _longPressed = false;
                return;
            }
            Board.Click(Index);
        }

        private void CancelPress()
        {
            if (_press == null) return;
            StopCoroutine(_press);
            _press = null;
        }

        private IEnumerator WaitLongPress()
        {
            yield return new WaitForSecondsRealtime(LongPressSeconds);
            _press = null;
            _longPressed = true;
            Board.LongPress(Index);
        }

        /// <summary>Đặt ngay góc theo số lần xoay hiện tại, không có hiệu ứng.</summary>
        internal void Snap()
        {
            _angle = -90f * Turns;
            Pipe.localEulerAngles = new Vector3(0, 0, _angle);
        }

        /// <summary>
        /// Xoay mượt thêm <paramref name="degrees"/> độ (âm = theo chiều kim đồng hồ). Chạm liên tục thì góc đích cộng dồn,
        /// hiệu ứng luôn chạy từ góc đang hiển thị tới góc đích nên không bị lệch.
        /// </summary>
        internal void Rotate(float degrees)
        {
            if (_rotation != null) StopCoroutine(_rotation);
            if (!isActiveAndEnabled)
            {
                Snap();
                return;
            }
            var from = Pipe.localEulerAngles.z;
            _angle += degrees;
            var to = _angle;
            _rotation = StartCoroutine(Tween.Run(0.12f, x => Pipe.localEulerAngles = new Vector3(0, 0, Mathf.LerpAngle(from, to, x)), Tween.EaseOutCubic));
        }
    }
}

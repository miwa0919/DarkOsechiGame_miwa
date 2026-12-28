using System;
using System.Collections.Generic;
using DarkOsechi.Core;
using DarkOsechi.Network;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DarkOsechi.UI
{
    /// <summary>
    /// ゲーム画面（uGUI）。01_Game の空オブジェクトに付けて、Font を指定するだけで画面を組み立てる。
    /// 表示は PlayerView を読むだけ。配置の判定はホスト側。
    /// </summary>
    public sealed class GamePresenter : MonoBehaviour
    {
        [SerializeField] private TMP_FontAsset _font;
        [SerializeField] private Material _textMaterial;

        private static readonly Color PanelColor = new Color(0.16f, 0.08f, 0.08f, 0.95f);
        private static readonly Color EmptyColor = new Color(0.08f, 0.06f, 0.06f);
        private static readonly Color ButtonColor = new Color(0.45f, 0.14f, 0.12f);

        private RectTransform _root;
        private RectTransform _screen;
        private RectTransform _handContent;
        private int _selectedPanel = -1;
        private int _rotation;
        private float _handScrollY;
        private bool _dirty = true;

        private static OsechiNetwork Net => OsechiNetwork.Instance;

        private void Start()
        {
            var go = new GameObject("GameCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(transform, false);
            go.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            _root = (RectTransform)go.transform;

            if (Net == null) return;
            Net.Client.ViewChanged += MarkDirty;
            Net.Client.NoticeReceived += OnNotice;
        }

        private void OnDestroy()
        {
            if (Net == null) return;
            Net.Client.ViewChanged -= MarkDirty;
            Net.Client.NoticeReceived -= OnNotice;
        }

        private void MarkDirty() => _dirty = true;
        private void OnNotice(string _) => _dirty = true;

        private void LateUpdate()
        {
            if (!_dirty) return;
            _dirty = false;
            Rebuild();
        }

        // 入力方式の設定に関係なく動くよう、キーは IMGUI のイベントで拾う
        private void OnGUI()
        {
            var e = Event.current;
            if (e.type != EventType.KeyDown) return;
            if (e.keyCode == KeyCode.R) Rotate();
            else if (e.keyCode == KeyCode.Escape) { _selectedPanel = -1; MarkDirty(); }
        }

        private void Rotate()
        {
            var view = Net?.Client.View;
            if (view == null || !view.AllowRotation) return;
            _rotation = (_rotation + 1) % 4;
            MarkDirty();
        }

        private void Rebuild()
        {
            if (_handContent != null) _handScrollY = _handContent.anchoredPosition.y;
            if (_screen != null)
            {
                _screen.gameObject.SetActive(false);
                Destroy(_screen.gameObject);
            }

            var view = Net?.Client.View;
            if (view == null) return;
            if (view.Hand.Find(h => h.PanelId == _selectedPanel) == null) _selectedPanel = -1;

            _screen = Node("Screen", _root);
            _screen.anchorMin = _screen.anchorMax = _screen.pivot = new Vector2(0.5f, 0.5f);
            _screen.sizeDelta = new Vector2(1280, 720);

            DrawPlayers(view, Box(_screen, 10, 10, 260, 700, PanelColor));
            DrawHand(view, Box(_screen, 1010, 10, 260, 700, PanelColor));
            DrawTiers(view, Node("Tiers", _screen, 280, 10, 720, 700));
        }

        // ------------------------------------------------------------ 左

        private void DrawPlayers(PlayerView view, RectTransform panel)
        {
            float y = 10;
            Label(panel, "<b>プレイヤー</b>", 10, y, 240, 26, 18);
            y += 30;
            for (int i = 0; i < view.Players.Count; i++)
            {
                var p = view.Players[i];
                string turn = view.Phase == GamePhase.Placing && view.CurrentPlayer == i ? "→ " : "　";
                string you = i == view.YourIndex ? "（あなた）" : "";
                string dc = p.Connected ? "" : " <color=#ff8888>切断</color>";
                Label(panel, $"{turn}<noparse>{p.Name}</noparse>{you}\n　残り{p.HandCount}枚{dc}", 10, y, 240, 40, 14);
                y += 42;
            }

            if (view.Phase == GamePhase.Placing)
            {
                string msg = view.IsYourTurn
                    ? "<color=#ffe066><b>あなたの番です</b></color>"
                    : $"<noparse>{view.Players[view.CurrentPlayer].Name}</noparse> さんの番";
                Label(panel, msg, 10, y, 240, 44, 16);
            }
            else
            {
                bool complete = view.Tiers.TrueForAll(t => t.IsComplete);
                Label(panel, complete ? "<b>全段完成！</b>" : "<b>未完成…全員の負け</b>", 10, y, 240, 26, 16);
                if (Net.IsHost) Button(panel, "ロビーに戻る", 10, y + 28, 240, 34, Net.HostReturnToLobby);
                else Label(panel, "ホストの操作を待っています", 10, y + 28, 240, 34, 13);
                y += 24;
            }
            y += 50;

            // ログは新しい順
            var lines = new List<string>(Net.Client.Notices);
            lines.Reverse();
            var log = Label(panel, string.Join("\n", lines), 10, y, 240, Mathf.Max(0, 640 - y), 12);
            log.overflowMode = TextOverflowModes.Truncate;

            Button(panel, Net.IsHost ? "ゲームを終了して解散" : "退出する", 10, 652, 240, 38, Net.Stop);
        }

        // ------------------------------------------------------------ 右

        private void DrawHand(PlayerView view, RectTransform panel)
        {
            Label(panel, $"<b>手札（{view.Hand.Count}枚）</b>", 10, 10, 240, 26, 18);
            if (view.AllowRotation)
                Button(panel, $"回転 (R)　{_rotation * 90}°", 10, 40, 240, 32, Rotate);

            Label(panel, "手札を選び、段のマスをクリックで配置（クリックしたマスが左上）。Escで選択解除。", 10, 642, 240, 52, 12);
            var viewport = Box(panel, 10, 80, 240, 556, new Color(0, 0, 0, 0.2f));
            viewport.gameObject.AddComponent<RectMask2D>();
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            _handContent = Node("Content", viewport, 0, 0, 240, 0);
            scroll.viewport = viewport;
            scroll.content = _handContent;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30;

            float y = 0;
            // 同じ食材をまとめる（食材ID順）。選ぶと、そのうちの1枚が使われる
            var groups = new SortedDictionary<int, List<PlayerView.HandPanel>>();
            foreach (var panelInHand in view.Hand)
            {
                if (!groups.TryGetValue(panelInHand.FoodId, out var list))
                    groups[panelInHand.FoodId] = list = new List<PlayerView.HandPanel>();
                list.Add(panelInHand);
            }

            foreach (var group in groups.Values)
            {
                var h = group[0];
                var food = Catalog.GetFood(h.FoodId);
                int id = h.PanelId;
                bool selected = group.Exists(p => p.PanelId == _selectedPanel);
                var shape = food.Shape.Rotated(selected ? _rotation : 0);
                float height = Mathf.Max(92, 40 + shape.Height * 14);

                var card = Box(_handContent, 0, y, 240, height, selected ? new Color(0.55f, 0.45f, 0.1f) : ButtonColor);
                Clickable(card, () => { _selectedPanel = selected ? -1 : id; MarkDirty(); });
                // Assets/Resources/Cards/food_番号.png を表示
                var picture = Resources.Load<Texture2D>($"Cards/food_{h.FoodId}");
                if (picture != null)
                {
                    var image = Node("Picture", card, 6, 6, 80, 80).gameObject.AddComponent<RawImage>();
                    image.texture = picture;
                    image.raycastTarget = false;
                }
                Label(card, $"{food.Name} ×{group.Count}", 92, 6, 144, 24, 14);
                foreach (var c in shape.Cells)
                    Box(card, 92 + c.X * 14, 32 + c.Y * 14, 13, 13, FoodColor(h.FoodId)).GetComponent<Image>().raycastTarget = false;
                y += height + 6;
            }
            _handContent.sizeDelta = new Vector2(240, y);
            _handContent.anchoredPosition = new Vector2(0, _handScrollY);
        }

        // ------------------------------------------------------------ 中央

        private void DrawTiers(PlayerView view, RectTransform area)
        {
            int rows = 0, columns = 1;
            foreach (var t in view.Tiers)
            {
                rows += t.Height;
                columns = Mathf.Max(columns, t.Width);
            }
            float size = Mathf.Min(44f, (700f - view.Tiers.Count * 44f) / Mathf.Max(1, rows), 720f / columns);

            float y = 0;
            for (int t = 0; t < view.Tiers.Count; t++)
            {
                var tier = view.Tiers[t];
                string theme = tier.ThemeId == PlayerView.ThemeHidden
                    ? "<color=#ff9999>？？？（あなたは知りません）</color>"
                    : $"<color=#ffe066>{Catalog.GetTheme(tier.ThemeId)}</color>";
                string done = tier.IsComplete ? " <color=#88ff88>完成！</color>" : "";
                Label(area, $"<b>{t + 1}段目</b>　お題: {theme}{done}", 0, y, 720, 28, 16);
                y += 30;

                var cells = new Image[tier.Width * tier.Height];
                var colors = new Color[cells.Length];
                var named = new HashSet<int>();
                float left = (720 - tier.Width * size) / 2f;

                for (int cy = 0; cy < tier.Height; cy++)
                for (int cx = 0; cx < tier.Width; cx++)
                {
                    int index = cy * tier.Width + cx;
                    int panelId = tier.Get(cx, cy);
                    var placed = panelId == TierBoard.Empty ? null : view.FindPlaced(panelId);
                    colors[index] = panelId == TierBoard.Empty ? EmptyColor : FoodColor(placed?.FoodId ?? 0);

                    var cell = Box(area, left + cx * size, y + cy * size, size - 2, size - 2, colors[index]);
                    cells[index] = cell.GetComponent<Image>();

                    // パネルごとに1マスだけ頭文字を表示
                    if (placed != null && named.Add(panelId))
                    {
                        var initial = Label(cell, Catalog.GetFood(placed.FoodId).Name.Substring(0, 1), 0, 0, size - 2, size - 2, 14);
                        initial.color = Color.black;
                        initial.alignment = TextAlignmentOptions.Center;
                    }

                    int tierIndex = t, x = cx, row = cy;
                    var pointer = cell.gameObject.AddComponent<CellPointer>();
                    pointer.Enter = () => Preview(view, tierIndex, x, row, cells);
                    pointer.Exit = () => { for (int i = 0; i < cells.Length; i++) cells[i].color = colors[i]; };
                    pointer.Click = () => Place(view, tierIndex, x, row);
                }
                y += tier.Height * size + 14;
            }
        }

        private void Preview(PlayerView view, int tier, int x, int y, Image[] cells)
        {
            var hand = view.Hand.Find(h => h.PanelId == _selectedPanel);
            if (hand == null || !view.IsYourTurn) return;

            int rot = view.AllowRotation ? _rotation : 0;
            var color = view.Fits(hand.FoodId, tier, x, y, rot) ? new Color(0.4f, 0.9f, 0.4f) : new Color(1f, 0.3f, 0.3f);
            var board = view.Tiers[tier];
            foreach (var c in Catalog.GetFood(hand.FoodId).Shape.Rotated(rot).Cells)
            {
                int px = x + c.X, py = y + c.Y;
                if (px >= 0 && py >= 0 && px < board.Width && py < board.Height)
                    cells[py * board.Width + px].color = color;
            }
        }

        private void Place(PlayerView view, int tier, int x, int y)
        {
            var hand = view.Hand.Find(h => h.PanelId == _selectedPanel);
            if (hand == null || !view.IsYourTurn) return;

            int rot = view.AllowRotation ? _rotation : 0;
            if (!view.Fits(hand.FoodId, tier, x, y, rot)) return;
            Net.RequestPlace(new Placement(hand.PanelId, tier, x, y, rot));
            _selectedPanel = -1;
            MarkDirty();
        }

        // ------------------------------------------------------------ 部品

        private static Color FoodColor(int foodId) => Color.HSVToRGB((foodId * 0.618034f) % 1f, 0.45f, 1f);

        private static RectTransform Node(string name, Transform parent, float x = 0, float y = 0, float w = 0, float h = 0)
        {
            var r = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1); // 左上基準
            r.anchoredPosition = new Vector2(x, -y);
            r.sizeDelta = new Vector2(w, h);
            return r;
        }

        private static RectTransform Box(Transform parent, float x, float y, float w, float h, Color color)
        {
            var r = Node("Box", parent, x, y, w, h);
            r.gameObject.AddComponent<Image>().color = color;
            return r;
        }

        private TextMeshProUGUI Label(Transform parent, string text, float x, float y, float w, float h, float size)
        {
            var t = Node("Label", parent, x, y, w, h).gameObject.AddComponent<TextMeshProUGUI>();
            if (_font != null) t.font = _font;
            if (_textMaterial != null) t.fontSharedMaterial = _textMaterial;
            t.text = text;
            t.fontSize = size;
            t.color = Color.white;
            t.raycastTarget = false;
            return t;
        }

        private static void Clickable(RectTransform target, Action action)
        {
            var button = target.gameObject.AddComponent<Button>();
            button.targetGraphic = target.GetComponent<Image>();
            button.onClick.AddListener(() => action());
        }

        private void Button(Transform parent, string text, float x, float y, float w, float h, Action action)
        {
            var r = Box(parent, x, y, w, h, ButtonColor);
            Clickable(r, action);
            Label(r, text, 0, 0, w, h, 15).alignment = TextAlignmentOptions.Center;
        }

        private sealed class CellPointer : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
        {
            public Action Enter, Exit, Click;

            public void OnPointerEnter(PointerEventData e) => Enter?.Invoke();
            public void OnPointerExit(PointerEventData e) => Exit?.Invoke();

            public void OnPointerClick(PointerEventData e)
            {
                if (e.button == PointerEventData.InputButton.Left) Click?.Invoke();
            }
        }
    }
}

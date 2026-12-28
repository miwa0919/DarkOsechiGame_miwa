#if UNITY_EDITOR
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>メニュー「Tools > ロビー画面を整列」。Assets/Editor に置く。一度使ったら削除してよい。</summary>
public static class LobbyLayoutTool
{
    private const string FontPath = "Assets/TextMesh Pro/Fonts/NotoSerifJP-Black SDF.asset";
    private const string MaterialPath = "Assets/TextMesh Pro/Fonts/NotoSerifJP-Black White.mat";
    private static TMP_FontAsset _font;
    private static Material _white;

    [MenuItem("Tools/ロビー画面を整列")]
    private static void Arrange()
    {
        Transform panel = null;
        foreach (var t in Object.FindObjectsByType<RectTransform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (t.name == "LobbyPanel") panel = t;
        if (panel == null) { Debug.LogError("LobbyPanel が見つかりません。00_Title を開いてください。"); return; }

        var canvas = panel.GetComponentInParent<Canvas>(true).rootCanvas;
        Undo.RegisterFullObjectHierarchyUndo(canvas.gameObject, "ロビー画面を整列");
        _font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);

        // 元のマテリアルは変えず、白文字用を複製して使う
        _white = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (_white == null && _font != null)
        {
            _white = new Material(_font.material);
            _white.SetColor(ShaderUtilities.ID_FaceColor, Color.white);
            AssetDatabase.CreateAsset(_white, MaterialPath);
        }

        var scaler = canvas.GetComponent<CanvasScaler>();
        if (scaler != null)
        {
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        }

        // 自動整列コンポーネントは位置の指定を上書きするので外す
        foreach (var g in panel.GetComponentsInChildren<LayoutGroup>(true)) Undo.DestroyObjectImmediate(g);
        foreach (var f in panel.GetComponentsInChildren<ContentSizeFitter>(true)) Undo.DestroyObjectImmediate(f);

        Stretch(panel);
        Paint(panel, "#334D78");

        var window = Find(panel, "Window") ?? Create(panel, "Window", typeof(Image));
        window.SetAsFirstSibling();
        Place(window, 0, 0, 780, 900);
        Paint(window, "#1E2D48");

        var offline = Find(panel, "OfflineView");
        var connecting = Find(panel, "ConnectingView");
        var room = Find(panel, "LobbyRoomView");
        foreach (var view in new[] { offline, connecting, room })
            if (view != null) Place(view, 0, 0, 780, 900);

        Text(panel, "TitleText", "闇おせち - マルチプレイ", 0, 420, 750, 50, 30);

        // 接続前
        Text(offline, "NameLabel", "名前", -305, 350, 140, 44);
        Input(offline, "PlayerNameInput", "名前を入力", 80, 350, 590);
        Text(offline, "ModeLabel", "接続方法", -305, 295, 140, 44);
        Button(offline, "RelayModeButton", "オンライン（参加コード）", -15, 295, 400, 44);
        Button(offline, "DirectModeButton", "直接接続（IP）", 285, 295, 180, 44);
        Button(offline, "HostButton", "部屋を作る（ホスト）", 0, 230, 750, 60);

        var relay = Find(offline, "RelayFields");
        if (relay != null) Place(relay, 0, 160, 750, 44);
        Text(relay, "CodeLabel", "参加コード", -305, 0, 140, 44);
        Input(relay, "JoinCodeInput", "参加コードを入力", 15, 0, 460);

        var direct = Find(offline, "DirectFields");
        if (direct != null) Place(direct, 0, 160, 750, 44);
        Text(direct, "AddressLabel", "ホストIP", -305, 0, 140, 44);
        Input(direct, "AddressInput", "127.0.0.1", 15, 0, 460);
        Text(direct, "PortLabel", "ポート", -305, -60, 140, 44);
        Input(direct, "PortInput", "7777", 15, -60, 460);

        Button(offline, "JoinButton", "参加", 315, 160, 120, 44);
        Text(offline, "ModeNoteText", null, 0, 20, 750, 60, 16);
        Button(offline, "BuckButton", "タイトルに戻る", 0, -420, 750, 45);

        // 接続中
        Text(connecting, "Text (TMP)", "接続中…", 0, 350, 750, 50);
        Button(connecting, "CancelButton", "キャンセル", 0, -420, 750, 45);

        // 部屋
        Text(room, "LobbyInfoText", null, -70, 225, 610, 300);
        var info = Find(room, "LobbyInfoText");
        if (info != null && info.TryGetComponent<TMP_Text>(out var infoText)) infoText.alignment = TextAlignmentOptions.TopLeft;
        Button(room, "CopyCodeButton", "コピー", 315, 350, 120, 44);
        Button(room, "StartGameButton", "ゲーム開始", 0, 30, 750, 60);
        Text(room, "StartReasonText", null, 0, -30, 750, 40, 18);
        Button(room, "LeaveButton", "部屋を閉じる／退出する", 0, -420, 750, 45);

        // 共通
        Text(panel, "NoticeText", null, 0, -190, 750, 220, 16);
        Text(panel, "ErrorText", null, 0, -360, 750, 50, 18);
        var error = Find(panel, "ErrorText");
        if (error != null && error.TryGetComponent<TMP_Text>(out var errorText)) errorText.color = Hex("#FF9999");

        EditorSceneManager.MarkSceneDirty(panel.gameObject.scene);
        Debug.Log("ロビー画面を整列しました。");
    }

    private static RectTransform Find(Transform parent, string name)
    {
        if (parent == null) return null;
        foreach (var t in parent.GetComponentsInChildren<RectTransform>(true))
            if (t.name == name) return t;
        Debug.LogWarning($"{parent.name} に {name} がありません。");
        return null;
    }

    private static RectTransform Create(Transform parent, string name, System.Type component)
    {
        var go = new GameObject(name, typeof(RectTransform), component);
        Undo.RegisterCreatedObjectUndo(go, name);
        go.transform.SetParent(parent, false);
        go.layer = parent.gameObject.layer;
        return (RectTransform)go.transform;
    }

    private static void Place(RectTransform r, float x, float y, float w, float h)
    {
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
        r.anchoredPosition = new Vector2(x, y);
        r.sizeDelta = new Vector2(w, h);
        r.localScale = Vector3.one;
    }

    private static void Stretch(Transform t)
    {
        var r = (RectTransform)t;
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = r.offsetMax = Vector2.zero;
    }

    private static Color Hex(string hex)
    {
        ColorUtility.TryParseHtmlString(hex, out var c);
        return c;
    }

    private static void Paint(Transform t, string hex)
    {
        var image = t.GetComponent<Image>();
        if (image == null) image = Undo.AddComponent<Image>(t.gameObject);
        image.color = Hex(hex);
    }

    private static void Style(TMP_Text t, float size, Color color)
    {
        if (t == null) return;
        if (_font != null) t.font = _font;
        if (_white != null) t.fontSharedMaterial = _white;
        t.enableAutoSizing = false;
        t.fontSize = size;
        t.color = color;
    }

    // text が null のときは、実行中にコードが文字を入れる欄
    private static void Text(Transform parent, string name, string text, float x, float y, float w, float h, float size = 22)
    {
        if (parent == null) return;
        var r = parent.Find(name) as RectTransform;
        if (r == null && text != null) r = Create(parent, name, typeof(TextMeshProUGUI));
        if (r == null) r = Find(parent, name);
        if (r == null) return;

        Place(r, x, y, w, h);
        var label = r.GetComponent<TMP_Text>();
        if (label == null) return;
        Style(label, size, Color.white);
        label.alignment = TextAlignmentOptions.Left;
        label.raycastTarget = false;
        label.text = text ?? "";
    }

    private static void Button(Transform parent, string name, string text, float x, float y, float w, float h)
    {
        var r = Find(parent, name);
        if (r == null) return;
        Place(r, x, y, w, h);
        Paint(r, "#4C619A");
        var label = r.GetComponentInChildren<TMP_Text>(true);
        if (label == null) return;
        Stretch(label.transform);
        Style(label, 22, Color.white);
        label.alignment = TextAlignmentOptions.Center;
        label.text = text;
    }

    private static void Input(Transform parent, string name, string placeholder, float x, float y, float w)
    {
        var r = Find(parent, name);
        if (r == null) return;
        Place(r, x, y, w, 44);
        Paint(r, "#0F1424");
        var field = r.GetComponent<TMP_InputField>();
        if (field == null) return;
        Style(field.textComponent, 22, Color.white);
        if (field.placeholder is TMP_Text hint)
        {
            Style(hint, 20, Hex("#8890A8"));
            hint.text = placeholder;
        }
    }
}
#endif

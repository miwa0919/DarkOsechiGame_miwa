using DarkOsechi.UI;
using UnityEngine;

public class TitleSceneManager : MonoBehaviour
{
    [SerializeField] private LobbyPresenter _lobbyPresenter;

    public void OnStartButtonClicked()
    {
        // マルチプレイのロビー（部屋を作る/参加する）を開く。
        // ゲームシーンへの移動はホストが「ゲーム開始」したときに全員そろって行う。
        if (_lobbyPresenter != null)
        {
            _lobbyPresenter.OpenLobby();
            return;
        }

        // 未設定時のフォールバック（暫定運用するなら残す。本番では外す）
        Debug.LogWarning("LobbyPresenter is not assigned on TitleSceneManager.");
    }

    public void OnQuitButtonClicked()
    {
        QuitGame();
    }

    void QuitGame()
    {
#if UNITY_EDITOR
        // Unityエディターでの動作
        UnityEditor.EditorApplication.isPlaying = false;
#else
        // 実際のゲーム終了処理
        Application.Quit();
#endif
    }
}
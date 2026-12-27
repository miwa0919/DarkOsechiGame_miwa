using System.Collections.Generic;
using DarkOsechi.Core;
using DarkOsechi.Network;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnitySceneManager = UnityEngine.SceneManagement.SceneManager;

namespace DarkOsechi.UI
{
    public sealed class LobbyPresenter : MonoBehaviour
    {
        [Header("Panels")]
        [SerializeField] private CanvasGroup _titlePanel;
        [SerializeField] private CanvasGroup _lobbyPanel;
        [SerializeField] private GameObject _offlineView;
        [SerializeField] private GameObject _connectingView;
        [SerializeField] private GameObject _lobbyRoomView;

        [Header("Connect / Join")]
        [SerializeField] private TMP_InputField _playerNameInput;
        [SerializeField] private TMP_InputField _joinCodeInput;
        [SerializeField] private Button _hostButton;
        [SerializeField] private Button _joinButton;
        [SerializeField] private Button _cancelButton;
        [SerializeField] private Button _backToTitleButton;

        [Header("Lobby Room")]
        [SerializeField] private TMP_Text _lobbyInfoText;
        [SerializeField] private Button _startGameButton;
        [SerializeField] private Button _leaveButton;

        [Header("Error")]
        [SerializeField] private TMP_Text _errorText;

        private bool _isLobbyOpen;
        private bool _busy;
        private string _localError = "";
        private bool _initialized;

        private static OsechiNetwork Net => OsechiNetwork.Instance;

        private void Awake()
        {
            ShowTitle();
            BindEvents();
        }

        private void OnEnable() => UnitySceneManager.sceneLoaded += OnSceneLoaded;
        private void OnDisable() => UnitySceneManager.sceneLoaded -= OnSceneLoaded;

        private void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
        {
            if (scene.name == OsechiNetwork.TitleSceneName && Net != null && Net.Status != ConnectionStatus.Offline)
                OpenLobby();
        }

        private void Update()
        {
            if (Net == null) return;

            if (UnitySceneManager.GetActiveScene().name == OsechiNetwork.TitleSceneName &&
                Net.Status != ConnectionStatus.Offline &&
                !_isLobbyOpen)
            {
                OpenLobby();
            }

            if (_isLobbyOpen) Refresh();
        }

        public void OpenLobby()
        {
            _isLobbyOpen = true;
            _localError = "";
            SetPanelActive(_titlePanel, false);
            SetPanelActive(_lobbyPanel, true);

            if (!_initialized && Net != null)
            {
                _initialized = true;
                if (_playerNameInput != null)
                {
                    _playerNameInput.characterLimit = Protocol.MaxNameLength;
                    _playerNameInput.text = Net.PlayerName ?? "";
                }
            }

            Refresh();
        }

        public void ShowTitle()
        {
            _isLobbyOpen = false;
            SetPanelActive(_lobbyPanel, false);
            SetPanelActive(_titlePanel, true);
        }

        private void BindEvents()
        {
            if (_hostButton != null) _hostButton.onClick.AddListener(Host);
            if (_joinButton != null) _joinButton.onClick.AddListener(Join);
            if (_cancelButton != null) _cancelButton.onClick.AddListener(() => Net?.Stop());
            if (_backToTitleButton != null) _backToTitleButton.onClick.AddListener(ShowTitle);
            if (_leaveButton != null)
            {
                _leaveButton.onClick.AddListener(() =>
                {
                    OpenLobby();
                    Net?.Stop();
                });
            }
            if (_startGameButton != null)
            {
                _startGameButton.onClick.AddListener(() =>
                {
                    if (Net != null && !Net.HostStartGame(out var err))
                        _localError = err;
                });
            }
        }

        private async void Host()
        {
            if (Net == null || _busy) return;
            _localError = "";
            SyncName();

            if (RelaySessionConnector.IsAvailable)
            {
                _busy = true;
                try { await Net.StartHostRelayAsync(); }
                finally { _busy = false; }
            }
            else
            {
                Net.StartHostDirect(OsechiNetwork.DefaultPort);
            }
        }

        private async void Join()
        {
            if (Net == null || _busy) return;
            _localError = "";
            SyncName();

            string code = _joinCodeInput != null ? _joinCodeInput.text.Trim() : "";
            if (RelaySessionConnector.IsAvailable)
            {
                _busy = true;
                try { await Net.JoinRelayAsync(code); }
                finally { _busy = false; }
            }
            else
            {
                Net.StartClientDirect("127.0.0.1", OsechiNetwork.DefaultPort);
            }
        }

        private void SyncName()
        {
            if (_playerNameInput != null && Net != null)
                Net.PlayerName = _playerNameInput.text;
        }

        private void Refresh()
        {
            var status = Net.Status;
            bool offline = status == ConnectionStatus.Offline;
            bool connecting = status == ConnectionStatus.Connecting;
            bool inLobby = !offline && !connecting;

            if (_offlineView != null) _offlineView.SetActive(offline);
            if (_connectingView != null) _connectingView.SetActive(connecting);
            if (_lobbyRoomView != null) _lobbyRoomView.SetActive(inLobby);

            if (_hostButton != null) _hostButton.interactable = !_busy;
            if (_joinButton != null) _joinButton.interactable = !_busy;

            if (inLobby) RefreshRoom();

            if (_errorText != null)
            {
                string err = !string.IsNullOrEmpty(_localError) ? _localError : Net.LastError;
                _errorText.text = err ?? "";
                _errorText.gameObject.SetActive(!string.IsNullOrEmpty(err));
            }
        }

        private void RefreshRoom()
        {
            var lobby = Net.Client?.Lobby;
            bool isHost = Net.IsHost;

            if (_lobbyInfoText != null)
            {
                if (lobby == null)
                {
                    _lobbyInfoText.text = "ロビー情報を待っています…";
                }
                else
                {
                    var lines = new List<string>();
                    if (!string.IsNullOrEmpty(lobby.JoinCode))
                        lines.Add($"参加コード: {lobby.JoinCode}");
                    lines.Add($"参加者 {lobby.Players.Count}/{lobby.MaxPlayers}");
                    foreach (var p in lobby.Players)
                        lines.Add($"・{p.Name}{(p.IsHost ? "（ホスト）" : "")}");
                    _lobbyInfoText.text = string.Join("\n", lines);
                }
            }

            if (_startGameButton != null)
            {
                _startGameButton.gameObject.SetActive(isHost && Net.Host != null);
                if (isHost && Net.Host != null)
                    _startGameButton.interactable = Net.Host.CanStart(out _);
            }
        }

        private static void SetPanelActive(CanvasGroup panel, bool active)
        {
            if (panel == null) return;
            panel.gameObject.SetActive(active);
            panel.alpha = active ? 1f : 0f;
            panel.interactable = active;
            panel.blocksRaycasts = active;
        }
    }
}
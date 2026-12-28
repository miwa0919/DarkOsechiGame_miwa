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

        [Header("Connection Mode")]
        [SerializeField] private Button _relayModeButton;
        [SerializeField] private Button _directModeButton;
        [SerializeField] private GameObject _relayFields;
        [SerializeField] private GameObject _directFields;
        [SerializeField] private TMP_InputField _addressInput;
        [SerializeField] private TMP_InputField _portInput;
        [SerializeField] private TMP_Text _modeNoteText;

        [Header("Lobby Room Extra")]
        [SerializeField] private Button _copyCodeButton;
        [SerializeField] private TMP_Text _startReasonText;
        [SerializeField] private TMP_Text _noticeText;

        [Header("Error")]
        [SerializeField] private TMP_Text _errorText;

        [Header("Test")]
        [Tooltip("テスト用：人数が足りなくても開始できる（完成版ではオフにする）")]
        [SerializeField] private bool _allowUnderMinPlayers;

        private bool _useDirect;
        private ushort _hostPort = OsechiNetwork.DefaultPort;
        private bool _isLobbyOpen;
        private bool _busy;
        private string _localError = "";
        private bool _initialized;

        private static OsechiNetwork Net => OsechiNetwork.Instance;

        private void Awake()
        {
            _useDirect = !RelaySessionConnector.IsAvailable;
            if (_addressInput != null) _addressInput.text = "127.0.0.1";
            if (_portInput != null) _portInput.text = OsechiNetwork.DefaultPort.ToString();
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
            if (_relayModeButton != null) _relayModeButton.onClick.AddListener(() => _useDirect = false);
            if (_directModeButton != null) _directModeButton.onClick.AddListener(() => _useDirect = true);
            if (_copyCodeButton != null)
                _copyCodeButton.onClick.AddListener(() => GUIUtility.systemCopyBuffer = Net?.Client.Lobby?.JoinCode ?? "");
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

            if (!_useDirect)
            {
                _busy = true;
                try { await Net.StartHostRelayAsync(); }
                finally { _busy = false; }
            }
            else if (TryGetPort(out var port))
            {
                _hostPort = port;
                Net.StartHostDirect(port);
            }
        }

        private async void Join()
        {
            if (Net == null || _busy) return;
            _localError = "";
            SyncName();

            if (!_useDirect)
            {
                string code = _joinCodeInput != null ? _joinCodeInput.text.Trim() : "";
                _busy = true;
                try { await Net.JoinRelayAsync(code); }
                finally { _busy = false; }
            }
            else if (TryGetPort(out var port))
            {
                string address = _addressInput != null ? _addressInput.text : "127.0.0.1";
                Net.StartClientDirect(address, port);
            }
        }

        private bool TryGetPort(out ushort port)
        {
            port = OsechiNetwork.DefaultPort;
            if (_portInput == null) return true;
            if (ushort.TryParse(_portInput.text, out port) && port > 0) return true;
            _localError = "ポート番号が正しくありません";
            return false;
        }

        private void SyncName()
        {
            if (_playerNameInput != null && Net != null)
                Net.PlayerName = _playerNameInput.text;
        }

        private void Refresh()
        {
            if (Net == null) return;

            var status = Net.Status;
            bool offline = status == ConnectionStatus.Offline;
            bool connecting = status == ConnectionStatus.Connecting;
            bool inLobby = !offline && !connecting;

            if (_offlineView != null) _offlineView.SetActive(offline);
            if (_connectingView != null) _connectingView.SetActive(connecting);
            if (_lobbyRoomView != null) _lobbyRoomView.SetActive(inLobby);

            if (_hostButton != null) _hostButton.interactable = !_busy;
            if (_joinButton != null) _joinButton.interactable = !_busy;

            // 選択中の方式のボタンは押せない状態にして見分ける
            if (_relayModeButton != null) _relayModeButton.interactable = _useDirect && !_busy && RelaySessionConnector.IsAvailable;
            if (_directModeButton != null) _directModeButton.interactable = !_useDirect && !_busy;
            if (_relayFields != null) _relayFields.SetActive(!_useDirect);
            if (_directFields != null) _directFields.SetActive(_useDirect);
            if (_modeNoteText != null) _modeNoteText.text = RelaySessionConnector.UnavailableReason;
            if (_noticeText != null) _noticeText.text = string.Join("\n", Net.Client.Notices);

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
                    if (lobby.GameInProgress) lines.Add("ゲーム進行中");
                    if (isHost && !Net.UsingRelay)
                        lines.Add($"直接接続でホスト中（ポート {_hostPort}）。参加する人はこのPCのIPを入力してください。");
                    _lobbyInfoText.text = string.Join("\n", lines);
                }
            }

            if (_copyCodeButton != null)
                _copyCodeButton.gameObject.SetActive(!string.IsNullOrEmpty(lobby?.JoinCode));

            string reason = isHost ? "" : "ホストの開始を待っています…";

            if (_startGameButton != null)
            {
                _startGameButton.gameObject.SetActive(isHost && Net.Host != null);
                if (isHost && Net.Host != null)
                {
                    Net.AllowUnderMinPlayers = _allowUnderMinPlayers;
                    Net.Host.AllowUnderMinPlayers = _allowUnderMinPlayers;
                    _startGameButton.interactable = Net.Host.CanStart(out var why);
                    reason = why ?? "";
                }
            }

            if (_startReasonText != null) _startReasonText.text = reason;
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

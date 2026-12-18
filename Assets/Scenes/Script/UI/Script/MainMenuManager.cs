using System;
using System.Collections;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Networking.Transport.Relay;
using Unity.Services.Core;
using Unity.Services.Authentication;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using TMPro;

public class MainMenuManager : MonoBehaviour
{
    // Ini kode buat nyimpan pilihan mode game dan level bot biar kebaca di scene papan catur
    public enum MatchMode { Local2P, VsBot, Multiplayer }
    public static MatchMode SelectedMatchMode = MatchMode.Local2P;
    public static int SelectedBotSkillLevel = 5;

    // Ini kode buat nyambungin panel menu utama, panel multiplayer, dan panel offline
    // Ini kode buat nyambungin panel menu utama, pilihan multiplayer, ruang tunggu, dan offline
    [Header("Panel UI (Landscape & Portrait)")]
    public GameObject mainPanel;
    public GameObject mainPanelPortrait;
    public GameObject multiplayerChoicePanel;
    public GameObject multiplayerChoicePanelPortrait;
    public GameObject multiplayerPanel;
    public GameObject multiplayerPanelPortrait;
    public GameObject offlinePanel;
    public GameObject offlinePanelPortrait;
    
    // Ini kode buat ngatur slider dan teks level kesulitan bot Stockfish
    [Header("Mode Offline & Bot Stockfish (Landscape)")]
    public Slider difficultySlider;
    public TextMeshProUGUI difficultyLabelText;

    [Header("Mode Offline & Bot Stockfish (Portrait)")]
    public Slider difficultySliderPortrait;
    public TextMeshProUGUI difficultyLabelTextPortrait;

    [Header("Mode Online & Lokal (Landscape)")]
    public Image multiplayerPanelImage;
    public Sprite onlineModeSprite;
    public Sprite localModeSprite;

    [Header("Mode Online & Lokal (Portrait)")]
    public Image multiplayerPanelImagePortrait;
    public Sprite onlineModeSpritePortrait;
    public Sprite localModeSpritePortrait;

    // Ini kode buat nyambungin tombol ganti mode, kolom input, dan tombol buat/gabung room
    [Header("Input & Tombol Jaringan (Landscape)")]
    public Button modeSwitchButton;
    public TextMeshProUGUI modeSwitchText;
    public TMP_InputField ipInputField;
    public Button hostButton;
    public Button joinButton;

    [Header("Input & Tombol Jaringan (Portrait)")]
    public Button modeSwitchButtonPortrait;
    public TextMeshProUGUI modeSwitchTextPortrait;
    public TMP_InputField ipInputFieldPortrait;
    public Button hostButtonPortrait;
    public Button joinButtonPortrait;

    // Ini kode buat nampilin teks informasi status di ruang tunggu
    [Header("Teks Status Multiplayer")]
    public TextMeshProUGUI statusText;
    public TextMeshProUGUI statusTextPortrait;

    [Header("Switch Mode Multiplayer")]
    public Image gambarTombolMode;
    public Sprite spriteModeOnline;
    public Sprite spriteLocalMode;

    // Ini kode pengaturan sinyal pencarian otomatis khusus mode Lokal Wi-Fi/Hotspot
    private const int DiscoveryPort = 47777;
    private const string DiscoveryMessage = "CHESSPIXEL_HOST_READY";

    private UdpClient udpSender;
    private UdpClient udpListener;
    private Coroutine broadcastCoroutine;
    private Coroutine listenTimeoutCoroutine;

    private enum MenuScreen { Main, Offline, MultiplayerChoice, Multiplayer }

    private volatile string discoveredHostIp = null;
    private bool isOnlineMode = true;
    private bool isStartingMatch = false;
    private int networkRequestVersion = 0;
    private bool isPortraitLayout = false;
    private MenuScreen currentScreen = MenuScreen.Main;
    private string lastStatusMessage = "";
    private bool networkButtonsInteractable = true;

    private GameObject ActiveMainPanel => (isPortraitLayout && mainPanelPortrait != null) ? mainPanelPortrait : mainPanel;
    private GameObject ActiveMultiplayerChoicePanel => (isPortraitLayout && multiplayerChoicePanelPortrait != null) ? multiplayerChoicePanelPortrait : multiplayerChoicePanel;
    private GameObject ActiveMultiplayerPanel => (isPortraitLayout && multiplayerPanelPortrait != null) ? multiplayerPanelPortrait : multiplayerPanel;
    private GameObject ActiveOfflinePanel => (isPortraitLayout && offlinePanelPortrait != null) ? offlinePanelPortrait : offlinePanel;

    private Slider ActiveDifficultySlider => (isPortraitLayout && difficultySliderPortrait != null) ? difficultySliderPortrait : difficultySlider;
    private TextMeshProUGUI ActiveDifficultyLabelText => (isPortraitLayout && difficultyLabelTextPortrait != null) ? difficultyLabelTextPortrait : difficultyLabelText;

    private Image ActiveMultiplayerPanelImage => (isPortraitLayout && multiplayerPanelImagePortrait != null) ? multiplayerPanelImagePortrait : multiplayerPanelImage;
    private Sprite ActiveOnlineModeSprite => isPortraitLayout ? onlineModeSpritePortrait : onlineModeSprite; 
    private Sprite ActiveLocalModeSprite  => isPortraitLayout ? localModeSpritePortrait  : localModeSprite;

    private Button ActiveModeSwitchButton => (isPortraitLayout && modeSwitchButtonPortrait != null) ? modeSwitchButtonPortrait : modeSwitchButton;
    private TextMeshProUGUI ActiveModeSwitchText => (isPortraitLayout && modeSwitchTextPortrait != null) ? modeSwitchTextPortrait : modeSwitchText;
    private TMP_InputField ActiveIpInputField => (isPortraitLayout && ipInputFieldPortrait != null) ? ipInputFieldPortrait : ipInputField;
    private Button ActiveHostButton => (isPortraitLayout && hostButtonPortrait != null) ? hostButtonPortrait : hostButton;
    private Button ActiveJoinButton => (isPortraitLayout && joinButtonPortrait != null) ? joinButtonPortrait : joinButton;
    private TextMeshProUGUI ActiveStatusText => (isPortraitLayout && statusTextPortrait != null) ? statusTextPortrait : statusText;

    // Ini kode buat nyiapin status awal dan nyambungin pemantau pemain masuk/keluar
    void Start()
    {
        UpdateStatus("");

        if (NetworkManager.Singleton != null)
        {
            NetworkManager.Singleton.OnClientConnectedCallback += OnClientConnected;
            NetworkManager.Singleton.OnClientDisconnectCallback += OnClientDisconnected;
        }
    }

    // Ini kode buat otomatis nyambungin Client begitu IP Host ketangkep di mode Lokal
    void Update()
    {
        if (!Application.isMobilePlatform)
        {
            bool portraitNow = Screen.height > Screen.width;
            if (portraitNow != isPortraitLayout)
            {
                ApplyLayoutOrientation(portraitNow);
            }
        }

        if (!string.IsNullOrEmpty(discoveredHostIp))
        {
            string targetIp = discoveredHostIp;
            discoveredHostIp = null;

            StopDiscovery();

            TMP_InputField activeInput = ActiveIpInputField;
            if (activeInput != null)
            {
                activeInput.text = targetIp;
            }

            ConnectLocalClientToIp(targetIp);
        }
    }

    // Ini kode buat matiin sinyal pencarian jaringan pas pindah scene atau tutup game
    void OnDestroy()
    {
        networkRequestVersion++;
        StopDiscovery();

        if (NetworkManager.Singleton != null)
        {
            NetworkManager.Singleton.OnClientConnectedCallback -= OnClientConnected;
            NetworkManager.Singleton.OnClientDisconnectCallback -= OnClientDisconnected;
        }
    }
    
    void Awake()
    {
        // Ngecek apakah dibuka di HP atau layar lagi posisi berdiri di Editor
        bool modePortrait = Application.isMobilePlatform || Screen.height > Screen.width;
        if (Application.isMobilePlatform)
        {
            Screen.orientation = ScreenOrientation.Portrait;
        }

        ApplyLayoutOrientation(modePortrait, force: true);
    }

    private void ApplyLayoutOrientation(bool portrait, bool force = false)
    {
        if (!force && isPortraitLayout == portrait) return;

        string currentIpText = (!force && ActiveIpInputField != null) ? ActiveIpInputField.text : "";

        isPortraitLayout = portrait;

        CanvasScaler scaler = GetComponentInParent<CanvasScaler>();
        if (scaler != null)
        {
            scaler.referenceResolution = isPortraitLayout ? new Vector2(1080f, 1920f) : new Vector2(1920f, 1080f);
        }

        ShowOnlyScreen(currentScreen);

        if (currentScreen == MenuScreen.Offline)
        {
            SyncDifficultySliderUI();
        }
        else if (currentScreen == MenuScreen.Multiplayer)
        {
            if (ActiveIpInputField != null)
            {
                ActiveIpInputField.text = currentIpText;
            }
            string preservedStatus = lastStatusMessage;
            RefreshModeUI();
            if (!force && !string.IsNullOrEmpty(preservedStatus))
            {
                UpdateStatus(preservedStatus);
            }
            SetNetworkButtonsInteractable(networkButtonsInteractable);
        }
    }

    private void ShowOnlyScreen(MenuScreen screen)
    {
        currentScreen = screen;

        SetPanelActive(mainPanel, false);
        SetPanelActive(mainPanelPortrait, false);
        SetPanelActive(multiplayerChoicePanel, false);
        SetPanelActive(multiplayerChoicePanelPortrait, false);
        SetPanelActive(multiplayerPanel, false);
        SetPanelActive(multiplayerPanelPortrait, false);
        SetPanelActive(offlinePanel, false);
        SetPanelActive(offlinePanelPortrait, false);

        switch (screen)
        {
            case MenuScreen.Main:
                SetPanelActive(ActiveMainPanel, true);
                break;
            case MenuScreen.Offline:
                SetPanelActive(ActiveOfflinePanel, true);
                break;
            case MenuScreen.MultiplayerChoice:
                SetPanelActive(ActiveMultiplayerChoicePanel, true);
                break;
            case MenuScreen.Multiplayer:
                SetPanelActive(ActiveMultiplayerPanel, true);
                break;
        }
    }

    private static void SetPanelActive(GameObject panel, bool active)
    {
        if (panel != null && panel.activeSelf != active)
        {
            panel.SetActive(active);
        }
    }

    private void SyncDifficultySliderUI()
    {
        Slider slider = ActiveDifficultySlider;
        if (slider != null)
        {
            slider.wholeNumbers = true;
            slider.minValue = 0;
            slider.maxValue = 20;
            slider.SetValueWithoutNotify(SelectedBotSkillLevel);
            OnDifficultySliderChanged(slider.value);
        }
        else
        {
            OnDifficultySliderChanged(SelectedBotSkillLevel);
        }
    }

    // =========================================================================
    // BAGIAN 1: NAVIGASI MENU OFFLINE & SLIDER LEVEL BOT STOCKFISH
    // =========================================================================

    // Ini kode buat buka dan tutup panel pilihan 1 VS 1 atau Lawan Bot
    public void PlayGame() => StartLocal2PGame();

    public void OpenOfflinePanel()
    {
        ShowOnlyScreen(MenuScreen.Offline);
        SyncDifficultySliderUI();
    }

    public void GantiModeMultiplayer()
    {
        ToggleMultiplayerMode();
    }

    public void BackFromOfflinePanel()
    {
        ShowOnlyScreen(MenuScreen.Main);
    }

    // Ini kode buat ngubah teks dan warna tingkat kesulitan bot pas slider digeser
    public void OnDifficultySliderChanged(float value)
    {
        int level = Mathf.RoundToInt(value);
        SelectedBotSkillLevel = level;

        TextMeshProUGUI label = ActiveDifficultyLabelText;
        if (label == null) return;

        if (level <= 4)
        {
            label.text = $"Level {level} : ANAK ANAK";
            label.color = Color.green;
        }
        else if (level <= 10)
        {
            label.text = $"Level {level} : REMAJA";
            label.color = Color.yellow;
        }
        else if (level <= 16)
        {
            label.text = $"Level {level} : BAPACK TONGRONGAN JIR";
            label.color = new Color(1f, 0.5f, 0f);
        }
        else if (level <= 19)
        {
            label.text = $"Level {level} : LAU DEWA KIPAS MPRUY";
            label.color = Color.red;
        }
        else
        {
            label.text = "Level 20 : LAWAN ANIES GAMBIT";
            label.color = new Color(0.85f, 0.4f, 1f);
        }
    }

    // Ini kode buat masuk ke papan catur mode 2 Pemain di satu perangkat
    public void StartLocal2PGame()
    {
        SelectedMatchMode = MatchMode.Local2P;
        SceneManager.LoadScene("SampleScene");
    }

    // Ini kode buat nutup ruang tunggu dan balik ke pilihan Online/Local
    public void BackToMainMenu()
    {
        networkRequestVersion++;
        StopDiscovery();
        isStartingMatch = false;

        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
        {
            NetworkManager.Singleton.Shutdown();
        }

        SetNetworkButtonsInteractable(true);
        UpdateStatus("");

        if (ActiveMultiplayerChoicePanel != null) ShowOnlyScreen(MenuScreen.MultiplayerChoice);
        else ShowOnlyScreen(MenuScreen.Main);
    }

    // Ini kode buat masuk ke papan catur mode Lawan Bot Stockfish tanpa butuh kuota
    public void StartVsBotGame()
    {
        SelectedMatchMode = MatchMode.VsBot;
        Slider slider = ActiveDifficultySlider;
        if (slider != null)
        {
            SelectedBotSkillLevel = Mathf.RoundToInt(slider.value);
        }
        SceneManager.LoadScene("SampleScene");
    }

    // BAGIAN 2: SAKELAR MODE (ONLINE VS LOKAL) & RUANG TUNGGU LOBBY

    // Ini kode buat buka panel Multiplayer dan langsung nyetel tampilan mode aktif
    public void OpenMultiplayerPanel()
    {
        ShowOnlyScreen(MenuScreen.Multiplayer);
        RefreshModeUI();
    }

    // Ini kode buat gonta-ganti antara jalur Online pakai kuota dan Lokal pakai Hotspot
    public void ToggleMultiplayerMode()
    {
        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening) return;

        isOnlineMode = !isOnlineMode;
        if (ipInputField != null) ipInputField.text = "";
        if (ipInputFieldPortrait != null) ipInputFieldPortrait.text = "";
        RefreshModeUI();
    }

    // Ini kode buat ngubah tulisan tombol dan petunjuk kolom input sesuai jalur yang dipilih
    private void RefreshModeUI()
    {
        Image panelImg = ActiveMultiplayerPanelImage;
        TextMeshProUGUI switchTxt = ActiveModeSwitchText;

        if (isOnlineMode)
        {
            if (panelImg != null && ActiveOnlineModeSprite != null) panelImg.sprite = ActiveOnlineModeSprite;
            if (gambarTombolMode != null && spriteModeOnline != null) gambarTombolMode.sprite = spriteModeOnline;
            if (switchTxt != null) switchTxt.text = "Mode: Online";
            SetInputPlaceholder("Masukkan Kode Room...");
            UpdateStatus("Mode Online aktif (Pakai kuota / Wi-Fi)");
        }
        else
        {
            if (panelImg != null && ActiveLocalModeSprite != null) panelImg.sprite = ActiveLocalModeSprite;
            if (gambarTombolMode != null && spriteLocalMode != null) gambarTombolMode.sprite = spriteLocalMode;
            if (switchTxt != null) switchTxt.text = "Mode: Lokal";
            SetInputPlaceholder("IP Host (Kosong = Otomatis)");
            UpdateStatus("Mode Lokal aktif (Satu Wi-Fi / Hotspot)");
        }
    }

    // Ini kode buat otomatis narik kedua pemain masuk ke papan catur begitu ruang tunggu penuh 2/2
    private void OnClientConnected(ulong clientId)
    {
        if (NetworkManager.Singleton == null) return;

        if (NetworkManager.Singleton.IsServer && !isStartingMatch)
        {
            int totalPlayers = NetworkManager.Singleton.ConnectedClientsIds.Count;
            if (totalPlayers >= 2)
            {
                isStartingMatch = true;
                StopDiscovery();
                UpdateStatus("Ruang Tunggu Penuh (2/2)! Memulai game...");
                StartCoroutine(LoadGameSceneNextFrame());
            }
        }
    }

    // Ini kode buat pindah scene serentak di frame berikutnya setelah lawan siap
    private IEnumerator LoadGameSceneNextFrame()
    {
        yield return null;
        NetworkManager.Singleton.SceneManager.LoadScene("SampleScene", LoadSceneMode.Single);
    }

    // Ini kode buat ngasih tau Client kalau koneksi gagal atau terputus dari Host
    private void OnClientDisconnected(ulong clientId)
    {
        if (NetworkManager.Singleton != null && !NetworkManager.Singleton.IsServer)
        {
            UpdateStatus("Koneksi gagal atau terputus dari Host.");
            SetNetworkButtonsInteractable(true);
        }
    }

    // Ini kode tombol Create: milih bikin room Online Relay atau room Lokal IP
    public async void StartHostGame()
    {
        if (NetworkManager.Singleton == null) return;

        int requestVersion = ++networkRequestVersion;
        SelectedMatchMode = MatchMode.Multiplayer;
        StopDiscovery();
        isStartingMatch = false;
        SetNetworkButtonsInteractable(false);

        if (isOnlineMode)
        {
            await StartOnlineRelayHost(requestVersion);
        }
        else
        {
            StartLocalHotspotHost();
        }
    }

    // Ini kode tombol Join: milih gabung lewat Kode Room Online atau IP Lokal
    public async void StartClientGame()
    {
        if (NetworkManager.Singleton == null) return;

        int requestVersion = ++networkRequestVersion;
        SelectedMatchMode = MatchMode.Multiplayer;
        StopDiscovery();
        SetNetworkButtonsInteractable(false);

        if (isOnlineMode)
        {
            await StartOnlineRelayClient(requestVersion);
        }
        else
        {
            StartLocalHotspotClient();
        }
    }

    // Ini kode buat nyalain layanan online Unity dan login anonim sebelum bikin/gabung room
    private async System.Threading.Tasks.Task<bool> EnsureUnityServicesReady()
    {
        if (Application.internetReachability == NetworkReachability.NotReachable)
        {
            UpdateStatus("Gagal: Kuota internet atau Wi-Fi mati.");
            return false;
        }

        if (UnityServices.State != ServicesInitializationState.Initialized)
        {
            await UnityServices.InitializeAsync();
        }

        if (!AuthenticationService.Instance.IsSignedIn)
        {
            await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }

        return true;
    }

    // Ini kode buat Host bikin room online di server Unity Relay dan dapetin Kode Room 6 digit
    private async System.Threading.Tasks.Task StartOnlineRelayHost(int requestVersion)
    {
        try
        {
            UpdateStatus("Menghubungkan ke server online...");
            if (!await EnsureUnityServicesReady())
            {
                if (requestVersion == networkRequestVersion) SetNetworkButtonsInteractable(true);
                return;
            }
            if (requestVersion != networkRequestVersion || this == null) return;

            Allocation allocation = await RelayService.Instance.CreateAllocationAsync(1);
            if (requestVersion != networkRequestVersion || this == null) return;

            string joinCode = await RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId);
            if (requestVersion != networkRequestVersion || this == null) return;

            // Ini kode buat nyari alamat server Relay yang pakai jalur aman (dtls)
            RelayServerEndpoint endpoint = null;
            foreach (var ep in allocation.ServerEndpoints)
            {
                if (ep.ConnectionType == "dtls") { endpoint = ep; break; }
            }
            if (endpoint == null) throw new Exception("Endpoint Relay DTLS tidak ditemukan.");

            // Ini kode buat masukin data server, port, dan kunci keamanan ke UnityTransport
            UnityTransport transport = NetworkManager.Singleton.GetComponent<UnityTransport>();
            transport.SetRelayServerData(new RelayServerData(
                endpoint.Host,
                (ushort)endpoint.Port,
                allocation.AllocationIdBytes,
                allocation.ConnectionData,
                allocation.ConnectionData,
                allocation.Key,
                true
            ));
            
            if (NetworkManager.Singleton.StartHost())
            {
                UpdateStatus($"Ruang Tunggu Online (1/2 Pemain)\nKode Room: {joinCode}\nMenunggu lawan masuk...");
            }
            else
            {
                UpdateStatus("Gagal membuka room online.");
                SetNetworkButtonsInteractable(true);
            }
        }
        catch (Exception e)
        {
            UpdateStatus("Koneksi online gagal: " + e.Message);
            SetNetworkButtonsInteractable(true);
        }
    }

    // Ini kode buat Client masuk ke ruang tunggu online pakai Kode Room 6 digit dari Host
    private async System.Threading.Tasks.Task StartOnlineRelayClient(int requestVersion)
    {
        TMP_InputField activeInput = ActiveIpInputField;
        string joinCode = (activeInput != null) ? activeInput.text.Trim().ToUpper() : "";
        if (string.IsNullOrEmpty(joinCode))
        {
            UpdateStatus("Ketik Kode Room dari Host terlebih dahulu.");
            SetNetworkButtonsInteractable(true);
            return;
        }

        try
        {
            UpdateStatus($"Mencari Ruang Tunggu {joinCode}...");
            if (!await EnsureUnityServicesReady())
            {
                if (requestVersion == networkRequestVersion) SetNetworkButtonsInteractable(true);
                return;
            }
            if (requestVersion != networkRequestVersion || this == null) return;

            JoinAllocation joinAllocation = await RelayService.Instance.JoinAllocationAsync(joinCode);
            if (requestVersion != networkRequestVersion || this == null) return;

            // Ini kode buat nyari alamat server Relay tujuan milik Host
            RelayServerEndpoint endpoint = null;
            foreach (var ep in joinAllocation.ServerEndpoints)
            {
                if (ep.ConnectionType == "dtls") { endpoint = ep; break; }
            }
            if (endpoint == null) throw new Exception("Endpoint Relay DTLS tidak ditemukan.");

            // Ini kode buat nyambungin Client ke ruang tunggu Host pakai kunci Relay
            UnityTransport transport = NetworkManager.Singleton.GetComponent<UnityTransport>();
            transport.SetRelayServerData(new RelayServerData(
                endpoint.Host,
                (ushort)endpoint.Port,
                joinAllocation.AllocationIdBytes,
                joinAllocation.ConnectionData,
                joinAllocation.HostConnectionData,
                joinAllocation.Key,
                true
            ));

            if (NetworkManager.Singleton.StartClient())
            {
                UpdateStatus("Berhasil terhubung! Masuk ke papan...");
            }
            else
            {
                UpdateStatus("Gagal bergabung ke room online.");
                SetNetworkButtonsInteractable(true);
            }
        }
        catch (Exception)
        {
            UpdateStatus("Kode Room salah atau koneksi internet terputus.");
            SetNetworkButtonsInteractable(true);
        }
    }

    // Ini kode buat Host bikin room lokal di jaringan Wi-Fi atau Hotspot tanpa kuota
    private void StartLocalHotspotHost()
    {
        UnityTransport transport = NetworkManager.Singleton.GetComponent<UnityTransport>();
        transport.SetConnectionData("0.0.0.0", 7777, "0.0.0.0");

        if (NetworkManager.Singleton.StartHost())
        {
            string localIp = GetBestLocalIPAddress();
            UpdateStatus($"Ruang Tunggu Lokal (1/2 Pemain)\nIP Host: {localIp}\nMenunggu lawan masuk...");
            broadcastCoroutine = StartCoroutine(BroadcastHostPresence());
        }
        else
        {
            UpdateStatus("Gagal membuat room lokal.");
            SetNetworkButtonsInteractable(true);
        }
    }

    // Ini kode buat Client gabung ke room lokal pakai IP manual atau scan otomatis
    private void StartLocalHotspotClient()
    {
        TMP_InputField activeInput = ActiveIpInputField;
        string manualIp = (activeInput != null) ? activeInput.text.Trim() : "";

        if (!string.IsNullOrEmpty(manualIp))
        {
            ConnectLocalClientToIp(manualIp);
        }
        else
        {
            UpdateStatus("Memindai room di Wi-Fi / Hotspot...");
            StartListeningForHost();
        }
    }

    // Ini kode buat nyambungin Client langsung ke alamat IP Host di jaringan lokal
    private void ConnectLocalClientToIp(string ipAddress)
    {
        UpdateStatus($"Menghubungkan ke {ipAddress}...");

        UnityTransport transport = NetworkManager.Singleton.GetComponent<UnityTransport>();
        transport.SetConnectionData(ipAddress, 7777);

        if (!NetworkManager.Singleton.StartClient())
        {
            UpdateStatus("Gagal memulai koneksi Client lokal.");
            SetNetworkButtonsInteractable(true);
        }
    }

    // Ini kode buat Host nyebarin sinyal keberadaan room di jaringan lokal tiap 0.5 detik
    private IEnumerator BroadcastHostPresence()
    {
        try
        {
            udpSender = new UdpClient();
            udpSender.EnableBroadcast = true;
        }
        catch { yield break; }

        byte[] data = Encoding.UTF8.GetBytes(DiscoveryMessage);
        IPEndPoint broadcastEndPoint = new IPEndPoint(IPAddress.Broadcast, DiscoveryPort);
        IPEndPoint loopbackEndPoint = new IPEndPoint(IPAddress.Loopback, DiscoveryPort);

        while (NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer && !isStartingMatch)
        {
            try
            {
                udpSender.Send(data, data.Length, broadcastEndPoint);
                udpSender.Send(data, data.Length, loopbackEndPoint);
            }
            catch { }

            yield return new WaitForSeconds(0.5f);
        }
    }

    // Ini kode buat Client nyari sinyal room lokal selama maksimal 6 detik
    private void StartListeningForHost()
    {
        try
        {
            udpListener = new UdpClient(DiscoveryPort);
            udpListener.EnableBroadcast = true;
            udpListener.BeginReceive(OnUdpDataReceived, null);
            listenTimeoutCoroutine = StartCoroutine(DiscoveryTimeoutRoutine(6f));
        }
        catch (Exception e)
        {
            UpdateStatus("Gagal memindai jaringan: " + e.Message);
            SetNetworkButtonsInteractable(true);
        }
    }

    // Ini kode buat nangkep alamat IP Host pas paket sinyal UDP masuk
    private void OnUdpDataReceived(IAsyncResult result)
    {
        if (udpListener == null) return;

        try
        {
            IPEndPoint remoteEndPoint = new IPEndPoint(IPAddress.Any, DiscoveryPort);
            byte[] receivedBytes = udpListener.EndReceive(result, ref remoteEndPoint);
            string message = Encoding.UTF8.GetString(receivedBytes);

            if (message == DiscoveryMessage)
            {
                discoveredHostIp = remoteEndPoint.Address.ToString();
            }
            else if (udpListener != null)
            {
                udpListener.BeginReceive(OnUdpDataReceived, null);
            }
        }
        catch { }
    }

    // Ini kode batas waktu kalau sinyal room lokal nggak ketemu di Wi-Fi/Hotspot
    private IEnumerator DiscoveryTimeoutRoutine(float timeoutSeconds)
    {
        yield return new WaitForSeconds(timeoutSeconds);

        if (string.IsNullOrEmpty(discoveredHostIp))
        {
            StopDiscovery();
            UpdateStatus("Room tidak ditemukan. Cek Hotspot atau ketik IP Host.");
            SetNetworkButtonsInteractable(true);
        }
    }

    // Ini kode buat matiin semua pemancar dan penerima sinyal UDP
    private void StopDiscovery()
    {
        if (broadcastCoroutine != null) { StopCoroutine(broadcastCoroutine); broadcastCoroutine = null; }
        if (listenTimeoutCoroutine != null) { StopCoroutine(listenTimeoutCoroutine); listenTimeoutCoroutine = null; }
        if (udpSender != null) { try { udpSender.Close(); } catch { } udpSender = null; }
        if (udpListener != null) { try { udpListener.Close(); } catch { } udpListener = null; }
    }

    // Ini kode buat nyari alamat IP asli Hotspot/Wi-Fi HP Android biar nggak nyangkut di 127.0.0.1
    private string GetBestLocalIPAddress()
    {
        string fallbackIp = "192.168.43.1";
        try
        {
            foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up) continue;
                if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;

                foreach (UnicastIPAddressInformation ipInfo in ni.GetIPProperties().UnicastAddresses)
                {
                    if (ipInfo.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(ipInfo.Address))
                    {
                        string ipStr = ipInfo.Address.ToString();
                        if (ipStr.StartsWith("192.168.")) return ipStr;
                        fallbackIp = ipStr;
                    }
                }
            }
        }
        catch { }
        return fallbackIp;
    }

    // Ini kode pembantu buat ngatur tombol, placeholder teks input, status, dan keluar game
    private void SetNetworkButtonsInteractable(bool state)
    {
        networkButtonsInteractable = state;
        if (hostButton != null) hostButton.interactable = state;
        if (joinButton != null) joinButton.interactable = state;
        if (modeSwitchButton != null) modeSwitchButton.interactable = state;
        if (hostButtonPortrait != null) hostButtonPortrait.interactable = state;
        if (joinButtonPortrait != null) joinButtonPortrait.interactable = state;
        if (modeSwitchButtonPortrait != null) modeSwitchButtonPortrait.interactable = state;
    }

    private void SetInputPlaceholder(string text)
    {
        if (ipInputField != null && ipInputField.placeholder is TextMeshProUGUI placeholderTmp)
        {
            placeholderTmp.text = text;
        }
        if (ipInputFieldPortrait != null && ipInputFieldPortrait.placeholder is TextMeshProUGUI placeholderPortraitTmp)
        {
            placeholderPortraitTmp.text = text;
        }
    }

    private void UpdateStatus(string msg)
    {
        lastStatusMessage = msg;
        if (statusText != null) statusText.text = msg;
        if (statusTextPortrait != null) statusTextPortrait.text = msg;
    }

    public void QuitGame()
    {
        Application.Quit();
    }

    // Ini kode buat buka panel pilihan antara Online Mode atau Local Mode
    public void OpenMultiplayerChoicePanel()
    {
        ShowOnlyScreen(MenuScreen.MultiplayerChoice);
    }

    // Ini kode buat balik dari pilihan Online/Local ke menu utama
    public void BackFromMultiplayerChoicePanel()
    {
        ShowOnlyScreen(MenuScreen.Main);
    }

    // Ini kode pas klik Online Mode: nyalain jalur kuota lalu buka ruang tunggu
    public void OpenOnlineMultiplayer()
    {
        isOnlineMode = true;
        if (ipInputField != null) ipInputField.text = "";
        if (ipInputFieldPortrait != null) ipInputFieldPortrait.text = "";
        ShowOnlyScreen(MenuScreen.Multiplayer);
        RefreshModeUI();
    }

    // Ini kode pas klik Local Mode: nyalain jalur Hotspot lalu buka ruang tunggu
    public void OpenLocalMultiplayer()
    {
        isOnlineMode = false;
        if (ipInputField != null) ipInputField.text = "";
        if (ipInputFieldPortrait != null) ipInputFieldPortrait.text = "";
        ShowOnlyScreen(MenuScreen.Multiplayer);
        RefreshModeUI();
    }
}
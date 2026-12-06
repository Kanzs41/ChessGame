using UnityEngine;
using UnityEngine.SceneManagement;
using Unity.Netcode;
using TMPro;

public class UIManager : MonoBehaviour
{
    [Header("Referensi Sistem & Panel Promosi")]
    public GameManager gameManager;
    public GameObject promotionPanel;

    [Header("HUD Status & Layar Game Over")]
    public TextMeshProUGUI turnText;
    public GameObject gameOverPanel;
    public TextMeshProUGUI resultText;

    private bool isLeavingManually = false;

    void Start()
    {
        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        if (promotionPanel != null) promotionPanel.SetActive(false);

        if (NetworkManager.Singleton != null)
        {
            NetworkManager.Singleton.OnClientDisconnectCallback += HandleClientDisconnected;
        }
    }

    void OnDestroy()
    {
        if (NetworkManager.Singleton != null)
        {
            NetworkManager.Singleton.OnClientDisconnectCallback -= HandleClientDisconnected;
        }
    }

    private void HandleClientDisconnected(ulong clientId)
    {
        // Abaikan jika pemain sendiri yang menekan tombol Quit / Kembali ke Menu
        if (isLeavingManually) return;
        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer && clientId == NetworkManager.Singleton.LocalClientId) return;

        // Tampilkan pesan jika lawan keluar atau koneksi Wi-Fi terputus di tengah pertandingan
        if (gameManager != null &&
            gameManager.currentState != GameState.Checkmate &&
            gameManager.currentState != GameState.Stalemate &&
            gameManager.currentState != GameState.Draw)
        {
            gameManager.inputLocked = true;
            ShowGameOver("Koneksi Terputus\nLawan Keluar dari Permainan");
        }
    }

    // 1. Memperbarui teks giliran & peringatan Skak di pojok layar
    public void UpdateTurnUI(TeamColor currentTurn, bool isCheck)
    {
        if (turnText == null) return;

        string teamName = (currentTurn == TeamColor.White) ? "Putih" : "Hitam";

        if (isCheck)
        {
            turnText.text = $"Giliran: {teamName} (SKAK!)";
            turnText.color = Color.red;
        }
        else
        {
            turnText.text = $"Giliran: {teamName}";
            turnText.color = Color.white;
        }
    }

    // 2. Memunculkan layar Game Over saat Skakmat atau Seri
    public void ShowGameOver(string message)
    {
        if (resultText != null)
        {
            resultText.text = message;
        }

        if (gameOverPanel != null)
        {
            gameOverPanel.SetActive(true);
        }
    }

    // --- Fungsi Promosi Pion ---
    public void ShowPromotionPanel()
    {
        if (promotionPanel != null)
        {
            promotionPanel.SetActive(true);
        }
    }

    public void HidePromotionPanel()
    {
        if (promotionPanel != null)
        {
            promotionPanel.SetActive(false);
        }
    }

    public void OnSelectQueen()  { gameManager.CompletePromotion(PieceType.Queen); }
    public void OnSelectRook()   { gameManager.CompletePromotion(PieceType.Rook); }
    public void OnSelectBishop() { gameManager.CompletePromotion(PieceType.Bishop); }
    public void OnSelectKnight() { gameManager.CompletePromotion(PieceType.Knight); }

    // 3. Mengulang pertandingan (serentak 2 HP jika Multiplayer, lokal jika Offline)
    public void OnRestartGame()
    {
        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
        {
            ChessInputHandler inputHandler = FindAnyObjectByType<ChessInputHandler>();
            if (inputHandler != null)
            {
                inputHandler.RequestNetworkRestart();
            }
        }
        else
        {
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
    }

    // 4. Keluar ke MainMenu & membersihkan sesi jaringan agar bisa Buat/Gabung Room lagi
    public void OnBackToMenu()
    {
        isLeavingManually = true;

        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
        {
            NetworkManager.Singleton.Shutdown();
        }

        SceneManager.LoadScene("MainMenu");
    }
}
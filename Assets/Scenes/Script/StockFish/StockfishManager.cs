using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using UnityEngine;
using Debug = UnityEngine.Debug;

public class StockfishManager : MonoBehaviour
{
    [Header("Pengaturan Tingkat Kesulitan")]
    [Range(0, 20)]
    [Tooltip("0 = Sangat Mudah (sering blunder), 20 = Grandmaster")]
    public int skillLevel = 5;

    [Tooltip("Waktu berpikir bot dalam milidetik (misal 500 = 0.5 detik)")]
    public int thinkTimeMs = 500;

    // Event yang dipanggil saat Stockfish selesai menghitung langkah
    public Action<Vector2Int, Vector2Int, char> OnBotMoveCalculated;

    private Process stockfishProcess;
    private StreamWriter stdin;
    private List<string> moveHistory = new List<string>();
    private string pendingBestMove = null;
    private readonly object moveLock = new object();

    void Start()
    {
        // Matikan Stockfish jika pemain tidak memilih mode melawan Bot
        if (MainMenuManager.SelectedMatchMode != MainMenuManager.MatchMode.VsBot)
        {
            this.enabled = false;
            return;
        }

        skillLevel = MainMenuManager.SelectedBotSkillLevel;
        thinkTimeMs = (skillLevel >= 20) ? 3000 : Mathf.Clamp(200 + (skillLevel * 40), 200, 900);

        StartStockfishEngine();
    }

    void Update()
    {
        // Eksekusi langkah bot di Main Thread Unity
        string moveToExecute = null;
        lock (moveLock)
        {
            if (!string.IsNullOrEmpty(pendingBestMove))
            {
                moveToExecute = pendingBestMove;
                pendingBestMove = null;
            }
        }

        if (!string.IsNullOrEmpty(moveToExecute))
        {
            moveHistory.Add(moveToExecute);

            if (AlgebraicToGrid(moveToExecute, out Vector2Int from, out Vector2Int to, out char promo))
            {
                OnBotMoveCalculated?.Invoke(from, to, promo);
            }
        }
    }

    private void StartStockfishEngine()
    {
        string enginePath = GetEngineExecutablePath();

        if (!File.Exists(enginePath))
        {
            Debug.LogError("File Stockfish tidak ditemukan di: " + enginePath);
            return;
        }

        try
        {
            ProcessStartInfo startInfo = new ProcessStartInfo
            {
                FileName = enginePath,
                UseShellExecute = false,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = false,
                CreateNoWindow = true
            };

            stockfishProcess = new Process { StartInfo = startInfo };
            stockfishProcess.OutputDataReceived += OnOutputReceived;
            stockfishProcess.Start();
            stockfishProcess.BeginOutputReadLine();

            stdin = stockfishProcess.StandardInput;

            // Inisialisasi protokol UCI & tingkat kesulitan
            SendCommand("uci");
            SendCommand($"setoption name Skill Level value {skillLevel}");

            if (skillLevel >= 20)
            {
            #if UNITY_ANDROID && !UNITY_EDITOR
                SendCommand("setoption name Threads value 2");
                SendCommand("setoption name Hash value 64");
            #else
                SendCommand("setoption name Threads value 4");
                SendCommand("setoption name Hash value 128");
            #endif
            }

            SendCommand("ucinewgame");
            SendCommand("isready");

            Debug.Log($"Stockfish aktif (Skill Level: {skillLevel})");
        }
        catch (Exception e)
        {
            Debug.LogError("Gagal menjalankan Stockfish: " + e.Message);
        }
    }

    // Dipanggil setelah pemain (Putih) selesai melangkah
    public void RecordPlayerMoveAndRequestBot(Vector2Int from, Vector2Int to, string promotionPiece = "")
    {
        string uciMove = GridToAlgebraic(from, to, promotionPiece);
        moveHistory.Add(uciMove);

        string allMoves = string.Join(" ", moveHistory);
        SendCommand($"position startpos moves {allMoves}");
        SendCommand($"go movetime {thinkTimeMs}");
    }

    public void ResetBoardHistory()
    {
        lock (moveLock)
        {
            pendingBestMove = null;
        }
        moveHistory.Clear();
        SendCommand("ucinewgame");
        SendCommand("isready");
    }

    public void UndoMoves(int count)
    {
        lock (moveLock)
        {
            pendingBestMove = null;
        }

        int removeCount = Mathf.Min(count, moveHistory.Count);
        if (removeCount > 0)
        {
            moveHistory.RemoveRange(moveHistory.Count - removeCount, removeCount);
        }
    }

    private void SendCommand(string command)
    {
        if (stdin != null && stockfishProcess != null && !stockfishProcess.HasExited)
        {
            stdin.WriteLine(command);
            stdin.Flush();
        }
    }

    private void OnOutputReceived(object sender, DataReceivedEventArgs e)
    {
        if (string.IsNullOrEmpty(e.Data)) return;

        if (e.Data.StartsWith("bestmove"))
        {
            string[] parts = e.Data.Split(' ');
            if (parts.Length >= 2 && parts[1] != "(none)")
            {
                lock (moveLock)
                {
                    pendingBestMove = parts[1].Trim();
                }
            }
        }
    }

    public string GridToAlgebraic(Vector2Int from, Vector2Int to, string promotion = "")
    {
        char fromFile = (char)('a' + from.x);
        int fromRank = from.y + 1;

        char toFile = (char)('a' + to.x);
        int toRank = to.y + 1;

        return $"{fromFile}{fromRank}{toFile}{toRank}{promotion.ToLower()}";
    }

    public bool AlgebraicToGrid(string uciMove, out Vector2Int from, out Vector2Int to, out char promotion)
    {
        from = Vector2Int.zero;
        to = Vector2Int.zero;
        promotion = '\0';

        if (uciMove.Length < 4) return false;

        int fromX = uciMove[0] - 'a';
        int fromY = uciMove[1] - '1';
        int toX = uciMove[2] - 'a';
        int toY = uciMove[3] - '1';

        from = new Vector2Int(fromX, fromY);
        to = new Vector2Int(toX, toY);

        if (uciMove.Length >= 5)
        {
            promotion = uciMove[4];
        }

        return true;
    }

    private string GetEngineExecutablePath()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        using (AndroidJavaClass unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
        using (AndroidJavaObject activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
        using (AndroidJavaObject appInfo = activity.Call<AndroidJavaObject>("getApplicationInfo"))
        {
            string nativeLibDir = appInfo.Get<string>("nativeLibraryDir");
            return Path.Combine(nativeLibDir, "libstockfish.so");
        }
#else
        return Path.Combine(Application.streamingAssetsPath, "stockfish.exe");
#endif
    }

    void OnDestroy()
    {
        if (stockfishProcess != null)
        {
            stockfishProcess.OutputDataReceived -= OnOutputReceived;
            try
            {
                if (!stockfishProcess.HasExited)
                {
                    stockfishProcess.Kill();
                }
            }
            catch { }
            try
            {
                stockfishProcess.Dispose();
            }
            catch { }
            stockfishProcess = null;
        }
    }
}
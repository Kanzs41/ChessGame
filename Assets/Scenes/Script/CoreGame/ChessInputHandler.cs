using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Unity.Netcode;

// ChessInputHandler = "konduktor" game.
// Menampung klik pemain, memvalidasi langkah, memindahkan bidak (animasi + data),
// memperbarui riwayat & aturan seri, mengirim langkah ke lawan/bot,
// dan menyediakan tombol Undo + Putar Papan.
public class ChessInputHandler : NetworkBehaviour
{
    [Header("Referensi Sistem")]
    public BoardManager board;
    public GameManager gameManager;
    public HighLightManager highlightManager;
    public StockfishManager stockfishManager;

    [Header("Animasi Gerak Bidak")]
    [Tooltip("Durasi animasi bidak meluncur dalam detik")]
    public float slideDuration = 0.15f;

    private Piece selectedPiece;                                  // Bidak yang sedang terpilih pemain
    private List<Vector2Int> validMoves = new List<Vector2Int>(); // Petak tujuan yang sah untuk pilihan saat ini
    private Dictionary<Transform, Coroutine> activeSlides = new Dictionary<Transform, Coroutine>(); // Animasi luncur yang sedang berjalan
    private Vector2Int pendingPlayerPromoFrom;                     // Petak asal pion yang sedang dipromosikan

    void Start()
    {
        if (stockfishManager == null)
        {
            stockfishManager = GetComponent<StockfishManager>(); // cari manager bot di objek yang sama
        }

        if (stockfishManager != null)
        {
            stockfishManager.OnBotMoveCalculated += HandleBotMove; // pasang pendengar: "bot sudah punya langkah, jalankan!"
        }
    }

    public override void OnDestroy()
    {
        base.OnDestroy();

        // Lepaskan pendengar agar tidak terjadi Memory Leak / pemanggilan ke objek yang sudah mati
        if (stockfishManager != null)
        {
            stockfishManager.OnBotMoveCalculated -= HandleBotMove;
        }
    }

    void Update()
    {
        if (gameManager == null || board == null) return;

        // ---------- KUNCI INPUT: banyak kondisi yang melarang pemain melangkah ----------

        // 1. Permainan sudah berakhir (Skakmat / Stalemate / Seri) -> papan dikunci
        if (gameManager.currentState == GameState.Checkmate ||
            gameManager.currentState == GameState.Stalemate ||
            gameManager.currentState == GameState.Draw)
        {
            return;
        }

        // 2. Panel promosi sedang terbuka -> pemain harus memilih bidak pengganti dulu
        if (gameManager.isPromoting)
        {
            return;
        }

        // 3. Koneksi lawan terputus (papan dikunci oleh UIManager) -> permainan tidak bisa dilanjutkan
        if (gameManager.inputLocked)
        {
            return;
        }

        // 4. Multiplayer: hanya giliran warna pemain ini yang boleh ber-interaksi
        if (IsMultiplayerActive())
        {
            TeamColor myTeam = NetworkManager.Singleton.IsServer ? TeamColor.White : TeamColor.Black;
            if (gameManager.currentTurn != myTeam)
                return;
        }

        // 5. Mode Lawan Bot: saat giliran Hitam (bot sedang berpikir) input pemain dikunci
        if (IsVsBotActive() && gameManager.currentTurn == TeamColor.Black)
            return;

        // ---------- MEMBACA KLIK ----------
        if (Pointer.current != null && Pointer.current.press.wasPressedThisFrame)
        {
            Camera mainCam = Camera.main;
            if (mainCam == null) return;

            Vector2 screenPos = Pointer.current.position.ReadValue();            // posisi klik di layar (piksel)
            Vector3 worldPos = mainCam.ScreenToWorldPoint(screenPos);           // ubah menjadi posisi dunia
            Vector2Int clickedGrid = board.WorldToGrid(worldPos);               // ubah menjadi koordinat papan (x, y)

            if (board.IsInsideBoard(clickedGrid))                               // abaikan klik di luar area papan
            {
                HandleTileClick(clickedGrid); // proses klik di papan
            }
        }
    }

    // Apakah sedang bermain Multiplayer (Host/Client) saat ini?
    private bool IsMultiplayerActive()
    {
        return NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening && IsSpawned;
    }

    // Apakah sedang dalam mode Lawan Bot Stockfish?
    private bool IsVsBotActive()
    {
        return MainMenuManager.SelectedMatchMode == MainMenuManager.MatchMode.VsBot
               && stockfishManager != null
               && stockfishManager.enabled;
    }

    // Otak pemroses klik pemain: pilih bidak, ganti pilihan, atau eksekusi langkah
    private void HandleTileClick(Vector2Int gridPos)
    {
        Piece clickedPiece = board.GetPieceAt(gridPos.x, gridPos.y);

        // 1. Belum ada bidak terpilih -> coba pilih bidak milik giliran berjalan
        if (selectedPiece == null)
        {
            if (clickedPiece != null && clickedPiece.team == gameManager.currentTurn)
            {
                SelectPiece(clickedPiece);
            }
            return;
        }

        // 2. Mengklik bidak milik sendiri yang lain -> pindahkan pilihan & perbarui tanda petak
        if (clickedPiece != null && clickedPiece.team == gameManager.currentTurn)
        {
            SelectPiece(clickedPiece);
            return;
        }

        // 3. Mengklik petak tujuan yang sah -> eksekusi langkah
        if (validMoves.Contains(gridPos))
        {
            Vector2Int fromPos = selectedPiece.currentPos; // mengingat posisi asal sebelum diselect
            DeselectPiece();

            ExecuteMove(fromPos, gridPos, isRemoteMove: false);

            // Kirim koordinat langkah ke perangkat lawan jika mode Multiplayer
            if (IsMultiplayerActive())
            {
                SyncMoveRpc(fromPos.x, fromPos.y, gridPos.x, gridPos.y);
            }
        }
        else
        {
            // Klik ke petak yang tidak sah -> batalkan pilihan & bersihkan tanda
            DeselectPiece();
        }
    }

    // Eksekusi inti satu langkah (dipakai 3 jalur: klik pemain, langkah bot, langkah lawan via jaringan)
    private void ExecuteMove(Vector2Int fromPos, Vector2Int toPos, bool isRemoteMove)
    {
        Piece movedPiece = board.GetPieceAt(fromPos.x, fromPos.y);
        if (movedPiece == null) return; // tidak ada bidak di petak asal -> abaikan

        // ===== REKAM DATA: ambil "foto" papan SEBELUM bidak digeser (bekal fitur Undo) =====
        gameManager.BeginMove(fromPos);

        // Pindahkan bidak (animasi + data + aturan khusus) - mengembalikan info ada tangkapan atau tidak
        bool hadCapture = MovePiece(movedPiece, toPos);

        if (movedPiece.pieceType == PieceType.Pawn && (toPos.y == 7 || toPos.y == 0))
        {
            // Pion mencapai baris ujung -> proses Promosi
            // Panel hanya dibuka di layar PEMAIN yang bersangkutan; lawan/bot menunggu hasilnya
            if (!isRemoteMove)
            {
                pendingPlayerPromoFrom = fromPos;
                gameManager.StartPromotion(movedPiece);
            }
            // Jika isRemoteMove (jalur lawan): lawan memilih dulu, lalu ApplyRemotePromotion dipanggil
        }
        else
        {
            // Langkah bukan promosi: rekam langkah + atur counter 50 langkah + oper giliran
            // (hadCapture ikut menentukan reset penghitung Aturan 50 Langkah)
            gameManager.CompleteMove(hadCapture: hadCapture, pawnMoved: movedPiece.pieceType == PieceType.Pawn, toPos: toPos);

            // Mode Lawan Bot & giliran sudah berpindah ke Hitam -> minta bot membalas
            if (!isRemoteMove && IsVsBotActive() &&
                gameManager.currentState != GameState.Checkmate &&
                gameManager.currentState != GameState.Stalemate &&
                gameManager.currentState != GameState.Draw)
            {
                stockfishManager.RecordPlayerMoveAndRequestBot(fromPos, toPos);
            }
        }
    }

    // Menerima dan mengeksekusi (jalankan) langkah balasan dari Stockfish
    private void HandleBotMove(Vector2Int fromPos, Vector2Int toPos, char promoChar)
    {
        // Game sudah selesai -> abaikan langkah bot (misal: skakmat sebelum bot sempat membalas)
        if (gameManager.currentState == GameState.Checkmate ||
            gameManager.currentState == GameState.Stalemate ||
            gameManager.currentState == GameState.Draw)
        {
            return;
        }

        Piece botPiece = board.GetPieceAt(fromPos.x, fromPos.y);
        if (botPiece == null)
        {
            Debug.LogWarning($"[Bot] Langkah dari engine tidak valid (petak asal kosong): {fromPos} -> {toPos}");
            return; // abaikan untuk menjaga integritas papan
        }

        // Validasi langkah bot: harus masuk daftar langkah sah (mencegah engine bugg/error)
        List<Vector2Int> legal = gameManager.GetLegalMoves(botPiece);
        if (!legal.Contains(toPos))
        {
            Debug.LogWarning($"[Bot] Langkah ilegal dari engine dibatalkan: {fromPos} -> {toPos}");
            return;
        }

        DeselectPiece();

        ExecuteMove(fromPos, toPos, isRemoteMove: true); // jalur sama seperti klik pemain

        // Jika bot mempromosikan pion di baris ujung (contoh notasi UCI: "e2e1q")
        if (botPiece.pieceType == PieceType.Pawn && (toPos.y == 0 || toPos.y == 7))
        {
            PieceType botPromoType = CharToPieceType(promoChar);
            gameManager.ApplyRemotePromotion(toPos, botPromoType);
        }
    }

    // Menerima langkah dari PERANGKAT LAWAN (jalur Multiplayer, dikirim via RPC)
    [Rpc(SendTo.NotMe, InvokePermission = RpcInvokePermission.Everyone)]
    private void SyncMoveRpc(int fromX, int fromY, int toX, int toY)
    {
        DeselectPiece();
        ExecuteMove(new Vector2Int(fromX, fromY), new Vector2Int(toX, toY), isRemoteMove: true);
    }

    // Dipanggil GameManager setelah pemain selesai memilih bidak pengganti (promosi)
    public void NotifyPromotionCompleted(Vector2Int pos, PieceType chosenType)
    {
        if (IsMultiplayerActive())
        {
            // Multiplayer: kirim hasil pilihannya ke perangkat lawan
            SyncPromotionRpc(pos.x, pos.y, (int)chosenType);
        }
        else if (IsVsBotActive() &&
                 gameManager.currentState != GameState.Checkmate &&
                 gameManager.currentState != GameState.Stalemate &&
                 gameManager.currentState != GameState.Draw)
        {
            // Lawan Bot: laporkan langkah promosi pemain lalu minta bot membalas
            string promoChar = PieceTypeToUciChar(chosenType);
            stockfishManager.RecordPlayerMoveAndRequestBot(pendingPlayerPromoFrom, pos, promoChar);
        }
    }

    // Menerima hasil pilihan promosi dari PERANGKAT LAWAN
    [Rpc(SendTo.NotMe, InvokePermission = RpcInvokePermission.Everyone)]
    private void SyncPromotionRpc(int x, int y, int chosenTypeInt)
    {
        gameManager.ApplyRemotePromotion(new Vector2Int(x, y), (PieceType)chosenTypeInt);
    }

    // Konversi huruf promosi UCI (dari engine) -> enum PieceType
    private PieceType CharToPieceType(char promo)
    {
        switch (char.ToLower(promo))
        {
            case 'r': return PieceType.Rook;
            case 'b': return PieceType.Bishop;
            case 'n': return PieceType.Knight;
            default:  return PieceType.Queen; // 'q' adalah default
        }
    }

    // Konversi enum PieceType -> huruf promosi UCI (dikirim ke engine)
    private string PieceTypeToUciChar(PieceType type)
    {
        switch (type)
        {
            case PieceType.Rook:   return "r";
            case PieceType.Bishop: return "b";
            case PieceType.Knight: return "n";
            default:               return "q";
        }
    }

    private void SelectPiece(Piece piece)
    {
        selectedPiece = piece;
        validMoves = gameManager.GetLegalMoves(piece); // hitung langkah sah setelah filter anti-skak

        if (highlightManager != null)
        {
            highlightManager.ShowMoveHighlights(validMoves); // tampilkan titik putih di petak tujuan
        }
    }

    private void DeselectPiece()
    {
        selectedPiece = null;
        validMoves.Clear();

        if (highlightManager != null)
        {
            highlightManager.ClearMoveHighlights(); // hapus titik langkah sah
        }
    }

    // Memindahkan satu bidak: data papan + animasi + aturan khusus (EP, castling, marker last-move)
    private bool MovePiece(Piece piece, Vector2Int targetPos)
    {
        Vector2Int fromPos = piece.currentPos;
        Piece targetPiece = board.GetPieceAt(targetPos.x, targetPos.y);
        bool isCapture = (targetPiece != null);

        // 1. Atur special En Passant: hapus pion lawannya yang berada di baris asal pion
        if (piece.pieceType == PieceType.Pawn && targetPos == board.enPassantTargetPos && targetPiece == null)
        {
            Piece epPawn = board.GetPieceAt(targetPos.x, fromPos.y);
            if (epPawn != null)
            {
                Destroy(epPawn.gameObject);                // hapus pion musuh di papan data
                board.boardGrid[targetPos.x, fromPos.y] = null;
                isCapture = true;                          // EP dianggap tangkapan (suara + counter 50)
            }
        }

        if (targetPiece != null)
        {
            Destroy(targetPiece.gameObject); // tangkapan biasa: hapus bidak lawan di petak tujuan
        }

        // 2. Catat target posisi baru hanya bila Pion 2 petak (untuk aturan En Passant lawan), jika tidak, reset
        if (piece.pieceType == PieceType.Pawn && Mathf.Abs(targetPos.y - fromPos.y) == 2)
        {
            board.enPassantTargetPos = new Vector2Int(fromPos.x, (fromPos.y + targetPos.y) / 2);
        }
        else
        {
            board.enPassantTargetPos = new Vector2Int(-1, -1); // tidak ada posisi EP yang aktif
        }

        // 3. Perbarui data papan & luncurkan animasi halus ke petak tujuan
        board.boardGrid[fromPos.x, fromPos.y] = null;
        piece.currentPos = targetPos;
        piece.hasMoved = true; // bidak sudah pernah bergerak (syarat castling & larangan pion 2 petak ke-2)

        board.boardGrid[targetPos.x, targetPos.y] = piece;
        StartSlideAnimation(piece.transform, board.GridToWorld(targetPos.x, targetPos.y));

        // 4. Eksekusi perpindahan Benteng (Benteng/Rook) jika Raja melakukan Rokade (bergeser 2 kolom)
        if (piece.pieceType == PieceType.King && Mathf.Abs(targetPos.x - fromPos.x) == 2)
        {
            int rookFromX = (targetPos.x == 6) ? 7 : 0; // Kingside: Benteng x=7, Queenside: Benteng x=0
            int rookToX   = (targetPos.x == 6) ? 5 : 3; // Kingside: -> x=5, Queenside: -> x=3

            Piece rook = board.GetPieceAt(rookFromX, fromPos.y);
            if (rook != null)
            {
                board.boardGrid[rookFromX, fromPos.y] = null;
                rook.currentPos = new Vector2Int(rookToX, fromPos.y);
                rook.hasMoved = true;

                board.boardGrid[rookToX, fromPos.y] = rook;
                StartSlideAnimation(rook.transform, board.GridToWorld(rookToX, fromPos.y));
            }
        }

        // 5. Tandai petak asal & tujuan sebagai langkah terakhir (marker kuning)
        if (highlightManager != null)
        {
            highlightManager.ShowLastMove(fromPos, targetPos);
        }

        // 6. Putar suara (suara tangkapan jika ada yang dimakan, selain itu suara langkah biasa)
        if (gameManager != null)
        {
            gameManager.PlayMoveSound(isCapture);
        }

        return isCapture; // laporkan ada/tidaknya tangkapan ke pemanggil (dipakai Aturan 50 Langkah)
    }

    // Memulai/hentikan animasi luncur suatu bidak (menggantikan slide yang masih aktif di bidak sama)
    private void StartSlideAnimation(Transform pieceTransform, Vector3 targetWorldPos)
    {
        // Jika bidak ini masih punya animasi yang sedang berjalan, hentikan dulu
        if (activeSlides.TryGetValue(pieceTransform, out Coroutine runningSlide) && runningSlide != null)
        {
            StopCoroutine(runningSlide);
        }

        // Mulai animasi luncur baru dari posisi dunia saat ini menuju posisi tujuan
        activeSlides[pieceTransform] = StartCoroutine(SlidePiece(pieceTransform, pieceTransform.position, targetWorldPos, slideDuration));
    }

    // Kopro: membuat objek bidak perlahan meluncur dari startPos ke endPos selama durasi detik
    private IEnumerator SlidePiece(Transform pieceTransform, Vector3 startPos, Vector3 endPos, float duration)
    {
        float elapsed = 0f; // waktu berjalan (detik)

        // Interpolasi posisi bidak setiap frame
        while (elapsed < duration)
        {
            if (pieceTransform == null) yield break; // bidak sudah dimakan/hilang -> hentikan animasi

            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float smoothT = t * t * (3f - 2f * t); // kurva smoothstep agar mulai & akhir halus

            // Geser posisi bidak tiap frame sesuai interpolasi
            pieceTransform.position = Vector3.Lerp(startPos, endPos, smoothT);
            yield return null; // tunggu 1 frame sebelum kelanjutannya
        }

        // Pastikan posisi akhir tepat di tujuan (mencegah selisih piksel terakhir)
        if (pieceTransform != null)
        {
            pieceTransform.position = endPos;
            activeSlides.Remove(pieceTransform);
        }
    }

    // 6. (Tombol) Memicu Restart serentak di mode Multiplayer (Host & Client)
    public void RequestNetworkRestart()
    {
        if (!IsMultiplayerActive()) return;

        if (NetworkManager.Singleton.IsServer)
        {
            ReloadMultiplayerScene(); // Host langsung reload scene
        }
        else
        {
            RequestRestartServerRpc(); // Client meminta server untuk memulai restart
        }
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RequestRestartServerRpc()
    {
        ReloadMultiplayerScene();
    }

    private void ReloadMultiplayerScene()
    {
        string currentSceneName = SceneManager.GetActiveScene().name;
        NetworkManager.Singleton.SceneManager.LoadScene(currentSceneName, LoadSceneMode.Single);
    }

    // =========================================================
    // TOMBOL UNDO (Batalkan Langkah)  &  TOMBOL PUTAR PAPAN
    // =========================================================

    // Dipanggil oleh tombol "Undo" di layar (mode Lokal 2 Pemain / Lawan Bot)
    public void OnUndoPressed()
    {
        // Hanya berlaku di mode lokal (tanpa jaringan) agar tidak terjadi ketidaksinkronan antar perangkat
        if (IsMultiplayerActive()) return;

        // Bot sedang berpikir (giliran Hitam) -> tombol diabaikan agar tidak mengganggu kalkulasi
        if (IsVsBotActive() && gameManager.currentTurn == TeamColor.Black) return;

        if (gameManager != null && gameManager.CanUndo())
        {
            DeselectPiece();

            // Lawan Bot : batalkan 2 langkah (langkah Bot + langkah pemain) -> giliran kembali ke pemain.
            // 2 Pemain : batalkan 1 langkah terakhir -> giliran kembali ke pemain yang tadi.
            int steps = IsVsBotActive() ? 2 : 1;
            int undone = gameManager.Undo(steps);
            if (IsVsBotActive() && undone > 0)
            {
                stockfishManager.UndoMoves(undone);
            }
        }
    }

    // Dipanggil oleh tombol "Putar" : menukar sudut pandang papan (untuk pemain kedua di mode lokal)
    public void OnFlipBoardPressed()
    {
        // Ambil kamera papan & balik sudut pandang 180 derajat
        var camRig = FindAnyObjectByType<ResponsiveBoardCamera>();
        if (camRig == null) return;

        camRig.ToggleFlipBoard();
    }
}
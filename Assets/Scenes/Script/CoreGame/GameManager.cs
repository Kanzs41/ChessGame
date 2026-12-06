using System.Collections.Generic;
using UnityEngine;

// GameManager = "hakim" jalannya pertandingan catur.
// Tanggung jawab: giliran, deteksi Skak/Skakmat/Seri, aturan seri resmi
// (Aturan 50 Langkah, Pengulangan Posisi 3 Kali, Material Tidak Cukup),
// Promosi Pion, fitur UNDO, dan efek suara.
public class GameManager : MonoBehaviour
{
    [Header("Referensi Sistem")]
    public BoardManager board;              // Papan 8x8 (data & penyemai bidak)
    public UIManager uiManager;             // Panel UI (teks giliran, layar game over, panel promosi)
    public HighLightManager highlightManager; // Penanda visual (langkah sah, skak, langkah terakhir)

    [Header("Status Permainan")]
    public TeamColor currentTurn = TeamColor.White; // Giliran saat ini (selalu mulai dari Putih)
    public GameState currentState = GameState.Playing; // Kondisi permainan saat ini (Normal/Skak/Mat/Seri)
    [HideInInspector] public bool isPromoting = false;   // true saat panel pilihan bidak promosi sedang terbuka
    [HideInInspector] public bool inputLocked = false;   // true saat koneksi lawan terputus (papan dikunci)

    [Header("Penghitung Aturan Seri")]
    public int fiftyMoveCounter = 0; // Berapa setengah-langkah sejak Pion terakhir bergerak / tangkapan.
                                     // Mencapai 100 = seri (Aturan 50 Langkah: 50x2 = 100 half-move).

    // Riwayat seluruh langkah + "foto" papan sebelum tiap langkah (bekal utama fitur UNDO).
    [System.NonSerialized] public List<MoveRecord> history = new List<MoveRecord>();

    // Peta "sidik jari" posisi papan -> berapa kali posisi tersebut pernah muncul selama game.
    // Posisi sama (susunan bidak + giliran) yang muncul 3 kali = SERI (aturan resmi catur).
    [System.NonSerialized] private Dictionary<string, int> positionCounts = new Dictionary<string, int>();

    // ===== Data sementara langkah yang sedang diproses (diisi ExecuteMove, dipakai saat merekam) =====
    [System.NonSerialized] private BoardSnapshot pendingSnapshot; // Foto papan SEBELUM langkah berjalan
    [System.NonSerialized] private Vector2Int pendingFrom;        // Petak asal langkah yang sedang diproses
    [System.NonSerialized] private int pendingFiftyBefore;        // Nilai counter 50-langkah sebelum langkah ini
    [System.NonSerialized] private TeamColor pendingMoverTeam;    // Tim yang melangkah (untuk dikembalikan saat Undo)
    [System.NonSerialized] private PieceType pendingMoverType;    // Jenis bidak yang melangkah

    [Header("Prefab Promosi Putih")]
    public GameObject whiteQueenPrefab;
    public GameObject whiteRookPrefab;
    public GameObject whiteBishopPrefab;
    public GameObject whiteKnightPrefab;

    [Header("Prefab Promosi Hitam")]
    public GameObject blackQueenPrefab;
    public GameObject blackRookPrefab;
    public GameObject blackBishopPrefab;
    public GameObject blackKnightPrefab;

    [Header("Efek Suara")]
    public AudioSource audioSource;
    public AudioClip moveSound;     // Suara langkah biasa
    public AudioClip captureSound;  // Suara saat memakan bidak (opsional)

    private Piece promotingPawn;

    void Start()
    {
        if (uiManager != null)
        {
            uiManager.UpdateTurnUI(currentTurn, false); // tampilkan "Giliran: Putih" di layar
        }
        if (highlightManager == null && board != null)
        {
            highlightManager = board.GetComponent<HighLightManager>();
        }

        // Batasi 60 fps di HP (hemat baterai & suhu), lepas batasan di PC agar layar fast-refresh mulus
        Application.targetFrameRate = Application.isMobilePlatform ? 60 : -1;

        // Daftarkan susunan awal papan (posisi awal dihitung muncul 1 kali)
        if (board != null) RegisterPositionSignature();
    }

    // 1. Mengecek apakah Raja dari tim tertentu sedang terancam (keadaan SKAK)
    public bool IsKingInCheck(TeamColor kingTeam)
    {
        Vector2Int kingPos = FindKingPosition(kingTeam); // cari petak Raja milik tim ini

        if (kingPos.x == -1) return false; // Raja tak ditemukan -> anggap aman

        // Telusuri 64 petak: ada bidak musuh yang jangkauan geraknya mencakup petak Raja?
        for (int x = 0; x < 8; x++)
        {
            for (int y = 0; y < 8; y++)
            {
                Piece enemy = board.boardGrid[x, y];
                if (enemy != null && enemy.team != kingTeam) // lewati petak kosong & bidak milik sendiri
                {
                    List<Vector2Int> enemyMoves = enemy.GetAvailableMoves(board); // seluruh gerak mentah musuh
                    if (enemyMoves.Contains(kingPos)) // musuh bisa mendarat tepat di petak Raja = SKAK
                    {
                        return true;
                    }
                }
            }
        }
        return false;
    }

    // 2. Memfilter gerak mentah bidak agar hanya tersisa langkah yang SAH
    //    (langkah yang membuat Raja sendiri tetap terancam akan dibuang)
    public List<Vector2Int> GetLegalMoves(Piece piece)
    {
        List<Vector2Int> rawMoves = piece.GetAvailableMoves(board); // gerak mentah (belum dicek terhadap skak)
        List<Vector2Int> legalMoves = new List<Vector2Int>();
        Vector2Int originalPos = piece.currentPos;

        foreach (Vector2Int target in rawMoves)
        {
            Piece capturedPiece = board.boardGrid[target.x, target.y]; // bidak di petak tujuan (boleh null)

            // Jika ini candidates En Passant, sang pion lawan ikut diperhitungkan saat simulasi
            // (kemasannya berada di baris pion yang bergerak, bukan di petak tujuan)
            Piece enPassantPawn = null;
            bool isEnPassant = (piece.pieceType == PieceType.Pawn && target == board.enPassantTargetPos && capturedPiece == null);
            if (isEnPassant)
            {
                enPassantPawn = board.boardGrid[target.x, originalPos.y]; // pion lawannya
                board.boardGrid[target.x, originalPos.y] = null;          // seolah-olah sudah tercaptor
            }

            // --- SIMULASI: pindahkan bidak seperti benar-benar melangkah ---
            board.boardGrid[originalPos.x, originalPos.y] = null;
            board.boardGrid[target.x, target.y] = piece;
            piece.currentPos = target;

            // Raja tetap aman setelah simulasi -> langkah ini SAH
            if (!IsKingInCheck(piece.team))
            {
                legalMoves.Add(target);
            }

            // --- KEMBALIKAN: pulihkan papan persis seperti sebelum simulasi ---
            board.boardGrid[originalPos.x, originalPos.y] = piece;
            board.boardGrid[target.x, target.y] = capturedPiece;
            piece.currentPos = originalPos;

            if (isEnPassant)
            {
                board.boardGrid[target.x, originalPos.y] = enPassantPawn; // kembalikan pion EP ke tempatnya
            }
        }

        return legalMoves;
    }

    // 3. Mengecek apakah suatu tim masih memiliki minimal 1 langkah sah (dari bidak mana pun)
    public bool HasAnyLegalMoves(TeamColor team)
    {
        for (int x = 0; x < 8; x++)
        {
            for (int y = 0; y < 8; y++)
            {
                Piece p = board.boardGrid[x, y];
                if (p != null && p.team == team)
                {
                    if (GetLegalMoves(p).Count > 0) // satu langkah sah dari satu bidak -> tim masih bisa main
                    {
                        return true;
                    }
                }
            }
        }
        return false;
    }

    // 4. Mengganti giliran lalu mengevaluasi status: Normal / Skak / Skakmat / Seri
    public void SwitchTurn()
    {
        // Putih -> Hitam -> Putih: giliran selalu berpindah setelah satu langkah
        currentTurn = (currentTurn == TeamColor.White) ? TeamColor.Black : TeamColor.White;
        UpdateGameState();
    }

    private void UpdateGameState()
    {
        bool inCheck = IsKingInCheck(currentTurn);     // Raja tim yang giliran sedang diincar?
        bool canMove = HasAnyLegalMoves(currentTurn);  // Masih ada minimal satu langkah sah?

        // Nyalakan / matikan bingkai merah di petak Raja saat terjadi Skak
        if (highlightManager != null)
        {
            if (inCheck)
            {
                highlightManager.ShowCheckHighlight(FindKingPosition(currentTurn));
            }
            else
            {
                highlightManager.ClearCheckHighlight();
            }
        }

        if (!canMove)
        {
            // Tidak ada langkah sah sama sekali:
            //   Raja terancam (inCheck)   = SKAKMAT  -> lawan pemenang
            //   Raja aman   (bukan check) = STALEMATE -> seri
            currentState = inCheck ? GameState.Checkmate : GameState.Stalemate;

            if (uiManager != null)
            {
                if (currentState == GameState.Checkmate)
                {
                    string winner = (currentTurn == TeamColor.White) ? "Hitam" : "Putih"; // pemenang = lawan Raja yang terjebak
                    uiManager.ShowGameOver($"SKAKMAT!\nTim {winner} Menang");
                }
                else
                {
                    uiManager.ShowGameOver("PERMAINAN SERI\n(Stalemate)");
                }
            }
            return; // permainan sudah berakhir, tidak perlu pengecekan lanjutan
        }

        // Ada langkah sah -> permainan berjalan: skak atau normal
        currentState = inCheck ? GameState.Check : GameState.Playing;

        // Daftarkan posisi papan + giliran saat ini untuk aturan Pengulangan Posisi 3 Kali
        RegisterPositionSignature();

        // ============ ATURAN SERI RESMI (hanya diperiksa saat permainan masih berlanjut) ============

        // a) ATURAN 50 LANGKAH: 100 langkah-setengah beruntun tanpa Pion bergerak dan tanpa tangkapan
        if (fiftyMoveCounter >= 100)
        {
            DeclareDraw("PERMAINAN SERI\n(Aturan 50 Langkah)");
            return;
        }

        // b) PENGULANGAN POSISI 3 KALI: susunan papan + giliran yang sama muncul untuk ke-3 kalinya
        string sig = board.GetPositionSignature(currentTurn);
        if (positionCounts.TryGetValue(sig, out int count) && count >= 3)
        {
            DeclareDraw("PERMAINAN SERI\n(Posisi Terulang 3 Kali)");
            return;
        }

        // c) MATERIAL TIDAK CUKUP: skakmat mustahil dengan susunan bidak yang tersisa
        string materialDraw = CheckInsufficientMaterial();
        if (materialDraw != null)
        {
            DeclareDraw(materialDraw);
            return;
        }

        if (uiManager != null)
        {
            uiManager.UpdateTurnUI(currentTurn, inCheck); // perbarui teks giliran + tanda SKAK
        }
    }

    // Menyatakan permainan berakhir oleh karena aturan seri
    private void DeclareDraw(string uiMessage)
    {
        currentState = GameState.Draw;
        if (highlightManager != null) highlightManager.ClearCheckHighlight();
        if (uiManager != null) uiManager.ShowGameOver(uiMessage);
    }

    // Implementasi aturan Material Tidak Cukup:
    // - Raja vs Raja, Raja+1 minor vs Raja, atau Raja+Gajah vs Raja+Gajah pada warna petak sama
    // maka skakmat tidak dapat terjadi -> posisi resmi adalah seri.
    private string CheckInsufficientMaterial()
    {
        int minorsWhite = 0, minorsBlack = 0; // jumlah Gajah+Kuda per tim
        int whiteBishops = 0, blackBishops = 0;
        int whiteBishopColor = -1, blackBishopColor = -1;

        for (int x = 0; x < 8; x++)
        {
            for (int y = 0; y < 8; y++)
            {
                Piece p = board.boardGrid[x, y];
                if (p == null) continue; // petak kosong, lewati

                // Ada Pion / Benteng / Menteri di papan -> material PASTI cukup, hentikan cek
                if (p.pieceType == PieceType.Pawn || p.pieceType == PieceType.Rook || p.pieceType == PieceType.Queen)
                {
                    return null;
                }

                if (p.pieceType == PieceType.Bishop || p.pieceType == PieceType.Knight)
                {
                    if (p.team == TeamColor.White)
                    {
                        minorsWhite++;
                        if (p.pieceType == PieceType.Bishop)
                        {
                            whiteBishops++;
                            whiteBishopColor = (x + y) % 2;
                        }
                    }
                    else
                    {
                        minorsBlack++;
                        if (p.pieceType == PieceType.Bishop)
                        {
                            blackBishops++;
                            blackBishopColor = (x + y) % 2;
                        }
                    }
                }
            }
        }

        if ((minorsWhite + minorsBlack) <= 1 ||
            (minorsWhite == 1 && minorsBlack == 1 && whiteBishops == 1 && blackBishops == 1 && whiteBishopColor == blackBishopColor))
        {
            return "PERMAINAN SERI\n(Material Tidak Cukup)";
        }

        return null;
    }

    // Menghitung +1 pada "sidik jari" posisi papan saat ini (untuk aturan pengulangan 3x)
    public void RegisterPositionSignature()
    {
        if (board == null) return;
        string sig = board.GetPositionSignature(currentTurn);
        positionCounts.TryGetValue(sig, out int c);
        positionCounts[sig] = c + 1;
    }

    private Vector2Int FindKingPosition(TeamColor team)
    {
        // Menyisir papan sampai menemukan Raja milik tim yang diminta
        for (int x = 0; x < 8; x++)
        {
            for (int y = 0; y < 8; y++)
            {
                Piece p = board.boardGrid[x, y];
                if (p != null && p.team == team && p.pieceType == PieceType.King)
                {
                    return new Vector2Int(x, y);
                }
            }
        }
        return new Vector2Int(-1, -1); // tidak ketemu
    }

    // ============ REKAMAN LANGKAH (inti fitur UNDO & aturan seri) ============

    // Dipanggil ChessInputHandler di awal eksekusi langkah, SEBELUM bidak digeser:
    // menyimpan foto papan lengkap agar Undo bisa membatalkan langkah ini.
    public void BeginMove(Vector2Int fromPos)
    {
        if (board == null) return;

        // Pastikan posisi awal 32 bidak tercatat akurat sebelum langkah pertama (terlepas dari urutan Start)
        if (history.Count == 0 && positionCounts.Count <= 1)
        {
            positionCounts.Clear();
            RegisterPositionSignature();
        }

        Piece mover = board.GetPieceAt(fromPos.x, fromPos.y); // bidak yang akan melangkah

        pendingFrom = fromPos;
        pendingSnapshot = board.TakeSnapshot();             // foto 64 petak + penanda hasMoved tiap bidak
        pendingFiftyBefore = fiftyMoveCounter;              // nilai counter sebelum langkah ini
        pendingMoverTeam = (mover != null) ? mover.team : TeamColor.White;
        pendingMoverType = (mover != null) ? mover.pieceType : PieceType.Pawn;
    }

    // Dipanggil setelah MovePiece() selesai: merekam langkah, mengatur counter 50 langkah,
    // lalu mengoper giliran. hadCapture = ada bidak dimakan? pawnMoved = pion yang melangkah?
    public void CompleteMove(bool hadCapture, bool pawnMoved, Vector2Int? toPos = null)
    {
        // Susun catatan lengkap dari data yang disimpan oleh BeginMove tadi
        MoveRecord record = new MoveRecord();
        record.fromPos = pendingFrom;
        if (toPos.HasValue) record.toPos = toPos.Value;
        record.moverTeam = pendingMoverTeam;
        record.pieceType = pendingMoverType;
        record.fiftyMoveCounterBefore = pendingFiftyBefore;
        record.enPassantBefore = (pendingSnapshot != null) ? pendingSnapshot.enPassantTarget : new Vector2Int(-1, -1);
        record.snapshotBefore = pendingSnapshot; // foto papan sebelum langkah (dipakai saat Undo)
        history.Add(record);

        // Aturan 50 Langkah: PION bergerak atau ada TANGKAPAN -> counter di-reset; selain itu +1
        if (pawnMoved || hadCapture) fiftyMoveCounter = 0;
        else fiftyMoveCounter++;

        // Oper giliran + evaluasi status (skak / skakmat / stalemate / seri)
        SwitchTurn();
    }

    // Versi rekaman khusus untuk langkah yang diakhiri Promosi Pion
    // (dipanggil setelah pemain memilih bidak pengganti / setelah promosi lawan diterapkan)
    public void CompletePromotionMove(Vector2Int toPos, PieceType chosenType)
    {
        MoveRecord record = new MoveRecord();
        record.fromPos = pendingFrom;
        record.toPos = toPos;
        record.moverTeam = pendingMoverTeam;
        record.pieceType = PieceType.Pawn;      // yang melangkah tetap pion
        record.wasPromotion = true;
        record.promoChosen = chosenType;        // bidak pengganti yang terpilih (Ratu/Benteng/Gajah/Kuda)
        record.fiftyMoveCounterBefore = pendingFiftyBefore;
        record.enPassantBefore = (pendingSnapshot != null) ? pendingSnapshot.enPassantTarget : new Vector2Int(-1, -1);
        record.snapshotBefore = pendingSnapshot;
        history.Add(record);

        fiftyMoveCounter = 0; // pion selalu bergerak saat promosi -> counter 50 langkah reset

        SwitchTurn();
    }

    // ============ FITUR UNDO (Batalkan Langkah) ============

    // Apakah Undo dapat dilakukan saat ini? (ada riwayat + panel promosi tidak terbuka)
    public bool CanUndo()
    {
        return history != null && history.Count > 0 && !isPromoting;
    }

    // Mengembalikan papan N langkah ke belakang.
    // steps=1 : mode 2 Pemain di 1 perangkat (membatalkan 1 langkah terakhir)
    // steps=2 : mode Lawan Bot (membatalkan langkah Bot + langkah pemain,
    //           sehingga giliran kembali lagi milik pemain)
    public int Undo(int steps = 1)
    {
        if (!CanUndo() || steps <= 0) return 0;

        bool previousLock = inputLocked;
        inputLocked = true; // kunci input selama pemulihan agar tidak terjadi klik ganda

        int undoneCount = 0;
        for (int i = 0; i < steps; i++)
        {
            if (history.Count == 0) break;

            MoveRecord last = history[history.Count - 1]; // ambil catatan langkah terakhir
            history.RemoveAt(history.Count - 1);          // hapus dari riwayat

            // 1. Pulihkan papan PERSIS seperti foto sebelum langkah tersebut
            if (board != null && last.snapshotBefore != null)
            {
                board.RestoreSnapshot(last.snapshotBefore);
            }

            // 2. Kembalikan penghitung Aturan 50 Langkah
            fiftyMoveCounter = last.fiftyMoveCounterBefore;

            // 3. Giliran kembali kepada tim yang tadi melangkah
            currentTurn = last.moverTeam;
            undoneCount++;
        }

        inputLocked = previousLock;

        // 4. Rakit ulang peta penghitung pengulangan posisi dari riwayat tersisa
        RebuildPositionCounts();

        // 5. Segarkan tampilan (teks giliran, hapus semua penanda, sembunyikan layar game over lama)
        RefreshUIAfterUndo();

        return undoneCount;
    }

    // Membangun ulang tabel sidik-jari posisi berdasarkan seluruh riwayat yang tersisa
    private void RebuildPositionCounts()
    {
        positionCounts.Clear();
        // Setiap MoveRecord menyimpan foto posisi SEBELUM langkahnya = posisi saat itu
        foreach (MoveRecord r in history)
        {
            if (r.snapshotBefore == null) continue;
            string sig = SignatureOfSnapshot(r.snapshotBefore, r.moverTeam);
            positionCounts.TryGetValue(sig, out int c);
            positionCounts[sig] = c + 1;
        }
        // +1 untuk posisi papan SAAT INI (posisi terbaru setelah undo)
        RegisterPositionSignature();
    }

    // Menyegarkan seluruh tampilan visual setelah papan dikembalikan oleh Undo
    private void RefreshUIAfterUndo()
    {
        if (highlightManager != null)
        {
            highlightManager.ClearMoveHighlights();
            highlightManager.ClearLastMove();
            highlightManager.ClearCheckHighlight();
        }

        // Evaluasi ulang status giliran setelah Undo (bukan berarti game over dibatalkan selamanya)
        bool inCheck = IsKingInCheck(currentTurn);
        currentState = inCheck ? GameState.Check : GameState.Playing;

        if (uiManager != null)
        {
            uiManager.UpdateTurnUI(currentTurn, inCheck);
            if (uiManager.gameOverPanel != null) uiManager.gameOverPanel.SetActive(false);
        }
    }

    // Membuat sidik-jari teks dari sebuah snapshot (tanpa bergantung pada kondisi papan yang sedang jalan)
    public static string SignatureOfSnapshot(BoardSnapshot snap, TeamColor turn = TeamColor.White)
    {
        if (snap == null) return string.Empty;
        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        for (int y = 0; y < 8; y++)
        {
            for (int x = 0; x < 8; x++)
            {
                BoardSnapshot.PieceInfo info = snap.pieceTable[x, y];
                if (info.type == PieceType.None) sb.Append('.');
                else
                {
                    char tc = (info.team == TeamColor.White) ? 'W' : 'H'; // tim bidak
                    char pc = info.type switch
                    {
                        PieceType.Pawn   => 'P',
                        PieceType.Rook   => 'R',
                        PieceType.Knight => 'N',
                        PieceType.Bishop => 'B',
                        PieceType.Queen  => 'Q',
                        PieceType.King   => 'K',
                        _ => '?'
                    };
                    sb.Append(tc).Append(pc);
                }
            }
            sb.Append('|'); // pembatas antar baris agar teks posisi tidak rancu
        }
        sb.Append(turn == TeamColor.White ? 'W' : 'H');
        return sb.ToString();
    }

    // 5. Memulai proses Promosi: menahan bidak pion & menampilkan panel pilihan
    public void StartPromotion(Piece pawn)
    {
        promotingPawn = pawn;
        isPromoting = true;

        if (uiManager != null)
        {
            uiManager.ShowPromotionPanel();
        }
    }

    // 6. Menyelesaikan Promosi setelah pemain memilih bidak pengganti
    public void CompletePromotion(PieceType chosenType)
    {
        if (promotingPawn == null) return;

        Vector2Int pos = promotingPawn.currentPos;
        TeamColor team = promotingPawn.team;

        // Hapus objek Pion lama (posisinya sudah kosong di grid oleh MovePiece)
        Destroy(promotingPawn.gameObject);

        // Munculkan bidak pengganti di posisi yang sama
        GameObject prefabToSpawn = GetPromotionPrefab(team, chosenType);
        if (prefabToSpawn != null)
        {
            Piece newPiece = board.SpawnPiece(prefabToSpawn, team, pos.x, pos.y);
            newPiece.hasMoved = true; // bidak hasil promosi sudah dianggap "pernah bergerak"
        }

        // Rekam langkah promosi (data before diambil dari BeginMove yang dipanggil ExecuteMove)
        CompletePromotionMove(pos, chosenType);

        promotingPawn = null;
        isPromoting = false;

        if (uiManager != null)
        {
            uiManager.HidePromotionPanel();
        }

        // Beri tahu ChessInputHandler untuk menindaklanjuti (kirim ke jaringan / minta bot membalas)
        ChessInputHandler inputHandler = FindAnyObjectByType<ChessInputHandler>();
        if (inputHandler != null)
        {
            inputHandler.NotifyPromotionCompleted(pos, chosenType);
        }
    }

    // 7. Menerapkan hasil promosi pion dari PERANGKAT LAWAN (jalur jaringan & bot)
    public void ApplyRemotePromotion(Vector2Int pos, PieceType chosenType)
    {
        Piece pawn = board.GetPieceAt(pos.x, pos.y);
        if (pawn == null) return;

        TeamColor team = pawn.team;
        Destroy(pawn.gameObject); // hapus pion lawan di baris ujung

        GameObject prefabToSpawn = GetPromotionPrefab(team, chosenType);
        if (prefabToSpawn != null)
        {
            Piece newPiece = board.SpawnPiece(prefabToSpawn, team, pos.x, pos.y);
            newPiece.hasMoved = true;
        }

        // Data "before" sudah tersimpan di BeginMove (dipanggil saat ExecuteMove pihak lawan)
        CompletePromotionMove(pos, chosenType);
    }

    private GameObject GetPromotionPrefab(TeamColor team, PieceType type)
    {
        // Cari prefab bidak promosi yang sesuai tim & jenis pilihan
        if (team == TeamColor.White)
        {
            switch (type)
            {
                case PieceType.Queen:  return whiteQueenPrefab;
                case PieceType.Rook:   return whiteRookPrefab;
                case PieceType.Bishop: return whiteBishopPrefab;
                case PieceType.Knight: return whiteKnightPrefab;
            }
        }
        else
        {
            switch (type)
            {
                case PieceType.Queen:  return blackQueenPrefab;
                case PieceType.Rook:   return blackRookPrefab;
                case PieceType.Bishop: return blackBishopPrefab;
                case PieceType.Knight: return blackKnightPrefab;
            }
        }
        return null;
    }

    public void PlayMoveSound(bool isCapture)
    {
        if (audioSource == null) return; // tidak ada sumber audio -> lewati tanpa error

        if (isCapture && captureSound != null)
        {
            audioSource.PlayOneShot(captureSound); // putar suara tangkapan
        }
        else if (moveSound != null)
        {
            audioSource.PlayOneShot(moveSound); // putar suara langkah biasa
        }
    }
}
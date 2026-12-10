using UnityEngine;

// BoardManager = "kantor pusat" papan 8x8.
// Tugasnya: membangun petak papan, menerjemahkan koordinat papan <-> posisi dunia,
// menyemai bidak, DAN menyimpan/memulihkan kondisi papan (dipakai fitur Undo & aturan Seri).
public class BoardManager : MonoBehaviour
{
    [Header("Prefab Petak Papan")]
    [SerializeField] private GameObject lightTilePrefab; // Prefab petak terang
    [SerializeField] private GameObject darkTilePrefab;  // Prefab petak gelap

    [Header("Warna Papan (atur di Inspector)")]
    public Color lightTileColor = new Color(0.9f, 0.9f, 0.9f); // warna petak terang
    public Color darkTileColor = new Color(0.2f, 0.2f, 0.2f);   // warna petak gelap

    [Header("Ukuran Papan (atur di Inspector)")]
    public int boardSize = 8; // Lebar & tinggi papan catur selalu 8x8
    private SpriteRenderer[,] tileRenderers; // Array 2D untuk menyimpan referensi SpriteRenderer tiap petak (dipakai untuk ganti warna)

    // Papan data 8x8: setiap sel menampung objek bidak di petak itu (null jika kosong).
    // Penanda [System.NonSerialized] agar array tidak ikut tersimpan oleh sistem serialisasi Unity.
    [System.NonSerialized]
    public Piece[,] boardGrid = new Piece[8, 8];

    // Menyimpan koordinat petak kosong di belakang pion yang baru maju 2 langkah (-1,-1 jika tidak ada).
    // Nilai inilah yang membuat aturan En Passant (tangkapan sambil lewat) bisa terjadi.
    [System.NonSerialized]
    public Vector2Int enPassantTargetPos = new Vector2Int(-1, -1);

    void Start()
    {
        // Panggil pembangunan papan satu kali saat scene dimuat
        GenerateBoard();
    }

    // Membangun (menyemai) seluruh 64 petak papan secara prosedural
    public void GenerateBoard()
    // Layer x = 8 kali, layer y = 8 kali -> 64 petak secara total
    {
        for (int x = 0; x < boardSize; x++)
        {
            for (int y = 0; y < boardSize; y++)
            {
                // (x+y) genap = gelap, (x+y) ganjil = terang -> menghasilkan efek papan catur berselang
                bool isLightTile = (x + y) % 2 != 0;
                GameObject selectedPrefab = isLightTile ? lightTilePrefab : darkTilePrefab; // pilih prefab sesuai warna

                Vector3 position = GridToWorld(x, y); // ubah koordinat grid jadi posisi dunia
                GameObject tile = Instantiate(selectedPrefab, position, Quaternion.identity, transform); // buat objek petak
                tile.name = $"Tile_{x}_{y}"; // beri nama unik petak untuk memudahkan inspeksi di Scene View

                SpriteRenderer sr = tile.GetComponent<SpriteRenderer>();
                if (sr != null)
                {
                    sr.color = isLightTile ? lightTileColor : darkTileColor; // atur warna petak sesuai pengaturan Inspector
                }
            }
        }
    }

    // Menerjemahkan koordinat papan (x, y) menjadi posisi dunia 3D (petak = 1 unit jarak)
    public Vector3 GridToWorld(int x, int y)
    {
        // x papan -> sumbu X dunia, y papan -> sumbu Y dunia (posisi catur, papan mendatar)
        return new Vector3(x, y, 0f);
    }

    // Menerjemahkan posisi dunia 3D (hasil klik layar) menjadi koordinat papan (x, y)
    public Vector2Int WorldToGrid(Vector3 worldPos)
    {
        int x = Mathf.RoundToInt(worldPos.x); // pembulatan agar klik sedikit meleset tetap dianggap di petak yang benar
        int y = Mathf.RoundToInt(worldPos.y);
        return new Vector2Int(x, y);
    }

    // Mengembalikan true jika koordinat (objek Vector2Int) masih berada di dalam area papan 8x8
    public bool IsInsideBoard(Vector2Int position)
    {
        return position.x >= 0 && position.x < boardSize && position.y >= 0 && position.y < boardSize;
    }

    // Versi kedua yang menerima angka x, y terpisah; fungsi logikanya sama persis
    public bool IsInsideBoard(int x, int y)
    {
        return x >= 0 && x < boardSize && y >= 0 && y < boardSize;
    }

    // Mengambil bidak pada petak tertentu (mengembalikan null jika petak kosong atau koordinat di luar papan)
    public Piece GetPieceAt(int x, int y)
    {
        if (!IsInsideBoard(x, y)) return null; // cegah akses di luar batas array
        return boardGrid[x, y]; // kembalikan isi sel (bisa null jika petak kosong)
    }

    // Membuat (menyemai) satu bidak baru di petak tertentu, sekaligus mendaftarkannya ke papan data
    public Piece SpawnPiece(GameObject piecePrefab, TeamColor team, int x, int y)
    {
        if (piecePrefab == null) return null;

        GameObject obj = Instantiate(piecePrefab, GridToWorld(x, y), Quaternion.identity, transform); // buat objek bidak di posisi petak
        Piece piece = obj.GetComponent<Piece>(); // ambil referensi script Piece di objek tersebut

        piece.team = team;                              // tentukan tim bidak (Putih/Hitam)
        piece.currentPos = new Vector2Int(x, y);        // catat posisi awal bidak
        boardGrid[x, y] = piece;                        // daftarkan bidak ke papan data

        return piece; // kembalikan referensi agar pemanggil bisa langsung memakainya
    }

    // ----------------------------------------------------------------
    // FITUR UNDO: memfoto & memulihkan kondisi papan
    // ----------------------------------------------------------------

    // Membuat "foto" (snapshot) seluruh papan: isi tiap petak + penanda hasMoved tiap bidak.
    // Foto dipakai: 1) untuk Undo  2) untuk mendeteksi Seri akibat Posisi Terulang 3 kali
    public BoardSnapshot TakeSnapshot()
    {
        BoardSnapshot snap = new BoardSnapshot();      // siapkan wadah snapshot kosong
        BoardSnapshot.PieceInfo[,] infos = new BoardSnapshot.PieceInfo[8, 8]; // tabel 8x8 untuk menampung info

        for (int x = 0; x < 8; x++)
        {
            for (int y = 0; y < 8; y++)
            {
                Piece p = boardGrid[x, y];
                if (p != null)
                {
                    // Petak terisi: catat jenis bidak, tim, dan status "sudah pernah bergerak"
                    infos[x, y] = new BoardSnapshot.PieceInfo(p.pieceType, p.team, p.hasMoved);
                }
                else
                {
                    // Petak kosong: catat jenis None (tanda bahwa tidak ada bidak)
                    infos[x, y] = new BoardSnapshot.PieceInfo(PieceType.None, TeamColor.White, false);
                }
            }
        }

        snap.pieceTable = infos;                                // simpan tabel bidak ke snapshot
        snap.enPassantTarget = enPassantTargetPos;              // simpan juga petak En Passant yang aktif
        return snap;
    }

    // Memulihkan papan dari "foto" (snapshot).
    // Dipakai saat player membatalkan langkah (Undo): objek bidak ikut dihapus/dibuat ulang,
    // lalu semua hasMoved dikembalikan persis seperti foto agar logika Rokade tidak bocor.
    public void RestoreSnapshot(BoardSnapshot snap)
    {
        // Hapus seluruh bidak yang sedang ada di papan (objek dunia + papan data)
        ClearAllPieces();

        // Susun ulang bidak sesuai isi foto
        for (int x = 0; x < 8; x++)
        {
            for (int y = 0; y < 8; y++)
            {
                BoardSnapshot.PieceInfo info = snap.pieceTable[x, y];
                if (info.type != PieceType.None)
                {
                    Piece spawned = SpawnPiece(GetPrefabForType(info.type, info.team), info.team, x, y);
                    if (spawned != null)
                    {
                        spawned.hasMoved = info.hasMoved; // pulihkan penanda sudah-pernah-bergerak
                    }
                }
            }
        }

        // Pulihkan juga petak En Passant yang aktif agar tangkapan berikutnya tidak salah
        enPassantTargetPos = snap.enPassantTarget;
    }

    // Menghapus semua bidak dari papan (dipakai oleh RestoreSnapshot)
    private void ClearAllPieces()
    {
        for (int x = 0; x < 8; x++)
        {
            for (int y = 0; y < 8; y++)
            {
                Piece p = boardGrid[x, y];
                if (p != null)
                {
                    Destroy(p.gameObject);   // hancurkan objek bidak di dunia
                    boardGrid[x, y] = null;  // kosongkan sel data
                }
            }
        }
    }

    // Mencari prefab bidak berdasarkan jenis & tim (dipakai oleh RestoreSnapshot)
    private GameObject GetPrefabForType(PieceType type, TeamColor team)
    {
        // Gunakan TestPieceSpawner sebagai "gudang prefab" karena semua prefab bidak sudah terhubung di sana
        TestPieceSpawner spawner = FindAnyObjectByType<TestPieceSpawner>();
        if (spawner == null) return null;

        bool white = (team == TeamColor.White);
        switch (type)
        {
            case PieceType.Pawn:   return white ? spawner.whitePawn : spawner.blackPawn;
            case PieceType.Rook:   return white ? spawner.whiteRook : spawner.blackRook;
            case PieceType.Knight: return white ? spawner.whiteKnight : spawner.blackKnight;
            case PieceType.Bishop: return white ? spawner.whiteBishop : spawner.blackBishop;
            case PieceType.Queen:  return white ? spawner.whiteQueen : spawner.blackQueen;
            case PieceType.King:   return white ? spawner.whiteKing : spawner.blackKing;
            default: return null;
        }
    }

    // Membuat "sidik jari" teks dari tabel bidak (dipakai hitung pengulangan posisi untuk seri)
    public string GetPositionSignature()
    {
        return GetPositionSignature(TeamColor.White);
    }

    public string GetPositionSignature(TeamColor currentTurn)
    {
        // Urutan susunan menjadi teks seperti "P1P1...K4N3..." dengan tim ditandai (W/H)
        // Dua posisi identik akan menghasilkan teks yang SAMA PERSIS, sehingga mudah dibandingkan
        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        for (int y = 0; y < 8; y++)
        {
            for (int x = 0; x < 8; x++)
            {
                Piece p = boardGrid[x, y];
                if (p == null)
                {
                    sb.Append('.'); // titik = petak kosong
                }
                else
                {
                    char typeChar = PieceToChar(p.pieceType);
                    char teamChar = (p.team == TeamColor.White) ? 'W' : 'H';
                    sb.Append(teamChar).Append(typeChar);
                }
            }
            sb.Append('|'); // pemisah baris agar 2 pola tidak kebetulan menempel
        }
        sb.Append(currentTurn == TeamColor.White ? 'W' : 'H');
        return sb.ToString();
    }

    // Mengubah jenis bidak menjadi satu huruf (bobot sederhana untuk sidik jari)
    private static char PieceToChar(PieceType type)
    {
        switch (type)
        {
            case PieceType.Pawn:   return 'P';
            case PieceType.Rook:   return 'R';
            case PieceType.Knight: return 'N';
            case PieceType.Bishop: return 'B';
            case PieceType.Queen:  return 'Q';
            case PieceType.King:   return 'K';
            default: return '?';
        }
    }
}

// Kelas data sederhana: sebuah "foto" keadaan papan pada satu momen
public class BoardSnapshot
{
    // Tabel 8x8 berisi informasi per petak: jenis bidak, tim, dan apakah sudah pernah bergerak
    public PieceInfo[,] pieceTable;
    // Petak En Passant yang aktif saat foto diambil
    public Vector2Int enPassantTarget;

    public struct PieceInfo
    {
        public PieceType type;    // jenis bidak (None jika petak kosong)
        public TeamColor team;    // tim bidak
        public bool hasMoved;     // apakah bidak sudah pernah bergerak

        public PieceInfo(PieceType t, TeamColor tm, bool moved)
        {
            type = t;
            team = tm;
            hasMoved = moved;
        }
    }
}
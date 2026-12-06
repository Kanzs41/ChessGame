// File ini berisi "daftar pilihan" (enumerator) yang dipakai di seluruh game.
// Menambahkan nilai baru di sini sama dengan menambah "status" yang bisa dimiliki game.

public enum TeamColor
{
    White,   // Tim Putih
    Black    // Tim Hitam
}

public enum PieceType
{
    None,    // (internal) bukan bidak nyata - dipakai sebagai penanda petak kosong
    Pawn,    // Pion
    Rook,    // Benteng
    Knight,  // Kuda
    Bishop,  // Gajah
    Queen,   // Menteri/Ratu
    King     // Raja
}

public enum GameState
{
    Playing,    // Jalannya permainan normal
    Check,      // Raja sedang diincar lawan
    Checkmate,  // Raja terancam & tidak ada jalan keluar -> lawan menang
    Stalemate,  // Raja aman tapi tidak ada langkah sah -> seri (Stalemate)
    Draw        // Seri karena aturan catur (50 langkah / pengulangan 3x / material kurang)
}
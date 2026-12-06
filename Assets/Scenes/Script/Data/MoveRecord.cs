using UnityEngine;

// Class MoveRecord = "catatan lengkap" tentang SATU langkah yang baru saja terjadi.
// Setiap langkah disimpan ke dalam daftar riwayat (history) di GameManager,
// sehingga fitur UNDO bisa mengembalikan papan ke kondisi persis sebelum langkah itu.
public class MoveRecord
{
    // --- Identitas langkah ---
    public Vector2Int fromPos;          // Petak asal bidak (sebelum bergerak)
    public Vector2Int toPos;            // Petak tujuan bidak (setelah bergerak)
    public TeamColor moverTeam;         // Tim yang melangkah (Putih/Hitam) - giliran kembali ke tim ini saat Undo
    public PieceType pieceType;         // Jenis bidak yang bergerak (Pion, Kuda, dst)

    // --- Data Promosi Pion (hanya terisi jika langkah ini berujung pada promosi) ---
    public bool wasPromotion;           // true jika pion mencapai baris ujung
    public PieceType promoChosen;       // Bidak pengganti yang dipilih pemain (Ratu/Benteng/Gajah/Kuda)

    // --- Pemulihan aturan 50 langkah ---
    public int fiftyMoveCounterBefore;  // Nilai penghitung 50 langkah SEBELUM langkah ini

    // --- Kondisi papan SEBELUM langkah (inti dari fitur Undo) ---
    public Vector2Int enPassantBefore;  // Petak En Passant yang aktif sebelum langkah ini
    public BoardSnapshot snapshotBefore;// "Foto" lengkap seluruh papan sebelum langkah ini
                                        // (isi semua petak + penanda hasMoved tiap bidak)
}
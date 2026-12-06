using System.Collections.Generic;
using UnityEngine;

// "abstract" berarti class ini adalah cetakan induk, tidak ditempel langsung ke objek,
// melainkan diwarisi oleh Pawn, Rook, Knight, Bishop, Queen, dan King.
public abstract class Piece : MonoBehaviour
{
    [Header("Identitas Bidak")]
    public TeamColor team;
    public PieceType pieceType;
    public Vector2Int currentPos;
    public bool hasMoved = false; // Penanda untuk langkah awal Pion 2 petak & aturan Rokade

    protected virtual void Start()
    {
        // Tegakkan sprite bidak jika kamera sedang diputar 180 derajat untuk pemain Hitam
        if (ResponsiveBoardCamera.IsBoardFlipped)
        {
            transform.rotation = Quaternion.Euler(0f, 0f, 180f);
        }
    }

    // Setiap bidak turunan WAJIB mengisi rumus geraknya sendiri pada fungsi ini
    public abstract List<Vector2Int> GetAvailableMoves(BoardManager board);
}
using System.Collections.Generic;
using UnityEngine;

// Wajib mewarisi 'Piece' (bukan 'MonoBehaviour') agar dikenali oleh BoardManager & GameManager
public class Rook : Piece
{
    private void Awake()
    {
        pieceType = PieceType.Rook;
    }

    public override List<Vector2Int> GetAvailableMoves(BoardManager board)
    {
        List<Vector2Int> moves = new List<Vector2Int>();

        // 4 arah gerak lurus Benteng: Atas, Bawah, Kanan, Kiri
        Vector2Int[] directions = new Vector2Int[]
        {
            Vector2Int.up,
            Vector2Int.down,
            Vector2Int.right,
            Vector2Int.left
        };

        foreach (Vector2Int dir in directions)
        {
            Vector2Int checkPos = currentPos + dir;

            // Terus meluncur searah garis lurus selama masih di dalam papan 8x8
            while (board.IsInsideBoard(checkPos))
            {
                Piece targetPiece = board.GetPieceAt(checkPos.x, checkPos.y);

                if (targetPiece == null)
                {
                    // Petak kosong: simpan sebagai langkah sah, lalu lanjut cek petak berikutnya
                    moves.Add(checkPos);
                }
                else
                {
                    // Terhalang bidak: jika milik lawan boleh dimakan, lalu hentikan jalur ini
                    if (targetPiece.team != this.team)
                    {
                        moves.Add(checkPos);
                    }
                    break;
                }

                checkPos += dir;
            }
        }

        return moves;
    }
}
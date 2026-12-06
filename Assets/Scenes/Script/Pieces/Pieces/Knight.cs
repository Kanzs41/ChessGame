using System.Collections.Generic;
using UnityEngine;

public class Knight : Piece
{
    private void Awake()
    {
        pieceType = PieceType.Knight;
    }

    public override List<Vector2Int> GetAvailableMoves(BoardManager board)
    {
        List<Vector2Int> moves = new List<Vector2Int>();

        // 8 titik lompatan huruf L (kombinasi 2 langkah satu sumbu + 1 langkah sumbu tegak lurus)
        Vector2Int[] jumpOffsets = new Vector2Int[]
        {
            new Vector2Int(1, 2),
            new Vector2Int(2, 1),
            new Vector2Int(2, -1),
            new Vector2Int(1, -2),
            new Vector2Int(-1, -2),
            new Vector2Int(-2, -1),
            new Vector2Int(-2, 1),
            new Vector2Int(-1, 2)
        };

        foreach (Vector2Int offset in jumpOffsets)
        {
            Vector2Int targetPos = currentPos + offset;

            // Pastikan titik pendaratan tidak keluar dari papan 8x8
            if (board.IsInsideBoard(targetPos))
            {
                Piece targetPiece = board.GetPieceAt(targetPos.x, targetPos.y);

                // Kuda boleh mendarat jika petak kosong atau berisi bidak lawan
                if (targetPiece == null || targetPiece.team != this.team)
                {
                    moves.Add(targetPos);
                }
            }
        }

        return moves;
    }
}
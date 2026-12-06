using System.Collections.Generic;
using UnityEngine;

public class Queen : Piece
{
    private void Awake()
    {
        pieceType = PieceType.Queen;
    }

    public override List<Vector2Int> GetAvailableMoves(BoardManager board)
    {
        List<Vector2Int> moves = new List<Vector2Int>();

        // 8 arah gerak Menteri: 4 arah lurus (Rook) + 4 arah diagonal (Bishop)
        Vector2Int[] directions = new Vector2Int[]
        {
            Vector2Int.up,
            Vector2Int.down,
            Vector2Int.right,
            Vector2Int.left,
            new Vector2Int(1, 1),
            new Vector2Int(1, -1),
            new Vector2Int(-1, 1),
            new Vector2Int(-1, -1)
        };

        foreach (Vector2Int dir in directions)
        {
            Vector2Int checkPos = currentPos + dir;

            while (board.IsInsideBoard(checkPos))
            {
                Piece targetPiece = board.GetPieceAt(checkPos.x, checkPos.y);

                if (targetPiece == null)
                {
                    moves.Add(checkPos);
                }
                else
                {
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
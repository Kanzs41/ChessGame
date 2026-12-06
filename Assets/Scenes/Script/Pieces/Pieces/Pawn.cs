using System.Collections.Generic;
using UnityEngine;

public class Pawn : Piece
{
    private void Awake()
    {
        pieceType = PieceType.Pawn;
    }

    public override List<Vector2Int> GetAvailableMoves(BoardManager board)
    {
        List<Vector2Int> moves = new List<Vector2Int>();

        // Putih bergerak naik (+1 pada sumbu Y), Hitam bergerak turun (-1 pada sumbu Y)
        int direction = (team == TeamColor.White) ? 1 : -1;

        // 1. Gerak maju 1 petak (hanya boleh jika petak di depannya kosong)
        Vector2Int oneStep = new Vector2Int(currentPos.x, currentPos.y + direction);
        if (board.IsInsideBoard(oneStep) && board.GetPieceAt(oneStep.x, oneStep.y) == null)
        {
            moves.Add(oneStep);

            // 2. Gerak maju 2 petak pada langkah pertama
            if (!hasMoved)
            {
                Vector2Int twoSteps = new Vector2Int(currentPos.x, currentPos.y + (direction * 2));
                if (board.IsInsideBoard(twoSteps) && board.GetPieceAt(twoSteps.x, twoSteps.y) == null)
                {
                    moves.Add(twoSteps);
                }
            }
        }

        // 3. Serangan diagonal kiri (-1) dan kanan (+1) + En Passant
        int[] captureOffsets = { -1, 1 };
        foreach (int offset in captureOffsets)
        {
            Vector2Int diagPos = new Vector2Int(currentPos.x + offset, currentPos.y + direction);

            if (board.IsInsideBoard(diagPos))
            {
                Piece targetPiece = board.GetPieceAt(diagPos.x, diagPos.y);

                // Makan bidak lawan secara normal di petak diagonal
                if (targetPiece != null && targetPiece.team != this.team)
                {
                    moves.Add(diagPos);
                }
                // Tangkap sambil lalu (En Passant) ke petak kosong di belakang pion lawan
                else if (targetPiece == null && diagPos == board.enPassantTargetPos)
                {
                    moves.Add(diagPos);
                }
            }
        }

        return moves;
    }
}
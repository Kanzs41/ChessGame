using System.Collections.Generic;
using UnityEngine;

public class King : Piece
{
    // Variabel pengaman agar pengecekan ancaman musuh tidak memicu loop berulang antar-Raja
    private static bool isCheckingCastleSafety = false;

    private void Awake()
    {
        pieceType = PieceType.King;
    }

    public override List<Vector2Int> GetAvailableMoves(BoardManager board)
    {
        List<Vector2Int> moves = new List<Vector2Int>();

        // 8 petak di sekeliling Raja (jarak 1 langkah ke segala arah)
        Vector2Int[] stepOffsets = new Vector2Int[]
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

        foreach (Vector2Int offset in stepOffsets)
        {
            Vector2Int targetPos = currentPos + offset;

            if (board.IsInsideBoard(targetPos))
            {
                Piece targetPiece = board.GetPieceAt(targetPos.x, targetPos.y);

                // Raja boleh melangkah jika petak kosong atau memakan bidak lawan
                if (targetPiece == null || targetPiece.team != this.team)
                {
                    moves.Add(targetPos);
                }
            }
        }

        // Panggil pengecekan Rokade sebelum mengembalikan daftar langkah
        AddCastlingMoves(moves, board);

        return moves;
    }

    private void AddCastlingMoves(List<Vector2Int> moves, BoardManager board)
    {
        if (hasMoved || isCheckingCastleSafety || board == null) return;

        isCheckingCastleSafety = true;
        try
        {
            // Pastikan Raja tidak sedang dalam kondisi Skak saat ini
            if (!IsSquareUnderAttack(currentPos, board))
            {
                int y = currentPos.y;

                // 1. Rokade Pendek / Sisi Raja (Kingside: Raja x=4 -> x=6, Benteng di x=7)
                if (CanCastleToSide(7, new int[] { 5, 6 }, new int[] { 5, 6 }, board))
                {
                    moves.Add(new Vector2Int(6, y));
                }

                // 2. Rokade Panjang / Sisi Ratu (Queenside: Raja x=4 -> x=2, Benteng di x=0)
                if (CanCastleToSide(0, new int[] { 1, 2, 3 }, new int[] { 3, 2 }, board))
                {
                    moves.Add(new Vector2Int(2, y));
                }
            }
        }
        finally
        {
            isCheckingCastleSafety = false;
        }
    }

    private bool CanCastleToSide(int rookX, int[] emptyColumns, int[] safeColumns, BoardManager board)
    {
        int y = currentPos.y;
        Piece rook = board.GetPieceAt(rookX, y);

        // Syarat 1: Benteng ada, satu tim, dan belum pernah bergerak
        if (rook == null || rook.pieceType != PieceType.Rook || rook.team != team || rook.hasMoved)
            return false;

        // Syarat 2: Semua petak di antara Raja dan Benteng harus kosong
        foreach (int col in emptyColumns)
        {
            if (board.GetPieceAt(col, y) != null)
                return false;
        }

        // Syarat 3: Petak yang dilewati dan ditempati Raja tidak boleh terancam bidak lawan
        foreach (int col in safeColumns)
        {
            if (IsSquareUnderAttack(new Vector2Int(col, y), board))
                return false;
        }

        return true;
    }

    private bool IsSquareUnderAttack(Vector2Int targetSquare, BoardManager board)
    {
        for (int x = 0; x < 8; x++)
        {
            for (int y = 0; y < 8; y++)
            {
                Piece enemy = board.boardGrid[x, y];
                if (enemy != null && enemy.team != team)
                {
                    if (enemy.pieceType == PieceType.Pawn)
                    {
                        int dir = (enemy.team == TeamColor.White) ? 1 : -1;
                        if (targetSquare.y == enemy.currentPos.y + dir &&
                            Mathf.Abs(targetSquare.x - enemy.currentPos.x) == 1)
                        {
                            return true;
                        }
                    }
                    else if (enemy.GetAvailableMoves(board).Contains(targetSquare))
                    {
                        return true;
                    }
                }
            }
        }
        return false;
    }
}
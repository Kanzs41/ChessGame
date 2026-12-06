using UnityEngine;

public class TestPieceSpawner : MonoBehaviour
{
    [Header("Referensi Papan")]
    public BoardManager board;

    [Header("Prefab Bidak Putih")]
    public GameObject whitePawn;
    public GameObject whiteRook;
    public GameObject whiteKnight;
    public GameObject whiteBishop;
    public GameObject whiteQueen;
    public GameObject whiteKing;

    [Header("Prefab Bidak Hitam")]
    public GameObject blackPawn;
    public GameObject blackRook;
    public GameObject blackKnight;
    public GameObject blackBishop;
    public GameObject blackQueen;
    public GameObject blackKing;

    void Start()
    {
        if (board == null) return;
        SpawnFullChessBoard();
    }

    // Catatan pola koordinat papan catur standar (x: 0-7 dari kiri ke kanan, y: 0-7 dari bawah ke atas)
    private void SpawnFullChessBoard()
    {
        // 1. Baris Pion (Putih di baris y = 1, Hitam di baris y = 6)
        for (int x = 0; x < 8; x++)
        {
            board.SpawnPiece(whitePawn, TeamColor.White, x, 1);
            board.SpawnPiece(blackPawn, TeamColor.Black, x, 6);
        }

        // 2. Baris Perwira Putih (y = 0)
        board.SpawnPiece(whiteRook,   TeamColor.White, 0, 0);
        board.SpawnPiece(whiteKnight, TeamColor.White, 1, 0);
        board.SpawnPiece(whiteBishop, TeamColor.White, 2, 0);
        board.SpawnPiece(whiteQueen,  TeamColor.White, 3, 0);
        board.SpawnPiece(whiteKing,   TeamColor.White, 4, 0);
        board.SpawnPiece(whiteBishop, TeamColor.White, 5, 0);
        board.SpawnPiece(whiteKnight, TeamColor.White, 6, 0);
        board.SpawnPiece(whiteRook,   TeamColor.White, 7, 0);

        // 3. Baris Perwira Hitam (y = 7)
        board.SpawnPiece(blackRook,   TeamColor.Black, 0, 7);
        board.SpawnPiece(blackKnight, TeamColor.Black, 1, 7);
        board.SpawnPiece(blackBishop, TeamColor.Black, 2, 7);
        board.SpawnPiece(blackQueen,  TeamColor.Black, 3, 7);
        board.SpawnPiece(blackKing,   TeamColor.Black, 4, 7);
        board.SpawnPiece(blackBishop, TeamColor.Black, 5, 7);
        board.SpawnPiece(blackKnight, TeamColor.Black, 6, 7);
        board.SpawnPiece(blackRook,   TeamColor.Black, 7, 7);
    }
}
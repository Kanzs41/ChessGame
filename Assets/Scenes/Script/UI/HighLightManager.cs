using System.Collections.Generic;
using UnityEngine;

public class HighLightManager : MonoBehaviour
{
    [Header("Referensi Sistem")]
    public BoardManager board;

    [Header("Prefab Penanda Visual")]
    [Tooltip("Prefab titik/bingkai untuk menandai petak tujuan yang sah")]
    public GameObject moveHighlightPrefab;
    [Tooltip("Prefab bingkai merah untuk menandai posisi Raja saat Skak (opsional)")]
    public GameObject checkHighlightPrefab;

    [Header("Warna Sorotan Otomatis")]
    public Color lastMoveColor = new Color(1f, 0.9f, 0.1f, 0.6f);     // Kuning transparan
    public Color checkFallbackColor = new Color(1f, 0.15f, 0.15f, 0.85f); // Merah menyala

    // Catatan Konsep (Object Tracking):
    // Semua objek penanda yang muncul disimpan ke dalam List ini
    // agar mudah dilacak dan dihancurkan serentak saat bidak selesai jalan.
    private List<GameObject> activeHighlights = new List<GameObject>();
    private List<GameObject> lastMoveHighlights = new List<GameObject>();
    private GameObject activeCheckHighlight;

    // 1. Memunculkan tanda di semua petak koordinat yang boleh dipijak
    public void ShowMoveHighlights(List<Vector2Int> validMoves)
    {
        ClearMoveHighlights();

        if (moveHighlightPrefab == null || board == null) return;

        foreach (Vector2Int pos in validMoves)
        {
            Vector3 worldPos = board.GridToWorld(pos.x, pos.y);
            GameObject marker = Instantiate(moveHighlightPrefab, worldPos, Quaternion.identity, transform);
            activeHighlights.Add(marker);
        }
    }

    // 2. Menghapus seluruh penanda langkah dari papan
    public void ClearMoveHighlights()
    {
        foreach (GameObject marker in activeHighlights)
        {
            if (marker != null)
            {
                Destroy(marker);
            }
        }
        activeHighlights.Clear();
    }

    // 3. Menandai petak Raja dengan peringatan merah saat terjadi Skak
    public void ShowCheckHighlight(Vector2Int kingPos)
    {
        ClearCheckHighlight();
        if (board == null) return;

        Vector3 worldPos = board.GridToWorld(kingPos.x, kingPos.y);

        // Jika slot Check Highlight Prefab kosong (atau keliru mengarah ke objek papan di scene),
        // otomatis pakai Move Highlight Prefab berwarna merah
        if (checkHighlightPrefab != null && checkHighlightPrefab != gameObject && checkHighlightPrefab.GetComponent<BoardManager>() == null)
        {
            activeCheckHighlight = Instantiate(checkHighlightPrefab, worldPos, Quaternion.identity, transform);
        }
        else if (moveHighlightPrefab != null)
        {
            activeCheckHighlight = Instantiate(moveHighlightPrefab, worldPos, Quaternion.identity, transform);
            SpriteRenderer sr = activeCheckHighlight.GetComponent<SpriteRenderer>();
            if (sr != null) sr.color = checkFallbackColor;
        }
    }

    // 4. Menghapus tanda peringatan Skak setelah Raja selamat
    public void ClearCheckHighlight()
    {
        if (activeCheckHighlight != null)
        {
            Destroy(activeCheckHighlight);
            activeCheckHighlight = null;
        }
    }

    // 5. Menandai petak asal & tujuan dari bidak yang baru saja jalan
    public void ShowLastMove(Vector2Int fromPos, Vector2Int toPos)
    {
        ClearLastMove();
        if (moveHighlightPrefab == null || board == null) return;

        SpawnLastMoveMarker(fromPos);
        SpawnLastMoveMarker(toPos);
    }

    public void ClearLastMove()
    {
        foreach (GameObject marker in lastMoveHighlights)
        {
            if (marker != null) Destroy(marker);
        }
        lastMoveHighlights.Clear();
    }

    private void SpawnLastMoveMarker(Vector2Int gridPos)
    {
        Vector3 worldPos = board.GridToWorld(gridPos.x, gridPos.y);
        GameObject marker = Instantiate(moveHighlightPrefab, worldPos, Quaternion.identity, transform);
        SpriteRenderer sr = marker.GetComponent<SpriteRenderer>();
        if (sr != null) sr.color = lastMoveColor;
        lastMoveHighlights.Add(marker);
    }
}
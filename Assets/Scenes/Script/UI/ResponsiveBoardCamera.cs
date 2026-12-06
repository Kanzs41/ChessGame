using UnityEngine;
using Unity.Netcode;

// Memastikan skrip ini hanya bisa dipasang pada objek yang memiliki komponen Camera
[RequireComponent(typeof(Camera))]
public class ResponsiveBoardCamera : MonoBehaviour
{
    [Header("Ukuran Area Papan")]
    public int boardWidth = 8;
    public int boardHeight = 8;

    [Header("Jarak Tepi Layar (Margin)")]
    [Tooltip("Ruang kosong di sekeliling papan agar tidak menempel langsung ke tepi layar")]
    public float padding = 1.2f;

    // Penanda global apakah papan sedang diputar (true saat bermain sebagai Client/Hitam)
    public static bool IsBoardFlipped { get; private set; }

    private Camera cam;
    private float lastAspect;

    void Awake()
    {
        cam = GetComponent<Camera>();
        cam.orthographic = true; // Memastikan kamera menggunakan mode 2D Orthographic
        IsBoardFlipped = IsMultiplayerClient();
    }

    void Start()
    {
        CenterCameraOnBoard();
        AdjustCameraZoom();
        ApplyPerspectiveOrientation();
    }

    void Update()
    {
        // Mengecek jika ukuran jendela Windows diubah atau layar HP diputar (rotasi)
        float currentAspect = (float)Screen.width / Screen.height;
        if (!Mathf.Approximately(currentAspect, lastAspect))
        {
            AdjustCameraZoom();
        }
    }

    // 1. Mengarahkan titik tengah kamera tepat ke pusat papan 8x8 -> (3.5, 3.5)
    public void CenterCameraOnBoard()
    {
        float centerX = (boardWidth - 1) / 2f;
        float centerY = (boardHeight - 1) / 2f;
        transform.position = new Vector3(centerX, centerY, -10f);
    }

    // 2. Menghitung ukuran zoom kamera berdasarkan rasio lebar dan tinggi layar
    public void AdjustCameraZoom()
    {
        float screenAspect = (float)Screen.width / Screen.height;
        lastAspect = screenAspect;

        float totalWidth = boardWidth + (padding * 2f);
        float totalHeight = boardHeight + (padding * 2f);
        float targetAspect = totalWidth / totalHeight;

        if (screenAspect >= targetAspect)
        {
            // Layar lebih lebar dari papan (contoh: monitor PC / Landscape) -> patokan pada tinggi papan
            cam.orthographicSize = totalHeight / 2f;
        }
        else
        {
            // Layar lebih tinggi/sempit dari papan (contoh: HP Android / Portrait) -> sesuaikan agar lebar tidak terpotong
            float differenceInSize = targetAspect / screenAspect;
            cam.orthographicSize = (totalHeight / 2f) * differenceInSize;
        }
    }

    // 3. Memutar kamera 180 derajat jika pemain adalah Client (tim Hitam) di mode Multiplayer
    public void ApplyPerspectiveOrientation()
    {
        SetBoardFlipped(IsMultiplayerClient());
    }

    public void ToggleFlipBoard()
    {
        SetBoardFlipped(!IsBoardFlipped);
    }

    public void SetBoardFlipped(bool flipped)
    {
        IsBoardFlipped = flipped;
        float zAngle = IsBoardFlipped ? 180f : 0f;

        transform.rotation = Quaternion.Euler(0f, 0f, zAngle);

        // Ikut putar seluruh bidak yang sudah muncul di papan agar posisinya tetap tegak
        Piece[] allPieces = FindObjectsByType<Piece>();
        foreach (Piece piece in allPieces)
        {
            piece.transform.rotation = Quaternion.Euler(0f, 0f, zAngle);
        }
    }

    private bool IsMultiplayerClient()
    {
        return NetworkManager.Singleton != null
               && NetworkManager.Singleton.IsListening
               && !NetworkManager.Singleton.IsServer;
    }
}
using System.Collections;
using System.Runtime.InteropServices;
using UnityEngine;

public class ScreenshotManager: Singleton<ScreenshotManager> {

    [Header("Settings")]
    public Texture2D watermarkTexture;
    [Tooltip("Watermark height as a share of the screenshot height, so it covers the same part of the picture " +
             "on any screen. It is never drawn larger than the texture itself.")]
    [Range(0.02f, 0.2f)] public float watermarkHeightShare = 0.04f;
    [Tooltip("Gap between the watermark and the right and bottom edges, as a share of the screenshot height")]
    [Range(0f, 0.1f)] public float watermarkMarginShare = 0.015f;
    public LayerMask uiLayerMask;

    [DllImport("__Internal")]
    private static extern void DownloadImage(byte[] array, int byteLength, string fileName);

    public void DownloadScreenshot() {
        StartCoroutine(CaptureScreenshotRoutine());
    }

    private IEnumerator CaptureScreenshotRoutine() {
        // Wait for end of frame to ensure active rendering is complete
        yield return new WaitForEndOfFrame();

        Camera mainCamera = Camera.main;

        int width = Screen.width;
        int height = Screen.height;

        // 1. Temporarily remove UI layer from Main Camera Culling Mask
        int originalCullingMask = mainCamera.cullingMask;
        mainCamera.cullingMask &= ~uiLayerMask;

        // 2. Render camera view to a RenderTexture
        RenderTexture rt = new RenderTexture(width, height, 24);
        mainCamera.targetTexture = rt;
        RenderTexture.active = rt;
        mainCamera.Render();

        // 3. Read pixels into a Texture2D
        Texture2D screenShot = new Texture2D(width, height, TextureFormat.RGB24, false);
        screenShot.ReadPixels(new Rect(0, 0, width, height), 0, 0);

        // Restore camera settings immediately
        mainCamera.targetTexture = null;
        RenderTexture.active = null;
        mainCamera.cullingMask = originalCullingMask;
        Destroy(rt);

        // 4. Draw Watermark if assigned
        if (watermarkTexture != null) {
            ApplyWatermark(screenShot, watermarkTexture);
        }

        screenShot.Apply();

        // 5. Encode to PNG
        byte[] imageBytes = screenShot.EncodeToPNG();
        Destroy(screenShot);

        // 6. Download file in WebGL browser
#if UNITY_WEBGL && !UNITY_EDITOR
        DownloadImage(imageBytes, imageBytes.Length, "Screenshot.png");
#else
        System.IO.File.WriteAllBytes(Application.dataPath + "/Screenshot.png", imageBytes);
        Debug.Log($"Screenshot saved to {Application.dataPath + "/Screenshot.png"} (Editor Mode)");
#endif
    }

    // Draws the watermark in the bottom-right corner, scaled to the screenshot's height (see watermarkHeightShare).
    private void ApplyWatermark(Texture2D background, Texture2D watermark) {
        float scale = Mathf.Min(1f, background.height * watermarkHeightShare / watermark.height);
        int width = Mathf.Max(1, Mathf.RoundToInt(watermark.width * scale));
        int height = Mathf.Max(1, Mathf.RoundToInt(watermark.height * scale));
        int margin = Mathf.RoundToInt(background.height * watermarkMarginShare);
        int startX = background.width - width - margin;
        int startY = margin;

        // When shrinking, average several samples per pixel so the thin logo stripes don't alias
        int samples = Mathf.Clamp(Mathf.CeilToInt(1f / scale), 1, 4);

        for (int x = 0; x < width; x++) {
            int targetX = startX + x;
            if (targetX < 0 || targetX >= background.width) continue;

            for (int y = 0; y < height; y++) {
                int targetY = startY + y;
                if (targetY < 0 || targetY >= background.height) continue;

                Color sum = Color.clear;
                for (int sx = 0; sx < samples; sx++) {
                    for (int sy = 0; sy < samples; sy++) {
                        float u = (x + (sx + 0.5f) / samples) / width;
                        float v = (y + (sy + 0.5f) / samples) / height;
                        sum += watermark.GetPixelBilinear(u, v);
                    }
                }
                Color watermarkPixel = sum / (samples * samples);
                if (watermarkPixel.a <= 0f) continue;

                Color backgroundPixel = background.GetPixel(targetX, targetY);
                background.SetPixel(targetX, targetY, Color.Lerp(backgroundPixel, watermarkPixel, watermarkPixel.a));
            }
        }
    }
}

using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace NarrativePipeline
{
    /// <summary>
    /// A throwaway stage for screenshots: a camera, a Screen Space - Camera canvas and an instance of the dialogue
    /// box, rendered into a RenderTexture. Works without a window (batchmode), but not with <c>-nographics</c>:
    /// check <see cref="IsSupported"/>.
    /// </summary>
    public sealed class ViewCapture : IDisposable
    {
        public static bool IsSupported => SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;

        readonly GameObject root;
        readonly DynamicFontGuard fontGuard;
        public Camera Camera { get; }
        public Canvas Canvas { get; }
        public DialogueBoxView View { get; }
        public int Width { get; }
        public int Height { get; }

        public ViewCapture(DialogueBoxView viewPrefab, int width = 1920, int height = 1080, Color? background = null)
        {
            if (viewPrefab == null) throw new ArgumentNullException(nameof(viewPrefab));
            Width = width; Height = height;
            root = new GameObject("ViewCapture") { hideFlags = HideFlags.HideAndDontSave };
            Camera = new GameObject("Camera", typeof(Camera)).GetComponent<Camera>();
            Camera.transform.SetParent(root.transform, false);
            Camera.clearFlags = CameraClearFlags.SolidColor;
            Camera.backgroundColor = background ?? new Color(0.08f, 0.09f, 0.11f);
            Camera.orthographic = true;
            Camera.enabled = false;

            Canvas = new GameObject("Canvas", typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler)).GetComponent<Canvas>();
            Canvas.transform.SetParent(root.transform, false);
            Canvas.renderMode = RenderMode.ScreenSpaceCamera;
            Canvas.worldCamera = Camera;
            Canvas.planeDistance = 1f;
            var scaler = Canvas.GetComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            View = Object.Instantiate(viewPrefab, Canvas.transform, false);
            fontGuard = new DynamicFontGuard(View.SpeakerText ? View.SpeakerText.font : null, View.BodyText ? View.BodyText.font : null,
                View.ChoiceLabel ? View.ChoiceLabel.font : null);
        }

        /// <summary>Renders the stage; the caller owns the returned texture.</summary>
        public Texture2D Render()
        {
            if (!IsSupported) throw new InvalidOperationException("No graphics device (-nographics): nothing can be rendered.");
            var rt = RenderTexture.GetTemporary(Width, Height, 24, RenderTextureFormat.ARGB32);
            var previousActive = RenderTexture.active;
            try
            {
                Camera.targetTexture = rt;
                Canvas.ForceUpdateCanvases();
                Camera.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                tex.Apply();
                return tex;
            }
            finally
            {
                Camera.targetTexture = null;
                RenderTexture.active = previousActive;
                RenderTexture.ReleaseTemporary(rt);
            }
        }

        public byte[] RenderPng()
        {
            var tex = Render();
            try { return tex.EncodeToPNG(); }
            finally { Object.DestroyImmediate(tex); }
        }

        /// <summary>Fraction of pixels that differ from the camera's background colour (0 = blank image).</summary>
        public float Coverage(Texture2D tex)
        {
            Color32 bg = Camera.backgroundColor;
            var px = tex.GetPixels32();
            int diff = 0;
            foreach (var p in px)
                if (Math.Abs(p.r - bg.r) > 8 || Math.Abs(p.g - bg.g) > 8 || Math.Abs(p.b - bg.b) > 8) diff++;
            return px.Length == 0 ? 0f : (float)diff / px.Length;
        }

        public void Dispose()
        {
            if (root) Object.DestroyImmediate(root);
            fontGuard.Dispose();
        }
    }
}

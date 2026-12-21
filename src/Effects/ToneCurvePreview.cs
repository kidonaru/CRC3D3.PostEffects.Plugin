using COM3D2.MotionTimelineEditor;
using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    internal sealed class ToneCurvePreview
    {
        private Texture2D _curveTexture;
        private (float, float, float, float, float, float) _previous;
        private const int CurveWidth = 128;
        private const int CurveHeight = 48;

        public void Draw(GUIView view, (float, float, float, float, float, float) parameters,
            System.Func<float, float> evaluate)
        {
            if (_curveTexture == null || !_previous.Equals(parameters))
            {
                UpdateCurveTexture(evaluate);
                _previous = parameters;
            }
            view.DrawTexture(_curveTexture, CurveWidth, CurveHeight);
        }

        private void UpdateCurveTexture(System.Func<float, float> evaluate)
        {
            if (_curveTexture == null)
            {
                _curveTexture = new Texture2D(CurveWidth, CurveHeight, TextureFormat.ARGB32, false);
                _curveTexture.hideFlags = HideFlags.HideAndDontSave;
            }

            var background = new Color(0.1f, 0.1f, 0.1f, 1f);
            var gridColor = new Color(0.3f, 0.3f, 0.3f, 1f);
            var curveColor = new Color(0.4f, 0.9f, 0.4f, 1f);

            var pixels = new Color32[CurveWidth * CurveHeight];
            for (int y = 0; y < CurveHeight; y++)
            {
                for (int x = 0; x < CurveWidth; x++)
                {
                    bool grid = (x % (CurveWidth / 4)) == 0 || (y % (CurveHeight / 4)) == 0;
                    pixels[y * CurveWidth + x] = grid ? (Color32)gridColor : (Color32)background;
                }
            }

            int prevY = -1;
            for (int x = 0; x < CurveWidth; x++)
            {
                float input = (float)x / (CurveWidth - 1);
                float output = Mathf.Clamp01(evaluate(input));
                int py = Mathf.Clamp(Mathf.RoundToInt(output * (CurveHeight - 1)), 0, CurveHeight - 1);

                int y0 = prevY < 0 ? py : Mathf.Min(prevY, py);
                int y1 = prevY < 0 ? py : Mathf.Max(prevY, py);
                for (int y = y0; y <= y1; y++)
                {
                    pixels[y * CurveWidth + x] = (Color32)curveColor;
                }
                prevY = py;
            }

            _curveTexture.SetPixels32(pixels);
            _curveTexture.Apply(false);
        }
    }
}

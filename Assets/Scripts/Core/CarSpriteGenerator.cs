using UnityEngine;

namespace AutonomousParking
{
    public static class CarSpriteGenerator
    {
        public static Sprite CreateCarSprite(Color bodyColor)
        {
            int texWidth = 128;
            int texHeight = 64;
            Texture2D tex = new Texture2D(texWidth, texHeight, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;

            float carHalfW = texHeight * 0.4f;
            float carHalfH = texWidth * 0.45f;

            for (int y = 0; y < texHeight; y++)
            {
                for (int x = 0; x < texWidth; x++)
                {
                    float nx = (x - texWidth / 2f) / carHalfH;
                    float ny = (y - texHeight / 2f) / carHalfW;

                    float dist = Mathf.Sqrt(nx * nx * 0.7f + ny * ny);
                    
                    if (dist <= 1f)
                    {
                        Color color = bodyColor;
                        
                        if (dist < 0.7f && Mathf.Abs(ny) < 0.5f)
                            color = bodyColor * 0.85f;
                        
                        if (nx > 0.3f && nx < 0.6f && Mathf.Abs(ny) < 0.35f)
                            color = new Color(0.3f, 0.5f, 0.7f, 0.9f);
                        
                        if (nx < -0.3f && nx > -0.5f && Mathf.Abs(ny) < 0.3f)
                            color = new Color(0.2f, 0.4f, 0.6f, 0.8f);
                        
                        if (nx > 0.7f && Mathf.Abs(ny) < 0.15f)
                            color = new Color(1f, 0.95f, 0.7f, 1f);
                        
                        if (nx < -0.7f && Mathf.Abs(ny) < 0.12f)
                            color = new Color(1f, 0.2f, 0.2f, 1f);
                        
                        tex.SetPixel(x, y, color);
                    }
                    else
                    {
                        tex.SetPixel(x, y, Color.clear);
                    }
                }
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, texWidth, texHeight), new Vector2(0.5f, 0.5f), 64f);
        }
    }
}
using UnityEngine;

namespace AutonomousParking
{
    public static class GarageVisual
    {
        public static void EnhanceGarage(GameObject garageObj, RectData garage)
        {
            if (garageObj == null) return;

            float pw = garage.width;
            float ph = garage.height;

            // Ворота слева (компенсируем масштаб родителя pw, ph)
            GameObject gate = new GameObject("GarageGate");
            gate.transform.SetParent(garageObj.transform, false);
            gate.transform.localPosition = new Vector3(-0.5f + 0.1f / pw, 0f, 0.01f);
            gate.transform.localScale = new Vector3(0.2f / pw, 0.9f, 1f);
            SpriteRenderer gateSr = gate.AddComponent<SpriteRenderer>();
            gateSr.sprite = CreateSolidSprite();
            gateSr.color = new Color(0.45f, 0.45f, 0.5f, 1f);
            gateSr.sortingOrder = 1;

            // Парковочные направляющие (компенсация масштаба)
            for (int s = -1; s <= 1; s += 2)
            {
                GameObject line = new GameObject("GarageLine_" + s);
                line.transform.SetParent(garageObj.transform, false);
                line.transform.localPosition = new Vector3(0f, s * 0.3f, 0.02f);
                line.transform.localScale = new Vector3(0.8f, 0.04f / ph, 1f);
                SpriteRenderer lineSr = line.AddComponent<SpriteRenderer>();
                lineSr.sprite = CreateSolidSprite();
                lineSr.color = new Color(1f, 1f, 1f, 0.7f);
                lineSr.sortingOrder = 1;
            }
        }

        private static Sprite CreateSolidSprite()
        {
            Texture2D tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            for (int y = 0; y < 4; y++)
                for (int x = 0; x < 4; x++)
                    tex.SetPixel(x, y, Color.white);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
        }
    }
}
using UnityEngine;

namespace Crossnumbers.V2.UI
{
    internal static class UiRoundSprite
    {
        private static Sprite _sprite;

        public static Sprite Get()
        {
            if (_sprite != null)
            {
                return _sprite;
            }

            var builtIn = Resources.GetBuiltinResource<Sprite>("UI/Skin/UISprite.psd");
            if (builtIn != null)
            {
                _sprite = builtIn;
                return _sprite;
            }

            const int size = 64;
            const int radius = 14;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };

            var pixels = new Color32[size * size];
            var center = (size - 1) * 0.5f;
            var inner = center - radius;
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var inside = true;
                    if (x < inner && y < inner)
                    {
                        inside = Vector2.Distance(new Vector2(x, y), new Vector2(inner, inner)) <= radius;
                    }
                    else if (x > size - 1 - inner && y < inner)
                    {
                        inside = Vector2.Distance(new Vector2(x, y), new Vector2(size - 1 - inner, inner)) <= radius;
                    }
                    else if (x < inner && y > size - 1 - inner)
                    {
                        inside = Vector2.Distance(new Vector2(x, y), new Vector2(inner, size - 1 - inner)) <= radius;
                    }
                    else if (x > size - 1 - inner && y > size - 1 - inner)
                    {
                        inside = Vector2.Distance(new Vector2(x, y), new Vector2(size - 1 - inner, size - 1 - inner)) <= radius;
                    }

                    pixels[y * size + x] = inside ? Color.white : new Color32(0, 0, 0, 0);
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply();
            _sprite = Sprite.Create(
                texture,
                new Rect(0f, 0f, size, size),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(radius, radius, radius, radius));
            return _sprite;
        }
    }
}

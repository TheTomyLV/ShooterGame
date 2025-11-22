using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MonoGameLibrary.Graphics;
    
/**
* Represents a drawable asset (TextureRegion) with pivot information.
*/
public class Sprite
{
    // --- Core Properties ---
    public Texture2D Texture { get; private set; }
    public Rectangle SourceRectangle { get; private set; } // The area on the texture
    public Vector2 Dimensions { get; private set; } // Width/Height of the sprite
    public Vector2 Pivot { get; set; } = new Vector2(0.5f, 0.5f); // Normalized pivot (0,0 to 1,1)

    public Vector2 Origin => new Vector2(Pivot.X * SourceRectangle.Width, Pivot.Y * SourceRectangle.Height);

    private static readonly Dictionary<string, Sprite> _spriteMap = new Dictionary<string, Sprite>();
    private static readonly Dictionary<int, Sprite> _indexMap = new Dictionary<int, Sprite>();
    private static int _nextIndex = 0;

    public Sprite(Texture2D texture, Rectangle sourceRect, string name)
    {
        Texture = texture;
        SourceRectangle = sourceRect;
        Dimensions = new Vector2(sourceRect.Width, sourceRect.Height);
        _spriteMap[name] = this;
        _indexMap[_nextIndex] = this;
        _index = _nextIndex++;
    }
    
    // Constructor that assumes the entire texture is the sprite
    public Sprite(Texture2D texture, string name) 
        : this(texture, new Rectangle(0, 0, texture.Width, texture.Height), name) { }


    // --- Index Management (For Serialization) ---
    private int _index;
    public int GetIndex() => _index;
    
    // --- Static Lookup Methods ---
    public static Sprite GetSprite(string name)
    {
        _spriteMap.TryGetValue(name, out Sprite sprite);
        return sprite;
    }

    public static Sprite GetSpriteFromIndex(int index)
    {
        _indexMap.TryGetValue(index, out Sprite sprite);
        return sprite;
    }
}
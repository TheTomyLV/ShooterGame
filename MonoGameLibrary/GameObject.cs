using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;       // Core MonoGame math (Vector2)
using Microsoft.Xna.Framework.Graphics; // For SpriteBatch
using MonoGameLibrary.Graphics;
using MonoGameLibrary.Network;
using MonoGameLibrary.Physics;

namespace MonoGameLibrary;

public enum GameObjectType 
{
    Server,
    Client,
    Local,
    Ghost
}

/**
    * Abstract GameObject that exists in scenes.
    */
public class GameObject
{
    private const float LERP_SPEED = 10.0f;

    public Guid Id { get; private set; }
    public Vector2 Position = Vector2.Zero;
    public Vector2 Scale = Vector2.One;
    public float Rotation = 0.0f; // Degrees
    public int LayerIndex = 0;
    public Sprite CurrentSprite;
    
    private readonly Type _myClass;
    public Guid OwnerId { get; set; }
    private readonly List<Collider> _colliders = new List<Collider>();

    private bool _playingAnimation = false;
    private float _animTime = 0f;
    private int _frameIndex = 0;
    private Animation _currentAnimation;
    public GameObjectType GameObjectType { get; set; }

    private Scene _scene;

    // C# Actions replace Java Consumers
    private readonly Action<CollisionEvent> _onCollisionAction;
    private readonly Action<CollisionEvent> _onCollisionEnterAction;
    private readonly Action<CollisionEvent> _onCollisionExitAction;

    // For smooth server object movement
    private Vector2 _targetPos;

    public void SetScene(Scene scene)
    {
        _scene = scene;
    }

    /**
        * Creates a new gameObject with unique UUID.
        */
    public GameObject()
    {
        this.Id = Guid.NewGuid();
        this._myClass = this.GetType();
        
        // Assign delegates
        _onCollisionAction = OnCollision;
        _onCollisionEnterAction = OnCollisionEnter;
        _onCollisionExitAction = OnCollisionExit;
    }

    public bool IsOfClass(Type cls)
    {
        return _myClass == cls || cls.IsAssignableFrom(_myClass);
    }

    /**
        * Play animation.
        * @param animation animation
        */
    public void PlayAnimation(Animation animation)
    {
        _currentAnimation = animation;
        _playingAnimation = true;
        _animTime = 0f;
        _frameIndex = 0;
    }

    public void StopAnimation()
    {
        _playingAnimation = false;
    }

    /**
        * An update call that manages animation playing.
        * @param deltaTime Engine delta time
        */
    public void AnimationUpdate(float deltaTime)
    {
        if (!_playingAnimation || _currentAnimation == null)
        {
            return;
        }

        _animTime += deltaTime;
        if (_animTime >= _currentAnimation.GetFrameDelay(_frameIndex))
        {
            SetSprite(_currentAnimation.GetFrameName(_frameIndex));
            if (_currentAnimation.HasNextFrame(_frameIndex))
            {
                _frameIndex++;
                _animTime = 0;
            }
            else
            {
                _playingAnimation = false;
            }
        }
    }

    /**
        * Creates new gameObject from received data.
        */
    public GameObject(Guid id, Vector2 position, Vector2 scale, 
                        float rotation, int imageIndex, Type cls, Guid ownerId, int layerIndex)
    {
        if (imageIndex != -1)
        {
            SetSprite(imageIndex);
        }
        this.Id = id;
        this.Position = position;
        this.Scale = scale;
        this.Rotation = rotation;
        this._myClass = cls;
        this.OwnerId = ownerId;
        this.LayerIndex = layerIndex;
        _targetPos = position;

        // Assign delegates
        _onCollisionAction = OnCollision;
        _onCollisionEnterAction = OnCollisionEnter;
        _onCollisionExitAction = OnCollisionExit;
    }

    public override int GetHashCode()
    {
        return Id.GetHashCode();
    }

    public override bool Equals(object obj)
    {
        if (this == obj) return true;
        if (obj is not GameObject that) return false;
        return Id.Equals(that.Id);
    }

    /**
        * Sets the current sprite to the specified one.
        * @param name sprite name
        */
    public void SetSprite(string name)
    {
        CurrentSprite = Sprite.GetSprite(name);
    }

    private void SetSprite(int index)
    {
        CurrentSprite = Sprite.GetSpriteFromIndex(index);
    }

    /**
        * Draws the object on game panel.
        * @param spriteBatch the MonoGame SpriteBatch
        */
    public virtual void Draw(SpriteBatch spriteBatch)
    {
        if (CurrentSprite == null)
        {
            return;
        }

        // Texture, Position, SourceRect (null), Color, Rotation (Radians), Origin, Scale, Effects, Layer
        spriteBatch.Draw(
            CurrentSprite.Texture, // Assuming Sprite class has a Texture2D property
            Position,
            null,
            Color.White,
            MathHelper.ToRadians(Rotation), // Convert degrees to radians
            CurrentSprite.Origin,
            Scale,
            SpriteEffects.None,
            LayerIndex
        );
    }

    public virtual void Setup() { }

    public virtual void OnDestroy() { }

    public virtual void Update(float deltaTime) { }

    /**
        * Interpolates server received object position for smoother movement.
        * @param deltaTime engine delta time
        */
    public void ServerObjectInterpolation(float deltaTime)
    {
        // In C#, typeof(GameObject) check might be redundant if this is base class,
        // but keeping logic consistent with Java source.
        if (this.GetType() != typeof(GameObject))
        {
            return;
        }

        float t = LERP_SPEED * deltaTime;
        if (t > 1.0f) t = 1.0f;

        // MonoGame Vector2 has a built-in Lerp function
        Position = Vector2.Lerp(Position, _targetPos, t);
    }

    public void ServerUpdateFromOther(GameObject other)
    {
        _targetPos = other.Position;
        this.Scale = other.Scale;
        this.Rotation = other.Rotation;

        if (other.CurrentSprite != null)
        {
            SetSprite(other.CurrentSprite.GetIndex());
        }
    }

    public void UpdateFromOther(GameObject other)
    {
        Position = other.Position;
        Scale = other.Scale;
        Rotation = other.Rotation;

        if (other.CurrentSprite != null)
        {
            SetSprite(other.CurrentSprite.GetIndex());
        }
    }

    /**
        * Writes gameObject to the given output stream.
        */
    public void ToOutputStream(BinaryWriter writer)
    {
        // Assuming ClassManager exists in C#
        int classIndex = ClassManager.GetIndexFromClass(_myClass);
        
        writer.Write(classIndex);
        
        // Write Guid as 16 bytes
        writer.Write(Id.ToByteArray());
        writer.Write(OwnerId.ToByteArray()); // Assuming OwnerId is initialized, else handle null
        
        writer.Write(Position.X);
        writer.Write(Position.Y);
        writer.Write(Scale.X);
        writer.Write(Scale.Y);
        writer.Write(Rotation);
        writer.Write(LayerIndex);
        
        if (CurrentSprite == null)
        {
            writer.Write(-1);
        }
        else
        {
            writer.Write(CurrentSprite.GetIndex());
        }
    }

    /**
        * Reads the input stream to get a gameObject.
        */
    public static GameObject FromInputStream(BinaryReader reader)
    {
        int classIndex = reader.ReadInt32();
        
        // Read Guids
        byte[] idBytes = reader.ReadBytes(16);
        Guid id = new Guid(idBytes);
        
        byte[] ownerBytes = reader.ReadBytes(16);
        Guid ownerId = new Guid(ownerBytes);

        float x = reader.ReadSingle();
        float y = reader.ReadSingle();
        float scaleX = reader.ReadSingle();
        float scaleY = reader.ReadSingle();
        float rotation = reader.ReadSingle();
        int layerIndex = reader.ReadInt32();
        int imageIndex = reader.ReadInt32();

        Vector2 pos = new Vector2(x, y);
        Vector2 scale = new Vector2(scaleX, scaleY);
        Type cls = ClassManager.GetClassFromIndex(classIndex);

        return new GameObject(id, pos, scale, rotation, imageIndex, cls, ownerId, layerIndex);
    }

    public void AddCollider(Collider collider)
    {
        _colliders.Add(collider);
        collider.Parent = this;

        _scene.AddCollider(collider);
        if (GameObjectType != GameObjectType.Ghost)
        {
            collider.OnCollisionStay += _onCollisionAction;
            collider.OnCollisionEnter += _onCollisionEnterAction;
            collider.OnCollisionExit += _onCollisionExitAction;
        }
    }

    public void CleanUp()
    {
        foreach (Collider collider in _colliders)
        {
            _scene.RemoveCollider(collider);
            collider.ClearListeners();
        }
        _colliders.Clear();
    }

    // Virtual methods so subclasses can override logic
    public virtual void OnCollision(CollisionEvent collision) { }
    public virtual void OnCollisionEnter(CollisionEvent collision) { }
    public virtual void OnCollisionExit(CollisionEvent collision) { }
}
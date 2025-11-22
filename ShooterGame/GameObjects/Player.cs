using System;
using Microsoft.Xna.Framework;
using MonoGameLibrary;
using MonoGameLibrary.Physics;

namespace GameObjects;

public class Player : GameObject
{
    private float _speed = 200f; // Pixels per second

    public override void Setup()
    {
        // 1. Set Initial Transform
        Position = Vector2.Zero;
        Scale = Vector2.One;

        // 2. Add Physics
        // We use a Dynamic collider so it moves and resolves collisions against walls
        // var collider = new CircleCollider(this, 16f, ColliderType.Dynamic);
        // AddCollider(collider);

        // 3. Set Visuals (Assumes "PlayerSprite" is created in the Scene or LoadContent)
        SetSprite("PlayerSprite");
    }

    public override void Update(float deltaTime)
    {
        Vector2 movement = Vector2.Zero;

        if (Core.Input.Keyboard.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.W)) movement.Y -= 1;
        if (Core.Input.Keyboard.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.S)) movement.Y += 1;
        if (Core.Input.Keyboard.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.A)) movement.X -= 1;
        if (Core.Input.Keyboard.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.D)) movement.X += 1;

        // Normalize vector to prevent faster diagonal movement
        if (movement.LengthSquared() > 0)
        {
            movement.Normalize();
        }

        Rotation += deltaTime * 10f;

        // Apply movement to position
        Position += movement * _speed * deltaTime;
    }

    // Optional: React to collisions
    public override void OnCollisionEnter(CollisionEvent collision)
    {
        Console.WriteLine($"Player hit: {collision.OtherParent?.GetType().Name}");
    }
}
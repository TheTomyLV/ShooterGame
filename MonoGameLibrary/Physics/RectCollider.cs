using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MonoGameLibrary.Physics;

/**
    * An axis-aligned or rotated rectangle collision shape (Box).
    */
public class RectCollider : Collider
{
    public Vector2 Dimensions { get; set; }
    public Vector2 Pivot { get; set; } // Pivot is normalized (0,0 to 1,1)

    /**
        * The world position of the rectangle's pivot point.
        */
    public Vector2 WorldPosition => Parent.Position + PositionOffset;

    public RectCollider(GameObject parent, Vector2 dimensions, Vector2 pivot, ColliderType colliderType)
    {
        this.Parent = parent;
        this.Dimensions = dimensions;
        this.Pivot = pivot;
        this.Type = colliderType;
    }

    public RectCollider(Vector2 dimensions, Vector2 pivot, ColliderType colliderType)
    {
        this.Dimensions = dimensions;
        this.Pivot = pivot;
        this.Type = colliderType;
    }
    
    /**
        * Helper method to rotate a Vector2 by a specified angle in degrees.
        */
    private static Vector2 Rotate(Vector2 vector, float degrees)
    {
        float radians = MathHelper.ToRadians(degrees);
        float cos = (float)Math.Cos(radians);
        float sin = (float)Math.Sin(radians);

        float newX = vector.X * cos - vector.Y * sin;
        float newY = vector.X * sin + vector.Y * cos;

        return new Vector2(newX, newY);
    }

    public override void CheckCollision(Collider other)
    {
        if (other is CircleCollider otherCircle)
        {
            // --- Rect-Circle Collision (Inverse Check) ---
            
            Vector2 rectCenter = WorldPosition;
            Vector2 circleCenter = otherCircle.WorldPosition;

            // 1. Transform circle center into the rectangle's local space
            Vector2 localCircleCenter = circleCenter - rectCenter;
            float rectRotation = Parent.Rotation;
            
            // Use the negative of the rect's parent rotation to undo the rotation
            localCircleCenter = Rotate(localCircleCenter, -rectRotation); 

            // Add the pivot offset to get coordinates relative to the rect's unrotated top-left corner (0,0)
            Vector2 rectOrigin = new Vector2(Dimensions.X * Pivot.X, Dimensions.Y * Pivot.Y);
            Vector2 circleLocal = localCircleCenter + rectOrigin;

            // 2. Clamp circle center to the AABB (0 to dimensions)
            float closestX = Math.Max(0, Math.Min(Dimensions.X, circleLocal.X));
            float closestY = Math.Max(0, Math.Min(Dimensions.Y, circleLocal.Y));
            Vector2 closestPointLocal = new Vector2(closestX, closestY);

            // 3. Calculate distance
            Vector2 normalLocal = circleLocal - closestPointLocal;
            float dist = normalLocal.Length();

            // 4. Check collision
            if (dist < otherCircle.Radius)
            {
                Vector2 normalWorld;
                float penetrationDepth = otherCircle.Radius - dist;

                if (dist != 0)
                {
                    normalLocal.Normalize();
                    // Rotate the local normal back to world space
                    normalWorld = Rotate(normalLocal, rectRotation);
                }
                else
                {
                    normalWorld = circleCenter - rectCenter;
                    // Fallback: Circle center is inside the rectangle.
                    normalWorld.Normalize(); 
                }
                
                // Signal the collision.
                Collided(new CollisionEvent(other, normalWorld) { SeparationVector = normalWorld * penetrationDepth, IsColliding = true });
                
                // Note: Since CircleCollider handles the resolution for dynamic circles, 
                // RectCollider only needs to signal the collision.
            }
        }
        // Future Improvement: Add Rect-Rect collision check here using the Separating Axis Theorem (SAT).
    }

    public override void Draw(SpriteBatch spriteBatch)
    {
        // Placeholder for debug drawing the rotated rectangle outline.
        // In MonoGame, this requires a primitive drawing utility or manually drawing lines 
        // using the Parent.Rotation value.
        return;
    }
}
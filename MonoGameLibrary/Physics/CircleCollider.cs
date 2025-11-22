using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MonoGameLibrary.Physics;
/**
    * A circle collision shape. Handles Circle-Circle and Circle-Rectangle checks.
    */
public class CircleCollider : Collider
{
    public float Radius { get; set; }

    /**
        * The world position of the circle's center.
        */
    public Vector2 WorldPosition => Parent.Position + PositionOffset;

    public CircleCollider(GameObject parent, float radius, ColliderType colliderType)
    {
        this.Parent = parent;
        this.Radius = radius;
        this.Type = colliderType;
    }

    public CircleCollider(float radius, ColliderType colliderType)
    {
        this.Radius = radius;
        this.Type = colliderType;
    }

    /**
        * Helper method to rotate a Vector2 by a specified angle in degrees.
        * This mirrors the functionality of the Java Vector2.rotate() used in the original code.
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

    public override void Draw(SpriteBatch spriteBatch)
    {
        // Placeholder for debug drawing the circle outline. 
        // In MonoGame, this requires a primitive drawing utility or a 1x1 texture.
        // The drawing logic here is simplified to rely on the parent's transformation 
        // if the SpriteBatch.Begin() call uses the Camera Matrix.
        return;
    }

    public override void CheckCollision(Collider other)
    {
        if (other is CircleCollider otherCircle)
        {
            // --- Circle-Circle Collision ---
            Vector2 centerA = WorldPosition;
            Vector2 centerB = otherCircle.WorldPosition;
            Vector2 distance = centerB - centerA;
            
            float combinedRadius = otherCircle.Radius + Radius;
            float distanceLength = distance.Length();

            if (distanceLength < combinedRadius)
            {
                Vector2 normal = distance;
                normal.Normalize();
                float penetrationDepth = combinedRadius - distanceLength;

                // Signal the collision to the base class state machine
                Collided(new CollisionEvent(other, normal) { SeparationVector = normal * penetrationDepth, IsColliding = true });

                // Resolution: Only apply movement to this collider if it's dynamic and the other is not a trigger
                if (Type == ColliderType.Dynamic && otherCircle.Type != ColliderType.Trigger)
                {
                    // Accumulate the movement delta for resolution in the base class update
                    MovementDelta -= normal * penetrationDepth;
                }
            }
        }
        else if (other is RectCollider rect)
        {
            // --- Circle-Rectangle Collision (Handles Rotated Rectangles) ---

            Vector2 rectCenter = rect.WorldPosition;
            Vector2 circleCenter = WorldPosition;

            // 1. Transform circle center into the rectangle's local space
            Vector2 localCircleCenter = circleCenter - rectCenter;
            float rectRotation = rect.Parent.Rotation;
            
            localCircleCenter = Rotate(localCircleCenter, -rectRotation); 

            // Add the pivot offset to get coordinates relative to the rect's unrotated top-left corner (0,0)
            Vector2 rectOrigin = new Vector2(rect.Dimensions.X * rect.Pivot.X, rect.Dimensions.Y * rect.Pivot.Y);
            Vector2 circleLocal = localCircleCenter + rectOrigin;

            // 2. Clamp circle center to the AABB (0 to dimensions)
            float closestX = Math.Max(0, Math.Min(rect.Dimensions.X, circleLocal.X));
            float closestY = Math.Max(0, Math.Min(rect.Dimensions.Y, circleLocal.Y));
            Vector2 closestPointLocal = new Vector2(closestX, closestY);

            // 3. Calculate distance
            Vector2 normalLocal = circleLocal - closestPointLocal;
            float dist = normalLocal.Length();

            // 4. Check collision
            if (dist < Radius)
            {
                Vector2 normalWorld;
                float penetrationDepth = Radius - dist;

                if (dist != 0)
                {
                    normalLocal.Normalize();
                    // Rotate the local normal back to world space
                    normalWorld = Rotate(normalLocal, rectRotation);
                }
                else
                {
                    normalLocal = circleCenter - rectCenter;
                    normalLocal.Normalize();
                    // Fallback: Circle center is inside the rectangle. 
                    // Use the normalized vector pointing from rect center to circle center.
                    normalWorld = normalLocal;
                }
                
                // Signal the collision
                Collided(new CollisionEvent(other, normalWorld) { SeparationVector = normalWorld * penetrationDepth, IsColliding = true });
                
                // Resolution
                if (Type == ColliderType.Dynamic && rect.Type != ColliderType.Trigger)
                {
                    MovementDelta -= normalWorld * penetrationDepth;
                }
            }
        }
    }
}
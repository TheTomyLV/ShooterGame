using System;
using Microsoft.Xna.Framework;

namespace MonoGameLibrary.Physics;

/**
    * Data structure containing information about a single collision between two objects.
    */
public class CollisionEvent : IEquatable<CollisionEvent>
{
    // The collider this object is colliding with
    public Collider OtherCollider { get; }
    
    // The GameObject associated with the other collider
    public GameObject OtherParent => OtherCollider.Parent; 
    
    // The calculated vector for separating the two objects (useful for resolution)
    public Vector2 SeparationVector { get; set; } = Vector2.Zero; 
    
    // The normal vector of the collision surface
    public Vector2 Normal { get; set; } = Vector2.Zero;
    
    // Flag indicating if the collision actually occurred
    public bool IsColliding { get; set; } = false;

    public CollisionEvent(Collider other, Vector2 normal)
    {
        this.OtherCollider = other;
        this.Normal = normal;
    }

    // Implementation of IEquatable<T> for use in HashSets (ensuring unique collision pairs)
    public bool Equals(CollisionEvent other)
    {
        if (other is null) return false;
        if (ReferenceEquals(this, other)) return true;
        
        // A collision event is equal if the other collider is the same.
        return OtherCollider.Equals(other.OtherCollider);
    }

    public override bool Equals(object obj)
    {
        return Equals(obj as CollisionEvent);
    }

    public override int GetHashCode()
    {
        // Use the hash code of the other collider to identify the pair uniquely
        return OtherCollider.GetHashCode();
    }
}
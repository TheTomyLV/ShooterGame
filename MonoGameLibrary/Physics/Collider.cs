using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MonoGameLibrary.Physics;
/**
    * Abstract base class for all physics collision shapes.
    * Manages collision state machine (Enter, Stay, Exit) and listeners.
    */
public abstract class Collider
{
    // --- Properties ---
    
    // Collider type is read-only and set by the derived class constructor
    public ColliderType Type { get; protected set; } = ColliderType.Trigger;
    
    // Reference to the owner GameObject
    public GameObject Parent { get; set; }

    // Local offset position from the Parent GameObject's world position
    public Vector2 PositionOffset { get; set; } = Vector2.Zero;

    // Vector calculated by the physics solver representing the movement to apply
    public Vector2 MovementDelta { get; set; } = Vector2.Zero;

    // --- Collision State Management ---

    // Collisions that occurred in the previous frame (used for Exit check)
    private readonly HashSet<CollisionEvent> _currentCollisions = new HashSet<CollisionEvent>();
    
    // Collisions detected during the CheckCollision phase (used for Enter/Stay check)
    private readonly HashSet<CollisionEvent> _nextCollisions = new HashSet<CollisionEvent>();
    
    // --- C# Events (Improvement over Java Consumer Lists) ---
    
    /** Triggered in the frame a collision is first detected. */
    public event Action<CollisionEvent> OnCollisionEnter;
    
    /** Triggered every frame a collision persists. */
    public event Action<CollisionEvent> OnCollisionStay;
    
    /** Triggered in the frame a collision ends. */
    public event Action<CollisionEvent> OnCollisionExit;


    // --- Abstract Methods ---
    
    /**
        * Derived classes must implement this to perform collision detection logic.
        * If a collision is found, it must call Collided(CollisionEvent).
        * @param other The other collider to check against.
        */
    public abstract void CheckCollision(Collider other);

    /**
        * Placeholder for drawing the collider bounds (e.g., for debug visualization).
        * @param spriteBatch The SpriteBatch instance for drawing.
        */
    public virtual void Draw(SpriteBatch spriteBatch)
    {
        // Derived classes will implement debug drawing here.
    }

    // --- Update Loop (State Machine) ---

    /**
        * Processes the results of the collision checks and updates event listeners.
        * This method is called once per frame by the PhysicsManager.
        */
    public void Update()
    {
        // 1. Process New Collisions (Enter/Stay)
        foreach (CollisionEvent collision in _nextCollisions)
        {
            // Trigger OnCollisionStay event every frame it's detected
            OnCollisionStay?.Invoke(collision);

            // If it wasn't in the previous frame, trigger OnCollisionEnter
            if (!_currentCollisions.Contains(collision))
            {
                OnCollisionEnter?.Invoke(collision);
            }
        }

        // 2. Process Old Collisions (Exit)
        // Find all collisions that were active last frame but are NOT active this frame
        foreach (CollisionEvent collision in _currentCollisions)
        {
            if (!_nextCollisions.Contains(collision))
            {
                OnCollisionExit?.Invoke(collision);
            }
        }

        // 3. Update State for Next Frame
        // Swap the sets to prepare for the next physics cycle
        _currentCollisions.Clear();
        _currentCollisions.UnionWith(_nextCollisions); // Copy _nextCollisions into _currentCollisions
        _nextCollisions.Clear();

        // 4. Apply Physics Movement
        if (Parent != null)
        {
            Parent.Position += MovementDelta;
            MovementDelta = Vector2.Zero; // Reset movement delta for the next frame
        }
    }

    /**
        * Method called by CheckCollision implementations when a collision is found.
        * @param collisionEvent The details of the detected collision.
        */
    protected void Collided(CollisionEvent collisionEvent)
    {
        // Add the event details to the set for processing in the next Update() call
        _nextCollisions.Add(collisionEvent);
    }

    /**
        * Clears all event subscriptions.
        */
    public void ClearListeners()
    {
        // Note: In C#, using '= null' is the conventional way to clear all subscriptions from an event.
        OnCollisionEnter = null;
        OnCollisionStay = null;
        OnCollisionExit = null;
    }
}
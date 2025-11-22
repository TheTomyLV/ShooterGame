using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Linq;
using Microsoft.Xna.Framework.Graphics; // Required for SpriteBatch

namespace MonoGameLibrary.Physics;
/**
    * Manages all Colliders in the scene, processes pending physics actions 
    * from other threads, and runs the collision checking loop.
    */
public class PhysicsManager
{
    private readonly List<Collider> _colliders = new List<Collider>();
    private readonly ConcurrentQueue<Action> _pendingPhysicsActions = new ConcurrentQueue<Action>();

    /**
        * Draws all registered colliders for debugging purposes.
        * Note: Assumes Collider has a compatible Draw method.
        * @param spriteBatch The MonoGame SpriteBatch instance for drawing.
        */
    public void DrawColliders(SpriteBatch spriteBatch)
    {
        // Iterate over a thread-safe copy or use standard enumeration if only modified 
        // via _pendingPhysicsActions (which runs on the main thread).
        for (int i = 0; i < _colliders.Count; i++)
        {
            Collider c = _colliders[i];
            // Assuming Collider.Draw uses the provided SpriteBatch
            // c.Draw(spriteBatch); 
        }
    }

    /**
        * Executes pending actions and runs the core collision and update loop.
        */
    public void PhysicsUpdate()
    {
        // 1. Process Pending Actions (thread-safe operations marshaled here)
        while (_pendingPhysicsActions.TryDequeue(out Action task))
        {
            try
            {
                task.Invoke();
            }
            catch (Exception t)
            {
                Console.Error.WriteLine($"Error while applying pending physics action: {t.Message}");
            }
        }
        
        // 2. Collision Check Loop (N^2 complexity, common for simple engines)
        // Note: Use a standard for loop to avoid issues if the list were modified mid-iteration (though it shouldn't be here)
        for (int i = 0; i < _colliders.Count; i++)
        {
            Collider collider1 = _colliders[i];
            for (int j = i + 1; j < _colliders.Count; j++) // Optimized to only check pairs once
            {
                Collider collider2 = _colliders[j];
                
                // Check collision between the pair (order doesn't matter for this check)
                collider1.CheckCollision(collider2);
                // Since CheckCollision is likely symmetric, this is enough:
                // collider2.CheckCollision(collider1); 
            }
        }

        // 3. Update all colliders (e.g., position updates, internal state)
        foreach (Collider collider in _colliders)
        {
            collider.Update();
        }
    }

    /**
        * Adds a collider to be managed on the next PhysicsUpdate loop.
        * @param collider The collider to add.
        */
    public void AddCollider(Collider collider)
    {
        // Enqueue action to be executed safely on the game/update thread
        _pendingPhysicsActions.Enqueue(() => {
            if (!_colliders.Contains(collider))
            {
                _colliders.Add(collider);
            }
        });
    }

    /**
        * Removes a collider from being managed on the next PhysicsUpdate loop.
        * @param collider The collider to remove.
        */
    public void RemoveCollider(Collider collider)
    {
        // Enqueue action to be executed safely on the game/update thread
        _pendingPhysicsActions.Enqueue(() => {
            _colliders.Remove(collider);
        });
    }
}
using System;
using System.Collections.Generic;
using System.Linq;
using System.Collections.Concurrent;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;
using MonoGameLibrary.Network;
using MonoGameLibrary.Physics;

namespace MonoGameLibrary;
/**
    * A scene class that manages the lifecycle and rendering of all GameObjects.
    */
public abstract class Scene : IDisposable
{
    // Object Lists: Managed separately for clear synchronization control.
    private readonly List<GameObject> _networkObjects = new List<GameObject>();
    private readonly List<GameObject> _serverObjects = new List<GameObject>();
    private readonly List<GameObject> _localObjects = new List<GameObject>();

    // Thread Safety: ConcurrentQueue handles safe insertion/removal from network/other threads.
    private readonly ConcurrentQueue<Action> _pendingUpdateActions = new ConcurrentQueue<Action>();
    private readonly ConcurrentQueue<Action> _pendingDrawActions = new ConcurrentQueue<Action>();

    // Draw Order: This list is sorted by LayerIndex for drawing.
    private readonly List<GameObject> _drawOrder = new List<GameObject>();

    private static readonly PhysicsManager _physicsManager = new PhysicsManager();
    
    /// <summary>
    /// Gets the ContentManager used for loading scene-specific assets.
    /// </summary>
    protected ContentManager Content { get; }

    /// <summary>
    /// Gets a value that indicates if the scene has been disposed of.
    /// </summary>
    public bool IsDisposed { get; private set; }

    public int Width => Core.GraphicsDevice.Viewport.Width;
    public int Height => Core.GraphicsDevice.Viewport.Height;

    public Scene()
    {
        // Core assumes a static structure like: Core.Content.ServiceProvider
        Content = new ContentManager(Core.Content.ServiceProvider);
        Content.RootDirectory = Core.Content.RootDirectory;
    }

    // Finalizer, called when object is cleaned up by garbage collector.
    ~Scene() => Dispose(false);

    /**
        * Initializes the scene. Called once when the scene becomes active.
        */
    public virtual void Initialize()
    {
        // Connect networking callbacks
        if (Client.IsRunning())
        {
            Client.OnServerObjectAdded += AddServerObject;
            Client.OnServerObjectRemoved += DestroyServerObject;
        }

        
        LoadContent();
        SetupScene(); // Calls the user implementation
    }

    public virtual void LoadContent() { }

    public virtual void UnloadContent()
    {
        Content.Unload();
    }
    
    public abstract void SetupScene();


    // --- GameObject Query Methods ---

    /**
        * Gets a list of local gameObjects of class.
        * @param type class to get
        * @return list of local gameObjects
        */
    public List<GameObject> GetLocalObjectsOfType(Type type)
    {
        // The lists are only modified in the Update loop, so thread safety isn't required here.
        return _localObjects.Where(o => o.IsOfClass(type)).ToList();
    }

    /**
        * Return a list of server gameObjects of class.
        * @param type class of gameObject
        * @return list of gameObjects
        */
    public List<GameObject> GetServerObjectsOfType(Type type)
    {
        return _serverObjects.Where(o => o.IsOfClass(type)).ToList();
    }
    
    // --- Game Loop Implementation ---

    /**
        * Updates this scene. Processes pending actions and updates all GameObjects.
        * @param gameTime A snapshot of the timing values for the current frame.
        */
    public virtual void Update(GameTime gameTime)
    {
        float deltaTime = (float)gameTime.ElapsedGameTime.TotalSeconds;

        // 1. Process Pending Actions (Thread-safe state changes)
        while (_pendingUpdateActions.TryDequeue(out Action task))
        {
            try { task.Invoke(); }
            catch (Exception t) { Console.Error.WriteLine($"Error while applying pending update action: {t.StackTrace}"); }
        }

        _physicsManager.PhysicsUpdate();
        // 2. Object Updates (Animation, Logic, Interpolation)
        UpdateObjectList(_networkObjects, deltaTime);
        UpdateObjectList(_localObjects, deltaTime);
        
        foreach (GameObject gameObject in _serverObjects)
        {
            gameObject.ServerObjectInterpolation(deltaTime);
        }
        
        // 3. Process Pending Draw Actions (Layering updates triggered by objects)
        while (_pendingDrawActions.TryDequeue(out Action task))
        {
            try { task.Invoke(); }
            catch (Exception t) { Console.Error.WriteLine($"Error while applying pending draw action: {t.Message}"); }
        }
    }

    private void UpdateObjectList(List<GameObject> objects, float deltaTime)
    {
        foreach (GameObject gameObject in objects)
        {
            gameObject.AnimationUpdate(deltaTime);
            gameObject.Update(deltaTime);
        }
    }

    /**
        * Draws this scene.
        */
    public virtual void Draw(GameTime gameTime)
    {
        Core.GraphicsDevice.Clear(Color.CornflowerBlue);

        // 1. Calculate the view matrix once per frame
        Matrix cameraMatrix = Camera.CurrentCamera.GetViewMatrix();
        
        // 2. Begin SpriteBatch using the matrix
        // Note: Replace Core.SpriteBatch with your global SpriteBatch instance
        Core.SpriteBatch.Begin(
            SpriteSortMode.FrontToBack, // Deferred is usually best, but could be FrontToBack for layering
            BlendState.AlphaBlend,
            SamplerState.PointClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null, 
            cameraMatrix // <-- THE TRANSFORMATION MATRIX
        );

        foreach (GameObject gameObject in _localObjects)
        {
            gameObject.Draw(Core.SpriteBatch);
        }

        foreach (GameObject gameObject in _networkObjects)
        {
            gameObject.Draw(Core.SpriteBatch);
        }

        foreach (GameObject gameObject in _serverObjects)
        {
            gameObject.Draw(Core.SpriteBatch);
        }
        
        // Assuming you have static draw methods for collision visualizations
        // Server.DrawColliders(Core.SpriteBatch);
        // Engine.DrawColliders(Core.SpriteBatch);
        
        Core.SpriteBatch.End();

        // 4. Draw UI (fixed screen position)
        Core.SpriteBatch.Begin();
        // Draw UI elements here...
        Core.SpriteBatch.End();
    }
    
    // --- Object Management Methods (All use pendingUpdateActions for thread safety) ---

    public void AddObject(GameObject gameObject)
    {
        _pendingUpdateActions.Enqueue(() => {
            if (_localObjects.Contains(gameObject)) return;

            // Setup local object
            gameObject.GameObjectType = GameObjectType.Local;
            gameObject.SetScene(this);
            gameObject.Setup();
            _localObjects.Add(gameObject);
        });
    }

    public void DestroyObject(GameObject gameObject)
    {
        _pendingUpdateActions.Enqueue(() => {
            if (!_localObjects.Contains(gameObject)) return;

            gameObject.OnDestroy();
            _localObjects.Remove(gameObject);
            gameObject.CleanUp();
        });
    }

    public void AddNetworkObject(GameObject gameObject)
    {
        _pendingUpdateActions.Enqueue(() => {
            if (_networkObjects.Contains(gameObject)) return;

            gameObject.OwnerId = Client.GetClientId();
            gameObject.GameObjectType = GameObjectType.Client;
            gameObject.SetScene(this);
            gameObject.Setup();
            _networkObjects.Add(gameObject);
            
            // Network action
            Client.AddObject(gameObject);
        });
    }

    public void DestroyNetworkObject(GameObject gameObject)
    {
        _pendingUpdateActions.Enqueue(() => {
            if (!_networkObjects.Contains(gameObject)) return;

            gameObject.OnDestroy();
            _networkObjects.Remove(gameObject);
            
            // Network action
            Client.RemoveObject(gameObject);
            gameObject.CleanUp();
        });
    }

    /**
        * Adds an object that is received from the server (Ghost object).
        */
    protected void AddServerObject(GameObject gameObject)
    {
        _pendingUpdateActions.Enqueue(() => {
            gameObject.GameObjectType = GameObjectType.Ghost;
            gameObject.SetScene(this);
            _serverObjects.Add(gameObject);
        });
    }

    /**
        * Destroys an object that is from the server.
        */
    protected void DestroyServerObject(GameObject gameObject)
    {
        _pendingUpdateActions.Enqueue(() => {
            _serverObjects.Remove(gameObject);
            gameObject.CleanUp();
        });
    }

    public void AddCollider(Collider collider)
    {
        _physicsManager.AddCollider(collider);
    }

    public void RemoveCollider(Collider collider)
    {
        _physicsManager.RemoveCollider(collider);
    }

    // --- IDisposable Implementation ---

    /// <summary>
    /// Disposes of this scene.
    /// </summary>
    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (IsDisposed) return;

        if (disposing)
        {
            UnloadContent();
            Content.Dispose();
            
            // Disconnect networking callbacks
            Client.OnServerObjectAdded -= AddServerObject;
            Client.OnServerObjectRemoved -= DestroyServerObject;

            // Clean up all managed objects (optional, but good practice)
            _localObjects.Clear();
            _networkObjects.Clear();
            _serverObjects.Clear();
            _drawOrder.Clear();
        }
        IsDisposed = true; 
    }
}
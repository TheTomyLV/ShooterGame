using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace MonoGameLibrary;

/**
    * Controls the viewport transformation for 2D rendering.
    * This class calculates the View Matrix used by SpriteBatch.Begin().
    */
public class Camera
{
    // Static access for simplicity, mimicking your Java setup
    public static Camera CurrentCamera { get; private set; }

    public Vector2 Position { get; set; } = Vector2.Zero;
    public float Zoom { get; set; } = 1.0f;
    
    // This is a direct reference to the GraphicsDevice, set once on initialization.
    private readonly GraphicsDevice _graphicsDevice;

    public Camera(GraphicsDevice graphicsDevice)
    {
        _graphicsDevice = graphicsDevice;
        CurrentCamera = this; // Set this instance as the singleton
    }

    /**
        * Calculates the View Matrix used by SpriteBatch.Begin().
        * This matrix translates, rotates, and scales the world relative to the screen.
        * @return The transformation Matrix.
        */
    public Matrix GetViewMatrix()
    {
        // Get dimensions for centering the screen
        float viewportWidth = _graphicsDevice.Viewport.Width;
        float viewportHeight = _graphicsDevice.Viewport.Height;

        // 1. Translation: Move the world opposite to the camera position.
        // (Creates the illusion of the camera moving)
        Matrix positionTranslation = Matrix.CreateTranslation(
            -Position.X, 
            -Position.Y, 
            0f
        );

        // 2. Zoom/Scale: Scales the entire world relative to the center.
        Matrix zoomScale = Matrix.CreateScale(Zoom, Zoom, 1f);

        // 3. Origin/Center: Shifts the result so the camera center is the screen center.
        Matrix originCenter = Matrix.CreateTranslation(
            viewportWidth * 0.5f,
            viewportHeight * 0.5f,
            0f
        );
        
        // The combined matrix is calculated in reverse order of application.
        // Order: Translate (World position) -> Scale (Zoom) -> Center (Screen position)
        return positionTranslation * zoomScale * originCenter;
    }

    /**
        * Converts a screen-space position (e.g., mouse click) into a world-space position.
        * @param screenPosition The position on the viewport (e.g., Mouse.GetState().Position.ToVector2()).
        * @return The corresponding world position.
        */
    public Vector2 ScreenToWorld(Vector2 screenPosition)
    {
        // Get the inverse of the View Matrix.
        // Matrix.Invert() is a heavy operation, so cache the View Matrix if possible.
        Matrix inverseViewMatrix = Matrix.Invert(GetViewMatrix());
        
        // Use Vector2.Transform to apply the inverse matrix
        return Vector2.Transform(screenPosition, inverseViewMatrix);
    }

    /**
        * Static helper to get the camera's current render position (useful for non-matrix logic).
        * Since we are using a matrix, this method is mostly for legacy compatibility or debugging.
        */
    public static Vector2 GetRenderPosition()
    {
        return CurrentCamera?.Position ?? Vector2.Zero;
    }
}
using System;
using GameObjects;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MonoGameLibrary;
using MonoGameLibrary.Graphics;
using MonoGameLibrary.Network;
using MonoGameLibrary.Physics;

namespace Scenes;
public class GameScene : Scene
{

    Player player;
    public override void SetupScene()
    {
        player = new Player();
        player.Position = new Vector2(100, 100); // Start offset
        AddNetworkObject(player);
    }

    public override void Update(GameTime gameTime)
    {
        base.Update(gameTime);

        if (player != null)
        {
            // Smoothly interpolate camera position towards the player
            // The Camera class automatically centers the view on this Position
            Camera.CurrentCamera.Position = Vector2.Lerp(
                Camera.CurrentCamera.Position, 
                player.Position, 
                0.1f
            );
        }
    }
}
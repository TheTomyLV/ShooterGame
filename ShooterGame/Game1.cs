using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using MonoGameLibrary;
using MonoGameLibrary.Graphics;
using MonoGameLibrary.Network;
using Scenes;

namespace ShooterGame;

public class Game1 : Core
{
    public Game1() : base("Co-op cop", 1280, 720, false)
    {

    }

    protected override void Initialize()
    {
        base.Initialize();

        ChangeScene(new MainMenu());

        Server.OnClientConnected += (ConnectionData) => {Console.WriteLine("Client connected");};

        Client.OnConnected += () => {ChangeScene(new GameScene());};
        
    }

    protected override void LoadContent()
    {
        var playerTex = Content.Load<Texture2D>("images/smith");
        new Sprite(playerTex, "PlayerSprite");
    }
}

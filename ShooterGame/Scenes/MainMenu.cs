using Microsoft.Xna.Framework;
using MonoGameLibrary;
using MonoGameLibrary.Network;

namespace Scenes;

public class MainMenu : Scene
{
    public override void SetupScene()
    {
        
    }

    public override void Update(GameTime gameTime)
    {
        base.Update(gameTime);

        if (Core.Input.Keyboard.WasKeyJustPressed(Microsoft.Xna.Framework.Input.Keys.Space))
        {
            Server.Start(34655);
        }
        if (Core.Input.Keyboard.WasKeyJustPressed(Microsoft.Xna.Framework.Input.Keys.P))
        {
            Client.Connect("127.0.0.1", 34655);
        }
    }
}
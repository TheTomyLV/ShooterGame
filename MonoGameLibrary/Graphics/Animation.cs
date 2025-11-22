using System;
using System.Collections.Generic;

namespace MonoGameLibrary.Graphics;

/**
    * Defines a sequence of sprite names and their timing.
    */
public class Animation
{
    private readonly List<string> _frameNames = new List<string>();
    private readonly List<float> _frameDelays = new List<float>(); // Time in seconds

    public void AddFrame(string spriteName, float delaySeconds)
    {
        _frameNames.Add(spriteName);
        _frameDelays.Add(delaySeconds);
    }

    public float GetFrameDelay(int index)
    {
        if (index >= 0 && index < _frameDelays.Count)
        {
            return _frameDelays[index];
        }
        return 0f;
    }

    public string GetFrameName(int index)
    {
        if (index >= 0 && index < _frameNames.Count)
        {
            return _frameNames[index];
        }
        return null;
    }

    public bool HasNextFrame(int index)
    {
        return index < _frameNames.Count - 1;
    }
}
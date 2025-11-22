using System;

namespace MonoGameLibrary.Network;

[AttributeUsage(AttributeTargets.Method)]
public class NetEventAttribute : Attribute
{
    public string Value { get; }

    public NetEventAttribute(string value)
    {
        Value = value;
    }
}
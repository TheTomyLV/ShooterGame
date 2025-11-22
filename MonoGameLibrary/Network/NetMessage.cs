using System;
using System.IO;
using Microsoft.Xna.Framework;

namespace MonoGameLibrary.Network;

/**
    * A network message class to allow communication between server and client.
    */
public class NetMessage
{
    public string Type { get; set; }
    public object[] Data { get; set; }
    public bool Acknowledged { get; set; } = false;
    public int Id { get; private set; }
    
    private static int _nextId = 0;

    /**
        * Creates a new message.
        * @param type message type
        * @param data message arguments
        */
    public NetMessage(string type, object[] data)
    {
        this.Type = type;
        this.Data = data;
        this.Id = _nextId;
        _nextId++;
    }

    /**
        * Creates NetMessage sent from others.
        * @param type type of event
        * @param data method arguments
        * @param id message id
        */
    public NetMessage(string type, object[] data, int id)
    {
        this.Type = type;
        this.Data = data;
        this.Id = id;
    }

    /**
        * Writes NetMessage to the given output stream (BinaryWriter).
        * @param writer BinaryWriter
        * @throws IOException when there is a problem writing to the output stream
        */
    public void ToOutputStream(BinaryWriter writer)
    {
        // Assuming Network.GetIndexFromName exists and returns int
        writer.Write(NetEventManager.GetIndexFromName(Type));
        writer.Write(Id);

        // Serialize data
        // Assuming Network.GetParamTypes returns Type[]
        Type[] paramTypes = NetEventManager.GetParamTypes(Type);
        
        for (int i = 0; i < paramTypes.Length; i++)
        {
            Type paramType = paramTypes[i];

            if (paramType == typeof(int))
            {
                writer.Write((int)Data[i]);
            }
            else if (paramType == typeof(float))
            {
                writer.Write((float)Data[i]);
            }
            else if (paramType == typeof(double))
            {
                writer.Write((double)Data[i]);
            }
            else if (paramType == typeof(bool))
            {
                writer.Write((bool)Data[i]);
            }
            else if (paramType == typeof(Vector2))
            {
                Vector2 v = (Vector2)Data[i];
                writer.Write(v.X);
                writer.Write(v.Y);
            }
            else if (paramType == typeof(Guid))
            {
                Guid uuid = (Guid)Data[i];
                // Java writes 2 longs (16 bytes). C# writes a 16-byte array.
                // This preserves the data size.
                writer.Write(uuid.ToByteArray());
            }
            else
            {
                Console.Error.WriteLine($"Could not convert: {paramType}");
            }
        }
    }

    /**
        * Reads the given input stream to get the NetMessage.
        * @param reader BinaryReader
        * @return NetMessage
        * @throws IOException when there is a problem with reading the input stream
        */
    public static NetMessage FromInputStream(BinaryReader reader)
    {
        int index = reader.ReadInt32();
        int id = reader.ReadInt32();

        // Assuming Network.GetTypeFromIndex returns string
        string type = NetEventManager.GetTypeFromIndex(index);
        if (type == null)
        {
            return null;
        }

        Type[] paramTypes = NetEventManager.GetParamTypes(type);
        object[] result = new object[paramTypes.Length];

        // Deserialize data
        for (int i = 0; i < paramTypes.Length; i++)
        {
            Type paramType = paramTypes[i];

            if (paramType == typeof(int))
            {
                result[i] = reader.ReadInt32();
            }
            else if (paramType == typeof(float))
            {
                result[i] = reader.ReadSingle(); // ReadSingle is float
            }
            else if (paramType == typeof(double))
            {
                result[i] = reader.ReadDouble();
            }
            else if (paramType == typeof(bool))
            {
                result[i] = reader.ReadBoolean();
            }
            else if (paramType == typeof(Vector2))
            {
                float x = reader.ReadSingle();
                float y = reader.ReadSingle();
                result[i] = new Vector2(x, y);
            }
            else if (paramType == typeof(Guid))
            {
                // Read 16 bytes back into a Guid
                byte[] uuidBytes = reader.ReadBytes(16);
                result[i] = new Guid(uuidBytes);
            }
            else
            {
                Console.Error.WriteLine($"{paramType} is not serializable");
                result[i] = null;
            }
        }

        return new NetMessage(type, result, id);
    }
}
using System;
using System.Collections.Generic;
using System.IO;

namespace MonoGameLibrary.Network;

/**
    * A class to create byte packets.
    */
public class Packet : IDisposable
{
    private MemoryStream _memoryStream;
    private BinaryWriter _writer;
    private BinaryReader _reader;

    /**
        * Reads and creates a new packet (Deserialization mode).
        * @param bytes packet bytes
        */
    public Packet(byte[] bytes)
    {
        _memoryStream = new MemoryStream(bytes);
        _reader = new BinaryReader(_memoryStream);
    }

    /**
        * Creates a new packet (Serialization mode).
        */
    public Packet()
    {
        _memoryStream = new MemoryStream();
        _writer = new BinaryWriter(_memoryStream);
    }

    /**
        * Write UUID to packet.
        * @param id uuid
        * @throws IOException when there is an error
        */
    public void WriteSenderId(Guid id)
    {
        // Guid is 16 bytes, same size as 2 longs (Java UUID)
        _writer.Write(id.ToByteArray());
    }

    public void WriteGameObjects(List<GameObject> objects)
    {
        _writer.Write(objects.Count);
        foreach (GameObject gameObject in objects)
        {
            // Assuming GameObject has a ToOutputStream(BinaryWriter writer) method
            gameObject.ToOutputStream(_writer);
        }
    }

    public void WriteInt(int i)
    {
        _writer.Write(i);
    }

    /**
        * Writes NetEvents to package.
        * @param messages NetEvents
        * @throws IOException when there is an issue
        */
    public void WriteMessages(List<NetMessage> messages)
    {
        _writer.Write(messages.Count);
        foreach (NetMessage message in messages)
        {
            if (message == null)
            {
                continue;
            }
            message.ToOutputStream(_writer);
        }
    }

    /**
        * Write acknowledged messages to package.
        * @param acknowledgedMessages acknowledged messages
        * @throws IOException when there is an issue
        */
    public void WriteAcknowledged(List<int> acknowledgedMessages)
    {
        _writer.Write(acknowledgedMessages.Count);
        foreach (int messageId in acknowledgedMessages)
        {
            _writer.Write(messageId);
        }
    }

    /**
        * Get the byte array of package.
        * @return byte array of package
        * @throws IOException when there is an error
        */
    public byte[] GetByteArray()
    {
        _writer.Flush();
        return _memoryStream.ToArray();
    }

    /**
        * Reads UUID from package.
        * @return UUID from package
        * @throws IOException when there is an error reading
        */
    public Guid ReadGuid()
    {
        // Read 16 bytes back into a Guid
        byte[] bytes = _reader.ReadBytes(16);
        return new Guid(bytes);
    }

    public List<GameObject> ReadGameObjects()
    {
        var objects = new List<GameObject>();
        int size = _reader.ReadInt32();
        
        for (int i = 0; i < size; i++)
        {
            // Assuming GameObject has static FromInputStream(BinaryReader reader)
            objects.Add(GameObject.FromInputStream(_reader));
        }
        return objects;
    }

    /**
        * Reads messages from byte array.
        * @return Message list
        * @throws IOException when there is an error reading
        */
    public List<NetMessage> ReadMessages()
    {
        int messageCount = _reader.ReadInt32();
        var messages = new List<NetMessage>();
        for (int i = 0; i < messageCount; i++)
        {
            NetMessage message = NetMessage.FromInputStream(_reader);
            if (message == null)
            {
                continue;
            }
            messages.Add(message);
        }
        return messages;
    }

    /**
        * Read acknowledged messages from byte array
        * @return list of acknowledged message ids
        * @throws IOException when there is an issue reading
        */
    public List<int> ReadAcknowledgedMessages()
    {
        int messageCount = _reader.ReadInt32();
        var acknowledgedMessages = new List<int>();
        
        for (int i = 0; i < messageCount; i++)
        {
            acknowledgedMessages.Add(_reader.ReadInt32());
        }
        return acknowledgedMessages;
    }

    public int ReadInt()
    {
        return _reader.ReadInt32();
    }

    // Implement IDisposable to close streams cleanly
    public void Dispose()
    {
        _writer?.Dispose();
        _reader?.Dispose();
        _memoryStream?.Dispose();
    }
}
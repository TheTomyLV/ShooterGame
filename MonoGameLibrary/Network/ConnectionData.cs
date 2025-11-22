using System;
using System.Collections.Generic;
using System.Linq; // Added for Linq usage in UpdateGameObjects
using System.Net; 

namespace MonoGameLibrary.Network;

/**
* A class that holds connected client data.
*/
public class ConnectionData
{
    // Properties replaced Getters/Fields
    public IPAddress Address { get; set; } // Made setter public to allow updating address/port on connection
    public int Port { get; set; } // Made setter public
    public Guid Id { get; } // UUID -> Guid

    private DateTime _lastSentPackage;
    
    // Initialized lists and exposed as public read-only properties
    public List<NetMessage> SentMessages => _sentMessages;
    private readonly List<NetMessage> _sentMessages = new List<NetMessage>();
    
    public List<int> ExecutedMessages => _executedMessages;
    private readonly List<int> _executedMessages = new List<int>();
    
    public List<GameObject> ConnectionObjects => _connectionObjects;
    private readonly List<GameObject> _connectionObjects = new List<GameObject>();
    
    public int PackageId { get; set; } = 0;

    // --- C# Events for standard subscription syntax (+= and -=) ---
    
    /**
     * Event triggered when a new GameObject is added to this connection's tracking list.
     */
    public event Action<GameObject> OnObjectAdded;

    /**
     * Event triggered when a GameObject is removed from this connection's tracking list.
     */
    public event Action<GameObject> OnObjectRemoved;
    
    // --- Constructor ---

    /**
     * Creates a new client data class.
     * @param address client address
     * @param port client port
     * @param uuid client UUID
     */
    public ConnectionData(IPAddress address, int port, Guid uuid)
    {
        this.Id = uuid;
        this.Address = address;
        this.Port = port;
        _lastSentPackage = DateTime.UtcNow; // Instant.now() equivalent
    }

    public void IncrementPackageId()
    {
        PackageId++;
    }

    // --- Private Call Invokers (Invoking the events) ---
    
    private void CallAdded(GameObject obj)
    {
        // Safe invocation using the ?. operator
        OnObjectAdded?.Invoke(obj);
    }

    private void CallRemoved(GameObject obj)
    {
        OnObjectRemoved?.Invoke(obj);
    }

    // --- Message Management ---

    private void AddExecutedMessage(int executedMessage)
    {
        _executedMessages.Add(executedMessage);
    }

    private bool IsExecuted(int executedMessage)
    {
        return _executedMessages.Contains(executedMessage);
    }

    private void RemoveMessage(int messageId)
    {
        // Java: removeIf -> C#: RemoveAll
        _sentMessages.RemoveAll(message => message.Id == messageId);
    }

    // Accessors like GetSentMessages() are now replaced by the SentMessages property.

    public void AddMessage(NetMessage message)
    {
        _sentMessages.Add(message);
    }

    // --- Object Management ---

    public void AddObject(GameObject obj)
    {
        if (!_connectionObjects.Contains(obj))
        {
            _connectionObjects.Add(obj);
            CallAdded(obj); // Invokes the OnObjectAdded event
        }
    }

    public void RemoveObject(GameObject obj)
    {
        // List.Remove returns true if item was found and removed
        if (_connectionObjects.Remove(obj))
        {
            CallRemoved(obj); // Invokes the OnObjectRemoved event
        }
    }

    // --- Update Logic ---

    public void UpdateGameObjects(List<GameObject> newGameObjects, bool interpolate)
    {
        // Use a temporary list to hold objects that are no longer present
        var objectsToRemove = new List<GameObject>();

        // 1. Update existing objects and mark missing ones
        for (int i = _connectionObjects.Count - 1; i >= 0; i--)
        {
            GameObject localObject = _connectionObjects[i];
            
            // Try to find the matching object in the new list
            GameObject serverObject = newGameObjects.FirstOrDefault(o => o.Equals(localObject));

            if (serverObject != null)
            {
                // Found: Update it
                if (interpolate)
                {
                    localObject.ServerUpdateFromOther(serverObject);
                }
                else
                {
                    localObject.UpdateFromOther(serverObject);
                }
            }
            else
            {
                // Not found in the new list: Mark for removal
                objectsToRemove.Add(localObject);
            }
        }
        
        // 2. Remove marked objects
        foreach (var obj in objectsToRemove)
        {
            RemoveObject(obj); // Calls CallRemoved
        }

        // 3. Add new objects (Ghosts)
        foreach (GameObject serverObject in newGameObjects)
        {
            // Check if object is already in _connectionObjects (was updated in step 1)
            if (!_connectionObjects.Any(o => o.Equals(serverObject)))
            {
                AddObject(serverObject); // Calls CallAdded
            }
        }
    }

    public void ExecuteMessages(List<NetMessage> messages)
    {
        foreach (NetMessage message in messages)
        {
            if (!IsExecuted(message.Id))
            {
                // Assuming Network is a static class available elsewhere
                NetEventManager.OnMessageReceived(message);
                AddExecutedMessage(message.Id);
            }
        }
        CleanUpAck(messages);
    }

    private void CleanUpAck(List<NetMessage> messages)
    {
        // Create a set of message IDs currently being processed for efficient lookup
        var messageIds = messages.Select(m => m.Id).ToHashSet();

        // Remove acknowledged messages that are no longer in the current packet
        for (int i = _executedMessages.Count - 1; i >= 0; i--)
        {
            int ackId = _executedMessages[i];
            
            // If an executed message ID is NOT found in the current packet's messages, remove it from acknowledged
            if (!messageIds.Contains(ackId))
            {
                _executedMessages.RemoveAt(i);
            }
        }
    }

    public void RemoveAckMessages(List<int> ackMessages)
    {
        // Remove acknowledged messages from the sent messages list
        foreach (int executedMessage in ackMessages)
        {
            RemoveMessage(executedMessage);
        }
    }

    /**
     * Get the time elapsed since last package in ms.
     * @return time elapsed in ms
     */
    public int LastPackage()
    {
        return (int)(DateTime.UtcNow - _lastSentPackage).TotalMilliseconds;
    }

    public void ReceivedPackage()
    {
        _lastSentPackage = DateTime.UtcNow;
    }

    public override int GetHashCode()
    {
        return Id.GetHashCode();
    }

    public override bool Equals(object obj)
    {
        if (this == obj) return true;
        
        if (obj is not ConnectionData other) return false;

        return Id.Equals(other.Id);
    }
}
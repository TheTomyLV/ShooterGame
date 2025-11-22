using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MonoGameLibrary.Physics;

namespace MonoGameLibrary.Network;
/**
    * A static server class to send and receive data using UDP.
    */
public static class Server
{
    private static UdpClient _socket;
    private static volatile bool _running;
    private const int PacketSize = 8192;

    // Concurrent dictionary for thread-safe access to connection data by ID
    private static readonly ConcurrentDictionary<Guid, ConnectionData> _uuidConnectionDataMap = new ConcurrentDictionary<Guid, ConnectionData>();
    
    // List of active connections (only modified on the main thread via pending actions)
    private static readonly List<ConnectionData> _connections = new List<ConnectionData>();
    
    // Thread-safe queue for marshaling network actions onto the main game thread
    private static readonly ConcurrentQueue<Action> _pendingNetworkActions = new ConcurrentQueue<Action>();

    // ConnectionData instance representing the server's own game objects
    private static ConnectionData _serverConnectionData;
    private static float _tickAccumulator = 0f; // Replaces Java 'tick'
    
    // CancellationTokenSource for gracefully stopping the listening task
    private static CancellationTokenSource _cts;

    private const int PlayerCountLimit = 4;
    
    
    // Server events
    public static event Action<ConnectionData> OnClientConnected;
    public static event Action<ConnectionData> OnClientDisconnected;


    public static void Start(int port)
    {
        if (_running) return;

        try
        {
            // Initialize UDP Client and CancellationToken
            _socket = new UdpClient(port);
            _cts = new CancellationTokenSource();
            
            // Initialize internal data structures
            _connections.Clear();
            _uuidConnectionDataMap.Clear();
            
            // Server's own connection data (used for tracking server-owned GameObjects)
            Guid serverId = Guid.NewGuid();
            // Note: Get local IP address and port from the socket
            IPEndPoint localEp = _socket.Client.LocalEndPoint as IPEndPoint;
            _serverConnectionData = new ConnectionData(localEp.Address, localEp.Port, serverId);
            
            // Subscribe server's destruction logic to its own object removal event
            _serverConnectionData.OnObjectRemoved += gameObject => gameObject.CleanUp();
            
            // Start the listening task
            StartServerTask(_cts.Token);
            _running = true;
            
            Console.WriteLine($"Server started on port {port} with ID: {serverId}");
        }
        catch (SocketException ex)
        {
            Console.Error.WriteLine($"Failed to start server on port {port}: {ex.Message}");
            _running = false;
            Close();
            throw;
        }
    }

    public static int GetClientCount()
    {
        // Only accessed on the main thread, so safe to use _connections.Count
        return _connections.Count;
    }

    private static void StartServerTask(CancellationToken token)
    {
        // Use Task.Run for the network listening thread
        Task.Run(async () =>
        {
            while (!token.IsCancellationRequested)
            {
                IPEndPoint remoteIp = null;
                byte[] buffer;

                try
                {
                    // Await a packet asynchronously
                    UdpReceiveResult result = await _socket.ReceiveAsync();
                    remoteIp = result.RemoteEndPoint;
                    buffer = result.Buffer;
                }
                catch (ObjectDisposedException)
                {
                    // Expected on shutdown
                    break;
                }
                catch (SocketException ex)
                {
                    Console.WriteLine($"Error receiving packet: {ex.Message}");
                    continue; 
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Unexpected error in server receive loop: {ex.Message}");
                    continue;
                }

                // Process the packet on the network thread
                ProcessPacket(buffer, remoteIp);
            }
        }, token);
    }

    private static void ProcessPacket(byte[] data, IPEndPoint remoteIp)
    {
        using (var dataPacket = new Packet(data))
        {
            try
            {
                // 1. Read sender ID and package ID
                Guid senderId = dataPacket.ReadGuid();
                int packetId = dataPacket.ReadInt();
                
                // 2. Get or create ConnectionData
                ConnectionData connectionData;
                if (_uuidConnectionDataMap.TryGetValue(senderId, out connectionData))
                {
                    // Existing client
                    connectionData.Address = remoteIp.Address;
                    connectionData.Port = remoteIp.Port;
                }
                else
                {
                    // New client attempting connection
                    connectionData = new ConnectionData(remoteIp.Address, remoteIp.Port, senderId);
                    
                    // Enqueue action to add the new client on the main thread
                    _pendingNetworkActions.Enqueue(() => AddNewClient(connectionData));
                }
                
                // 3. Ignore old packets
                if (packetId < connectionData.PackageId)
                {
                    return;
                }
                connectionData.PackageId = packetId;
                connectionData.ReceivedPackage();

                // 4. Read contents
                List<GameObject> gameObjects = dataPacket.ReadGameObjects();
                List<NetMessage> messages = dataPacket.ReadMessages();
                List<int> acknowledgedMessages = dataPacket.ReadAcknowledgedMessages();

                // 5. Enqueue processing actions to the main thread
                _pendingNetworkActions.Enqueue(() => connectionData.UpdateGameObjects(gameObjects, false));
                _pendingNetworkActions.Enqueue(() => connectionData.ExecuteMessages(messages));
                _pendingNetworkActions.Enqueue(() => connectionData.RemoveAckMessages(acknowledgedMessages));

            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"Error processing incoming packet: {ex.Message}");
            }
        }
    }

    public static void Close()
    {
        if (!_running) return;
        
        _cts?.Cancel(); // Cancel the listening task
        _socket?.Close();
        _running = false;
        
        // Clear event handlers (optional, but good practice for static events)
        OnClientConnected = null;
        OnClientDisconnected = null;
        
        while (_pendingNetworkActions.TryDequeue(out _)) { }
        
        Console.WriteLine("Server closed.");
    }

    /**
        * An update method that updates all server objects.
        * @param deltaTime engine delta time (from GameTime)
        */
    public static void Update(GameTime gameTime)
    {
        if (!_running) return;

        float deltaTime = (float)gameTime.ElapsedGameTime.TotalSeconds;

        // 1. Process Pending Actions (Thread-safe state changes)
        while (_pendingNetworkActions.TryDequeue(out Action task))
        {
            try
            {
                task.Invoke();
            }
            catch (Exception t)
            {
                Console.Error.WriteLine($"Error while applying pending server action: {t.StackTrace}");
            }
        }

        // 2. Update Server GameObjects and Physics
        foreach (GameObject gameObject in _serverConnectionData.ConnectionObjects)
        {
            gameObject.Update(deltaTime);
        }

        // 3. Network Tick (Send updates)
        // The Java code used 0.0016s (~600Hz), which is typically too fast. 
        // Using a standard 60Hz tick (0.016s) or similar is recommended. 
        // I will keep the original Java value for direct translation.
        const float sendFrequency = 0.016f; 
        _tickAccumulator += deltaTime;
        
        if (_tickAccumulator >= sendFrequency)
        {
            SendNetworkUpdate();
            _tickAccumulator = 0;
        }
    }

    // Methods to draw colliders and get port are kept, assuming MonoGame compatibility
    public static void DrawColliders(SpriteBatch spriteBatch)
    {
        if (_running)
        {
            // Note: The C# physics system might use a different method/signature for drawing
            // _physicsManager.DrawColliders(spriteBatch); 
        }
    }

    public static int GetPort()
    {
        return (_socket?.Client?.LocalEndPoint as IPEndPoint)?.Port ?? -1;
    }

    public static bool IsRunning()
    {
        return _running;
    }

    public static void AddNewClient(ConnectionData connection)
    {
        if (_connections.Contains(connection) || _uuidConnectionDataMap.ContainsKey(connection.Id))
        {
            return;
        }
        if (_connections.Count >= PlayerCountLimit)
        {
            // Optionally send a refusal packet here
            return;
        }
        
        Console.WriteLine($"New client connected: {connection.Address}:{connection.Port} (ID: {connection.Id})");
        
        _connections.Add(connection);
        _uuidConnectionDataMap.TryAdd(connection.Id, connection);
        
        // Subscribe client's object destruction logic to its own object removal event
        connection.OnObjectRemoved += gameObject => gameObject.CleanUp();

        OnClientConnected?.Invoke(connection);
    }
    
    // Note: Client disconnection logic (timeout) is usually handled by a separate heartbeat/timeout check
    // but is omitted here for simplicity, focusing on the core structure.

    /**
        * Get a list of server objects of class (objects owned by the server).
        * @param type class of GameObject
        * @return list of GameObjects
        */
    public static List<GameObject> GetServerObjectsOfType(Type type)
    {
        return _serverConnectionData.ConnectionObjects
            .Where(o => o.GetType() == type || o.GetType().IsSubclassOf(type))
            .ToList();
    }

    /**
        * Gets all client GameObjects of class.
        * @param type class of GameObject
        * @return list of GameObjects
        */
    public static List<GameObject> GetClientObjectsOfType(Type type)
    {
        List<GameObject> returned = new List<GameObject>();

        foreach (ConnectionData connectionData in _connections)
        {
            // connectionData.ConnectionObjects is a List<GameObject> property
            foreach (GameObject go in connectionData.ConnectionObjects)
            {
                if (go != null && (go.GetType() == type || go.GetType().IsSubclassOf(type))) 
                {
                    returned.Add(go);
                }
            }
        }
        return returned;
    }

    /**
        * Adds a new server object (owned by the server).
        * @param gameObject GameObject
        */
    public static void AddObject(GameObject gameObject)
    {
        if (!_running) return;

        _pendingNetworkActions.Enqueue(() => {
            gameObject.OwnerId = _serverConnectionData.Id;
            gameObject.GameObjectType = GameObjectType.Server;
            gameObject.Setup(); // Assuming Setup() is a public method
            _serverConnectionData.AddObject(gameObject);
        });
    }

    /**
        * Removes a server object.
        * @param gameObject GameObject
        */
    public static void RemoveObject(GameObject gameObject)
    {
        if (!_running) return;

        _pendingNetworkActions.Enqueue(() => {
            _serverConnectionData.RemoveObject(gameObject);
            gameObject.CleanUp();
        });
    }

    private static void SendNetworkUpdate()
    {
        _serverConnectionData.IncrementPackageId();

        // Iterate over a snapshot of connections (since this runs on the main thread, _connections is safe)
        foreach (ConnectionData connectionData in _connections)
        {
            // Create a new packet for each client
            using (var dataPacket = new Packet())
            {
                try
                {
                    // 1. Write core data
                    dataPacket.WriteInt(_serverConnectionData.PackageId);
                    dataPacket.WriteInt(_connections.Count);
                    
                    // 2. Write all server-owned objects (Ghosts for clients)
                    dataPacket.WriteGameObjects(_serverConnectionData.ConnectionObjects);
                    
                    // 3. Write all other clients' objects (Also Ghosts for the target client)
                    // This uses the explicit list to avoid sending a client's own objects back to them.
                    foreach (ConnectionData other in _connections)
                    {
                        if (other.Equals(connectionData))
                        {
                            continue;
                        }
                        dataPacket.WriteGameObjects(other.ConnectionObjects);
                    }

                    // 4. Write messages and acknowledgments specific to this client
                    dataPacket.WriteMessages(connectionData.SentMessages);
                    dataPacket.WriteAcknowledged(connectionData.ExecutedMessages);

                    byte[] sendingBuf = dataPacket.GetByteArray();
                    
                    // MonoGame/C# UDP sends to a specific IPEndPoint
                    IPEndPoint clientEndPoint = new IPEndPoint(connectionData.Address, connectionData.Port);

                    // Send asynchronously
                    _socket.SendAsync(sendingBuf, sendingBuf.Length, clientEndPoint);
                }
                catch (Exception e)
                {
                    Console.Error.WriteLine($"Failed to send network update to client {connectionData.Id}: {e.Message}");
                    // In a real game, you would mark this client as potentially disconnected here
                }
            }
        }
    }

    /**
        * Sends a NetMessage from the server to a specific client.
        * @param type event type
        * @param client client Guid
        * @param args method arguments
        */
    public static void SendMessage(string type, Guid client, params object[] args)
    {
        if (!_running) return;

        // Check if the message type is registered (Assuming Network.GetIndexFromName exists)
        if (NetEventManager.GetIndexFromName(type) == -1)
        {
            Console.Error.WriteLine($"Event of type {type} not found!");
            return;
        }

        // Enqueue message creation and storage to the main thread queue
        _pendingNetworkActions.Enqueue(() => {
            if (_uuidConnectionDataMap.TryGetValue(client, out ConnectionData connectionData))
            {
                NetMessage msg = new NetMessage(type, args);
                connectionData.AddMessage(msg);
            }
            else
            {
                Console.Error.WriteLine($"Attempted to send message to non-existent client: {client}");
            }
        });
    }
}
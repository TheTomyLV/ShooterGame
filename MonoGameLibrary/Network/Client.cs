using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Xna.Framework;

namespace MonoGameLibrary.Network;

/**
    * A client class to join a server using UDP.
    * Note: This is a static class for easy global access (Singleton pattern).
    */
public static class Client
{
    private static UdpClient _socket;
    private static ConnectionData _clientConnectionData;
    private static ConnectionData _serverConnectionData;
    private static bool _running;
    private static bool _isConnected;

    // Synchronization Queue: Actions received from the network thread are executed safely in the game loop.
    private static readonly ConcurrentQueue<Action> _pendingNetworkActions = new ConcurrentQueue<Action>();
    
    // CancellationToken allows graceful stopping of the network thread
    private static CancellationTokenSource _cts;

    // C# Events replace Java Consumer/Runnable lists
    public static event Action OnConnected;
    public static event Action OnFailedConnection;
    public static event Action OnDisconnected;

    // --- Core Methods ---
    
    /**
        * Connect to a server.
        * @param host server address
        * @param port server port
        * @throws Exception failed to connect to server
        */
    public static void Connect(string host, int port)
    {
        if (_running)
        {
            throw new InvalidOperationException("Client is already running.");
        }
        
        _cts = new CancellationTokenSource();
        _isConnected = false;

        try
        {
            // Initialize UDP Client and set up connection data
            _socket = new UdpClient(0, AddressFamily.InterNetwork);
            // We use 0 for the local port, letting the OS choose an available one
            
            // Get server IP
            IPHostEntry hostEntry = Dns.GetHostEntry(host, AddressFamily.InterNetwork);
            IPAddress serverIp = hostEntry.AddressList[0];
            
            _clientConnectionData = new ConnectionData(IPAddress.Any, _socket.Client.LocalEndPoint is IPEndPoint localEp ? localEp.Port : 0, Guid.NewGuid());
            _serverConnectionData = new ConnectionData(serverIp, port, Guid.Empty); // Server UUID will be set on first packet

            // Set a timeout check for connection attempts (UDP is connectionless, so this is just a timeout for the first packet)
            _socket.Client.ReceiveTimeout = 2000;
            
            // Start the asynchronous listening task
            Console.WriteLine("Connecting...");
            StartClientTask(_cts.Token);
            _running = true;
        }
        catch (Exception ex)
        {
            FailedConnection();
            Close();
            throw new Exception("Failed to connect to server.", ex);
        }
    }
    
    private static void StartClientTask(CancellationToken token)
    {
        Task.Run(async () =>
        {
            // The network thread (Task) is now started.
            while (!token.IsCancellationRequested)
            {
                IPEndPoint remoteIp = null;
                
                try
                {
                    // Wait for a packet asynchronously. This is the non-blocking way in C#.
                    UdpReceiveResult result = await _socket.ReceiveAsync();
                    remoteIp = result.RemoteEndPoint;
                    byte[] buffer = result.Buffer;

                    // On first successful packet, confirm connection
                    if (!_isConnected)
                    {
                        // Important: Since UDP is connectionless, the server must be the first one to send a packet
                        // to confirm the connection is 'established' for this engine's logic.
                        _pendingNetworkActions.Enqueue(Connected);
                        _isConnected = true;
                    }

                    // Process the received packet
                    ProcessPacket(buffer);

                }
                catch (ObjectDisposedException)
                {
                    // Expected when Close() is called and the socket is disposed
                    break;
                }
                catch (SocketException ex) when (ex.ErrorCode == 10060 || ex.SocketErrorCode == SocketError.TimedOut)
                {
                    // Handle socket timeouts (for initial connection or heartbeats)
                    if (_isConnected)
                    {
                        _pendingNetworkActions.Enqueue(Disconnected);
                    }
                    else
                    {
                        _pendingNetworkActions.Enqueue(FailedConnection);
                    }
                    Close();
                    break;
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Error receiving/processing packet: {ex.Message}");
                    // Continue listening loop unless severe error
                }
            }
        }, token);
    }
    
    private static void ProcessPacket(byte[] data)
    {
        // Assuming Packet class has a constructor that reads from bytes
        using (var packet = new Packet(data))
        {
            try
            {
                int packageId = packet.ReadInt();
                if (packageId < _serverConnectionData.PackageId)
                {
                    return; // Ignore old packets
                }
                _serverConnectionData.PackageId = packageId;
                
                int connectionCount = packet.ReadInt();
                List<GameObject> gameObjects = new List<GameObject>();
                for (int i = 0; i < connectionCount; i++)
                {
                    // Assuming ReadGameObjects() uses BinaryReader internally
                    gameObjects.AddRange(packet.ReadGameObjects());
                }

                List<NetMessage> netMessages = packet.ReadMessages();
                List<int> ackMessages = packet.ReadAcknowledgedMessages();
                
                // Enqueue actions to be executed safely in the game's Update thread
                _pendingNetworkActions.Enqueue(() => _serverConnectionData.ExecuteMessages(netMessages));
                _pendingNetworkActions.Enqueue(() => _serverConnectionData.RemoveAckMessages(ackMessages));
                _pendingNetworkActions.Enqueue(() => _serverConnectionData.UpdateGameObjects(gameObjects, true));

            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error processing packet data: {ex.StackTrace}");
            }
        }
    }
    
    public static void Close()
    {
        if (!_running) return;

        _cts?.Cancel();
        _socket?.Close();
        _running = false;

        // Clear event handlers and queue
        OnConnected = null;
        OnFailedConnection = null;
        OnDisconnected = null;
        
        while (_pendingNetworkActions.TryDequeue(out _)) { }
    }

    // --- Event Invokers ---

    private static void Connected() => OnConnected?.Invoke();
    private static void FailedConnection() => OnFailedConnection?.Invoke();
    private static void Disconnected() => OnDisconnected?.Invoke();

    // --- Properties and Accessors ---

    public static bool IsRunning() => _running;
    public static Guid GetClientId() => _clientConnectionData.Id;
    
    // --- Game Loop Integration ---
    
    /**
        * Called every frame by the game loop to process network events and send updates.
        */
    public static void Update(GameTime gameTime)
    {
        if (!_running) return;
        
        // 1. Process Pending Actions
        while (_pendingNetworkActions.TryDequeue(out Action task))
        {
            try
            {
                task.Invoke();
            }
            catch (Exception t)
            {
                Console.Error.WriteLine($"Error while applying pending client action: {t.Message}");
            }
        }
        
        const float sendFrequency = 0.016f; // Approximately 60 Hz
        _tickAccumulator += (float)gameTime.ElapsedGameTime.TotalSeconds;
        if (_tickAccumulator >= sendFrequency)
        {
            SendNetworkUpdate();
            _tickAccumulator = 0;
        }
    }
    private static float _tickAccumulator = 0f;

    private static void SendNetworkUpdate()
    {
        // Use 'using' block for safe disposal of the Packet/BinaryWriter resources
        using (var dataPacket = new Packet())
        {
            try
            {
                dataPacket.WriteSenderId(_clientConnectionData.Id);
                dataPacket.WriteInt(_clientConnectionData.PackageId);
                _clientConnectionData.IncrementPackageId();

                // Assuming ConnectionData.ConnectionObjects is the equivalent of ConnectionData.getConnectionObjects()
                dataPacket.WriteGameObjects(_clientConnectionData.ConnectionObjects);
                dataPacket.WriteMessages(_serverConnectionData.SentMessages);
                dataPacket.WriteAcknowledged(_serverConnectionData.ExecutedMessages);

                byte[] sendingBuf = dataPacket.GetByteArray();
                
                // MonoGame/C# UDP sends to a specific IPEndPoint
                IPEndPoint serverEndPoint = new IPEndPoint(_serverConnectionData.Address, _serverConnectionData.Port);
                
                // The SendAsync method is non-blockings
                _socket.Send(sendingBuf, sendingBuf.Length, serverEndPoint);
            }
            catch (Exception e)
            {
                Console.WriteLine($"Failed to send network update: {e.Message}");
            }
        }
    }
    
    // --- Object/Message Management (Use pendingNetworkActions for thread safety) ---

    public static void SendMessage(string type, params object[] args)
    {
        if (!_running) return;
        
        // Assuming Network.GetIndexFromName exists
        if (NetEventManager.GetIndexFromName(type) == -1)
        {
            Console.Error.WriteLine($"Event of type {type} not found!");
            return;
        }
        
        // Add the message creation and storage to the game thread queue
        _pendingNetworkActions.Enqueue(() => {
            NetMessage msg = new NetMessage(type, args);
            _serverConnectionData.AddMessage(msg);
        });
    }

    public static void AddObject(GameObject obj)
    {
        _pendingNetworkActions.Enqueue(() => {
            // Assuming ConnectionData.AddObject exists
            _clientConnectionData.AddObject(obj);
        });
    }

    public static void RemoveObject(GameObject obj)
    {
        _pendingNetworkActions.Enqueue(() => {
            // Assuming ConnectionData.RemoveObject exists
            _clientConnectionData.RemoveObject(obj);
        });
    }

    // --- Server Object Event Subscription ---
    
    /**
        * Subscribe to events when a new GameObject is received from the server.
        */
    public static event Action<GameObject> OnServerObjectAdded 
    {
        add => _serverConnectionData.OnObjectAdded += value;
        remove => _serverConnectionData.OnObjectAdded -= value;
    }

    /**
        * Subscribe to events when a GameObject is removed by the server.
        */
    public static event Action<GameObject> OnServerObjectRemoved
    {
        add => _serverConnectionData.OnObjectRemoved += value;
        remove => _serverConnectionData.OnObjectRemoved -= value;
    }
}
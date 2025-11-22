using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace MonoGameLibrary.Network;
/**
* A network event manager class, that handles all the NetEvents.
*/
public static class NetEventManager
{
    // Action<object> is equivalent to Java's Consumer<Object>
    private static Dictionary<string, Action<object>> _handlers = new Dictionary<string, Action<object>>();
    private static Dictionary<string, Type[]> _methodParamTypes = new Dictionary<string, Type[]>();
    private static Dictionary<int, string> _indexMap = new Dictionary<int, string>();
    private static Dictionary<string, int> _typeMap = new Dictionary<string, int>();

    /**
        * Registers a new handle.
        * @param type NetEvent type
        * @param paramTypes method parameter types
        * @param handler method handler
        */
    private static void RegisterHandler(string type, Type[] paramTypes, Action<object> handler)
    {
        _handlers[type] = handler;
        _methodParamTypes[type] = paramTypes;
    }

    /**
        * Finalize handle order in alphabetical order, for consistent order.
        */
    public static void FinalizeHandlers()
    {
        // Get keys and sort them
        List<string> keys = new List<string>(_handlers.Keys);
        keys.Sort(); // Defaults to alphabetical sort

        _indexMap.Clear();
        _typeMap.Clear();

        for (int i = 0; i < keys.Count; i++)
        {
            string type = keys[i];
            _indexMap[i] = type;
            _typeMap[type] = i;
        }

        Console.WriteLine("Net events: " + string.Join(", ", keys));
    }

    public static string GetTypeFromIndex(int index)
    {
        return _indexMap.ContainsKey(index) ? _indexMap[index] : null;
    }

    /**
        * Returns event index from event name.
        * @param name event name
        * @return event index
        */
    public static int GetIndexFromName(string name)
    {
        if (!_typeMap.ContainsKey(name))
        {
            return -1;
        }
        return _typeMap[name];
    }

    public static Type[] GetParamTypes(string name)
    {
        return _methodParamTypes.ContainsKey(name) ? _methodParamTypes[name] : null;
    }

    /**
        * Invokes the NetEvent method.
        * @param msg NetMessage
        */
    public static void OnMessageReceived(NetMessage msg)
    {
        if (_handlers.TryGetValue(msg.Type, out Action<object> handler))
        {
            // In C#, passing the object[] to the Action
            handler(msg.Data);
        }
        else
        {
            Console.WriteLine("No handler for type: " + msg.Type);
        }
    }

    /**
        * Checks all methods in a class and registers NetEvents.
        * @param cls class
        */
    public static void RegisterHandlersFromClass(Type cls)
    {
        // BindingFlags to get Static methods (Public and Private)
        var methods = cls.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);

        foreach (MethodInfo method in methods)
        {
            // Check if the NetEvent attribute exists
            var attribute = method.GetCustomAttribute<NetEventAttribute>();
            
            if (attribute != null)
            {
                string messageType = attribute.Value;

                // Double check it is static (GetMethods filtered it, but good for safety)
                if (!method.IsStatic)
                {
                    Console.Error.WriteLine("Method " + method.Name + " must be static.");
                    continue;
                }

                // Get parameter types
                ParameterInfo[] parameters = method.GetParameters();
                Type[] paramTypes = parameters.Select(p => p.ParameterType).ToArray();

                // Register the handler
                // We create an Action that wraps the reflection Invoke call
                RegisterHandler(messageType, paramTypes, (object args) => {
                    try
                    {
                        // Invokes the method with args. 
                        // args is passed as object but cast to object[] for Invoke
                        method.Invoke(null, (object[])args);
                    }
                    catch (Exception e)
                    {
                        Console.WriteLine(e);
                    }
                });
            }
        }
    }
}
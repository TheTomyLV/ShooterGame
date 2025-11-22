using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using MonoGameLibrary.Network;

namespace MonoGameLibrary;
/**
    * Manages the mapping of Class Types to integer indices for network serialization.
    * C# Version: Uses Assembly Reflection instead of file/jar scanning.
    */
public static class ClassManager
{
    private static readonly Dictionary<int, Type> _indexMap = new Dictionary<int, Type>();
    private static readonly Dictionary<Type, int> _classMap = new Dictionary<Type, int>();

    /**
        * Registers a specific class type.
        */
    public static void RegisterClass(Type type)
    {
        if (!_classMap.ContainsKey(type))
        {
            int index = _indexMap.Count; // Use current size as index, matching Java logic
            _indexMap[index] = type;
            _classMap[type] = index;
            Console.WriteLine($"Registered class: {type.FullName} ID: {index}");
            NetEventManager.RegisterHandlersFromClass(type);
        }
    }

    public static int GetIndexFromClass(Type type)
    {
        if (type == null) return -1;
        return _classMap.TryGetValue(type, out int index) ? index : -1;
    }

    public static Type GetClassFromIndex(int index)
    {
        return _indexMap.TryGetValue(index, out Type type) ? type : null;
    }

    /**
        * Scans the assembly for all classes within a specific namespace.
        * Equivalent to Java's registerClassesFromBasePackage.
        * * @param namespacePrefix The namespace to scan (e.g., "MyGame.Objects")
        */
    public static void RegisterClassesInNamespace(string namespacePrefix)
    {
        try
        {
            // Get the assembly that started the application (usually the game project)
            // If this is in a library, you might want Assembly.GetExecutingAssembly() or pass the assembly in.
            var assembly = Assembly.GetEntryAssembly() ?? Assembly.GetExecutingAssembly();

            // Find all classes that match the namespace criteria
            var classes = assembly.GetTypes()
                .Where(t => t.IsClass && 
                            !t.IsAbstract && 
                            !t.IsNested &&
                            t.Namespace != null && 
                            t.Namespace.StartsWith(namespacePrefix));

            foreach (var cls in classes)
            {
                RegisterClass(cls);
            }
        }
        catch (Exception e)
        {
            Console.Error.WriteLine($"Error registering classes from namespace '{namespacePrefix}': {e.Message}");
        }
    }

    /**
        * Helper method specifically for GameObjects. 
        * This is often safer than namespace scanning because it ensures the class
        * actually inherits from GameObject, regardless of which folder it is in.
        */
    public static void RegisterAllGameObjectClasses()
    {
        try
        {
            var assembly = Assembly.GetEntryAssembly() ?? Assembly.GetExecutingAssembly();
            var baseType = typeof(GameObject);

            var classes = assembly.GetTypes()
                .Where(t => t.IsClass && 
                            !t.IsAbstract && 
                            baseType.IsAssignableFrom(t));

            foreach (var cls in classes)
            {
                RegisterClass(cls);
            }
        }
        catch (Exception e)
        {
            Console.Error.WriteLine($"Error registering GameObject classes: {e.Message}");
        }
    }
}
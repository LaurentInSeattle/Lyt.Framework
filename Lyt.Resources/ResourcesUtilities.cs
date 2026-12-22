namespace Lyt.Resources;

public static class ResourcesUtilities
{
    private static string ResourcesPath = "Lyt.PhotoPostPro.Model.Assets";
    private static Assembly ExecutingAssembly;
    public const string ResourcesExtension = ".json";

    static ResourcesUtilities() => ExecutingAssembly = Assembly.GetExecutingAssembly();

    public static void SetResourcesPath(string resourcePath)
        => ResourcesUtilities.ResourcesPath = resourcePath;

    public static void SetExecutingAssembly(Assembly executingAssembly)
    {
        ResourcesUtilities.ExecutingAssembly = executingAssembly;
        // DumpEmbeddedResourceNames();
    }

    public static List<string> EnumerateEmbeddedResourceNames(string filter)
    {
        List<string> resourceNames = [];
        var list = ExecutingAssembly.GetManifestResourceNames().ToList();
        foreach (string name in list)
        {
            if (name.Contains(ResourcesPath))
            {
                if (!string.IsNullOrWhiteSpace(filter))
                {
                    if (!name.Contains(filter))
                    {
                        continue;
                    }
                }

                resourceNames.Add(name);
            }
        }

        return resourceNames;
    }

    public static List<string> EnumerateEmbeddedResourceNamesWithWildcard(string filter)
    {
        List<string> resourceNames = [];
        string[] tokens = filter.Split("*", StringSplitOptions.RemoveEmptyEntries); 
        if ( tokens.Length != 2)
        {
            return resourceNames;
        }

        string startsWith = tokens[0];
        string endsWith = tokens[1];

        var list = ExecutingAssembly.GetManifestResourceNames().ToList();
        foreach (string name in list)
        {
            // TODO : Fix ! 
            // if (name.Contains(ResourcesPath))
            {
                if (!string.IsNullOrWhiteSpace(filter))
                {
                    if (!name.Contains(startsWith) || ! name.EndsWith(endsWith)) 
                    {
                        continue;
                    }
                }

                resourceNames.Add(name);
            }
        }

        return resourceNames;
    }

    public static string? GetFullResourceName(string name)
    {
        var resourceNames = ExecutingAssembly.GetManifestResourceNames().ToList();
#if DEBUG 
        if (!resourceNames.Select(str => str.EndsWith(name)).Any())
        {
            if (Debugger.IsAttached) { Debugger.Break(); }
        }
#endif
        return resourceNames.Single(str => str.EndsWith(name));
    }

    public static string LoadEmbeddedTextResource(string name, out string? resourceName)
    {
        resourceName = ResourcesUtilities.GetFullResourceName(name);
        if (!string.IsNullOrEmpty(resourceName))
        {
            var stream = ExecutingAssembly.GetManifestResourceStream(resourceName);
            if (stream is not null)
            {
                using (stream)
                using (var reader = new StreamReader(stream))
                {
                    return reader.ReadToEnd();
                }
            }
        }

        throw new Exception("Failed to load resource: " + name);
    }

    public static byte[] LoadEmbeddedBinaryResource(string name, out string? resourceName)
    {
        resourceName = ResourcesUtilities.GetFullResourceName(name);
        if (!string.IsNullOrEmpty(resourceName))
        {
            var stream = ExecutingAssembly.GetManifestResourceStream(resourceName);
            if (stream is not null)
            {
                using (stream)
                {
                    byte[] bytes = new byte[stream.Length];
                    int bytesRead = stream.Read(bytes, 0, bytes.Length);
                    if (bytesRead != bytes.Length)
                    {
                        throw new Exception("Failed to read resource stream: " + name);
                    }

                    return bytes;
                }
            }
        }

        throw new Exception("Failed to load resource: " + name);
    }

    [Conditional("DEBUG")]
    public static void DumpEmbeddedResourceNames()
    {
        List<string> resourceNames = [];
        var list = ExecutingAssembly.GetManifestResourceNames().ToList();
        foreach (string name in list)
        {
            Debug.WriteLine(name);

            // if (name.Contains(ResourcesPath) && name.EndsWith(ResourcesExtension))
            if (name.Contains(ResourcesPath))
            {
                Debug.WriteLine(name);
                resourceNames.Add(name);
            }
        }
    }
}
namespace Lyt.Persistence;

using System.Text.Json.Serialization.Metadata;

public sealed class FileManagerModel : ModelBase, IModel
{
    public enum Area
    {
        Logs,
        Settings,
        Configuration,
        User,
        Resources,
        Desktop,
    }

    public enum Kind
    {
        Json,
        JsonCompressed,
        Text,
        Binary,
        BinaryNoExtension,
    }

    public const string Wildcard = "*";
    public const string JsonExtension = ".json";
    public const string JsonCompressedExtension = ".cjson";
    public const string TextExtension = ".txt";
    public const string BinaryExtension = ".data";

    private const string LogsFolder = "Logs";
    private const string ConfigurationFolder = "Configuration";

    private static readonly string[] LogFilesFilters = ["*.log", "*.csv", "*.txt"];

    // LATER
    // private const string SettingsFolder = "Settings";
    // private static readonly string[] ApplicationFolders = [LogsFolder, SettingsFolder, ConfigurationFolder, UserFolder];

    //private readonly JsonSerializerOptions jsonSerializerOptions;

#pragma warning disable IDE0290 // Use primary constructor
    public FileManagerModel(ILogger logger) : base(logger) => 
        this.Configuration = 
            new FileManagerConfiguration(string.Empty, string.Empty, string.Empty, string.Empty, string.Empty);
    
#pragma warning restore IDE0290 // Use primary constructor

    public FileManagerConfiguration Configuration { get; private set; }

    public string ApplicationFolderPath { get; private set; } = string.Empty;

    public string ApplicationUserFolderPath { get; private set; } = string.Empty;

    public string ApplicationLogsFolderPath { get; private set; } = string.Empty;

    public string ApplicationConfigurationFolderPath { get; private set; } = string.Empty;

    public override Task Initialize() => Task.CompletedTask;

    public override Task Shutdown() => Task.CompletedTask;

    public override Task Configure(object? modelConfiguration)
    {
        if (modelConfiguration is not FileManagerConfiguration configuration)
        {
            throw new ArgumentNullException(nameof(modelConfiguration));
        }

        if (string.IsNullOrWhiteSpace(configuration.Organization) ||
            string.IsNullOrWhiteSpace(configuration.Application) ||
            string.IsNullOrWhiteSpace(configuration.RootNamespace) ||
            string.IsNullOrWhiteSpace(configuration.AssemblyName) ||
            string.IsNullOrWhiteSpace(configuration.AssetsFolder))
        {
            throw new Exception("Invalid File Manager Configuration");
        }

        this.Configuration = configuration;
        try
        {
            this.SetupEnvironment(configuration.UserFolders);
        }
        catch (Exception ex)
        {
            this.Logger.Error(ex.ToString());
            throw new Exception("File Manager failed to setup environment", ex);
        }

        if (string.IsNullOrWhiteSpace(this.ApplicationFolderPath) ||
            string.IsNullOrWhiteSpace(this.ApplicationLogsFolderPath) ||
            string.IsNullOrWhiteSpace(this.ApplicationUserFolderPath))
        {
            throw new Exception("File Manager failed to setup environment");
        }

        this.CleanupOldLogs();
        return Task.CompletedTask;
    }

    private void SetupEnvironment(List<string>? userSubFolders)
    {
        string directory =
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                this.Configuration.Organization);
        this.CreateFolderIfNeeded(directory);

        string subDirectory = Path.Combine(directory, this.Configuration.Application);
        this.CreateFolderIfNeeded(subDirectory);
        this.ApplicationFolderPath = subDirectory;

        string configurationFolder = Path.Combine(subDirectory, FileManagerModel.ConfigurationFolder);
        this.CreateFolderIfNeeded(configurationFolder);
        this.ApplicationConfigurationFolderPath = configurationFolder;

        string logsFolder = Path.Combine(subDirectory, FileManagerModel.LogsFolder);
        this.CreateFolderIfNeeded(logsFolder);
        this.ApplicationLogsFolderPath = logsFolder;
        this.CleanupOldLogs();

        string userDirectory =
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.Personal),
                this.Configuration.Organization);
        this.CreateFolderIfNeeded(userDirectory);

        string userSubDirectory = Path.Combine(userDirectory, this.Configuration.Application);
        this.CreateFolderIfNeeded(userSubDirectory);
        this.ApplicationUserFolderPath = userSubDirectory;

        if ( userSubFolders is not null && userSubFolders.Count > 0)
        {
            foreach (string userSubFolder in userSubFolders)
            {
                string userSubFolderPath = Path.Combine(userSubDirectory, userSubFolder);
                this.CreateFolderIfNeeded(userSubFolderPath);
            }
        }
    }

    public static string TimestampString()
    {
        var now = DateTime.Now.ToLocalTime();
        return
            string.Format(
                "{0:D2}_{1:D2}_{2:D2}_{3:D2}_{4:D2}_{5:D2}",
                now.Year - 2000, now.Month, now.Day,
                now.Hour, now.Minute, now.Second);
    }

    public static string BriefTimestampString()
    {
        var now = DateTime.Now.ToLocalTime();
        return string.Format( "{0:D2}_{1:D2}_{2:D2}_{3:D2}", now.Month, now.Day, now.Hour, now.Minute);
    }

    public static string ShortTimestampString()
    {
        var now = DateTime.Now.ToLocalTime();
        return string.Format("{0:D1}_{1:D2}_{2:D2}", now.Year - 2020, now.Month, now.Day);
    }

    public void CreateFolderIfNeeded(string folderName)
    {
        string _ = FileManagerModel.ValidPathName(folderName, out bool changed);
        if (changed)
        {
            string msg = "Invalid folder name: " + folderName;
            this.Logger.Error(msg);
            throw new Exception(msg);
        }

        if (!Directory.Exists(folderName))
        {
            Directory.CreateDirectory(folderName);
        }
    }

    // Use only for path names, not including file names  
    public static string ValidPathName(string fileName, out bool changed)
    {
        string validFileName = fileName;
        foreach (char c in Path.GetInvalidPathChars())
        {
            validFileName = validFileName.Replace(c, '_');
        }

        // This is causing more troubles than solutions
        // // Spaces are valid in Windows path names but often cause problems, so avoid...
        // // validFileName = validFileName.Replace(' ', '_');

        changed = validFileName != fileName;
        return validFileName;
    }

    // Use for file names, not including folder path 
    public static string ValidFileName(string fileName, out bool changed)
    {
        string validFileName = fileName;
        foreach (char c in Path.GetInvalidFileNameChars())
        {
            validFileName = validFileName.Replace(c, '_');
        }

        // Spaces are valid in Windows file names but often cause problems, so avoid...
        validFileName = validFileName.Replace(' ', '_');
        changed = validFileName != fileName;
        return validFileName;
    }

    private void CleanupOldLogs()
    {
        // Launch a fire & forget task to cleanup old logs 
        // If we have a debugger attached, we can delete old stuff somewhat more agressively 
        TimeSpan timeSpan = Debugger.IsAttached ? TimeSpan.FromDays(7) : TimeSpan.FromDays(31);
        Task.Run(async () =>
        {
            // Wait: Don't bog down startup 
            await Task.Delay(420);
            foreach (string filter in FileManagerModel.LogFilesFilters)
            {
                await this.CleanupOldFiles(timeSpan, this.ApplicationLogsFolderPath, filter);
            }
        });
    }

    public async Task CleanupOldFiles(TimeSpan since, string path, string filter)
    {
        if (!Directory.Exists(path))
        {
            return;
        }

        // Enumerates files 
        var enumerationOptions = new EnumerationOptions()
        {
            IgnoreInaccessible = true,
            RecurseSubdirectories = true,
            MatchType = MatchType.Simple,
            MaxRecursionDepth = 8,
        };
        var files = Directory.EnumerateFiles(path, filter, enumerationOptions);

        // Wait... 
        await Task.Delay(42);

        DateTime now = DateTime.Now;
        foreach (string file in files)
        {
            TimeSpan timeSpan = now - File.GetCreationTime(file);
            if (timeSpan > since)
            {
                try
                {
                    File.Delete(file);
                    this.Logger.Info(file + " deleted.");
                }
                catch (Exception ex)
                {
                    // Log and swallow 
                    this.Logger.Error(ex.ToString());
                }
                finally
                {
                    // Wait: Don't bog down startup 
                    await Task.Delay(42);
                }
            }
        }
    }

    //public string Serialize<T>(T deserialized) where T : class
    //{
    //    try
    //    {
    //        string serialized = JsonSerializer.Serialize(deserialized, this.jsonSerializerOptions);
    //        if (!string.IsNullOrWhiteSpace(serialized))
    //        {
    //            return serialized;
    //        }

    //        throw new Exception();
    //    }
    //    catch (Exception ex)
    //    {
    //        string msg = "Failed to serialize " + typeof(T).FullName + "\n" + ex.ToString();
    //        this.Logger.Error(msg);
    //        throw new Exception(msg, ex);
    //    }
    //}

    //public T Deserialize<T>(string serialized) where T : class
    //{
    //    try
    //    {
    //        object? deserialized = JsonSerializer.Deserialize<T>(serialized, this.jsonSerializerOptions);
    //        if (deserialized is T deserializedOfT)
    //        {
    //            return deserializedOfT;
    //        }

    //        throw new Exception();
    //    }
    //    catch (Exception ex)
    //    {
    //        string msg = "Failed to deserialize " + typeof(T).FullName + "\n" + ex.ToString();
    //        this.Logger.Fatal(msg);
    //        throw new Exception(msg, ex);
    //    }
    //}

    public string Serialize<T>(T deserialized , JsonTypeInfo<T> jsonTypeInfo) where T : class
    {
        try
        {
            string serialized = JsonSerializer.Serialize(deserialized, jsonTypeInfo);
            if (!string.IsNullOrWhiteSpace(serialized))
            {
                return serialized;
            }

            throw new Exception();
        }
        catch (Exception ex)
        {
            string msg = "Failed to serialize " + typeof(T).FullName + "\n" + ex.ToString();
            this.Logger.Error(msg);
            throw new Exception(msg, ex);
        }
    }

    public T Deserialize<T>(string serialized, JsonTypeInfo<T> jsonTypeInfo) where T : class
    {
        try
        {
            object? deserialized = JsonSerializer.Deserialize(serialized, jsonTypeInfo);
            if (deserialized is T deserializedOfT)
            {
                return deserializedOfT;
            }

            throw new Exception();
        }
        catch (Exception ex)
        {
            string msg = "Failed to deserialize " + typeof(T).FullName + "\n" + ex.ToString();
            this.Logger.Fatal(msg);
            throw new Exception(msg, ex);
        }
    }

    public string PathFromArea(Area area)
    {
        return area switch
        {
            Area.Logs => this.ApplicationLogsFolderPath,
            Area.Settings => this.ApplicationUserFolderPath,
            Area.User => this.ApplicationUserFolderPath,
            Area.Configuration => this.ApplicationConfigurationFolderPath,
            Area.Desktop => Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
            _ => throw new ArgumentException("Unknown area", nameof(area)),
        };
    }

    public static string ExtensionFromKind(Kind kind)
    {
        return kind switch
        {
            Kind.Json => JsonExtension,
            Kind.JsonCompressed => JsonCompressedExtension,
            Kind.Text => TextExtension,
            Kind.Binary => BinaryExtension,
            Kind.BinaryNoExtension => string.Empty,
            _ => throw new ArgumentException("Unknown kind", nameof(kind)),
        };
    }

    public string MakePath(FileId fileId)
    {
        fileId.Deconstruct(out Area area, out Kind kind, out string name, out string subFolder);
        return this.MakePath(area, kind, name, subFolder);
    }

    public string MakePath(Area area, Kind kind, string name, string subFolder="")
    {
        try
        {
            if (string.IsNullOrWhiteSpace(subFolder))
            {
                return Path.Combine(this.PathFromArea(area), string.Concat(name, FileManagerModel.ExtensionFromKind(kind)));
            }
            else
            {
                string subFolderPath = Path.Combine(this.PathFromArea(area), subFolder);
                return Path.Combine(subFolderPath, string.Concat(name, FileManagerModel.ExtensionFromKind(kind)));
            }
        }
        catch (Exception ex)
        {
            string msg = "Failed to build path for " + area.ToString() + " - " + name + kind.ToString();
            this.Logger.Error(msg);
            throw new Exception(msg, ex);
        }
    }

    public T LoadBinary<T>(FileId fileId) where T : class
    {
        fileId.Deconstruct(out Area area, out Kind kind, out string name, out string subFolder);
        return this.LoadBinary<T>(area, kind, name, subFolder);
    }

    public T LoadBinary<T>(Area area, Kind kind, string name, string subFolder) where T : class
    {
        try
        {
            if (area == Area.Resources)
            {
                throw new NotSupportedException("Use LoadResourceFromStream<T>");
            }

            string extension = FileManagerModel.ExtensionFromKind(kind);
            if (kind != Kind.BinaryNoExtension)
            {
                if (name.EndsWith(extension))
                {
                    name = name.Replace(extension, string.Empty);
                }
            }

            string areaPath =
                string.IsNullOrWhiteSpace(subFolder) ?
                    this.PathFromArea(area) :
                    Path.Combine(this.PathFromArea(area), subFolder);
            string path =
                kind == Kind.BinaryNoExtension ?
                    Path.Combine(areaPath, name) :
                    Path.Combine(areaPath, string.Concat(name, extension));
            switch (kind)
            {
                default:
                case Kind.Text:
                case Kind.Json:
                case Kind.JsonCompressed:
                    throw new NotSupportedException("Not Binary format.");

                case Kind.Binary:
                case Kind.BinaryNoExtension:
                    if (typeof(T) == typeof(byte[]))
                    {
                        byte[] data = File.ReadAllBytes(path);
                        // ! T is byte[] 
                        return (data as T)!;
                    }

                    throw new NotSupportedException("Type mismatch: expected 'byte[]'");
            }
        }
        catch (Exception ex)
        {
            string msg = "Failed to load " + area.ToString() + " - " + name + " - " + kind.ToString();
            this.Logger.Fatal(msg);
            throw new Exception(msg, ex);
        }
    }

    public T Load<T>(FileId fileId, JsonTypeInfo<T> jsonTypeInfo) where T : class
    {
        fileId.Deconstruct(out Area area, out Kind kind, out string name, out string subFolder);
        return this.Load<T>(area, kind, name, subFolder, jsonTypeInfo);
    }

    public T Load<T>(Area area, Kind kind, string name, string subFolder, JsonTypeInfo<T> jsonTypeInfo) where T : class
    {
        try
        {
            if (area == Area.Resources)
            {
                throw new NotSupportedException("Use LoadResourceFromStream<T>");
            }

            string extension = FileManagerModel.ExtensionFromKind(kind);
            if (kind != Kind.BinaryNoExtension)
            {
                if (name.EndsWith(extension))
                {
                    name = name.Replace(extension, string.Empty);
                }
            }

            string areaPath = 
                string.IsNullOrWhiteSpace(subFolder) ?
                    this.PathFromArea(area) :
                    Path.Combine(this.PathFromArea(area), subFolder);
            string path =
                kind == Kind.BinaryNoExtension ?
                    Path.Combine(areaPath, name) :
                    Path.Combine(areaPath, string.Concat(name, extension));
            switch (kind)
            {
                default:
                case Kind.Text:
                    if (typeof(T) == typeof(string))
                    {
                        string content = File.ReadAllText(path);
                        // ! T is string 
                        return (content as T)!;
                    }

                    throw new NotSupportedException("Type mismatch: expected 'string'");

                case Kind.Json:
                    string serializedJson = File.ReadAllText(path);
                    T deserialized = this.Deserialize<T>(serializedJson, jsonTypeInfo);
                    return deserialized;

                case Kind.JsonCompressed:
                    byte[] dataJsonCompressed = File.ReadAllBytes(path);
                    string serializedDecompressed = CompressionUtilities.DecompressToString(dataJsonCompressed);
                    T deserializedDecompressed = this.Deserialize<T>(serializedDecompressed, jsonTypeInfo);
                    return deserializedDecompressed;

                case Kind.Binary:
                case Kind.BinaryNoExtension:
                    if (typeof(T) == typeof(byte[]))
                    {
                        byte[] data = File.ReadAllBytes(path);
                        // ! T is byte[] 
                        return (data as T)!;
                    }

                    throw new NotSupportedException("Type mismatch: expected 'byte[]'");
            }
        }
        catch (Exception ex)
        {
            string msg = "Failed to load " + area.ToString() + " - " + name + " - " + kind.ToString();
            this.Logger.Fatal(msg);
            throw new Exception(msg, ex);
        }
    }

    public T LoadResourceFromStream<T>(
        Kind kind, StreamReader streamReader, JsonTypeInfo<T>? jsonTypeInfo =null ) where T : class
    {
        switch (kind)
        {
            default:
            case Kind.Text:
                if (typeof(T) == typeof(string))
                {
                    string content = streamReader.ReadToEnd();
                    // ! T is verified to be string 
                    return (content as T)!;
                }

                throw new NotSupportedException("string type mismatch");

            case Kind.Json:
                if ( jsonTypeInfo is  null )
                {
                    throw new NotSupportedException("jsonTypeInfo is required for JSON deserialization");
                }

                string serialized = streamReader.ReadToEnd();
                T deserialized = this.Deserialize<T>(serialized, jsonTypeInfo);
                return deserialized;

            case Kind.Binary:
            case Kind.JsonCompressed:
                throw new NotSupportedException("No binaries or JSon compressed for now");
        }
    }

    public void Duplicate(FileId fileId) 
    {
        fileId.Deconstruct(out Area area, out Kind kind, out string name, out string subFolder);
        this.Duplicate(area, kind, name, subFolder);
    }

    public void Duplicate(Area area, Kind kind, string name, string subFolder)
    {
        string sourcePath = this.MakePath(area, kind, name, subFolder);
        string duplicatePath = this.MakePath(area, kind, name + "_" + TimestampString(), subFolder);
        try
        {
            File.Copy(sourcePath, duplicatePath);
        }
        catch (Exception ex)
        {
            string msg = "Swallowed: Failed to duplicate " + sourcePath + " to " + duplicatePath;
            this.Logger.Warning(msg);
            Debug.WriteLine(ex);
        }
    }
    public void SaveBinary<T>(FileId fileId, T content) where T : class
    {
        fileId.Deconstruct(out Area area, out Kind kind, out string name, out string subFolder);
        this.SaveBinary<T>(area, kind, name, content, subFolder);
    }

    public void SaveBinary<T>(Area area, Kind kind, string name, T content, string subFolder = "") where T : class
    {
        try
        {
            if (area == Area.Resources)
            {
                throw new NotSupportedException("Cant save resource files");
            }

            string path = this.MakePath(area, kind, name, subFolder);
            switch (kind)
            {
                default:
                case Kind.Text:
                case Kind.Json:
                case Kind.JsonCompressed:
                    throw new NotSupportedException("Not binary format.");

                case Kind.Binary:
                case Kind.BinaryNoExtension:
                    if (content is byte[] data)
                    {
                        File.WriteAllBytes(path, data);
                    }
                    else
                    {
                        throw new NotSupportedException("Unsupported binary format: byte[] required.");
                    }

                    break;
            }
        }
        catch (Exception ex)
        {
            string msg = "Failed to save for " + area.ToString() + " - " + name + kind.ToString();
            this.Logger.Fatal(msg);
            throw new Exception(msg, ex);
        }
    }


    public void Save<T>(FileId fileId, T content, JsonTypeInfo<T> jsonTypeInfo) where T : class
    {
        fileId.Deconstruct(out Area area, out Kind kind, out string name, out string subFolder);
        this.Save<T>(area, kind, name, content, jsonTypeInfo, subFolder);
    }

    public void Save<T>(Area area, Kind kind, string name, T content, JsonTypeInfo<T> jsonTypeInfo, string subFolder="") where T : class
    {
        try
        {
            if (area == Area.Resources)
            {
                throw new NotSupportedException("Cant save resource files");
            }

            // TODO !
            string path = this.MakePath(area, kind, name, subFolder);
            switch (kind)
            {
                default:
                case Kind.Text:
                    if (content is string contentString)
                    {
                        File.WriteAllText(path, contentString);
                    }
                    else
                    {
                        throw new NotSupportedException("string type mismatch");
                    }

                    break;

                case Kind.Json:
                    string serializedJson = this.Serialize<T>(content, jsonTypeInfo);
                    File.WriteAllText(path, serializedJson);
                    break;

                case Kind.JsonCompressed:
                    string serializedJsonCompressed = this.Serialize<T>(content, jsonTypeInfo);
                    byte[] dataCompressed = CompressionUtilities.CompressString(serializedJsonCompressed);
                    File.WriteAllBytes(path, dataCompressed);
                    break;

                case Kind.Binary:
                case Kind.BinaryNoExtension:
                    if (content is byte[] data)
                    {
                        File.WriteAllBytes(path, data);
                    }
                    else
                    {
                        throw new NotSupportedException("Unsupported binary format: byte[] required.");
                    }

                    break;
            }
        }
        catch (Exception ex)
        {
            string msg = "Failed to save for " + area.ToString() + " - " + name + kind.ToString();
            this.Logger.Fatal(msg);
            throw new Exception(msg, ex);
        }
    }

    public bool Exists(FileId fileId)
    {
        fileId.Deconstruct(out Area area, out Kind kind, out string name, out string subFolder);
        return this.Exists(area, kind, name, subFolder);
    }

    public bool Exists(Area area, Kind kind, string name, string subFolder = "")
    {
        string path = this.MakePath(area, kind, name, subFolder);
        return Path.Exists(path);
    }

    /// <summary> Can throw, use in a TCF construct! </summary>
    public void Delete(FileId fileId)
    {
        fileId.Deconstruct(out Area area, out Kind kind, out string name, out string subFolder);
        this.Delete(area, kind, name, subFolder);
    }

    public void Delete(Area area, Kind kind, string name, string subFolder = "")
    {
        string path = this.MakePath(area, kind, name, subFolder);
        File.Delete(path);
    }

#pragma warning disable IDE0060 // Remove unused parameter
    public List<string> Enumerate(Area area, Kind kind, string filter = "", string subFolder = "")
#pragma warning restore IDE0060 // Remove unused parameter
    {
        try
        {
            string documentFolder = this.PathFromArea(area);
            if (Directory.Exists(documentFolder))
            {
                // Enumerates files 
                var enumerationOptions = new EnumerationOptions()
                {
                    IgnoreInaccessible = true,
                    RecurseSubdirectories = true,
                    MatchType = MatchType.Simple,
                    MaxRecursionDepth = 8,
                };
                string extension = Wildcard + ExtensionFromKind(kind);
                var files =
                    Directory.EnumerateFiles(documentFolder, extension, enumerationOptions);
                var list = new List<string>(16);
                foreach (string file in files)
                {
                    if ((!string.IsNullOrWhiteSpace(filter)) &&
                        (!file.Contains(filter, StringComparison.InvariantCultureIgnoreCase)))
                    {
                        continue;
                    }

                    // Drop full path
                    var fileInfo = new FileInfo(file);
                    list.Add(fileInfo.Name);
                }

                return list;
            }
            else
            {
                // Create the folder and return empty
                this.CreateFolderIfNeeded(documentFolder);
                return [];
            }
        }
        catch (Exception ex)
        {
            this.Logger.Error(ex.ToString());
            return [];
        }
    }

    public DriveInfo? DriveInfo(Area area) => this.PathFromArea(area).DriveInfo(); 

    public long AvailableFreeSpace(Area area)
    {
        if (this.DriveInfo(area) is DriveInfo driveInfo)
        {
            return driveInfo.AvailableFreeSpace;
        }

        return 0;
    }
}
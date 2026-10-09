using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace VisionFlowStudio.Core
{
    public sealed class CommunicationCommandRequest
    {
        public string Protocol { get; set; } = string.Empty;
        public string Channel { get; set; } = string.Empty;
        public string ConnectionId { get; set; } = string.Empty;
        public string RawMessage { get; set; } = string.Empty;
        public IDictionary<string, object> Fields { get; set; } = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
    }

    public sealed class CommunicationCommandResponse
    {
        public bool Handled { get; set; }
        public bool ConsumeRequest { get; set; } = true;
        public IDictionary<string, object> Fields { get; set; } = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
    }

    public interface ICommunicationCommandProcessor
    {
        CommunicationCommandResponse Process(CommunicationCommandRequest request);
    }

    /// <summary>
    /// A protocol-neutral mapping from an external mode number to a complete
    /// VisionFlow Studio project.  Passwords are deliberately not stored here.
    /// </summary>
    [DataContract]
    public sealed class ProjectModeDefinition
    {
        [DataMember(Order = 1)] public long ModeId { get; set; }
        [DataMember(Order = 2)] public string DisplayName { get; set; } = string.Empty;
        [DataMember(Order = 3)] public string ProjectPath { get; set; } = string.Empty;
        [DataMember(Order = 4)] public bool Enabled { get; set; } = true;
    }

    /// <summary>
    /// Global, protocol-neutral source for selecting a project mode. TCP/IP keeps
    /// using the SetMode JSON command; address-based protocols expose the desired
    /// mode number through the configured channel, address and scalar data type.
    /// </summary>
    [DataContract]
    public sealed class ProjectModeTriggerDefinition
    {
        [DataMember(Order = 1)] public bool Enabled { get; set; }
        [DataMember(Order = 2)] public string Channel { get; set; } = string.Empty;
        [DataMember(Order = 3)] public string Address { get; set; } = "DB7.0";
        [DataMember(Order = 4)] public string DataType { get; set; } = "Int16";
        [DataMember(Order = 5)] public int PollIntervalMs { get; set; } = 200;
    }

    [DataContract]
    public sealed class ProjectModeCatalogDocument
    {
        [DataMember(Order = 1)] public int Version { get; set; } = 2;
        [DataMember(Order = 2)] public List<ProjectModeDefinition> Modes { get; set; } = new List<ProjectModeDefinition>();
        [DataMember(Order = 3)] public ProjectModeTriggerDefinition Trigger { get; set; } = new ProjectModeTriggerDefinition();
    }

    /// <summary>
    /// Global project catalog shared by TCP/IP and future communication protocols.
    /// Every mapped project must live below VisionPrograms in its own directory.
    /// </summary>
    public static class ProjectModeCatalog
    {
        public const string FileName = "ProjectModeCatalog.json";

        public static string GetDefaultPath(string applicationDirectory)
        {
            return Path.Combine(Path.GetFullPath(applicationDirectory ?? string.Empty), "VisionPrograms", FileName);
        }

        public static ProjectModeCatalogDocument Load(string catalogPath)
        {
            if (string.IsNullOrWhiteSpace(catalogPath)) throw new ArgumentException("工程模式映射文件路径不能为空。", "catalogPath");
            if (!File.Exists(catalogPath)) return new ProjectModeCatalogDocument();
            var serializer = new DataContractJsonSerializer(typeof(ProjectModeCatalogDocument));
            using (var stream = File.OpenRead(catalogPath))
            {
                var document = (ProjectModeCatalogDocument)serializer.ReadObject(stream) ?? new ProjectModeCatalogDocument();
                if (document.Modes == null) document.Modes = new List<ProjectModeDefinition>();
                if (document.Trigger == null) document.Trigger = new ProjectModeTriggerDefinition();
                Normalize(document.Modes, catalogPath);
                NormalizeTrigger(document.Trigger);
                return document;
            }
        }

        public static void Save(string catalogPath, IEnumerable<ProjectModeDefinition> modes)
        {
            var trigger = File.Exists(catalogPath) ? Load(catalogPath).Trigger : new ProjectModeTriggerDefinition();
            Save(catalogPath, modes, trigger);
        }

        public static void Save(string catalogPath, IEnumerable<ProjectModeDefinition> modes, ProjectModeTriggerDefinition trigger)
        {
            if (string.IsNullOrWhiteSpace(catalogPath)) throw new ArgumentException("工程模式映射文件路径不能为空。", "catalogPath");
            var items = (modes ?? Enumerable.Empty<ProjectModeDefinition>()).Where(x => x != null).ToList();
            Normalize(items, catalogPath);
            trigger = trigger ?? new ProjectModeTriggerDefinition();
            NormalizeTrigger(trigger);
            var directory = Path.GetDirectoryName(Path.GetFullPath(catalogPath));
            Directory.CreateDirectory(directory);
            var temporary = catalogPath + ".tmp";
            var serializer = new DataContractJsonSerializer(typeof(ProjectModeCatalogDocument));
            using (var stream = File.Create(temporary)) serializer.WriteObject(stream, new ProjectModeCatalogDocument { Modes = items, Trigger = trigger });
            if (File.Exists(catalogPath)) File.Replace(temporary, catalogPath, null);
            else File.Move(temporary, catalogPath);
        }

        public static void NormalizeTrigger(ProjectModeTriggerDefinition trigger)
        {
            if (trigger == null) return;
            trigger.Channel = (trigger.Channel ?? string.Empty).Trim();
            trigger.Address = (trigger.Address ?? string.Empty).Trim();
            trigger.DataType = string.IsNullOrWhiteSpace(trigger.DataType) ? "Int16" : trigger.DataType.Trim();
            trigger.PollIntervalMs = Math.Max(20, trigger.PollIntervalMs);
            if (!trigger.Enabled) return;
            if (string.IsNullOrWhiteSpace(trigger.Channel)) throw new InvalidOperationException("工程切换触发器未配置通信通道。");
            if (string.IsNullOrWhiteSpace(trigger.Address)) trigger.Address = "DB7.0";
        }

        public static void Normalize(IList<ProjectModeDefinition> modes, string catalogPath)
        {
            if (modes == null) return;
            var used = new HashSet<long>();
            foreach (var mode in modes.Where(x => x != null))
            {
                if (mode.ModeId < 0) throw new InvalidOperationException("工程模式编号必须大于等于 0。");
                if (!used.Add(mode.ModeId)) throw new InvalidOperationException("工程模式编号重复：" + mode.ModeId.ToString(CultureInfo.InvariantCulture));
                mode.DisplayName = (mode.DisplayName ?? string.Empty).Trim();
                mode.ProjectPath = (mode.ProjectPath ?? string.Empty).Trim();
                if (string.IsNullOrWhiteSpace(mode.ProjectPath)) throw new InvalidOperationException("模式 " + mode.ModeId + " 未配置 .vfsproj 工程路径。");
                ResolveProjectPath(catalogPath, mode);
            }
        }

        public static ProjectModeDefinition Resolve(IEnumerable<ProjectModeDefinition> modes, object externalValue)
        {
            long value;
            if (!long.TryParse(Convert.ToString(externalValue, CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out value) || value < 0) return null;
            return (modes ?? Enumerable.Empty<ProjectModeDefinition>()).SingleOrDefault(x => x != null && x.Enabled && x.ModeId == value);
        }

        public static string ResolveProjectPath(string catalogPath, ProjectModeDefinition mode)
        {
            if (mode == null) throw new ArgumentNullException("mode");
            if (string.IsNullOrWhiteSpace(mode.ProjectPath)) throw new InvalidOperationException("模式工程路径不能为空。");
            var root = GetVisionProgramsRoot(catalogPath);
            var candidate = Path.IsPathRooted(mode.ProjectPath)
                ? Path.GetFullPath(mode.ProjectPath)
                : Path.GetFullPath(Path.Combine(root, mode.ProjectPath.Replace('/', Path.DirectorySeparatorChar)));
            EnsureBelowRoot(root, candidate, "模式工程必须位于 VisionPrograms 目录内");
            if (!string.Equals(Path.GetExtension(candidate), ".vfsproj", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("模式工程必须是 .vfsproj 文件：" + candidate);
            if (string.Equals(Path.GetDirectoryName(candidate).TrimEnd(Path.DirectorySeparatorChar), root.TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("每个模式工程必须放在 VisionPrograms 下的独立文件夹中：" + candidate);
            return candidate;
        }

        public static bool TryCreateStoredProjectPath(string catalogPath, string fullPath, out string storedPath)
        {
            storedPath = string.Empty;
            if (string.IsNullOrWhiteSpace(fullPath)) return false;
            var root = GetVisionProgramsRoot(catalogPath);
            var file = Path.GetFullPath(fullPath);
            try { EnsureBelowRoot(root, file, "工程文件必须位于 VisionPrograms 目录内"); }
            catch { return false; }
            if (!string.Equals(Path.GetExtension(file), ".vfsproj", StringComparison.OrdinalIgnoreCase)) return false;
            var relative = file.Substring(root.TrimEnd(Path.DirectorySeparatorChar).Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (relative.IndexOf(Path.DirectorySeparatorChar) < 0 && relative.IndexOf(Path.AltDirectorySeparatorChar) < 0) return false;
            storedPath = relative.Replace(Path.DirectorySeparatorChar, '/');
            return true;
        }

        public static string GetProjectDirectory(string applicationDirectory, string currentProjectPath, string projectName)
        {
            var root = Path.GetFullPath(Path.Combine(applicationDirectory ?? string.Empty, "VisionPrograms"));
            if (!string.IsNullOrWhiteSpace(currentProjectPath))
            {
                var project = Path.GetFullPath(currentProjectPath);
                try
                {
                    EnsureBelowRoot(root, project, "工程文件必须位于 VisionPrograms 目录内");
                    return Path.GetDirectoryName(project);
                }
                catch { }
            }
            var folder = SafeFolderName(projectName);
            return Path.Combine(root, folder);
        }

        public static string ResolveProgramPath(string applicationDirectory, string currentProjectPath, string projectName, string configuredPath)
        {
            if (string.IsNullOrWhiteSpace(configuredPath)) return string.Empty;
            if (Path.IsPathRooted(configuredPath)) return Path.GetFullPath(configuredPath);
            var normalized = configuredPath.Replace('/', Path.DirectorySeparatorChar).TrimStart(Path.DirectorySeparatorChar);
            if (normalized.StartsWith("VisionPrograms" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                return Path.GetFullPath(Path.Combine(applicationDirectory ?? string.Empty, normalized));
            var projectCandidate = Path.GetFullPath(Path.Combine(GetProjectDirectory(applicationDirectory, currentProjectPath, projectName), normalized));
            if (File.Exists(projectCandidate)) return projectCandidate;

            // Backward compatibility for projects created before each .vfsproj had
            // its own folder. Bare relative paths used to point at VisionPrograms.
            var legacyCandidate = Path.GetFullPath(Path.Combine(applicationDirectory ?? string.Empty, "VisionPrograms", normalized));
            var legacyRoot = Path.GetFullPath(Path.Combine(applicationDirectory ?? string.Empty, "VisionPrograms"));
            EnsureBelowRoot(legacyRoot, legacyCandidate, "视觉工程路径必须位于 VisionPrograms 目录内");
            return File.Exists(legacyCandidate) ? legacyCandidate : projectCandidate;
        }

        public static bool TryCreateStoredProgramPath(string applicationDirectory, string currentProjectPath, string projectName, string fullPath, out string storedPath)
        {
            storedPath = string.Empty;
            var directory = GetProjectDirectory(applicationDirectory, currentProjectPath, projectName);
            var file = Path.GetFullPath(fullPath ?? string.Empty);
            var prefix = directory.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (!file.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return false;
            storedPath = file.Substring(prefix.Length).Replace(Path.DirectorySeparatorChar, '/');
            return true;
        }

        private static string GetVisionProgramsRoot(string catalogPath)
        {
            var fullCatalog = Path.GetFullPath(catalogPath);
            return Path.GetDirectoryName(fullCatalog);
        }

        private static void EnsureBelowRoot(string root, string path, string message)
        {
            var prefix = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (!Path.GetFullPath(path).StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException(message + "：" + path);
        }

        private static string SafeFolderName(string value)
        {
            var name = string.IsNullOrWhiteSpace(value) ? "NewProject" : value.Trim();
            foreach (var invalid in Path.GetInvalidFileNameChars()) name = name.Replace(invalid, '_');
            return string.IsNullOrWhiteSpace(name) ? "NewProject" : name;
        }
    }
}

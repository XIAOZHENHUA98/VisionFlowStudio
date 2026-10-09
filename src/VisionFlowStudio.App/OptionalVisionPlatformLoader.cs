using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using VisionFlowStudio.Core;

namespace VisionFlowStudio.App
{
    public static class OptionalVisionPlatformLoader
    {
        private static readonly object ResolveSync = new object();
        private static readonly List<string> AssemblySearchDirectories = new List<string>();
        private static bool _resolverRegistered;

        public static IVisionMasterAdapter CreateVisionMasterAdapter(bool loadWhenAvailable = true)
        {
            var directories = GetVisionMasterDirectories();
            var marker = Path.Combine(directories[0], "VM.Core.dll");
            if (!loadWhenAvailable)
                return new UnavailableVisionMasterAdapter("VisionMaster 可选平台已禁用。");
            if (!File.Exists(marker))
                return new UnavailableVisionMasterAdapter("未安装 VisionMaster 4.4 x64 Runtime；HALCON 等其他平台仍可使用。");

            return LoadAdapter<IVisionMasterAdapter>(
                "VisionFlowStudio.VisionMaster.dll",
                "VisionFlowStudio.VisionMaster.VisionMasterAdapter",
                directories,
                delegate(string message) { return new UnavailableVisionMasterAdapter(message); });
        }

        public static IVisionProAdapter CreateVisionProAdapter(bool loadWhenAvailable = true)
        {
            var directories = GetVisionProDirectories();
            var installedDirectory = directories.FirstOrDefault(x => File.Exists(Path.Combine(x, "Cognex.VisionPro.dll")));
            if (!loadWhenAvailable)
                return new UnavailableVisionProAdapter("VisionPro 可选平台已禁用。");
            if (string.IsNullOrWhiteSpace(installedDirectory))
                return new UnavailableVisionProAdapter("未安装 VisionPro 7.3 x64 Runtime；HALCON 等其他平台仍可使用。");

            return LoadAdapter<IVisionProAdapter>(
                "VisionFlowStudio.VisionPro.dll",
                "VisionFlowStudio.VisionPro.VisionProAdapter",
                new[] { installedDirectory },
                delegate(string message) { return new UnavailableVisionProAdapter(message); });
        }

        public static bool TryShowVisionMasterDebug(
            Window owner,
            IVisionMasterAdapter adapter,
            VisionMasterRunConfig config,
            out string error)
        {
            Window window;
            if (!TryCreateVisionMasterDebug(owner, adapter, config, out window, out error)) return false;
            window.ShowDialog();
            return true;
        }

        public static bool TryCreateVisionMasterDebug(
            Window owner,
            IVisionMasterAdapter adapter,
            VisionMasterRunConfig config,
            out Window window,
            out string error)
        {
            return TryCreateDebugWindow(owner, adapter,
                "VisionFlowStudio.VisionMaster.VisionMasterDebugWindow",
                new object[] { adapter, config }, out window, out error);
        }

        public static bool TryShowVisionProDebug(
            Window owner,
            IVisionProAdapter adapter,
            string toolBlockPath,
            string imagePath,
            string imageInputName,
            out string error)
        {
            Window window;
            if (!TryCreateVisionProDebug(owner, adapter, toolBlockPath, imagePath, imageInputName, out window, out error)) return false;
            window.ShowDialog();
            return true;
        }

        public static bool TryCreateVisionProDebug(
            Window owner,
            IVisionProAdapter adapter,
            string toolBlockPath,
            string imagePath,
            string imageInputName,
            out Window window,
            out string error)
        {
            return TryCreateDebugWindow(owner, adapter,
                "VisionFlowStudio.VisionPro.VisionProDebugWindow",
                new object[] { toolBlockPath, imagePath, imageInputName }, out window, out error);
        }

        private static T LoadAdapter<T>(
            string moduleFileName,
            string typeName,
            IEnumerable<string> vendorDirectories,
            Func<string, T> unavailableFactory) where T : class
        {
            var modulePath = FindModulePath(moduleFileName);
            if (string.IsNullOrWhiteSpace(modulePath))
                return unavailableFactory("缺少可选平台模块：" + moduleFileName);

            var searchDirectories = vendorDirectories
                .Where(x => !string.IsNullOrWhiteSpace(x) && Directory.Exists(x))
                .Concat(new[] { Path.GetDirectoryName(modulePath), AppDomain.CurrentDomain.BaseDirectory })
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            RegisterAssemblyResolver(searchDirectories);
            foreach (var directory in searchDirectories) PrependPath(directory);

            try
            {
                var assembly = Assembly.LoadFrom(modulePath);
                var type = assembly.GetType(typeName, true, false);
                var adapter = Activator.CreateInstance(type) as T;
                return adapter ?? unavailableFactory("可选平台模块类型不兼容：" + typeName);
            }
            catch (Exception ex)
            {
                return unavailableFactory("可选平台加载失败：" + RootMessage(ex));
            }
        }

        private static bool TryShowDebugWindow(
            Window owner,
            object adapter,
            string typeName,
            object[] arguments,
            out string error)
        {
            Window window;
            if (!TryCreateDebugWindow(owner, adapter, typeName, arguments, out window, out error)) return false;
            window.ShowDialog();
            return true;
        }

        private static bool TryCreateDebugWindow(
            Window owner,
            object adapter,
            string typeName,
            object[] arguments,
            out Window window,
            out string error)
        {
            window = null;
            error = string.Empty;
            if (adapter == null)
            {
                error = "视觉平台适配器未初始化。";
                return false;
            }

            try
            {
                var statusMethod = adapter.GetType().GetMethod("GetStatus", Type.EmptyTypes);
                var status = statusMethod == null ? null : statusMethod.Invoke(adapter, null) as VisionPlatformStatus;
                if (status == null || !status.Installed)
                {
                    error = status == null ? "视觉平台不可用。" : status.Message;
                    return false;
                }

                var type = adapter.GetType().Assembly.GetType(typeName, false, false);
                if (type == null)
                {
                    error = "当前可选平台模块未包含调试窗口。";
                    return false;
                }

                window = Activator.CreateInstance(type, arguments) as Window;
                if (window == null)
                {
                    error = "无法创建视觉平台调试窗口。";
                    return false;
                }
                window.Owner = owner;
                return true;
            }
            catch (Exception ex)
            {
                error = RootMessage(ex);
                return false;
            }
        }

        private static string FindModulePath(string moduleFileName)
        {
            var candidates = new[]
            {
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Platforms", moduleFileName),
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, moduleFileName)
            };
            return candidates.FirstOrDefault(File.Exists);
        }

        private static string[] GetVisionMasterDirectories()
        {
            var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "VisionMaster4.4.0");
            var applications = Path.Combine(root, "Applications");
            return new[]
            {
                Path.Combine(root, "Development", "V4.x", "ComControls", "Assembly"),
                applications,
                Path.Combine(applications, "ModuleProxy", "x64"),
                Path.Combine(applications, "PublicFile", "x64"),
                Path.Combine(applications, "3rdLib", "System"),
                Path.Combine(applications, "3rdLib", "MVD"),
                Path.Combine(applications, "3rdLib", "MvCameraControl"),
                Path.Combine(applications, "Module(sp)", "x64")
            };
        }

        private static string[] GetVisionProDirectories()
        {
            return new[]
            {
                @"D:\Program Files\Cognex\VisionPro\ReferencedAssemblies",
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Cognex", "VisionPro", "ReferencedAssemblies"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Cognex", "VisionPro", "ReferencedAssemblies")
            }.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        }

        private static void RegisterAssemblyResolver(IEnumerable<string> directories)
        {
            lock (ResolveSync)
            {
                foreach (var directory in directories)
                    if (!string.IsNullOrWhiteSpace(directory) && Directory.Exists(directory) &&
                        !AssemblySearchDirectories.Contains(directory, StringComparer.OrdinalIgnoreCase))
                        AssemblySearchDirectories.Add(directory);

                if (_resolverRegistered) return;
                AppDomain.CurrentDomain.AssemblyResolve += ResolveOptionalAssembly;
                _resolverRegistered = true;
            }
        }

        private static Assembly ResolveOptionalAssembly(object sender, ResolveEventArgs args)
        {
            string fileName;
            try { fileName = new AssemblyName(args.Name).Name + ".dll"; }
            catch { return null; }

            string[] directories;
            lock (ResolveSync) directories = AssemblySearchDirectories.ToArray();
            foreach (var directory in directories)
            {
                var path = Path.Combine(directory, fileName);
                if (File.Exists(path))
                {
                    try { return Assembly.LoadFrom(path); }
                    catch { }
                }
            }
            return null;
        }

        private static void PrependPath(string directory)
        {
            if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory)) return;
            var current = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
            var entries = current.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
            if (entries.Any(x => string.Equals(x.Trim(), directory, StringComparison.OrdinalIgnoreCase))) return;
            Environment.SetEnvironmentVariable("PATH", directory + ";" + current);
        }

        private static string RootMessage(Exception exception)
        {
            var current = exception;
            while ((current is TargetInvocationException || current is TypeInitializationException) && current.InnerException != null)
                current = current.InnerException;
            return current.Message;
        }

        private sealed class UnavailableVisionMasterAdapter : IVisionMasterAdapter
        {
            private readonly string _message;
            public UnavailableVisionMasterAdapter(string message) { _message = message; }
            public VisionPlatformStatus GetStatus() { return Status("VisionMaster 4.4"); }
            public IReadOnlyList<string> LoadSolution(string path, string password) { return new List<string>(); }
            public IReadOnlyList<VisionOutputDefinition> GetOutputs(VisionMasterRunConfig config) { return new List<VisionOutputDefinition>(); }
            public NodeRunResult Run(VisionMasterRunConfig config, VisionContext context) { return Error(); }
            public void CloseSolution() { }
            public void Dispose() { }
            private VisionPlatformStatus Status(string name) { return new VisionPlatformStatus { Name = name, Installed = false, Loaded = false, Message = _message }; }
            private NodeRunResult Error() { return new NodeRunResult { Status = NodeRunStatus.Error, Message = _message }; }
        }

        private sealed class UnavailableVisionProAdapter : IVisionProAdapter
        {
            private readonly string _message;
            public UnavailableVisionProAdapter(string message) { _message = message; }
            public VisionPlatformStatus GetStatus() { return new VisionPlatformStatus { Name = "VisionPro 7.3", Installed = false, Loaded = false, Message = _message }; }
            public IReadOnlyList<VisionOutputDefinition> GetOutputs(VisionProRunConfig config) { return new List<VisionOutputDefinition>(); }
            public NodeRunResult Run(VisionProRunConfig config, VisionContext context) { return new NodeRunResult { Status = NodeRunStatus.Error, Message = _message }; }
            public void Dispose() { }
        }
    }
}

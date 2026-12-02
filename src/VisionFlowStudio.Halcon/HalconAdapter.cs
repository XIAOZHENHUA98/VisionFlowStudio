using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Linq;
using System.Xml.Linq;
using System.Threading.Tasks;
using HalconDotNet;
using VisionFlowStudio.Core;

namespace VisionFlowStudio.Halcon
{
    public sealed class HalconAdapter : IHalconAdapter, IHalconDebugSessionFactory, IHalconProcedureValidator
    {
        public const string ResourceDirectoryInputName = "ResourceDirectory";
        private const string DefaultRootDirectory = @"D:\Program Files\MVTec\HALCON-18.11-Progress";
        private static readonly Lazy<string> DetectedRootDirectory = new Lazy<string>(ResolveRootDirectory);
        public static string RootDirectory { get { return DetectedRootDirectory.Value; } }
        public static string ManagedDirectory { get { return Path.Combine(RootDirectory, "bin", "dotnet35"); } }
        public static string NativeDirectory { get { return Path.Combine(RootDirectory, "bin", "x64-win64"); } }
        private readonly object _syncRoot = new object();
        private HDevEngine _engine;
        private string _loadedProcedurePath = string.Empty;
        private DateTime _loadedWriteTimeUtc;
        private long _loadedFileLength = -1;
        private bool _disposed;

        public HalconAdapter()
        {
            AppDomain.CurrentDomain.AssemblyResolve += ResolveAssembly;
            PrependPath(NativeDirectory);
            Environment.SetEnvironmentVariable("HALCONROOT", RootDirectory);
            Environment.SetEnvironmentVariable("HALCONARCH", "x64-win64");
            _engine = new HDevEngine();
        }

        private static string ResolveRootDirectory()
        {
            var candidates = new List<string>();
            var environmentRoot = Environment.GetEnvironmentVariable("HALCONROOT");
            if (!string.IsNullOrWhiteSpace(environmentRoot)) candidates.Add(environmentRoot);
            candidates.Add(DefaultRootDirectory);
            candidates.Add(@"C:\Program Files\MVTec\HALCON-18.11-Progress");
            foreach (var parent in new[] { @"D:\Devtools\MVTec\Program", @"D:\Program Files\MVTec", @"C:\Program Files\MVTec" })
            {
                try
                {
                    if (Directory.Exists(parent))
                        candidates.AddRange(Directory.GetDirectories(parent, "HALCON-*").OrderByDescending(x => x, StringComparer.OrdinalIgnoreCase));
                }
                catch
                {
                }
            }
            foreach (var candidate in candidates)
            {
                if (IsHalconRoot(candidate)) return candidate;
            }
            return DefaultRootDirectory;
        }

        private static bool IsHalconRoot(string root)
        {
            if (string.IsNullOrWhiteSpace(root)) return false;
            try
            {
                return File.Exists(Path.Combine(root, "bin", "dotnet35", "halcondotnet.dll"))
                    && File.Exists(Path.Combine(root, "bin", "x64-win64", "halcon.dll"));
            }
            catch
            {
                return false;
            }
        }

        public VisionPlatformStatus GetStatus()
        {
            var installed = File.Exists(Path.Combine(ManagedDirectory, "halcondotnet.dll")) && File.Exists(Path.Combine(NativeDirectory, "halcon.dll"));
            var message = installed ? "HALCON 18.11 SDK 已安装" : "未检测到 HALCON 18.11 SDK";
            if (installed)
            {
                try { HTuple version; HOperatorSet.GetSystem("version", out version); message = "HALCON " + version.S + " Runtime 可用"; }
                catch (Exception ex) { message = "HALCON 已安装，授权检测失败：" + ex.Message; }
            }
            return new VisionPlatformStatus { Name = "HALCON 18.11", Installed = installed, Loaded = installed, Message = message };
        }

        public IReadOnlyList<VisionOutputDefinition> GetOutputs(HalconRunConfig config)
        {
            if (config == null) throw new ArgumentNullException("config");
            var path = Path.GetFullPath(config.ProcedurePath ?? string.Empty);
            if (!File.Exists(path)) throw new FileNotFoundException("HALCON Procedure not found", path);
            return GetControlOutputs(path).Concat(GetIconicOutputs(path)).ToList();
        }

        public NodeRunResult Run(HalconRunConfig config, VisionContext context)
        {
            return ExecuteProcedure(config, context, null);
        }

        public IHalconDebugSession CreateDebugSession(HalconDebugSessionOptions options)
        {
            if (options == null) throw new ArgumentNullException("options");
            if (options.Port < 1024 || options.Port > 65535) throw new ArgumentOutOfRangeException("options.Port", "调试端口必须在 1024 到 65535 之间");
            if (string.IsNullOrWhiteSpace(options.Password)) throw new ArgumentException("远程调试密码不能为空", "options");
            ThrowIfDisposed();
            return new HalconDebugSession(this, options.Port, options.Password);
        }

        private NodeRunResult ExecuteProcedure(HalconRunConfig config, VisionContext context, HalconDebugSession debugSession)
        {
            if (config == null) throw new ArgumentNullException("config");
            if (context == null) context = new VisionContext();
            lock (_syncRoot)
            {
                var timer = Stopwatch.StartNew();
                HObject image = null;
                HDevProcedure procedure = null;
                HDevProcedureCall call = null;
                var debugServerStarted = false;
                try
                {
                    ThrowIfDisposed();
                    var procedureFile = Path.GetFullPath(config.ProcedurePath ?? string.Empty);
                    if (!File.Exists(procedureFile)) throw new FileNotFoundException("找不到 HALCON Procedure", procedureFile);
                    if (debugSession != null && debugSession.StopRequested)
                    {
                        timer.Stop();
                        return new NodeRunResult { Status = NodeRunStatus.Skipped, Message = "HALCON 远程调试已停止", CostMs = timer.Elapsed.TotalMilliseconds };
                    }
                    EnsureFreshEngine(procedureFile);
                    _engine.SetProcedurePath(Path.GetDirectoryName(procedureFile));
                    if (debugSession != null)
                    {
                        _engine.SetEngineAttribute("debug_port", new HTuple(debugSession.Port));
                        _engine.SetEngineAttribute("debug_password", new HTuple(debugSession.Password));
                        _engine.StartDebugServer();
                        debugServerStarted = true;
                        debugSession.SetServerRunning(true);
                        if (debugSession.StopRequested)
                        {
                            _engine.StopDebugServer();
                            debugServerStarted = false;
                            debugSession.SetServerRunning(false);
                            timer.Stop();
                            return new NodeRunResult { Status = NodeRunStatus.Skipped, Message = "HALCON 远程调试已停止", CostMs = timer.Elapsed.TotalMilliseconds };
                        }
                    }
                    procedure = new HDevProcedure(Path.GetFileNameWithoutExtension(procedureFile));
                    call = new HDevProcedureCall(procedure);
                    if (debugSession != null)
                    {
                        call.SetWaitForDebugConnection(true);
                        debugSession.AttachCall(call);
                    }
                    if (!string.IsNullOrWhiteSpace(config.ImagePath))
                    {
                        var imagePath = Path.GetFullPath(config.ImagePath);
                        if (!File.Exists(imagePath)) throw new FileNotFoundException("找不到 HALCON 输入图像", imagePath);
                        HOperatorSet.ReadImage(out image, imagePath);
                        call.SetInputIconicParamObject(config.ImageInputName, image);
                    }
                    foreach (var pair in BuildControlInputs(config, procedureFile))
                        call.SetInputCtrlParamTuple(pair.Key, ParseTuple(pair.Value));
                    call.Execute();
                    if (debugSession != null && debugSession.StopRequested)
                    {
                        timer.Stop();
                        return new NodeRunResult { Status = NodeRunStatus.Skipped, Message = "HALCON 远程调试已停止", CostMs = timer.Elapsed.TotalMilliseconds };
                    }
                    var outputs = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
                    foreach (var output in GetControlOutputs(procedureFile))
                    {
                        try { outputs[output.Name] = ConvertTuple(call.GetOutputCtrlParamTuple(output.Name)); }
                        catch { }
                    }
                    foreach (var output in GetIconicOutputs(procedureFile))
                    {
                        HObject iconic = null;
                        try
                        {
                            iconic = call.GetOutputIconicParamObject(output.Name);
                            outputs[output.Name] = ConvertIconicOutput(iconic, image);
                        }
                        catch { }
                        finally { if (iconic != null) iconic.Dispose(); }
                    }
                    var ok = true;
                    if (!string.IsNullOrWhiteSpace(config.OkOutputName))
                    {
                        var tuple = call.GetOutputCtrlParamTuple(config.OkOutputName);
                        ok = tuple.Length > 0 && (tuple[0].Type == HTupleType.STRING
                            ? !string.Equals(tuple[0].S, "false", StringComparison.OrdinalIgnoreCase) && tuple[0].S != "0"
                            : tuple[0].D != 0);
                    }
                    timer.Stop();
                    context.Set("HalconOK", ok);
                    outputs["HalconOK"] = ok;
                    outputs["Procedure"] = Path.GetFileName(procedureFile);
                    return new NodeRunResult
                    {
                        Status = ok ? NodeRunStatus.Ok : NodeRunStatus.Ng,
                        Message = string.Format("HALCON Procedure：{0}，耗时 {1:0.0} ms", ok ? "OK" : "NG", timer.Elapsed.TotalMilliseconds),
                        CostMs = timer.Elapsed.TotalMilliseconds,
                        Outputs = outputs
                    };
                }
                catch (HOperatorException ex)
                {
                    timer.Stop();
                    if (debugSession != null && debugSession.StopRequested)
                        return new NodeRunResult { Status = NodeRunStatus.Skipped, Message = "HALCON 远程调试已停止", CostMs = timer.Elapsed.TotalMilliseconds };
                    return new NodeRunResult { Status = NodeRunStatus.Error, Message = string.Format("HALCON[{0}]：{1}", ex.GetErrorCode(), ex.Message), CostMs = timer.Elapsed.TotalMilliseconds };
                }
                catch (Exception ex)
                {
                    timer.Stop();
                    if (debugSession != null && debugSession.StopRequested)
                        return new NodeRunResult { Status = NodeRunStatus.Skipped, Message = "HALCON 远程调试已停止", CostMs = timer.Elapsed.TotalMilliseconds };
                    return new NodeRunResult { Status = NodeRunStatus.Error, Message = "HALCON：" + ex.Message, CostMs = timer.Elapsed.TotalMilliseconds };
                }
                finally
                {
                    if (debugSession != null)
                    {
                        debugSession.DetachCall(call);
                        if (debugServerStarted)
                        {
                            try { _engine.StopDebugServer(); }
                            catch { }
                        }
                        debugSession.SetServerRunning(false);
                    }
                    var disposableCall = (object)call as IDisposable;
                    if (disposableCall != null) disposableCall.Dispose();
                    var disposableProcedure = (object)procedure as IDisposable;
                    if (disposableProcedure != null) disposableProcedure.Dispose();
                    if (image != null) image.Dispose();
                }
            }
        }

        private static object ConvertIconicOutput(HObject iconic, HObject inputImage)
        {
            if (iconic == null) return null;
            var objectType = "iconic";
            var objectCount = 0;
            try
            {
                HTuple objectClass;
                HOperatorSet.GetObjClass(iconic, out objectClass);
                if (objectClass != null && objectClass.Length > 0) objectType = objectClass.S;
            }
            catch { }
            try
            {
                HTuple count;
                HOperatorSet.CountObj(iconic, out count);
                if (count != null && count.Length > 0) objectCount = count.I;
            }
            catch { }

            if (objectType.IndexOf("image", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                HImage outputImage = null;
                try { outputImage = new HImage(iconic); return ConvertImage(outputImage); }
                finally { if (outputImage != null) outputImage.Dispose(); }
            }

            var snapshot = new VisionIconicSnapshot
            {
                ObjectType = objectType,
                Summary = string.Format("{0}，对象数 {1}", objectType, objectCount)
            };
            try { snapshot.Preview = RenderIconicPreview(iconic, inputImage); }
            catch (Exception ex) { snapshot.Summary += "，预览失败：" + ex.Message; }
            return snapshot;
        }

        private static CameraFrameData RenderIconicPreview(HObject iconic, HObject inputImage)
        {
            HWindow window = null;
            HImage dumped = null;
            try
            {
                window = new HWindow(0, 0, 800, 600, new HTuple(0), "buffer", string.Empty);
                var imageWidth = 800;
                var imageHeight = 600;
                if (inputImage != null)
                {
                    try
                    {
                        HTuple width;
                        HTuple height;
                        HOperatorSet.GetImageSize(inputImage, out width, out height);
                        if (width != null && width.Length > 0) imageWidth = Math.Max(1, width.I);
                        if (height != null && height.Length > 0) imageHeight = Math.Max(1, height.I);
                    }
                    catch { }
                }
                window.SetPart(0, 0, imageHeight - 1, imageWidth - 1);
                if (inputImage != null) window.DispObj(inputImage);
                window.SetColor("green");
                window.SetDraw("margin");
                window.DispObj(iconic);
                dumped = window.DumpWindowImage();
                return ConvertImage(dumped);
            }
            finally
            {
                if (dumped != null) dumped.Dispose();
                if (window != null)
                {
                    try { window.CloseWindow(); }
                    catch { }
                }
            }
        }

        private static HTuple ParseTuple(string value)
        {
            int intValue; double doubleValue;
            if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out intValue)) return new HTuple(intValue);
            if (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out doubleValue)) return new HTuple(doubleValue);
            return new HTuple(value ?? string.Empty);
        }

        private static IReadOnlyList<VisionOutputDefinition> GetControlOutputs(string procedureFile)
        {
            return GetInterfaceParameters(procedureFile, "oc")
                .Select(x => new VisionOutputDefinition
                {
                    Name = (string)x.Attribute("name") ?? string.Empty,
                    DataType = ((int?)x.Attribute("dimension") ?? 0) == 0 ? "String" : "StringArray"
                })
                .Where(x => !string.IsNullOrWhiteSpace(x.Name)).ToList();
        }

        private static IReadOnlyList<VisionOutputDefinition> GetIconicOutputs(string procedureFile)
        {
            return GetInterfaceParameters(procedureFile, "oo")
                .Select(x => new VisionOutputDefinition { Name = (string)x.Attribute("name") ?? string.Empty, DataType = "Image" })
                .Where(x => !string.IsNullOrWhiteSpace(x.Name)).ToList();
        }

        private static IEnumerable<XElement> GetInterfaceParameters(string procedureFile, string groupName)
        {
            var document = XDocument.Load(procedureFile);
            var procedure = document.Descendants("procedure").FirstOrDefault();
            var group = procedure == null || procedure.Element("interface") == null ? null : procedure.Element("interface").Element(groupName);
            return group == null ? Enumerable.Empty<XElement>() : group.Elements("par").ToArray();
        }

        private static CameraFrameData ConvertImage(HImage image)
        {
            if (image == null) return null;
            HObject byteObject = null;
            HImage byteImage = null;
            try
            {
                HOperatorSet.ConvertImageType(image, out byteObject, "byte");
                byteImage = new HImage(byteObject);
                HTuple channelCount;
                HOperatorSet.CountChannels(byteImage, out channelCount);
                var channels = channelCount == null || channelCount.Length == 0 ? 1 : channelCount.I;
                string type;
                int width;
                int height;
                var pixels = new byte[0];
                if (channels >= 3)
                {
                    IntPtr red;
                    IntPtr green;
                    IntPtr blue;
                    byteImage.GetImagePointer3(out red, out green, out blue, out type, out width, out height);
                    var planeLength = checked(width * height);
                    var redPixels = new byte[planeLength];
                    var greenPixels = new byte[planeLength];
                    var bluePixels = new byte[planeLength];
                    Marshal.Copy(red, redPixels, 0, planeLength);
                    Marshal.Copy(green, greenPixels, 0, planeLength);
                    Marshal.Copy(blue, bluePixels, 0, planeLength);
                    pixels = new byte[checked(planeLength * 3)];
                    for (var index = 0; index < planeLength; index++)
                    {
                        var target = index * 3;
                        pixels[target] = bluePixels[index];
                        pixels[target + 1] = greenPixels[index];
                        pixels[target + 2] = redPixels[index];
                    }
                }
                else
                {
                    var pointer = byteImage.GetImagePointer1(out type, out width, out height);
                    var planeLength = checked(width * height);
                    var mono = new byte[planeLength];
                    Marshal.Copy(pointer, mono, 0, planeLength);
                    pixels = new byte[checked(planeLength * 3)];
                    for (var index = 0; index < planeLength; index++)
                    {
                        var target = index * 3;
                        pixels[target] = mono[index];
                        pixels[target + 1] = mono[index];
                        pixels[target + 2] = mono[index];
                    }
                }
                return new CameraFrameData { Width = width, Height = height, Stride = width * 3, BgrPixels = pixels, Timestamp = DateTime.Now };
            }
            finally
            {
                if (byteImage != null) byteImage.Dispose();
                if (byteObject != null) byteObject.Dispose();
            }
        }

        private static IDictionary<string, string> BuildControlInputs(HalconRunConfig config, string procedureFile)
        {
            var inputs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (config.ControlInputs != null)
            {
                foreach (var pair in config.ControlInputs)
                    inputs[pair.Key] = pair.Value;
            }

            if (!inputs.ContainsKey(ResourceDirectoryInputName) && GetControlInputNames(procedureFile).Contains(ResourceDirectoryInputName))
            {
                var directory = Path.GetDirectoryName(Path.GetFullPath(procedureFile)) ?? string.Empty;
                inputs[ResourceDirectoryInputName] = directory.Replace(Path.DirectorySeparatorChar, '/');
            }
            return inputs;
        }

        private static HashSet<string> GetControlInputNames(string procedureFile)
        {
            var document = XDocument.Load(procedureFile);
            var procedure = document.Descendants("procedure").FirstOrDefault();
            var inputGroup = procedure == null || procedure.Element("interface") == null ? null : procedure.Element("interface").Element("ic");
            return new HashSet<string>(
                inputGroup == null
                    ? Enumerable.Empty<string>()
                    : inputGroup.Elements("par").Select(x => (string)x.Attribute("name") ?? string.Empty).Where(x => !string.IsNullOrWhiteSpace(x)),
                StringComparer.OrdinalIgnoreCase);
        }

        private static object ConvertTuple(HTuple tuple)
        {
            if (tuple == null || tuple.Length == 0) return null;
            if (tuple.Type == HTupleType.INTEGER) return tuple.Length == 1 ? (object)tuple.I : tuple.ToIArr();
            if (tuple.Type == HTupleType.LONG) return tuple.Length == 1 ? (object)tuple.L : tuple.ToLArr();
            if (tuple.Type == HTupleType.DOUBLE) return tuple.Length == 1 ? (object)tuple.D : tuple.ToDArr();
            if (tuple.Type == HTupleType.STRING) return tuple.Length == 1 ? (object)tuple.S : tuple.ToSArr();
            return tuple.ToString();
        }
        private static Assembly ResolveAssembly(object sender, ResolveEventArgs args) { var path = Path.Combine(ManagedDirectory, new AssemblyName(args.Name).Name + ".dll"); return File.Exists(path) ? Assembly.LoadFrom(path) : null; }
        private static void PrependPath(string path) { var current = Environment.GetEnvironmentVariable("PATH") ?? string.Empty; if (current.IndexOf(path, StringComparison.OrdinalIgnoreCase) < 0) Environment.SetEnvironmentVariable("PATH", path + ";" + current); }
        private void ThrowIfDisposed() { if (_disposed) throw new ObjectDisposedException(GetType().Name); }

        public void ReloadProcedure(string path)
        {
            lock (_syncRoot)
            {
                ThrowIfDisposed();
                var fullPath = Path.GetFullPath(path ?? string.Empty);
                if (!File.Exists(fullPath)) throw new FileNotFoundException("找不到 HALCON Procedure", fullPath);
                RecreateEngine(); UpdateFingerprint(fullPath);
            }
        }

        public HalconProcedureValidationResult ValidateProcedure(string path)
        {
            lock (_syncRoot)
            {
                HDevProcedure procedure = null;
                HDevProcedureCall call = null;
                try
                {
                    ThrowIfDisposed();
                    var fullPath = Path.GetFullPath(path ?? string.Empty);
                    if (!File.Exists(fullPath)) throw new FileNotFoundException("找不到 HALCON Procedure", fullPath);
                    EnsureFreshEngine(fullPath);
                    _engine.SetProcedurePath(Path.GetDirectoryName(fullPath));
                    procedure = new HDevProcedure(Path.GetFileNameWithoutExtension(fullPath));
                    call = new HDevProcedureCall(procedure);
                    return new HalconProcedureValidationResult { IsValid = true, Message = "HALCON HDevEngine 加载校验通过。" };
                }
                catch (HOperatorException ex)
                {
                    return new HalconProcedureValidationResult { IsValid = false, Message = string.Format("HALCON[{0}]：{1}", ex.GetErrorCode(), ex.Message) };
                }
                catch (Exception ex)
                {
                    return new HalconProcedureValidationResult { IsValid = false, Message = "HALCON：" + ex.Message };
                }
                finally
                {
                    var disposableCall = (object)call as IDisposable;
                    if (disposableCall != null) disposableCall.Dispose();
                    var disposableProcedure = (object)procedure as IDisposable;
                    if (disposableProcedure != null) disposableProcedure.Dispose();
                }
            }
        }

        private void EnsureFreshEngine(string path)
        {
            var file = new FileInfo(path);
            if (!string.Equals(_loadedProcedurePath, file.FullName, StringComparison.OrdinalIgnoreCase) || _loadedWriteTimeUtc != file.LastWriteTimeUtc || _loadedFileLength != file.Length)
            {
                RecreateEngine(); UpdateFingerprint(file.FullName);
            }
        }

        private void UpdateFingerprint(string path)
        {
            var file = new FileInfo(path); _loadedProcedurePath = file.FullName; _loadedWriteTimeUtc = file.LastWriteTimeUtc; _loadedFileLength = file.Length;
        }

        private void RecreateEngine()
        {
            if (_engine != null)
            {
                // HALCON 18.11 keeps loaded procedures in a process-level cache.
                // Disposing only the managed HDevEngine wrapper is not enough.
                _engine.UnloadAllProcedures(); _engine.Dispose();
            }
            _engine = new HDevEngine();
        }

        private sealed class HalconDebugSession : IHalconDebugSession
        {
            private readonly HalconAdapter _owner;
            private readonly object _stateSync = new object();
            private HDevProcedureCall _activeCall;
            private volatile bool _isRunning;
            private volatile bool _isServerRunning;
            private volatile bool _stopRequested;
            private bool _disposed;

            public HalconDebugSession(HalconAdapter owner, int port, string password)
            {
                _owner = owner;
                Port = port;
                Password = password;
            }

            public int Port { get; private set; }
            public string Password { get; private set; }
            public bool IsRunning { get { return _isRunning; } }
            public bool IsServerRunning { get { return _isServerRunning; } }
            internal bool StopRequested { get { return _stopRequested; } }

            public Task<NodeRunResult> ExecuteAsync(HalconRunConfig config, VisionContext context)
            {
                if (_disposed) throw new ObjectDisposedException(GetType().Name);
                if (_isRunning) throw new InvalidOperationException("HALCON 远程调试会话已在运行");
                _stopRequested = false;
                _isRunning = true;
                return Task.Run(() =>
                {
                    try { return _owner.ExecuteProcedure(config, context, this); }
                    finally { _isRunning = false; }
                });
            }

            public void Stop()
            {
                _stopRequested = true;
                if (_isServerRunning)
                {
                    try { _owner._engine.StopDebugServer(); }
                    catch { }
                    _isServerRunning = false;
                }
                HDevProcedureCall call;
                lock (_stateSync) call = _activeCall;
                if (call == null) return;
                try { call.Reset(); }
                catch { }
            }

            internal void AttachCall(HDevProcedureCall call)
            {
                lock (_stateSync) _activeCall = call;
                if (_stopRequested && call != null)
                {
                    try { call.Reset(); }
                    catch { }
                }
            }

            internal void DetachCall(HDevProcedureCall call)
            {
                lock (_stateSync)
                {
                    if (ReferenceEquals(_activeCall, call)) _activeCall = null;
                }
            }

            internal void SetServerRunning(bool value) { _isServerRunning = value; }

            public void Dispose()
            {
                if (_disposed) return;
                _disposed = true;
                Stop();
            }
        }

        public void Dispose() { if (_disposed) return; _disposed = true; if (_engine != null) { _engine.UnloadAllProcedures(); _engine.Dispose(); } _engine = null; AppDomain.CurrentDomain.AssemblyResolve -= ResolveAssembly; }
    }
}

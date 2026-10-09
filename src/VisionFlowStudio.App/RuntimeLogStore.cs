using System;
using System.Collections.Concurrent;
using System.IO;
using System.Text;
using System.Threading;

namespace VisionFlowStudio.App
{
    internal static class RuntimeLogStore
    {
        private sealed class PendingLogEntry
        {
            public DateTime Timestamp { get; set; }
            public string Level { get; set; }
            public string Message { get; set; }
        }

        private static readonly BlockingCollection<PendingLogEntry> Queue = new BlockingCollection<PendingLogEntry>();
        private static readonly ManualResetEventSlim Drained = new ManualResetEventSlim(true);
        private static readonly Thread Worker;
        private static readonly object StateLock = new object();
        private static int _pendingCount;
        private static bool _stopping;

        static RuntimeLogStore()
        {
            Worker = new Thread(WriteLoop)
            {
                IsBackground = true,
                Name = "VisionFlowStudio Runtime Log Writer"
            };
            Worker.Start();
        }

        internal static string LogDirectory
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "RunData", "Logs"); }
        }

        internal static void Append(string level, string message)
        {
            Append(DateTime.Now, level, message);
        }

        internal static void Append(DateTime timestamp, string level, string message)
        {
            lock (StateLock)
            {
                if (_stopping) return;
                if (_pendingCount == 0) Drained.Reset();
                _pendingCount++;
                try
                {
                    Queue.Add(new PendingLogEntry
                    {
                        Timestamp = timestamp,
                        Level = NormalizeLevel(level),
                        Message = NormalizeMessage(message)
                    });
                }
                catch (InvalidOperationException)
                {
                    MarkEntryCompletedLocked();
                }
            }
        }

        internal static bool Flush(TimeSpan timeout)
        {
            return Drained.Wait(timeout);
        }

        internal static void Shutdown(TimeSpan timeout)
        {
            lock (StateLock)
            {
                if (!_stopping)
                {
                    _stopping = true;
                    Queue.CompleteAdding();
                }
            }
            Worker.Join(timeout);
        }

        private static void WriteLoop()
        {
            StreamWriter writer = null;
            string writerPath = null;
            try
            {
                foreach (var entry in Queue.GetConsumingEnumerable())
                {
                    try
                    {
                        var path = Path.Combine(LogDirectory, "VisionFlowStudio_" + entry.Timestamp.ToString("yyyyMMdd") + ".log");
                        if (!string.Equals(path, writerPath, StringComparison.OrdinalIgnoreCase))
                        {
                            if (writer != null) writer.Dispose();
                            Directory.CreateDirectory(LogDirectory);
                            var stream = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
                            writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true };
                            writerPath = path;
                        }
                        writer.WriteLine("{0:yyyy-MM-dd HH:mm:ss.fff} [{1}] {2}", entry.Timestamp, entry.Level, entry.Message);
                    }
                    catch
                    {
                        if (writer != null)
                        {
                            try { writer.Dispose(); } catch { }
                            writer = null;
                            writerPath = null;
                        }
                    }
                    finally
                    {
                        MarkEntryCompleted();
                    }
                }
            }
            finally
            {
                if (writer != null)
                {
                    try { writer.Dispose(); } catch { }
                }
            }
        }

        private static void MarkEntryCompleted()
        {
            lock (StateLock)
            {
                MarkEntryCompletedLocked();
            }
        }

        private static void MarkEntryCompletedLocked()
        {
            _pendingCount--;
            if (_pendingCount == 0) Drained.Set();
        }

        private static string NormalizeLevel(string level)
        {
            var value = string.IsNullOrWhiteSpace(level) ? "INFO" : level.Trim().ToUpperInvariant();
            return value.Replace("[", string.Empty).Replace("]", string.Empty);
        }

        private static string NormalizeMessage(string message)
        {
            return (message ?? string.Empty)
                .Replace("\r\n", " | ")
                .Replace("\r", " | ")
                .Replace("\n", " | ");
        }
    }
}

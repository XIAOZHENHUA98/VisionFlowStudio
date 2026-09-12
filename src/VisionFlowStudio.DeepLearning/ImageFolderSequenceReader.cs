using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace VisionFlowStudio.DeepLearning
{
    public sealed class FolderImageSelection
    {
        public string Path { get; set; } = string.Empty;
        public int Index { get; set; }
        public int Total { get; set; }
    }

    public sealed class ImageFolderSequenceReader
    {
        private static readonly HashSet<string> SupportedExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".bmp", ".png", ".jpg", ".jpeg", ".tif", ".tiff"
        };

        private string _signature = string.Empty;
        private List<string> _files = new List<string>();
        private int _nextIndex;

        public FolderImageSelection Next(string folderPath, bool includeSubfolders, bool loop, string sortMode)
        {
            var folder = ResolveFolder(folderPath);
            var files = Directory.EnumerateFiles(folder, "*.*", includeSubfolders ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly)
                .Where(path => SupportedExtensions.Contains(Path.GetExtension(path)))
                .ToList();
            Sort(files, sortMode);
            if (files.Count == 0) throw new InvalidOperationException("图像文件夹中没有支持的图像文件。");

            var signature = folder + "|" + includeSubfolders + "|" + (sortMode ?? string.Empty);
            if (!string.Equals(_signature, signature, StringComparison.OrdinalIgnoreCase) || !_files.SequenceEqual(files, StringComparer.OrdinalIgnoreCase))
            {
                _signature = signature;
                _files = files;
                _nextIndex = 0;
            }

            if (_nextIndex >= _files.Count)
            {
                if (!loop) throw new InvalidOperationException("文件夹图像已全部运行，请点击“重置序列”后再运行。");
                _nextIndex = 0;
            }

            var index = _nextIndex++;
            return new FolderImageSelection { Path = _files[index], Index = index + 1, Total = _files.Count };
        }

        public void Reset()
        {
            _nextIndex = 0;
        }

        private static string ResolveFolder(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) throw new InvalidOperationException("图像文件夹为空。");
            var path = Environment.ExpandEnvironmentVariables(value.Trim().Trim('"'));
            if (!Path.IsPathRooted(path)) path = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, path));
            if (!Directory.Exists(path)) throw new DirectoryNotFoundException("图像文件夹不存在：" + path);
            return path;
        }

        private static void Sort(List<string> files, string sortMode)
        {
            if (string.Equals(sortMode, "NameDescending", StringComparison.OrdinalIgnoreCase))
                files.Sort((a, b) => StringComparer.OrdinalIgnoreCase.Compare(b, a));
            else if (string.Equals(sortMode, "ModifiedAscending", StringComparison.OrdinalIgnoreCase))
                files.Sort((a, b) => File.GetLastWriteTimeUtc(a).CompareTo(File.GetLastWriteTimeUtc(b)));
            else if (string.Equals(sortMode, "ModifiedDescending", StringComparison.OrdinalIgnoreCase))
                files.Sort((a, b) => File.GetLastWriteTimeUtc(b).CompareTo(File.GetLastWriteTimeUtc(a)));
            else
                files.Sort(StringComparer.OrdinalIgnoreCase);
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;

namespace VisionFlowStudio.App
{
    /// <summary>Converts HDVP body entries to editable text and back without splitting statements.</summary>
    public static class HalconScriptBodyCodec
    {
        public static string Read(XElement body)
        {
            ValidateBody(body);
            return string.Join(Environment.NewLine, body.Elements().Select(x => NormalizeNewLines(x.Value)));
        }

        public static void Write(XElement body, string text)
        {
            ValidateBody(body);
            if (string.IsNullOrEmpty(text) && !body.HasElements) return;
            // Parse completely before touching the original body, including on invalid input.
            var entries = Parse(text);
            body.ReplaceNodes(entries);
        }

        private static List<XElement> Parse(string text)
        {
            var result = new List<XElement>();
            var lines = NormalizeNewLines(text ?? string.Empty).Split(new[] { Environment.NewLine }, StringSplitOptions.None);
            for (var i = 0; i < lines.Length; i++)
            {
                var line = lines[i];
                if (IsCommentOrBlank(line))
                {
                    result.Add(new XElement("c", line));
                    continue;
                }

                var startLine = i + 1;
                var statement = new List<string> { line };
                while (HasContinuation(line))
                {
                    if (++i >= lines.Length || IsCommentOrBlank(lines[i]))
                        throw new InvalidDataException("第 " + startLine + " 行的续行语句未完成；请在反斜杠后补齐代码，再保存。");
                    line = lines[i];
                    statement.Add(line);
                }
                result.Add(new XElement("l", string.Join(Environment.NewLine, statement)));
            }
            return result;
        }

        private static bool IsCommentOrBlank(string line)
        {
            return string.IsNullOrWhiteSpace(line) || line.TrimStart().StartsWith("*", StringComparison.Ordinal);
        }

        private static bool HasContinuation(string line)
        {
            return line.TrimEnd().EndsWith("\\", StringComparison.Ordinal);
        }

        private static string NormalizeNewLines(string text)
        {
            return text.Replace("\r\n", "\n").Replace("\r", "\n").Replace("\n", Environment.NewLine);
        }

        private static void ValidateBody(XElement body)
        {
            if (body == null) throw new ArgumentNullException("body");
            // Refuse unfamiliar structure rather than silently discarding HDVP metadata.
            foreach (var node in body.Nodes())
            {
                var whitespace = node as XText;
                if (whitespace != null && string.IsNullOrWhiteSpace(whitespace.Value)) continue;
                var element = node as XElement;
                if (element == null || (element.Name != "l" && element.Name != "c") ||
                    element.HasAttributes || element.Nodes().Any(x => !(x is XText)))
                    throw new InvalidDataException("HDVP 函数体包含暂不支持的结构，请使用 HDevelop 编辑，以免丢失内容。");
            }
        }
    }
}

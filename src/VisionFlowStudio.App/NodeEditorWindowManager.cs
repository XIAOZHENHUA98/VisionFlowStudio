using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Threading;

namespace VisionFlowStudio.App
{
    /// <summary>Return a specialized debug window for the node, or null when unavailable.</summary>
    public delegate Window NodeSpecializedEditorOpener(FlowNodeViewModel node, Window owner);

    /// <summary>
    /// Maintains one non-modal parameter window for each NodeId. A specialized platform/script
    /// editor is an optional secondary action inside that parameter window; it never replaces it.
    /// </summary>
    public sealed class NodeEditorWindowManager
    {
        private readonly Dictionary<string, Window> _windows =
            new Dictionary<string, Window>(StringComparer.OrdinalIgnoreCase);

        public int OpenWindowCount { get { return _windows.Count; } }
        public IEnumerable<string> OpenNodeIds { get { return _windows.Keys.ToArray(); } }

        public Window OpenOrActivate(
            FlowNodeViewModel node,
            Window owner = null,
            NodeSpecializedEditorOpener specializedOpener = null,
            INodeEditValidator validator = null,
            Action<FlowNodeViewModel> applied = null,
            NodeParameterEditorResolver editorResolver = null,
            IEnumerable<NodeParameterEditorAction> quickActions = null,
            NodeDraftParameterChangedHandler draftParameterChanged = null)
        {
            if (node == null) throw new ArgumentNullException("node");
            if (string.IsNullOrWhiteSpace(node.NodeId))
                throw new ArgumentException("节点 ID 不能为空。", "node");

            var dispatcher = ResolveDispatcher(owner);
            if (!dispatcher.CheckAccess())
            {
                return dispatcher.Invoke(new Func<Window>(delegate
                {
                    return OpenOrActivate(node, owner, specializedOpener, validator, applied, editorResolver, quickActions, draftParameterChanged);
                }));
            }

            Window existing;
            if (_windows.TryGetValue(node.NodeId, out existing))
            {
                Activate(existing);
                return existing;
            }

            NodeParameterEditorWindow parameterWindow = null;
            Func<Window> openSpecialized = specializedOpener == null
                ? null
                : new Func<Window>(delegate { return specializedOpener(node, parameterWindow); });
            parameterWindow = new NodeParameterEditorWindow(node, validator, openSpecialized, applied, editorResolver, quickActions, draftParameterChanged);
            var window = parameterWindow;
            Register(node.NodeId, window, owner);
            if (!window.IsVisible) window.Show();
            Activate(window);
            return window;
        }

        public bool TryActivate(string nodeId)
        {
            if (string.IsNullOrWhiteSpace(nodeId)) return false;
            Window window;
            if (!_windows.TryGetValue(nodeId, out window)) return false;
            Activate(window);
            return true;
        }

        public bool IsOpen(string nodeId)
        {
            return !string.IsNullOrWhiteSpace(nodeId) && _windows.ContainsKey(nodeId);
        }

        public bool TryClose(string nodeId)
        {
            if (string.IsNullOrWhiteSpace(nodeId)) return false;
            Window window;
            if (!_windows.TryGetValue(nodeId, out window)) return false;
            window.Close();
            return !_windows.ContainsKey(nodeId);
        }

        public bool TryMergeExternalParameter(string nodeId, string key, string value)
        {
            if (string.IsNullOrWhiteSpace(nodeId) || string.IsNullOrWhiteSpace(key)) return false;
            Window window;
            if (!_windows.TryGetValue(nodeId, out window)) return false;
            var parameterWindow = window as NodeParameterEditorWindow;
            return parameterWindow != null && parameterWindow.MergeExternalParameter(key, value);
        }

        private void Register(string nodeId, Window window, Window owner)
        {
            if (window == null) throw new ArgumentNullException("window");
            if (owner != null && !ReferenceEquals(owner, window) && window.Owner == null && !window.IsVisible)
                window.Owner = owner;
            window.Closed += delegate { Remove(nodeId, window); };
            _windows[nodeId] = window;
        }

        private void Remove(string nodeId, Window closedWindow)
        {
            Window current;
            if (_windows.TryGetValue(nodeId, out current) && ReferenceEquals(current, closedWindow))
                _windows.Remove(nodeId);
        }

        private static void Activate(Window window)
        {
            if (window == null) return;
            if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
            if (!window.IsVisible) window.Show();
            window.Activate();
            window.Focus();
        }

        private static Dispatcher ResolveDispatcher(Window owner)
        {
            if (owner != null) return owner.Dispatcher;
            if (Application.Current != null && Application.Current.Dispatcher != null)
                return Application.Current.Dispatcher;
            return Dispatcher.CurrentDispatcher;
        }
    }
}

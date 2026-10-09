using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using VisionFlowStudio.Core;

namespace VisionFlowStudio.App
{
    public sealed class NodeEditValidationResult
    {
        private NodeEditValidationResult(bool isValid, string message)
        {
            IsValid = isValid;
            Message = message ?? string.Empty;
        }

        public bool IsValid { get; private set; }
        public string Message { get; private set; }
        public static NodeEditValidationResult Success() { return new NodeEditValidationResult(true, string.Empty); }
        public static NodeEditValidationResult Failure(string message) { return new NodeEditValidationResult(false, message); }
    }

    public interface INodeEditValidator
    {
        NodeEditValidationResult Validate(FlowNodeViewModel draftNode);
    }

    public sealed class DefaultNodeEditValidator : INodeEditValidator
    {
        public NodeEditValidationResult Validate(FlowNodeViewModel draftNode)
        {
            if (draftNode == null) return NodeEditValidationResult.Failure("节点编辑副本不存在。");
            if (string.IsNullOrWhiteSpace(draftNode.NodeId)) return NodeEditValidationResult.Failure("节点 ID 不能为空。");
            if (string.IsNullOrWhiteSpace(draftNode.NodeName)) return NodeEditValidationResult.Failure("节点名称不能为空。");
            if (string.IsNullOrWhiteSpace(draftNode.NodeType)) return NodeEditValidationResult.Failure("节点类型不能为空。");
            if (draftNode.TimeoutMs < 0) return NodeEditValidationResult.Failure("超时时间不能小于 0 ms。");
            if (string.IsNullOrWhiteSpace(draftNode.OnError)) return NodeEditValidationResult.Failure("请选择错误处理策略。");
            var duplicate = draftNode.Parameters.Where(x => x != null && !string.IsNullOrWhiteSpace(x.Key))
                .GroupBy(x => x.Key.Trim(), StringComparer.OrdinalIgnoreCase).FirstOrDefault(x => x.Count() > 1);
            return duplicate == null
                ? NodeEditValidationResult.Success()
                : NodeEditValidationResult.Failure("参数名重复：" + duplicate.Key);
        }
    }

    public sealed class NodeEditAppliedEventArgs : EventArgs
    {
        public NodeEditAppliedEventArgs(FlowNodeViewModel sourceNode, FlowNodeConfig appliedConfig)
        {
            SourceNode = sourceNode;
            AppliedConfig = appliedConfig;
        }

        public FlowNodeViewModel SourceNode { get; private set; }
        public FlowNodeConfig AppliedConfig { get; private set; }
    }

    /// <summary>
    /// Isolated editable copy of a node. Only Apply writes values to the source.
    /// </summary>
    public sealed class NodeEditSession : ObservableObject, IDisposable
    {
        private readonly FlowNodeViewModel _sourceNode;
        private readonly FlowNodeConfig _openingSnapshot;
        private readonly INodeEditValidator _validator;
        private readonly HashSet<NodeParameterViewModel> _observedParameters = new HashSet<NodeParameterViewModel>();
        private FlowNodeConfig _committedSnapshot;
        private FlowNodeViewModel _draftNode;
        private bool _isDirty;
        private bool _hasAppliedChanges;
        private bool _disposed;

        public NodeEditSession(FlowNodeViewModel sourceNode, INodeEditValidator validator = null)
        {
            if (sourceNode == null) throw new ArgumentNullException("sourceNode");
            if (string.IsNullOrWhiteSpace(sourceNode.NodeId)) throw new ArgumentException("节点 ID 不能为空。", "sourceNode");
            _sourceNode = sourceNode;
            _validator = validator ?? new DefaultNodeEditValidator();
            _openingSnapshot = CloneConfig(sourceNode.ToConfig());
            _committedSnapshot = CloneConfig(_openingSnapshot);
            ReplaceDraft(new FlowNodeViewModel(CloneConfig(_committedSnapshot)));
        }

        public event EventHandler<NodeEditAppliedEventArgs> Applied;
        public FlowNodeViewModel SourceNode { get { return _sourceNode; } }
        public string NodeId { get { return _sourceNode.NodeId; } }
        public FlowNodeViewModel DraftNode { get { return _draftNode; } }
        public bool IsDirty { get { return _isDirty; } private set { Set(ref _isDirty, value); } }
        public bool HasAppliedChanges { get { return _hasAppliedChanges; } private set { Set(ref _hasAppliedChanges, value); } }
        public FlowNodeConfig OpeningSnapshot { get { return CloneConfig(_openingSnapshot); } }

        public bool Apply(out string error)
        {
            ThrowIfDisposed();
            var validation = _validator.Validate(_draftNode);
            if (validation == null || !validation.IsValid)
            {
                error = validation == null ? "节点参数校验失败。" : validation.Message;
                return false;
            }

            var config = CloneConfig(_draftNode.ToConfig());
            if (!string.Equals(config.NodeId, _sourceNode.NodeId, StringComparison.OrdinalIgnoreCase))
            {
                error = "编辑副本与源节点 ID 不一致，已拒绝写回。";
                return false;
            }

            ApplyConfig(_sourceNode, config);
            _committedSnapshot = CloneConfig(_sourceNode.ToConfig());
            IsDirty = false;
            HasAppliedChanges = !ConfigEquals(_openingSnapshot, _committedSnapshot);
            error = string.Empty;
            var handler = Applied;
            if (handler != null)
                handler(this, new NodeEditAppliedEventArgs(_sourceNode, CloneConfig(_committedSnapshot)));
            return true;
        }

        /// <summary>Discards only unapplied edits and reloads the latest applied values.</summary>
        public void DiscardDraft()
        {
            ThrowIfDisposed();
            ReplaceDraft(new FlowNodeViewModel(CloneConfig(_committedSnapshot)));
        }

        public void ReloadFromSource()
        {
            ThrowIfDisposed();
            _committedSnapshot = CloneConfig(_sourceNode.ToConfig());
            ReplaceDraft(new FlowNodeViewModel(CloneConfig(_committedSnapshot)));
            HasAppliedChanges = !ConfigEquals(_openingSnapshot, _committedSnapshot);
        }

        /// <summary>Restores the opening values in the draft only; Apply performs the write-back.</summary>
        public void RestoreOpeningDraft()
        {
            ThrowIfDisposed();
            ReplaceDraft(new FlowNodeViewModel(CloneConfig(_openingSnapshot)));
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            DetachDraft();
        }

        private void ReplaceDraft(FlowNodeViewModel replacement)
        {
            DetachDraft();
            _draftNode = replacement;
            AttachDraft();
            OnPropertyChanged("DraftNode");
            UpdateDirty();
        }

        private void AttachDraft()
        {
            if (_draftNode == null) return;
            _draftNode.PropertyChanged += DraftNode_PropertyChanged;
            _draftNode.Parameters.CollectionChanged += Parameters_CollectionChanged;
            foreach (var parameter in _draftNode.Parameters) ObserveParameter(parameter);
        }

        private void DetachDraft()
        {
            if (_draftNode != null)
            {
                _draftNode.PropertyChanged -= DraftNode_PropertyChanged;
                _draftNode.Parameters.CollectionChanged -= Parameters_CollectionChanged;
            }
            foreach (var parameter in _observedParameters.ToArray())
                parameter.PropertyChanged -= Parameter_PropertyChanged;
            _observedParameters.Clear();
        }

        private void DraftNode_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            UpdateDirty();
        }

        private void Parameter_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            UpdateDirty();
        }

        private void Parameters_CollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            if (e.OldItems != null)
            {
                foreach (var parameter in e.OldItems.OfType<NodeParameterViewModel>())
                {
                    parameter.PropertyChanged -= Parameter_PropertyChanged;
                    _observedParameters.Remove(parameter);
                }
            }

            if (e.Action == NotifyCollectionChangedAction.Reset)
            {
                foreach (var parameter in _observedParameters.ToArray())
                    parameter.PropertyChanged -= Parameter_PropertyChanged;
                _observedParameters.Clear();
                foreach (var parameter in _draftNode.Parameters) ObserveParameter(parameter);
            }
            else if (e.NewItems != null)
            {
                foreach (var parameter in e.NewItems.OfType<NodeParameterViewModel>()) ObserveParameter(parameter);
            }
            UpdateDirty();
        }

        private void ObserveParameter(NodeParameterViewModel parameter)
        {
            if (parameter == null || !_observedParameters.Add(parameter)) return;
            parameter.PropertyChanged += Parameter_PropertyChanged;
        }

        private void UpdateDirty()
        {
            IsDirty = _draftNode != null && _committedSnapshot != null &&
                !ConfigEquals(_committedSnapshot, _draftNode.ToConfig());
        }

        private void ThrowIfDisposed()
        {
            if (_disposed) throw new ObjectDisposedException(GetType().FullName);
        }

        private static FlowNodeConfig CloneConfig(FlowNodeConfig source)
        {
            if (source == null) return null;
            var clone = new FlowNodeConfig
            {
                NodeId = source.NodeId,
                NodeName = source.NodeName,
                NodeType = source.NodeType,
                Category = source.Category,
                Platform = source.Platform,
                Enabled = source.Enabled,
                TimeoutMs = source.TimeoutMs,
                OnError = source.OnError
            };
            foreach (var parameter in source.Parameters ?? new List<NodeParameter>())
            {
                if (parameter == null) continue;
                clone.Parameters.Add(new NodeParameter { Key = parameter.Key, Value = parameter.Value });
            }
            return clone;
        }

        private static void ApplyConfig(FlowNodeViewModel target, FlowNodeConfig source)
        {
            if (target == null) throw new ArgumentNullException("target");
            if (source == null) throw new ArgumentNullException("source");
            target.NodeName = source.NodeName;
            target.NodeType = source.NodeType;
            target.Category = source.Category;
            target.Platform = source.Platform;
            target.Enabled = source.Enabled;
            target.TimeoutMs = source.TimeoutMs;
            target.OnError = source.OnError;
            target.Parameters.Clear();
            foreach (var parameter in source.Parameters ?? new List<NodeParameter>())
            {
                if (parameter == null) continue;
                target.SetParameter(parameter.Key, parameter.Value);
            }
        }

        private static bool ConfigEquals(FlowNodeConfig left, FlowNodeConfig right)
        {
            if (ReferenceEquals(left, right)) return true;
            if (left == null || right == null) return false;
            if (!string.Equals(left.NodeId, right.NodeId, StringComparison.OrdinalIgnoreCase) ||
                !TextEquals(left.NodeName, right.NodeName) || !TextEquals(left.NodeType, right.NodeType) ||
                !TextEquals(left.Category, right.Category) || !TextEquals(left.Platform, right.Platform) ||
                left.Enabled != right.Enabled || left.TimeoutMs != right.TimeoutMs ||
                !TextEquals(left.OnError, right.OnError)) return false;

            var leftParameters = left.Parameters ?? new List<NodeParameter>();
            var rightParameters = right.Parameters ?? new List<NodeParameter>();
            if (leftParameters.Count != rightParameters.Count) return false;
            for (var i = 0; i < leftParameters.Count; i++)
            {
                var leftParameter = leftParameters[i];
                var rightParameter = rightParameters[i];
                if (leftParameter == null || rightParameter == null)
                {
                    if (!ReferenceEquals(leftParameter, rightParameter)) return false;
                    continue;
                }
                if (!TextEquals(leftParameter.Key, rightParameter.Key) ||
                    !TextEquals(leftParameter.Value, rightParameter.Value)) return false;
            }
            return true;
        }

        private static bool TextEquals(string left, string right)
        {
            return string.Equals(left ?? string.Empty, right ?? string.Empty, StringComparison.Ordinal);
        }
    }
}

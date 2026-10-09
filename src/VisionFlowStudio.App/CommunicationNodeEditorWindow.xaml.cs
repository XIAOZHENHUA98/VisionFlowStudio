using System;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Input;

namespace VisionFlowStudio.App
{
    /// <summary>
    /// Detached replacement for the former fixed-right communication tab. It deliberately
    /// binds to the live flow model because trigger extraction and recipe switching belong
    /// to the active flow rather than to a single flat node-parameter row.
    /// </summary>
    public partial class CommunicationNodeEditorWindow : Window
    {
        private readonly MainViewModel _viewModel;
        private readonly FlowNodeViewModel _node;
        private readonly string _stationName;
        private readonly string _recipeName;
        private readonly string _flowName;
        private bool _contextLost;

        public CommunicationNodeEditorWindow(MainViewModel viewModel, FlowNodeViewModel node)
        {
            if (viewModel == null) throw new ArgumentNullException("viewModel");
            if (node == null) throw new ArgumentNullException("node");
            _viewModel = viewModel;
            _node = node;
            _viewModel.PrepareNodeEditor(_node);
            _stationName = _viewModel.StationName;
            _recipeName = _viewModel.RecipeName;
            _flowName = _viewModel.FlowName;
            InitializeComponent();
            DataContext = _viewModel;
            Title = "通讯高级配置 - " + (_node.NodeName ?? _node.NodeId);
            _viewModel.PropertyChanged += ViewModel_PropertyChanged;
            Closed += Window_Closed;
        }

        private void AddWrite_Click(object sender, RoutedEventArgs e)
        {
            if (!EnsureTargetIsActive()) return;
            _viewModel.AddCommunicationWrite();
        }

        private void RemoveWrite_Click(object sender, RoutedEventArgs e)
        {
            if (!EnsureTargetIsActive()) return;
            _viewModel.RemoveSelectedCommunicationWrite();
        }

        private void AddTriggerField_Click(object sender, RoutedEventArgs e)
        {
            if (!EnsureTargetIsActive()) return;
            _viewModel.AddCommunicationTriggerField();
        }

        private void RemoveTriggerField_Click(object sender, RoutedEventArgs e)
        {
            if (!EnsureTargetIsActive()) return;
            _viewModel.RemoveSelectedCommunicationTriggerField();
        }

        private void ManageChannels_Click(object sender, RoutedEventArgs e)
        {
            if (!EnsureTargetIsActive()) return;
            new CommunicationManagerWindow(_viewModel) { Owner = this }.ShowDialog();
            EnsureTargetIsActive();
        }

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void RunSelected_Click(object sender, RoutedEventArgs e)
        {
            RunAfterClose(_viewModel.RunSelectedCommand, true);
        }

        private void RunAll_Click(object sender, RoutedEventArgs e)
        {
            RunAfterClose(_viewModel.RunAllCommand, false);
        }

        private void RunContinuous_Click(object sender, RoutedEventArgs e)
        {
            RunAfterClose(_viewModel.RunContinuousCommand, false);
        }

        private void RunCommunicationTrigger_Click(object sender, RoutedEventArgs e)
        {
            RunAfterClose(_viewModel.RunCommunicationTriggerCommand, false);
        }

        private void RunAfterClose(ICommand command, bool selectNode)
        {
            if (command == null || !EnsureTargetIsActive()) return;
            _viewModel.CommitProjectStructure();
            if (selectNode) _viewModel.PrepareNodeEditor(_node);
            Close();
            Dispatcher.BeginInvoke(new Action(delegate
            {
                if (selectNode) _viewModel.PrepareNodeEditor(_node);
                if (command.CanExecute(null)) command.Execute(null);
            }));
        }

        private bool EnsureTargetIsActive()
        {
            var sameFlow = string.Equals(_stationName, _viewModel.StationName, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(_recipeName, _viewModel.RecipeName, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(_flowName, _viewModel.FlowName, StringComparison.OrdinalIgnoreCase);
            var nodeExists = sameFlow && _viewModel.FlowSteps.Any(x => ReferenceEquals(x, _node) ||
                string.Equals(x.NodeId, _node.NodeId, StringComparison.OrdinalIgnoreCase));
            if (nodeExists)
            {
                _viewModel.PrepareNodeEditor(_node);
                return true;
            }
            _contextLost = true;
            MessageBox.Show(this, "当前工站、型号或流程已经切换。为避免把通讯配置写入错误流程，本窗口将关闭。",
                "通讯配置上下文已变化", MessageBoxButton.OK, MessageBoxImage.Information);
            Close();
            return false;
        }

        private void ViewModel_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName != "StationName" && e.PropertyName != "RecipeName" &&
                e.PropertyName != "FlowName" && e.PropertyName != "SelectedNode") return;
            var stillActive = string.Equals(_stationName, _viewModel.StationName, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(_recipeName, _viewModel.RecipeName, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(_flowName, _viewModel.FlowName, StringComparison.OrdinalIgnoreCase) &&
                ReferenceEquals(_viewModel.SelectedNode, _node);
            if (stillActive) return;
            _contextLost = true;
            Dispatcher.BeginInvoke(new Action(delegate { if (IsVisible) Close(); }));
        }

        private void Window_Closed(object sender, EventArgs e)
        {
            _viewModel.PropertyChanged -= ViewModel_PropertyChanged;
            if (!_contextLost) _viewModel.CommitProjectStructure();
        }
    }
}

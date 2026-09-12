using Microsoft.Win32;
using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace VisionFlowStudio.App
{
    public partial class SystemSettingsWindow : Window
    {
        private readonly ApplicationSettings _settings;

        public SystemSettingsWindow(ApplicationSettings settings)
        {
            InitializeComponent();
            _settings = settings ?? new ApplicationSettings();
            StartWithWindowsCheck.IsChecked = _settings.StartWithWindows;
            StartMaximizedCheck.IsChecked = _settings.StartMaximized;
            AutoLoadProjectCheck.IsChecked = _settings.AutoLoadProject;
            ProjectPathBox.Text = _settings.AutoLoadProjectPath ?? string.Empty;
            ProjectPasswordBox.Password = _settings.GetProjectPassword();
            AutoEnterProductionCheck.IsChecked = _settings.AutoEnterProductionAfterProjectLoad;
            AutoStartCommunicationTriggerCheck.IsChecked = _settings.AutoStartCommunicationTriggerAfterProjectLoad;
            AutoSaveProjectCheck.IsChecked = _settings.AutoSaveProject;
            AutoSaveIntervalBox.Text = Math.Max(1, _settings.AutoSaveIntervalMinutes).ToString();
            LanguageCombo.SelectedValue = string.Equals(_settings.Language, "en-US", StringComparison.OrdinalIgnoreCase) ? "en-US" : "zh-CN";
            EnableRuntimeAccessCheck.IsChecked = _settings.RuntimeAccessControlEnabled;
            EngineerPasswordStateText.Text = _settings.HasRuntimePassword(RuntimeAccessRole.Engineer) ? "已设置；留空保持原密码。" : "尚未设置。";
            AdministratorPasswordStateText.Text = _settings.HasRuntimePassword(RuntimeAccessRole.Administrator) ? "已设置；留空保持原密码。" : "尚未设置。";
            UpdateAutoLoadPanel();
            UpdateAutoSavePanel();
            ShowSettingsPage(false);
        }

        private void BrowseProject_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog { Filter = LocalizationService.IsEnglish ? "Encrypted Vision Project (*.vfsproj)|*.vfsproj|All Files (*.*)|*.*" : "加密视觉方案 (*.vfsproj)|*.vfsproj|所有文件 (*.*)|*.*", CheckFileExists = true };
            if (dialog.ShowDialog(this) == true) ProjectPathBox.Text = dialog.FileName;
        }

        private void SoftwareSettingsNav_Click(object sender, RoutedEventArgs e) { ShowSettingsPage(false); }
        private void PermissionSettingsNav_Click(object sender, RoutedEventArgs e) { ShowSettingsPage(true); }

        private void ShowSettingsPage(bool permissions)
        {
            SoftwareSettingsPanel.Visibility = permissions ? Visibility.Collapsed : Visibility.Visible;
            PermissionSettingsPanel.Visibility = permissions ? Visibility.Visible : Visibility.Collapsed;
            SetNavState(SoftwareSettingsNavButton, !permissions);
            SetNavState(PermissionSettingsNavButton, permissions);
        }

        private static void SetNavState(Button button, bool selected)
        {
            button.Background = selected ? Brushes.White : Brushes.Transparent;
            button.BorderBrush = selected ? new SolidColorBrush(Color.FromRgb(14, 165, 233)) : Brushes.Transparent;
            button.Foreground = selected ? new SolidColorBrush(Color.FromRgb(23, 58, 94)) : new SolidColorBrush(Color.FromRgb(82, 109, 130));
            button.FontWeight = selected ? FontWeights.SemiBold : FontWeights.Normal;
        }

        private void AutoLoadProject_Changed(object sender, RoutedEventArgs e) { UpdateAutoLoadPanel(); }
        private void AutoSaveProject_Changed(object sender, RoutedEventArgs e) { UpdateAutoSavePanel(); }

        private void UpdateAutoLoadPanel()
        {
            if (AutoLoadPanel == null || AutoLoadProjectCheck == null) return;
            AutoLoadPanel.IsEnabled = AutoLoadProjectCheck.IsChecked == true;
            AutoLoadPanel.Opacity = AutoLoadPanel.IsEnabled ? 1.0 : 0.55;
        }

        private void UpdateAutoSavePanel()
        {
            if (AutoSavePanel == null || AutoSaveProjectCheck == null) return;
            AutoSavePanel.IsEnabled = AutoSaveProjectCheck.IsChecked == true;
            AutoSavePanel.Opacity = AutoSavePanel.IsEnabled ? 1.0 : 0.55;
        }

        private void Ok_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var autoLoad = AutoLoadProjectCheck.IsChecked == true;
                var path = (ProjectPathBox.Text ?? string.Empty).Trim();
                var password = ProjectPasswordBox.Password ?? string.Empty;
                var autoSave = AutoSaveProjectCheck.IsChecked == true;
                int autoSaveInterval;
                if (!int.TryParse((AutoSaveIntervalBox.Text ?? string.Empty).Trim(), out autoSaveInterval) || autoSaveInterval < 1 || autoSaveInterval > 1440)
                    throw new InvalidOperationException("自动保存时间间隔必须是 1 到 1440 分钟之间的整数。");
                if (autoLoad)
                {
                    if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) throw new InvalidOperationException("请选择存在的加密视觉方案。");
                    if (string.IsNullOrEmpty(password)) throw new InvalidOperationException("自动加载加密方案时必须填写方案密码。");
                    ProjectDataStore.Load(path, password);
                }

                var engineerPassword = EngineerPasswordBox.Password ?? string.Empty;
                var engineerConfirm = EngineerPasswordConfirmBox.Password ?? string.Empty;
                var administratorPassword = AdministratorPasswordBox.Password ?? string.Empty;
                var administratorConfirm = AdministratorPasswordConfirmBox.Password ?? string.Empty;
                ValidateNewPassword("工程师", engineerPassword, engineerConfirm);
                ValidateNewPassword("管理员", administratorPassword, administratorConfirm);
                if (!string.IsNullOrEmpty(engineerPassword)) _settings.SetRuntimePassword(RuntimeAccessRole.Engineer, engineerPassword);
                if (!string.IsNullOrEmpty(administratorPassword)) _settings.SetRuntimePassword(RuntimeAccessRole.Administrator, administratorPassword);
                var enableAccess = EnableRuntimeAccessCheck.IsChecked == true;
                if (enableAccess && !_settings.HasRuntimePassword(RuntimeAccessRole.Administrator))
                    throw new InvalidOperationException("启用生产权限管理前必须设置管理员密码，以免无法返回编辑器或修改权限设置。");

                _settings.StartWithWindows = StartWithWindowsCheck.IsChecked == true;
                _settings.StartMaximized = StartMaximizedCheck.IsChecked == true;
                _settings.AutoLoadProject = autoLoad;
                _settings.AutoLoadProjectPath = path;
                _settings.AutoEnterProductionAfterProjectLoad = AutoEnterProductionCheck.IsChecked == true;
                _settings.AutoStartCommunicationTriggerAfterProjectLoad = AutoStartCommunicationTriggerCheck.IsChecked == true;
                _settings.AutoSaveProject = autoSave;
                _settings.AutoSaveIntervalMinutes = autoSaveInterval;
                _settings.Language = LanguageCombo.SelectedValue as string ?? "zh-CN";
                _settings.RuntimeAccessControlEnabled = enableAccess;
                _settings.SetProjectPassword(password);
                ApplicationSettingsStore.Save(_settings);
                LocalizationService.SetLanguage(_settings.Language);
                DialogResult = true;
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, LocalizationService.T("保存系统设置失败"), MessageBoxButton.OK, MessageBoxImage.Error); }
        }

        private static void ValidateNewPassword(string roleName, string password, string confirmation)
        {
            if (string.IsNullOrEmpty(password) && string.IsNullOrEmpty(confirmation)) return;
            if (!string.Equals(password, confirmation, StringComparison.Ordinal))
                throw new InvalidOperationException(roleName + "密码与确认密码不一致。");
            if (password.Length < 6)
                throw new InvalidOperationException(roleName + "密码至少需要 6 个字符。");
        }
    }
}

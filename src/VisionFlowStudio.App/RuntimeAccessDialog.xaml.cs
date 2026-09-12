using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Input;

namespace VisionFlowStudio.App
{
    public partial class RuntimeAccessDialog : Window
    {
        private readonly ApplicationSettings _settings;

        private RuntimeAccessDialog(ApplicationSettings settings, RuntimeAccessRole minimumRole, string reason)
        {
            InitializeComponent();
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            ReasonText.Text = string.IsNullOrWhiteSpace(reason) ? "此操作需要更高权限，请验证身份。" : reason;
            var roles = new List<RoleOption>();
            if (minimumRole <= RuntimeAccessRole.Engineer && settings.HasRuntimePassword(RuntimeAccessRole.Engineer))
                roles.Add(new RoleOption(RuntimeAccessRole.Engineer, "工程师"));
            if (settings.HasRuntimePassword(RuntimeAccessRole.Administrator))
                roles.Add(new RoleOption(RuntimeAccessRole.Administrator, "管理员"));
            RoleCombo.ItemsSource = roles;
            RoleCombo.SelectedIndex = roles.Count > 0 ? 0 : -1;
            Loaded += delegate { PasswordInput.Focus(); };
        }

        public RuntimeAccessRole GrantedRole { get; private set; } = RuntimeAccessRole.Operator;

        public static bool Authenticate(Window owner, ApplicationSettings settings, RuntimeAccessRole minimumRole, string reason, out RuntimeAccessRole grantedRole)
        {
            grantedRole = RuntimeAccessRole.Operator;
            if (settings == null || !settings.RuntimeAccessControlEnabled) return true;
            var dialog = new RuntimeAccessDialog(settings, minimumRole, reason) { Owner = owner };
            if (dialog.RoleCombo.Items.Count == 0)
            {
                MessageBox.Show(owner, "尚未配置可用的权限密码，请先在系统设置中完成权限配置。", "权限配置缺失", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }
            if (dialog.ShowDialog() != true) return false;
            grantedRole = dialog.GrantedRole;
            return true;
        }

        private void Authenticate_Click(object sender, RoutedEventArgs e)
        {
            var selected = RoleCombo.SelectedItem as RoleOption;
            if (selected == null) { ErrorText.Text = "请选择验证身份。"; return; }
            if (!_settings.VerifyRuntimePassword(selected.Role, PasswordInput.Password))
            {
                ErrorText.Text = "密码错误，请重新输入。";
                PasswordInput.Clear();
                PasswordInput.Focus();
                return;
            }
            GrantedRole = selected.Role;
            DialogResult = true;
        }

        private void PasswordInput_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Enter) return;
            Authenticate_Click(sender, e);
            e.Handled = true;
        }

        private sealed class RoleOption
        {
            public RoleOption(RuntimeAccessRole role, string displayName) { Role = role; DisplayName = displayName; }
            public RuntimeAccessRole Role { get; private set; }
            public string DisplayName { get; private set; }
        }
    }
}
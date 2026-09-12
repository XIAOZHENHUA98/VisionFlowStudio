using System.Windows;
using System.Windows.Input;

namespace VisionFlowStudio.App
{
    public enum IndustrialDialogResult
    {
        Primary,
        Secondary,
        Cancel
    }

    public partial class IndustrialConfirmDialog : Window
    {
        private IndustrialDialogResult _result = IndustrialDialogResult.Cancel;

        private IndustrialConfirmDialog()
        {
            InitializeComponent();
            Loaded += delegate { CancelButton.Focus(); };
        }

        public static IndustrialDialogResult ShowDeleteNode(Window owner, string nodeName)
        {
            var english = LocalizationService.IsEnglish;
            var dialog = Create(owner,
                english ? "Confirm Node Deletion" : "节点删除确认",
                english ? "WORKFLOW SAFETY" : "流程安全确认",
                english ? "Delete workflow node" : "删除流程节点",
                english
                    ? "The node \"" + (nodeName ?? string.Empty) + "\" will be removed from the current flow."
                    : "确认删除节点“" + (nodeName ?? string.Empty) + "”吗？",
                english
                    ? "This changes the flow immediately. You can undo the deletion with Ctrl+Z before saving."
                    : "删除后可使用 Ctrl+Z 撤回。",
                english ? "Delete Node" : "删除节点",
                string.Empty,
                english ? "Cancel" : "取消",
                true);
            dialog.SecondaryButton.Visibility = Visibility.Collapsed;
            dialog.ShowDialog();
            return dialog._result;
        }

        public static IndustrialDialogResult ShowExit(Window owner)
        {
            var english = LocalizationService.IsEnglish;
            var dialog = Create(owner,
                english ? "Exit VisionFlow Studio" : "退出 VisionFlow Studio",
                english ? "PROJECT SAFETY" : "项目安全确认",
                english ? "Save the current project before exiting?" : "保存当前项目后退出？",
                english
                    ? "Choose how to close the editor. Unsaved flow, parameter and runtime UI changes may be lost."
                    : "未保存的流程、参数和运行界面修改可能会丢失。",
                english
                    ? "Save & Exit: write the project, then close\nExit Without Saving: discard unsaved changes\nCancel: return to the editor"
                    : "保存并退出：写入当前项目后关闭\n不保存退出：放弃本次未保存修改\n取消：返回流程编辑器",
                english ? "Save & Exit" : "保存并退出",
                english ? "Exit Without Saving" : "不保存退出",
                english ? "Cancel" : "取消",
                false);
            dialog.ShowDialog();
            return dialog._result;
        }

        private static IndustrialConfirmDialog Create(Window owner, string title, string eyebrow, string heading,
            string message, string detail, string primaryText, string secondaryText, string cancelText, bool danger)
        {
            var dialog = new IndustrialConfirmDialog
            {
                Owner = owner,
                Height = danger ? 310 : 330,
                Title = title
            };
            dialog.TitleText.Text = title;
            dialog.EyebrowText.Text = eyebrow;
            dialog.HeadingText.Text = heading;
            dialog.MessageText.Text = message;
            dialog.DetailText.Text = detail;
            dialog.PrimaryButton.Content = primaryText;
            dialog.SecondaryButton.Content = secondaryText;
            dialog.CancelButton.Content = cancelText;
            if (danger)
                dialog.PrimaryButton.Style = (Style)dialog.FindResource("DangerDialogButton");
            return dialog;
        }


        private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState == MouseButtonState.Pressed) DragMove();
        }

        private void PrimaryButton_Click(object sender, RoutedEventArgs e)
        {
            _result = IndustrialDialogResult.Primary;
            DialogResult = true;
        }

        private void SecondaryButton_Click(object sender, RoutedEventArgs e)
        {
            _result = IndustrialDialogResult.Secondary;
            DialogResult = false;
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            _result = IndustrialDialogResult.Cancel;
            DialogResult = false;
        }
    }
}
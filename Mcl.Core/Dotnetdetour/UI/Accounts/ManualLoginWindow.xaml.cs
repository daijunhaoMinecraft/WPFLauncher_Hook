using System.Windows;
using Mcl.Core.Dotnetdetour.Features.Authentication.Core;
using Mcl.Core.Dotnetdetour.Features.Authentication.Providers;

namespace Mcl.Core.Dotnetdetour.UI.Forms
{
    public partial class ManualLoginWindow : Window
    {
        public AccountInfo GeneratedAccount { get; private set; }

        public ManualLoginWindow()
        {
            InitializeComponent();
            // 初始选中项的 SelectionChanged 可能早于控件创建，这里再同步一次默认状态。
            OnTypeChanged(null, null);
        }

        private void OnTypeChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            // ComboBox 的初始选中项在 XAML 解析时就会触发本事件，
            // 此时后面创建的控件仍为 null；LoginButton 最后创建，可作为就绪标志。
            if (LoginButton == null || Input1 == null) return;
            Input1.Text = "";
            Input2Pass.Password = "";
            Input2Visible.Text = "";

            int idx = TypeCombo.SelectedIndex;
            bool qrMode = idx == 4;

            QrPanel.Visibility = qrMode ? Visibility.Visible : Visibility.Collapsed;
            LoginButton.Visibility = qrMode ? Visibility.Collapsed : Visibility.Visible;
            Label1.Visibility = Input1.Visibility = qrMode ? Visibility.Collapsed : Visibility.Visible;
            Label2.Visibility = qrMode ? Visibility.Collapsed : Visibility.Visible;
            Input2Container.Visibility = qrMode ? Visibility.Collapsed : Visibility.Visible;

            if (qrMode)
            {
                QrStatusText.Text = string.Empty;
                return;
            }

            if (idx == 0) // Cookie
            {
                Label1.Content = "Cookie 数据:";
                Label2.Visibility = Input2Container.Visibility = Visibility.Collapsed;
            }
            else if (idx == 1 || idx == 3) // 4399 或 邮箱
            {
                Label1.Content = idx == 3 ? "邮箱账号:" : "用户名:";
                Label2.Visibility = Input2Container.Visibility = Visibility.Visible;
                Label2.Content = "密码:";
            }
            else // Phone
            {
                Label1.Content = "手机号:";
                Label2.Visibility = Input2Container.Visibility = Visibility.Collapsed;
            }
        }

        private void OnShowPassChanged(object sender, RoutedEventArgs e)
        {
            if (ShowPassCheck.IsChecked == true)
            {
                Input2Visible.Text = Input2Pass.Password;
                Input2Visible.Visibility = Visibility.Visible;
                Input2Pass.Visibility = Visibility.Collapsed;
            }
            else
            {
                Input2Pass.Password = Input2Visible.Text;
                Input2Pass.Visibility = Visibility.Visible;
                Input2Visible.Visibility = Visibility.Collapsed;
            }
        }

        private void OnLoginClick(object sender, RoutedEventArgs e)
        {
            int idx = TypeCombo.SelectedIndex;
            if (idx == 4)
            {
                // 扫码模式的“登录”按钮被隐藏，这里只兜底键盘回车。
                OnQrLoginClick(sender, e);
                return;
            }

            GeneratedAccount = new AccountInfo { Name = "临时手动账号" };

            if (ShowPassCheck.IsChecked == true) Input2Pass.Password = Input2Visible.Text;

            if (idx == 0)
            {
                if (string.IsNullOrWhiteSpace(Input1.Text)) return;
                if (!CookieValidator.ValidateSauth(Input1.Text, out string err))
                {
                    MessageBox.Show(err, "Cookie 格式错误", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                GeneratedAccount.Type = AccountType.Cookie;
                GeneratedAccount.CookieData = Input1.Text;
            }
            else if (idx == 1 || idx == 3)
            {
                if (string.IsNullOrWhiteSpace(Input1.Text) || string.IsNullOrWhiteSpace(Input2Pass.Password)) return;
                GeneratedAccount.Type = idx == 3 ? AccountType.Email : AccountType._4399;
                GeneratedAccount.Username = Input1.Text;
                GeneratedAccount.Password = Input2Pass.Password;
            }
            else
            {
                if (string.IsNullOrWhiteSpace(Input1.Text)) return;
                GeneratedAccount.Type = AccountType.Phone;
                GeneratedAccount.PhoneNumber = Input1.Text;
            }

            DialogResult = true;
        }

        private void OnQrLoginClick(object sender, RoutedEventArgs e)
        {
            var dialog = new QrLoginWindow { Owner = this };
            if (dialog.ShowDialog() != true || string.IsNullOrWhiteSpace(dialog.SauthJson))
            {
                QrStatusText.Text = "已取消扫码登录，可重新尝试。";
                return;
            }

            var displayName = string.IsNullOrWhiteSpace(dialog.DisplayName) ? null : dialog.DisplayName.Trim();
            GeneratedAccount = new AccountInfo
            {
                Name = displayName ?? "扫码登录账号",
                Type = AccountType.QrCode,
                CookieData = dialog.SauthJson,
                Username = displayName,
                Notes = "网易大神扫码登录（一次性）"
            };
            QrStatusText.Text = displayName == null ? "扫码登录成功。" : "已扫码登录：" + displayName;
            DialogResult = true;
        }

        private void OnCancelClick(object sender, RoutedEventArgs e) => DialogResult = false;
    }
}

using System.Windows;
using Mcl.Core.Dotnetdetour.Features.Authentication.Core;
using Mcl.Core.Dotnetdetour.Features.Authentication.Providers;

namespace Mcl.Core.Dotnetdetour.UI.Forms
{
    public partial class AccountEditorWindow : Window
    {
        private string _qrSauth;
        private string _qrDisplayName;

        public AccountInfo Account { get; private set; }
        public string OriginalName { get; private set; }
        public bool IsEditMode { get; private set; }

        public AccountEditorWindow(AccountInfo account = null)
        {
            InitializeComponent();
            
            IsEditMode = account != null;
            if (IsEditMode)
            {
                OriginalName = account.Name;
                Account = account.Clone();
                TitleText.Text = "编辑账号";
                Title = "编辑账号";

                if (account.Type == AccountType.QrCode)
                {
                    _qrSauth = account.CookieData;
                    _qrDisplayName = account.Username;
                }
            }
            else
            {
                Account = new AccountInfo { Type = AccountType.Cookie };
            }

            BindData();
        }

        private void OnTypeChanged(object sender, RoutedEventArgs e)
        {
            if (PanelCookie == null || PanelQr == null) return; // 防止初始化时报错
            
            PanelCookie.Visibility = Visibility.Collapsed;
            PanelUserPass.Visibility = Visibility.Collapsed;
            PanelPhone.Visibility = Visibility.Collapsed;
            PanelQr.Visibility = Visibility.Collapsed;

            if (RbCookie.IsChecked == true)
            {
                PanelCookie.Visibility = Visibility.Visible;
            }
            else if (Rb4399.IsChecked == true || RbEmail.IsChecked == true)
            {
                UserLabel.Text = RbEmail.IsChecked == true ? "邮箱账号:" : "用户名:";
                PanelUserPass.Visibility = Visibility.Visible;
            }
            else if (RbPhone.IsChecked == true)
            {
                PanelPhone.Visibility = Visibility.Visible;
            }
            else if (RbQr.IsChecked == true)
            {
                PanelQr.Visibility = Visibility.Visible;
                UpdateQrStatus();
            }
        }

        private void BindData()
        {
            NameInput.Text = Account.Name;
            NotesInput.Text = Account.Notes;

            if (Account.Type == AccountType.Cookie) { RbCookie.IsChecked = true; CookieInput.Text = Account.CookieData; }
            if (Account.Type == AccountType._4399) { Rb4399.IsChecked = true; UserInput.Text = Account.Username; PassInput.Password = Account.Password; }
            if (Account.Type == AccountType.Email) { RbEmail.IsChecked = true; UserInput.Text = Account.Username; PassInput.Password = Account.Password; }
            if (Account.Type == AccountType.Phone) { RbPhone.IsChecked = true; PhoneInput.Text = Account.PhoneNumber; }
            if (Account.Type == AccountType.QrCode) { RbQr.IsChecked = true; }
        }

        private void OnQrLoginClick(object sender, RoutedEventArgs e)
        {
            var dialog = new QrLoginWindow { Owner = this };
            if (dialog.ShowDialog() != true || string.IsNullOrWhiteSpace(dialog.SauthJson))
            {
                QrStatusText.Text = "已取消扫码登录，可重新尝试。";
                return;
            }

            _qrSauth = dialog.SauthJson;
            _qrDisplayName = string.IsNullOrWhiteSpace(dialog.DisplayName) ? null : dialog.DisplayName.Trim();

            // 扫码拿到账号名后只在名称为空时预填，避免覆盖用户输入。
            if (string.IsNullOrWhiteSpace(NameInput.Text))
            {
                var baseName = _qrDisplayName ?? "扫码登录账号";
                NameInput.Text = AccountManager.GetAvailableName(baseName, IsEditMode ? OriginalName : null);
            }

            UpdateQrStatus();
        }

        private void UpdateQrStatus()
        {
            if (string.IsNullOrWhiteSpace(_qrSauth))
            {
                QrStatusText.Text = "尚未扫码登录。";
                return;
            }

            QrStatusText.Text = string.IsNullOrWhiteSpace(_qrDisplayName)
                ? "已获取扫码凭据，保存后即可使用。"
                : "已扫码登录：" + _qrDisplayName;
        }

        private void OnShowPassChanged(object sender, RoutedEventArgs e)
        {
            if (ShowPassCheck.IsChecked == true)
            {
                PassInputVisible.Text = PassInput.Password;
                PassInputVisible.Visibility = Visibility.Visible;
                PassInput.Visibility = Visibility.Collapsed;
            }
            else
            {
                PassInput.Password = PassInputVisible.Text;
                PassInput.Visibility = Visibility.Visible;
                PassInputVisible.Visibility = Visibility.Collapsed;
            }
        }

        private void OnSaveClick(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(NameInput.Text)) return;

            Account.Name = NameInput.Text.Trim();
            Account.Notes = NotesInput.Text.Trim();

            // 如果处于显示密码状态，需要将 TextBox 的值同步回 PasswordBox
            if (ShowPassCheck.IsChecked == true) PassInput.Password = PassInputVisible.Text;

            if (RbCookie.IsChecked == true)
            {
                if (!CookieValidator.ValidateSauth(CookieInput.Text.Trim(), out string err))
                {
                    MessageBox.Show(err, "Cookie 格式错误", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                Account.Type = AccountType.Cookie;
                Account.CookieData = CookieInput.Text.Trim();
            }
            else if (Rb4399.IsChecked == true || RbEmail.IsChecked == true)
            {
                Account.Type = RbEmail.IsChecked == true ? AccountType.Email : AccountType._4399;
                Account.Username = UserInput.Text.Trim();
                Account.Password = PassInput.Password.Trim();
            }
            else if (RbQr.IsChecked == true)
            {
                if (string.IsNullOrWhiteSpace(_qrSauth))
                {
                    MessageBox.Show("请先完成扫码登录。", "扫码登录", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                if (!CookieValidator.ValidateSauth(_qrSauth, out string qrError))
                {
                    MessageBox.Show(qrError, "扫码凭据格式错误", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                Account.Type = AccountType.QrCode;
                Account.CookieData = _qrSauth;
                Account.Username = _qrDisplayName ?? string.Empty;
            }
            else
            {
                Account.Type = AccountType.Phone;
                Account.PhoneNumber = PhoneInput.Text.Trim();
            }

            DialogResult = true;
        }

        private void OnCancelClick(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
        }
    }
}
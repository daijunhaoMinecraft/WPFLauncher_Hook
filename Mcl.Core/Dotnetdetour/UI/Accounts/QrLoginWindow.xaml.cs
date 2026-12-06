using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media.Imaging;
using Mcl.Core.Dotnetdetour.Features.Authentication.Providers;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Mcl.Core.Dotnetdetour.UI.Forms;

public partial class QrLoginWindow : Window
{
    private CancellationTokenSource _cancellation;
    private bool _closing;

    public QrLoginWindow()
    {
        InitializeComponent();
        StartLogin();
    }

    public string SauthJson { get; private set; }

    /// <summary>扫码账号的昵称或登录名，仅用于界面预填账号名称。</summary>
    public string DisplayName { get; private set; }

    private void StartLogin()
    {
        _cancellation?.Cancel();
        _cancellation = new CancellationTokenSource();
        QrImage.Source = null;
        LoadingText.Visibility = Visibility.Visible;
        RefreshButton.IsEnabled = false;
        StatusText.Text = "正在获取登录二维码...";
        _ = RunLoginAsync(_cancellation.Token);
    }

    private async Task RunLoginAsync(CancellationToken cancellationToken)
    {
        try
        {
            var session = await Task.Run(MpayLogin.CreateQrLogin, cancellationToken).ConfigureAwait(true);
            var image = await Task.Run(() => MpayLogin.GetQrLoginImage(session.Uuid), cancellationToken).ConfigureAwait(true);
            cancellationToken.ThrowIfCancellationRequested();

            QrImage.Source = CreateBitmap(image);
            LoadingText.Visibility = Visibility.Collapsed;
            RefreshButton.IsEnabled = true;
            StatusText.Text = "请使用网易大神 App 扫描二维码";

            int status = 0;
            var deadline = DateTime.UtcNow.AddMinutes(2);
            while (!cancellationToken.IsCancellationRequested && DateTime.UtcNow < deadline)
            {
                await Task.Delay(TimeSpan.FromSeconds(session.QueryIntervalSeconds), cancellationToken);
                var query = await Task.Run(() => MpayLogin.QueryQrLogin(session.Uuid, status), cancellationToken)
                    .ConfigureAwait(true);
                cancellationToken.ThrowIfCancellationRequested();

                if (query.Status == 0)
                {
                    StatusText.Text = "请使用网易大神 App 扫描二维码";
                }
                else if (query.Status == 1)
                {
                    StatusText.Text = "已扫描，请在手机上确认登录";
                }
                else if (query.Status == 2)
                {
                    StatusText.Text = "已确认，正在创建登录票据并换取账号凭据...";
                    var sauth = await Task.Run(() => MpayLogin.ExchangeQrLogin(query.Code), cancellationToken)
                        .ConfigureAwait(true);
                    // 关闭窗口或刷新会取消，此时不能再给已关闭的对话框设置结果。
                    cancellationToken.ThrowIfCancellationRequested();
                    if (string.IsNullOrWhiteSpace(sauth))
                    {
                        StatusText.Text = "登录失败，请刷新二维码。";
                        return;
                    }

                    SauthJson = sauth;
                    DisplayName = ParseDisplayName(sauth);
                    DialogResult = true;
                    return;
                }
                else
                {
                    StatusText.Text = "二维码已失效，请刷新。";
                    return;
                }

                status = query.Status;
            }

            if (!cancellationToken.IsCancellationRequested)
                StatusText.Text = "二维码已过期，请刷新。";
        }
        catch (OperationCanceledException)
        {
            // Refresh or closing the window cancels the current request.
        }
        catch (Exception ex)
        {
            if (!_closing)
                StatusText.Text = "二维码登录失败：" + ex.Message;
        }
        finally
        {
            if (!_closing)
                RefreshButton.IsEnabled = true;
        }
    }

    private static string ParseDisplayName(string resultJson)
    {
        try
        {
            var json = JObject.Parse(resultJson);
            var nickname = json["nickname"]?.ToString();
            if (!string.IsNullOrWhiteSpace(nickname)) return nickname.Trim();

            var account = json["account"]?.ToString();
            return string.IsNullOrWhiteSpace(account) ? null : account.Trim();
        }
        catch (JsonException)
        {
            // 旧格式只包含 sauth_json，缺少展示名不影响登录。
            return null;
        }
    }

    private static BitmapImage CreateBitmap(byte[] data)
    {
        using var stream = new MemoryStream(data);
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.StreamSource = stream;
        image.EndInit();
        image.Freeze();
        return image;
    }

    private void OnRefreshClick(object sender, RoutedEventArgs e) => StartLogin();

    private void OnCancelClick(object sender, RoutedEventArgs e) => DialogResult = false;

    private void OnClosing(object sender, System.ComponentModel.CancelEventArgs e)
    {
        _closing = true;
        _cancellation?.Cancel();
    }
}

using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using Mcl.Core.Dotnetdetour.Features.Authentication.Core;
using Mcl.Core.Dotnetdetour.Models.Config;
using Mcl.Core.Dotnetdetour.UI.Forms;
using Mcl.Core.Dotnetdetour.UI.Themes;
using Mcl.Core.Dotnetdetour.Utilities.Diagnostics;

namespace Mcl.Core.Dotnetdetour.UI.Controls;

/// <summary>
/// 宿主设置页里的账号卡片：显示当前登录账号，列出账号管理器里保存的账号，并支持注销后换号登录。
/// 只在启动器已登录的宿主设置页创建；启动前的设置窗口没有可切换的会话，不实例化本控件。
/// </summary>
public sealed class AccountSwitchPanel : UserControl
{
    private ListView _list;
    private TextBlock _currentText;
    private TextBlock _status;
    private Button _switchButton;
    private Button _addButton;
    private Button _editButton;
    private Button _deleteButton;
    private bool _switching;
    private bool _unloaded;

    public AccountSwitchPanel()
    {
        // 控件在加入可视化树之前就要用主题资源构造：必须自己合并一份，不能依赖父元素查找。
        FluentTheme.Apply(this);
        Background = System.Windows.Media.Brushes.Transparent;

        var stack = new StackPanel();
        stack.Children.Add(BuildCurrentAccountCard());
        stack.Children.Add(BuildAccountListCard());
        Content = stack;

        Loaded += (sender, args) => _unloaded = false;
        Unloaded += (sender, args) =>
        {
            // 设置窗口关闭后不再执行仍在后台获取凭证的切换，避免关窗后突然注销。
            if (_switching) _unloaded = true;
        };
        Refresh();
    }

    private AccountInfo SelectedAccount => (_list?.SelectedItem as AccountRow)?.Account;

    private Border BuildCurrentAccountCard()
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var label = new StackPanel
            { Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
        label.Children.Add(new TextBlock
            { Text = "当前登录账号", FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
        _currentText = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 5, 0, 0),
            Style = (Style)FindResource("SecondaryText")
        };
        label.Children.Add(_currentText);
        grid.Children.Add(label);

        var refresh = new Button { Content = "刷新", MinWidth = 64, VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(refresh, "刷新当前登录账号与已保存账号列表");
        refresh.Click += (sender, args) => Refresh();
        Grid.SetColumn(refresh, 1);
        grid.Children.Add(refresh);

        return new Border { Child = grid, Style = (Style)FindResource("Card"), Margin = new Thickness(0, 0, 0, 6) };
    }

    private Border BuildAccountListCard()
    {
        var stack = new StackPanel();

        _list = new ListView
        {
            Height = 172, BorderThickness = new Thickness(0),
            Background = System.Windows.Media.Brushes.Transparent, SelectionMode = SelectionMode.Single
        };
        AutomationProperties.SetName(_list, "已保存的账号列表");
        var columns = new GridView();
        columns.Columns.Add(new GridViewColumn
            { Header = "账号名称", Width = 140, DisplayMemberBinding = new Binding(nameof(AccountRow.Name)) });
        columns.Columns.Add(new GridViewColumn
            { Header = "类型", Width = 90, DisplayMemberBinding = new Binding(nameof(AccountRow.Type)) });
        columns.Columns.Add(new GridViewColumn
            { Header = "账号信息", Width = 170, DisplayMemberBinding = new Binding(nameof(AccountRow.Detail)) });
        columns.Columns.Add(new GridViewColumn
        {
            Header = "最近使用", Width = 120,
            DisplayMemberBinding = new Binding(nameof(AccountRow.LastUsedDisplay))
        });
        _list.View = columns;
        _list.SelectionChanged += (sender, args) => UpdateSelectionState();
        _list.MouseDoubleClick += (sender, args) => SwitchSelectedAccount();
        stack.Children.Add(_list);

        var actions = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
        _switchButton = new Button
        {
            Content = "切换到此账号", MinWidth = 124, IsEnabled = false,
            Style = (Style)FindResource("PrimaryButton")
        };
        AutomationProperties.SetName(_switchButton, "切换到此账号");
        _switchButton.Click += (sender, args) => SwitchSelectedAccount();
        actions.Children.Add(_switchButton);

        _addButton = new Button { Content = "添加账号…", Margin = new Thickness(8, 0, 0, 0) };
        AutomationProperties.SetName(_addButton, "添加账号");
        _addButton.Click += (sender, args) => AddAccount();
        actions.Children.Add(_addButton);

        _editButton = new Button
            { Content = "编辑账号…", Margin = new Thickness(8, 0, 0, 0), IsEnabled = false };
        AutomationProperties.SetName(_editButton, "编辑选中账号");
        _editButton.Click += (sender, args) => EditAccount();
        actions.Children.Add(_editButton);

        _deleteButton = new Button
        {
            Content = "删除账号", Margin = new Thickness(8, 0, 0, 0), IsEnabled = false,
            Style = (Style)FindResource("DangerButton")
        };
        AutomationProperties.SetName(_deleteButton, "删除选中账号");
        _deleteButton.Click += (sender, args) => DeleteAccount();
        actions.Children.Add(_deleteButton);
        stack.Children.Add(actions);

        _status = new TextBlock
        {
            Margin = new Thickness(0, 8, 0, 0), TextWrapping = TextWrapping.Wrap,
            Style = (Style)FindResource("SecondaryText")
        };
        AutomationProperties.SetLiveSetting(_status, AutomationLiveSetting.Polite);
        stack.Children.Add(_status);
        stack.Children.Add(new TextBlock
        {
            Text = "切换账号会先注销当前登录（启动器窗口会关闭），再用所选账号自动登录；" +
                   "请先退出联机房间并保存当前进度。双击账号可以快速切换。",
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0),
            Style = (Style)FindResource("SecondaryText")
        });

        return new Border
        {
            Child = stack, Style = (Style)FindResource("Card"), Margin = new Thickness(0, 0, 0, 6),
            Padding = new Thickness(8)
        };
    }

    private void Refresh()
    {
        if (_list == null) return;
        try
        {
            var selectedName = SelectedAccount?.Name;
            var rows = AccountManager.GetAllSorted().Select(account => new AccountRow(account)).ToList();
            _list.ItemsSource = rows;
            if (selectedName != null)
            {
                var match = rows.FirstOrDefault(row => string.Equals(row.Name, selectedName, StringComparison.Ordinal));
                if (match != null) _list.SelectedItem = match;
            }

            UpdateSelectionState();
            UpdateCurrentAccountText();
            if (rows.Count == 0)
                SetStatus("还没有保存的账号。点击「添加账号…」创建，或在启动器登录界面里添加。");
            else if (!_switching)
                SetStatus(AccountSwitcher.IsLoggedIn ? "选择账号后点击「切换到此账号」。" : "启动器尚未登录，切换不可用。");
        }
        catch (Exception exception)
        {
            PluginLog.Error("UI", exception, "读取账号列表失败。");
            SetStatus("读取账号列表失败：" + exception.GetBaseException().Message, "DangerBrush");
        }
    }

    private void UpdateCurrentAccountText()
    {
        if (_currentText == null) return;
        var mode = WpfConfig.UseAccountManagerLogin ? "账号管理器" : "Mpay";
        _currentText.Text = "当前：" + AccountSwitcher.DescribeCurrentUser() + Environment.NewLine + "登录方式：" + mode;
    }

    private void UpdateSelectionState()
    {
        var hasSelection = SelectedAccount != null && !_switching;
        if (_switchButton != null) _switchButton.IsEnabled = hasSelection;
        if (_editButton != null) _editButton.IsEnabled = hasSelection;
        if (_deleteButton != null) _deleteButton.IsEnabled = hasSelection;
        if (_addButton != null) _addButton.IsEnabled = !_switching;
    }

    private void SetStatus(string text, string foregroundKey = "SecondaryTextBrush")
    {
        if (_status == null) return;
        _status.SetResourceReference(TextBlock.ForegroundProperty, foregroundKey);
        _status.Text = text ?? string.Empty;
    }

    private void SwitchSelectedAccount()
    {
        if (_switching) return;
        var account = SelectedAccount;
        if (account == null) return;
        if (!AccountSwitcher.IsLoggedIn)
        {
            SetStatus("启动器尚未登录，无法切换账号。", "DangerBrush");
            return;
        }

        // 旧账号的房间状态不会随重新登录自动清理，要求先退出房间以免新账号继承旧房间数据。
        if (!string.IsNullOrWhiteSpace(WpfConfig.RoomInfo?.entity?.entity_id))
        {
            ShowMessage("请先在启动器里退出联机房间再切换账号，否则新账号可能继承旧账号的房间状态。",
                "无法切换账号", MessageBoxImage.Warning, MessageBoxButton.OK);
            return;
        }

        var confirm = ShowMessage(
            "切换后将注销当前登录，并立即用「" + account.Name + "」重新登录：" + Environment.NewLine + Environment.NewLine
            + "· 启动器窗口会关闭并重新打开（这是启动器自己的注销流程）；" + Environment.NewLine
            + "· 正在运行的游戏不会被关闭，但联机房间、聊天等会话状态需要重新进入。" + Environment.NewLine + Environment.NewLine
            + "确定切换吗？", "切换账号", MessageBoxImage.Question, MessageBoxButton.YesNo);
        if (confirm != MessageBoxResult.Yes) return;

        _switching = true;
        UpdateSelectionState();
        SetStatus("正在获取「" + account.Name + "」的登录凭证…");

        var dispatcher = Dispatcher;
        Task.Run(() =>
        {
            var sauth = AccountSwitcher.PrepareSauth(account, out var error);
            dispatcher.BeginInvoke(new Action(() => ContinueSwitch(account, sauth, error)));
        });
    }

    private void ContinueSwitch(AccountInfo account, string sauth, string error)
    {
        if (_unloaded)
        {
            _switching = false;
            PluginLog.Debug("Auth", "设置页已关闭，取消切换账号。");
            return;
        }

        if (string.IsNullOrWhiteSpace(sauth))
        {
            ReportFailure(error ?? "未取得登录凭证，已取消切换。");
            return;
        }

        if (!AccountSwitcher.IsLoggedIn)
        {
            ReportFailure("启动器已不在登录状态，已取消切换。");
            return;
        }

        try
        {
            SetStatus("正在注销当前账号并登录「" + account.Name + "」…");
            Refresh();
            if (!AccountSwitcher.ApplySwitch(sauth, out error))
            {
                PluginLog.Error("UI", "设置页切换账号失败: " + error);
                ReportFailure((error ?? "切换账号失败。") + Environment.NewLine
                              + "如果启动器没有重新打开，请手动重新启动启动器。");
                return;
            }

            PluginLog.Info("Auth", "设置页切换登录账号: " + account.Name);
            // 宿主注销会关闭本窗口，成功分支不再访问界面元素。
        }
        catch (Exception exception)
        {
            PluginLog.Error("UI", exception, "设置页切换账号失败。");
            ReportFailure("切换账号失败：" + exception.GetBaseException().Message);
        }
    }

    /// <summary>窗口已被宿主注销流程关闭时改用一个独立提示框，避免访问已卸载的界面元素。</summary>
    private void ReportFailure(string message)
    {
        _switching = false;
        if (IsLoaded)
        {
            UpdateSelectionState();
            SetStatus(message, "DangerBrush");
            return;
        }

        MessageBox.Show(message, "切换账号失败", MessageBoxButton.OK, MessageBoxImage.Error);
    }

    private void AddAccount()
    {
        try
        {
            var dialog = new AccountEditorWindow { Owner = Window.GetWindow(this) };
            if (dialog.ShowDialog() != true) return;
            AccountManager.Add(dialog.Account);
            Refresh();
            SetStatus("已添加账号「" + dialog.Account.Name + "」，选中后可切换登录。", "SuccessBrush");
        }
        catch (Exception exception)
        {
            PluginLog.Error("UI", exception, "添加账号失败。");
            SetStatus("添加账号失败：" + exception.GetBaseException().Message, "DangerBrush");
        }
    }

    private void EditAccount()
    {
        var account = SelectedAccount;
        if (account == null) return;
        try
        {
            var dialog = new AccountEditorWindow(account) { Owner = Window.GetWindow(this) };
            if (dialog.ShowDialog() != true) return;
            AccountManager.Update(dialog.OriginalName, dialog.Account);
            Refresh();
            SetStatus("已更新账号「" + dialog.Account.Name + "」。", "SuccessBrush");
        }
        catch (Exception exception)
        {
            PluginLog.Error("UI", exception, "编辑账号失败。");
            SetStatus("编辑账号失败：" + exception.GetBaseException().Message, "DangerBrush");
        }
    }

    private void DeleteAccount()
    {
        var account = SelectedAccount;
        if (account == null) return;
        try
        {
            var confirm = ShowMessage("确定删除账号「" + account.Name + "」吗？此操作不可撤销，但不会影响当前的登录状态。",
                "删除账号", MessageBoxImage.Question, MessageBoxButton.YesNo);
            if (confirm != MessageBoxResult.Yes) return;
            AccountManager.Delete(account.Name);
            Refresh();
            SetStatus("已删除账号「" + account.Name + "」。", "SuccessBrush");
        }
        catch (Exception exception)
        {
            PluginLog.Error("UI", exception, "删除账号失败。");
            SetStatus("删除账号失败：" + exception.GetBaseException().Message, "DangerBrush");
        }
    }

    private MessageBoxResult ShowMessage(string message, string title, MessageBoxImage icon, MessageBoxButton buttons)
    {
        var owner = Window.GetWindow(this);
        return owner == null
            ? MessageBox.Show(message, title, buttons, icon)
            : MessageBox.Show(owner, message, title, buttons, icon);
    }

    private sealed class AccountRow
    {
        public AccountRow(AccountInfo account)
        {
            Account = account;
            Name = account.Name;
            Type = account.TypeDisplay;
            Detail = DescribeDetail(account);
            LastUsedDisplay = account.LastUsedDisplay;
        }

        public AccountInfo Account { get; }

        public string Name { get; }

        public string Type { get; }

        public string Detail { get; }

        public string LastUsedDisplay { get; }

        // 列表可以展示账号标识，但绝不展示密码或 Cookie/Sauth 内容。
        private static string DescribeDetail(AccountInfo account)
        {
            switch (account.Type)
            {
                case AccountType.Cookie:
                    return "已保存 Sauth 凭据";
                case AccountType.QrCode:
                    return string.IsNullOrEmpty(account.Username) ? "网易大神扫码凭据" : "网易大神：" + account.Username;
                case AccountType.Phone:
                    return MaskPhone(account.PhoneNumber);
                case AccountType.Email:
                case AccountType._4399:
                    return string.IsNullOrEmpty(account.Username) ? "(空)" : account.Username;
                default:
                    return "(空)";
            }
        }

        private static string MaskPhone(string phone)
        {
            if (string.IsNullOrEmpty(phone)) return "(空)";
            return phone.Length < 8 ? phone : phone.Substring(0, 3) + "****" + phone.Substring(phone.Length - 4);
        }
    }
}

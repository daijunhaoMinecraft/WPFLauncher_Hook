using System;
using Mcl.Core.Dotnetdetour.Features.Authentication.Providers;
using Mcl.Core.Dotnetdetour.Utilities.Diagnostics;
using WPFLauncher.Common;
using WPFLauncher.Manager;

namespace Mcl.Core.Dotnetdetour.Features.Authentication.Core;

/// <summary>
/// 在启动器运行期间切换到账号管理器里的另一个账号。
/// 宿主只支持“注销后重新登录”，所以顺序固定为：先取凭证，再注销当前会话，最后注入凭证触发登录。
/// 取凭证可能联网或弹出短信/验证码窗口，必须在后台线程调用；注销和注入必须回到启动器 UI 线程。
/// </summary>
public static class AccountSwitcher
{
    /// <summary>启动器是否已经完成过一次登录（有 token 和用户 ID）。</summary>
    public static bool IsLoggedIn
    {
        get
        {
            try
            {
                var user = azi<arj>.Instance.User;
                return user != null && !string.IsNullOrEmpty(user.Token) && !string.IsNullOrEmpty(user.Id);
            }
            catch (Exception exception)
            {
                PluginLog.Debug("Auth", "读取启动器登录状态失败: " + exception.GetBaseException().Message);
                return false;
            }
        }
    }

    /// <summary>当前登录账号的可读描述，用于设置页展示；不包含任何凭据。</summary>
    public static string DescribeCurrentUser()
    {
        try
        {
            var user = azi<arj>.Instance.User;
            if (user == null) return "未登录";
            var nickname = user.Nickname;
            var account = user.Account;
            var id = user.Id;
            if (string.IsNullOrEmpty(nickname) && string.IsNullOrEmpty(account) && string.IsNullOrEmpty(id))
                return "未登录";

            var name = !string.IsNullOrEmpty(nickname) ? nickname
                : !string.IsNullOrEmpty(account) ? account
                : "UID " + id;
            if (!string.IsNullOrEmpty(account) && !string.Equals(name, account, StringComparison.Ordinal))
                name += "（" + account + "）";
            if (!string.IsNullOrEmpty(id) && !string.Equals(account, id, StringComparison.Ordinal))
                name += " · UID " + id;
            return name;
        }
        catch (Exception exception)
        {
            PluginLog.Debug("Auth", "读取当前账号失败: " + exception.GetBaseException().Message);
            return "未知";
        }
    }

    /// <summary>
    /// 取得可直接注入宿主 LoginOtp 的 sauth。阻塞：4399/邮箱/手机号账号会联网，手机号还可能弹验证码窗口，
    /// 因此调用方应放在后台线程并自行回到 UI 线程。
    /// </summary>
    public static string PrepareSauth(AccountInfo account, out string error)
    {
        error = null;
        if (account == null)
        {
            error = "请先选择一个账号。";
            return null;
        }

        if (!ValidateStoredAccount(account, out error)) return null;

        try
        {
            var sauth = AuthIntegrationService.ExtractSauth(account, out var extractError);
            if (string.IsNullOrWhiteSpace(sauth))
            {
                error = string.IsNullOrEmpty(extractError)
                    ? "无法获取该账号的登录凭证。请检查账号信息，或重新登录该账号以刷新凭证。"
                    : extractError;
                return null;
            }

            AccountManager.MarkUsed(account);
            return sauth;
        }
        catch (Exception exception)
        {
            PluginLog.Error("Auth", exception, "切换账号时获取登录凭证失败。");
            error = "获取账号凭证时发生异常：" + exception.GetBaseException().Message;
            return null;
        }
    }

    /// <summary>注销当前会话并让宿主用新的 sauth 重新登录。宿主注销会关闭除主窗口外的全部窗口，因此只在 UI 线程调用。</summary>
    public static bool ApplySwitch(string sauthJson, out string error)
    {
        error = null;
        if (string.IsNullOrWhiteSpace(sauthJson))
        {
            error = "登录凭证为空，已取消切换。";
            return false;
        }

        try
        {
            // mim=true：跳过 mpay 原生注销，避免 SDK 自己弹出登录界面；随后由我们注入凭证接管登录。
            azi<app>.Instance.x(0, true);
            AuthIntegrationService.InjectMpayCookie(sauthJson);
            return true;
        }
        catch (Exception exception)
        {
            PluginLog.Error("Auth", exception, "切换账号时注销或注入登录凭证失败。");
            error = "切换账号失败：" + exception.GetBaseException().Message;
            return false;
        }
    }

    private static bool ValidateStoredAccount(AccountInfo account, out string error)
    {
        error = null;
        switch (account.Type)
        {
            case AccountType.Cookie:
            case AccountType.QrCode:
                if (!CookieValidator.ValidateStoredSauth(account.CookieData, out var cookieError))
                {
                    error = "该账号保存的 Cookie/Sauth 无效：" + cookieError;
                    return false;
                }

                return true;
            case AccountType.Phone when string.IsNullOrWhiteSpace(account.PhoneNumber):
                error = "该手机号账号没有保存手机号。";
                return false;
            case AccountType.Email when string.IsNullOrWhiteSpace(account.Username):
            case AccountType._4399 when string.IsNullOrWhiteSpace(account.Username):
                error = "该账号没有保存用户名。";
                return false;
            default:
                return true;
        }
    }
}

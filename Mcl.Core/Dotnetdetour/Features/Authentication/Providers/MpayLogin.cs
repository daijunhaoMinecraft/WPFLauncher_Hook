using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Globalization;
using System.Windows.Forms;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Mcl.Core.Dotnetdetour.Models.Config;
using Mcl.Core.Dotnetdetour.UI.Core;
using Mcl.Core.Dotnetdetour.UI.Forms;

using Mcl.Core.Dotnetdetour.Utilities.Diagnostics;
namespace Mcl.Core.Dotnetdetour.Features.Authentication.Providers;

public static class MpayLogin
{
    private const string MPAY_HOST = "https://service.mkey.163.com";
    private const string PROJECT_ID = "x19";
    private const string CACHE_FILE = "device_cache.json";
    private const string APP_CHANNEL = "netease";
    // 扫码协议沿用 FeverLauncherClient（a50 项目）：二维码由网易大神扫码确认，
    // 设备也注册在 a50 项目下，因此这里不能复用 x19 的登录设备。
    private const string QR_PROJECT_ID = "a50";
    private const string QR_GAME_ID = "aecglf6ee4aaaarz-g-a50";
    private const string QR_APP_CHANNEL = "netease.allysdk3rd";
    private const string QR_CLIENT_VERSION = "c4.21.0";
    private const string QR_GAME_VERSION = "1.18.45.8";
    private const string QR_CACHE_FILE = "device_cache_qr.json";
    private const string MCOUNT_APP_KEY = "EEkEEXLymcNjM42yLY3Bn6AO15aGy4yq";
    private const string OPT_FIELDS = "nickname,avatar,realname_status,mobile_bind_status,mask_related_mobile,related_login_status";

    // 扫码换到的是 a50 token，而本插件要登录《我的世界》启动器（x19）。
    // 因此按 FeverLauncherClient 启动游戏时的做法再走一遍票据链路：
    // create_ticket 用 a50 token 开 x19 票据，login/ticket 再用票据换取 x19 账号凭据。
    private const string TICKET_BILL_PID = "x19";
    private const string TICKET_GAME_ID = "aecfrxodyqaaaajp-g-x19";
    private const string TICKET_APP_CHANNEL = "a50_sdk_cn";
    private const string TICKET_CLIENT_VERSION = "c4.16.0";
    private const string TICKET_GAME_VERSION = "1.21.130.0";
    
    private static readonly HttpClient _client;
    // create_ticket / login/ticket 的参考实现（FeverLauncherClient 与游戏客户端）
    // 都不发送 User-Agent，票据链路沿用同样的请求形态。
    private static readonly HttpClient _ticketClient;
    private static string _cachedDeviceId;
    private static string _cachedUniqueId;
    private static string _cachedDeviceKey;
    private static string _cachedQrDeviceId;
    private static string _cachedQrUniqueId;
    private static string _cachedQrDeviceKey;
    private static readonly string _qrClientUdid = RandomHexUpper(16);
    private static readonly string _qrTransactionId = CreateTransactionId(_qrClientUdid);
    private static readonly string _qrUniTransactionId = CreateTransactionId(_qrClientUdid);
    private static readonly string _qrMCountTransactionId = Guid.NewGuid().ToString("D") + "-4";
    private static readonly string _processId = Process.GetCurrentProcess().Id.ToString(CultureInfo.InvariantCulture);

    static MpayLogin()
    {
        _client = CreateMpayClient("WPFLauncher/0.0.0.0");
        _ticketClient = CreateMpayClient(null);
        LoadDeviceCache();
        LoadQrDeviceCache();
    }

    private static HttpClient CreateMpayClient(string userAgent)
    {
        var handler = new HttpClientHandler { ServerCertificateCustomValidationCallback = (sender, cert, chain, errors) => true };
        var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(25) };
        if (!string.IsNullOrEmpty(userAgent)) client.DefaultRequestHeaders.Add("User-Agent", userAgent);
        return client;
    }

    private static void LoadDeviceCache()
    {
        try
        {
            var path = Path.Combine(Environment.CurrentDirectory, CACHE_FILE);
            if (!File.Exists(path)) return;
            
            var cache = JObject.Parse(File.ReadAllText(path));
            _cachedDeviceId = cache["device_id"]?.ToString();
            _cachedUniqueId = cache["unique_id"]?.ToString();
            _cachedDeviceKey = cache["device_key"]?.ToString();
        }
        catch { /* ignored */ }
    }

    private static void SaveDeviceCache()
    {
        try
        {
            var cache = new JObject
            {
                ["unique_id"] = _cachedUniqueId,
                ["device_id"] = _cachedDeviceId,
                ["device_key"] = _cachedDeviceKey
            };
            File.WriteAllText(Path.Combine(Environment.CurrentDirectory, CACHE_FILE), cache.ToString(Formatting.None));
        }
        catch { /* ignored */ }
    }

    private static void LoadQrDeviceCache()
    {
        try
        {
            var path = Path.Combine(Environment.CurrentDirectory, QR_CACHE_FILE);
            if (!File.Exists(path)) return;

            var cache = JObject.Parse(File.ReadAllText(path));
            // 旧版本把扫码设备注册在 x19 下，那种设备不能用于 a50 扫码请求。
            if (!string.Equals(cache["project"]?.ToString(), QR_PROJECT_ID, StringComparison.Ordinal)) return;

            _cachedQrDeviceId = cache["device_id"]?.ToString();
            _cachedQrUniqueId = cache["unique_id"]?.ToString();
            _cachedQrDeviceKey = cache["device_key"]?.ToString();
        }
        catch { /* A damaged cache is replaced on the next registration. */ }
    }

    private static void SaveQrDeviceCache()
    {
        try
        {
            var cache = new JObject
            {
                ["project"] = QR_PROJECT_ID,
                ["unique_id"] = _cachedQrUniqueId,
                ["device_id"] = _cachedQrDeviceId,
                ["device_key"] = _cachedQrDeviceKey
            };
            File.WriteAllText(Path.Combine(Environment.CurrentDirectory, QR_CACHE_FILE), cache.ToString(Formatting.None));
        }
        catch { /* A non-persisted device still works for the current session. */ }
    }

    public static string GetOrRegisterDevice(string existingDeviceId = null)
    {
        if (!string.IsNullOrEmpty(existingDeviceId)) return existingDeviceId;
        if (!string.IsNullOrEmpty(_cachedDeviceId) && !string.IsNullOrEmpty(_cachedDeviceKey)) return _cachedDeviceId;

        var uniqueId = Guid.NewGuid().ToString("N");
        var formData = GetBaseParams();
        formData["unique_id"] = uniqueId;
        formData["brand"] = "Microsoft";
        formData["device_model"] = "pc_mode";
        formData["device_name"] = $"PC-{Guid.NewGuid().ToString("N").Substring(0, 6)}";
        formData["device_type"] = "Computer";
        formData["init_urs_device"] = "0";
        formData["mac"] = GenerateMac();
        formData["resolution"] = "1920x1080";
        formData["system_name"] = "windows";
        formData["system_version"] = "10.0.22621";

        try
        {
            var (isSuccess, responseStr) = PostRequest($"/mpay/games/{PROJECT_ID}/devices", formData);

            // 此前失败的原因：网易注册成功可能会返回 201 Created，不能严格限定等于 200
            if (!isSuccess)
            {
                HandleApiError(responseStr, "设备注册");
                return null;
            }

            var json = JObject.Parse(responseStr);
            _cachedDeviceId = json["device"]?["id"]?.ToString();
            _cachedDeviceKey = json["device"]?["key"]?.ToString();
            _cachedUniqueId = uniqueId;

            SaveDeviceCache();
            return _cachedDeviceId;
        }
        catch (Exception ex)
        {
            PluginLog.Error("Auth", $"设备注册失败: {ex.Message}");
            MessageBox.Show($"设备注册发生异常: {ex.Message}", "设备注册错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return null;
        }
    }

    // ----------------- 网易邮箱登录 ----------------- //
    public static string EmailLoginFlow(string email, string password)
    {
        try
        {
            // 添加空检查。如果注册设备失败，中断流程
            var devId = GetOrRegisterDevice();
            if (string.IsNullOrEmpty(devId) || string.IsNullOrEmpty(_cachedDeviceKey)) return null;

            var loginParams = new JObject
            {
                ["username"] = email,
                ["password"] = Md5Hash(password),
                ["unique_id"] = _cachedUniqueId
            };

            var formData = GetBaseParams();
            formData["opt_fields"] = "nickname,avatar,realname_status,mobile_bind_status,mask_related_mobile,related_login_status";
            formData["params"] = AesEncryptHex(loginParams.ToString(Formatting.None), _cachedDeviceKey);
            formData["un"] = Base64Encode(email);

            var url = $"/mpay/games/{PROJECT_ID}/devices/{_cachedDeviceId}/users";
            var (isSuccess, responseStr) = PostRequest(url, formData);
            
            if (!isSuccess)
            {
                HandleApiError(responseStr, "登录");
                return null;
            }

            var user = JObject.Parse(responseStr)["user"];
            return user == null ? null : GenerateSauthString(user["id"].ToString(), user["token"].ToString(), _cachedDeviceId);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"邮箱登录异常: {ex.Message}", "发生异常", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return null;
        }
    }

    // ----------------- 手机验证码登录 ----------------- //
    public static SmsResult SendSms(string phoneNumber, string deviceId = null)
    {
        var devId = deviceId ?? GetOrRegisterDevice();
        if (string.IsNullOrEmpty(devId)) return new SmsResult { Status = SmsStatus.Failed, ErrorMessage = "设备获取失败，无法发送验证码" };

        var formData = GetBaseParams();
        formData["device_id"] = devId;
        formData["mobile"] = phoneNumber;

        try
        {
            var (isSuccess, responseStr) = PostRequest("/mpay/api/users/login/mobile/get_sms", formData);
            if (isSuccess) return new SmsResult { Status = SmsStatus.Success };

            var json = JObject.Parse(responseStr);
            if (json.Value<int>("code") == 1373)
            {
                return new SmsResult 
                { 
                    Status = SmsStatus.UpstreamRequired, 
                    UpstreamContent = json["reply_sms"]?["content"]?.ToString(), 
                    UpstreamNumber = json["reply_sms"]?["number"]?.ToString() 
                };
            }
            return new SmsResult { Status = SmsStatus.Failed, ErrorMessage = json["reason"]?.ToString() };
        }
        catch (Exception ex) { return new SmsResult { Status = SmsStatus.Failed, ErrorMessage = ex.Message }; }
    }

    public static VerifyResult VerifySms(string phoneNumber, string code = "", string upContent = "", string deviceId = null)
    {
        var devId = deviceId ?? GetOrRegisterDevice();
        if (string.IsNullOrEmpty(devId)) return new VerifyResult { Success = false, ErrorMessage = "设备获取失败" };

        var formData = GetBaseParams();
        formData["device_id"] = devId;
        formData["mobile"] = phoneNumber;
        formData["smscode"] = code ?? "";
        formData["up_content"] = upContent ?? "";

        try
        {
            var (isSuccess, responseStr) = PostRequest("/mpay/api/users/login/mobile/verify_sms", formData);
            var json = JObject.Parse(responseStr);
            
            return isSuccess 
                ? new VerifyResult { Success = true, Ticket = json["ticket"]?.ToString() }
                : new VerifyResult { Success = false, ErrorMessage = json["reason"]?.ToString() };
        }
        catch (Exception ex) { return new VerifyResult { Success = false, ErrorMessage = ex.Message }; }
    }

    public static string CompleteLogin(string phoneNumber, string ticket, string deviceId = null)
    {
        var devId = deviceId ?? GetOrRegisterDevice();
        if (string.IsNullOrEmpty(devId)) return null;

        var formData = GetBaseParams();
        formData["device_id"] = devId;
        formData["ticket"] = ticket;
        formData["opt_fields"] = "nickname,avatar,realname_status,mobile_bind_status,mask_related_mobile,related_login_status";

        try
        {
            var url = $"/mpay/api/users/login/mobile/finish?un={Base64Encode(phoneNumber)}";
            var (isSuccess, responseStr) = PostRequest(url, formData);
            if (!isSuccess) return null;

            var user = JObject.Parse(responseStr)["user"];
            if (user == null) return null;

            var sauthStr = GenerateSauthString(user["id"].ToString(), user["token"].ToString(), devId);
            return new JObject { ["sauth_json"] = sauthStr }.ToString(Formatting.None);
        }
        catch { return null; }
    }

    public static string FullLoginFlow(string phoneNumber, string deviceId = null)
    {
        var devId = GetOrRegisterDevice(deviceId);
        if (string.IsNullOrEmpty(devId)) return null;

        var smsResult = SendSms(phoneNumber, devId);
        if (smsResult.Status == SmsStatus.Failed) return null;

        // 跨线程捕获变量
        bool dialogSuccess = false;
        string ticket = null;

        // 使用我们提供的 STA 工具类安全地呼出 WPF 窗口
        ThreadHelperSTATask.Run(() =>
        {
            var verifyWindow = new PhoneVerifyWindow(phoneNumber, smsResult);
        
            // ShowDialog 在 WPF 中返回 bool? 类型
            if (verifyWindow.ShowDialog() == true)
            {
                dialogSuccess = true;
                ticket = verifyWindow.Ticket;
            }
        });

        // 检查弹窗的返回结果
        if (!dialogSuccess || string.IsNullOrEmpty(ticket)) 
            return null;

        return CompleteLogin(phoneNumber, ticket, devId);
    }

    // ----------------- 网易大神扫码登录（a50 扫码 → x19 票据） ----------------- //
    // Keep this flow synchronous at the provider boundary. The QR window runs
    // it on its own worker task, while callers that already use the provider
    // synchronously (the injected launcher hooks) keep their threading model.
    public static QrLoginSession CreateQrLogin()
    {
        EnsureQrDevice();
        var query = GetQrBaseParams();
        query["device_id"] = _cachedQrDeviceId;
        query["is_outer_browser_open"] = "1";
        query["is_remember"] = "2";
        query["qrcode_channel_type"] = "2";

        var json = GetQrJson("/mpay/api/qrcode/create_login", query);
        var uuid = json["uuid"]?.ToString();
        if (string.IsNullOrWhiteSpace(uuid))
            throw new InvalidOperationException(GetJsonError(json) ?? "获取登录二维码失败。");

        int interval = json["query_interval"]?.Value<int>() ?? 1;
        return new QrLoginSession(uuid, Math.Max(1, Math.Min(interval, 5)));
    }

    public static byte[] GetQrLoginImage(string uuid)
    {
        if (string.IsNullOrWhiteSpace(uuid)) throw new ArgumentException("二维码标识不能为空。", nameof(uuid));
        var query = GetQrBaseParams();
        query["is_outer_browser_open"] = "1";
        query["uuid"] = uuid;
        return GetQrBytes("/mpay/api/qrcode/image", query);
    }

    public static QrQueryResult QueryQrLogin(string uuid, int currentStatus)
    {
        if (string.IsNullOrWhiteSpace(uuid)) throw new ArgumentException("二维码标识不能为空。", nameof(uuid));
        var query = GetQrBaseParams();
        query["is_outer_browser_open"] = "1";
        query["uuid"] = uuid;
        query["curr_status"] = Math.Max(0, currentStatus).ToString(CultureInfo.InvariantCulture);

        var json = GetQrJson("/mpay/api/qrcode/query", query);
        var qrcode = json["qrcode"] as JObject;
        int status = qrcode?["status"]?.Value<int>() ?? -1;
        var loginInfo = json["login_info"] as JObject;
        return new QrQueryResult(status, loginInfo?["code"]?.ToString());
    }

    public static string ExchangeQrLogin(string code)
    {
        if (string.IsNullOrWhiteSpace(code)) throw new ArgumentException("二维码确认码不能为空。", nameof(code));
        EnsureQrDevice();

        var form = GetQrBaseParams();
        form["device_id"] = _cachedQrDeviceId;
        form["encrypt_code"] = AesEncryptHex(code.Trim(), _cachedQrDeviceKey);
        form["is_outer_browser_open"] = "1";
        form["opt_fields"] = OPT_FIELDS;

        var result = PostQrRequest("/mpay/api/users/login/qrcode/exchange_token", form, includeTimestamp: true);
        var user = result["user"] as JObject;
        var userId = user?["id"]?.ToString();
        var token = user?["token"]?.ToString();
        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(token))
            throw new InvalidOperationException(GetJsonError(result) ?? "二维码登录失败：账号凭据不完整。");

        var accountDeviceId = result["device"]?["id"]?.ToString() ?? _cachedQrDeviceId;
        var qr = CompleteQrLoginForX19(userId, token, accountDeviceId);

        // 其余字段只用于界面预填账号名称，登录凭据仍是 sauth_json。
        var output = new JObject { ["sauth_json"] = qr.Sauth };
        if (!string.IsNullOrWhiteSpace(qr.Nickname)) output["nickname"] = qr.Nickname.Trim();
        if (!string.IsNullOrWhiteSpace(qr.AccountName)) output["account"] = qr.AccountName.Trim();
        return output.ToString(Formatting.None);
    }

    /// <summary>
    /// 扫码换到的是 a50 账号 token，而启动器登录校验走 x19（《我的世界》）。
    /// 先 create_ticket 用 a50 token 开一张 bill_pid=x19 的票据，再用 login/ticket
    /// 换取 x19 账号 token，最后按 x19 格式生成启动器使用的 sauth。
    /// </summary>
    private static (string Sauth, string Nickname, string AccountName) CompleteQrLoginForX19(
        string accountUserId,
        string accountToken,
        string accountDeviceId)
    {
        var ticket = CreateX19Ticket(accountUserId, accountToken, accountDeviceId);
        PluginLog.Debug("Auth", "扫码登录：已创建登录票据，正在换取 x19 账号凭据。");

        var login = LoginWithX19Ticket(ticket, out var deviceId);
        var user = login["user"] as JObject;
        var userId = user?["id"]?.ToString();
        var token = user?["token"]?.ToString();
        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(token))
            throw new InvalidOperationException(GetJsonError(login) ?? "扫码登录失败：账号凭据不完整。");

        PluginLog.Debug("Auth", "扫码登录：已换取 x19 账号凭据。");
        var sauthDeviceId = login["device"]?["id"]?.ToString() ?? deviceId;
        var nickname = user?["nickname"]?.ToString();
        var accountName = user?["client_username"]?.ToString();
        if (string.IsNullOrWhiteSpace(accountName)) accountName = user?["display_username"]?.ToString();
        return (GenerateSauthString(userId, token, sauthDeviceId), nickname, accountName);
    }

    /// <summary>POST /mpay/api/users/create_ticket，参数与 FeverLauncherClient 启动游戏时一致。</summary>
    private static string CreateX19Ticket(string userId, string token, string deviceId)
    {
        var form = new Dictionary<string, string>
        {
            ["app_channel"] = QR_APP_CHANNEL,
            ["app_mode"] = "2",
            ["app_type"] = "games",
            ["arch"] = IntPtr.Size == 8 ? "win_x64" : "win_x32",
            ["bill_pid"] = TICKET_BILL_PID,
            ["cv"] = QR_CLIENT_VERSION,
            ["device_id"] = deviceId,
            ["game_id"] = QR_GAME_ID,
            ["gv"] = QR_GAME_VERSION,
            ["is_outer_browser_open"] = "1",
            ["jf_game_id"] = QR_PROJECT_ID,
            ["mcount_app_key"] = MCOUNT_APP_KEY,
            ["mcount_transaction_id"] = Guid.NewGuid().ToString("D") + "-2",
            ["process_id"] = _processId,
            ["sv"] = OperatingSystemVersion(),
            ["token"] = token,
            ["updater_cv"] = "c1.0.0",
            ["user_id"] = userId
        };
        AddTransactionIds(form);

        var json = PostTicketRequest("/mpay/api/users/create_ticket", form);
        var ticket = json["ticket"]?.ToString();
        if (string.IsNullOrWhiteSpace(ticket))
            throw new InvalidOperationException(GetJsonError(json) ?? "创建登录票据失败：服务器未返回票据。");

        return ticket;
    }

    /// <summary>
    /// POST /mpay/api/users/login/ticket，请求与《我的世界》客户端换取账号时一致。
    /// 返回的 user 即 x19 账号凭据；device_id 使用启动器已注册的 x19 设备。
    /// </summary>
    private static JObject LoginWithX19Ticket(string ticket, out string deviceId)
    {
        deviceId = GetOrRegisterDevice();
        if (string.IsNullOrEmpty(deviceId))
            throw new InvalidOperationException("设备注册失败，无法完成扫码登录。");

        var form = new Dictionary<string, string>
        {
            ["app_channel"] = TICKET_APP_CHANNEL,
            ["app_mode"] = "2",
            ["app_type"] = "games",
            ["arch"] = "win_x64",
            ["cv"] = TICKET_CLIENT_VERSION,
            ["device_id"] = deviceId,
            ["game_id"] = TICKET_GAME_ID,
            ["gv"] = TICKET_GAME_VERSION,
            ["is_remember_account"] = "0",
            ["jf_game_id"] = PROJECT_ID,
            ["mcount_app_key"] = MCOUNT_APP_KEY,
            ["mcount_transaction_id"] = Guid.NewGuid().ToString("D") + "-2",
            ["opt_fields"] = OPT_FIELDS,
            ["process_id"] = _processId,
            ["sv"] = OperatingSystemVersion(),
            ["ticket"] = ticket,
            ["updater_cv"] = "c1.0.0"
        };
        AddTransactionIds(form);
        return PostTicketRequest("/mpay/api/users/login/ticket", form);
    }

    private static void AddTransactionIds(Dictionary<string, string> form)
    {
        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        form["transid"] = CreateTransactionId(_qrClientUdid, timestamp);
        form["uni_transaction_id"] = CreateTransactionId(_qrClientUdid, timestamp + 1);
    }

    private static void EnsureQrDevice()
    {
        if (!string.IsNullOrEmpty(_cachedQrDeviceId) && !string.IsNullOrEmpty(_cachedQrDeviceKey)) return;

        var uniqueId = Guid.NewGuid().ToString("N");
        var form = GetQrBaseParams();
        form["unique_id"] = uniqueId;
        form["brand"] = "Microsoft";
        form["device_model"] = "pc_mode";
        form["device_name"] = "PC-" + Guid.NewGuid().ToString("N").Substring(0, 6);
        form["device_type"] = "Computer";
        form["init_urs_device"] = "0";
        form["mac"] = GenerateMac();
        form["resolution"] = "1920x1080";
        form["system_name"] = "windows";
        form["system_version"] = Environment.OSVersion.Version.ToString();

        var json = PostQrRequest("/mpay/games/" + QR_PROJECT_ID + "/devices", form);
        var device = json["device"] as JObject;
        var deviceId = device?["id"]?.ToString();
        var deviceKey = device?["key"]?.ToString();
        if (string.IsNullOrWhiteSpace(deviceId) || string.IsNullOrWhiteSpace(deviceKey))
            throw new InvalidOperationException(GetJsonError(json) ?? "设备注册失败：服务器未返回设备凭据。");

        _cachedQrDeviceId = deviceId;
        _cachedQrDeviceKey = deviceKey;
        _cachedQrUniqueId = uniqueId;
        SaveQrDeviceCache();
    }

    private static Dictionary<string, string> GetQrBaseParams()
    {
        return new Dictionary<string, string>
        {
            ["app_channel"] = QR_APP_CHANNEL,
            ["app_mode"] = "2",
            ["app_type"] = "games",
            ["arch"] = "win_x64",
            ["cv"] = QR_CLIENT_VERSION,
            ["mcount_app_key"] = MCOUNT_APP_KEY,
            ["mcount_transaction_id"] = _qrMCountTransactionId,
            ["process_id"] = _processId,
            ["sv"] = Environment.OSVersion.Version.ToString(),
            ["updater_cv"] = "c1.0.0",
            ["game_id"] = QR_GAME_ID,
            ["jf_game_id"] = QR_PROJECT_ID,
            ["gv"] = QR_GAME_VERSION,
            ["transid"] = _qrTransactionId,
            ["uni_transaction_id"] = _qrUniTransactionId
        };
    }

    private static JObject GetQrJson(string endpoint, Dictionary<string, string> query)
    {
        var response = _client.GetAsync(MPAY_HOST + endpoint + "?" + BuildQuery(query)).GetAwaiter().GetResult();
        var body = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
        var json = TryParseJson(body);
        if (!response.IsSuccessStatusCode || json == null)
            throw new InvalidOperationException(json == null ? "服务器返回了无法解析的响应。" : GetJsonError(json));
        return json;
    }

    private static byte[] GetQrBytes(string endpoint, Dictionary<string, string> query)
    {
        var response = _client.GetAsync(MPAY_HOST + endpoint + "?" + BuildQuery(query)).GetAwaiter().GetResult();
        var body = response.Content.ReadAsByteArrayAsync().GetAwaiter().GetResult();
        if (!response.IsSuccessStatusCode) throw new InvalidOperationException("获取二维码图片失败（HTTP " + (int)response.StatusCode + "）。");
        return body;
    }

    private static JObject PostQrRequest(string endpoint, Dictionary<string, string> data, bool includeTimestamp = false)
    {
        return SendForm(_client, MPAY_HOST + endpoint, data, includeTimestamp);
    }

    private static JObject PostTicketRequest(string endpoint, Dictionary<string, string> data)
    {
        return SendForm(_ticketClient, MPAY_HOST + endpoint, data, includeTimestamp: false);
    }

    private static JObject SendForm(HttpClient client, string url, Dictionary<string, string> data, bool includeTimestamp)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, url);
        request.Content = new FormUrlEncodedContent(data);
        if (includeTimestamp)
            request.Headers.TryAddWithoutValidation("X-Mpay-Timestamp", DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture));

        using var response = client.SendAsync(request).GetAwaiter().GetResult();
        var body = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
        var json = TryParseJson(body);
        if (!response.IsSuccessStatusCode || json == null)
        {
            var reason = json == null ? "服务器返回了无法解析的响应。" : GetJsonError(json);
            if (string.IsNullOrEmpty(reason)) reason = "请求失败（HTTP " + (int)response.StatusCode + "）。";
            throw new InvalidOperationException(reason);
        }
        return json;
    }

    private static string BuildQuery(Dictionary<string, string> query)
    {
        var builder = new StringBuilder();
        foreach (var pair in query)
        {
            if (builder.Length > 0) builder.Append('&');
            builder.Append(Uri.EscapeDataString(pair.Key));
            builder.Append('=');
            builder.Append(Uri.EscapeDataString(pair.Value ?? string.Empty));
        }
        return builder.ToString();
    }

    private static JObject TryParseJson(string body)
    {
        if (string.IsNullOrWhiteSpace(body)) return null;
        try { return JObject.Parse(body); }
        catch (JsonException) { return null; }
    }

    private static string GetJsonError(JObject json)
    {
        return json?["reason"]?.ToString() ?? json?["msg"]?.ToString() ?? json?["message"]?.ToString();
    }

    private static string RandomHexUpper(int byteCount)
    {
        var bytes = new byte[byteCount];
        using var random = RandomNumberGenerator.Create();
        random.GetBytes(bytes);
        return BitConverter.ToString(bytes).Replace("-", string.Empty).ToUpperInvariant();
    }

    private static string OperatingSystemVersion()
    {
        var version = Environment.OSVersion.Version;
        return version.Major.ToString(CultureInfo.InvariantCulture)
               + "." + version.Minor.ToString(CultureInfo.InvariantCulture)
               + "." + version.Build.ToString(CultureInfo.InvariantCulture);
    }

    private static string CreateTransactionId(string udid)
    {
        return CreateTransactionId(udid, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
    }

    private static string CreateTransactionId(string udid, long timestamp)
    {
        var bytes = new byte[4];
        using var random = RandomNumberGenerator.Create();
        random.GetBytes(bytes);
        var value = Math.Abs(BitConverter.ToInt32(bytes, 0));
        return udid + "_" + timestamp.ToString(CultureInfo.InvariantCulture) + "_" + (100000000 + value % 900000000).ToString(CultureInfo.InvariantCulture);
    }

    // ----------------- 加密与辅助工具 ----------------- //
    private static (bool IsSuccess, string ResponseStr) PostRequest(string endpoint, Dictionary<string, string> data)
    {
        var resp = _client.PostAsync(MPAY_HOST + endpoint, new FormUrlEncodedContent(data)).GetAwaiter().GetResult();
        var responseStr = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();
        return (resp.IsSuccessStatusCode, responseStr); // 使用 IsSuccessStatusCode 更安全，包含所有的 2xx 请求。
    }

    private static void HandleApiError(string responseStr, string contextName)
    {
        try
        {
            var json = JObject.Parse(responseStr);
            if (json["code"]?.ToObject<int>() == 1351)
            {
                var verifyUrl = json["verify_url"]?.ToString();
                if (!string.IsNullOrEmpty(verifyUrl))
                {
                    Clipboard.SetText(verifyUrl);
                    try { Process.Start(verifyUrl); } catch { }
                }
                var reason = json["reason"]?.ToString() ?? "需要验证";
                MessageBox.Show($"{reason}\n验证链接: {verifyUrl}\n链接已复制到剪贴板并已在浏览器中打开，验证完成后请重新操作。", 
                    $"{contextName}需要验证", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
        }
        catch { /* 解析失败则回退到通用提示 */ }

        string decoded = Regex.Unescape(responseStr);
        MessageBox.Show($"{contextName}失败:\n{decoded}", $"{contextName}错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
    }

    private static string GenerateSauthString(string userId, string token, string deviceId)
    {
        var sauthDict = new Dictionary<string, string>
        {
            ["gameid"] = PROJECT_ID, ["login_channel"] = APP_CHANNEL, ["app_channel"] = APP_CHANNEL,
            ["platform"] = "pc", ["sdkuid"] = userId, ["sessionid"] = token,
            ["sdk_version"] = "4.2.0", ["udid"] = Guid.NewGuid().ToString("N").ToUpper(), ["deviceid"] = deviceId,
            ["aim_info"] = "{\"aim\":\"127.0.0.1\",\"country\":\"CN\",\"tz\":\"+0800\",\"tzid\":\"\"}"
        };
        return JsonConvert.SerializeObject(sauthDict, Formatting.None);
    }

    private static Dictionary<string, string> GetBaseParams() => new()
    {
        ["app_channel"] = APP_CHANNEL, ["app_mode"] = "2", ["app_type"] = "games",
        ["arch"] = "win_x64", ["cv"] = "c4.2.0", ["mcount_app_key"] = "EEkEEXLymcNjM42yLY3Bn6AO15aGy4yq",
        ["mcount_transaction_id"] = "0", ["process_id"] = "1000", ["sv"] = "10.0.22621",
        ["updater_cv"] = "c1.0.0", ["game_id"] = PROJECT_ID, ["gv"] = "c1.25.0"
    };

    private static string GenerateMac()
    {
        var bytes = new byte[6];
        RandomNumberGenerator.Create().GetBytes(bytes);
        return string.Join(":", Array.ConvertAll(bytes, b => b.ToString("x2")));
    }

    private static string AesEncryptHex(string plainText, string hexKey)
    {
        byte[] keyBytes = new byte[hexKey.Length / 2];
        for (int i = 0; i < keyBytes.Length; i++)
            keyBytes[i] = Convert.ToByte(hexKey.Substring(i * 2, 2), 16);
        
        using var aes = Aes.Create();
        aes.Key = keyBytes;
        aes.Mode = CipherMode.ECB;
        aes.Padding = PaddingMode.PKCS7;
        
        using var encryptor = aes.CreateEncryptor();
        byte[] plainBytes = Encoding.UTF8.GetBytes(plainText);
        byte[] cipherBytes = encryptor.TransformFinalBlock(plainBytes, 0, plainBytes.Length);
        
        return BitConverter.ToString(cipherBytes).Replace("-", "").ToLower();
    }

    private static string Md5Hash(string input)
    {
        using var md5 = MD5.Create();
        return BitConverter.ToString(md5.ComputeHash(Encoding.UTF8.GetBytes(input))).Replace("-", "").ToLower();
    }

    private static string Base64Encode(string input) => Convert.ToBase64String(Encoding.UTF8.GetBytes(input));
}

public enum SmsStatus { Success, UpstreamRequired, Failed }
public class SmsResult { public SmsStatus Status { get; set; } public string UpstreamContent { get; set; } public string UpstreamNumber { get; set; } public string ErrorMessage { get; set; } }
public class VerifyResult { public bool Success { get; set; } public string Ticket { get; set; } public string ErrorMessage { get; set; } }

public sealed class QrLoginSession
{
    public QrLoginSession(string uuid, int queryIntervalSeconds)
    {
        Uuid = uuid;
        QueryIntervalSeconds = queryIntervalSeconds;
    }

    public string Uuid { get; }
    public int QueryIntervalSeconds { get; }
}

public sealed class QrQueryResult
{
    public QrQueryResult(int status, string code)
    {
        Status = status;
        Code = code;
    }

    /// <summary>0 等待扫码，1 已扫码，2 已确认，其它值表示二维码失效。</summary>
    public int Status { get; }
    public string Code { get; }
}

using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows.Forms;

[assembly: AssemblyTitle("全家用紙查詢")]
[assembly: AssemblyDescription("全家用紙查詢與叫紙試算桌面啟動器")]
[assembly: AssemblyCompany("CardHome 卡之屋")]
[assembly: AssemblyProduct("卡之屋自備紙張庫存查詢系統")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace CardHomePaperLauncher
{
    static class Program
    {
        private const string DefaultBaseUrl = "https://mafia6248.github.io/cardhome-paper-stock/";
        private const string DefaultToken = "jielong_demo";

        [STAThread]
        static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            string cliUrl = null;
            string cliToken = null;
            bool forceConfig = false;
            bool forceBrowserTab = false;

            foreach (string rawArg in args)
            {
                if (string.IsNullOrWhiteSpace(rawArg)) continue;
                string arg = rawArg.Trim();
                if (arg.Equals("--config", StringComparison.OrdinalIgnoreCase) ||
                    arg.Equals("--reset", StringComparison.OrdinalIgnoreCase))
                {
                    forceConfig = true;
                }
                else if (arg.Equals("--browser", StringComparison.OrdinalIgnoreCase))
                {
                    forceBrowserTab = true;
                }
                else if (arg.Equals("--launch-ui", StringComparison.OrdinalIgnoreCase))
                {
                    // Supported for compatibility with CardHomeRemoteHelper shortcut style.
                }
                else if (arg.StartsWith("--url=", StringComparison.OrdinalIgnoreCase))
                {
                    cliUrl = arg.Substring(6).Trim().Trim('"');
                }
                else if (arg.StartsWith("--token=", StringComparison.OrdinalIgnoreCase))
                {
                    cliToken = arg.Substring(8).Trim().Trim('"');
                }
            }

            string exeDir = AppDomain.CurrentDomain.BaseDirectory;
            string localServerTxt = Path.Combine(exeDir, "server.txt");
            string userConfigDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "CardHomePaperStock");
            string userServerTxt = Path.Combine(userConfigDir, "server.txt");

            string targetUrl = null;

            if (!string.IsNullOrWhiteSpace(cliUrl))
            {
                targetUrl = BuildTargetUrl(cliUrl, cliToken);
            }
            else if (!string.IsNullOrWhiteSpace(cliToken))
            {
                targetUrl = BuildTargetUrl(DefaultBaseUrl, cliToken);
            }
            else if (!forceConfig)
            {
                // 1. Check server.txt next to the .exe (CardHomeRemoteHelper style)
                targetUrl = TryLoadUrlFromConfigFile(localServerTxt);
                // 2. Fallback to per-user saved config
                if (string.IsNullOrWhiteSpace(targetUrl))
                {
                    targetUrl = TryLoadUrlFromConfigFile(userServerTxt);
                }
            }

            // 3. Only show config dialog when explicitly requested via --config / --reset
            if (forceConfig)
            {
                string existing = TryReadRawFirstValue(localServerTxt) ?? TryReadRawFirstValue(userServerTxt) ?? DefaultToken;
                string inputVal;
                bool remember;
                if (!ShowConfigDialog(existing, out inputVal, out remember))
                {
                    return;
                }

                targetUrl = BuildTargetUrl(inputVal, null);
                if (remember && !string.IsNullOrWhiteSpace(inputVal))
                {
                    try
                    {
                        Directory.CreateDirectory(userConfigDir);
                        File.WriteAllText(userServerTxt, inputVal.Trim() + Environment.NewLine, new UTF8Encoding(false));
                    }
                    catch
                    {
                        // Ignore storage error and still launch
                    }
                }
            }
            else if (string.IsNullOrWhiteSpace(targetUrl))
            {
                // 4. Single-file default: launch immediately with built-in default token (no popup)
                targetUrl = BuildTargetUrl(DefaultBaseUrl, DefaultToken);
            }

            if (string.IsNullOrWhiteSpace(targetUrl))
            {
                return;
            }

            LaunchWebApp(targetUrl, forceBrowserTab);
        }

        private static string TryReadRawFirstValue(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                foreach (string line in File.ReadAllLines(path, Encoding.UTF8))
                {
                    string s = (line ?? "").Trim();
                    if (s.Length == 0 || s.StartsWith("#") || s.StartsWith(";")) continue;
                    return s;
                }
            }
            catch { }
            return null;
        }

        private static string TryLoadUrlFromConfigFile(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                string firstVal = null;
                string tokenVal = null;

                foreach (string line in File.ReadAllLines(path, Encoding.UTF8))
                {
                    string s = (line ?? "").Trim();
                    if (s.Length == 0 || s.StartsWith("#") || s.StartsWith(";")) continue;

                    if (s.StartsWith("url=", StringComparison.OrdinalIgnoreCase))
                    {
                        firstVal = s.Substring(4).Trim();
                    }
                    else if (s.StartsWith("token=", StringComparison.OrdinalIgnoreCase))
                    {
                        tokenVal = s.Substring(6).Trim();
                    }
                    else if (firstVal == null)
                    {
                        firstVal = s;
                    }
                }

                if (string.IsNullOrWhiteSpace(firstVal) && string.IsNullOrWhiteSpace(tokenVal))
                {
                    return null;
                }

                return BuildTargetUrl(firstVal ?? DefaultBaseUrl, tokenVal);
            }
            catch
            {
                return null;
            }
        }

        private static string BuildTargetUrl(string primaryInput, string extraToken)
        {
            string val = (primaryInput ?? "").Trim();
            if (string.IsNullOrWhiteSpace(val)) return null;

            string baseOrFullUrl;
            string tokenToAppend = string.IsNullOrWhiteSpace(extraToken) ? null : extraToken.Trim();

            if (val.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                val.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                baseOrFullUrl = val;
            }
            else
            {
                // User entered a bare token (e.g. "jielong_demo")
                baseOrFullUrl = DefaultBaseUrl;
                tokenToAppend = val;
            }

            if (!string.IsNullOrWhiteSpace(tokenToAppend) &&
                baseOrFullUrl.IndexOf("token=", StringComparison.OrdinalIgnoreCase) < 0)
            {
                string sep = baseOrFullUrl.Contains("?") ? "&" : "?";
                return baseOrFullUrl + sep + "token=" + Uri.EscapeDataString(tokenToAppend);
            }

            return baseOrFullUrl;
        }

        private static bool ShowConfigDialog(string initialValue, out string resultValue, out bool remember)
        {
            resultValue = null;
            remember = true;

            using (Form form = new Form())
            {
                form.Text = "全家用紙查詢 - 連線設定";
                form.Width = 500;
                form.Height = 275;
                form.FormBorderStyle = FormBorderStyle.FixedDialog;
                form.StartPosition = FormStartPosition.CenterScreen;
                form.MaximizeBox = false;
                form.MinimizeBox = false;
                form.BackColor = Color.White;
                form.Font = new Font("Microsoft JhengHei", 10f);

                Label titleLbl = new Label
                {
                    Text = "請輸入專屬查詢代碼（Token）或完整查詢網址：",
                    Left = 20,
                    Top = 18,
                    Width = 445,
                    AutoSize = false,
                    Font = new Font("Microsoft JhengHei", 10.5f, FontStyle.Bold),
                    ForeColor = Color.FromArgb(30, 58, 138)
                };

                TextBox inputBox = new TextBox
                {
                    Left = 20,
                    Top = 50,
                    Width = 445,
                    Text = initialValue ?? "",
                    Font = new Font("Microsoft JhengHei", 10.5f)
                };

                Label hintLbl = new Label
                {
                    Text = "範例：jielong_demo 或 https://mafia6248.github.io/cardhome-paper-stock/?token=...\n（也可放 server.txt 在此程式旁邊來覆蓋預設設定）",
                    Left = 20,
                    Top = 86,
                    Width = 445,
                    Height = 52,
                    Font = new Font("Microsoft JhengHei", 8.5f),
                    ForeColor = Color.FromArgb(100, 116, 139)
                };

                CheckBox chkRemember = new CheckBox
                {
                    Text = "記住此設定，下次雙擊直接開啟（加 --config 可重設）",
                    Left = 20,
                    Top = 146,
                    Width = 445,
                    Checked = true,
                    Font = new Font("Microsoft JhengHei", 9.5f)
                };

                Button btnOk = new Button
                {
                    Text = "開啟查詢",
                    Left = 275,
                    Top = 184,
                    Width = 95,
                    Height = 36,
                    BackColor = Color.FromArgb(37, 99, 235),
                    ForeColor = Color.White,
                    FlatStyle = FlatStyle.Flat,
                    Font = new Font("Microsoft JhengHei", 9.5f, FontStyle.Bold),
                    DialogResult = DialogResult.OK
                };
                btnOk.FlatAppearance.BorderSize = 0;

                Button btnCancel = new Button
                {
                    Text = "取消",
                    Left = 378,
                    Top = 184,
                    Width = 87,
                    Height = 36,
                    DialogResult = DialogResult.Cancel
                };

                form.Controls.Add(titleLbl);
                form.Controls.Add(inputBox);
                form.Controls.Add(hintLbl);
                form.Controls.Add(chkRemember);
                form.Controls.Add(btnOk);
                form.Controls.Add(btnCancel);
                form.AcceptButton = btnOk;
                form.CancelButton = btnCancel;

                if (form.ShowDialog() == DialogResult.OK)
                {
                    string v = (inputBox.Text ?? "").Trim();
                    if (string.IsNullOrWhiteSpace(v))
                    {
                        MessageBox.Show("請輸入專屬查詢代碼或完整網址。", "全家用紙查詢", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return false;
                    }
                    resultValue = v;
                    remember = chkRemember.Checked;
                    return true;
                }
            }
            return false;
        }

        private static string FindChromiumAppBrowser()
        {
            string pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

            string[] candidates = new string[]
            {
                Path.Combine(pf86, @"Microsoft\Edge\Application\msedge.exe"),
                Path.Combine(pf, @"Microsoft\Edge\Application\msedge.exe"),
                Path.Combine(localApp, @"Microsoft\Edge\Application\msedge.exe"),
                Path.Combine(pf, @"Google\Chrome\Application\chrome.exe"),
                Path.Combine(pf86, @"Google\Chrome\Application\chrome.exe"),
                Path.Combine(localApp, @"Google\Chrome\Application\chrome.exe")
            };

            foreach (string path in candidates)
            {
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                {
                    return path;
                }
            }
            return null;
        }

        private static void LaunchWebApp(string url, bool forceBrowserTab)
        {
            try
            {
                if (!forceBrowserTab)
                {
                    string browserExe = FindChromiumAppBrowser();
                    if (browserExe != null)
                    {
                        ProcessStartInfo psi = new ProcessStartInfo
                        {
                            FileName = browserExe,
                            Arguments = string.Format("--app=\"{0}\" --window-size=1220,860", url),
                            UseShellExecute = false
                        };
                        Process.Start(psi);
                        return;
                    }
                }

                // Fallback: open in default browser
                Process.Start(new ProcessStartInfo
                {
                    FileName = url,
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "無法開啟網頁，請確認網路或瀏覽器設定。\n\n目標網址：" + url + "\n錯誤訊息：" + ex.Message,
                    "全家用紙查詢",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }
    }
}

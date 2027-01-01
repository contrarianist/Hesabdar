using Microsoft.Extensions.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using System.Security.Cryptography;

namespace Hesabdar;

class MainForm : Form
{
    readonly WebView2 web = new() { Dock = DockStyle.Fill };
    readonly BackupRestoreService service;
    readonly WebApplication app;
    readonly string token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    readonly string root;
    string? dropped;
    bool closing, done, started;

    public MainForm(string root)
    {
        this.root = root;
        Text = "حسابدار";
        Size = new(1240, 820);
        MinimumSize = new(900, 620);
        Controls.Add(web);
        service = new(root, message => BeginInvoke(() => web.CoreWebView2?.PostWebMessageAsString(message)));
        app = LocalApi.Create(token, service, Pick, () => Interlocked.Exchange(ref dropped, null), Export, PickExcel);
        Shown += Start;
        FormClosing += Shutdown;
    }

    async void Start(object? sender, EventArgs e)
    {
        try
        {
            await app.StartAsync();
            var origin = new Uri(app.Urls.Single());
            Program.ConfigureWebViewLoader();
            await web.EnsureCoreWebView2Async(await CoreWebView2Environment.CreateAsync(null, Path.Combine(root,"WebView")));
            var core = web.CoreWebView2;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.AreBrowserAcceleratorKeysEnabled = false;
            core.NavigationStarting += (_, args) => args.Cancel = args.Uri != origin.AbsoluteUri;
            core.NewWindowRequested += (_, args) => args.Handled = true;
            core.AddWebResourceRequestedFilter(origin.AbsoluteUri + "api/*", CoreWebView2WebResourceContext.All);
            core.WebResourceRequested += (_, args) =>
            {
                if (origin.IsBaseOf(new Uri(args.Request.Uri)))
                    args.Request.Headers.SetHeader(LocalApi.Header, token);
            };
            core.WebMessageReceived += (_, args) =>
            {
                if (args.Source == origin.AbsoluteUri && args.AdditionalObjects.Count == 1 &&
                    args.AdditionalObjects[0] is CoreWebView2File file && File.Exists(file.Path))
                {
                    Interlocked.Exchange(ref dropped, file.Path);
                    core.PostWebMessageAsString("drop");
                }
            };
            await Task.Run(() => service.Sweep());
            web.Source = origin;
        }
        catch (Exception ex)
        {
            MessageBox.Show("راه‌اندازی برنامه ناموفق بود.\n" + ex.Message);
            started = true;
            Close();
        }
        finally { started = true; }
    }

    string? Pick() => (string?)Invoke(() =>
    {
        using var dialog = new OpenFileDialog { Filter = "همهٔ فایل‌ها|*.*", AddExtension = false };
        return dialog.ShowDialog(this) == DialogResult.OK ? dialog.FileName : null;
    });

    string? PickExcel(string filename) => (string?)Invoke(() =>
    {
        using var dialog = new SaveFileDialog { Filter = "Excel|*.xlsx", DefaultExt = "xlsx", FileName = filename };
        return dialog.ShowDialog(this) == DialogResult.OK ? dialog.FileName : null;
    });

    bool Export(string json) => (bool)Invoke(() =>
    {
        using var dialog = new SaveFileDialog { Filter = "JSON|*.json", FileName = "schema-export.json" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return false;
        File.WriteAllText(dialog.FileName, json);
        return true;
    });

    async void Shutdown(object? sender, FormClosingEventArgs e)
    {
        if (done) return;
        e.Cancel = true;
        if (closing || !started) return;
        closing = true;
        web.Enabled = false;
        try
        {
            await app.StopAsync(Timeout.InfiniteTimeSpan);
            await service.Close();
        }
        catch { MessageBox.Show("پاک‌سازی کامل نشد. در اجرای بعدی دوباره تلاش می‌شود."); }
        finally
        {
            await app.DisposeAsync();
            done = true;
            BeginInvoke(Close);
        }
    }
}

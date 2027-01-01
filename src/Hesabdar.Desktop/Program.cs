using Microsoft.Data.SqlClient;
using Microsoft.Web.WebView2.Core;
using System.Runtime.InteropServices;

namespace Hesabdar;

static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        if (args.Contains("--verify-runtime"))
        {
            try
            {
                VerifyRuntime();
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex);
                return 1;
            }
        }

        ApplicationConfiguration.Initialize();
        var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Hesabdar");
        Directory.CreateDirectory(root);
        try
        {
            using var lease = File.Open(Path.Combine(root, "session.lock"), FileMode.OpenOrCreate, FileAccess.Write, FileShare.None);
            Application.Run(new MainForm(root));
        }
        catch (IOException) { MessageBox.Show("پوشهٔ برنامه در دسترس نیست یا حسابدار باز است."); }
        return 0;
    }

    static string NativePath(string name)
    {
        var root = AppContext.BaseDirectory;
        var path = Path.Combine(root, name);
        if (File.Exists(path)) return path;

        var rid = "win-" + RuntimeInformation.ProcessArchitecture.ToString().ToLowerInvariant();
        path = Path.Combine(root, "runtimes", rid, "native", name);
        if (File.Exists(path)) return path;
        throw new DllNotFoundException($"Could not find {name} under {root} or runtimes/{rid}/native.");
    }

    internal static void ConfigureWebViewLoader()
    {
        var loader = NativePath("WebView2Loader.dll");
        CoreWebView2Environment.SetLoaderDllFolderPath(Path.GetDirectoryName(loader)!);
    }

    static void VerifyRuntime()
    {
        ConfigureWebViewLoader();
        // Exercise the SDK's native loader without starting a browser or requiring a profile.
        _ = CoreWebView2Environment.CompareBrowserVersions("1.0.0.0", "2.0.0.0");

        // SqlConnection defers native networking until Open. Check SNI without contacting a server.
        using var connection = new SqlConnection();
        var sni = NativeLibrary.Load(NativePath("Microsoft.Data.SqlClient.SNI.dll"));
        NativeLibrary.Free(sni);
    }
}

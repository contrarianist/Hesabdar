namespace Hesabdar;

static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();
        var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Hesabdar");
        Directory.CreateDirectory(root);
        try
        {
            using var lease = File.Open(Path.Combine(root, "session.lock"), FileMode.OpenOrCreate, FileAccess.Write, FileShare.None);
            Application.Run(new MainForm(root));
        }
        catch (IOException) { MessageBox.Show("پوشهٔ برنامه در دسترس نیست یا حسابدار باز است."); }
    }
}

using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("Fish Sea Live")]
[assembly: AssemblyDescription("Fish Sea Live game and host panel")]
[assembly: AssemblyProduct("Fish Sea Live")]
[assembly: AssemblyVersion("2.0.0.0")]

internal static class FishSeaLauncher
{
    private const string Payload = "FishSeaLive.Payload";
    private static readonly string AppFolder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"FishSeaLive");

    [STAThread]
    private static void Main()
    {
        using (var launch = new Mutex(false,@"Local\FishSeaLive.Launcher"))
        {
            bool first;
            try { first = launch.WaitOne(0); }
            catch (AbandonedMutexException) { first = true; }
            try
            {
                if (first) Run();
                else ShowExistingPanel();
            }
            catch (Exception error)
            {
                MessageBox.Show(error.Message,"Fish Sea Live",MessageBoxButtons.OK,MessageBoxIcon.Error);
            }
            finally
            {
                if (first) launch.ReleaseMutex();
            }
        }
    }

    private static void Run()
    {
        var assembly = Assembly.GetExecutingAssembly();
        string release = Path.Combine(AppFolder,"Releases",assembly.ManifestModule.ModuleVersionId.ToString("N"));
        Install(release);
        string launchId = Guid.NewGuid().ToString("N");
        string bridgeFolder = Path.Combine(release,"Bridge");
        int port = FreePort();
        var bridgeInfo = new ProcessStartInfo(Path.Combine(release,"Runtime","node.exe"),"server.js");
        bridgeInfo.WorkingDirectory = bridgeFolder;
        bridgeInfo.UseShellExecute = false;
        bridgeInfo.CreateNoWindow = true;
        bridgeInfo.EnvironmentVariables["FISH_SEA_PORT"] = port.ToString();
        bridgeInfo.EnvironmentVariables["FISH_SEA_LAUNCH_ID"] = launchId;
        bridgeInfo.EnvironmentVariables.Remove("NODE_OPTIONS");

        using (Process bridge = Process.Start(bridgeInfo))
        {
            try
            {
                var timeout = Stopwatch.StartNew();
                while (!CheckBridge(port,launchId))
                {
                    if (bridge.HasExited || timeout.ElapsedMilliseconds > 6000)
                        throw new InvalidOperationException("The host panel could not start on this PC.");
                    Thread.Sleep(125);
                }

                string gameFolder = Path.Combine(release,"Game");
                var gameInfo = new ProcessStartInfo(Path.Combine(gameFolder,"FishSeaLive.exe"));
                gameInfo.WorkingDirectory = gameFolder;
                gameInfo.UseShellExecute = false;
                gameInfo.EnvironmentVariables["FISH_SEA_PORT"] = port.ToString();
                using (Process game = Process.Start(gameInfo))
                {
                    File.WriteAllLines(Path.Combine(AppFolder,"host-session.txt"),new[] { port.ToString(),launchId });
                    OpenPanel(port);
                    game.WaitForExit();
                }
            }
            finally
            {
                if (bridge != null && !bridge.HasExited)
                {
                    try { bridge.Kill(); }
                    catch (InvalidOperationException) { }
                }
            }
        }
    }

    private static void Install(string release)
    {
        if (File.Exists(Path.Combine(release,"ready"))) return;
        // Extract once into a fresh folder, then publish the complete release.
        string staging = release + "-" + Guid.NewGuid().ToString("N");
        Directory.CreateDirectory(staging);
        string prefix = Path.GetFullPath(staging) + Path.DirectorySeparatorChar;
        using (Stream payload = Assembly.GetExecutingAssembly().GetManifestResourceStream(Payload))
        using (var archive = new ZipArchive(payload,ZipArchiveMode.Read))
        {
            foreach (ZipArchiveEntry entry in archive.Entries)
            {
                string target = Path.GetFullPath(Path.Combine(staging,entry.FullName));
                if (!target.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("The game package contains an invalid file path.");
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                entry.ExtractToFile(target);
            }
        }
        File.WriteAllText(Path.Combine(staging,"ready"),"");
        Directory.Move(staging,release);
    }

    private static int FreePort()
    {
        var listener = new TcpListener(IPAddress.Loopback,0);
        listener.Start();
        try { return ((IPEndPoint)listener.LocalEndpoint).Port; }
        finally { listener.Stop(); }
    }

    private static bool CheckBridge(int port,string launchId)
    {
        var request = (HttpWebRequest)WebRequest.Create("http://127.0.0.1:"+port+"/health");
        request.Proxy = null;
        request.Timeout = 550;
        request.ReadWriteTimeout = 550;
        try
        {
            using (var response = request.GetResponse())
            using (var reader = new StreamReader(response.GetResponseStream()))
                return reader.ReadToEnd().Contains("\"launcherId\":\""+launchId+"\"");
        }
        catch (WebException) { return false; }
    }

    private static void ShowExistingPanel()
    {
        string session = Path.Combine(AppFolder,"host-session.txt");
        for (int attempt = 0; attempt < 15; attempt++)
        {
            if (File.Exists(session))
            {
                string[] info = File.ReadAllLines(session);
                int port;
                Guid owner;
                if (info.Length == 2 && int.TryParse(info[0],out port) && port >= 1024 && port <= 65535 &&
                    Guid.TryParseExact(info[1],"N",out owner) && CheckBridge(port,info[1]))
                {
                    OpenPanel(port);
                    return;
                }
            }
            Thread.Sleep(150);
        }
        MessageBox.Show("Fish Sea Live is starting. Open it again to bring up the host panel.",
            "Fish Sea Live",MessageBoxButtons.OK,MessageBoxIcon.Information);
    }

    private static void OpenPanel(int port)
    {
        string url = "http://127.0.0.1:"+port+"/host";
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
        catch (System.ComponentModel.Win32Exception)
        {
            MessageBox.Show("Open this address in a browser: "+url,
                "Fish Sea Live host panel",MessageBoxButtons.OK,MessageBoxIcon.Information);
        }
    }
}

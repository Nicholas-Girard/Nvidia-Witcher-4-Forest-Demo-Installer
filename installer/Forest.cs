using System;
using System.IO;
using System.IO.Compression;
using System.Diagnostics;
using System.Drawing;
using System.Net;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

class Forest : Form {
    const string Url = "https://developer.download.nvidia.com/ProGraphics/nvpro-samples/forest_ray_tracing_assets_20261112.zip";
    readonly RadioButton dx = new RadioButton { Text="DirectX 12", Checked=true, AutoSize=true };
    readonly RadioButton vk = new RadioButton { Text="Vulkan", AutoSize=true };
    static string Binary(string dir,string api) {
        return Path.Combine(dir,api,api+"_forest_ray_tracing.exe");
    }
    const string InstallMarker = "nicholas-girard/forest-v1";
    static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"NicholasGirard","ForestRTX-v1");
    string Demo { get { return Binary(Root,dx.Checked?"dx12":"vk"); } }
    Button play = new Button(), options = new Button();
    Label status = new Label();
    ProgressBar bar = new ProgressBar();
    WebClient client;
    bool busy;
    static bool Owned(string dir) {
        if (!Directory.Exists(dir)) return false;
        if ((File.GetAttributes(dir) & FileAttributes.ReparsePoint)!=0) return false;
        string marker = Path.Combine(dir,".forest-install");
        return File.Exists(marker) && File.ReadAllText(marker)==InstallMarker;
    }
    static string Scene(string dir) {
        string[] scenes = Directory.GetFiles(dir,"*.nvforest",SearchOption.AllDirectories);
        if (scenes.Length==0) throw new InvalidDataException("Missing forest scene.");
        Array.Sort(scenes,StringComparer.OrdinalIgnoreCase);
        return scenes[0];
    }
    static void Install(string dir,string archive) {
        string stage=dir+".staging";
        if(Directory.Exists(dir)||Directory.Exists(stage)) throw new IOException("An existing folder blocks setup. Check "+dir+" and "+stage);
        Directory.CreateDirectory(stage);
        try {
            using(Stream s=Assembly.GetExecutingAssembly().GetManifestResourceStream("demo.zip"))
            using(ZipArchive z=new ZipArchive(s)) z.ExtractToDirectory(stage);
            if(!File.Exists(Binary(stage,"dx12")) || !File.Exists(Binary(stage,"vk"))) throw new InvalidDataException("Missing demo executable.");
            string assets=Path.Combine(stage,"assets");
            ZipFile.ExtractToDirectory(archive,assets);
            Scene(assets);
            File.WriteAllText(Path.Combine(stage,".forest-install"),InstallMarker);
            Directory.Move(stage,dir);
        } finally { if(Directory.Exists(stage)) Directory.Delete(stage,true); }
    }
    static void Remove(string dir) {
        if(!Owned(dir)) throw new IOException("This folder does not belong to the installer.");
        Directory.Delete(dir,true);
    }
    static bool Ask(string question) {
        return MessageBox.Show(question,"Forest / RTX",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
    }
    void RefreshState() {
        play.Text=Owned(Root)?"Launch demo":"Install and launch";
        status.Text=Owned(Root)?"Ready to launch. The first scene bake can take several minutes.":"One download for both demos. Select a renderer to launch first.";
        bar.Value=0;
    }
    Forest() {
        Text="Forest  /  RTX"; StartPosition=FormStartPosition.CenterScreen;
        ClientSize=new Size(554,310); FormBorderStyle=FormBorderStyle.FixedSingle; MaximizeBox=false;
        Font=new Font("Segoe UI",10); BackColor=Color.FromArgb(16,38,34); ForeColor=Color.White;
        Label title=new Label { Text="Forest ray tracing",Font=new Font("Segoe UI",22,FontStyle.Bold),AutoSize=true,Location=new Point(22,16) };
        Label note=new Label { Text="NVIDIA RTX   /   Driver 621.01+   /   Developer Mode   /   Resizable BAR",AutoSize=true,Location=new Point(27,70) };
        status.SetBounds(27,154,500,42); bar.SetBounds(30,202,494,6);
        play.SetBounds(29,233,315,44); options.SetBounds(358,233,166,44);
        foreach(Button b in new[]{play,options}) { b.FlatStyle=FlatStyle.Flat; b.FlatAppearance.BorderSize=0; }
        play.BackColor=Color.FromArgb(174,236,169); play.ForeColor=BackColor;
        options.BackColor=Color.FromArgb(42,73,65); options.Text="Options";
        dx.Location=new Point(30,108); vk.Location=new Point(157,108);
        dx.CheckedChanged+=delegate {
            note.Text=dx.Checked?"RTX   /   Driver 621.01+   /   Developer Mode   /   Resizable BAR":"RTX   /   Driver 616.92+   /   Required Vulkan extensions";
        };
        Controls.AddRange(new Control[]{title,note,dx,vk,status,bar,play,options});
        try {
            object mode=Microsoft.Win32.Registry.GetValue(
                @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\AppModelUnlock",
                "AllowDevelopmentWithoutDevLicense",0);
            if(Convert.ToInt32(mode)!=1) {
                vk.Checked=true;
                vk.Text="Vulkan (recommended with Developer Mode off)";
            }
        } catch(System.Security.SecurityException) {} catch(UnauthorizedAccessException) {}
        options.Click+=delegate {
            ContextMenuStrip menu=new ContextMenuStrip();
            menu.Items.Add("installer by nicholas-girard").Enabled=false;
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Uninstall demo...",null,delegate {
                try {
                    if(Ask("Uninstall both demos, downloaded assets, cache and any files you added inside this folder?\n\n"+Root+"\n\nThe launcher will remain available for reinstall.")) Remove(Root);
                    RefreshState();
                } catch(Exception ex) { MessageBox.Show(ex.Message); }
            }).Enabled=Owned(Root);
            menu.Show(options,0,options.Height);
        };
        play.Click+=async delegate { await RunDemo(); };
        FormClosing+=delegate(object sender,FormClosingEventArgs e) { if(busy) { e.Cancel=true; if(client!=null) client.CancelAsync(); } };
        RefreshState();

    }
    async Task RunDemo() {
        if(busy) return;
        busy=true; dx.Enabled=vk.Enabled=play.Enabled=options.Enabled=false;
        string zip=null;
        try {
            if(!Owned(Root)) {
                if(Directory.Exists(Root)) throw new IOException("Unrecognized installation folder. No files changed.\n"+Root);
                if(!Ask("Download the forest content pack from NVIDIA and install both demos?\n\n"+Url+"\n\nDestination: "+Root+"\n\nAllow 12 GB free during setup. The first launch builds a cache.")) return;
                Directory.CreateDirectory(Path.GetDirectoryName(Root));
                zip=Root+"."+Guid.NewGuid().ToString("N")+".zip";
                ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
                using(client=new WebClient()) {
                    client.DownloadProgressChanged+=delegate(object sender,DownloadProgressChangedEventArgs e) {
                        bar.Value=Math.Max(0,Math.Min(100,e.ProgressPercentage));
                        status.Text="Downloading from NVIDIA   /   "+(e.BytesReceived/1048576)+" MiB   /   Close to cancel";
                    };
                    await client.DownloadFileTaskAsync(new Uri(Url),zip);
                }
                client=null;
                status.Text="Extracting demo and forest assets...";
                bar.Style=ProgressBarStyle.Marquee;
                await Task.Run(()=>Install(Root,zip));
                File.Delete(zip);
            }
            string scene=Scene(Path.Combine(Root,"assets"));
            status.Text="Demo running. Close the demo to return to Options.";
            using(Process p=Process.Start(new ProcessStartInfo(Demo,"\""+scene+"\""){WorkingDirectory=Path.GetDirectoryName(Demo),UseShellExecute=false})) {
                await Task.Run(()=>p.WaitForExit());
                if(p.ExitCode!=0) MessageBox.Show("Demo exited with code "+p.ExitCode+". Check the requirements for the selected renderer.");
            }
        } catch(OperationCanceledException) { }
        catch(Exception ex) { MessageBox.Show(ex.Message,"Forest / RTX"); }
        finally {
            client=null;
            if(zip!=null) try { File.Delete(zip); } catch(IOException) {}
            busy=false; dx.Enabled=vk.Enabled=play.Enabled=options.Enabled=true; bar.Style=ProgressBarStyle.Blocks; RefreshState();
        }
    }
    [STAThread] public static int Main(string[] args) {
        if(args.Length==1 && args[0]=="--self-test") return Test();
        using(Mutex mutex=new Mutex(false,@"Local\NicholasGirardForestDemo")) {
            try { if(!mutex.WaitOne(0)) return 1; } catch(AbandonedMutexException) {}
            Application.EnableVisualStyles(); Application.Run(new Forest());
            mutex.ReleaseMutex();
        }
        return 0;
    }
    static int Test() {
        string tmp=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));
        string dest=Path.Combine(tmp,"demo"), zip=Path.Combine(tmp,"pack.zip");
        Directory.CreateDirectory(tmp);
        try {
            using(ZipArchive z=ZipFile.Open(zip,ZipArchiveMode.Create)) z.CreateEntry("wrong.txt");
            try { Install(dest,zip); return 2; } catch(InvalidDataException) {}
            if(Directory.Exists(dest)||Directory.Exists(dest+".staging")) return 3;
            using(ZipArchive z=ZipFile.Open(zip,ZipArchiveMode.Update)) z.CreateEntry("forest/test.nvforest");
            Install(dest,zip);
            if(!Owned(dest)||!File.Exists(Binary(dest,"vk")) || !File.Exists(Binary(dest,"dx12"))) return 4;
            try { Remove(tmp); return 5; } catch(IOException) {}
            Remove(dest);
            return Directory.Exists(dest)||!File.Exists(zip)?6:0;
        } finally { Directory.Delete(tmp,true); }
    }
}


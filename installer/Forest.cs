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
    Button dx=new Button { Text="DirectX 12" }, vk=new Button { Text="Vulkan" };
    string selected;
    static string Binary(string dir,string api) {
        return Path.Combine(dir,api,api+"_forest_ray_tracing.exe");
    }
    const string InstallMarker = "nicholas-girard/forest-v1";
    static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"NicholasGirard","ForestRTX-v1");
    string Demo { get { return Binary(Root,selected); } }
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
    static string Preference(string dir) { return Path.Combine(dir,"launcher.ini"); }
    static void Remember(string dir,string api) {
        if(!Owned(dir)||(api!="dx12"&&api!="vk")) return;
        File.WriteAllText(Preference(dir),"[Forest]\r\nRenderer="+api+"\r\n");
    }
    static string Resume(string dir) {
        if(!Owned(dir)||!File.Exists(Preference(dir))) return null;
        string api=null;
        foreach(string line in File.ReadAllLines(Preference(dir))) {
            if(line=="Renderer=dx12") api="dx12";
            if(line=="Renderer=vk") api="vk";
        }
        if(api==null||!File.Exists(Binary(dir,api))) return null;
        string assets=Path.Combine(dir,"assets");
        if(!Directory.Exists(assets)||Directory.GetFiles(assets,"*.nvforest",SearchOption.AllDirectories).Length==0) return null;
        return api;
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
        bool installed=Owned(Root);
        play.Visible=!installed;
        play.Text="Download assets";
        status.Text=installed?"Choose a renderer to launch. The first scene bake can take several minutes.":"One asset download for both demos. Select a renderer during setup.";
        bar.Value=0;
    }
    void OfferRemoval() {
        if(Ask("installer created by nicholas-girard\nAll rights to NVIDIA-owned content belong to NVIDIA.\nThird-party components retain their respective licenses.\n\nUninstall both forest demos, assets and cache? This also deletes any files you added to the folder below.\\n\\n"+Root+"\\n\\nChoose No to keep the installation. The launcher stays available either way.")) {
            Remove(Root);
            selected=null; dx.Text="DirectX 12"; vk.Text="Vulkan";
            dx.BackColor=vk.BackColor=Color.FromArgb(42,73,65);
        }
    }
    async void Choose(object sender,EventArgs e) {
        selected=sender==dx?"dx12":"vk";
        dx.BackColor=sender==dx?Color.FromArgb(28,125,82):Color.FromArgb(42,73,65);
        vk.BackColor=sender==vk?Color.FromArgb(28,125,82):Color.FromArgb(42,73,65);
        dx.Text=sender==dx?"DirectX 12  /  Selected":"DirectX 12";
        vk.Text=sender==vk?"Vulkan  /  Selected":"Vulkan";
        if(!busy) await RunDemo();
    }
    Forest() {
        Text="Forest  /  RTX"; StartPosition=FormStartPosition.CenterScreen;
        ClientSize=new Size(554,326); FormBorderStyle=FormBorderStyle.FixedSingle; MaximizeBox=false;
        Font=new Font("Segoe UI",10); BackColor=Color.FromArgb(16,38,34); ForeColor=Color.White;
        Label title=new Label { Text="Forest ray tracing",Font=new Font("Segoe UI",22,FontStyle.Bold),AutoSize=true,Location=new Point(22,14) };
        Label note=new Label { Text="DX12 requires driver 621.01+, Developer Mode and Resizable BAR.\\nVulkan requires driver 616.92+ and compatible RTX hardware.",AutoSize=true,Location=new Point(27,66) };
        dx.SetBounds(30,119,240,44); vk.SetBounds(284,119,240,44);
        status.SetBounds(27,179,500,42); bar.SetBounds(30,225,494,10);
        play.SetBounds(30,255,310,44); options.SetBounds(358,255,166,44);
        foreach(Button b in new[]{play,options,dx,vk}) {
            b.FlatStyle=FlatStyle.Flat; b.FlatAppearance.BorderSize=0;
            b.BackColor=Color.FromArgb(42,73,65);
        }
        options.Text="Options";
        Controls.AddRange(new Control[]{title,note,dx,vk,status,bar,play,options});
        dx.Click+=Choose; vk.Click+=Choose;
        try {
            object mode=Microsoft.Win32.Registry.GetValue(
                @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\AppModelUnlock",
                "AllowDevelopmentWithoutDevLicense",0);
            if(Convert.ToInt32(mode)!=1) note.Text="Developer Mode is off. Try Vulkan first (driver 616.92+).\\nDX12 requires Developer Mode, Resizable BAR and driver 621.01+.";
        } catch(System.Security.SecurityException) {} catch(UnauthorizedAccessException) {}
        options.Click+=delegate {
            ContextMenuStrip menu=new ContextMenuStrip();
            menu.Items.Add("installer by nicholas-girard").Enabled=false;
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Uninstall demo...",null,delegate {
                try {
                    OfferRemoval();
                    RefreshState();
                } catch(Exception ex) { MessageBox.Show(ex.Message); }
            }).Enabled=Owned(Root);
            menu.Show(options,0,options.Height);
        };
        Shown+=async delegate {
            try {
                if(!Owned(Root)) { await RunDemo(); return; }
                if((ModifierKeys & Keys.Shift)!=0) return;
                selected=Resume(Root);
                if(selected!=null) await RunDemo();
            } catch(Exception ex) { MessageBox.Show(ex.Message,"Forest / RTX"); }
        };
        play.Click+=async delegate { if(client!=null) client.CancelAsync(); else await RunDemo(); };
        FormClosing+=delegate(object sender,FormClosingEventArgs e) { if(busy) { e.Cancel=true; if(client!=null) client.CancelAsync(); } };
        RefreshState();

    }
    async Task RunDemo() {
        if(busy) return;
        busy=true; play.Enabled=options.Enabled=false;
        string zip=null;
        try {
            if(!Owned(Root)) {
                if(Directory.Exists(Root)) throw new IOException("Unrecognized installation folder. No files changed.\n"+Root);
                if(!Ask("Download the forest content pack from NVIDIA and install both demos?\n\n"+Url+"\n\nDestination: "+Root+"\n\nAllow 12 GB free during setup. The first launch builds a cache.")) return;
                Directory.CreateDirectory(Path.GetDirectoryName(Root));
                zip=Root+"."+Guid.NewGuid().ToString("N")+".zip";
                ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
                status.Text="Choose DirectX 12 or Vulkan while the assets download.";
                play.Text="Cancel download"; play.Enabled=true;
                using(client=new WebClient()) {
                    client.DownloadProgressChanged+=delegate(object sender,DownloadProgressChangedEventArgs e) {
                        bar.Style=e.TotalBytesToReceive>0?ProgressBarStyle.Blocks:ProgressBarStyle.Marquee;
                        bar.Value=Math.Max(0,Math.Min(100,e.ProgressPercentage));
                        status.Text="Downloading from NVIDIA   /   "+(e.BytesReceived/1048576)+" MiB"+(e.TotalBytesToReceive>0?"   /   "+bar.Value+"%":"")+"\\n"+(selected==null?"Choose a renderer above.":"Your selection will launch when ready.");
                    };
                    await client.DownloadFileTaskAsync(new Uri(Url),zip);
                }
                client=null;
                play.Enabled=false; status.Text="Extracting demo and forest assets...";
                bar.Style=ProgressBarStyle.Marquee;
                await Task.Run(()=>Install(Root,zip));
                File.Delete(zip);
            }
            if(selected==null) return;
            dx.Enabled=vk.Enabled=play.Enabled=false;
            bar.Style=ProgressBarStyle.Blocks; bar.Value=100;
            string scene=Scene(Path.Combine(Root,"assets"));
            status.Text="Demo running. Close the demo to return to Options.";
            using(Process p=Process.Start(new ProcessStartInfo(Demo,"\""+scene+"\""){WorkingDirectory=Path.GetDirectoryName(Demo),UseShellExecute=false})) {
                await Task.Run(()=>p.WaitForExit());
                if(p.ExitCode==0) {
                    WindowState=FormWindowState.Normal;
                    Activate();
                    try { Remember(Root,selected); }
                    catch(Exception ex) { MessageBox.Show("Unable to save renderer preference: "+ex.Message); }
                    OfferRemoval();
                }
                else MessageBox.Show("Demo exited with code "+p.ExitCode+". Check the requirements for the selected renderer.");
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
            if(Resume(dest)!=null) return 7;
            foreach(string api in new[]{"dx12","vk"}) {
                Remember(dest,api);
                if(Resume(dest)!=api) return 8;
            }
            File.WriteAllText(Preference(dest),"Renderer=other.exe");
            if(Resume(dest)!=null) return 9;
            Remember(dest,"vk");
            File.Delete(Binary(dest,"vk"));
            if(Resume(dest)!=null) return 10;
            Remember(dest,"dx12");
            File.Delete(Scene(Path.Combine(dest,"assets")));
            if(Resume(dest)!=null) return 11;
            Remove(dest);
            return Directory.Exists(dest)||!File.Exists(zip)?6:0;
        } finally { Directory.Delete(tmp,true); }
    }
}


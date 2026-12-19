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
    const string DxNotice="(Requires Admin Approval for Windows Developer Mode)";
    const string DxCaption="DirectX 12\n"+DxNotice;
    Button dx=new Button { Text=DxCaption }, vk=new Button { Text="Vulkan (recommended)" };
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
        if(Ask("installer created by nicholas-girard\nAll rights to NVIDIA-owned content belong to NVIDIA.\nThird-party components retain their respective licenses.\n\nUninstall both forest demos, assets and cache? This also deletes any files you added to the folder below.\n\n"+Root+"\n\nChoose No to keep the installation. The launcher stays available either way.")) {
            Remove(Root);
            selected=null; dx.Text=DxCaption; vk.Text="Vulkan (recommended)";
            dx.BackColor=vk.BackColor=Color.FromArgb(42,73,65);
        }
    }
    async void Choose(object sender,EventArgs e) {
        if(sender==dx) {
            // A download may complete while the Settings dialog is open.
            // Clear any prior choice so it cannot launch behind the prompt.
            selected=null;
            vk.Text="Vulkan (recommended)"; dx.Text=DxCaption;
            dx.BackColor=vk.BackColor=Color.FromArgb(42,73,65);
            if(!CheckDx()) return;
        }
        selected=sender==dx?"dx12":"vk";
        dx.BackColor=sender==dx?Color.FromArgb(28,125,82):Color.FromArgb(42,73,65);
        vk.BackColor=sender==vk?Color.FromArgb(28,125,82):Color.FromArgb(42,73,65);
        dx.Text=sender==dx?"DirectX 12  /  Selected\n"+DxNotice:DxCaption;
        vk.Text=sender==vk?"Vulkan  /  Selected":"Vulkan (recommended)";
        if(!busy) await RunDemo();
    }
    static bool NeedsSettings(string api,string mode) {
        return api=="dx12" && mode!="enabled";
    }
    bool CheckDx() {
        if(!NeedsSettings("dx12",DeveloperMode())) return true;
        using(Form prompt=new Form { Text="DirectX 12 | Windows Developer Mode",StartPosition=FormStartPosition.CenterParent,
              ClientSize=new Size(514,218),Font=Font,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false })
        using(var timer=new System.Windows.Forms.Timer { Interval=900 }) {
            Label message=new Label { Text="DirectX 12 needs Windows Developer Mode. Open Settings, turn it on and approve any Windows prompt. This system-wide setting stays on after you quit or uninstall the demo.\n\nThe launcher will detect the change and continue. You can go back and choose Vulkan without changing Windows settings." };
            message.SetBounds(18,15,478,135);
            Button open=new Button { Text="Open Windows Settings" };
            Button cancel=new Button { Text="Back to launcher",DialogResult=DialogResult.Cancel };
            open.SetBounds(18,164,232,38); cancel.SetBounds(264,164,232,38);
            prompt.Controls.AddRange(new Control[]{message,open,cancel});
            prompt.CancelButton=cancel;
            open.Click+=delegate {
                try { Process.Start(new ProcessStartInfo("ms-settings:developers"){UseShellExecute=true}); }
                catch(Exception) { MessageBox.Show(prompt,"Search for Developer Mode in Windows Settings."); }
            };
            timer.Tick+=delegate {
                if(!NeedsSettings("dx12",DeveloperMode())) prompt.DialogResult=DialogResult.OK;
            };
            timer.Start();
            return prompt.ShowDialog(this)==DialogResult.OK;
        }
    }
    static string DeveloperMode() {
        try {
            const string key="AllowDevelopmentWithoutDevLicense";
            object policy=Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\Appx",key,null);
            object value=policy??Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\AppModelUnlock",key,0);
            return Convert.ToInt32(value)==1?"enabled":"not enabled";
        } catch(Exception) { return "unknown"; }
    }
    static string RuntimeProblem(string dir) {
        foreach(string file in new[]{"D3D12Core.dll","d3d12SDKLayers.dll"}) {
            string path=Path.Combine(dir,"D3D12",file);
            if(!File.Exists(path)) return "Missing "+file+".";
            if(FileVersionInfo.GetVersionInfo(path).FileMinorPart!=722) return file+" does not match SDK 722.";
        }
        return "";
    }
    static string Diagnose(string log,string mode,string runtime) {
        if(runtime!="") return runtime+" Restore the packaged D3D12 folder or reinstall the demo.";
        string lower=log.ToLowerInvariant();
        if(lower.Contains("0x887e0003")||lower.Contains("d3d12enableexperimentalfeatures failed"))
            return (lower.Contains("0x887e0003")?"0x887E0003: Windows rejected the Agility SDK configuration. ":"Failed to enable experimental DX12 features. ")+
                "The SDK 722 files are present. "+(mode=="enabled"?"Check Windows updates, driver 621.01+ and preview feature support.":"Check Developer Mode in Windows Settings. The preview SDK requires it.");
        if(lower.Contains("gpu upload heap is not available")) return "The GPU upload heap is unavailable. Check Resizable BAR in NVIDIA System Information.";
        if(lower.Contains("partitioned tlas and cluster acceleration structures are not available")) return "The driver or SDK lacks required terrain features. Check Developer Mode and NVIDIA driver 621.01+.";
        if(lower.Contains("out of memory")||lower.Contains("e_outofmemory")) return "Allocation failed. Close other GPU-intensive applications and retry.";
        return "Check the latest renderer output below. You can switch renderers without reinstalling.";
    }
    static string NativeLog(string dir,string api) {
        return Path.Combine(dir,"log_"+api+"_forest_ray_tracing.txt");
    }
    static string FreshTail(string file,DateTime before) {
        try {
            if(!File.Exists(file)||File.GetLastWriteTimeUtc(file)==before) return "";
            using(FileStream f=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite)) {
                f.Position=Math.Max(0,f.Length-16384);
                using(StreamReader reader=new StreamReader(f)) return reader.ReadToEnd();
            }
        } catch(IOException) { return ""; } catch(UnauthorizedAccessException) { return ""; }
    }
    void Failure(int code,string file,DateTime before) {
        string tail=FreshTail(file,before);
        string dir=Path.GetDirectoryName(Demo);
        string mode=DeveloperMode();
        string reason=selected=="dx12"?Diagnose(tail,mode,RuntimeProblem(dir)):"Check NVIDIA driver 616.92+ and Vulkan extension support.";
        string report=(selected=="dx12"?"DirectX 12":"Vulkan")+" exited with code "+code+
            "\r\n\r\n"+reason+"\r\n\r\nWindows Developer Mode: "+mode+"\r\n"+DateTime.Now.ToString("s")+
            "\r\n"+(tail==""?"No new renderer log was found.":file+"\r\n\r\n"+tail);
        string save=Path.Combine(Root,"last-failure.txt");
        try { File.WriteAllText(save,report); report+="\r\n\r\nSaved locally: "+save; }
        catch(Exception) { report+="\r\nCould not save this report."; }
        using(Form dialog=new Form { Text="Forest | Launch diagnostics",StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(640,400),Font=Font }) {
            TextBox box=new TextBox { Multiline=true, ReadOnly=true, ScrollBars=ScrollBars.Vertical,Text=report, Dock=DockStyle.Fill };
            FlowLayoutPanel row=new FlowLayoutPanel { Dock=DockStyle.Bottom,Height=48 };
            Button close=new Button { Text="Back to launcher",AutoSize=true,DialogResult=DialogResult.Cancel };
            Button copy=new Button { Text="Copy report",AutoSize=true };
            copy.Click+=delegate { try { Clipboard.SetText(report); copy.Text="Copied"; } catch(Exception) { box.SelectAll(); box.Focus(); } };
            row.Controls.Add(close); row.Controls.Add(copy);
            if(selected=="dx12") {
                Button settings=new Button { Text="Developer settings",AutoSize=true };
                settings.Click+=delegate { try { Process.Start(new ProcessStartInfo("ms-settings:developers"){UseShellExecute=true}); } catch(Exception) { MessageBox.Show("Search Windows Settings for Developer Mode."); } };
                row.Controls.Add(settings);
            }
            dialog.Controls.Add(box); dialog.Controls.Add(row); dialog.CancelButton=close;
            dialog.Shown+=delegate { box.Select(0,0); box.ScrollToCaret(); };
            dialog.ShowDialog(this);
        }
    }
    Forest() {
        Text="Forest  /  RTX"; StartPosition=FormStartPosition.CenterScreen;
        ClientSize=new Size(554,370); FormBorderStyle=FormBorderStyle.FixedSingle; MaximizeBox=false;
        Font=new Font("Segoe UI",10); BackColor=Color.FromArgb(16,38,34); ForeColor=Color.White;
        Label title=new Label { Text="Forest ray tracing",Font=new Font("Segoe UI",22,FontStyle.Bold),AutoSize=true,Location=new Point(22,14) };
        Label note=new Label { Text="DX12 requires driver 621.01+, Developer Mode and Resizable BAR.\nVulkan requires driver 616.92+ and compatible RTX hardware.",AutoSize=true,Location=new Point(27,66) };
        vk.SetBounds(30,119,198,86); dx.SetBounds(240,119,284,86);
        status.SetBounds(27,221,500,42); bar.SetBounds(30,267,494,10);
        play.SetBounds(30,297,310,44); options.SetBounds(358,297,166,44);
        foreach(Button b in new[]{play,options,dx,vk}) {
            b.FlatStyle=FlatStyle.Flat; b.FlatAppearance.BorderSize=0;
            b.BackColor=Color.FromArgb(42,73,65);
        }
        vk.BackColor=Color.FromArgb(28,125,82);
        options.Text="Options";
        Controls.AddRange(new Control[]{title,note,dx,vk,status,bar,play,options});
        dx.Click+=Choose; vk.Click+=Choose;

        options.Click+=delegate {
            ContextMenuStrip menu=new ContextMenuStrip();
            menu.Items.Add("installer by nicholas-girard").Enabled=false;
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("DirectX 12 "+DxNotice,null,delegate { Choose(dx,EventArgs.Empty); });
            menu.Items.Add("Vulkan (recommended)",null,delegate { Choose(vk,EventArgs.Empty); });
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
                        status.Text="Downloading from NVIDIA   /   "+(e.BytesReceived/1048576)+" MiB"+(e.TotalBytesToReceive>0?"   /   "+bar.Value+"%":"")+"\n"+(selected==null?"Choose a renderer above.":"Your selection will launch when ready.");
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
            if(selected=="dx12" && !CheckDx()) { selected=null; return; }
            dx.Enabled=vk.Enabled=play.Enabled=false;
            bar.Style=ProgressBarStyle.Blocks; bar.Value=100;
            string scene=Scene(Path.Combine(Root,"assets"));
            status.Text="Demo running. Close the demo to return to Options.";
            string log=NativeLog(Path.GetDirectoryName(Demo),selected);
            DateTime before=File.GetLastWriteTimeUtc(log);
            using(Process p=Process.Start(new ProcessStartInfo(Demo,"\""+scene+"\""){WorkingDirectory=Path.GetDirectoryName(Demo),UseShellExecute=false})) {
                await Task.Run(()=>p.WaitForExit());
                if(p.ExitCode==0) {
                    WindowState=FormWindowState.Normal;
                    Activate();
                    try { Remember(Root,selected); }
                    catch(Exception ex) { MessageBox.Show("Unable to save renderer preference: "+ex.Message); }
                    OfferRemoval();
                }
                else Failure(p.ExitCode,log,before);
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
            if(!Diagnose("0x887e0003","not enabled","").Contains("Developer Mode")) return 12;
            if(!Diagnose("GPU upload heap is not available","enabled","").Contains("Resizable BAR")) return 13;
            if(!Diagnose("0x887E0003","enabled","Missing D3D12Core.dll.").StartsWith("Missing")) return 14;
            string log=NativeLog(dest,"dx12");
            File.WriteAllText(log,"0x887E0003");
            if(FreshTail(log,File.GetLastWriteTimeUtc(log))!=""||FreshTail(log,DateTime.MinValue)!="0x887E0003") return 15;
            if(NeedsSettings("vk","not enabled") || NeedsSettings("vk","unknown") ||
               NeedsSettings("dx12","enabled") || !NeedsSettings("dx12","not enabled") ||
               !NeedsSettings("dx12","unknown")) return 16;
            Remove(dest);
            return Directory.Exists(dest)||!File.Exists(zip)?6:0;
        } finally { Directory.Delete(tmp,true); }
    }
}


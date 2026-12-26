using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace LaneScout {
internal partial class Scout:Window {
    long me=Data.Me(), active;
    string path=Data.LogFile(),status="",lastHud="",readerFile="";
    bool review,busy,closed,hasReader,addonsEnabled,accountOverride;
    int version,polls,session;
    bool running,currentLog,stale,readerSeen;
    long gameStart,launchRequested;
    void CheckSession(){
        long start=0;
        foreach(var p in Process.GetProcessesByName("deadlock")){
            using(p){try{start=Math.Max(start,(long)(p.StartTime.ToUniversalTime()-Data.Epoch).TotalSeconds);}catch{}}
        }
        if(start!=gameStart){
            gameStart=start;log=new LogReader();ReadInstall();
            if(start>0&&!accountOverride)me=Data.Me();
        }
        running=start>0;
    }
    void LaunchGame(){
        try{
            CheckSession();
            if(running){Message("Deadlock is already running. Close it before relaunching with logging.");return;}
            var steam=Convert.ToString(Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamExe",""));
            ReadInstall();
            if(!hasReader||!addonsEnabled){Message("The swap reader needs setup. Try again.");return;}
            if(!Data.SteamPath(steam)){
                Message("Couldn’t verify Steam’s local installation. Add -condebug to Deadlock's launch options and start it from Steam.");return;
            }
            using(var locked=new FileStream(steam,FileMode.Open,FileAccess.Read,FileShare.Read)){
                if(!SteamTrust.Verified(steam,locked)){
                    Message("Couldn’t verify Valve’s signature. Start Steam yourself with -condebug for Deadlock.");return;
                }
                Process.Start(new ProcessStartInfo(steam,"-applaunch 1422450 -condebug"){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(steam)});
            }
            launchRequested=Data.Now;status="";Redraw();
        }catch{Message("Couldn't launch Deadlock. Start it from Steam with -condebug.");}
    }
    Board board;
    Result stats;
    LiveSession live;
    LogReader log=new LogReader();
    DispatcherTimer poll=new DispatcherTimer();
    Dictionary<string,Result> cache=new Dictionary<string,Result>();
    readonly Dictionary<string,Task<Result>> loading=new Dictionary<string,Task<Result>>();
    [STAThread] public static void Main(string[] args){
        bool first;
        using(var instance=new System.Threading.Mutex(false,@"Local\LaneScout.Desktop",out first)){
            if(!first){MessageBox.Show("Lane Scout is already running. Use Alt+Tab to open it.","Lane Scout");return;}
            Data.Init();
            new Application().Run(new Scout());
        }
    }
    public Scout(){
        SetupStyle();ReadInstall();Redraw();
        poll.Interval=TimeSpan.FromMilliseconds(350);
        poll.Tick+=delegate {Tick();}; Loaded+=delegate {Tick();poll.Start();};
        Closed+=delegate{closed=true;poll.Stop();if(live!=null)live.Dispose();};
    }
    void Ui(Action fn){if(!closed)Dispatcher.BeginInvoke(fn);}
    void Message(string s){if(s==status)return;status=s;Redraw();}
    void Tick() {
        try{
            bool priorRunning=running,priorReady=readerSeen,priorLog=currentLog,priorStale=stale,priorStarted=log.Started;
            if(polls%5==0)CheckSession();
            if(settingUp)return;
            if(launchRequested!=0&&(running||Data.Now-launchRequested>40)){
                launchRequested=0;
                if(!running&&board==null&&!busy)Message("Deadlock hasn’t opened yet. Check Steam or try again.");
            }
            bool changed=running&&log.Scan(path);
            currentLog=running&&log.Newest>=gameStart-1&&log.Newest<=Data.Now+60;
            stale=running&&!currentLog&&Data.Now-gameStart>=20;
            readerSeen=currentLog&&log.ReadyAt>=gameStart-1;
            if(!running||!currentLog||(log.Id!=0&&log.Start<gameStart-2))log.Clear();
            if(active==0&&board==null&&(priorRunning!=running||priorLog!=currentLog||priorStale!=stale||priorReady!=readerSeen)){
                if(!busy)status="";
                Redraw();
            }
            if(++polls%10==0&&active==0&&me==0){
                me=Data.Me();
                if(me!=0){
                    if(String.IsNullOrEmpty(path)){path=Data.LogFile();ReadInstall();}
                    changed=true;Redraw();
                }
            }
            if(me==0)return;
            if(log.Id!=0&&(Data.Now-log.Start>9000||Data.Now-log.Start< -120))log.Clear();
            if(log.Id!=active){
                if(live!=null){live.Dispose();live=null;}
                session++;active=log.Id;lastHud="";if(active!=0)page=View.Main;cache.Clear();
                version++;busy=false;
                if(active!=0){
                    board=null;stats=null;status="";
                    review=false;Redraw();
                }else{
                    if(board!=null){board.Historical=true;review=true;}else review=false;
                    status="";Redraw();
                }
            }
            if(changed&&active!=0&&log.HasBridge&&!log.Started) {
                var b=log.Bridge(me,true);
                if(b!=null){
                    string sig=b.Signature+"|"+String.Join("/",b.Enemies.Select(p=>p.Name));
                    if(lastHud!=sig){lastHud=sig;FromHud(b);}
                }
            }
            // Prefer the local reader. Avoid public match lookups once it has all six players.
            if(active!=0&&!log.Started&&live==null&&!HasCompleteHud())StartFeeds(active,log.Start);
            if(log.Started&&active!=0&&!priorStarted) {
                if(live!=null){live.Dispose();live=null;}
                if(board==null)status="";
                Redraw();
            }
        }catch(IOException){Message("Waiting for the game log to become readable.");}
        catch(UnauthorizedAccessException){Message("Can't read console.log. Check its location in Settings.");}
        catch(Exception){Message("Couldn't read that update. Waiting for the next one.");}
    }
    bool HasCompleteHud(){
        return board!=null&&board.Source.StartsWith("Swap HUD")&&board.Paired&&board.Complete;
    }
    void StartFeeds(long id,long start){
        int token=session;
        live=new LiveSession(me,id,start,b=>Ui(delegate{
            if(id!=active||log.Started||token!=session)return;
            if(HasCompleteHud())return;
            if(!b.ReconcileWith(board))return;
            if(board!=null&&board.Signature==b.Signature)return;
            Load(b);
        }),msg=>Ui(delegate{if(token==session&&id==active&&board==null&&!log.Started&&!readerSeen)Message(msg);}));
        live.Begin();
    }
    void FromHud(Board b){
        if(active!=b.Match||closed)return;
        if(b.Enemies.Any(p=>p.Id<=0)){
            // Reuse only IDs confirmed for this match and hero. Never search by name.
            if(board!=null&&board.Complete&&SameHeroes(board,b)&&b.Enemies.All(p=>p.Id<=0||board.Enemies.Any(q=>q.Id==p.Id&&q.HeroId==p.HeroId))){
                foreach(var p in b.Enemies)p.Id=board.Enemies.First(x=>x.HeroId==p.HeroId).Id;
                b.Source="Swap HUD + public profiles";if(b.EnemySide<0)b.EnemySide=board.EnemySide;
            }
        }
        if(b.Enemies.Select(p=>p.Id).Distinct().Count()!=6)return;
        if(board!=null&&board.Paired&&!b.Paired&&SameHeroes(board,b)){
            if(board.Source.StartsWith("Swap HUD"))return;
            foreach(var p in b.Enemies)p.Lane=board.Enemies.First(q=>q.HeroId==p.HeroId).Lane;
            b.Source=board.Source;
        }
        if(board!=null&&board.Signature==b.Signature&&board.Source==b.Source&&!busy)return;
        Load(b);
    }
    bool SameHeroes(Board a,Board b){return a.Match==b.Match&&a.Enemies.All(p=>b.Enemies.Any(q=>q.HeroId==p.HeroId));}
    string Code(Board b){return b.Match+"-"+String.Join(",",b.Enemies.OrderBy(p=>p.Id).Select(p=>p.Id+"/"+p.HeroId));}
    async void Load(Board b){
        string code=Code(b);
        // Reuse a partial result on lane-only changes while the display stats load.
        if(board==null||stats==null||Code(board)!=code)stats=Result.Empty(b);
        int ticket=++version;board=b;busy=true;review=b.Historical;
        if(live!=null&&HasCompleteHud()){live.Dispose();live=null;}
        status="";
        try{
            Result r;
            if(!cache.TryGetValue(code,out r)){
                Redraw();
                Task<Result> job;
                if(!loading.TryGetValue(code,out job)){
                    var snapshot=b.Copy();
                    int token=session;
                    job=Task.Run(()=>Feeds.Analyze(snapshot,partial=>Ui(delegate{
                        // A lane change can reuse this request, a new roster cannot.
                        if(!closed&&busy&&token==session&&board!=null&&Code(board)==code){
                            stats=partial;Redraw();
                        }
                    })));
                    loading[code]=job;
                }
                try {r=await job;}
                finally {
                    Task<Result> pending;
                    if(loading.TryGetValue(code,out pending)&&pending==job)loading.Remove(code);
                }
                if(ticket!=version||closed)return;
                if(r.By.Values.Any(x=>x.Rated))cache[code]=r;
            }
            if(ticket!=version||closed)return;
            foreach(var p in b.Enemies)if(p.Name==""&&r.By.ContainsKey(p.Id))p.Name=r.By[p.Id].Name;
            stats=r;busy=false;
            status=r.Note;
            if(b.Enemies.Any(p=>p.Id<=0))status="Some profiles couldn’t be identified.";
            else if(b.Source=="Original lanes")status="Original lanes only. Swaps may be missing.";
            Redraw();
        }catch(Exception e){if(ticket==version){busy=false;status=Feeds.Reason(e);Redraw();}}
    }
    async void Recent(){
        if(active!=0||me==0)return;
        var ticket=++version;busy=true;board=null;stats=null;review=true;status="";Redraw();
        try{
            var id=log.Last;
            var b=await Task.Run(delegate{try{return Feeds.Last(me,id);}catch{if(id!=0)return Feeds.Last(me,0);throw;}});
            if(ticket==version&&!closed)Load(b);
        }catch(Exception e){if(ticket==version){busy=false;review=false;status=Feeds.Reason(e);Redraw();}}
    }
    void Reset(){
        page=View.Main;session++;version++;lastHud="";board=null;stats=null;review=false;busy=false;status="";
        if(live!=null){live.Dispose();live=null;}active=0;log=new LogReader();Redraw();Tick();
    }
    bool settingUp;
    static byte[] ReadReader(string file){
        if(!Data.Local(file))return new byte[0];
        using(var input=new BinaryReader(File.OpenRead(file))){
            if(input.BaseStream.Length!=ReaderPackage.Size)return new byte[0];
            return input.ReadBytes(ReaderPackage.Size);
        }
    }
    static bool IsReader(string file){
        return ReaderPackage.Matches(ReadReader(file));
    }
    string Folder{get{return String.IsNullOrEmpty(path)?"":Path.Combine(Path.GetDirectoryName(path),"addons");}}
    void ReadInstall(){
        hasReader=false;readerFile="";addonsEnabled=Data.AddonsEnabled(path);
        if(!Data.GameDirectory(path)||!Data.Local(Folder)||!Directory.Exists(Folder))return;
        try{
            foreach(string f in Directory.EnumerateFiles(Folder,"pak*_dir.vpk")){
                if(System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(f),@"^pak[0-9]{2}_dir\.vpk$")&&Data.Local(f)&&new FileInfo(f).Length==ReaderPackage.Size&&IsReader(f)){readerFile=f;hasReader=true;break;}
            }
        }catch{}
    }
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern SafeFileHandle CreateFile(string name,uint access,uint share,IntPtr security,
        uint creation,uint flags,IntPtr template);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool SetFileInformationByHandle(SafeFileHandle file,int infoClass,ref byte value,uint size);

    static void RemoveVerifiedReader(string name,byte[] expected){
        if(!Data.Local(name))throw new IOException("Check the reader location.");
        // Open for read and delete, exclusively, without following a final reparse point.
        using(var file=CreateFile(name,0x80010000,0,IntPtr.Zero,3,0x00200000,IntPtr.Zero)){
            if(file.IsInvalid)throw new IOException("Couldn't lock the reader. Close the game and try again.");
            using(var stream=new FileStream(file,FileAccess.Read)){
                if(stream.Length!=expected.Length)throw new IOException("Reader changed. Leaving it in place.");
                foreach(byte b in expected)
                    if(stream.ReadByte()!=b)throw new IOException("Reader changed. Leaving it in place.");
                byte delete=1; // FileDispositionInfo applies to the verified handle.
                if(!SetFileInformationByHandle(file,4,ref delete,1))
                    throw new IOException("Couldn't remove the reader. Check the folder permissions.");
            }
        }
    }
    static void RequireClosed(){
        var games=Process.GetProcessesByName("deadlock");
        foreach(var game in games)game.Dispose();
        if(games.Length!=0)throw new InvalidDataException("Close Deadlock before changing the swap reader.");
    }
    static void SafeSetup(string log,byte[] package,string existing){
        RequireClosed();
        var dir=Path.GetDirectoryName(log);
        string folder=Path.Combine(dir,"addons");
        if(!Data.GameDirectory(log)||!Data.Local(folder))throw new InvalidDataException("Check the local game folder.");
        if(!Data.AddonsEnabled(log)&&GameSetup.OtherFiles(dir,existing))
            throw new InvalidDataException("Other add-ons are present. Enable them in your mod manager first.");
        if(existing!=""){
            if(!IsReader(existing))throw new InvalidDataException("Reader changed. Try again.");
            GameSetup.Change(log,true,existing);
            return;
        }
        if(!ReaderPackage.Matches(package))throw new InvalidDataException("Reader verification failed.");
        Directory.CreateDirectory(folder);
        string dest=null;
        for(int n=1;n<=99;n++){
            var candidate=Path.Combine(folder,"pak"+n.ToString("00")+"_dir.vpk");
            if(Data.Local(candidate)&&!File.Exists(candidate)&&!Directory.Exists(candidate)){dest=candidate;break;}
        }
        if(dest==null)throw new InvalidDataException("No free add-on slot.");
        string pending=Path.Combine(folder,".lanescout-"+Guid.NewGuid().ToString("N")+".tmp");
        bool staged=false,installed=false;
        try{
            using(var stream=new FileStream(pending,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                staged=true;stream.Write(package,0,package.Length);stream.Flush(true);
            }
            RequireClosed();
            if(!IsReader(pending)||!Data.Local(dest))throw new IOException();
            File.Move(pending,dest);staged=false;installed=true;
            GameSetup.Change(log,true,dest);
        }catch{
            if(installed)RemoveVerifiedReader(dest,package);
            throw;
        }finally{if(staged&&Data.Local(pending))File.Delete(pending);}
    }
    async Task<bool> Configure(bool remove){
        if(settingUp)return false;
        string log=path,expected=readerFile;
        settingUp=true;status="";page=View.Main;Redraw();
        try{
            RequireClosed();
            using(var identity=System.Security.Principal.WindowsIdentity.GetCurrent()){
                if(new System.Security.Principal.WindowsPrincipal(identity).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator))
                    throw new InvalidDataException("Reopen Lane Scout without administrator privileges.");
            }
            if(!Data.GameDirectory(log)||!Data.Local(Folder))throw new InvalidDataException("Check the local game folder.");
            ReadInstall();
            if(readerFile!=expected)throw new InvalidDataException("Reader changed. Please retry.");
            if(!remove&&!addonsEnabled&&GameSetup.OtherFiles(Path.GetDirectoryName(log),expected))
                throw new InvalidDataException("Other add-ons are present. Enable them in your mod manager first.");
            if(remove){
                if(!hasReader)throw new InvalidDataException("The original reader is missing.");
                byte[] verified=ReadReader(expected);
                if(!ReaderPackage.Matches(verified))throw new IOException();
                bool enabled=addonsEnabled;
                GameSetup.Change(log,false,expected);
                try{RemoveVerifiedReader(expected,verified);}
                catch{
                    if(enabled&&!Data.AddonsEnabled(log)&&IsReader(expected))GameSetup.Change(log,true,expected);
                    throw;
                }
            }else{
                var bytes=hasReader?null:await Task.Run(()=>ReaderPackage.Build(Path.GetDirectoryName(log)));
                if(closed||path!=log)return false;
                ReadInstall();
                if(readerFile!=expected)throw new InvalidDataException("Reader changed. Please retry.");
                SafeSetup(log,bytes,expected);
            }
            ReadInstall();
            if(remove?hasReader:(!hasReader||!addonsEnabled))throw new IOException();
            return true;
        }catch(InvalidDataException e){status=e.Message;}
        catch(System.Net.WebException){status="Can't verify the reader template. Check your connection and retry.";}
        catch(UnauthorizedAccessException){status="Game folder is read-only. Check your Steam library permissions.";}
        catch(Exception){status="Setup couldn't finish. Close the game and check your files.";}
        finally{settingUp=false;ReadInstall();if(!closed)Redraw();}
        return false;
    }
    async void SetupAndLaunch(){
        if(await Configure(false)&&!closed)LaunchGame();
    }
}
}

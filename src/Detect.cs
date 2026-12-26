using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Row = System.Collections.Generic.Dictionary<string,object>;
namespace LaneScout {
internal class LogReader {
    // This reader never opens the game for writing. Keep only the current lobby and HUD records.
    static readonly Regex lobby=new Regex(@"^Lobby \d+ for Match (\d+) (created|destroyed)\b");
    static readonly Regex ticket=new Regex(@"^\[SteamNetSockets\] Received Steam datagram ticket for server .*?match_id=(\d+)");
    static readonly Regex end=new Regex(@"^(?:OnGameStateChanged: (?:PostGame|End) \(|\[Client\] Disconnecting from server: NETWORK_DISCONNECT_(?:EXITING|SHUTDOWN))");
    static readonly Regex prefix=new Regex(@"^\d\d/\d\d \d\d:\d\d:\d\d ");
    static readonly Regex hud=new Regex(@"^(?:\[PanoramaScript\] )?\[(?:SCOUT-(?:READY|TEAM|ROSTER)|DMM-LIVE(?:-TEAM|-ROSTER)?)\] ");
    public long Id,Last,Start,Newest,ReadyAt;
    public bool HasBridge,Scout,Started;
    readonly Dictionary<string,long> accounts=new Dictionary<string,long>(StringComparer.Ordinal);
    readonly Dictionary<string,Row[]> teams=new Dictionary<string,Row[]>();
    long[] intro;
    long offset,created,observed,modified;
    public void Clear(){
        Id=0;Start=0;teams.Clear();accounts.Clear();intro=null;HasBridge=false;Scout=false;Started=false;
    }
    static long TimeOf(string line) {
        DateTime t;var now=DateTime.Now;
        if(line.Length>=14&&DateTime.TryParseExact(now.Year+"/"+line.Substring(0,14),"yyyy/MM/dd HH:mm:ss",System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,out t)){
            if(t>now.AddDays(1))t=t.AddYears(-1);
            return (long)(t.ToUniversalTime()-Data.Epoch).TotalSeconds;
        }
        return Data.Now;
    }
    public void Consume(string line) {
        if(line.Length<5||line.Length>32000)return;
        string body=prefix.IsMatch(line)?line.Substring(15):line;
        bool fromHud=hud.IsMatch(body);
        if(!fromHud&&body.StartsWith("[PanoramaScript]",StringComparison.Ordinal))return;
        if(fromHud&&(body.Contains("[SCOUT-READY]")||body.Contains("[SCOUT-TEAM]")))ReadyAt=TimeOf(line);
        if(!fromHud&&(line.Contains(" for Match ")||line.Contains("datagram ticket"))) {
            Match m=lobby.Match(body);if(!m.Success)m=ticket.Match(body);
            long match;
            if(m.Success&&long.TryParse(m.Groups[1].Value,out match)&&match>0){
                if(m.Groups.Count>=3&&m.Groups[2].Value=="destroyed"){if(Id==match){Clear();Last=match;}else if(Id==0&&Last==0)Last=match;return;}
                if(Id!=match){Clear();Id=match;Start=TimeOf(line);}
                return;
            }
        }
        if(Id==0)return;
        if(end.IsMatch(body)){Last=Id;Clear();return;}
        if(body.StartsWith("OnGameStateChanged: GameInProgress",StringComparison.Ordinal))Started=true;
        if(!fromHud)return;
        bool scout=body.StartsWith("[SCOUT-",StringComparison.Ordinal)||body.StartsWith("[PanoramaScript] [SCOUT-",StringComparison.Ordinal);
        if(!scout&&!line.Contains("[DMM-LIVE"))return;
        if(Scout&&!scout)return;
        int k=line.IndexOf(scout?"[SCOUT-":"[DMM-LIVE",StringComparison.Ordinal);
        if(k>70||k<0)return;
        int start=line.IndexOf('{',k);
        if(start<0||line.Length>32000)return;
        try {
            var data=Data.Decode(line.Substring(start)) as Row;
            if(data.Num("v")!=2)return;
            HasBridge=true;
            if(scout&&!Scout){accounts.Clear();teams.Clear();Scout=true;}
            if(line.IndexOf("-ROSTER]",k,start-k,StringComparison.Ordinal)>=0){
                // Scout.js collects Team1Players first, then Team2Players. Ignore partial intros.
                if(scout){
                    var ids=Data.Rows(data.Val("teams")).SelectMany(t=>Data.Rows(t.Val("players")))
                        .Select(p=>Data.Account(p.Str("id"))).ToArray();
                    if(ids.Length==12&&ids.All(x=>x>0)&&ids.Distinct().Count()==12)intro=ids;
                }
                foreach(var t in Data.Rows(data.Val("teams")))
                foreach(var p in Data.Rows(t.Val("players"))) {
                    var n=Data.Clean(p.Str("n"));long a=Data.Account(p.Str("id"));
                    if(a==0||n==""||n.Length>128||accounts.Count>=48)continue;
                    long prev;
                    accounts[n]=(accounts.TryGetValue(n,out prev)&&prev!=a)?0:a;
                }
            } else {
                var side=data.Str("side");var a=Data.Rows(data.Val("players"));
                if((side=="friendly"||side=="enemy")&&a.Length==6&&a.All(p=>p.Str("n").Length<=128))teams[side]=a;
            }
        }catch(ArgumentException){}catch(InvalidOperationException){}
    }
    public Board Bridge(long me,bool allowMissing=false) {
        if(Id==0||teams.Count!=2)return null;
        var all=new List<Player>();
        var duplicateNames=new HashSet<string>(teams.Values.SelectMany(rows=>rows)
            .GroupBy(p=>Data.Clean(p.Str("n")),StringComparer.OrdinalIgnoreCase)
            .Where(g=>g.Count()>1).Select(g=>g.Key),StringComparer.OrdinalIgnoreCase);
        foreach(var side in teams)foreach(var p in side.Value) {
            long id; var name=Data.Clean(p.Str("n"));
            bool ambiguous=(accounts.TryGetValue(name,out id)&&id==0)||duplicateNames.Contains(name);
            if(ambiguous)id=0;
            long direct=Data.Account(p.Str("id"));
            if(direct!=0)id=direct;
            if(p.Yes("me")){
                if(id!=0&&me!=id)return null;
                id=me;
            }
            all.Add(new Player{Id=id,Name=name,Ambiguous=ambiguous,HeroId=Data.HeroNumber(p),Team=side.Key=="friendly"?0:1,Lane=(int)p.Num("lane")});
        }
        // The intro can contain placeholder labels while the HUD has live names.
        // With eleven unique confirmations the remaining account is unambiguous.
        if(intro!=null&&me>0&&intro.Contains(me)&&all.Count==12&&all.Count(p=>p.Id==me)==1){
            var known=all.Where(p=>p.Id>0).ToArray();
            var missing=all.Where(p=>p.Id==0).ToArray();
            int ours=all.First(p=>p.Id==me).Team,groupOfMe=Array.IndexOf(intro,me)/6;
            if(missing.Length==1&&!missing[0].Ambiguous&&known.Select(p=>p.Id).Distinct().Count()==11
                &&known.All(p=>intro.Contains(p.Id)&&(p.Team==ours)==(Array.IndexOf(intro,p.Id)/6==groupOfMe)))
                missing[0].Id=intro.Except(known.Select(p=>p.Id)).Single();
        }
        string source=Scout?"Swap HUD":"Live Bridge";
        var board=Board.From(all.ToArray(),me,Id,Start,source);
        if(board!=null&&intro!=null&&intro.Contains(me)){
            int enemy=1-Array.IndexOf(intro,me)/6;
            var group=intro.Skip(6*enemy).Take(6).ToArray();
            if(board.Enemies.All(p=>group.Contains(p.Id)))board.EnemySide=enemy;
        }
        if(board!=null||!allowMissing||me==0)return board;
        var local=all.Where(p=>p.Id==me).ToArray();
        if(local.Length!=1)return null;
        var foes=all.Where(p=>p.Team!=local[0].Team).ToArray();
        if(foes.Length!=6||foes.Any(p=>p.HeroId<=0||p.Name=="")||foes.Select(p=>p.HeroId).Distinct().Count()!=6)return null;
        var collisions=new HashSet<long>(foes.Where(p=>p.Id>0).GroupBy(p=>p.Id).Where(g=>g.Count()>1).Select(g=>g.Key));
        foreach(var p in foes){
            if(collisions.Contains(p.Id)){p.Ambiguous=true;p.Id=0;}
            if(p.Id==0)p.Id=-p.HeroId;
        }
        board=new Board{Match=Id,Start=Start,Enemies=foes,Source=source};
        if(!board.Paired)foreach(var p in foes)p.Lane=0;
        return board;
    }
    public bool Scan(string file) {
        if(!Data.Local(file)||!File.Exists(file)){Clear();observed=offset=modified=created=Newest=ReadyAt=0;return false;}
        var info=new FileInfo(file);
        if(info.Length==observed&&info.CreationTimeUtc.Ticks==created&&info.LastWriteTimeUtc.Ticks==modified)return false;
        if(info.Length<=observed||created!=info.CreationTimeUtc.Ticks){
            Clear();Newest=0;ReadyAt=0;offset=0;created=info.CreationTimeUtc.Ticks;
        }
        using(var s=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
            // Re-read the incomplete line next tick, including any split UTF-8 character.
            long size=s.Length;
            offset=Math.Max(offset,size-24000000);
            s.Position=offset;
            var bytes=new byte[(int)Math.Max(0,size-offset)];
            int count=0,n;
            while(count<bytes.Length&&(n=s.Read(bytes,count,bytes.Length-count))>0)count+=n;
            observed=offset+count;modified=info.LastWriteTimeUtc.Ticks;
            if(count==0)return false;
            int complete=Array.LastIndexOf(bytes,(byte)'\n',count-1,count)+1;
            int first=0;
            for(int i=0;i<complete;i++){
                if(bytes[i]!='\n')continue;
                int len=i-first;
                if(len>=5&&len<=32000){
                    string entry=Encoding.UTF8.GetString(bytes,first,len).TrimStart('\uFEFF').TrimEnd('\r');
                    Consume(entry);
                    if(prefix.IsMatch(entry))Newest=TimeOf(entry);
                }
                first=i+1;
            }
            offset+=complete;
            if(observed-offset>65536)offset=observed;
        }
        return true;
    }
}
internal class LiveSession:IDisposable {
    readonly CancellationTokenSource stop=new CancellationTokenSource();
    readonly long me,id,start;
    readonly Action<Board> received;
    readonly Action<string> report;
    volatile bool found;
    public LiveSession(long account,long match,long timestamp,Action<Board> got,Action<string> status) {
        me=account;id=match;start=timestamp;received=got;report=status;
    }
    public void Begin(){
        var token=stop.Token;
        Task.Run(delegate{
            for(int attempt=0;attempt<3&&!token.IsCancellationRequested&&!found;attempt++){
                if(token.WaitHandle.WaitOne(attempt==0?Math.Max(0,Math.Min(9500,9500-(int)(Data.Now-start)*1000)):attempt==1?51000:99000))return;
                try{
                    Feeds.Stream(me,id,start,token,b=>{if(b.Paired)found=true;received(b);});
                }catch(Exception e){
                    var msg=Feeds.Reason(e);
                    if(token.IsCancellationRequested)return;
                    report(msg);
                    if(msg.Contains("limit"))return;
                }
            }
        });
        Task.Run(delegate{
            for(int i=0;i<26&&!token.IsCancellationRequested&&!found;i++){
                try{
                    var b=Feeds.Active(me,id);
                    if(b!=null){received(b);return;}
                }catch(Exception e){if(Feeds.Status(e)==429)return;}
                if(token.WaitHandle.WaitOne(15000))return;
            }
        });
    }
    public void Dispose(){stop.Cancel();}
}
}

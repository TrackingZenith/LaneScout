using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Web.Script.Serialization;
using System.Text.RegularExpressions;
using System.Reflection;
using System.Threading;
using Microsoft.Win32;
using Row = System.Collections.Generic.Dictionary<string,object>;

namespace LaneScout {
internal static class Data {
    public static readonly DateTime Epoch = new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc);
    public static long Now {get{return (long)(DateTime.UtcNow-Epoch).TotalSeconds;}}
    public static object Decode(string s) {return new JavaScriptSerializer {MaxJsonLength=24000000,RecursionLimit=32}.DeserializeObject(s);}
    public static object Val(this Row r,string key) {object o;return r!=null&&r.TryGetValue(key,out o)?o:null;}
    public static string Str(this Row r,string key) {return Convert.ToString(r.Val(key),CultureInfo.InvariantCulture)??"";}
    public static long Num(this Row r,string key) {long n;return long.TryParse(r.Str(key),out n)?n:0;}
    public static bool Yes(this Row r,string key) {return true.Equals(r.Val(key));}
    public static object[] Arr(object v) {return v as object[]??new object[0];}
    public static Row[] Rows(object v) {return Arr(v).OfType<Row>().ToArray();}
    public static string Clean(string s) {return Regex.Replace(s??"", @"[\p{Cc}\p{Cf}]", "").Trim();}
    public const long Offset=76561197960265728L;
    public static long Account(string t) {
        var m=Regex.Match((t??"").Trim(),@"^(?:(?:https?://)?(?:www\.)?(?:steamcommunity\.com/profiles/|statlocker\.gg/profile/)|\[U:1:)?([0-9]{1,17})(?:\]|/.*|[?#].*)?$",RegexOptions.IgnoreCase);
        long n;if(!m.Success||!long.TryParse(m.Groups[1].Value,out n))return 0;
        if(n>=Offset)n-=Offset;
        return n>0&&n<=uint.MaxValue?n:0;
    }
    public static int[] Colors={1,4,6};
    public static string Lane(int v){return v==1?"Yellow":v==4?"Blue":v==6?"Green":"Unassigned";}
    public static long Me() {
        try {
            var user=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam\ActiveProcess","ActiveUser",0);
            return user is int?(long)unchecked((uint)(int)user):Account(Convert.ToString(user));
        }catch{return 0;}
    }
    // Restrict automatic file access to local, absolute paths without links.
    public static bool Local(string value){
        try{
            if(String.IsNullOrWhiteSpace(value)||!Regex.IsMatch(value,@"^[a-zA-Z]:[\\/]")||value.IndexOf(':',2)>=0)return false;
            string full=Path.GetFullPath(value),root=Path.GetPathRoot(full);
            var drive=new DriveInfo(root);
            if(drive.DriveType!=DriveType.Fixed&&drive.DriveType!=DriveType.Removable)return false;
            string current=root;
            foreach(string part in full.Substring(root.Length).Split('\\')){
                if(part=="")continue;
                current=Path.Combine(current,part);
                try{if((File.GetAttributes(current)&FileAttributes.ReparsePoint)!=0)return false;}
                catch(FileNotFoundException){break;}
                catch(DirectoryNotFoundException){break;}
            }
            return true;
        }catch{return false;}
    }
    public static bool SteamPath(string exe){
        try{
            var folder=Convert.ToString(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath",""));
            return Local(exe)&&Local(folder)&&File.Exists(exe)&&String.Equals(Path.GetFullPath(exe),
                Path.GetFullPath(Path.Combine(folder,"steam.exe")),StringComparison.OrdinalIgnoreCase);
        }catch{return false;}
    }
    public static bool GameDirectory(string log){
        if(!Local(log))return false;
        try{
            string folder=Path.GetDirectoryName(log);
            return Path.IsPathRooted(log)&&String.Equals(Path.GetFileName(log),"console.log",StringComparison.OrdinalIgnoreCase)
                &&Local(Path.Combine(folder,"gameinfo.gi"))&&Local(Path.Combine(folder,"pak01_dir.vpk"))
                &&File.Exists(Path.Combine(folder,"gameinfo.gi"))&&File.Exists(Path.Combine(folder,"pak01_dir.vpk"));
        }catch{return false;}
    }
    public static bool AddonsEnabled(string log){
        if(!GameDirectory(log))return false;
        try{
            string config=Path.Combine(Path.GetDirectoryName(log),"gameinfo.gi");
            if(new FileInfo(config).Length>2000000)return false;
            string gi=File.ReadAllText(config);
            string clean=Regex.Replace(gi,@"(?m)//.*$","").Replace("\"","").Replace('\\','/');
            var paths=Regex.Match(clean,@"(?is)\bSearchPaths\s*\{([^{}]*)\}");
            if(!paths.Success)return false;
            foreach(Match line in Regex.Matches(paths.Groups[1].Value,@"(?im)^[ \t]*Game[ \t]+([^ \t\r\n]+)")){
                string item=line.Groups[1].Value.TrimEnd('/');
                if(item.Equals("citadel/addons",StringComparison.OrdinalIgnoreCase))return true;
                if(item.Equals("citadel",StringComparison.OrdinalIgnoreCase))return false;
            }
        }catch{}
        return false;
    }
    public static string LogFile(){
        try{
            var baseDir=Convert.ToString(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath","")).Replace('/','\\');
            var libraries=new List<string>{baseDir};
            string vdf=Path.Combine(baseDir,@"steamapps\libraryfolders.vdf");
            if(Local(vdf)&&File.Exists(vdf)&&new FileInfo(vdf).Length<2000000)foreach(Match m in Regex.Matches(File.ReadAllText(vdf),"\"path\"\\s+\"([^\"]+)\""))
                libraries.Add(m.Groups[1].Value.Replace(@"\\",@"\"));
            foreach(string d in libraries.Where(s=>!String.IsNullOrEmpty(s))) {
                var dir=Path.Combine(d,@"steamapps\common\Deadlock\game\citadel");
                var log=Path.Combine(dir,"console.log");
                if(GameDirectory(log))return log;
            }
        } catch{}
        return "";
    }
    public static List<Hero> Heroes=new List<Hero>();
    public static void Init() {
        ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
        ServicePointManager.DefaultConnectionLimit=12;
        using(var f=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("heroes.tsv"))){
            while(!f.EndOfStream) {
                var p=f.ReadLine().Split('\t');
                Heroes.Add(new Hero {Id=int.Parse(p[0]),Name=p[1],Code=p[2],Image=p[3]});
            }
        }
        Heroes=Heroes.OrderBy(h=>h.Name).ToList();
    }
    public static Hero GetHero(int id){return Heroes.FirstOrDefault(h=>h.Id==id)??new Hero{Id=id, Name=id==0?"Unknown hero":"Hero "+id};}
    public static int HeroNumber(Row p) {
        int id=(int)p.Num("hid"); if(id>0)return id;
        string hn=Clean(p.Str("hn"));
        var h=Heroes.FirstOrDefault(x=>String.Equals(x.Name,hn,StringComparison.OrdinalIgnoreCase)||String.Equals(x.Code,hn,StringComparison.OrdinalIgnoreCase));
        return h==null?0:h.Id;
    }
}
internal class Hero {
    public int Id;public string Name,Code,Image;
    public override string ToString(){return Name;}
}
internal class Player {
    public long Id;
    public int HeroId,Lane,Team;
    public bool Ambiguous;
    public string Name="";
    public Hero Hero {get{return Data.GetHero(HeroId);}}
    public Player Copy(){return (Player)MemberwiseClone();}
    public string Display {get{return string.IsNullOrWhiteSpace(Name)?(Id>0?"ID "+Id:"Unknown"):Data.Clean(Name);}}
}
internal class Board {
    public long Match,Start;
    // Match faction, independent of the local HUD's friendly/enemy flag.
    public int EnemySide=-1;
    public bool Historical;
    public string Source="";
    public Player[] Enemies;
    public bool Paired {get{return Enemies!=null&&Enemies.Length==6&&Data.Colors.All(c=>Enemies.Count(p=>p.Lane==c)==2);}}
    public bool Complete {get{return Enemies!=null&&Enemies.Length==6&&Enemies.All(x=>x.Id>0&&x.Id<=uint.MaxValue&&x.HeroId>0&&x.HeroId<=65535)&&Enemies.Select(p=>p.Id).Distinct().Count()==6&&Enemies.Select(p=>p.HeroId).Distinct().Count()==6;}}
    public string Signature {get{return Match+"|"+EnemySide+"|"+String.Join(",",Enemies.OrderBy(p=>p.Id).Select(p=>p.Id+"."+p.HeroId+"."+p.Lane));}}
    public bool ReconcileWith(Board latest){
        if(latest==null)return true;
        if(latest.Match!=Match)return false;
        if(!latest.Paired)return true;
        if(!latest.Source.StartsWith("Swap HUD"))return Paired;
        // A delayed public roster can fill in IDs but its lanes may predate a swap.
        if(!Complete||latest.Complete)return false;
        foreach(var p in Enemies){
            var hud=latest.Enemies.FirstOrDefault(q=>q.HeroId==p.HeroId);
            if(hud==null||(hud.Id>0&&hud.Id!=p.Id))return false;
            p.Lane=hud.Lane;if(p.Name=="")p.Name=hud.Name;
        }
        if(latest.EnemySide>=0)EnemySide=latest.EnemySide;
        Source="Swap HUD + public profiles";
        return true;
    }
    public Board Copy(){var b=(Board)MemberwiseClone();b.Enemies=Enemies.Select(p=>p.Copy()).ToArray();return b;}
    public static Board From(Player[] all,long me,long id,long start,string source,int teamBase=-1) {
        var mine=all.Where(p=>p.Id==me&&me!=0).ToArray();
        if(mine.Length!=1)return null;
        var b=new Board {Match=id,Start=start,Source=source,Enemies=all.Where(p=>p.Team!=mine[0].Team).ToArray()};
        if(!b.Complete||b.Enemies.Select(p=>p.Team).Distinct().Count()!=1)return null;
        if(teamBase>=0&&all.Length==12&&all.All(p=>p.Team==teamBase||p.Team==teamBase+1))
            b.EnemySide=b.Enemies[0].Team-teamBase;
        if(!b.Paired)foreach(var p in b.Enemies)p.Lane=0;
        return b;
    }
}
internal class Record {
    public int Played,Wins,Kills,Deaths,Assists,Lanes;
    public double Led;
    public string Name="";
    public Profile Early=new Profile();
    public bool CheckedHistory;
    public Record Copy(){var r=(Record)MemberwiseClone();r.Early=Early.Copy();return r;}
    public int Recent,RecentWins,RecentKills,RecentDeaths,Seconds;
    public double Margin,HeroMargin,MateGap;
    public bool Rated {get{return Recent>0;}}
    public double Kda {get{return (Kills+Assists)/(double)Math.Max(1,Deaths);}}
    public void AddGame(bool same,double money,double partner,double opponents,bool won,int kills,int deaths,int seconds){
        double delta=money+partner-opponents;
        double bounded=Math.Max(-4000,Math.Min(4000,delta));
        Recent++;RecentWins+=won?1:0;RecentKills+=kills;RecentDeaths+=deaths;Seconds+=seconds;
        Margin+=bounded;MateGap+=Math.Max(-2000,Math.Min(2000,money-partner));
        if(same){Lanes++;Led+=delta>0?1:delta==0?.5:0;HeroMargin+=bounded;}
    }
    public string Sample {get{return !Rated?"No history":(Played<10||Lanes<5?"Small sample":"");}}
    public string WinText {get{return Played==0?"—":(100.0*Wins/Played).ToString("0")+"%";}}
    public string LeadText {get{return Lanes==0?"—":(100.0*Led/Lanes).ToString("0")+"%";}}
}
internal class Result {
    public Dictionary<long,Record> By=new Dictionary<long,Record>();
    public string Note="";
    public static Result Empty(Board b) {
        var x=new Result();
        foreach(var p in b.Enemies)x.By[p.Id]=new Record{Name=p.Name};
        return x;
    }
    public Result Copy(){
        return new Result{By=By.ToDictionary(k=>k.Key,k=>k.Value.Copy()),Note=Note};
    }
    public double Strength(Player p){
        var r=By[p.Id];
        return Prediction.Individual(p.HeroId,p.Lane,r);
    }
    public double Pair(Board b,int lane){
        var t=b.Enemies.Where(p=>p.Lane==lane).ToArray();
        if(t.Length!=2||t.Any(p=>!Prediction.Known(p.HeroId)&&!By[p.Id].Rated))return double.NaN;
        return Prediction.Pair(t[0].HeroId,t[1].HeroId,lane,By[t[0].Id],By[t[1].Id],b.EnemySide);
    }
    public int[] Ranking(Board b){return Data.Colors.Where(c=>!Double.IsNaN(Pair(b,c))).OrderBy(c=>Pair(b,c)).ToArray();}
    public int Pick(Board b){
        var order=Ranking(b);
        return order.Length>1&&Pair(b,order[1])-Pair(b,order[0])>=Prediction.MinimumGap?order[0]:0;
    }
    public Player Weak(Board b) {
        var a=b.Enemies.Where(p=>By[p.Id].Rated).OrderBy(Strength).ToArray();
        return a.Length<2||Strength(a[1])-Strength(a[0])<.05?null:a[0];
    }
    public void AddHeroStats(Board b,Row[] rows) {
        foreach(var p in b.Enemies) {
            var r=rows.FirstOrDefault(v=>v.Num("account_id")==p.Id&&v.Num("hero_id")==p.HeroId);
            if(r==null)continue;
            var x=By[p.Id]; x.Played=(int)r.Num("matches_played"); x.Wins=(int)r.Num("wins");
            x.Kills=(int)r.Num("kills");x.Assists=(int)r.Num("assists");x.Deaths=(int)r.Num("deaths");
        }
    }
    static int At(Row player,string key,int j,int limit){
        var values=Data.Arr(player.Val(key));
        int n;
        return j>=0&&j<values.Length&&int.TryParse(Convert.ToString(values[j]),out n)&&n>=0&&n<limit?n:-1;
    }
    static Past Snapshot(Row player){
        int j=Array.FindIndex(Data.Arr(player.Val("stats_time_stamp_s")),t=>Convert.ToString(t)=="360");
        int hero=(int)player.Num("hero_id");
        return new Past{
            Hero=hero,Expected=Prediction.Hero(hero,(int)player.Num("assigned_lane")),
            Souls=At(player,"stats_net_worth",j,30000),
            Damage=At(player,"stats_player_damage",j,50000),
            Taken=At(player,"stats_player_damage_taken",j,50000),
            Creeps=At(player,"stats_creep_kills",j,200),Denies=At(player,"stats_denies",j,200),
            EarlyKills=At(player,"stats_kills",j,100),EarlyDeaths=At(player,"stats_deaths",j,100),
            Hits=At(player,"stats_shots_hit",j,15000),Misses=At(player,"stats_shots_missed",j,15000)
        };
    }
    public void AddEarly(Board b,Row[] games) {
        var seen=new HashSet<long>();
        var targets=b.Enemies.Where(p=>p.Id>0).ToDictionary(p=>p.Id);
        var observed=new HashSet<long>();
        foreach(var g in games) {
            long id=g.Num("match_id"),duration=g.Num("duration_s");
            if(id<=0||(b.Match>0&&id>=b.Match)||!seen.Add(id)||duration<420||duration>86400)continue;
            DateTime date;
            long start=g.Num("start_time");
            if(start==0&&DateTime.TryParse(g.Str("start_time"),CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,out date))start=(long)(date-Data.Epoch).TotalSeconds;
            if(start<b.Start-7*86400||start+duration>=b.Start)continue;
            var players=Data.Rows(g.Val("players"));
            if(players.Length!=12||players.Any(x=>x.Num("account_id")<=0)||players.Select(x=>x.Num("account_id")).Distinct().Count()!=12)continue;
            var sides=players.Select(x=>x.Str("team")).Distinct().ToArray();
            string winner=g.Str("winning_team");
            if(sides.Length!=2||!sides.Contains(winner))continue;
            var snap=players.ToDictionary(x=>x,x=>Snapshot(x));
            bool full=snap.Values.All(s=>s.Souls>0&&s.Damage>=0&&s.Creeps>=0&&s.Denies>=0);
            foreach(var player in players){
                Player p;
                if(!targets.TryGetValue(player.Num("account_id"),out p))continue;
                observed.Add(p.Id);
                int lane=(int)player.Num("assigned_lane");
                if(!Data.Colors.Contains(lane))continue;
                var duo=players.Where(x=>x.Num("assigned_lane")==lane&&x.Str("team")==player.Str("team")).ToArray();
                var opponents=players.Where(x=>x.Num("assigned_lane")==lane&&x.Str("team")!=player.Str("team")).ToArray();
                if(duo.Length!=2||opponents.Length!=2)continue;
                var self=snap[player];var mate=snap[duo.First(x=>x!=player)];
                var left=snap[opponents[0]];var right=snap[opponents[1]];
                if(self.Souls<=0||mate.Souls<=0||left.Souls<=0||right.Souls<=0)continue;
                self.Partner=mate.Souls;self.Against=left.Souls+right.Souls;
                self.PartnerExpected=mate.Expected;self.AgainstExpected=left.Expected+right.Expected;
                self.Duration=(int)duration;self.Won=winner==player.Str("team")?1:0;
                self.Kills=(int)player.Num("kills");self.Deaths=(int)player.Num("deaths");
                bool same=self.Hero==p.HeroId;
                var record=By[p.Id];
                record.AddGame(same,self.Souls,self.Partner,self.Against,self.Won==1,self.Kills,self.Deaths,self.Duration);
                // Keep a basic fallback for old API responses. Missing fields are never treated as zeros.
                if(!full||self.Taken<0||self.EarlyKills<0||self.EarlyDeaths<0||self.Hits<0||self.Misses<0)continue;
                self.LobbySouls=snap.Values.Sum(s=>s.Souls);self.LobbyDamage=snap.Values.Sum(s=>s.Damage);
                self.LobbyCreeps=snap.Values.Sum(s=>s.Creeps);self.LobbyDenies=snap.Values.Sum(s=>s.Denies);
                record.Early.Add(self,same);
            }
        }
        // Only distinguish an empty history from an unavailable profile when a
        // successful, uncapped query returned usable samples for this roster.
        if(games.Length<500&&By.Values.Any(r=>r.Early.Games>0))
            foreach(var id in targets.Keys)By[id].CheckedHistory=!observed.Contains(id)||By[id].Rated;
    }
}
}

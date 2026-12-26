using System;
using System.Net;
using System.Linq;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using Row = System.Collections.Generic.Dictionary<string,object>;

namespace LaneScout {
internal static class Feeds {
    const string Host="https://api.deadlock-api.com/v1/";
    public const string Query=@"SELECT tick, entity_index, ""m_steamID"" AS sid, ""m_iszPlayerName"" AS player, ""m_iTeamNum"" AS team, ""m_nAssignedLane"" AS lane, ""m_nOriginalLaneAssignment"" AS initial, ""m_PlayerDataGlobal__m_nHeroID"" AS hero FROM CCitadelPlayerController WHERE ""m_steamID"" > 0";
    internal static byte[] Portrait(string url){
        if(!System.Text.RegularExpressions.Regex.IsMatch(url,@"\Ahttps://assets-bucket\.deadlock-api\.com/assets-api-res/images/heroes/[A-Za-z0-9_-]+\.png\z"))
            throw new InvalidDataException("Unexpected portrait address.");
        var req=Request(url,5000,true);
        using(var timer=new Timer(_=>req.Abort(),null,8000,Timeout.Infinite))
        using(var res=(HttpWebResponse)req.GetResponse())
        using(var source=res.GetResponseStream())
        using(var target=new MemoryStream()){
            if(res.StatusCode!=HttpStatusCode.OK)throw new InvalidDataException("Portrait unavailable.");
            var buf=new byte[8192];
            int n;
            while((n=source.Read(buf,0,buf.Length))>0){
                if(target.Length+n>1048576)throw new InvalidDataException("Portrait too large.");
                target.Write(buf,0,n);
            }
            var data=target.ToArray();
            if(data.Length<33||!data.Take(16).SequenceEqual(new byte[]{137,80,78,71,13,10,26,10,0,0,0,13,73,72,68,82}))
                throw new InvalidDataException("Invalid portrait.");
            foreach(int i in new[]{16,20}){
                int size=IPAddress.NetworkToHostOrder(BitConverter.ToInt32(data,i));
                if(size<=0||size>1024)throw new InvalidDataException("Invalid portrait dimensions.");
            }
            return data;
        }
    }
    static HttpWebRequest Request(string url,int timeout,bool portrait=false) {
        if(!portrait&&!url.StartsWith(Host,StringComparison.Ordinal))throw new InvalidDataException("Unexpected service address.");
        var req=(HttpWebRequest)WebRequest.Create(url);
        req.UserAgent="LaneScout/5.1 (Windows; Deadlock lane companion)";
        req.AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate;
        req.Timeout=timeout; req.ReadWriteTimeout=timeout;
        req.AllowAutoRedirect=false;
        return req;
    }
    internal static string Limited(TextReader reader,int limit,bool singleLine){
        var text=new System.Text.StringBuilder();
        char[] chunk=new char[singleLine?1:8192];
        while(true){
            int n=reader.Read(chunk,0,singleLine?1:chunk.Length);
            if(n==0)return singleLine&&text.Length==0?null:text.ToString();
            if(singleLine&&chunk[0]=='\n')return text.ToString().TrimEnd('\r');
            if(text.Length>limit-n)throw new InvalidDataException("Service response too large.");
            text.Append(chunk,0,n);
        }
    }
    static object Fetch(string path) {
        var req=Request(Host+path,path.StartsWith("players/steam")?3500:8000);
        req.Accept="application/json";
        using(var timer=new Timer(_=>req.Abort(),null,req.Timeout+4000,Timeout.Infinite))
        using(var res=req.GetResponse())
        using(var r=new StreamReader(res.GetResponseStream())){
            if(((HttpWebResponse)res).StatusCode!=HttpStatusCode.OK)throw new InvalidDataException("Service response unavailable.");
            return Data.Decode(Limited(r,path.StartsWith("matches/metadata?")?24000000:4000000,false));
        }
    }
    public static int Status(Exception e) {
        var w=e as WebException;
        var r=w!=null?w.Response as HttpWebResponse:null;
        if(r==null)return 0;
        int code=(int)r.StatusCode;r.Dispose();return code;
    }
    public static string Reason(Exception e) {
        int code=Status(e);
        if(code==429)return "The data service is busy or rate limited. Try again later.";
        if(code==404)return "This match isn't available in the public feed yet.";
        if(e is InvalidDataException)return e.Message;
        if(code!=0)return "The data service returned HTTP "+code+". Try again later.";
        return "Couldn't load data. Check your connection and try again.";
    }
    public static Board Last(long me,long id) {
        if(id<=0) {
            var r=Data.Rows(Fetch("players/"+me+"/match-history")).Where(t=>t.Num("game_mode")==1).OrderByDescending(t=>t.Num("start_time")).FirstOrDefault();
            id=r.Num("match_id");
        }
        if(id<1)throw new InvalidDataException("No normal match found. Check the Steam account in Settings.");
        var obj=Fetch("matches/"+id+"/metadata") as Row;
        return History(obj,me);
    }
    public static Board History(Row obj,long me) {
        Row info=obj.Val("match_info") as Row;
        if(info.Num("game_mode")!=1)throw new InvalidDataException("Choose a normal 6v6 match with three lanes.");
        var all=Data.Rows(info.Val("players")).Select(r=>new Player {Id=r.Num("account_id"),HeroId=(int)r.Num("hero_id"),Team=(int)r.Num("team"),Lane=(int)r.Num("assigned_lane")}).ToArray();
        var b=Board.From(all,me,info.Num("match_id"),info.Num("start_time"),"Match history",0);
        if(b==null||b.Start<=0)throw new InvalidDataException("No full enemy roster for this account. Check Settings or try a different match.");
        b.Historical=true;
        return b;
    }
    public static Board Active(long me,long id) {
        var matches=Data.Rows(Fetch("matches/active?account_id="+me));
        foreach(var m in matches.Where(t=>(id==0||t.Num("match_id")==id)&&t.Num("game_mode")==1)) {
            var all=Data.Rows(m.Val("players")).Select(t=>new Player{Id=t.Num("account_id"),HeroId=(int)t.Num("hero_id"),Team=(int)t.Num("team")}).ToArray();
            var b=Board.From(all,me,m.Num("match_id"),m.Num("start_time"),"Watch list",0);
            if(b!=null)return b;
        }
        return null;
    }
    internal class Relay {
        readonly Dictionary<long,Row> seen=new Dictionary<long,Row>();
        public Board Read(Row r,long me,long id,long start) {
            long a=Data.Account(r.Str("sid"));
            if(a==0||r.Num("hero")<=0||!(r.Num("team")==2||r.Num("team")==3))return null;
            if(seen.Count>=12&&!seen.ContainsKey(a))return null;
            seen[a]=r;
            if(!seen.ContainsKey(me)||seen.Count<12)return null;
            foreach(string field in new[]{"lane","initial"}){
                var all=seen.Select(x=>new Player{Id=x.Key,HeroId=(int)x.Value.Num("hero"),Name=Data.Clean(x.Value.Str("player")),Team=(int)x.Value.Num("team"),Lane=(int)x.Value.Num(field)}).ToArray();
                var b=Board.From(all,me,id,start,field=="lane"?"Broadcast lanes":"Original lanes",2);
                if(b!=null&&b.Paired)return b;
                if(b!=null&&field=="initial"){b.Source="Broadcast";return b;}
            }
            return null;
        }
    }
    public static void Stream(long me,long id,long start,CancellationToken cancel,Action<Board> emit) {
        var req=Request(Host+"matches/demo/live/query?match_id="+id+"&query="+Uri.EscapeDataString(Query),37000);
        req.Accept="text/event-stream";
        var relay=new Relay();
        using(var timer=new Timer(_=>req.Abort(),null,360000,Timeout.Infinite))
        using(cancel.Register(req.Abort))
        using(var res=req.GetResponse())
        using(var input=new StreamReader(res.GetResponseStream())) {
            string line,ev=""; bool sent=false;
            DateTime deadline=DateTime.UtcNow.AddMinutes(6);
            while(!cancel.IsCancellationRequested&&DateTime.UtcNow<deadline&&(line=Limited(input,65536,true))!=null) {
                if(line==""){ev="";continue;}
                if(line.StartsWith("event:")){ev=line.Substring(6).Trim();continue;}
                if(!line.StartsWith("data:"))continue;
                var row=Data.Decode(line.Substring(5).Trim()) as Row;
                if(ev=="error") {
                    if(row.Num("status")==429)throw new InvalidDataException("Broadcast limit reached. The watch list remains available.");
                    throw new InvalidDataException("Public roster delayed.");
                }
                if(ev=="status")continue;
                var b=relay.Read(row,me,id,start);
                if(b==null)continue;
                if(!sent||b.Paired){emit(b);sent=true;}
                if(b.Paired)return;
            }
        }
    }
    public static Result Analyze(Board b,Action<Result> recentReady=null) {
        var result=Result.Empty(b);
        var ids=String.Join(",",b.Enemies.Where(t=>t.Id>0).Select(t=>t.Id));
        if(ids==""){result.Note="No verified player IDs.";return result;}
        var heroes=String.Join(",",b.Enemies.Select(t=>t.HeroId).Distinct());
        long start=b.Start>0?b.Start:Data.Now;
        string filter="account_ids="+ids+"&game_mode=normal&match_mode=ranked,unranked&max_unix_timestamp="+(start-1);
        if(b.Match>1)filter+="&max_match_id="+(b.Match-1);
        // The seven-day player model and the 90-day display columns use different samples.
        // Do not restrict recent games to the six heroes in the current match.
        string recent=filter+"&min_unix_timestamp="+(start-7*86400)+"&min_duration_s=420";
        string historical=filter+"&hero_ids="+heroes+"&min_unix_timestamp="+(start-90*86400-1);
        var notes=new string[3];
        var early=Task.Run(delegate {
            try {
                const string columns="assigned_lane,stats.time_stamp_s,stats.net_worth,stats.player_damage,stats.creep_kills,"
                    +"stats.denies,stats.kills,stats.deaths,stats.player_damage_taken,stats.shots_hit,stats.shots_missed";
                var rows=Data.Rows(Fetch("matches/metadata?"+recent+"&include_info=true&include_player_info=false&include_player_kda=true&extra_player_columns="+columns+"&order_by=start_time&order_direction=desc&limit=500&format=json"));
                result.AddEarly(b,rows);
            }catch(Exception e){if(Status(e)!=404)notes[0]="Recent lanes unavailable.";}
            if(recentReady!=null&&result.By.Values.Any(r=>r.Rated))recentReady(result.Copy());
        });
        var stats=Task.Run(delegate {
            try{return Data.Rows(Fetch("players/hero-stats?"+historical));}
            catch(Exception e){if(Status(e)!=404)notes[1]="Hero stats unavailable.";return new Row[0];}
        });
        var names=Task.Run(delegate {
            if(b.Enemies.All(p=>p.Id<=0||!String.IsNullOrEmpty(p.Name)))return new Row[0];
            try{return Data.Rows(Fetch("players/steam?account_ids="+ids));}
            catch(Exception e){Status(e);notes[2]="Names unavailable.";return new Row[0];}
        });
        Task.WaitAll(stats,early,names);
        result.AddHeroStats(b,stats.Result);
        foreach(var r in names.Result){
            Record x;
            if(result.By.TryGetValue(r.Num("account_id"),out x)&&String.IsNullOrEmpty(x.Name))
                x.Name=Data.Clean(r.Str("personaname"));
        }
        result.Note=String.Join(" ",notes.Where(n=>n!=null));
        return result;
    }
}
}

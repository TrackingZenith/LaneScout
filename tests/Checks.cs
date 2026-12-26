using System;
using System.Linq;
using System.IO;
using System.Text;
using System.Collections.Generic;
using Row=System.Collections.Generic.Dictionary<string,object>;

namespace LaneScout {
class Checks {
    static void Check(bool pass,string label){
        if(!pass)throw new Exception(label);
        Console.WriteLine("PASS "+label);
    }
    static string Team(bool local){
        string players=String.Join(",",Enumerable.Range(1,6).Select(i=>
            "{\"n\":\""+(!local&&i<=2?"Dúo":"Test"+(local?10+i:i))+"\",\"hid\":"+(local?10+i:i+5)+
            ",\"lane\":"+Data.Colors[(i-1)/2]+",\"me\":"+(local&&i==1?"true":"false")+"}"));
        return "[SCOUT-TEAM] {\"v\":2,\"side\":\""+(local?"friendly":"enemy")+"\",\"players\":["+players+"]}";
    }
    static Row HistoryRow(long id,long ts){
        var players=Enumerable.Range(0,12).Select(i=>(object)new Row{
            {"account_id",i+1},{"hero_id",i+1},{"team",i<6?"Team0":"Team1"},
            {"assigned_lane",Data.Colors[(i%6)/2]},
            {"stats_time_stamp_s",new object[]{180,360}},{"stats_net_worth",new object[]{1700,i==0?4000:3500}},
            {"kills",5},{"deaths",3}
        }).ToArray();
        return new Row{{"match_id",id},{"start_time",ts},{"winning_team","Team0"},{"duration_s",1500},{"players",players}};
    }
    static Row RichHistory(){
        var row=HistoryRow(10,990000);
        foreach(var player in Data.Rows(row["players"])){
            string[] fields={"player_damage","player_damage_taken","creep_kills","denies","kills","deaths","shots_hit","shots_missed"};
            int[] sample={2250,1950,16,3,1,0,300,270};
            for(int i=0;i<fields.Length;i++)player["stats_"+fields[i]]=new object[]{0,sample[i]};
        }
        return row;
    }
    static void TestSides(){
        var log=new LogReader();
        log.Consume("Lobby 1 for Match 77 created");
        Func<int,int,string> list=(lo,n)=>String.Join(",",Enumerable.Range(lo,n).Select(i=>
            "{\"id\":\""+i+"\",\"n\":\"P"+i+"\",\"hid\":"+i+",\"lane\":"+Data.Colors[((i-1)%6)/2]+"}"));
        var intro="[SCOUT-ROSTER] {\"v\":2,\"teams\":[{\"players\":["+list(1,12)+"]}]}";
        var friends="[SCOUT-TEAM] {\"v\":2,\"side\":\"friendly\",\"players\":["+list(7,6)+"]}";
        var enemies="[SCOUT-TEAM] {\"v\":2,\"side\":\"enemy\",\"players\":["+list(1,6)+"]}";
        log.Consume(friends);log.Consume(enemies);
        var unknown=log.Bridge(7);
        Check(unknown.EnemySide==-1,"Friendly and enemy labels alone never determine faction");
        log.Consume(intro);
        var known=log.Bridge(7);
        var delayed=new LogReader();
        delayed.Consume("12/25 21:10:00 Lobby 1 for Match 77 created");
        delayed.Consume("12/25 21:10:01 [PanoramaScript] "+intro.Replace("\"P1\"","\"...\""));
        delayed.Consume(friends);
        delayed.Consume(System.Text.RegularExpressions.Regex.Replace(enemies,"\"id\":\"[0-9]+\",",""));
        Check(delayed.Bridge(7).Enemies.First().Id==1,"Eleven confirmed identities resolve one delayed name locally");
        delayed.Consume("Lobby 1 for Match 78 created");
        delayed.Consume(intro.Replace("\"P1\"","\"...\"").Replace("\"P2\"","\"...\""));
        delayed.Consume(friends);
        delayed.Consume(System.Text.RegularExpressions.Regex.Replace(enemies,"\"id\":\"[0-9]+\",",""));
        Check(delayed.Bridge(7,true).Enemies.Count(q=>q.Id<0)==2,"Multiple missing names stay unresolved");
        Check(known.EnemySide==0&&known.Signature!=unknown.Signature,"A complete matching intro updates the map side");
        log.Consume("Lobby 2 for Match 78 created");
        log.Consume(friends);log.Consume(enemies);
        Check(log.Bridge(7).EnemySide==-1,"A new game has no inherited map side");
        log.Consume(intro.Replace("\"id\":\"2\"","\"id\":\"1\""));
        Check(log.Bridge(7).EnemySide==-1,"Duplicate intro IDs cannot assert a map side");
        log.Consume(intro);
        log.Consume(friends.Replace("friendly","enemy"));log.Consume(enemies.Replace("enemy","friendly"));
        Check(log.Bridge(1).EnemySide==1,"Reversed local side uses the other faction");
    }
    public static void Main(){
        Data.Init();
        TestSides();
        string example="SearchPaths\r\n{\r\n\tGame_UILanguage citadel_*LANGUAGE*\r\n\tGame_LowViolence citadel_lv\r\n\tGame citadel\r\n\tGame core\r\n}\r\n";
        string enabled=GameSetup.Enable(example);
        Check(enabled.Contains("citadel/addons")&&enabled.Contains("Game_LowViolence citadel_lv")&&enabled.Contains("Write\tcore\r\n"),"Enable stock mounts while preserving language and line endings");
        bool refused=false;
        try{GameSetup.Enable(example.Replace("Game core","Game custom"));}catch(InvalidDataException){refused=true;}
        Check(refused,"Leave custom search paths intact");
        refused=false;
        try{GameSetup.Enable(enabled);}catch(InvalidDataException){refused=true;}
        Check(refused,"Never duplicate settings");
        string sandbox=Path.Combine(Path.GetTempPath(),"LaneScout-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(sandbox);
        try{
            string logPath=Path.Combine(sandbox,"console.log"),gameInfo=Path.Combine(sandbox,"gameinfo.gi");
            File.WriteAllText(Path.Combine(sandbox,"pak01_dir.vpk"),"test");
            File.WriteAllText(gameInfo,example,new UTF8Encoding(true));
            var stockBytes=File.ReadAllBytes(gameInfo);
            GameSetup.Change(logPath,true,"");
            Check(Data.AddonsEnabled(logPath)&&Directory.GetFiles(sandbox,"*.bak").Length==1,"Back up stock settings before switching on add-ons");
            GameSetup.Change(logPath,true,"");
            Check(Directory.GetFiles(sandbox,"*.bak").Length==1,"Leave working setups alone");
            File.AppendAllText(gameInfo,"// later edit\r\n");
            GameSetup.Change(logPath,false,"");
            Check(File.ReadAllBytes(gameInfo).SequenceEqual(stockBytes.Concat(Encoding.UTF8.GetBytes("// later edit\r\n"))),"Restore stock paths without losing later edits or BOM");
        }finally{
            foreach(var file in Directory.GetFiles(sandbox))File.Delete(file);
            Directory.Delete(sandbox);
        }
        var tagged=new LogReader();
        tagged.Consume("Lobby 1 for Match 90 created");
        tagged.Consume(Team(true).Replace("Test11","Waiting for Match 1"));
        tagged.Consume(Team(false));
        Check(tagged.Bridge(100,true)!=null,"Player display text cannot interrupt roster handling");
        var guard=new LogReader();
        guard.Consume("12/24 11:00:01 Lobby 1 for Match 32 created");
        guard.Consume("12/24 11:00:02 [Chat] "+Team(true));
        guard.Consume("12/24 11:00:03 [Chat] OnGameStateChanged: PostGame (8)");
        Check(!guard.HasBridge&&guard.ReadyAt==0&&guard.Id==32,"Chat cannot replace the HUD or end a game");
        Check(!Data.Local(@"\\example.invalid\share\console.log")&&!Data.Local("C:console.log")&&!Data.Local(@"C:\file:stream"),"Reject network, drive-relative and alternate stream paths");
        Check(!Data.SteamPath("steam.exe"),"Steam must resolve to the local installation");
        Check(Feeds.Limited(new StringReader("abc\r\nrest"),4,true)=="abc","Read one bounded broadcast event");
        bool rejected=false;
        try{Feeds.Limited(new StringReader("12345"),4,false);}catch(InvalidDataException){rejected=true;}
        Check(rejected,"Stop oversized responses before parsing");
        rejected=false;
        try{Feeds.Portrait("https://example.invalid/test.png");}catch(InvalidDataException){rejected=true;}
        Check(rejected,"Only use the designated portrait host");
        Check(Data.Account((Data.Offset+42).ToString())==42,"SteamID64 conversion");
        Check(Data.Heroes.All(x=>Prediction.Known(x.Id)),"Every bundled hero has a population estimate");
        var b=new Board{Match=20,Start=1000000,Enemies=Enumerable.Range(0,6)
            .Select(i=>new Player{Id=i+1,HeroId=i==4?7:i+1,Lane=Data.Colors[i/2]}).ToArray(),Source="Swap HUD"};
        var result=Result.Empty(b);
        Check(result.Weak(b)==null&&result.Ranking(b).Length==3,"Instant lane estimates without invented player results");
        double first=result.Pair(b,1);
        var a=HistoryRow(10,990000);
        var miss=HistoryRow(11,995000);
        ((Row)((object[])miss["players"])[0])["stats_time_stamp_s"]=new object[]{180,540};
        result.AddEarly(b,new[]{a,a,miss,HistoryRow(12,999000),HistoryRow(20,992000),HistoryRow(21,998000),HistoryRow(9,1000)});
        var p=result.By[1];
        Check(p.Recent==1&&p.Lanes==1&&p.Led==1&&p.Margin==500&&p.MateGap==500,"Exclude duplicates, missing snapshots, old, unfinished and later games");
        Check(result.By[5].Lanes==0&&result.By[5].Recent==2&&result.By[5].LeadText=="—","Off-hero games help form without inflating hero stats");
        Check(result.Pair(b,1)!=first,"Recent performance updates the estimate");
        var snapshot=result.Copy();p.Margin+=200;
        Check(snapshot.By[1].Margin==500,"Background result snapshots are independent");
        var rich=Result.Empty(b);
        var past=RichHistory();
        rich.AddEarly(b,new[]{past,past,HistoryRow(21,990000)});
        var form=rich.By[1].Early;
        var features=form.Features();
        Check(form.Games==1&&features[6]==50&&features[8]==.75&&Math.Abs(features[9]-.35)<.0001
            &&features[18]==features[9]&&features[Profile.Width+6]==50,"Match every early field to second 360 and its own hero");
        var lane=rich.Pair(b,1);
        Check(!Double.IsNaN(lane)&&lane!=first,"The embedded player model changes the hero-only estimate");
        var saved=rich.Copy();
        var alternate=RichHistory();
        ((Row)((object[])alternate["players"])[0])["stats_denies"]=new object[]{1,12};
        alternate["match_id"]=8;
        rich.AddEarly(b,new[]{alternate});
        Check(saved.Pair(b,1)==lane&&rich.Pair(b,1)!=lane&&saved.By[1].Early.Games==1,"Feature snapshots and cached player scores are independent");
        var partial=RichHistory();
        ((Row)((object[])partial["players"])[0])["stats_shots_hit"]=new object[]{0,null};
        var basic=Result.Empty(b);basic.AddEarly(b,new[]{partial});
        Check(basic.By[1].Early.Games==0&&basic.By[1].Recent==1&&basic.By[2].Early.Games==1,"Keep the basic history when an extra field is missing");
        var t0=b.Copy();t0.EnemySide=0;
        var t1=b.Copy();t1.EnemySide=1;
        Check(Math.Abs(saved.Pair(t0,1)+saved.Pair(t1,1)-2*lane)<.00001&&saved.Pair(t0,1)<lane,"Unknown side is neutral and known side offsets reverse");
        var missing=b.Copy();missing.Enemies[0].Id=-1;
        var ambiguous=Result.Empty(missing);
        ambiguous.AddEarly(missing,new[]{RichHistory()});
        Check(!ambiguous.By[-1].CheckedHistory&&!ambiguous.By[-1].Rated,"An unresolved account never gets a personal rating");
        var original=b.Copy();
        b.Enemies[0].Lane=6;b.Enemies[5].Lane=1;b.Enemies[2].Id=-3;
        Check(original.ReconcileWith(b)&&original.Enemies[0].Lane==6&&original.Enemies[2].Id==3,"A late public response fills IDs and keeps newer HUD lanes");
        var bad=original.Copy();bad.Enemies[0].Id=77;
        Check(!bad.ReconcileWith(b),"Reject mismatched public heroes and accounts");
        var tmp=Path.GetTempFileName();
        try{
            var log=new LogReader();
            var text="Lobby 1 for Match 55 created\n[SCOUT-ROSTER] {\"v\":2,\"teams\":[{\"players\":[{\"n\":\"Dúo\",\"id\":\"123\"}]}]}\n"+Team(true)+"\n"+Team(false)+"\n";
            var bytes=Encoding.UTF8.GetBytes(text);
            int cut=Array.LastIndexOf(bytes,(byte)0xc3)+1;
            File.WriteAllBytes(tmp,bytes.Take(cut).ToArray());log.Scan(tmp);
            Check(log.Bridge(100,true)==null,"Wait for a complete UTF-8 roster line");
            using(var stream=new FileStream(tmp,FileMode.Append))stream.Write(bytes,cut,bytes.Length-cut);
            log.Scan(tmp);var d=log.Bridge(100,true);
            Check(d!=null&&d.Paired&&d.Enemies.Count(x=>x.Name=="Dúo"&&x.Ambiguous&&x.Id<0)==2,"Preserve Unicode and quarantine duplicate names");
            log.Consume("OnGameStateChanged: PostGame (8)");
            log.Consume("Lobby 2 for Match 56 created");
            log.Consume("Lobby 1 for Match 55 destroyed");
            Check(log.Last==55&&log.Id==56&&log.Bridge(100,true)==null,"No roster carried into the next lobby");
            File.WriteAllText(tmp,"Lobby 1 for Match 33 created\n");log.Scan(tmp);
            Check(log.Id==33&&log.Bridge(100,true)==null,"Read a replacement log from the beginning");
        }finally{File.Delete(tmp);}
    }
}
}

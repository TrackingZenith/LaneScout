using System;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace LaneScout {
internal partial class Scout {
    readonly Dictionary<int,Task<BitmapImage>> portraits=new Dictionary<int,Task<BitmapImage>>();
    void Redraw(){
        if(page==View.Accounts)return;
        ShowView();
    }
    void ShowView(){
        switch(page){
            case View.Settings:Settings();return;
            case View.Accounts:Accounts();return;
            case View.Reader:Reader();return;
            case View.Remove:ConfirmRemove();return;
        }
        if(board==null)Home();else MatchView();
    }
    void Home(){
        var s=Stack();
        bool inLobby=active!=0;
        bool launching=launchRequested!=0;
        Button main=null;
        string title="",note="";
        if(busy)title="Loading last match…";
        else if(me==0){main=ActionText("Choose Steam account",()=>Go(View.Accounts),null,true);}
        else if(inLobby)title=log.Started?"Swaps have ended":"Waiting for opponents…";
        else if(!running&&launching)title="Starting Deadlock…";
        else if(!running&&String.IsNullOrEmpty(path))main=ActionText("Find Deadlock",()=>Go(View.Accounts),"folder",true);
        else if(!running&&(!hasReader||!addonsEnabled))
            main=ActionText(hasReader?"Check swap reader":"Enable swap reader",()=>Go(View.Reader),null,true);
        else if(!running)main=ActionText("Launch Deadlock",LaunchGame,"play",true);
        else if(stale){title="Game log disconnected";note="Close Deadlock and launch it here to start logging.";}
        else if(!currentLog)title="Connecting to Deadlock…";
        else if(readerSeen)title="Waiting for a match";
        else if(hasReader&&addonsEnabled)title="Waiting for the HUD…";
        else {title="Swap reader is off";note="Close Deadlock and check the reader in Settings.";}
        if(main!=null)s.Children.Add(main);
        else {
            var headline=T(title,19,Ink,true);headline.Height=44;headline.Padding=new Thickness(0,7,0,0);
            s.Children.Add(headline);
        }
        if(!launching&&!String.IsNullOrEmpty(status)&&status!=title)note=status;
        if(note!="")s.Children.Add(M(Body(note,13,stale?Error:Muted),0,6,0,4));
        if(!inLobby&&!busy&&me>0&&!launching){
            var last=ActionText("Last match",Recent,"history");
            last.HorizontalAlignment=HorizontalAlignment.Center;
            s.Children.Add(M(last,0,9));
        }
        Present(Bar("Lane Scout",null,true),M(s,22,7,22,main==null||s.Children.Count==1?20:12),360,"home");
    }
    FrameworkElement Portrait(Hero h){
        var initial=T(h.Name.Substring(0,1),15,Muted,true);
        initial.TextAlignment=TextAlignment.Center;
        var box=new Border{Width=36,Height=36,Background=B(Hover),CornerRadius=new CornerRadius(4),Child=initial};
        if(!String.IsNullOrWhiteSpace(h.Image))FillPortrait(box,h);
        return box;
    }
    async void FillPortrait(Border box,Hero h){
        try{
            Task<BitmapImage> job;
            if(!portraits.TryGetValue(h.Id,out job)){
                job=Task.Run(delegate{
                    using(var stream=new System.IO.MemoryStream(Feeds.Portrait(h.Image))){
                        var bitmap=new BitmapImage();bitmap.BeginInit();bitmap.DecodePixelWidth=96;
                        bitmap.CacheOption=BitmapCacheOption.OnLoad;bitmap.StreamSource=stream;
                        bitmap.EndInit();bitmap.Freeze();return bitmap;
                    }
                });
                portraits[h.Id]=job;
            }
            var pic=await job;
            if(closed)return;
            var icon=new Image{Source=pic,Width=36,Height=36,Stretch=Stretch.UniformToFill,Clip=new RectangleGeometry(new Rect(0,0,36,36),4,4)};
            RenderOptions.SetBitmapScalingMode(icon,BitmapScalingMode.HighQuality);
            box.Child=icon;
        }catch{ /* Keep initials when the portrait is unavailable. */ }
    }
    TextBlock Figure(string text,bool strong=false,string color=Ink,double size=14){
        var t=T(text,size,color,strong);t.TextAlignment=TextAlignment.Right;return t;
    }
    static readonly double[] cols={-1,60,74,84,64,78};
    FrameworkElement StatsHeader(bool paired){
        var title=GridOf(cols,T("Opponent",12.5,Low),Figure("Games",false,Low,12.5),Figure("Win %",false,Low,12.5),
            Figure("6m lead",false,Low,12.5),Figure("KDA",false,Low,12.5),Figure("Rating",false,Low,12.5));
        title.Children[1].SetValue(FrameworkElement.ToolTipProperty,"Games on this hero over the previous 90 days.");
        title.Children[3].SetValue(FrameworkElement.ToolTipProperty,"Six-minute leads on this hero in the last seven days.");
        title.Children[5].SetValue(FrameworkElement.ToolTipProperty,"Lower means an easier opponent. Based on recent form and hero strength.");
        return M(paired?GridOf(new double[]{97,-1},T("Lane",12.5,Low),title):title,0,0,0,9);
    }
    FrameworkElement PlayerLine(Player p,Player weak){
        var x=stats==null?null:stats.By[p.Id];
        bool rated=x!=null&&x.Rated,played=x!=null&&x.Played>0;
        var link=ActionButton(Glyph("external",Low,15),"Open "+p.Display+" on Statlocker",()=>Open("https://statlocker.gg/profile/"+p.Id+"/heroes"));
        link.Padding=new Thickness(4);link.ToolTip="Statlocker  ·  "+p.Display;link.IsEnabled=p.Id>0;
        if(!link.IsEnabled)link.Visibility=Visibility.Hidden;
        var handle=T(p.Display,12.5,Muted);
        var identity=GridOf(new double[]{46,-1},Portrait(p.Hero),Stack(T(p.Hero.Name,14.5,Ink,true),handle));
        identity.VerticalAlignment=VerticalAlignment.Center;
        identity.ToolTip=p.Display;
        var group=Ends(M(identity,0,0,7),link);
        var games=Figure(played?x.Played.ToString():"—",false,Muted);
        var wr=Figure(played?x.WinText:"—");
        var lead=Figure(rated?x.LeadText:"—");
        var score=Figure(rated?stats.Strength(p).ToString("0.0"):"—",true,Ink,15);
        if(x!=null){
            games.ToolTip=played?(x.Sample!=""?"Small sample. ":"")+x.Played+" games on this hero in 90 days.":"No recent games found.";
            lead.ToolTip=x.Lanes+" games on this hero with lane data in 7 days.";
            wr.ToolTip=x.Wins+" wins in "+x.Played+" games";
            score.ToolTip=rated?x.Recent+" recent lanes across all heroes. "+x.Lanes+" on "+p.Hero.Name+".":"Hero strength only.";
        }
        var row=GridOf(cols,group,games,wr,lead,Figure(played?x.Kda.ToString("0.00"):"—",false,Muted),score);
        row.Height=51;return row;
    }
    FrameworkElement LaneLabel(int lane,bool best){
        double value=stats==null?Double.NaN:stats.Pair(board,lane);
        var name=T(Data.Lane(lane),14,Hue(lane),true);
        var number=T(double.IsNaN(value)?"—":value.ToString("0.0"),19,best?Ink:Muted,true);
        var label=Stack(name,number);label.VerticalAlignment=VerticalAlignment.Center;
        var stripe=new Border{Background=B(Hue(lane)),Width=3,Height=42,VerticalAlignment=VerticalAlignment.Center};
        var cell=GridOf(new double[]{13,-1},M(stripe,0,0,10),label);
        cell.ToolTip="Recent player form, hero strength and duo performance. Lower is easier.";
        return cell;
    }
    void MatchView(){
        var b=board;var r=stats;
        int[] order=r==null?new int[0]:r.Ranking(b);
        int pick=r==null?0:r.Pick(b);
        var weak=r==null?null:r.Weak(b);
        string headline;
        if(!b.Paired)headline=review||log.Started?"Lanes unavailable":"Waiting for lanes…";
        else if(busy&&r==null)headline="Loading hero stats…";
        else if(r==null)headline="Stats unavailable";
        else if(order.Length<2)headline="Not enough data";
        else if(pick==0)headline="Too close to call";
        else headline=Data.Lane(pick)+" lane";
        var line=T(headline,29,pick>0?Hue(pick):Ink,true);
        if(pick>0&&order.Length==2)line.ToolTip="Only two lanes could be rated.";
        var other=Stack();
        if(weak!=null){
            other.Children.Add(Figure("Lowest rated",false,Low,12.5));
            other.Children.Add(M(Figure(weak.Hero.Name,true,Ink,18),0,2));
            other.ToolTip=weak.Display+"  ·  "+r.Strength(weak).ToString("0.0");
        }else if(r!=null&&!r.By.Values.Any(v=>v.Rated)){
            other.Children.Add(Figure("Heroes only",false,Muted,13));
            other.ToolTip=busy?"Checking recent player form…":"No recent lane history available.";
        }
        other.VerticalAlignment=VerticalAlignment.Center;
        var lead=Ends(line,other);lead.MinHeight=44;
        var s=Stack(M(lead,0,2,0,19),StatsHeader(b.Paired));
        if(b.Paired){
            // Keep lane order stable as assignments change.
            foreach(int c in Data.Colors){
                var pair=b.Enemies.Where(p=>p.Lane==c).ToArray();
                var duo=Stack(PlayerLine(pair[0],weak),PlayerLine(pair[1],weak));
                s.Children.Add(Hairline());
                s.Children.Add(M(GridOf(new double[]{97,-1},LaneLabel(c,c==pick),duo),0,5,0,5));
            }
        }else{
            s.Children.Add(Hairline());
            foreach(var p in b.Enemies)s.Children.Add(M(PlayerLine(p,weak),0,2,0,2));
        }
        if(!String.IsNullOrWhiteSpace(status))s.Children.Add(M(Body(status,12.5,Muted),0,8));
        var mode=review?"Last match":log.Started?"Match":"Lane Scout";
        var bar=Bar(mode,review?(Action)Reset:null,true);
        bar.ToolTip=(b.Match>0?"#"+b.Match+"  ·  ":"")+b.Source;
        Present(bar,M(s,24,0,24,17),732,"board");
    }
}
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LaneScout;

class Build {
    const int Fields=16, Game=3+12*Fields;
    static readonly List<int[]> blocks=new List<int[]>();
    static readonly Dictionary<int,int> last=new Dictionary<int,int>();
    static readonly List<int[]> prev=new List<int[]>();
    static readonly List<int[]> totals=new List<int[]>();
    const int Block=2000000;
    static int Mate(int j){return j^1;}
    static int Enemy(int j){return ((j/2+3)%6)*2;}
    static Past Read(int i,int j,int b){
        var a=blocks[b]; int z=i*Game,p=z+3+j*Fields,v=z+3+Mate(j)*Fields,o=z+3+Enemy(j)*Fields;
        var l=totals[b];
        return new Past{ Hero=a[p+1],Duration=a[z+2],Kills=a[p+4],Deaths=a[p+5],Won=a[p+6],
            Souls=a[p+7],Partner=a[v+7],Against=a[o+7]+a[o+Fields+7],
            Damage=a[p+8],Creeps=a[p+9],Denies=a[p+10],EarlyKills=a[p+11],EarlyDeaths=a[p+12],
            Taken=a[p+13],Hits=a[p+14],Misses=a[p+15],
            LobbySouls=l[i*4],LobbyDamage=l[i*4+1],LobbyCreeps=l[i*4+2],LobbyDenies=l[i*4+3],
            Expected=Prediction.Hero(a[p+1],a[p+3]),PartnerExpected=Prediction.Hero(a[v+1],a[v+3]),
            AgainstExpected=Prediction.Hero(a[o+1],a[o+3])+Prediction.Hero(a[o+Fields+1],a[o+3])};
    }
    static void Main(string[] paths) {
        bool audit=paths.Contains("--audit");
        using(var check=audit?new BinaryWriter(new BufferedStream(File.Create("audit.bin"),1048576)):null)
        foreach(string path in paths.Where(s=>s!="--audit")){
            int block=blocks.Count;
            var data=File.ReadAllBytes(path);
            var a=new int[data.Length/4];
            Buffer.BlockCopy(data,0,a,0,data.Length);
            int games=a.Length/Game;
            if(games*Game!=a.Length||games*12>=Block)throw new Exception("Unexpected file size");
            blocks.Add(a);
            var links=new int[games*12];prev.Add(links);
            var l=new int[games*4];totals.Add(l);
            int day=int.Parse(Path.GetFileName(path).Substring(0,2));
            bool emit=audit?day==22:day>=20;
            var row=new float[Profile.Count+2];
            var bytes=new byte[4*row.Length];
            using(var output=emit&&!audit?new BufferedStream(File.Create(path+".stats"),1048576):null){
                Record first=null;
                for(int i=0;i<games;i++){
                    int start=i*Game,now=a[start+1];
                    for(int j=0;j<12;j++){
                        int p=start+3+j*Fields;
                        for(int k=0;k<4;k++)l[4*i+k]+=a[p+7+k];
                        int index;
                        int id=a[p];
                        last.TryGetValue(id,out index);
                        links[i*12+j]=index;last[id]=block*Block+i*12+j+1;
                        if(!emit)continue;
                        var profile=new Profile();
                        int shared=0;
                        var old=new Record();
                        while(index>0){
                            int b=(index-1)/Block,x=(index-1)%Block,game=x/12,t=game*Game;
                            var h=blocks[b];
                            if(h[t+1]<now-604800)break;
                            if(h[t+1]+h[t+2]<now && h[t]<a[start]){
                                var g=Read(game,x%12,b);
                                bool same=g.Hero==a[p+1];
                                profile.Add(g,same);
                                old.AddGame(same,g.Souls,g.Partner,g.Against,g.Won!=0,g.Kills,g.Deaths,g.Duration);
                                if(h[t+3+Mate(x%12)*Fields]==a[start+3+Mate(j)*Fields])shared++;
                            }
                            index=prev[b][x];
                        }
                        if(audit){
                            old.Early=profile;old.CheckedHistory=true;
                            if(j%2==0){first=old;continue;}
                            int left=a[p-Fields+1],right=a[p+1],lane=a[p+3];
                            check.Write(Prediction.Hero(left,lane)+Prediction.Hero(right,lane)+Prediction.Duo(left,right)
                                +Prediction.Form(first)+Prediction.Form(old));
                            check.Write(50*(Prediction.Pair(left,right,lane,first,old,a[p+2])-50));
                            continue;
                        }
                        var values=profile.Features();
                        for(int k=0;k<values.Length;k++)row[k]=(float)values[k];
                        row[Profile.Count]=(float)Prediction.Form(old);
                        row[Profile.Count+1]=shared;
                        Buffer.BlockCopy(row,0,bytes,0,bytes.Length);
                        output.Write(bytes,0,bytes.Length);
                    }
                }
            }
            Console.WriteLine("{0}: {1} games",path,games);
        }
    }
}

using System;

namespace LaneScout {
// One completed game from the seven-day window. Lobby totals include all 12 players.
internal struct Past {
    public int Hero, Duration, Kills, Deaths, Won, Souls, Partner, Against;
    public int Damage, Taken, Creeps, Denies, EarlyKills, EarlyDeaths, Hits, Misses;
    public int LobbySouls, LobbyDamage, LobbyCreeps, LobbyDenies;
    public double Expected, PartnerExpected, AgainstExpected;
}
internal sealed class Profile {
    public const int Width=25;
    public const int Count=Width*2+4;
    readonly double[] sums=new double[Count];
    double? cached;
    public double Score {get{
        if(!cached.HasValue)cached=Prediction.Evaluate(Features());
        return cached.Value;
    }}
    public Profile Copy(){var p=new Profile();sums.CopyTo(p.sums,0);return p;}
    public int Games {get{return (int)sums[0];}}
    public void Add(Past g,bool same) {
        cached=null;
        Accumulate(g,0);
        if(same)Accumulate(g,Width);
    }
    static double Bound(double value,double limit){return Math.Max(-limit,Math.Min(limit,value));}
    void Accumulate(Past g,int k){
        double gap=Bound(g.Souls+g.Partner-g.Against,4000);
        double mate=Bound(g.Souls-g.Partner,2000);
        sums[k]++;
        sums[k+1]+=gap;
        sums[k+2]+=mate;
        sums[k+3]+=g.Won-.5;
        sums[k+4]+=g.Kills-.004*g.Duration;
        sums[k+5]+=g.Deaths-.004*g.Duration;
        sums[k+6]+=g.Damage-2050;
        sums[k+7]+=g.Taken-2050;
        sums[k+8]+=g.Creeps-13;
        sums[k+9]+=g.Denies-1.6;
        sums[k+10]+=g.EarlyKills-.72;
        sums[k+11]+=g.EarlyDeaths-.72;
        sums[k+12]+=g.Hits-320;
        sums[k+13]+=g.Misses-310;
        sums[k+14]+=g.Souls-3650;
        sums[k+15]+=g.LobbySouls/12.0-3650;
        sums[k+16]+=g.LobbyDamage/12.0-2050;
        sums[k+17]+=g.LobbyCreeps/12.0-13;
        sums[k+18]+=g.LobbyDenies/12.0-1.6;
        sums[k+19]+=g.Expected;
        sums[k+20]+=g.PartnerExpected;
        sums[k+21]+=g.AgainstExpected;
        sums[k+22]+=g.Duration-1800;
        sums[k+23]+=Math.Abs(gap)-1000;
        sums[k+24]+=Math.Abs(mate)-400;
    }
    public double[] Features(){
        var x=(double[])sums.Clone();
        double n=x[0],m=x[Width];
        for(int i=1;i<Width;i++){
            x[i]/=n+3;
            x[Width+i]/=m+3;
        }
        x[0]=n/(n+2);
        x[Width]=m/(m+3);
        x[Width*2]=n>0?1:0;
        x[Width*2+1]=m>0?1:0;
        x[Width*2+2]=Math.Log(1+n);
        x[Width*2+3]=Math.Log(1+m);
        return x;
    }
}
}

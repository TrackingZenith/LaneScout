using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;

namespace LaneScout {
// Frozen population model. The embedded table has no player IDs or raw matches.
internal static class Prediction {
    static readonly Dictionary<int,double[]> heroes=new Dictionary<int,double[]>();
    static readonly Dictionary<long,double> pairs=new Dictionary<long,double>();
    static readonly double[] w;
    static readonly double[] beta;
    static readonly List<double[]> trees=new List<double[]>();
    static readonly double missing;
    static long Key(int a,int b){return ((long)Math.Min(a,b)<<32)|(uint)Math.Max(a,b);}
    static Prediction(){
        using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("model.tsv"))
        using(var file=new StreamReader(s)){
            for(string row;(row=file.ReadLine())!=null;){
                if(row.Length==0||row[0]=='#')continue;
                var t=row.Split('\t');
                var v=t.Skip(1).Select(x=>Double.Parse(x,CultureInfo.InvariantCulture)).ToArray();
                switch(t[0]){
                    case "W": w=v;break;
                    case "H": heroes.Add((int)v[0],v.Skip(1).ToArray());break;
                    case "P": pairs.Add(Key((int)v[0],(int)v[1]),v[2]);break;
                }
            }
        }
        if(w==null||w.Length!=9||heroes.Count==0)throw new InvalidDataException("Missing lane model.");
        using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("form.tsv"))
        using(var file=new StreamReader(s)){
            for(string row;(row=file.ReadLine())!=null;){
                if(row.Length==0||row[0]=='#')continue;
                var t=row.Split('\t');
                var v=t.Skip(1).Select(x=>Double.Parse(x,CultureInfo.InvariantCulture)).ToArray();
                if(t[0]=="B")beta=v;
                else if(t[0]=="T"&&v.Length%3==0)trees.Add(v);
                else throw new InvalidDataException("Invalid lane weights.");
            }
        }
        if(beta==null||beta.Length!=Profile.Count+5||trees.Count==0)throw new InvalidDataException("Missing player model.");
        missing=Evaluate(new double[Profile.Count]);
    }
    public static bool Known(int hero){return heroes.ContainsKey(hero);}
    public static double Hero(int hero,int lane){
        double[] scores;
        return heroes.TryGetValue(hero,out scores)?scores[lane==1?1:lane==4?2:lane==6?3:0]:0;
    }
    public static double Duo(int a,int b){
        double value;
        return pairs.TryGetValue(Key(a,b),out value)?value:0;
    }
    // Conditional coefficients were fitted together, including a control for wins
    // when comparing kills and deaths. They are not standalone importance weights.
    public static double Form(Record r){
        if(r==null||r.Recent==0)return 0;
        double n=r.Recent,m=r.Lanes;
        double overall=(w[0]*r.Margin+w[1]*r.MateGap+w[2]*(r.RecentWins-.5*n)
            +w[3]*(r.RecentKills-.004*r.Seconds)+w[4]*(r.RecentDeaths-.004*r.Seconds))/(n+3);
        double specific=(m>0?w[5]:0)+w[6]*r.HeroMargin/(m+3);
        return overall+specific+w[7]*n/(n+2)+w[8]*m/(m+3)-156;
    }
    public const double MinimumGap=.5;
    // Same single-precision feature representation as the training matrix.
    internal static double Evaluate(double[] x){
        double score=0;
        for(int k=0;k<Profile.Count;k++){
            x[k]=(float)x[k];
            score+=beta[k]*x[k];
        }
        foreach(var tree in trees){
            int i=0;
            while(tree[i]>=0)
                i=x[(int)tree[i]]<=tree[i+1]?i+3:3*(int)tree[i+2];
            score+=tree[i+1];
        }
        return score;
    }
    static double Recent(Record r){
        // Center known profiles at the rounded training mean. Applying the same
        // offset to each verified player leaves comparisons unchanged. Unresolved
        // IDs, truncated responses and failed requests stay at the neutral prior.
        if(r==null)return 0;
        const double origin=200;
        if(r.Early.Games>0)return r.Early.Score-origin;
        if(r.Recent>0)return Form(r);
        return r.CheckedHistory?missing-origin:0;
    }
    static double Side(int lane,int side){
        if(side!=0&&side!=1)return 0;
        int color=Array.IndexOf(Data.Colors,lane);
        return color<0?0:(side==0?1:-1)*beta[Profile.Count+2+color];
    }
    public static double Individual(int hero,int lane,Record r){
        return 50+(beta[Profile.Count]*Hero(hero,lane)+Recent(r))/25;
    }
    public static double Pair(int a,int b,int lane,Record first,Record second,int side=-1){
        return 50+(beta[Profile.Count]*(Hero(a,lane)+Hero(b,lane))+beta[Profile.Count+1]*Duo(a,b)
            +Side(lane,side)+Recent(first)+Recent(second))/50;
    }
}
}

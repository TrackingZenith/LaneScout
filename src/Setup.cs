using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace LaneScout {
internal static class GameSetup {
    static readonly UTF8Encoding Utf8=new UTF8Encoding(false,true);
    const string Marker="// Lane Scout";
    static string Insert(string path,string nl){
        string entries=path=="citadel"?"Game\tcitadel/addons"+nl+"\t\t\t":"";
        return "\t\t\t"+Marker+" "+path+nl+"\t\t\t"+entries+"Mod\t"+path+nl+"\t\t\tWrite\t"+path+nl;
    }
    // Only extend the two stock mounts. Preserve comments, line endings, BOM,
    // localization and everything outside SearchPaths byte for byte.
    internal static string Enable(string original){
        var blocks=Regex.Matches(original,@"(?im)^\uFEFF?[ \t]*""?SearchPaths""?\s*\{(?<body>[^{}]*)\}");
        if(blocks.Count!=1||original.Contains(Marker))throw Unsupported();
        var body=blocks[0].Groups["body"];
        string section=body.Value;
        string clean=Regex.Replace(section,@"(?m)//[^\n]*","").Replace("\"","");
        if(!Regex.IsMatch(clean,@"(?i)^\s*(?:Game_UILanguage\s+citadel_\*LANGUAGE\*\s+)?(?:Game_LowViolence\s+citadel_lv\s+)?Game\s+citadel\s+Game\s+core\s*$"))
            throw Unsupported();
        var mounts=Regex.Matches(section,@"(?im)^[ \t]*""?Game""?[ \t]+""?(citadel|core)""?[ \t]*(?://[^\n]*)?\r?$");
        if(mounts.Count!=2)throw Unsupported();
        string nl=section.Contains("\r\n")?"\r\n":"\n";
        return original.Insert(body.Index+mounts[1].Index,Insert("core",nl))
            .Insert(body.Index+mounts[0].Index,Insert("citadel",nl));
    }
    static InvalidDataException Unsupported(){
        return new InvalidDataException("Custom game settings found. Enable add-ons in your mod manager and try again.");
    }
    static byte[] ReadConfig(string file){
        if(!Data.Local(file)||new FileInfo(file).Length>2000000)throw Unsupported();
        return File.ReadAllBytes(file);
    }
    public static void Change(string log,bool enable,string reader){
        string dir=Path.GetDirectoryName(log),file=Path.Combine(dir,"gameinfo.gi");
        if(enable&&Data.AddonsEnabled(log))return;
        var before=ReadConfig(file);
        string original=Utf8.GetString(before),after;
        if(enable){
            after=Enable(original);
        }else{
            if(!original.Contains(Marker))return;
            // Never disable someone else's add-ons or restore a stale backup.
            if(OtherFiles(dir,reader))return;
            string nl=original.Contains(Insert("citadel","\r\n"))?"\r\n":"\n";
            after=original.Replace(Insert("citadel",nl),"").Replace(Insert("core",nl),"");
            try{if(Enable(after)!=original)return;}catch(InvalidDataException){return;}
        }
        string temp=file+".lanescout-"+Guid.NewGuid().ToString("N")+".tmp";
        string backup=temp+".bak";
        bool created=false;
        try{
            var bytes=Utf8.GetBytes(after);
            using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                created=true;output.Write(bytes,0,bytes.Length);output.Flush(true);
            }
            if(!Data.GameDirectory(log)||!Data.Local(temp)||!ReadConfig(file).SequenceEqual(before)
                ||!Data.Local(Path.Combine(dir,"addons"))||OtherFiles(dir,reader))
                throw new InvalidDataException("Game files changed. Check your add-ons and try again.");
            File.Replace(temp,file,backup);
            created=false;
            if(!ReadConfig(backup).SequenceEqual(before)||!ReadConfig(file).SequenceEqual(bytes)||Data.AddonsEnabled(log)!=enable){
                if(ReadConfig(file).SequenceEqual(bytes))File.Replace(backup,file,null);
                throw new IOException("Game settings changed during installation.");
            }
        }finally{if(created&&Data.Local(temp))File.Delete(temp);}
    }
    public static bool OtherFiles(string dir,string reader){
        var folder=Path.Combine(dir,"addons");
        if(!Data.Local(folder))throw Unsupported();
        return Directory.Exists(folder)&&Directory.EnumerateFileSystemEntries(folder)
            .Any(f=>!String.Equals(f,reader,StringComparison.OrdinalIgnoreCase));
    }
}
}

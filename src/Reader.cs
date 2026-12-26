using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading;

namespace LaneScout {
internal static class ReaderPackage {
    const string TemplateUrl="https://raw.githubusercontent.com/deadlock-mod-manager/deadlock-mod-manager/main/apps/desktop/src-tauri/src/panorama/script_template.vjs_c";
    static byte[] Resource(string name){
        using(var input=Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
        using(var output=new MemoryStream()){input.CopyTo(output);return output.ToArray();}
    }
    static readonly byte[] recipe=Resource("reader.bin");
    public static readonly int Size=BitConverter.ToInt32(recipe,0);
    static bool Check(byte[] data,int index){
        using(var sha=SHA256.Create())return sha.ComputeHash(data).SequenceEqual(recipe.Skip(4+32*index).Take(32));
    }
    public static bool Matches(byte[] bytes){return bytes.Length==Size&&Check(bytes,0);}
    static byte[] FetchTemplate(){
        var req=(HttpWebRequest)WebRequest.Create(TemplateUrl);
        req.Timeout=req.ReadWriteTimeout=10000;req.AllowAutoRedirect=false;
        using(var timer=new Timer(_=>req.Abort(),null,15000,Timeout.Infinite))
        using(var response=(HttpWebResponse)req.GetResponse())
        using(var reader=new BinaryReader(response.GetResponseStream())){
            var data=reader.ReadBytes(1105);
            if(response.StatusCode!=HttpStatusCode.OK||!Check(data,2))
                throw new InvalidDataException("Template verification failed. No files were changed.");
            return data;
        }
    }
    // Locate the compiled HUD in the local Source 2 directory. Only accept an
    // exact digest match, even if another entry shares the same basename.
    static byte[] Hud(string folder){
        string index=Path.Combine(folder,"pak01_dir.vpk");
        if(!Data.Local(index))throw new IOException();
        using(var file=new BinaryReader(File.OpenRead(index))){
            if(file.ReadUInt32()!=0x55aa1234)throw new InvalidDataException("Invalid game archive.");
            uint version=file.ReadUInt32(),length=file.ReadUInt32();
            if((version!=1&&version!=2)||length>128*1024*1024)throw new InvalidDataException("Unsupported game archive.");
            if(version==2)file.ReadBytes(16);
            long end=file.BaseStream.Position+length;
            var tree=file.ReadBytes((int)length);
            var needle=Encoding.ASCII.GetBytes("citadel_hud_top_bar_team\0");
            for(int i=0;i+needle.Length+18<=tree.Length;i++){
                if(tree[i]!='c'||tree[i+1]!='i')continue;
                int k=2;while(k<needle.Length&&tree[i+k]==needle[k])k++;
                if(k!=needle.Length)continue;
                int p=i+k;
                int preload=BitConverter.ToUInt16(tree,p+4),shard=BitConverter.ToUInt16(tree,p+6);
                long offset=BitConverter.ToUInt32(tree,p+8);
                uint size=BitConverter.ToUInt32(tree,p+12);
                if(BitConverter.ToUInt16(tree,p+16)!=65535||size>1048576||p+18+preload>tree.Length)continue;
                string source=index;
                if(shard==0x7fff)offset+=end;
                else source=Path.Combine(folder,"pak01_"+shard.ToString("000")+".vpk");
                if(!Data.Local(source)||!File.Exists(source))continue;
                using(var data=new BinaryReader(File.OpenRead(source))){
                    if(offset+size>data.BaseStream.Length)continue;
                    data.BaseStream.Position=offset;
                    var candidate=tree.Skip(p+18).Take(preload).Concat(data.ReadBytes((int)size)).ToArray();
                    if(Check(candidate,1))return candidate;
                }
            }
        }
        throw new InvalidDataException("Deadlock's HUD differs from this build. Check for a Lane Scout update.");
    }
    public static byte[] Build(string folder){
        var local=Hud(folder);
        var input=local.Concat(FetchTemplate()).Concat(Resource("Scout.js")).ToArray();
        using(var r=new BinaryReader(new MemoryStream(recipe)))
        using(var output=new MemoryStream()){
            r.BaseStream.Position=100;
            while(r.BaseStream.Position<recipe.Length){
                int code=r.ReadInt32(),length=code&int.MaxValue;
                if(length>Size-output.Length)throw new InvalidDataException("Invalid reader size.");
                if(code<0)output.Write(input,r.ReadInt32(),length);
                else output.Write(r.ReadBytes(length),0,length);
            }
            var result=output.ToArray();
            if(!Matches(result))throw new InvalidDataException("Reader verification failed. No files were changed.");
            return result;
        }
    }
}
}

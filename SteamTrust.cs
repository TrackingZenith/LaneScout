using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;

namespace LaneScout {
internal static class SteamTrust {
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct FileInfo {
        public uint size;
        [MarshalAs(UnmanagedType.LPWStr)]public string path;
        public IntPtr handle,subject;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Trust {
        public uint size;
        public IntPtr policy,client;
        public uint ui,revocation,kind;
        public IntPtr file;
        public uint state;
        public IntPtr data,url;
        public uint flags,context;
        public IntPtr settings;
    }
    [DllImport("wintrust.dll",ExactSpelling=true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    static extern int WinVerifyTrust(IntPtr hwnd,ref Guid policy,ref Trust trust);

    // Hold the file open without sharing writes or deletion until Process.Start returns.
    public static bool Verified(string path,FileStream locked){
        if(!Data.SteamPath(path)||!String.Equals(locked.Name,Path.GetFullPath(path),StringComparison.OrdinalIgnoreCase))return false;
        var action=new Guid("00AAC56B-CD44-11D0-8CC2-00C04FC295EE");
        var info=new FileInfo{size=(uint)Marshal.SizeOf(typeof(FileInfo)),path=path,handle=locked.SafeFileHandle.DangerousGetHandle()};
        var ptr=Marshal.AllocHGlobal((int)info.size);
        try{
            Marshal.StructureToPtr(info,ptr,false);
            try{
                // No UI, embedded Authenticode signature, local certificate cache only.
                var trust=new Trust{size=(uint)Marshal.SizeOf(typeof(Trust)),file=ptr,kind=1,ui=2,flags=0x1000};
                if(WinVerifyTrust(new IntPtr(-1),ref action,ref trust)!=0)return false;
                var cert=new X509Certificate2(X509Certificate.CreateFromSignedFile(path));
                try{
                    var publisher=cert.GetNameInfo(X509NameType.SimpleName,false);
                    return publisher=="Valve Corp."||publisher=="Valve Corporation";
                }finally{cert.Reset();}
            }finally{Marshal.DestroyStructure(ptr,typeof(FileInfo));}
        }finally{Marshal.FreeHGlobal(ptr);}
    }
}
}

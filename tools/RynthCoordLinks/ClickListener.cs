using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace RynthCoordLinks;

// Use only RynthCore.Loader's generation-aware hook facade. Never initialize,
// disable or remove the host's other hooks. ACBindings gmMainChatUI.IIDStringClick.
internal sealed unsafe class ClickListener
{
    [DllImport("kernel32.dll", ExactSpelling=true, CharSet=CharSet.Unicode)]
    static extern nint GetModuleHandleW(string? name);
    [UnmanagedFunctionPointer(CallingConvention.ThisCall)]
    delegate void Notice(nint self,int kind,int id,nint label);

    readonly Notice callback;
    readonly Func<int,int,bool> claim;
    Notice? original;
    volatile bool active;
    nint target;
    delegate* unmanaged[Stdcall]<nint,int> remove;
    GCHandle root;
    internal ClickListener(Func<int,int,bool> receive) { claim=receive; callback=Dispatch; }
    void Dispatch(nint self,int kind,int id,nint label)
    {
        try { if(active && claim(kind,id)) return; } catch { }
        original!(self,kind,id,label);
    }
    internal const string ClientHash="BCA95BBEBED4B9ED1FF09D0DA83144E2FC4208F63AD7ADA5CB47C3CA207CCBA9";
    internal const int HandlerRva=0xcda80;
    internal static readonly byte[] Expected=Convert.FromHexString("817C240401000010568BF17515E86E62020084C0750C8B442410508BCEE8AE7302005EC20C00");
    internal string Start()
    {
        if(IntPtr.Size!=4 || Environment.ProcessPath is not string path ||
            !Path.GetFileName(path).Equals("acclient.exe",StringComparison.OrdinalIgnoreCase)) return "unsupported process";
        using(var stream=File.OpenRead(path))
            if(Convert.ToHexString(SHA256.HashData(stream))!=ClientHash) return "unknown AC client version";
        nint loader=GetModuleHandleW("RynthCore.Loader.dll");
        if(loader==0) return "Rynth loader unavailable";
        nint Export(string name)=>NativeLibrary.GetExport(loader,name);
        if(((delegate* unmanaged[Stdcall]<int>)Export("RcHooks_Version"))()!=1) return "unknown loader API";
        var create=(delegate* unmanaged[Stdcall]<nint,nint,nint*,int>)Export("MH_CreateHook");
        var enable=(delegate* unmanaged[Stdcall]<nint,int>)Export("MH_EnableHook");
        remove=(delegate* unmanaged[Stdcall]<nint,int>)Export("MH_RemoveHook");
        nint image=GetModuleHandleW(null);
        if(image==0) return "client unavailable";
        nint address=image+HandlerRva;
        if(!new ReadOnlySpan<byte>((void*)address,Expected.Length).SequenceEqual(Expected)) return "client callback changed or already in use";
        nint prior=0;
        root=GCHandle.Alloc(callback);
        try {
            int code=create(address,Marshal.GetFunctionPointerForDelegate(callback),&prior);
            if(code!=0) return "listener registration "+code;
            target=address;
            original=Marshal.GetDelegateForFunctionPointer<Notice>(prior);
            code=enable(address);
            if(code!=0) return "listener activation "+code;
            active=true;
            return "ready";
        }
        finally { if(!active) Stop(); }
    }
    internal void Stop()
    {
        active=false;
        if(target!=0)
        {
            int rc=remove(target);
            // Keep a pass-through callback alive if the host could not detach it.
            if(rc!=0 && rc!=4) return;
            target=0;
        }
        if(root.IsAllocated) root.Free();
    }
}

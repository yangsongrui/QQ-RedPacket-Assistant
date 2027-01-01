using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace QQNative {
// Accessibility notifications are hints to request a NEW snapshot. They convey
// no permission to click, scroll, send, or trust the previous element tree.
// Only already verified QQ top-level windows can wake the worker. The callback
// does not fetch properties, read text or call back into another application.
internal sealed class WindowWake : IDisposable {
    const uint RefreshMessage=0x8000+101, CloseMessage=0x8000+102;
    const uint NameChanged=0x800c, ObjectShown=0x8002, Reordered=0x8004;
#if WAKE_FIXTURE
    // The synthetic WPF window lives in the test runner's own process.
    const uint Flags=0;
#else
    const uint Flags=2; // WINEVENT_OUTOFCONTEXT | WINEVENT_SKIPOWNPROCESS
#endif
    [StructLayout(LayoutKind.Sequential)]
    struct Message {
        internal IntPtr Window;
        internal uint Id;
        internal UIntPtr WParam;
        internal IntPtr LParam;
        internal uint Time;
        internal int X,Y;
        internal uint Private;
    }
    delegate void Notice(IntPtr registration,uint type,IntPtr window,int obj,int child,uint from,uint tick);
    [DllImport("user32.dll")]
    static extern IntPtr SetWinEventHook(uint first,uint last,IntPtr module,Notice callback,uint pid,uint thread,uint flags);
    [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr handle);
    [DllImport("user32.dll",EntryPoint="PeekMessageW")]
    static extern bool PeekMessage(out Message m,IntPtr win,uint first,uint last,uint remove);
    [DllImport("user32.dll",EntryPoint="GetMessageW")]
    static extern int GetMessage(out Message m,IntPtr win,uint first,uint last);
    [DllImport("user32.dll",EntryPoint="PostThreadMessageW")]
    static extern bool PostThreadMessage(uint thread,uint msg,UIntPtr w,IntPtr l);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();

    readonly AutoResetEvent changed=new AutoResetEvent(false);
    readonly WaitHandle[] waits;
    readonly Notice listener;
    readonly Thread pump;
    readonly object sync=new object();
    volatile bool disposed;
    uint threadId;
    readonly List<IntPtr> registrations=new List<IntPtr>();
    Dictionary<IntPtr,int> wanted=new Dictionary<IntPtr,int>();
    Dictionary<IntPtr,int> active=new Dictionary<IntPtr,int>();
    int lastTick;
    int version;
    internal int Version {get{return Volatile.Read(ref version);}}
    volatile bool listening;
    internal bool Listening {get{return listening;}}

    internal WindowWake(WaitHandle stop){
        waits=new WaitHandle[]{stop,changed};
        listener=OnChange;
        pump=new Thread(Dispatch){IsBackground=true,Name="QQ window notifications"};
        pump.SetApartmentState(ApartmentState.MTA);
        pump.Start();
    }
    internal void Watch(IEnumerable<Surface> verified,IntPtr reloadingTray=default(IntPtr)){
        var next=new Dictionary<IntPtr,int>();
        foreach(var p in verified){
            if(p.Snapshot&&p.Permit!=null&&p.Permit.Target==p.H&&p.Permit.ProcessId==p.Pid&&
               p.Pid>0&&p.H!=IntPtr.Zero&&(p.Permit.MainPriority||p.Permit.Detached))next[p.H]=p.Pid;
        }
        // Keep an existing notification subscription through a short empty
        // virtual-list frame. This is not a new target or an action permit.
        int pid;
        if(reloadingTray!=IntPtr.Zero&&wanted.TryGetValue(reloadingTray,out pid)&&
           Win.Owner(reloadingTray)==pid&&Win.TrayHidden(reloadingTray))next[reloadingTray]=pid;
        if(wanted.Count==next.Count&&wanted.All(x=>next.ContainsKey(x.Key)&&next[x.Key]==x.Value))return;
        lock(sync){
            if(disposed)return;
            wanted=next;
            if(threadId!=0)PostThreadMessage(threadId,RefreshMessage,UIntPtr.Zero,IntPtr.Zero);
        }
    }
    void Clear(){
        listening=false;
        foreach(var h in registrations)UnhookWinEvent(h);
        registrations.Clear();
    }
    void Register(uint first,uint last,int pid){
        if(pid<=0)return; // zero would subscribe to all processes
        var h=SetWinEventHook(first,last,IntPtr.Zero,listener,(uint)pid,0,Flags);
        if(h!=IntPtr.Zero)registrations.Add(h);
    }
    void Rebind(){
        Dictionary<IntPtr,int> pending;
        lock(sync){pending=wanted;}
        if(Object.ReferenceEquals(pending,active))return;
        Clear();
        active=pending;
        foreach(int pid in active.Values.Distinct().Take(8)){
            Register(ObjectShown,Reordered,pid);
            Register(NameChanged,NameChanged,pid);
        }
        listening=registrations.Count!=0;
    }
    void Dispatch(){
        try{
            Message message;
            PeekMessage(out message,IntPtr.Zero,0,0,0);
            lock(sync){if(disposed)return;threadId=GetCurrentThreadId();}
            Rebind();
            while(!disposed&&GetMessage(out message,IntPtr.Zero,0,0)>0){
                if(message.Id==CloseMessage)break;
                if(message.Id==RefreshMessage)Rebind();
            }
        }catch(Exception){ /* A failed subscription leaves the normal polling path intact. */ }
        finally{
            Clear();
            lock(sync){threadId=0;}
        }
    }
    void OnChange(IntPtr registration,uint type,IntPtr window,int obj,int child,uint from,uint tick){
        if(disposed||window==IntPtr.Zero||!registrations.Contains(registration))return;
        int now=Environment.TickCount;
        if(unchecked((uint)(now-lastTick))<12)return;
        var root=Win.GetAncestor(window,2);
        int pid;
        if(root==IntPtr.Zero||!active.TryGetValue(root,out pid)||Win.Owner(root)!=pid)return;
        lastTick=now;
        Interlocked.Increment(ref version);
        try{changed.Set();}catch(ObjectDisposedException){}
    }
    internal bool Wait(int delay,int minimum){
        if(delay<=minimum||!listening)return waits[0].WaitOne(delay);
        long start=Stopwatch.GetTimestamp();
        int index=WaitHandle.WaitAny(waits,delay);
        if(index==0)return true;
        if(index!=1)return false;
        // A burst of list changes must never put the reader in a spin loop.
        long elapsed=(Stopwatch.GetTimestamp()-start)*1000/Stopwatch.Frequency;
        return elapsed<minimum&&waits[0].WaitOne(minimum-(int)elapsed);
    }
    public void Dispose(){
        lock(sync){
            if(disposed)return;
            disposed=true;
            if(threadId!=0)PostThreadMessage(threadId,CloseMessage,UIntPtr.Zero,IntPtr.Zero);
        }
        pump.Join(350);
        changed.Dispose();
    }
}
}

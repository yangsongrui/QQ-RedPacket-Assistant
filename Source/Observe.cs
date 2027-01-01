using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
namespace QQNative {
internal sealed class Observer {
    readonly ManualResetEvent stop = new ManualResetEvent(false);
    readonly Options opt;
    internal Action<string> Log;
    internal Action<Totals> OnFrame;
    internal Action Stopped;
    internal Observer(Options o){opt=o;opt.Stopped=delegate{return stop.WaitOne(0);};}
    internal void Start(){
        var thread=new Thread(Loop){Name="QQ native UI reader",IsBackground=true};
        thread.SetApartmentState(ApartmentState.MTA);thread.Start();
    }
    internal void Stop(){stop.Set();}
    internal void RequestReceiptDismissal(string key){
        if(!opt.ObserveOnly&&!opt.Stopped()&&opt.Priority&&opt.Quiet&&opt.Protect&&key!=null)
            Interlocked.Exchange(ref opt.DismissRequest,key);
    }
    internal void RequestFolderReturn(string key){
        if(!String.IsNullOrEmpty(key)&&FolderReturn.Enabled(opt))
            Interlocked.Exchange(ref opt.FolderReturnRequest,key);
    }
    internal void SetSweep(bool enabled,bool always,bool folder,bool topOnly=false){
        if(topOnly)enabled=always=folder=false;
        bool change=enabled!=opt.Sweep||folder!=opt.Folders||always!=opt.SweepVisible||topOnly!=opt.TopOnly;
        if(topOnly)opt.TopOnly=true;
        opt.SweepVisible=always;opt.Folders=folder;opt.Sweep=enabled;
        if(!topOnly)opt.TopOnly=false;
        if(change){
            Interlocked.Increment(ref opt.FolderEpoch);
            Interlocked.Exchange(ref opt.FolderReturnRequest,null);
        }
    }
    internal static int Delay(bool priority,bool guarded,bool quiet,int windows,bool busy,int scanMs,long elapsed){
        if(priority){
            // Keep slow renderers responsive to the user. Fast clients can run
            // shorter cycles, including while the virtual list re-materializes.
            if(windows==0)return (int)Math.Max(24,220-elapsed);
            int target=busy?26:Math.Max(56,scanMs+Math.Max(14,Math.Min(450,scanMs*2/5)));
            return (int)Math.Max(busy?6:12,target-elapsed);
        }
        long interval=windows==0?(guarded?620:950):busy?105:quiet?350:280;
        if(guarded&&!busy)interval=Math.Max(interval,Math.Min(1800,4L*scanMs));
        return (int)Math.Max(55,interval-elapsed);
    }
    internal static int MinimumDelay(bool busy,int scanMs,long elapsed){
        if(busy)return 6;
        if(scanMs>=100)return Math.Min(450,scanMs*2/5);
        return (int)Math.Max(Math.Max(10,scanMs/3),34-elapsed);
    }
    // Two fresh, immediate reads at most. A new renderer change while
    // reading the idle first screen may request one recheck from the same
    // budget. Never spin on an empty window,
    // user input, a rejected command, a slow renderer or an idle list.
    internal static int TopDelay(int normal,bool active,bool busy,bool accepted,bool blocked,
                                 int scanMs,long elapsed,ref int consecutive,bool changed=false){
        bool fast=busy?accepted||changed:changed&&consecutive==0;
        if(active&&!blocked&&fast&&scanMs<100&&consecutive<2){
            consecutive++;return 0;
        }
        consecutive=0;
        if(!active||blocked||scanMs>=100)return normal;
        if(busy)return Math.Min(normal,(int)Math.Max(4,18-elapsed));
        return Math.Min(normal,(int)Math.Max(Math.Max(9,scanMs/4),42-elapsed));
    }
    void Loop(){
        var meter=Stopwatch.StartNew();
        opt.ElapsedMs=()=>meter.ElapsedMilliseconds;
        var scan=new Scanner(opt.Quiet,opt.Protect,true){Prefetch=opt.Priority&&!opt.ObserveOnly};
        var guard=scan.Protect?new ChatGuard{Priority=opt.Priority,InputMode=opt.InputMode}:null;
        var flow=new WindowFlows(opt,new DesktopActions(opt),delegate(string s){if(!opt.Stopped())Log(s);});
        var sweep=new RangeScan(opt,delegate(string s){if(!opt.Stopped())Log(s);});
        var top=new TopWatch(opt,delegate(string s){if(!opt.Stopped())Log(s);});
        int consecutive=0;
        long last=-1000,problem=-30000,slow=-30000,previous=-1;
        WindowWake wake=null;
        bool yielding=false;
        try {
            if(opt.Priority&&!opt.ObserveOnly&&guard!=null){
                try{wake=new WindowWake(stop);}catch(Exception){/* Timed scanning is always available. */}
            }
            while(!opt.Stopped()){
                long start=meter.ElapsedMilliseconds;
                if(previous>=0)flow.T.PeriodMs=(int)Math.Min(99999,start-previous);
                previous=start;
                bool changed=false;
                try{
                    int version=wake==null?0:wake.Version;
                    var pages=scan.Read();
                    if(opt.Stopped())break;
                    if(scan.Ambiguous){
                        flow.T.Status=scan.DiscoveryIssue;
                        Log(scan.DiscoveryIssue+" 已停止本次运行。");
                        break;
                    }
                    var front=Win.GetForegroundWindow();
                    bool qqActive=opt.Quiet&&scan.Pids.Contains(Win.Owner(front));
                    if(guard!=null){
                        if(scan.Faults!=0){
                            if(opt.Priority)pages.RemoveAll(p=>!ChatGuard.Main(p));
                            else pages.Clear();
                        }
                        pages=guard.Select(pages,front,qqActive,ChatGuard.PointerWindow(),meter.ElapsedMilliseconds);
                        pages.RemoveAll(p=>!Win.CanRead(p));
                        flow.T.Guarded=true;flow.T.Protected=guard.ProtectedCount;flow.T.Deferred=guard.Deferred;
                        flow.T.Separate=pages.Count(p=>p.Permit.Detached);flow.T.TrayReady=pages.Count(p=>p.Tray);
                    }else if(qqActive)pages.Clear();
                    else if(opt.Quiet)pages.RemoveAll(p=>!Win.CanRead(p));
                    yielding=pages.Any(p=>p.Permit!=null&&p.Permit.YieldInput);
                    bool unsafeGap=qqActive||front==IntPtr.Zero||scan.Faults!=0;
                    var reload=unsafeGap?IntPtr.Zero:scan.ReloadingTray;
                    if(wake!=null)wake.Watch(pages,reload);
                    flow.T.Build=scan.Build;flow.T.ScanMs=scan.LastMs;
                    bool useTop=TopWatch.Enabled(opt);
                    if(useTop!=flow.T.TopOnly){
                        top.Clear();sweep.Clear();flow.T.FolderReturnKey=null;consecutive=0;
                    }
                    if(useTop)top.Frame(pages,flow,meter.ElapsedMilliseconds,unsafeGap);
                    else{
                        flow.T.TopOnly=flow.T.AtTop=false;
                        flow.Frame(pages,meter.ElapsedMilliseconds);
                        if(!opt.TopOnly&&!opt.Stopped()&&opt.Priority&&guard!=null&&!guard.Interrupted){
                            sweep.Scan(pages,flow,meter.ElapsedMilliseconds,reload,unsafeGap,()=>wake!=null&&wake.Version!=version);
                        }
                    }
                    if(guard!=null&&guard.Interrupted){
                        flow.T.Status="检测到焦点转移，已停止";Log("焦点转到后台目标窗口，已停止所有操作。请确认窗口状态后再启动。");
                        break;
                    }
                    if(flow.T.Windows==0)flow.T.Status=scan.DiscoveryIssue.Length>0?scan.DiscoveryIssue:
                        scan.Pids.Count==0?"未找到运行中的原生电脑版 QQ":
                        opt.Priority&&scan.ListReloading?"QQ 正在刷新会话列表，保留巡检进度":
                        opt.Priority&&scan.Hidden>0?"读不到会话 · 请展开任务栏中的 QQ 或收进右下角托盘":
                        opt.Priority?"抢包优先 · 等待可用的 QQ 消息列表或独立聊天窗口":
                        guard!=null?(guard.Deferred>0?"已保护主窗口 · 此处的红包预览需等 QQ 收进托盘":"聊天保护中 · 等待空闲的独立聊天窗口或托盘主窗口"):
                        opt.Quiet?(qqActive?"静默暂停 · QQ 正在前台使用":scan.Hidden>0?"静默暂停 · 请把 QQ 收进系统托盘，任务栏最小化不适用":"静默暂停 · 等待 QQ 的托盘消息列表"):
                        scan.Hidden>0?"QQ 已最小化或隐藏，请展开聊天窗口":"等待 QQ 聊天窗口";
                    if(scan.Faults>0&&start-problem>18000){Log("有窗口暂时不可读取，已跳过并继续。");problem=start;}
                    if(scan.LastMs>800&&start-slow>30000){Log("当前 QQ 界面响应较慢，可能漏掉快速刷过的预览。");slow=start;}
                    changed=useTop&&wake!=null&&wake.Version!=version&&
                        (flow.AwaitingChat||flow.T.AtTop&&!flow.Occupied&&!flow.FreshNeeded);
                    if(start-last>(flow.Occupied?120:420)){OnFrame(flow.T.Copy());last=start;}
                }catch(Exception){
                    // A partial scan cannot authorize a new command.
                    sweep.CancelReturn(flow.T);top.Clear();consecutive=0;
                    if(opt.Quiet)flow.Pause(meter.ElapsedMilliseconds);
                    if(start-problem>12000){Log("界面正在变化，本次不操作。");problem=start;}
                    if(stop.WaitOne(350))break;
                }
                int polling=opt.Priority&&scan.ListReloading?Math.Max(1,flow.T.Windows):flow.T.Windows;
                bool busy=flow.Occupied||flow.FreshNeeded||sweep.Recheck;
                long elapsed=meter.ElapsedMilliseconds-start;
                int delay=Delay(opt.Priority,guard!=null,opt.Quiet,polling,busy,scan.LastMs,elapsed);
                bool speedy=flow.T.TopOnly&&TopWatch.Enabled(opt)&&flow.T.Windows>0;
                delay=TopDelay(delay,speedy,busy,flow.FastFollow,yielding||scan.Faults!=0,scan.LastMs,elapsed,ref consecutive,changed);
                if(delay==0)continue;
                if(yielding)delay=Math.Max(delay,(int)Math.Max(16,100-elapsed));
                if(wake==null||polling==0||yielding||opt.ObserveOnly){
                    if(stop.WaitOne(delay))break;
                }else{
                    int minimum=MinimumDelay(busy,scan.LastMs,elapsed);
                    if(speedy&&!busy&&flow.T.AtTop&&scan.Faults==0&&scan.LastMs<100)
                        minimum=Math.Min(minimum,(int)Math.Max(6,18-elapsed));
                    if(wake.Wait(delay,minimum))break;
                }
            }
        }finally{
            if(wake!=null)wake.Dispose();
            flow.End();OnFrame(flow.T.Copy());Stopped();
        }
    }
}
}

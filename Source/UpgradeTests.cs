using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;

namespace QQNative {
// No windows, timeouts or Win32 calls. Scheduling uses a fixed synthetic clock.
internal static class UpgradeTests {
    static int count;
    static void Check(bool ok,string name){
        if(!ok)throw new InvalidOperationException("FAIL "+name);
        count++;Console.WriteLine("PASS "+name);
    }
    static void Pacing(){
        Check(Observer.Delay(true,true,true,1,false,22,22)==34,"22 ms snapshot has a 56 ms idle target");
        Check(Observer.Delay(true,true,true,1,true,12,12)==14,"12 ms snapshot has a 26 ms busy target");
        Check(Observer.Delay(true,true,true,1,true,80,95)==6,"Long command still yields the reader thread");
        Check(Observer.Delay(true,true,true,1,false,300,300)>=100,"Slow renderer retains its idle backoff");
        Check(Observer.Delay(true,true,true,0,false,0,0)>=200,"No busy polling without QQ");
        Check(Observer.Delay(false,true,true,1,false,10,10)==340,"Conservative tray policy remains unchanged");
        Check(Observer.MinimumDelay(false,20,20)==14&&Observer.MinimumDelay(true,20,20)==6,
            "Window events respect idle and busy minimum intervals");
        Check(Observer.MinimumDelay(false,300,320)>=100,"Events cannot bypass slow-window throttling");
        for(int ms=0;ms<=1800;ms++)foreach(bool busy in new[]{false,true}){
            if(Observer.Delay(true,true,true,1,busy,ms,ms)<=0||Observer.MinimumDelay(busy,ms,ms)<=0)
                throw new Exception("Zero-delay polling");
        }
        Check(true,"All simulated 0-1800 ms scan durations retain a bounded wait");
    }
    static void Input(){
        Check(!ChatGuard.ShouldYield(0,true,true,true,true),"Explicit speed mode retains its foreground preference");
        Check(!ChatGuard.ShouldYield(1,true,false,false,false),"Idle main window can resume without another action");
        Check(ChatGuard.ShouldYield(1,true,false,true,false),"Recent foreground activity defers a switch");
        Check(ChatGuard.ShouldYield(1,true,true,false,false),"Held mouse or drag defers a switch");
        Check(ChatGuard.ShouldYield(1,true,false,false,true),"IME and a pending draft retain the active chat");
        Check(ChatGuard.ShouldYield(2,true,false,false,false),"Foreground protection survives idle time");
        Check(!ChatGuard.ShouldYield(1,false,true,true,true)&&!ChatGuard.ShouldYield(2,false,true,true,true),
            "Input in another application does not stop the background reader");
        var editor=new Node("ProseMirror is-empty","","Group",true);
        Check(!ChatGuard.Editing(new Surface(editor)),"Empty editor is not an unfinished message");
        editor.Add(new Node("","synthetic","Text",false));
        Check(ChatGuard.Editing(new Surface(editor)),"A visible draft does not expire after a short idle interval");
        var permit=new ChatPermit{MainPriority=true,YieldInput=true};
        Check(permit.BlockedNow(null)&&Enum.GetValues(typeof(Operation)).Cast<Operation>().All(op=>!permit.CanRoute(op)),
            "Input gate also blocks action revalidation");
        var marker=new RecentMarker{Seen=25,Tick=Environment.TickCount};
        Check(!marker.Expired(4025)&&marker.Expired(4026),"Ordinary marker has a four second bound");
        marker.Lifetime=12000;
        Check(!marker.Expired(12025)&&marker.Expired(12026)&&marker.Expired(24),"Held preview cannot outlive its grace period");
        marker.Lifetime=Int32.MaxValue;
        Check(marker.Expired(4026),"Invalid retention value cannot extend a preview");
    }
    static void Boundaries(){
        var root=new Node("recent-contact-list","","Pane",false);
        var row=root.Add(new Node("recent-contact-item","","Group",true){
            Offscreen=true,Live=false,Runtime="synthetic.1",R=new Rectangle(1,1,30,30)});
        row.Add(new Node("","example","Text",false));
        row.Add(new Node("","[QQ红包]","Text",false));
        var p=new Surface(root){Pid=1,H=(IntPtr)77,Snapshot=true};
        var allowed=p.WithPermit(new ChatPermit{MainPriority=true,Reserved=new HashSet<string>()});
        Check(!p.Rows.Any()&&allowed.Rows.Count()==1&&Rules.Previews(allowed).Count()==1,
            "A read-only snapshot does not share buffered rows with a different permit");
        var stripped=allowed.WithPermit(null);
        Check(!stripped.Rows.Any()&&!Rules.Previews(stripped).Any(),"Removing permission invalidates the cached row list");
        var many=FlowTests.Page(previews:Enumerable.Range(0,120).Select(x=>"room"+x).ToArray());
        many.Snapshot=true;
        Check(Rules.Previews(many).Count()==120,"A large simultaneous batch preserves all unique previews");
        var dup=FlowTests.Page(previews:new[]{"Repeated","Repeated","Different"});
        Check(Rules.Previews(dup).Single().Row.Runtime=="row.Different","Duplicate chat labels remain ambiguous");
        string folder=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"settings-test-"+Guid.NewGuid().ToString("N"));
        string file=Path.Combine(folder,"options.ini");
        try{
            var options=new LocalSettings{Protect=true,Priority=true,InputMode=2};
            bool invalid;
            Check(options.Save(file)&&LocalSettings.Load(file,out invalid).InputMode==2&&!invalid,
                "Preferences round trip in a fresh non-profile directory");
            options.InputMode=1;
            Check(options.Save(file)&&LocalSettings.Load(file,out invalid).InputMode==1&&!invalid&&Directory.GetFiles(folder).Length==1,
                "Atomic replacement removes the temporary preference file");
            File.WriteAllText(file,"[QQNative]\nwords=1\n");
            var recovered=LocalSettings.Load(file,out invalid);
            Check(invalid&&!recovered.Words&&!recovered.Play&&!recovered.Priority,"Malformed settings cannot enable sending");
        }finally{
            if(File.Exists(file))File.Delete(file);
            if(Directory.Exists(folder)&&!Directory.EnumerateFileSystemEntries(folder).Any())Directory.Delete(folder);
        }
    }
    static Surface Folded(bool main=false){
        var root=new Node("container-sidebar","","Group",false);
        if(!main){
            var back=root.Add(new Node("list-back","","Group",true){Runtime="b.41",R=new Rectangle(5,5,42,30)});
            back.Add(new Node("","返回","Text",false));
            root.Add(new Node("","群助手","Text",false));
        }
        var pane=root.Add(new Node("recent-contact-list q-scroll-view","","Pane",false){Runtime="p.30",R=new Rectangle(0,40,160,90)});
        var row=pane.Add(new Node("recent-contact-item","","Group",true){Runtime="r.20",R=pane.R});
        if(main){
            var content=row.Add(new Node("item__content","","Group",false));
            content.Add(new Node("","","Image",false));
            foreach(string text in new[]{"群助手","10:45","3个群聊有新消息"})content.Add(new Node("",text,"Text",false));
        }else row.Add(new Node("","Synthetic conversation","Text",false));
        return new Surface(root){Tray=true,H=(IntPtr)22,Pid=7,Snapshot=true,
            Permit=new ChatPermit{MainPriority=true,Front=(IntPtr)66,Target=(IntPtr)22,ProcessId=7}};
    }
    static void LateArrival(){
        var cfg=new Options{Sweep=true,Folders=true,Priority=true,Quiet=true,Protect=true};
        uint? tick=12;
        var main=Folded(true);var child=Folded();
        Func<FolderArrival> start=()=>new FolderArrival(cfg,main,0,()=>tick);
        var wait=FolderArrival.Status.Wait;var reject=FolderArrival.Status.Reject;var ready=FolderArrival.Status.Verified;
        var a=start();
        Check(a.Probe(main,6500)==wait&&a.Loading(14999)&&a.Probe(main,14999)==wait,
            "A verified unchanged main pane may finish one delayed tray transition");
        Check(!a.Loading(15000)&&a.Probe(main,15000)==reject,"The old tray pane has a strict 15 second limit");
        a=start();
        Check(a.Probe(child,25000)==wait&&!a.Loading(25001),"A first late sublist observation cannot authorize navigation");
        Check(a.Probe(Folded(),25049)==wait&&a.Probe(Folded(),25050)==ready,
            "Two independent matching frames at least 50 ms apart can resume one visit");
        a=start();a.Probe(child,25000);
        Check(a.Probe(child,26200)==ready,"A second observation at the maximum permitted interval is valid");
        a=start();a.Probe(child,25000);
        Check(a.Probe(child,26201)==reject,"A second reader stall revokes the candidate");
        a=start();a.Probe(child,25000);
        Check(a.Probe(child,24999)==reject,"A backwards observation cannot stabilize a candidate");
        a=start();a.Probe(child,59949);
        Check(a.Probe(child,60000)==reject&&start().Probe(child,60000)==reject,"Late recovery must finish within one minute");
        a=start();a.Probe(child,25000);
        Check(a.Probe(main,25060)==reject,"An intervening page breaks continuity");
        var p=Folded();Folders.Back(p).Runtime="replacement";
        a=start();a.Probe(child,25000);
        Check(a.Probe(p,25060)==reject,"Late recovery rejects a replaced Back control");
        p=Folded();ListScroll.Pane(p).Runtime="replacement";
        a=start();a.Probe(child,25000);
        Check(a.Probe(p,25060)==reject,"Late recovery rejects a rebuilt sublist");
        p=Folded(true);ListScroll.Pane(p).Runtime="replacement";
        Check(start().Probe(p,7000)==reject,"A replacement main pane cannot extend a pending visit");
        p=Folded();p.Permit.Target=p.H=(IntPtr)55;
        Check(start().Probe(p,7000)==reject,"Another tray window cannot inherit a delayed visit");
        p=Folded();p.Permit.ProcessId=p.Pid=88;
        Check(start().Probe(p,7000)==reject,"A recycled HWND cannot transfer the visit to another process");
        p=Folded();p.Permit.Front=(IntPtr)23;
        Check(start().Probe(p,7000)==reject,"A different foreground breaks late ownership");
        p=Folded();p.Permit.InQQ=true;
        Check(start().Probe(p,7000)==reject,"Foreground QQ blocks late automatic return");
        main.Tray=false;a=start();main.Tray=true;
        Check(a.Probe(child,7000)==reject,"A visible entry has no extended timeout");
        a=start();tick++;
        Check(a.Probe(child,7000)==reject,"Input since the initial Enter revokes late recovery");
        a=start();a.Probe(child,7000);tick++;
        Check(a.Probe(child,7080)==reject,"Input between two late observations also revokes recovery");
        a=start();tick=null;
        Check(a.Probe(child,7000)==reject&&start().Probe(child,7000)==reject,"Unknown input state fails closed");
        tick=8;a=start();cfg.FolderEpoch++;
        Check(a.Probe(child,7000)==reject,"Disabling and re-enabling a sweep revokes the previous entry");
        a=start();cfg.SweepVisible=true;
        Check(a.Probe(child,7000)==reject,"Changing the visible sweep policy revokes late recovery");
        a=start();cfg.Stopped=()=>true;
        Check(!a.Quiet&&a.Probe(child,7000)==reject,"Stop wins over an otherwise valid late arrival");
    }
    static void ManualReturn(){
        var cfg=new Options{Sweep=true,Folders=true,Priority=true,Quiet=true,Protect=true};
        var p=Folded();
        string page=FolderReturn.Identity(p);
        Check(page!=null&&!page.Contains("Synthetic")&&!page.Contains("群助手"),"Stable sublist identity contains no conversation label");
        p.Tray=false;
        Check(FolderReturn.Identity(p)==null,"Manual return is limited to a hidden tray window");
        p=Folded();p.Permit.InQQ=true;
        Check(FolderReturn.Identity(p)==null,"The QQ foreground cannot be navigated by a stale manual action");
        p=Folded();p.Permit.YieldInput=true;
        Check(FolderReturn.Identity(p)==null,"A held input protects even an explicitly requested return");
        p=Folded();p.Permit.ProcessId++;
        Check(FolderReturn.Identity(p)==null,"A return cannot move to another owner");
        p=Folded();p.Permit.Target=(IntPtr)123;
        Check(FolderReturn.Identity(p)==null,"A return cannot move to another window");
        p=Folded();p.Elements.Add(new Node("lucky-money-close-icon","","Group",true));
        Check(FolderReturn.Identity(p)==null,"Packet results take precedence over list recovery");
        p=Folded();p.Elements.Add(new Node("is-composing","","Group",false));
        Check(FolderReturn.Identity(p)==null,"Composition forbids returning from a folder");
        p=Folded();p.Elements.Add(new Node("list-back","","Group",true));
        Check(FolderReturn.Identity(p)==null,"Two Back controls cannot authorize an action");
        p=Folded();Folders.Back(p).Runtime="b.42";
        Check(FolderReturn.Identity(p)!=page,"Rebuilt Back invalidates a displayed button");
        p=Folded();ListScroll.Pane(p).Runtime="p.31";
        Check(FolderReturn.Identity(p)!=page,"Rebuilt sublist invalidates a displayed button");
        p=Folded();Folders.Back(p).Kids[0].Text="下一步";
        Check(FolderReturn.Identity(p)==null,"A control with the wrong label is never a Back action");
        var state=new FolderReturn();var totals=new Totals();long clock=0;
        Func<string,string,bool> frame=(id,request)=>{
            cfg.FolderReturnRequest=request;
            var queued=state.Begin(cfg,totals,clock+=64);
            return state.Current(cfg)&&state.Check(id,queued,totals);
        };
        Check(!frame(page,null)&&totals.FolderReturnKey==null,"One frame cannot present a manual button");
        Check(!frame(page,null)&&totals.FolderReturnKey!=null,"The second stable frame can present an inert button");
        string token=totals.FolderReturnKey;
        Check(!frame(page,null)&&totals.FolderReturnKey==token,"A displayed button survives unchanged frames");
        Check(frame(page,token)&&totals.FolderReturnKey==null&&cfg.FolderReturnRequest==null,"A valid manual instruction is consumed once");
        Check(!frame(page,token)&&!frame(page,token),"A double click or replay cannot trigger a second action");
        frame(page,null);frame(page,null);token=totals.FolderReturnKey;
        Check(token!=null&&!frame("replacement",token),"A request for an old tree is discarded");
        frame(page,null);frame(page,null);token=totals.FolderReturnKey;clock+=1300;
        Check(token!=null&&!frame(page,token),"A stalled reader drops pending requests");
        frame(page,null);token=totals.FolderReturnKey;
        state.Begin(cfg,totals,clock+=64);
        Check(token!=null&&!frame(page,token),"One interrupted scan invalidates the previous identity");
        frame(page,null);token=totals.FolderReturnKey;
        var obs=new Observer(cfg);
        obs.RequestFolderReturn(token);
        obs.SetSweep(true,false,false);obs.SetSweep(true,false,true);
        Check(token!=null&&cfg.FolderReturnRequest==null&&!frame(page,token),"Toggling the sweep off and on consumes and revokes the old button");
        cfg.ObserveOnly=true;obs.RequestFolderReturn("ignored");
        Check(cfg.FolderReturnRequest==null&&!FolderReturn.Enabled(cfg),"Observation cannot request a return");
        cfg.ObserveOnly=false;obs.Stop();obs.RequestFolderReturn("ignored");
        Check(cfg.FolderReturnRequest==null&&!FolderReturn.Enabled(cfg),"A stopped assistant discards pending commands");
    }
    static void NoSend(){
        var cfg=new Options{Quiet=true,Priority=true,Protect=true};
        var posts=new[]{Operation.Word,Operation.Chain,Operation.Drawing};
        Check(posts.All(a=>!DesktopActions.Enabled(cfg,a)),"Disabled sending is enforced independently at the dispatch layer");
        Check(new[]{Operation.Session,Operation.Card,Operation.Open,Operation.Close}.All(a=>DesktopActions.Enabled(cfg,a)),
            "Ordinary red packet operations remain available without messaging permissions");
        cfg.Play=true;
        Check(posts.All(a=>!DesktopActions.Enabled(cfg,a)),"Quiet mode cannot dispatch games even with a stale setting");
        cfg.Words=true;
        Check(DesktopActions.Enabled(cfg,Operation.Word)&&!DesktopActions.Enabled(cfg,Operation.Drawing),
            "Text and game permissions are distinct");
        cfg.Quiet=false;cfg.Words=false;
        Check(!DesktopActions.Enabled(cfg,Operation.Word)&&DesktopActions.Enabled(cfg,Operation.Drawing)&&DesktopActions.Enabled(cfg,Operation.Chain),
            "Play authorization never grants permission for phrases");
        cfg.ObserveOnly=true;
        Check(Enum.GetValues(typeof(Operation)).Cast<Operation>().All(a=>!DesktopActions.Enabled(cfg,a)),
            "Observation cannot dispatch a desktop command");
        Check(!DesktopActions.Enabled(null,Operation.Word)&&!DesktopActions.Enabled(new Options(),Operation.None),
            "A missing configuration or operation is not an instruction");
    }
    static void FolderPriority(){
        var cfg=FlowTests.Settings();cfg.SkipFirst=true;
        var flows=new WindowFlows(cfg,new FlowTests.Recorder(),delegate{});
        var first=FlowTests.Page(previews:new[]{"target|[QQ红包] earlier"});
        var old=Rules.Previews(first).Single();
        Check(flows.BeforeFolder(old),"A newly seen ordinary packet takes priority over entering the folder");
        flows.Frame(new List<Surface>{first},0);
        Check(!flows.BeforeFolder(old),"An ignored old preview cannot indefinitely prevent entering the folder");
        var changed=FlowTests.Page(previews:new[]{"target|[QQ红包] later"});
        Check(flows.BeforeFolder(Rules.Previews(changed).Single()),"A live change to the same row is considered before entering the folder");
        var a=FlowTests.Page(previews:new[]{"target|[QQ红包] [口令红包] A"});
        var b=FlowTests.Page(previews:new[]{"target|[QQ红包] [口令红包] B"});
        var phrase=Rules.Previews(a).Single();
        Check(!flows.BeforeFolder(phrase),"Disabled phrase previews leave the sublist reachable");
        flows.Frame(new List<Surface>{a},100);flows.Frame(new List<Surface>{b},200);
        Check(flows.T.HotChats==0&&flows.T.Visited==0,"Disabled phrases cannot redirect scanning via hot chat scores");
        cfg=FlowTests.Settings();cfg.Words=true;
        var enabled=new WindowFlows(cfg,new FlowTests.Recorder(),delegate{});
        Check(enabled.BeforeFolder(phrase),"An enabled phrase still has priority over navigation");
    }
    static void Reporting(){
        var io=new FlowTests.Recorder();
        var cfg=FlowTests.Settings();
        var all=new WindowFlows(cfg,io,delegate{});
        var skipped=FlowTests.Page("done,blocked,voice");
        all.Frame(new List<Surface>{skipped},0);
        all.Frame(new List<Surface>{skipped},500);
        Check(all.T.SkipMode==1&&all.T.SkipRisk==1&&all.T.SkipEnded==1&&all.T.NotOpened==3&&all.T.Attempts==0,
            "Repeated skipped cards count once and do not reduce the success rate");
        all.Frame(new List<Surface>{FlowTests.Page(previews:new[]{"target"})},700);
        all.Frame(new List<Surface>{FlowTests.Page()},2100);
        Check(all.T.PreviewTimeout==1&&all.T.Attempts==0&&all.T.Unconfirmed==0,
            "An unverified switch stays separate from a completed card attempt");
        all.Frame(new List<Surface>{FlowTests.Page("new")},2300);
        all.Frame(new List<Surface>{FlowTests.Page(result:"安全验证")},2350);
        Check(all.T.Limited==1&&all.T.NotOpened==3&&all.T.SkipRisk==1&&all.T.Unconfirmed==1,
            "Pre-card and post-card risk prompts remain distinguishable");
        Check(!all.T.Breakdown.Contains("target")&&!all.T.Breakdown.Contains("合成会话")&&
            !all.T.Breakdown.Contains("8.76")&&all.T.Breakdown.Contains("开卡前跳过 3"),
            "Statistics only display counters and fixed text");
        var main=FlowTests.Page();
        main.Permit.InQQ=true;
        cfg.Sweep=true;cfg.SweepVisible=false;
        var sweep=new RangeScan(cfg,delegate{});
        sweep.Scan(new List<Surface>{main},all,3600);
        Check(all.T.Pages==0&&all.T.RangeState.Contains("暂停翻页"),
            "Returning to a protected foreground never performs an extra scroll to top");
    }
    static int Main(){
        try{
            Pacing();Input();Boundaries();Reporting();ManualReturn();NoSend();FolderPriority();LateArrival();
            int flows=FlowTests.Run(),hot=HotTests.Run(),settings=SettingsTests.Run();
            if(LatencyTests.Run()!=11)throw new Exception("Unexpected latency test count");
            if(PatrolTests.Run()!=27)throw new Exception("Unexpected patrol test count");
            if(TopTests.Run()!=37)throw new Exception("Unexpected top-only test count");
            if(InlineTests.Run()!=42)throw new Exception("Unexpected inline phrase test count");
            Console.WriteLine("Checked timing/input/paths={0} flows={1} hot={2} settings={3}",count,flows,hot,settings);
            if(count!=93||flows!=64||hot!=20||settings!=4)throw new Exception("Unexpected test count");
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
}

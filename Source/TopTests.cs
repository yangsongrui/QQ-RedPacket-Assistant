// Model a first viewport with overscan. All actions use an in-memory recorder.
using System;
using System.Collections.Generic;
using System.Linq;

namespace QQNative {
internal static class TopTests {
    static int count;
    static void Check(bool ok,string label){
        if(!ok)throw new InvalidOperationException("FAIL "+label);
        count++;Console.WriteLine("PASS top "+label);
    }
    static Surface Page(double offset=0){
        var p=PatrolModel.Page(160,offset,817,19,4);
        p.Permit.TopOnly=true;p.Permit.Front=(IntPtr)18;
        return p;
    }
    static void Viewport(){
        var p=Page();var list=ListScroll.Pane(p);
        Check(!p.WatchRows.Any()&&!p.Permit.CanRoute(Operation.Session),"no proof, no list access");
        var rows=p.Rows.ToArray();
        rows[2].Kids[1].Text=rows[15].Kids[1].Text="[QQ红包]";
        rows[6].Kids[0].Text="群助手";rows[6].Kids[1].Text="[QQ红包]";
        Check(TopWatch.BindRows(p,list,0,6.34)&&p.Rows.Count()==19&&p.WatchRows.Count()==10&&
            p.WatchRows.Last().Runtime=="r10"&&!p.WatchRows.Any(p.BufferedRow),"visible edge included, buffered and folded rows excluded");
        Check(Rules.Previews(p).Single().Row==rows[2],"one eligible preview, no buffered or folder candidate");
        rows[15].Kids[0].Text=rows[2].Kids[0].Text;
        Check(!Rules.Previews(p).Any(),"a duplicate beyond the viewport still vetoes a switch");
        rows[15].Kids[0].Text="row15";
        p.Permit.AtTop=true;
        var io=new FlowTests.Recorder();var cfg=FlowTests.Settings();cfg.TopOnly=true;
        var flows=new WindowFlows(cfg,io,delegate{});
        flows.Frame(new List<Surface>{p},0);
        Check(io.Trace=="Session"&&!io.Invalid&&io.Targets.Single()=="r2"&&flows.T.Rows==10&&flows.T.Buffered==0&&
            flows.FastFollow,"switch into one visible chat with a fresh follow-up");
        var copy=p.WithPermit(new ChatPermit{MainPriority=true,TopOnly=true});
        Check(!copy.WatchRows.Any()&&!copy.Permit.AtTop,"a new window permit never inherits old first-screen rows");
        Check(!TopWatch.BindRows(p,list,8,6.34)&&!p.WatchRows.Any(),"scroll offset overrides stale top rows");
        var deep=Page(24);
        Check(!TopWatch.BindRows(deep,ListScroll.Pane(deep),0,6.34)&&!deep.WatchRows.Any(),"stale deep rows after a jump are discarded");
        var edge=Page(.25);
        Check(!TopWatch.BindRows(edge,ListScroll.Pane(edge),0,6.34),"cropped top row requires a new snapshot");
        Check(!TopWatch.AtHead(-1,4)&&!TopWatch.AtHead(0,0)&&!TopWatch.AtHead(Double.NaN,1)&&
            TopWatch.AtHead(0,100)&&!TopWatch.AtHead(.01,.01),"bounds checked even on very long lists");
        Check(TopWatch.MayReturn(deep,false)&&!TopWatch.MayReturn(deep,true),"safe background drift is correctable");
        deep.Permit.InQQ=true;
        Check(!TopWatch.MayReturn(deep,false),"foreground blocks correction even with always-switch selected");
        deep.Permit.InQQ=false;deep.Permit.YieldInput=true;
        Check(!TopWatch.MayReturn(deep,false),"input pause blocks correction");
        deep.Permit.YieldInput=false;deep.Elements.Add(new Node("list-back","","Group",true));
        Check(TopWatch.SublistOrChanging(deep)&&!TopWatch.MayReturn(deep,false),"transition protected even without folder label");
        var header=Page();header.Elements.Add(new Node("","群聊助手","Text",false));
        Check(TopWatch.SublistOrChanging(header)&&!TopWatch.BindRows(header,ListScroll.Pane(header),0,5),"folder label alone vetoes stale list");
        var shortPage=PatrolModel.Page(2,0,817,2,0);shortPage.Permit.TopOnly=true;
        Check(TopWatch.BindRows(shortPage,ListScroll.Pane(shortPage),0,100)&&shortPage.WatchRows.Count()==2,"a non-scrollable list may be short");
        var child=FlowTests.Page("a",previews:new[]{"测试"});
        child.Elements.Add(new Node("list-back","","Group",true));
        var top=new TopWatch(cfg,delegate{});
        top.Frame(new List<Surface>{child,FlowTests.Page("b",id:999,detached:true)},flows,50);
        Check(io.Trace=="Session Card"&&io.Targets.Last()=="b"&&flows.T.Rows==0&&flows.T.Windows==1,
            "a hidden folder allows only an independent chat");
    }
    static void Clock(){
        var cfg=FlowTests.Settings();var io=new FlowTests.Recorder();
        var flow=new WindowFlows(cfg,io,delegate{});
        long finish=33;cfg.ElapsedMs=()=>finish;
        flow.Frame(new List<Surface>{FlowTests.Page(previews:new[]{"测试"})},0);
        int burst=0;
        Check(flow.FastFollow&&Observer.TopDelay(6,true,flow.FreshNeeded,flow.FastFollow,false,50,60,ref burst)==0,
            "no timed wait after an accepted chat switch");
        finish=270;flow.Frame(new List<Surface>{FlowTests.Page("a",title:"测试")},212);
        Check(flow.FastFollow&&Observer.TopDelay(6,true,true,flow.FastFollow,false,60,72,ref burst)==0&&burst==2,
            "no timed wait after an accepted card");
        Check(Observer.TopDelay(6,true,true,true,false,45,55,ref burst)>0&&burst==0,
            "an uninterrupted burst cannot spin");
        flow.Frame(new List<Surface>{FlowTests.Page(result:"credit",title:"测试")},610);
        Check(flow.T.Confirmed==1&&!flow.FastFollow&&flow.T.LastTiming.Contains("开卡 270 ms")&&
            flow.T.LastTiming.Contains("等待到账 340 ms")&&flow.T.LastTiming.Contains("共 610 ms")&&
            flow.T.CreditMs==398,"direct credit splits first sight to click and click to receipt");
        flow.Frame(new List<Surface>{FlowTests.Page(title:"测试")},825);
        Check(flow.T.LastTiming.Contains("共 610 ms")&&io.Trace=="Session Card Close",
            "receipt timing survives an idle frame and requires no separate Open");
        var no=new FlowTests.Recorder{FailOnce=Operation.Card};
        var failed=new WindowFlows(cfg,no,delegate{});
        failed.Frame(new List<Surface>{FlowTests.Page("a")},900);
        Check(!failed.FastFollow&&failed.T.Attempts==0&&failed.T.LastTiming=="","rejected action never gets a burst or receipt");
        Check(Observer.TopDelay(16,true,true,true,true,45,60,ref burst)==16&&
              Observer.TopDelay(16,true,true,true,false,100,100,ref burst)==16&&
              Observer.TopDelay(16,false,true,true,false,35,35,ref burst)==16,
              "blocked, slow or disabled retains original wait");
        Check(Observer.TopDelay(34,true,false,false,false,22,22,ref burst)==20&&
            Observer.TopDelay(12,true,false,false,false,48,57,ref burst)>=9&&burst==0,"idle cadence has a lower bound");
        var signal=new WindowFlows(cfg,new FlowTests.Recorder(),delegate{});
        signal.Frame(new List<Surface>{FlowTests.Page(previews:new[]{"新会话"})},1000);
        signal.Frame(new List<Surface>{FlowTests.Page()},1060);
        Check(signal.AwaitingChat&&Observer.TopDelay(6,true,true,false,false,45,48,ref burst,true)==0&&
            Observer.TopDelay(6,true,true,false,false,45,48,ref burst,true)==0&&
            Observer.TopDelay(6,true,true,false,false,45,48,ref burst,true)>0,"renderer changes during switching share the bounded burst");
        Check(Observer.TopDelay(30,true,false,false,false,25,28,ref burst,true)==0&&
            Observer.TopDelay(30,true,false,false,false,25,28,ref burst,true)>0&&
            Observer.TopDelay(30,true,false,false,true,25,28,ref burst,true)==30,
            "a change during an idle head read is checked once, never during a hold");
    }
    static void OptionsTest(){
        var cfg=FlowTests.Settings();cfg.Sweep=cfg.SweepVisible=cfg.Folders=true;
        var ob=new Observer(cfg);
        ob.SetSweep(true,true,true,true);
        Check(TopWatch.Enabled(cfg)&&!cfg.Sweep&&!cfg.SweepVisible&&!cfg.Folders&&!RangeScan.Allowed(cfg,Page()),
            "enabling top-only overrides all patrol permissions");
        int epoch=cfg.FolderEpoch;cfg.FolderReturnRequest="stale";
        ob.SetSweep(true,false,true);
        Check(!cfg.TopOnly&&cfg.Sweep&&cfg.Folders&&cfg.FolderReturnRequest==null&&cfg.FolderEpoch!=epoch,
            "switching back revokes a pending manual request");
        var opt=new LocalSettings{Protect=true,Priority=true,Wide=false,Nested=true,InputMode=0};
        bool bad;string old=opt.Serialize();
        var from=LocalSettings.Parse(old,out bad);
        Check(!bad&&old.Contains("format=1")&&from.Nested&&!from.TopOnly&&from.Serialize()==old,"legacy preferences roundtrip unmodified");
        opt.TopOnly=true;opt.Nested=false;
        string data=opt.Serialize();
        from=LocalSettings.Parse(data,out bad);
        Check(!bad&&data.Contains("format=2")&&from.TopOnly&&!from.Nested&&!from.Wide&&!from.Words&&
            from.InputMode==0&&from.Serialize()==data,"new preferences preserve unrelated settings");
        int rejected=0;
        for(int bits=1;bits<8;bits++){
            opt.Nested=(bits&1)!=0;opt.Always=(bits&2)!=0;opt.Wide=(bits&4)!=0;
            if(!LocalSettings.Parse(opt.Serialize(),out bad).TopOnly&&bad)rejected++;
        }
        Check(rejected==7&&!LocalSettings.Parse(data.Replace("topOnly=1","topOnly=0"),out bad).TopOnly&&bad,
            "reject every contradictory option combination and a damaged flag");
    }
    static void Discovery(){
        var scan=new Scanner(true,true,true){Prefetch=true};
        var first=new Scanner{Build="test",Folder="testroot"};
        first.Pids.Add(71);
        Check(scan.InstallDiscovery(first,0,70)&&scan.Build=="test"&&scan.Pids.SetEquals(new[]{71}),
            "a complete discovery is adopted without borrowing window references");
        first.Pids.Clear();
        Check(scan.Pids.Contains(71)&&!scan.InstallDiscovery(first,0,90)&&!scan.InstallDiscovery(null,1,90),
            "old or failed work cannot overwrite the active identity");
        Check(!scan.InstallDiscovery(first,1,3001)&&!scan.InstallDiscovery(first,100,20)&&scan.Pids.Contains(71),
            "expiry is measured from the start and the monotonic clock must not rewind");
        var conflict=new Scanner{Ambiguous=true,DiscoveryIssue="conflict"};
        Check(scan.InstallDiscovery(conflict,3100,3160)&&scan.Pids.Count==0&&scan.Ambiguous&&
              scan.DiscoveryIssue=="conflict"&&!scan.InstallDiscovery(first,3200,3220),
            "multi-client detection clears old processes and cannot be rearmed by a pending result");
        scan=new Scanner();
        Check(scan.InstallDiscovery(first,4100,4150)&&scan.Pids.Count==0,
            "closed clients are removed by a successful empty discovery");
    }
    internal static int Run(){count=0;Viewport();Clock();OptionsTest();Discovery();return count;}
}
}

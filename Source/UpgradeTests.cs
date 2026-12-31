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
            Pacing();Input();Boundaries();Reporting();
            int flows=FlowTests.Run(),hot=HotTests.Run(),settings=SettingsTests.Run();
            Console.WriteLine("Checked timing/input/paths={0} flows={1} hot={2} settings={3}",count,flows,hot,settings);
            if(count!=34||flows!=48||hot!=20||settings!=4)throw new Exception("Unexpected test count");
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
}

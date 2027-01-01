// In-memory frames only. The optional completion time simulates a slow
// validation/dispatch without sleeping or observing another application.
using System;
using System.Collections.Generic;
using System.Linq;

namespace QQNative {
internal static class LatencyTests {
    static int count;
    static void Check(bool ok,string name){
        if(!ok)throw new InvalidOperationException("FAIL "+name);
        count++;Console.WriteLine("PASS "+name);
    }
    sealed class Trial {
        readonly List<string> logs=new List<string>();
        readonly WindowFlows windows;
        readonly Options cfg=FlowTests.Settings();
        internal readonly FlowTests.Recorder IO=new FlowTests.Recorder();
        long completed;
        internal Trial(bool observe=false,bool instant=false){
            cfg.ObserveOnly=observe;cfg.InputMode=1;
            if(!instant)cfg.ElapsedMs=()=>completed;
            windows=new WindowFlows(cfg,IO,logs.Add);
        }
        internal void Tick(long frame,long finish,params Surface[] pages){
            completed=finish;
            windows.Frame(pages.ToList(),frame);
            if(IO.Invalid)throw new InvalidOperationException("Invalid synthetic dispatch");
        }
        internal Totals T{get{return windows.T;}}
        internal string[] Times{get{return logs.Where(line=>line.StartsWith("共 ")).ToArray();}}
    }
    static void Stages(){
        var s=new Trial();
        s.Tick(100,119,FlowTests.Page(previews:new[]{"测试会话"}));
        s.Tick(210,245,FlowTests.Page("a",title:"测试会话"));
        s.Tick(370,389,FlowTests.Page(result:"open",title:"测试会话"));
        s.Tick(640,999,FlowTests.Page(result:"credit",title:"测试会话"));
        s.Tick(1010,1040,FlowTests.Page(result:"credit",title:"测试会话"));
        Check(s.Times.Single()=="共 540 毫秒 · 预览→切群 19 → 开卡 126 → 拆领 144 → 到账 251",
            "The timing chain includes validation and stops at the receipt before cleanup");
        Check(s.T.CreditMs==430&&s.T.Confirmed==1&&s.IO.Trace=="Session Card Open Close",
            "Detailed timing leaves credit statistics and dispatch counts unchanged");
        var queued=new Trial();
        var other=new[]{"次群"};
        queued.Tick(0,3,FlowTests.Page(previews:new[]{"首群","次群"}));
        queued.Tick(20,50,FlowTests.Page("one",title:"首群",previews:other));
        queued.Tick(60,100,FlowTests.Page(result:"credit",title:"首群",previews:other));
        queued.Tick(130,145,FlowTests.Page(title:"首群",previews:other));
        queued.Tick(160,199,FlowTests.Page("two",title:"次群"));
        queued.Tick(220,500,FlowTests.Page(result:"credit",title:"次群"));
        Check(queued.Times.Length==2&&queued.Times.Last()=="共 220 毫秒 · 预览→切群 145 → 开卡 54 → 到账 21",
            "An already queued preview preserves its original frame while waiting for another receipt");
        Check(!new[]{"首群","次群","合成祝词","8.76","one","two"}.Any(String.Join(" ",queued.Times).Contains),
            "Stage reporting discloses no conversation name, content, runtime or amount");
        var held=new Trial();
        held.Tick(5,5,FlowTests.Page(previews:new[]{"待查"},held:true));
        held.Tick(5000,5040,FlowTests.Page(previews:new[]{"待查|后续消息"}));
        held.Tick(5100,5130,FlowTests.Page("a",title:"待查"));
        held.Tick(5200,5230,FlowTests.Page(result:"已领完",title:"待查"));
        Check(held.Times.Single()=="共 5195 毫秒 · 预览→切群 5035 → 开卡 90 → 结束或不符 70"&&held.T.Confirmed==0,
            "A recalled marker includes time spent waiting on the input guard");
        var replacement=new Trial();
        replacement.Tick(0,0,FlowTests.Page(previews:new[]{"待查|[QQ红包] 一"},held:true));
        replacement.Tick(200,240,FlowTests.Page(previews:new[]{"待查|[QQ红包] 二"}));
        replacement.Tick(290,300,FlowTests.Page("a",title:"待查"));
        replacement.Tick(450,500,FlowTests.Page(result:"请在手机QQ上领取",title:"待查"));
        Check(replacement.Times.Single()=="共 250 毫秒 · 预览→切群 40 → 开卡 60 → 需手机 150"&&replacement.T.Phone==1,
            "A new preview stamp does not inherit an older marker's queue time");
    }
    static void Isolation(){
        var retry=new Trial();
        retry.IO.FailOnce=Operation.Card;
        retry.Tick(1000,1020,FlowTests.Page("a"));
        retry.Tick(1030,1040,FlowTests.Page("a"));
        retry.IO.FailOnce=Operation.Open;
        retry.Tick(1100,1130,FlowTests.Page(result:"open"));
        retry.Tick(1160,1190,FlowTests.Page(result:"open"));
        retry.Tick(1230,1300,FlowTests.Page(result:"credit"));
        Check(retry.Times.Single()=="共 230 毫秒 · 见卡→开卡 40 → 拆领 150 → 到账 40"&&retry.T.Attempts==1,
            "Pre-dispatch retries add time without creating another claim or receipt");
        var idle=new Trial(instant:true);
        idle.Tick(0,0,FlowTests.Page("a,b",held:true));
        idle.Tick(100,100,FlowTests.Page("a,b"));
        idle.Tick(110,110,FlowTests.Page("a,b","credit"));
        idle.Tick(130,130,FlowTests.Page("a,b"));
        idle.Tick(180,180,FlowTests.Page("a,b","credit"));
        Check(idle.Times.SequenceEqual(new[]{"共 110 毫秒 · 见卡→开卡 100 → 到账 10","共 180 毫秒 · 见卡→开卡 130 → 到账 50"}),
            "A frame-only clock supports direct cards queued during a hold and a previous receipt");
        var stale=new Trial();
        stale.Tick(0,40,FlowTests.Page(previews:new[]{"未切到"}));
        stale.Tick(1100,1100,FlowTests.Page());
        stale.Tick(1200,1245,FlowTests.Page("other"));
        stale.Tick(3600,3650,FlowTests.Page());
        stale.Tick(3800,3810,FlowTests.Page(result:"credit"));
        Check(stale.Times.Single()=="共 2400 毫秒 · 见卡→开卡 45 → 等待超时 2355"&&stale.T.Unclear==1&&stale.T.Confirmed==0,
            "A timed-out switch cannot contaminate a direct card, nor can a late receipt reverse a timeout");
        var concurrent=new Trial();
        concurrent.Tick(0,15,FlowTests.Page(previews:new[]{"主群"}),FlowTests.Page("a",id:84,detached:true));
        concurrent.Tick(100,130,FlowTests.Page("b",title:"主群"),FlowTests.Page(result:"credit",id:84,detached:true));
        concurrent.Tick(200,225,FlowTests.Page(result:"credit",title:"主群"));
        Check(concurrent.Times.SequenceEqual(new[]{"共 100 毫秒 · 见卡→开卡 15 → 到账 85",
            "共 200 毫秒 · 预览→切群 15 → 开卡 115 → 到账 70"}),
            "Parallel windows do not share timing stages");
        var uncertain=new Trial();uncertain.IO.FailOnce=Operation.Card;uncertain.IO.Delivered=true;
        uncertain.Tick(0,2,FlowTests.Page("a"));uncertain.Tick(50,52,FlowTests.Page(result:"credit"));
        var dry=new Trial(observe:true);
        dry.Tick(0,5,FlowTests.Page("a"));dry.Tick(100,105,FlowTests.Page(result:"credit"));
        Check(uncertain.Times.Length==0&&dry.Times.Length==0&&uncertain.T.Attempts==0&&dry.T.Attempts==0,
            "Observation and rejected requests never claim timing for an unrelated result");
    }
    internal static int Run(){count=0;Stages();Isolation();return count;}
}
}

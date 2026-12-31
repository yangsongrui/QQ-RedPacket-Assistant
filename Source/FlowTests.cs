// Synthetic accessibility trees and a deterministic clock. No Win32 or live QQ calls.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
namespace QQNative {
internal static class FlowTests {
    static int count;
    static void Check(bool ok,string label){
        if(!ok)throw new InvalidOperationException("FAIL "+label);
        count++;Console.WriteLine("PASS "+label);
    }
    static Node N(string css,string text="",bool button=false,string role="Group"){
        return new Node(css,text,role,button){Runtime="sim."+css+"."+text};
    }
    static Node Text(string s){return N("",s,false,"Text");}
    static Node Row(string name,string label,bool selected){
        var row=N("recent-contact-item"+(selected?" recent-contact-item--selected":""),"",true);
        row.Runtime="row."+name;
        row.Add(Text(name));row.Add(Text("11:21"));row.Add(Text(label));row.Add(N("no-disturb-icon"));
        return row;
    }
    internal static Surface Page(string cards="",string result="",string title="合成会话",
        string[] previews=null,bool held=false,int id=31,bool detached=false){
        var root=N("root");
        if(!detached){
            var list=root.Add(N("recent-contact-list"));
            list.Add(Row(title,"其他消息",true));
            if(previews!=null)foreach(string part in previews){
                var pair=part.Split('|');
                list.Add(Row(pair[0],pair.Length==1?"[QQ红包]":pair[1],false));
            }
        }
        root.Add(N("chat-header__contact-name",title));
        var area=root.Add(N("chat-msg-area")).Add(N("message"));
        int y=0;
        foreach(string code in cards.Split(new[]{','},StringSplitOptions.RemoveEmptyEntries)){
            string kind=code=="voice"?"语音红包":"普通红包";
            var card=area.Add(N("wallet-message")).Add(N("lucky-money__bg",kind,true));
            card.Runtime=code;card.R=new Rectangle(20,y+=60,180,58);
            card.Add(Text(kind));card.Add(Text("合成祝词"));
            if(code=="done")card.Add(Text("已被领完"));
            if(code=="blocked")card.Add(Text("身份验证"));
        }
        if(result!=""){
            var popup=root.Add(N("lucky-money"));
            popup.Add(N("lucky-money-close-icon","",true));
            if(result=="open")popup.Add(N("open-btn","开",true,"Button"));
            else if(result=="credit"){
                popup.Add(Text("¥"));popup.Add(Text("8.76"));popup.Add(Text("已存入QQ钱包余额"));
                popup.Add(N("detail","",true)).Add(Text("查看领取详情"));
            }else popup.Add(Text(result));
        }
        var page=new Surface(root){H=(IntPtr)id,Pid=9087};
        page.Permit=new ChatPermit{Target=page.H,ProcessId=page.Pid,MainPriority=!detached,
            Detached=detached,Topic=ChatGuard.Topic(page),InQQ=held,Reserved=new HashSet<string>()};
#if !TIMING
        page.Permit.YieldInput=held;
#endif
        return page;
    }
    internal sealed class Recorder:IActions,IDispatchState {
        public bool Dispatched{get;private set;}
        internal bool Invalid;
        internal Operation FailOnce;
        internal bool Delivered;
        internal readonly List<string> Events=new List<string>();
        internal readonly List<string> Targets=new List<string>();
        internal string Trace{get{return String.Join(" ",Events);}}
        public bool Run(Operation op,Surface p,Node n,Card card,Popup dlg,string answer){
            bool valid=DesktopActions.Valid(op,p,n,card,dlg,answer);
            Invalid|=!valid;Events.Add(op.ToString());Targets.Add(n.Runtime);
            if(op==FailOnce){FailOnce=Operation.None;Dispatched=Delivered;return false;}
            Dispatched=valid;return valid;
        }
    }
    internal static Options Settings(){return new Options{Quiet=true,Protect=true,Priority=true};}
#if !TIMING
    sealed class Case {
        internal readonly Recorder IO=new Recorder();
        internal readonly Options Cfg=Settings();
        internal readonly List<string> Log=new List<string>();
        internal readonly WindowFlows Flows;
        internal Totals T{get{return Flows.T;}}
        internal Case(bool priority=true){
            Cfg.Priority=priority;
            Flows=new WindowFlows(Cfg,IO,Log.Add);
        }
        internal void Tick(long now,params Surface[] pages){
            Flows.Frame(pages.ToList(),now);
            if(IO.Invalid||T.Confirmed+T.Unconfirmed>T.Attempts)throw new InvalidOperationException("Invalid route or double count");
        }
    }
    static void Bursts(){
        foreach(bool priority in new[]{true,false}){
            var s=new Case(priority);
            s.Tick(0,Page("a,b,b"));s.Tick(1,Page("a,b", "open"));
            s.Tick(2,Page("a,b","credit"));s.Tick(3,Page("a,b","credit"));
            Check(s.IO.Trace=="Card Open Close"&&s.IO.Targets[0]=="b"&&s.T.Confirmed==1,
                "Latest card first, one action per snapshot, repeated receipt ignored "+priority);
            s.Tick(4,Page("a,b"));s.Tick(10,Page("a,b","credit"));s.Tick(11,Page("a,b"));
            Check(s.IO.Trace=="Card Open Close Card Close"&&s.IO.Targets[3]=="a"&&s.T.Attempts==2&&s.T.Confirmed==2,
                "Next unique card starts on the first popup-free frame "+priority);
            Check(s.T.CreditMs==8&&s.T.StatsLine.Contains("4 毫秒")&&s.T.StatsLine.Contains("100%")&&s.T.Unconfirmed==0,
                "Card-to-credit mean excludes cleanup "+priority);
        }
        var quick=new Case();
        quick.Tick(0,Page(previews:new[]{"乙"}));quick.Tick(1,Page("next",title:"乙"));
        Check(quick.IO.Trace=="Session Card","Confirmed conversation opens a card on the very next scan");
        var stale=new Case();
        stale.Tick(0,Page(previews:new[]{"乙"}));
        var mismatch=Page("old",title:"乙");
        mismatch.Root.All().Single(n=>n.Has("chat-header__contact-name")).Text="甲";
        stale.Tick(1,mismatch);stale.Tick(1100,mismatch);
        Check(stale.IO.Trace=="Session"&&stale.T.Attempts==0,"Conflicting selected row and header cannot unlock a stale card");
        var rejected=new Case();rejected.IO.FailOnce=Operation.Session;rejected.IO.Delivered=true;
        var list=Page(previews:new[]{"甲","乙"});
        rejected.Tick(0,list);
        Check(rejected.IO.Trace=="Session"&&rejected.Flows.Busy(list),"No second row or list scroll from a rejected call's snapshot");
        var retry=new Case();retry.IO.FailOnce=Operation.Card;
        retry.Tick(0,Page("a"));retry.Tick(1,Page("a"));retry.Tick(2,Page("a"));
        Check(retry.IO.Trace=="Card Card"&&retry.T.Attempts==1&&retry.T.Cards==1,"Pre-dispatch failure retried once on a fresh scan");
        var uncertain=new Case();uncertain.IO.FailOnce=Operation.Card;uncertain.IO.Delivered=true;
        uncertain.Tick(0,Page("a"));uncertain.Tick(90,Page("a"));uncertain.Tick(130,Page(result:"credit"));
        Check(uncertain.IO.Trace=="Card"&&uncertain.T.Attempts==0&&uncertain.T.Confirmed==0,"Unknown delivery cannot authorize a retry or a receipt");
    }
    static void Redraw(){
        foreach(bool priority in new[]{true,false}){
            var s=new Case(priority);
            s.Tick(0,Page("original"));s.Tick(4,Page("rebuilt1","open"));
            s.Tick(8,Page("rebuilt2","credit"));s.Tick(12,Page("rebuilt2"));s.Tick(1000,Page("rebuilt2"));
            Check(s.IO.Trace=="Card Open Close"&&s.T.Confirmed==1&&s.T.Attempts==1,
                "Do not reopen the single rebuilt button underneath its receipt "+priority);
            s.Tick(1001,Page("new"));
            Check(s.IO.Trace=="Card Open Close Card"&&s.IO.Targets.Last()=="new",
                "Identical-looking packet first seen after dismissal is eligible "+priority);
        }
        foreach(string variant in new[]{"different-position","different-message","different-hint","already-visible","another-during-receipt"}){
            var s=new Case();
            var first=Page(variant=="already-visible"?"original,next":"original");
            var proof=Page(variant=="another-during-receipt"?"next,third":"next","credit");
            var next=Page("next");
            if(variant=="already-visible")foreach(var c in Rules.Cards(first))c.Box.R=Rules.Cards(next).Single().Box.R;
            foreach(var p in new[]{proof,next}){
                if(variant=="different-position")Rules.Cards(p).Single().Box.R=new Rectangle(25,60,180,58);
                if(variant=="different-message")p.Elements.Single(n=>n.Has("message")).Id="another";
                if(variant=="different-hint")Rules.Cards(p).Single().Box.Kids.Last().Text="另一条";
            }
            s.Tick(0,first);s.Tick(4,proof);s.Tick(5,next);
            Check(s.IO.Trace=="Card Close Card"&&s.IO.Targets.Last()=="next",
                "Do not merge a separate packet "+variant);
        }
    }
    static void TotalsByWindow(){
        var s=new Case();
        var other=Page("other",id:32,detached:true);
        s.Tick(0,Page("main"),other);
        Check(s.T.Attempts==2&&s.T.Unconfirmed==0&&s.T.Confirmed==0,"Pending requests are not failures");
        s.Tick(10,Page(result:"credit"),Page(result:"请在手机QQ上领取",id:32,detached:true));
        s.Tick(12,Page(result:"credit"),Page(result:"请在手机QQ上领取",id:32,detached:true));
        Check(s.T.Confirmed==1&&s.T.Phone==1&&s.T.Unconfirmed==1&&s.T.CreditMs==10&&s.T.StatsLine.Contains("50%"),
            "Simultaneous outcomes aggregate exactly once");
        var snapshot=s.T.Copy();
        s.Tick(16,Page("b"),Page("c",id:32,detached:true));
        s.Tick(35,Page(result:"已领完"),Page(result:"身份验证",id:32,detached:true));
        s.Tick(67,Page("d"),Page(id:32,detached:true));
        s.Tick(120,Page(result:"credit"),Page(id:32,detached:true));
        Check(s.T.Attempts==5&&s.T.Confirmed==2&&s.T.Ended==1&&s.T.Phone==1&&s.T.Limited==1&&s.T.CreditMs==63,
            "Each result belongs to a single accepted card request");
        Check(s.T.LastReason=="安全提示"&&s.T.ReasonsLine.Contains("手机1")&&s.T.StatsLine.Contains("32 毫秒")&&s.T.StatsLine.Contains("40%"),
            "Newest reason survives other windows refreshing and later successes");
        Check(snapshot.LastReason=="需手机"&&snapshot.Unconfirmed==1&&snapshot.Confirmed==1,"UI copies are independent of later counters");
        s.Tick(130);s.Tick(700000);
        Check(s.T.Unconfirmed==3&&s.T.Confirmed==2,"Pausing and retiring windows preserve totals");
        string display=String.Join(" ",s.Log)+s.T.ReasonsLine+s.T.StatsLine;
        Check(!new[]{"合成会话","合成祝词","8.76"}.Any(display.Contains),"No title, greeting or amount in diagnostics");
        var missing=new Case();missing.Tick(0,Page("a"));missing.Tick(2350,Page("a"));missing.Tick(2600,Page(result:"credit"));
        Check(missing.T.Unclear==1&&missing.T.Confirmed==0&&missing.T.LastReason=="等待超时","Late unassociated receipt does not replace a timeout");
        var paused=new Case();paused.Tick(0,Page("a"));paused.Tick(30);paused.Tick(60);paused.Flows.End();
        Check(paused.T.Unclear==1&&paused.T.LastReason=="界面变更","Window loss settles only the outstanding request");
        var ended=new Case();ended.Tick(0,Page("a"));ended.Flows.End();ended.Flows.End();
        Check(ended.T.Unconfirmed==1&&ended.T.Attempts==1,"Stopping twice cannot count a request twice");
        var skipped=new Case();skipped.Tick(0,Page("done,blocked,voice"));skipped.Tick(1,Page(result:"credit"));
        Check(skipped.T.Skipped==3&&skipped.T.Attempts==0&&skipped.T.Unconfirmed==0&&skipped.T.Confirmed==0,
            "Skipped cards and pre-existing receipts do not enter attempt statistics");
        var dry=new Case();dry.Cfg.ObserveOnly=true;dry.Tick(0,Page("a",previews:new[]{"甲"}));
        Check(dry.IO.Trace==""&&dry.T.Attempts==0&&dry.T.Unconfirmed==0&&dry.T.StatsLine.Contains("—"),
            "Observation produces no artificial rate or delay");
    }
    static void InputAndOrder(){
        foreach(int mode in new[]{1,2}){
            var s=new Case();s.Cfg.InputMode=mode;
            var held=Page(previews:new[]{"乙"},held:true);
            s.Tick(0,held);s.Tick(900,Page(previews:new[]{"乙|后续普通消息"},held:true));
            Check(s.IO.Trace==""&&s.T.Skipped==0&&s.T.Unconfirmed==0&&s.Flows.Busy(held),
                "Input pause records a preview without acting or failing "+mode);
            s.Tick(6000,Page(previews:new[]{"乙|后续普通消息"}));
            Check(s.IO.Trace=="Session","Covered marker survives a short hold "+mode);
            s.Tick(6100,Page("a",title:"乙",held:true));s.Tick(6200,Page("a",title:"乙"));
            s.Tick(6300,Page(result:"open",title:"乙",held:true));s.Tick(6400,Page(result:"open",title:"乙"));
            s.Tick(6500,Page(result:"credit",title:"乙",held:true));s.Tick(6600,Page(result:"credit",title:"乙"));
            Check(s.IO.Trace=="Session Card Open Close"&&s.T.Attempts==1&&s.T.Confirmed==1&&s.T.Unconfirmed==0,
                "Recheck after an input pause at each phase, never resubmit "+mode);
        }
        foreach(string variant in new[]{"expired","duplicate","reused","danger"}){
            var s=new Case();s.Cfg.InputMode=1;s.Tick(0,Page(previews:new[]{"乙"},held:true));
            var next=Page(previews:variant=="duplicate"?new[]{"乙|普通","乙|普通"}:new[]{variant=="danger"?"乙|安全验证":"乙|普通"});
            if(variant=="reused")next.Rows.Last().Runtime="different";
            s.Tick(variant=="expired"?12001:5500,next);
            Check(s.IO.Trace=="","Revalidate held preview "+variant);
        }
        var changed=new Case();changed.Cfg.InputMode=1;changed.Tick(0,Page("a"));
        changed.Tick(5,Page(result:"open",held:true));changed.Tick(70,Page(result:"open",title:"另一个群"));
        Check(changed.IO.Trace=="Card"&&changed.T.Unclear==1,"A changed conversation cancels a held request");
        var returned=new Case();returned.Cfg.InputMode=2;returned.Tick(0,Page("a"));
        returned.Tick(12,Page(result:"open",title:"另一个群",held:true));returned.Tick(80,Page(result:"open"));
        Check(returned.IO.Trace=="Card"&&returned.T.Unclear==1,"Switching away and back during a hold invalidates the earlier request");
        var first=new Case();first.Cfg.SkipFirst=true;first.Cfg.InputMode=1;
        first.Tick(0,Page("old",held:true));first.Tick(50,Page("old,new"));
        Check(first.IO.Trace=="Card"&&first.IO.Targets[0]=="new","Hold at startup preserves the original ignore-first baseline");
        var equal=new Case();equal.Tick(0,Page(previews:new[]{"普通","另一群"}));
        Check(equal.IO.Targets.First()=="row.普通","Equal preview scores preserve list order");
        var hot=new Case();
        hot.Cfg.Hot.Observe(new List<Surface>{Page(previews:new[]{"活跃|[QQ红包] 一"})},0);
        hot.Cfg.Hot.Observe(new List<Surface>{Page(previews:new[]{"活跃|[QQ红包] 二"})},2000);
        hot.Tick(4000,Page(previews:new[]{"普通","活跃|[QQ红包] 三"}));
        Check(hot.T.HotChats>0&&hot.IO.Targets.First()=="row.活跃","Prefer a conversation with repeated packet previews");
        hot.Tick(4050,Page("a",title:"活跃"));hot.Tick(4100,Page(result:"credit",title:"活跃"));
        hot.Tick(4140,Page(title:"活跃"));
        hot.Tick(6020,Page(previews:new[]{"普通","活跃|[QQ红包] 四"}));
        hot.Tick(6050,Page("b",title:"活跃"));hot.Tick(6100,Page(result:"credit",title:"活跃"));
        hot.Tick(6140,Page(title:"活跃"));
        hot.Tick(8020,Page(previews:new[]{"普通","活跃|[QQ红包] 五"}));
        Check(hot.T.Visited==3&&hot.IO.Targets.Last()=="row.普通","Reserve every third turn for a less active conversation");
    }
    internal static int Run(){
        count=0;Bursts();Redraw();TotalsByWindow();InputAndOrder();return count;
    }
#endif
}
}

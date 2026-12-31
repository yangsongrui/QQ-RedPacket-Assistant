using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace QQNative {
// All inputs here are synthetic. No HWND is submitted to UI Automation.
internal static class HotTests {
    static int checks;
    static void Check(bool yes,string label){
        if(!yes)throw new InvalidOperationException("HotTests "+label);
        checks++;Console.WriteLine("PASS "+label);
    }
    static Node Text(string value){return new Node("",value,"Text",false);}
    static Surface Page(string name,string text,string card=null){
        var root=new Node("","","Group",false);
        var pane=root.Add(new Node("recent-contact-list","","Pane",false){R=new Rectangle(0,0,300,500),Runtime="pane"});
        var row=pane.Add(new Node("recent-contact-item","","Group",true){R=new Rectangle(0,50,300,50),Runtime="row"});
        row.Add(Text(name));row.Add(Text("12:00"));row.Add(Text(text));
        row.Add(new Node("no-disturb-icon","","Image",false));
        if(card!=null){
            root.Add(new Node("chat-header__contact-name",name+"（39人）","Button",true));
            var msg=root.Add(new Node("chat-msg-area","","Group",false)).Add(new Node("message","","Group",false));
            var box=msg.Add(new Node("wallet-message","","Group",false)).Add(new Node("lucky-money__bg","","Group",true));
            box.Add(Text("普通红包"));box.Add(Text(card));
        }
        return new Surface(root){Pid=7,H=(IntPtr)10};
    }
    static void Walk(int rows,bool blocked){
        var plan=new PagePlan();
        double p=0,view=1000.0/rows,covered=0,expected=0;
        int visits=0,heads=0;
        bool gap=false,lost=false;
        for(int i=0;i<rows;i++){
            string stamp="page"+i;long now=95L*i;
            if(!plan.VisitingHot&&p*(100-view)/100<=covered+.0001)
                covered=Math.Max(covered,p*(100-view)/100+view);
            double target=plan.Next(p,view,now,stamp,true,resume=>resume<50?89:11);
            if(expected>0&&target>=0){
                if(Math.Abs(target-expected)>.0001)lost=true;
                expected=0;
            }
            if(plan.VisitingHot){
                visits++;expected=plan.Resume;
                if(blocked){plan.Missed(p,target,now);continue;}
            }
            if(plan.Done)break;
            if(target>=0){
                if(target==0)heads++;
                if(!plan.AtHead&&target*(100-view)/100>covered+.0001)gap=true;
                plan.Asked(target,stamp,now);p=target;
            }
        }
        Check(plan.Done&&visits>0&&heads>=visits&&!lost&&!gap&&covered>=99.99,
            "Full coverage and head checks with "+rows+" chats, unavailable hot row="+blocked);
    }
    internal static int Run(){
        checks=0;
        var hot=new HotHistory();
        var a=Page("合成群","[QQ红包]甲","祝福一");
        var r=a.Rows.Single();
        hot.Observe(new[]{a},0);
        Check(hot.Score(a,r,0)==1&&hot.Count(0)==0,"One packet across preview and card earns one point");
        for(int n=1;n<50;n++){
            var again=Page("合成群","["+n+"条][QQ红包]甲","祝福一");
            again.Rows.First().Runtime="recycled"+n;
            again.Elements.First(x=>x.Has("lucky-money__bg")).Runtime="card"+n;
            hot.Observe(new[]{again},n);
        }
        Check(hot.Score(a,r,60)==1,"Unread counts and recycled controls never add heat");
        hot.Observe(new[]{Page("合成群","[QQ红包]乙")},100);
        Check(hot.Score(a,r,100)==2&&hot.Count(100)==1,"Distinct muted previews become hot");
        var other=Page("合成群","普通预览");other.Pid++;
        Check(hot.Score(other,other.Rows.First(),100)==0,"Different QQ processes isolate heat");
        hot.Observe(new[]{Page("群助手","[QQ红包]甲"),Page("其他群","[语音红包]"),Page("其他群","[QQ红包]已领取")},101);
        Check(hot.Score(a,Page("其他群","").Rows.First(),101)==0&&hot.Count(101)==1,"Ignore unsupported and ended previews");
        var cards=new HotHistory();
        cards.Observe(new[]{a,Page("合成群","普通预览","祝福二")},0);
        Check(cards.Score(a,r,0)==2&&cards.Count(0)==1,"Different cards with the same normalized chat header count");
        hot.Locate(a,ListScroll.Pane(a),86,1,200);
        Check(hot.Revisit(a,1,10,500)<0,"Recently visited rows have a cooldown");
        Check(hot.Revisit(a,1,86,2000)<0&&hot.Revisit(a,3,10,2000)<0,"No redundant or resized detours");
        var anotherWindow=Page("合成群","普通预览");anotherWindow.H=(IntPtr)11;
        Check(hot.Revisit(other,1,10,2000)<0&&hot.Revisit(anotherWindow,1,10,2000)<0,"Page hints are bound to one window and process");
        Check(hot.Revisit(a,1,10,2000)==86&&hot.Revisit(a,1,10,2010)<0,"An older hot page is revisited before the normal cursor reaches it");
        Check(hot.Revisit(a,1,10,92000)<0,"Stale page coordinates expire");
        hot.Observe(new[]{a},600100);
        Check(hot.Count(600100)==0&&hot.Score(a,r,600100)==0,"A stale preview does not refresh after the ten minute window");
        for(int i=0;i<60;i++)hot.Observe(new[]{Page("合成群","[QQ红包]编号"+i)},610000+i);
        Check(hot.Score(a,r,611000)==32,"Per-conversation fingerprints are bounded");
        for(int i=0;i<270;i++){
            string label="测试群"+i;
            hot.Observe(new[]{Page(label,"[QQ红包]甲"),Page(label,"[QQ红包]乙")},620000+i);
        }
        Check(hot.Count(621000)==256&&hot.Score(a,r,621000)==0,"Memory is capped and old conversations are evicted");
        Walk(500,false);Walk(1000,true);Walk(3000,false);
        var cfg=new Options{Priority=true,Quiet=true,Protect=true,Sweep=true,SweepVisible=true};
        a.Permit=new ChatPermit{MainPriority=true,InQQ=true,YieldInput=true};
        Check(!RangeScan.Allowed(cfg,a)&&!ListScroll.ActiveList(a,ListScroll.Pane(a)),"Typing vetoes even explicitly enabled foreground scrolling");
        var scanner=new RangeScan(cfg,delegate{});
        var flows=new WindowFlows(cfg,null,delegate{});
        scanner.Scan(new List<Surface>{a},flows,90);
        Check(flows.T.Pages==0&&flows.T.RangeState.Contains("正在使用 QQ"),"User takeover takes priority over all list operations");
        a.Permit.YieldInput=false;a.Permit.InQQ=false;
        var manual=Page("子群","普通预览");
        manual.Root.Add(new Node("list-back","","Group",true){Runtime="manual"}).Add(Text("返回"));
        manual.Root.Add(Text("群助手"));
        manual=new Surface(manual.Root){Pid=a.Pid,H=a.H,Permit=a.Permit};
        scanner.Scan(new List<Surface>{manual},flows,200);
        Check(RangeScan.Allowed(cfg,a)&&flows.T.Pages==0&&flows.T.RangeState.Contains("点返回"),
            "Background scanning is eligible but a user-opened group list is left untouched");
        return checks;
    }
}
}

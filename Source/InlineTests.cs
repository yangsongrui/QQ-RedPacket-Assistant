using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace QQNative {
// Test-only synthetic controls. No process discovery, desktop calls or I/O.
internal static class InlineTests {
    const string Word="万事如意";
    static int count;
    static void Check(bool ok,string name){
        if(!ok)throw new Exception("FAIL inline "+name);
        count++;Console.WriteLine("PASS inline "+name);
    }
    static Node N(string css,string text="",string role="Group",bool click=false){
        return new Node(css,text,role,click){Runtime="node/"+css+"/"+role,R=new Rectangle(2,2,100,24)};
    }
    static Node Text(string s){return N("",s,"Text");}
    static Surface Page(string state="",string value=Word){
        var root=N("window");
        var list=root.Add(N("recent-contact-list","","Pane"));
        list.Add(N("recent-contact-item recent-contact-item--selected")).Add(Text("测试群"));
        root.Add(N("chat-header__contact-name","测试群"));
        var panel=root.Add(N("chat-msg-area"));
        if(state!="none"){
            var card=panel.Add(N("message")).Add(N("wallet-message message-container--others"))
                .Add(N("lucky-money__bg","口令红包 "+Word,"Group",true));
            card.Add(Text("口令红包"));card.Add(Text(Word));
        }
        if(state=="tip"){
            var tip=panel.Add(N("password-luckymoney-tip","","Group",true));
            tip.Add(Text("点击输入口令"));tip.Add(Text(value));
            root.Add(N("password-luckymoney-tip-mask"));
        }
        root.Add(N("chat-func-bar","","ToolBar"));
        bool empty=state!="filled";
        var edit=root.Add(N("q-scroll-view msg-input")).Add(N("ProseMirror ExEditor-qq-msg-editor"+(empty?" is-empty":""),"测试群"));
        edit.Runtime="editor";
        if(empty)edit.Add(N("ProseMirror-trailingBreak","","Text"));else edit.Add(Text(value));
        root.Add(N("operation")).Add(N("send")).Add(N("send-msg","发送","Button",true));
        var p=new Surface(root){H=(IntPtr)81,Pid=17,Tray=true,Snapshot=true};
        p.Permit=new ChatPermit{MainPriority=true,Front=(IntPtr)3,Target=p.H,ProcessId=p.Pid,HasInput=!empty,
            Topic=ChatGuard.Topic(p),Reserved=new HashSet<string>()};
        return p;
    }
    static Node Find(Surface p,string name){return p.Elements.First(n=>n.Has(name));}
    static InlinePhrase Start(Surface p){return InlinePhrase.Start(p,Rules.Cards(p).First());}
    static void Gate(){
        var cfg=FlowTests.Settings();cfg.Words=true;
        var ops=new[]{Operation.PhraseFill,Operation.PhraseSend};
        Check(ops.All(o=>!DesktopActions.Enabled(cfg,o)),"ordinary word permission cannot authorize the chat send button");
        cfg.InlineWords=true;
        Check(ops.All(o=>DesktopActions.Enabled(cfg,o)),"two independent permissions required");
        cfg.ObserveOnly=true;
        Check(ops.All(o=>!DesktopActions.Enabled(cfg,o)),"observe only vetoes both steps");
        cfg.ObserveOnly=false;cfg.Words=false;
        Check(ops.All(o=>!DesktopActions.Enabled(cfg,o)),"inline alone never grants permission");
        cfg.Words=true;cfg.Stopped=()=>true;
        Check(ops.All(o=>!DesktopActions.Enabled(cfg,o)),"stopped worker vetoes both steps");
        var option=new LocalSettings{Words=true,InlineWords=true,Protect=true,Priority=true};
        bool bad;
        Check(LocalSettings.Parse(option.Serialize(),out bad).InlineWords&&!bad,"separate permission persists without changing list mode");
        option.Words=false;
        Check(!LocalSettings.Parse(option.Serialize(),out bad).InlineWords&&bad,"damaged inline dependency rejected");
        option.Words=true;option.InlineWords=false;
        Check(!LocalSettings.Parse(option.Serialize(),out bad).InlineWords&&!bad,"old settings never opt into ordinary send");
        var p=Page();
        Check(Start(p)!=null&&Start(Page("tip"))==null&&Start(Page("filled"))==null,"no takeover of existing tip or existing matching text");
        p.Tray=false;Check(Start(p)==null,"visible QQ rejected");
        p=Page();p.Permit.InQQ=true;Check(Start(p)==null,"other QQ window in foreground vetoes sending");
        p=Page();p.Permit.Detached=true;Check(Start(p)==null,"independent window rejected");
        p=Page();p.Permit.YieldInput=true;Check(Start(p)==null,"user takeover rejected");
        p=Page();p.Permit.ProcessId++;Check(Start(p)==null,"different process rejected");
        p=Page();Find(p,"chat-header__contact-name").Text="别的会话";Check(Start(p)==null,"wrong conversation rejected");
        p=Page();var duplicate=N("recent-contact-item","","Group",true);duplicate.Add(Text("测试群"));p.Elements.Add(duplicate);
        Check(Start(p)==null,"duplicate group name rejected");
        p=Page();Find(p,"lucky-money__bg").Kids[1].Text="确认付款";
        Check(Start(p)==null,"unsafe phrase rejected");
    }
    static void Binding(){
        var p=Page();var card=Rules.Cards(p).Single();var proof=card.Phrase=InlinePhrase.Start(p,card);
        var tip=Page("tip");var fill=Find(tip,"password-luckymoney-tip");
        Check(proof.BeforeOpen(p,card)&&proof.Target(tip,card,Operation.PhraseFill)==fill&&
            DesktopActions.Valid(Operation.PhraseFill,tip,fill,card,null,Word),"native input tip and card match exactly");
        Check(proof.Target(Page("tip","不一致"),card,Operation.PhraseFill)==null,"different prompt rejected");
        var altered=Page("tip");Find(altered,"password-luckymoney-tip").Parent=Find(altered,"message");
        Check(proof.Target(altered,card,Operation.PhraseFill)==null,"tip inside chat message rejected");
        altered=Page("tip");altered.Elements.Remove(Find(altered,"password-luckymoney-tip-mask"));
        Check(proof.Target(altered,card,Operation.PhraseFill)==null,"missing overlay rejected");
        Check(proof.Target(Page("filled"),card,Operation.PhraseSend)==null,"matching text before native fill is insufficient");
        proof.Filled=true;
        var full=Page("filled");var send=Find(full,"send-msg");
        Check(proof.Target(full,card,Operation.PhraseSend)==send&&DesktopActions.Valid(Operation.PhraseSend,full,send,card,null,Word),
            "only the exact live chat send control is permitted");
        Check(proof.Target(tip,card,Operation.PhraseFill)==null,"no second fill");
        Check(new[]{" "+Word,Word+" ",Word+"\n",Word+"！",Word+"\u200b","别的内容"}.All(s=>
            proof.Target(Page("filled",s),card,Operation.PhraseSend)==null),"whitespace, invisible and extra characters rejected");
        full=Page("filled");Find(full,"ProseMirror").Add(N("attachment"));
        Check(proof.Target(full,card,Operation.PhraseSend)==null,"attachment in editor rejected");
        full=Page("filled");Find(full,"ProseMirror").Runtime="swapped";
        Check(proof.Target(full,card,Operation.PhraseSend)==null,"replaced editor rejected");
        full=Page("filled");Find(full,"recent-contact-item").Runtime="other";
        Check(proof.Target(full,card,Operation.PhraseSend)==null,"recycled row rejected");
        full=Page("filled");Find(full,"send-msg").Live=false;
        Check(proof.Target(full,card,Operation.PhraseSend)==null,"disabled button rejected");
        full=Page("filled");full.Elements.Add(N("send-msg","发送","Button",true));
        Check(proof.Target(full,card,Operation.PhraseSend)==null,"ambiguous send button rejected");
        full=Page("filled");full.Elements.Add(N("lucky-money-close-icon"));
        Check(proof.Target(full,card,Operation.PhraseSend)==null,"intervening modal rejected");
        full=Page("filled");full.Elements.Add(N("is-composing"));
        Check(proof.Target(full,card,Operation.PhraseSend)==null,"IME composition rejected");
        proof.Spent=true;
        Check(proof.Target(Page("filled"),card,Operation.PhraseSend)==null,"spent proof cannot be replayed");
    }
    static void Dedicated(){
        var p=Page();var card=Rules.Cards(p).Single();var proof=card.Phrase=InlinePhrase.Start(p,card);
        var close=N("lucky-money-close-icon","","Button",true);
        var secret=N("word-btn","一键发送口令","Button",true);
        var text=N("passphrase",Word,"Text");
        var d=new Popup{Page=p,Close=close,Secret=secret,Prompt=Word,Type=Kind.Secret};
        d.Nodes.AddRange(new[]{text,secret});
        p.Elements.AddRange(new[]{text,secret,close});
        Func<bool> allowed=()=>DesktopActions.Valid(Operation.Word,p,secret,card,d,Word);
        Check(allowed(),"dedicated dialog can send an explicit matching phrase in the same tray conversation");
        d.Prompt="";
        Check(!allowed(),"dedicated dialog missing its own prompt cannot rely on the card");
        d.Prompt=Word;text.Text="替换后的内容";
        Check(!allowed(),"dedicated dialog must display the exact phrase");
        text.Text=Word;Find(p,"ProseMirror").Runtime="other";
        Check(!allowed(),"dedicated dialog cannot inherit a different editor");
        Find(p,"ProseMirror").Runtime="editor";p.Tray=false;
        Check(!allowed(),"dedicated dialog cannot inherit a tray permission in a visible window");
        p.Tray=true;proof.Filled=true;
        Check(!allowed(),"dedicated dialog cannot follow an inline fill");
    }
    static void Once(){
        var cfg=FlowTests.Settings();cfg.Words=cfg.InlineWords=true;
        var io=new FlowTests.Recorder{FailOnce=Operation.PhraseSend,Delivered=true};
        var log=new List<string>();var f=new WindowFlows(cfg,io,log.Add);
        Action<long,Surface> tick=(at,p)=>f.Frame(new List<Surface>{p},at);
        tick(0,Page("none"));tick(100,Page());tick(180,Page("tip"));tick(280,Page("filled"));
        tick(360,Page("filled"));tick(880,Page("none"));tick(1000,Page());
        var redraw=Page();Find(redraw,"lucky-money__bg").Runtime="new";tick(1200,redraw);
        Check(!io.Invalid&&io.Trace=="Card PhraseFill PhraseSend"&&f.T.Attempts==1&&f.T.Confirmed==0&&cfg.PhraseAttempts.Count==1,
            "ambiguous dispatch, same card and redraw never send twice");
        Check(!log.Any(s=>s.Contains(Word)||s.Contains("测试群")),"no phrase or group in activity log");
        var old=new FlowTests.Recorder();var startup=new WindowFlows(cfg,old,delegate{});
        startup.Frame(new List<Surface>{Page()},0);startup.Frame(new List<Surface>{Page()},55);
        Check(old.Trace=="","startup does not send a historical phrase");
    }
    internal static int Run(){count=0;Gate();Binding();Dedicated();Once();return count;}
}
}

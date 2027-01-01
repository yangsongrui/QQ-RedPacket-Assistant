using System;
using System.Collections.Generic;
using System.Linq;
using System.Drawing;

namespace QQNative {
internal sealed class Fake : IActions {
    internal string Trace="",LastAnswer="";
    internal bool RejectClose;
    public bool Run(Operation op,Surface p,Node n,Card card,Popup dlg,string answer){
        if(!DesktopActions.Valid(op,p,n,card,dlg,answer))throw new InvalidOperationException();
        Trace+=op+" ";LastAnswer=answer;return !(op==Operation.Close&&RejectClose);
    }
}
internal static class Tests {
    static int count;
    static void Verify(bool condition,string title){
        if(!condition)throw new Exception("FAIL "+title);
        Console.WriteLine("OK "+title);count++;
    }
    static Node N(string css,string name="",bool invoke=false,string role="Group"){
        return new Node(css,name,role,invoke){Runtime=css+name};
    }
    static Surface SurfaceOf(Node n){return new Surface(n){H=(IntPtr)8877665,Pid=33000};}
    static Surface Sample(string kind="拼手气红包",string extra="",string hint="恭喜发财",string labelClass="lucky-money__bg lucky-money__single-lines"){
        var root=N("acrylic q-theme-tokens-dark is-colorful-theme");
        var chat=root.Add(N("chat-msg-area need-inverted-colors"));
        var frame=chat.Add(N("ml-area v-list-area list-wrap chat-msg-area__vlist"));
        var item=frame.Add(N("q-scroll-view scroll-view--hide-scrollbar ml-container ml-root container")).Add(N("message","",true));
        var group=item.Add(N("message-container message-container--others wallet-message","",true));
        group.Add(N("avatar-span","",true));
        Node card=group.Add(N(labelClass,kind+" "+hint+" "+extra,true));
        card.Runtime="mock.card";
        card.Add(N("",kind,false,"Text"));card.Add(N("",hint,false,"Text"));
        if(extra!="")card.Add(N("",extra,false,"Text"));
        root.Add(N("chat-func-bar","",false,"ToolBar")).Add(N("icon-item","红包",true,"Button"));
        return SurfaceOf(root);
    }
    static Surface Modal(string label,string op="open-btn",string warning="",string prompt="") {
        var par=N("acrylic q-theme-tokens-dark is-colorful-theme");
        var old=par.Add(N("chat-msg-area")).Add(N("message"));
        old.Add(N("open-btn","开",true)); // remains behind the popup
        par.Add(N("q-svg-icon q-icon lucky-money-close-icon not-mac","",true)).Add(N("","",false,"Image"));
        par.Add(N("", "的红包",false,"Text"));
        if(prompt!="")par.Add(N("",prompt,false,"Text"));
        if(warning!="")par.Add(N("",warning,false,"Text"));
        if(op!="")par.Add(N(op,label,true,"Button"));
        par.Add(N("detail","",true)).Add(N("","查看领取详情",false,"Text"));
        return SurfaceOf(par);
    }
    static Surface Row(string label,bool mute=true){
        var root=N("acrylic q-theme-tokens-dark");
        var row=root.Add(N("recent-contact-list")).Add(N("recent-contact-item","",true));
        var inrow=row.Add(N("item__content item-dragging-over"));
        inrow.Add(N("","举例测试群",false,"Text"));
        inrow.Add(N("","13:09",false,"Text"));
        inrow.Add(N("","某同学：",false,"Text"));
        inrow.Add(N("",label,false,"Text"));
        if(mute)inrow.Add(N("q-svg-icon q-icon no-disturb-icon"));
        return SurfaceOf(root);
    }
    static Surface Credit(string credit="已存入手机QQ钱包余额"){
        var root=N("acrylic q-theme-tokens-dark");
        root.Add(N("chat-msg-area")).Add(N("message"));
        root.Add(N("q-svg-icon q-icon lucky-money-close-icon not-mac","",true)).Add(N("","",false,"Image"));
        foreach(string value in new[]{"测试人","的普通红包","新年快乐","¥","0.01",credit})
            root.Add(N("",value,false,"Text"));
        root.Add(N("detail","",true)).Add(N("","查看领取详情",false,"Text"));
        return SurfaceOf(root);
    }
    static string Steps(Options opt,params Surface[] screens){
        var f=new Fake();
        var log=new List<string>();var flow=new Flow(opt,f,s=>log.Add(s));int at=0;
        foreach(var ss in screens){flow.Frame(new List<Surface>{ss},at+=310);}
        if(log.Any(x=>x.Contains("举例测试群")||x.Contains("某同学")||x.Contains("心想事成")))throw new Exception("raw content logged");
        return f.Trace.Trim();
    }
    static bool Rejected(Surface s) {return Steps(new Options{Words=true,Play=true},s)=="";}
    static Surface Present(Surface source,bool foreground=false) {
        source.Root.Add(N("chat-header__contact-name","合成会话",true,"Button"));
        source.Root.Add(N("recent-contact-list")).Add(N("recent-contact-item","",true)).Add(N("","合成会话",false,"Text"));
        var page=Tray(SurfaceOf(source.Root));
        return page.WithPermit(new ChatPermit{MainPriority=true,Topic=ChatGuard.Topic(page),InQQ=foreground,
            Target=page.H,ProcessId=page.Pid,Reserved=new HashSet<string>()});
    }
    static void DeferredResult(Options silent){
        var fake=new Fake();var flow=new Flow(silent,fake,s=>{});
        var done=Tray(Sample("拼手气红包","已领取"));
        var proof=Tray(Credit());
        flow.Frame(new List<Surface>{Tray(Sample())},100);
        flow.Frame(new List<Surface>{done},240);
        Verify(flow.Occupied&&flow.T.Confirmed==0&&fake.Trace.Trim()=="Card","Ended card alone remains pending, never counted as a credit");
        flow.Frame(new List<Surface>{done},860);
        flow.Frame(new List<Surface>{proof},1350);
        Verify(flow.T.Confirmed==1&&fake.Trace.Trim()=="Card Close","Matching receipt arriving after card changed counts once");
        flow.Frame(new List<Surface>{proof},1500);
        Verify(flow.T.Confirmed==1&&fake.Trace.Trim()=="Card Close","Late credit does not double count");
        Verify(Steps(silent,Tray(Sample()),done,Tray(Modal("开")),proof)=="Card Close","No late open on a completed card");
        Verify(Steps(silent,Tray(Sample()),done,Tray(Modal("开","open-btn","安全验证")),proof)=="Card","Verification cancels delayed result tracking");
        var timeout=new Flow(silent,new Fake(),s=>{});
        timeout.Frame(new List<Surface>{Tray(Sample())},100);
        timeout.Frame(new List<Surface>{done},290);
        timeout.Frame(new List<Surface>{done},3190);
        Verify(!timeout.Occupied&&timeout.T.Confirmed==0,"A missing late receipt does not delay other packets indefinitely");
        var app=new Options{Priority=true,Protect=true,Quiet=true};
        var actions=new Fake();
        var windows=new WindowFlows(app,actions,s=>{});
        var page=Present(Credit());var list=new List<Surface>{page};
        windows.Frame(list,90);
        var key=windows.T.ReceiptKey;
        Verify(key!=null&&actions.Trace=="","A ready receipt is never dismissed automatically on startup");
        app.DismissRequest=key;
        windows.Frame(list,230);windows.Frame(list,415);
        Verify(actions.Trace.Trim()=="DismissCredit"&&windows.T.Confirmed==0,"Manual recovery dismisses exactly once, never claims credit");
        app.DismissRequest=key;
        windows.Frame(new List<Surface>{Present(Credit("已转入你的QQ钱包"))},690);
        windows.Frame(list,850);
        Verify(actions.Trace.Trim()=="DismissCredit","Never reuse a request for a changed receipt");
        app.DismissRequest=key;
        windows.Frame(new List<Surface>{Present(Credit(),true)},900);
        Verify(windows.T.ReceiptKey==null&&actions.Trace.Trim()=="DismissCredit","Do not dismiss after foreground changes");
        app.ObserveOnly=true;app.DismissRequest=key;windows.Frame(list,1150);
        Verify(windows.T.ReceiptKey==null&&actions.Trace.Trim()=="DismissCredit","Observation cannot dismiss an existing credit");
        foreach(var other in new[]{Credit("请在手机QQ上领取"),Credit("已存入QQ钱包余额 身份验证"),Modal("开"),Modal("","","已存入手机QQ钱包余额")}){
            var screen=Present(other);
            Verify(Rules.ReceiptKey(screen,Rules.Dialog(screen,Kind.Common))==null,"Reject anything except a complete wallet receipt");
        }
    }
    static Surface Tray(Surface s,bool buffered=false){
        s.Tray=true;
        if(buffered)foreach(var n in s.Elements.Where(x=>x.Has("recent-contact-item"))){
            n.Live=false;n.Offscreen=true;n.R=new Rectangle(20,1100,225,64);
        }
        return s;
    }
    static void Discovery(){
        // Synthetic paths only, no filesystem, QQ discovery or live windows.
        const string dir=@"Q:\软件 测试\QQ\";
        const string exe=dir+"QQ.exe";
        const string core=dir+@"versions\9.9.38-55173\QQNT.dll";
        string root,build;
        Verify(Scanner.CorePath(exe,core,out root,out build)&&root+@"\"==dir&&build=="9.9.38-55173","Non-ASCII path with spaces and a hyphenated build");
        Verify(Scanner.CorePath(exe.ToLowerInvariant(),core.Replace("-","."),out root,out build),"Case-insensitive root and dotted build");
        Verify(Scanner.CorePath(exe,core.Replace("-55173",""),out root,out build),"Three-component release directory");
        Verify(!Scanner.CorePath(exe,core+".old",out root,out build),"Reject a lookalike module name");
        Verify(!Scanner.CorePath(exe+".exe",core,out root,out build),"Reject a lookalike executable name");
        Verify(!Scanner.CorePath(exe,core.Replace("versions","versions-old"),out root,out build),"Do not traverse sibling folders");
        Verify(!Scanner.CorePath(exe,core.Replace("9.9.38-55173","current"),out root,out build),"Reject an unknown core version");
        Verify(!Scanner.CorePath(exe,core.Replace("Q:","T:"),out root,out build),"Reject a core from a different installation");
        Verify(!Scanner.CorePath(exe,core.Replace("versions",@"versions\..\other"),out root,out build),"Canonicalize path traversal");
        var scan=new Scanner();
        Verify(!scan.IncludeCore(10,exe,null)&&scan.Pids.Count==0,"Never infer an unverified process from the same folder");
        Verify(scan.IncludeCore(11,exe,core)&&scan.IncludeCore(12,exe,core)&&scan.Pids.SetEquals(new[]{11,12}),"Allow the verified processes of a single client");
        Verify(!scan.IncludeCore(13,exe.Replace("Q:","T:"),core.Replace("Q:","T:"))&&scan.Pids.Count==0&&scan.Ambiguous,"Ambiguous installations stop the scan");
        var mixed=new Scanner();
        Verify(mixed.IncludeCore(11,exe,core)&&!mixed.IncludeCore(12,exe,core.Replace("55173","60000"))&&mixed.Ambiguous,"Mixed versions stop the scan");
        var windows=new Scanner();var first=Row("模拟");var second=Row("模拟");second.H=(IntPtr)123;
        Verify(windows.CheckWindows(new[]{first,Sample()}),"A detached chat is not another main window");
        Verify(!windows.CheckWindows(new[]{first,second})&&windows.DiscoveryIssue.Length>0,"Multiple readable main windows stop the scan");
        Verify(!windows.CheckWindows(new[]{first})&&!windows.IncludeCore(11,exe,core),"An ambiguous scan cannot silently rearm itself");
    }
    public static int Main() {
        try{
        Discovery();
        var opt=new Options();
        var live=Sample();var pop=Modal("开");var success=Modal("","","已存入你的QQ钱包");
        Verify(Rules.Cards(live).Single().Type==Kind.Luck,"match actual card structure");
        Verify(Rejected(Sample("拼手气红包","已被领完")),"real exhausted red packet");
        Verify(Steps(opt,Sample("普通红包"),pop,success)=="Card Open Close","common open claim close");
        Verify(Steps(opt,live,pop,success)=="Card Open Close","luck open claim close");
        Verify(Rejected(Sample("专属红包")),"skip all designated cards, even eligible ones");
        Verify(Rejected(Sample("给的专属红包","已被领完")),"designated style with empty recipient");
        Verify(Rejected(Sample("QQ红包","给测试成员的专属红包")),"named recipient hidden behind a generic wallet title");
        Verify(Rejected(Sample("普通红包","专 属\u200b红 包")),"split designated type overrides an ordinary tag");
        Verify(Rejected(Sample("拼手气红包","定向红包"))&&Rejected(Sample("指定红包")),"all restricted recipient types excluded");
        Verify(Rejected(Row("[QQ红包] 给群成员的专属红包"))&&Rejected(Row("[专属红包]")),"skip designated preview before switching");
        Verify(Steps(opt,Sample("普通红包"),Modal("开","open-btn","","给小明的专属红包"))=="Card","late designated marker blocks Open");
        Verify(Steps(opt,Sample("普通红包","","专属祝福"),pop)=="Card Open","unrelated greeting is not a designated type");
        Verify(Rejected(Sample("专属红包","不是发给你的")),"ineligible personal packet");
        Verify(Rejected(Sample("QQ红包","红包已过期")),"expired");
        Verify(Rejected(Sample("QQ红包","已领取")),"already claimed");
        Verify(Rejected(Sample("QQ红包","请在手机QQ领取")),"mobile only");
        Verify(Rejected(Sample("语音红包")),"voice disabled");
        Verify(Rejected(Sample("QQ红包","请输入支付密码")),"payment on card");
        Verify(Rejected(Sample("QQ红包","","","text-element")),"chat spoof");
        Verify(Rejected(Sample("QQ红包","","","markdown-element")),"markdown spoof");
        Verify(Rejected(Row("我在讨论QQ红包")),"normal text in preview");
        Verify(Steps(opt,Row("QQ红包"),live,pop,success)=="Session Card Open Close","muted recent preview");
        Verify(Steps(opt,Row("[QQ红包]新年快乐",false))=="Session","bracketed preview");
        Verify(Steps(new Options{Follow=false},Row("QQ红包"))=="","no switch opt-out");
        Verify(Steps(new Options{SkipFirst=true},Row("QQ红包"),Row("QQ红包"))=="","initial preview skipped");
        Verify(Steps(new Options{SkipFirst=true},live,live)=="","initial cards skipped");
        Verify(Steps(new Options{ObserveOnly=true,Words=true},Row("QQ红包"),live,pop,success)=="","observe zero actions");
        Verify(Steps(opt,live,pop,pop,pop,success,live)=="Card Open Close","no duplicate submit");
        Verify(Steps(opt,pop,success)=="","ignore user-opened modal");
        Verify(Steps(opt,live,Modal("开","open-btn","安全验证"))=="Card","risk screen");
        Verify(Steps(opt,live,Modal("开","open-btn","输入验证码"))=="Card","verification screen");
        Verify(Steps(opt,live,Modal("开","open-btn","确认支付"))=="Card","payment screen");
        Verify(Steps(opt,live,Modal("付款","open-btn"))=="Card","ambiguous open class with payment text");
        Verify(Steps(opt,live,Modal("充值","open-btn"))=="Card","recharge action excluded");
        Verify(Steps(opt,live,Modal("开","open-btn","账号受限"))=="Card","account restrictions");
        Verify(Steps(opt,live,Modal("开","open-btn","手慢了，红包派完了"))=="Card Close","exhausted dialog");
        Verify(Steps(opt,live,Modal("开","open-btn","请在手机上领取"))=="Card Close","mobile only dialog");
        Verify(Steps(opt,live,Modal("","lucky-money__open-btn"))=="Card Open","icon-only button by class");
        Verify(Steps(opt,live,Modal("点击链接","test"))=="Card","unknown button");
        Verify(Steps(opt,live,Modal("查看详情","open-btn"))=="Card","conflicting button label rejected");
        var misleading=Modal("","open-btn");
        misleading.Root.Kids.Single(n=>n.Has("open-btn")).Add(N("","进入活动",false,"Text"));
        Verify(Steps(opt,live,SurfaceOf(misleading.Root))=="Card","nested non-claim label rejected");
        Verify(Steps(opt,live,Modal("开","pay-button"))=="Card","misleading pay button");
        var other=Modal("开");other.H=(IntPtr)98654;
        Verify(Steps(opt,live,other)=="Card","foreign window");
        var clash=Modal("开");clash.Root.Add(N("open-btn","开",true));clash=SurfaceOf(clash.Root);
        Verify(Steps(opt,live,clash)=="Card","ambiguous actions");
        Verify(Steps(opt,Sample("口令红包"))=="","no text by default");
        var words=new Options{Words=true};
        var sc=Sample("口令红包","","心想事成");var scpop=Modal("发送口令","word-btn","","口令：心想事成");
        Verify(Steps(words,sc,scpop)=="Card Word","isolated word control");
        Verify(Steps(words,sc,Modal("发送","send"))=="Card","generic Send excluded");
        Verify(Steps(words,sc,Modal("发送口令","word-btn","请在手机上查看"))=="Card Close","mobile word excluded");
        Verify(Steps(words,Sample("口令红包","","https://test.invalid"),Modal("发送口令","word-btn"))=="Card","URL excluded");
        Verify(!Rules.SafePhrase("验证码123456")&&!Rules.SafePhrase("a\r\nb")&&!Rules.SafePhrase("@所有人"),"sensitive input");
        Verify(Steps(opt,Sample("画图红包"),Sample("接龙红包"))=="","no puzzle messages by default");
        var gp=Modal("提交画作","answer-btn","","题目：星星");
        gp.Root.Add(N("draw-canvas"));gp=SurfaceOf(gp.Root);
        Verify(Steps(new Options{Play=true},Sample("画图红包"),gp)=="Card Drawing","drawing gated by canvas and subject");
        var chain=Modal("发送接龙","answer-btn","","接龙：万众一心");chain.Root.Add(N("idiom-input","",false,"Edit")).CanSet=true;chain=SurfaceOf(chain.Root);
        Verify(Steps(new Options{Play=true},Sample("接龙红包"),chain)=="Card Chain","chain gated by input and known word");
        Verify(Steps(new Options{Play=true},Sample("接龙红包"),Modal("发送接龙","answer-btn","","接龙：万众一心"))=="Card","no chain answer in chat box");
        Verify(Sketch.Subjects.All(t=>Sketch.Lines(t).All(line=>line.Length>=2&&line.All(p=>p.X>0&&p.Y>0&&p.Y<100&&p.X<100))),"drawing endpoints within canvas");
        Verify(Steps(new Options{Stopped=()=>true},live,pop)=="","stopped before operation");
        var mocked=new Fake();var flow2=new Flow(opt,mocked,s=>{});
        flow2.Frame(new List<Surface>{live},12);flow2.Frame(new List<Surface>{Modal("","", "你领取了 2.00 元")},500);
        Verify(flow2.T.Confirmed==1,"receipt counter");
        var fake=Modal("开","open-btn","已存入QQ钱包");
        Verify(!Rules.Dialog(fake,Kind.Luck).Claimed,"greeting not a receipt");
        Verify(!Rules.Dialog(Modal("","","查看领取详情"),Kind.Luck).Claimed,"details not proof of payment");
        var changed=Sample();
        var row1=changed.Root.Add(N("recent-contact-item recent-contact-item--selected","",true));
        row1.Add(N("","模拟会话甲",false,"Text"));changed=SurfaceOf(changed.Root);
        var pop2=Modal("开");var row2=pop2.Root.Add(N("recent-contact-item recent-contact-item--selected","",true));
        row2.Add(N("","模拟会话乙",false,"Text"));pop2=SurfaceOf(pop2.Root);
        Verify(Steps(opt,changed,pop2)=="Card","conversation changed before open");
        var pause=new Options();var holdActions=new Fake();var held=new Flow(pause,holdActions,z=>{});
        held.Frame(new List<Surface>{live},20);pause.Stopped=()=>true;held.Frame(new List<Surface>{pop},400);
        Verify(holdActions.Trace.Trim()=="Card","stop between open and claim");
        var wakeActions=new Fake();var wake=new Flow(new Options(),wakeActions,z=>{});
        wake.Frame(new List<Surface>{Row("QQ红包")},1);
        wake.Frame(new List<Surface>{Row("其他内容")},3000);
        wake.Frame(new List<Surface>{Row("QQ红包")},3700);
        Verify(wakeActions.Trace.Trim()=="Session Session","identical preview after intervening messages");
        var overflow=Sample();overflow.Root.Kids.Add(live.Root);
        Verify(Steps(opt,overflow,pop,success,overflow)=="Card Open Close","dedupe visible duplicate card IDs");
        Verify(Rules.Previews(Row("QQ红包")).Single().Muted,"muted badge");
        Verify(!Rules.Previews(Row("QQ红包",false)).Single().Muted,"unmuted badge");
        Verify(Steps(new Options{Words=true},Sample("口令红包","","请立即付款"),scpop)=="","payment prompt in title");
        var silent=new Options{Quiet=true};
        Verify(Steps(silent,Row("QQ红包"),live,pop)=="","tray mode cannot act on visible windows");
        Verify(Steps(new Options(),Tray(Row("QQ红包")),Tray(Sample()))=="","window mode cannot act on hidden windows");
        Verify(Steps(silent,Tray(Row("QQ红包")),Tray(Sample("普通红包")),Tray(Modal("开")),Tray(Modal("","","已存入你的QQ钱包")))=="Session Card Open Close","muted row to receipt entirely hidden");
        Verify(Steps(silent,Tray(Row("[21条][QQ红包]"),true))=="Session","offscreen but realized muted preview");
        Verify(Steps(silent,Tray(Row("[语音红包]")),Tray(Sample("语音红包")))=="","skip voice before switching");
        Verify(Steps(silent,Tray(Row("[口令红包]")),Tray(Sample("口令红包")))=="","no hidden word action by default");
        Verify(Steps(new Options{Quiet=true,Words=true},Tray(Sample("口令红包","","心想事成")),Tray(Modal("发送口令","word-btn","","口令：心想事成")))=="Card Word","one-click word only when enabled");
        var withEdit=Modal("发送口令","word-btn","","口令：心想事成");
        withEdit.Root.Add(N("passphrase","",false,"Edit")).CanSet=true;
        Verify(Steps(new Options{Quiet=true,Words=true},Tray(Sample("口令红包","","心想事成")),Tray(SurfaceOf(withEdit.Root)))=="Card","never fill text in quiet mode");
        Verify(Steps(new Options{Quiet=true,Play=true},Tray(Row("画图红包")),Tray(Sample("画图红包")),Tray(Sample("接龙红包")))=="","no mouse or puzzle input in quiet mode");
        Verify(Steps(new Options{Quiet=true,ObserveOnly=true},Tray(Row("QQ红包"),true),Tray(Sample()),Tray(Modal("开")))=="","quiet observation is read-only");
        Verify(Steps(silent,Tray(Sample()),Modal("开"),Tray(Modal("开")))=="Card","reopening cancels modal action, no automatic resubmit");
        Verify(Steps(silent,Tray(Sample()),Tray(Modal("开","open-btn","确认付款")))=="Card","tray payment canceled");
        Verify(Steps(silent,Tray(Sample()),Tray(Modal("开","open-btn","人脸识别")))=="Card","tray verification canceled");
        Verify(Steps(silent,Tray(Row("[QQ红包]"),true),Tray(Row("[QQ红包]"),true))=="Session","dedupe hidden previews");
        var unavailable=Tray(Row("QQ红包"),true);unavailable.Rows.Single().Clickable=false;
        Verify(!Rules.Previews(unavailable).Any(),"offscreen disabled row rejected");
        var noId=Tray(Row("QQ红包"),true);noId.Rows.Single().Runtime="";
        Verify(!Rules.Previews(noId).Any(),"offscreen row requires ID");
        var badCard=Tray(Sample());var offCard=Rules.Cards(badCard).Single().Box;offCard.Live=false;offCard.Offscreen=true;
        Verify(!badCard.Available(offCard)&&Steps(silent,badCard)=="","offscreen card excluded");
        var dup=Row("QQ红包");dup.Root.Add(Row("[QQ红包]").Root);
        Verify(Steps(silent,Tray(SurfaceOf(dup.Root)))=="","duplicate conversation names excluded");
        var track=new Flow(new Options{Quiet=true,ObserveOnly=true},new Fake(),s=>{});
        track.Frame(new List<Surface>{Tray(Row("内容甲"),true)},20);
        track.Frame(new List<Surface>{Tray(Row("内容乙"),true)},390);
        Verify(track.T.Muted==1&&track.T.Buffered==1&&track.T.Rows==1&&track.T.Updates==1&&track.T.MutedUpdates==1,"count buffered muted changes");
        track.Frame(new List<Surface>(),850);
        track.Frame(new List<Surface>{Tray(Row("内容丙"),true)},1500);
        Verify(track.T.Updates==1,"no artificial changes over pause");
        var pendingActions=new Fake();var cancel=new Flow(silent,pendingActions,z=>{});
        cancel.Frame(new List<Surface>{Tray(Row("QQ红包"))},1);cancel.Frame(new List<Surface>(),80);
        Verify(!cancel.Occupied&&cancel.T.Windows==0&&cancel.T.Status.Contains("暂停"),"losing tray immediately cancels conversation wait");
        Verify(Steps(new Options{Quiet=true,SkipFirst=true},Tray(Row("QQ红包"),true),Tray(Row("QQ红包"),true))=="","skip old hidden previews");
        var credited=Rules.Dialog(Credit(),Kind.Common);
        Verify(credited.Claimed&&!credited.Mobile&&!credited.Blocked&&credited.Open==null,"native mobile wallet credit plus separate details button");
        Verify(!Rules.IsMobile("已存入手机QQ钱包余额 查看领取详情"),"wallet and details are not a mobile instruction");
        Verify(Rules.Dialog(Credit("已存入 手机 QQ 钱包 余额"),Kind.Common).Claimed,"spaced mobile wallet text");
        Verify(Rules.Dialog(Credit("已转入你的手机QQ钱包"),Kind.Common).Claimed,"wallet variant");
        var actualMobile=Rules.Dialog(Credit("请在手机QQ上领取"),Kind.Common);
        Verify(actualMobile.Mobile&&!actualMobile.Claimed,"real phone-only instruction is still detected");
        var guarded=Rules.Dialog(Credit("已存入手机QQ钱包余额 请进行身份验证"),Kind.Common);
        Verify(guarded.Blocked&&!guarded.Claimed,"payment checks override credit words");
        Verify(!Rules.Dialog(Modal("开","open-btn","已存入手机QQ钱包余额"),Kind.Common).Claimed,"greeting with live button cannot report credit");
        var phoneOnly=Rules.Dialog(Credit("已存入手机QQ钱包余额 请使用手机QQ领取"),Kind.Common);
        Verify(phoneOnly.Mobile&&!phoneOnly.Claimed,"independent mobile instruction overrides wallet phrase");
        var record=new Fake();var messages=new List<string>();var receipt=new Flow(silent,record,s=>messages.Add(s));
        var proof=Tray(Credit());var nextCard=Tray(Sample("普通红包","","下一条"));
        receipt.Frame(new List<Surface>{Tray(Sample("普通红包"))},10);
        receipt.Frame(new List<Surface>{proof},160);
        Verify(receipt.T.Confirmed==1&&receipt.T.Skipped==0&&record.Trace.Trim()=="Card Close","credit directly on card action without claim click");
        receipt.Frame(new List<Surface>{proof},275);
        Verify(receipt.T.Confirmed==1&&record.Trace.Trim()=="Card Close","no repeat during close animation");
        receipt.Frame(new List<Surface>{proof},710);
        Verify(receipt.T.Confirmed==1&&record.Trace.Trim()=="Card Close Close","same result retry close only");
        receipt.Frame(new List<Surface>{nextCard},925);receipt.Frame(new List<Surface>{nextCard},1125);
        Verify(receipt.T.Confirmed==1&&record.Trace.Trim()=="Card Close Close Card","resume after verified popup dismissal");
        Verify(!messages.Any(m=>m.Contains("0.01")||m.Contains("测试人")||m.Contains("新年快乐")),"receipt details not copied into logs");
        var failed=new Fake{RejectClose=true};var results=new Flow(silent,failed,s=>{});
        results.Frame(new List<Surface>{Tray(Sample())},10);
        foreach(int when in new[]{140,450,770,1140,1420,1810})results.Frame(new List<Surface>{proof},when);
        Verify(failed.Trace.Trim()=="Card Close Close Close"&&results.T.Confirmed==1&&!results.Occupied,"failed close bounded to three attempts");
        var replaced=Tray(Credit());replaced.Elements.First(Rules.IsClose).Runtime="different-popup";
        Verify(Steps(silent,Tray(Sample()),proof,replaced,replaced)=="Card Close","never dismiss another popup");
        Verify(Steps(silent,Tray(Sample()),proof,Tray(Modal("开","open-btn","安全验证")),proof)=="Card Close","no receipt retry after risk screen");
        Verify(Steps(silent,Tray(Sample()),proof,Modal("开"),proof)=="Card Close","stop receipt cleanup when QQ reopens");
        Verify(Steps(silent,proof,proof)=="","preexisting receipt remains untouched");
        DeferredResult(silent);
        Console.WriteLine("PASS {0} checks; {1} sketch names",count,Sketch.Subjects.Count());return 0;
        }catch(Exception ex){Console.WriteLine(ex.Message);return 1;}
    }
}
}

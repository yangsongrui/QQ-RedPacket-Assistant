// Pure policy + state-machine tests. Handles are made up and are never passed to Win32.
// This suite does not test OS-level focus. For that, use the isolated foreground fixture.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
namespace QQNative {
internal static class ProtectionTests {
    const int MainId=701,Detached=702,Other=703,Foreign=800;
    const string ActiveTitle="合成聊天甲", TargetTitle="合成群乙", Draft="草稿及选区标记";
    static int checks,failures;
    static void Check(bool yes,string label) {
        checks++;if(!yes)failures++;
        Console.WriteLine((yes?"PASS ":"FAIL ")+label);
    }
    static Node N(string css,string text="",string role="Group",bool action=false) {
        return new Node(css,text,role,action) {Runtime="mock."+css+"."+text};
    }
    static Node Text(string value){return N("",value,"Text");}
    static Node Row(string who,string preview,bool selected=false) {
        var row=N("recent-contact-item"+(selected?" recent-contact-item--selected":""),"","Group",true);
        row.Add(Text(who));row.Add(Text("12:30"));row.Add(Text(preview));row.Add(N("q-svg-icon no-disturb-icon"));
        return row;
    }
    static Surface Page(int id=Detached,string state="card",string title=TargetTitle,string editor="empty",
                        bool main=false,bool tray=false,string preview=null,string extra="") {
        var root=N("acrylic q-theme-tokens-dark");
        root.R=new Rectangle(0,0,1040,680);
        root.Add(N("draggable-view__container window-title-bar"));
        if(main){
            root.Add(N("sidebar-nav"));
            var list=root.Add(N("recent-contact-list"));
            list.Add(Row(title,"一般内容",true));
            if(preview!=null)list.Add(Row(preview,"[QQ红包]"));
        }
        if(extra=="same-row")root.All().First(n=>n.Has("recent-contact-list")).Add(Row(preview,"[QQ红包]"));
        if(extra!="no-title")root.Add(N("chat-header__contact-name",title,"Button",true));
        if(extra=="double-title")root.Add(N("chat-header__contact-name","别的会话","Button",true));
        if(extra=="search")root.Add(N("search-base-panel record-panel"));
        if(extra=="sidebar")root.Add(N("sidebar-nav"));
        if(extra=="list")root.Add(N("recent-contact-list"));
        var body=root.Add(N(extra=="no-area"?"search-results":"chat-msg-area"));
        var msg=body.Add(N("message"));
        if(state=="card"||state=="word"||state=="voice"||state=="draw"||state=="chain"||state=="ended") {
            var box=msg.Add(N("wallet-message message-container message-container--others"));
            string label=state=="word"?"口令红包":state=="voice"?"语音红包":state=="draw"?"画图红包":state=="chain"?"接龙红包":"普通红包";
            var card=box.Add(N("lucky-money__bg lucky-money__single-lines",label,"Group",true));
            card.Add(Text(label));card.Add(Text("合成祝词"));
            if(state=="ended")card.Add(Text("已领取"));
        } else if(state=="plain")msg.Add(Text("[QQ红包]"));
        if(extra!="no-bar")root.Add(N("chat-func-bar","","ToolBar"));
        if(editor!="none"){
            var area=root.Add(N("chat-input-area"));
            var edit=area.Add(N("ProseMirror ExEditor-qq-msg-editor"+(editor=="class-only"?"":" is-empty")+(editor=="ime"?" is-composing":""),"","Edit"));
            if(editor=="focused"||editor=="selection")edit.Focus=true;
            if(editor=="text"||editor=="selection")edit.Add(Text(Draft));
            if(editor=="selection")edit.Add(N("selected-range","2..6","Text"));
            if(editor=="image")edit.Add(N("image-element","","Image"));
            if(editor=="attachment")edit.Add(N("file-attachment","","Image"));
        }
        if(state=="open"||state=="receipt"||state=="challenge"||state=="word-popup") {
            var dlg=root.Add(N("lucky-money"));
            dlg.Add(N("q-icon lucky-money-close-icon","","Group",true));
            if(state=="receipt"){
                dlg.Add(Text("¥"));dlg.Add(Text("0.01"));dlg.Add(Text("已存入手机QQ钱包余额"));
                dlg.Add(N("detail","","Button",true)).Add(Text("查看领取详情"));
            }else if(state=="word-popup"){
                dlg.Add(Text("口令：合成祝词"));dlg.Add(N("word-btn","发送口令","Button",true));
            }else{
                if(state=="challenge")dlg.Add(Text("安全验证"));
                dlg.Add(N("lucky-money__open-btn","开","Button",true));
            }
        }
        return new Surface(root){H=(IntPtr)id,Pid=8901,Tray=tray};
    }
    sealed class Recorder:IActions,IDispatchState {
        internal Operation Fail=Operation.None;
        internal bool delivered;
        public bool Dispatched {get;private set;}
        internal readonly List<string> attempts=new List<string>();
        internal bool invalid;
        internal string Trace {get{return String.Join(" ",attempts);}}
        public bool Run(Operation op,Surface page,Node n,Card card,Popup dlg,string answer) {
            attempts.Add(page.H.ToInt32()+"."+op);
            bool good=DesktopActions.Valid(op,page,n,card,dlg,answer);
            if(!good)invalid=true;
            Dispatched=good;
            if(op==Fail){Dispatched=delivered;Fail=Operation.None;return false;}
            return good;
        }
    }
    sealed class Session {
        internal readonly ChatGuard guard=new ChatGuard();
        internal readonly Recorder io=new Recorder();
        internal readonly List<string> log=new List<string>();
        internal readonly Options settings;
        internal readonly Flow flow;
        internal Session(bool observe=false,bool skip=false){
            settings=new Options {Quiet=true,Protect=true,Words=true,Play=true,ObserveOnly=observe,SkipFirst=skip};
            flow=new Flow(settings,io,s=>log.Add(s));
        }
        internal List<Surface> Tick(int now,int front,int pointed,params Surface[] pages){
            var selected=guard.Select(pages.ToList(),(IntPtr)front,front!=Foreign,(IntPtr)pointed,now);
            flow.Frame(selected,now);
            return selected;
        }
        internal void Act(string trace,string tag){
            Check(!io.invalid&&io.Trace==trace,tag+(io.Trace==trace?"":" [got "+io.Trace+"]"));
        }
    }
    static Surface Foreground(){return Page(MainId,"card",ActiveTitle,"selection",true,false,TargetTitle);}
    static string Snapshot(Surface page){
        return String.Join("|",page.Elements.Select(n=>n.Runtime+":"+n.Text+":"+n.Focus+":"+n.Css+":"+n.Kids.Count));
    }
    static void Never(Surface target,string test){
        var run=new Session();var primary=Foreground();
        run.Tick(0,MainId,0,primary,target);
        run.Tick(1600,MainId,0,primary,target);
        run.Tick(3900,MainId,0,primary,target);
        run.Act("",test);
    }
    static Session Pending(){
        var s=new Session();
        s.Tick(0,MainId,0,Foreground(),Page());
        s.Tick(1600,MainId,0,Foreground(),Page());
        return s;
    }
    static void Routing(){
        var a=Foreground();string snap=Snapshot(a);
        var test=new Session();
        test.Tick(0,MainId,0,a,Page());
        test.Tick(750,MainId,0,a,Page());
        test.Act("","A newly seen secondary window cannot be targeted immediately");
        test.Tick(1600,MainId,0,a,Page());
        test.Tick(1900,MainId,0,a,Page(state:"open"));
        test.Tick(2160,MainId,0,a,Page(state:"receipt"));
        test.Tick(2490,MainId,0,a,Page(state:"ended"));
        test.Act("702.Card 702.Open 702.Close","Only the separate chat may be targeted while typing");
        Check(test.flow.T.Confirmed==1&&!test.flow.Occupied,"Receipt counted once after closing the same result");
        Check(Snapshot(a)==snap,"Simulated active draft, selection marker and focus remain unchanged");
        Check(!test.log.Any(l=>l.Contains(Draft)||l.Contains(ActiveTitle)||l.Contains(TargetTitle)||l.Contains("合成祝词")),"No conversation, draft or sender text in logs");
        var observe=new Session(true);
        observe.Tick(0,MainId,0,a,Page());observe.Tick(1600,MainId,0,a,Page());
        observe.Tick(1960,MainId,0,a,Page(state:"open"));observe.Act("","Observation mode does not act");
        var skip=new Session(skip:true);
        skip.Tick(0,MainId,0,a,Page());skip.Tick(1600,MainId,0,a,Page());
        skip.Tick(1960,MainId,0,a,Page());skip.Act("","Ignore initially loaded cards when requested");
        var main=new Session();
        foreach(int t in new[]{0,1650,3800})main.Tick(t,Foreign,0,Page(MainId,"card",ActiveTitle,"empty",true,false,TargetTitle));
        main.Act("","Visible main window is protected even when another app is active");
        var solo=new Session();
        foreach(int t in new[]{0,1650,3800})solo.Tick(t,Detached,0,Page());
        solo.Act("","Active standalone chat stays protected");
        var zero=new Session();
        foreach(int t in new[]{0,1650,3800})zero.Tick(t,0,0,Page());
        zero.Act("","Unknown foreground cannot authorize actions");
        var unknown=new Session();
        foreach(int t in new[]{0,1650,3800})unknown.Tick(t,Other,0,Page());
        unknown.Act("","An unidentified QQ foreground window does not grant access");
        var hover=new Session();
        foreach(int t in new[]{0,1600,2000})hover.Tick(t,MainId,Detached,a,Page());
        hover.Tick(2290,MainId,0,a,Page());
        hover.Act("","Hover and immediate exit both protect the target");
        hover.Tick(4200,MainId,0,a,Page());hover.Act("702.Card","Eligible again after the pointer has moved away");
        var swap=new Session();
        swap.Tick(0,Detached,0,a,Page());swap.Tick(1800,Detached,0,a,Page());swap.Tick(1990,MainId,0,a,Page());
        swap.Act("","No action during immediate focus handoff");
        swap.Tick(3650,MainId,0,a,Page());swap.Act("702.Card","Re-eligible after the focus grace period");
    }
    static void EditorAndWindow(){
        foreach(string edit in new[]{"focused","selection","class-only","text","image","attachment","ime","none"})
            Never(Page(editor:edit),"Protect background editor: "+edit);
        foreach(string flag in new[]{"search","sidebar","list","no-area","no-title","no-bar","double-title"})
            Never(Page(extra:flag),"Reject ambiguous window: "+flag);
        Never(Page(title:""),"Reject blank title");
        Never(Page(title:ActiveTitle),"Active and background title collision");
        Never(Page(tray:true),"Hidden non-main chat cannot masquerade as a tray main window");
        foreach(string state in new[]{"plain","ended","word","draw","chain","voice","receipt","open","word-popup","challenge"})
            Never(Page(state:state),"No protected action on "+state);
    }
    static void MidFlow(){
        var a=Foreground();
        var focus=Pending();focus.Tick(1910,Detached,0,a,Page(state:"open"));
        focus.Tick(3500,MainId,0,a,Page(state:"open"));focus.Tick(5200,MainId,0,a,Page(state:"open"));
        focus.Act("702.Card","Taking over the target cancels pending claim permanently");
        Check(!focus.flow.Occupied,"No pending operation remains after foreground takeover");
        var other=Pending();other.Tick(1930,MainId,0,a,Page(state:"open",title:"换了会话"));
        other.Tick(3580,MainId,0,a,Page(state:"open",title:"换了会话"));
        other.Act("702.Card","Same HWND with a different title cannot inherit a pending claim");
        var moved=Pending();moved.Tick(1910,MainId,Detached,a,Page(state:"open"));
        moved.Act("702.Card","Hover while waiting for a popup cancels the claim");
        var draft=Pending();draft.Tick(1910,MainId,0,a,Page(state:"open",editor:"text"));
        draft.Act("702.Card","New draft cancels a pending claim");
        var words=Pending();words.Tick(1910,MainId,0,a,Page(state:"word-popup"));
        words.Act("702.Card","No word is sent even if a normal card changes into a word popup");
        var stop=Pending();stop.settings.Stopped=()=>true;stop.Tick(1910,MainId,0,a,Page(state:"open"));
        stop.Act("702.Card","A stop request blocks the next action");
        var challenge=Pending();challenge.Tick(1910,MainId,0,a,Page(state:"challenge"));
        challenge.Act("702.Card","No action on account verification");
        var close=Pending();close.Tick(1910,MainId,0,a,Page(state:"receipt"));
        close.Tick(2500,Detached,0,a,Page(state:"receipt"));close.Tick(4300,MainId,0,a,Page(state:"receipt"));
        close.Act("702.Card 702.Close","No close retry after the user takes over the target");
        var missing=Pending();missing.Tick(1910,MainId,0,a);missing.Tick(3600,MainId,0,a,Page(state:"open"));
        missing.Act("702.Card","A window disappearing mid-flow invalidates its popup");
    }
    static void Tray(){
        var standalone=Page(Detached,"plain",ActiveTitle,"selection");
        var sameTitle=new Session();
        foreach(int t in new[]{0,1550,3200})sameTitle.Tick(t,Detached,0,standalone,Page(MainId,"plain","托盘闲置","empty",true,true,ActiveTitle));
        sameTitle.Act("","Tray preview for an active separate chat never switches");
        var duplicate=new Session();
        foreach(int t in new[]{0,1550,3200})duplicate.Tick(t,Foreign,0,Page(MainId,"plain","托盘闲置","empty",true,true,TargetTitle,"same-row"));
        duplicate.Act("","Duplicate conversation names never trigger a switch");
        var trayWord=new Session();
        trayWord.Tick(0,Foreign,0,Page(MainId,"word",TargetTitle,"empty",true,true));
        trayWord.Tick(1520,Foreign,0,Page(MainId,"word",TargetTitle,"empty",true,true));
        trayWord.Tick(1780,Foreign,0,Page(MainId,"word-popup",TargetTitle,"empty",true,true));
        trayWord.Act("701.Card 701.Word","Prior one-click word opt-in remains available for ordinary tray operation");
        var hiddenDraft=new Session();
        foreach(int t in new[]{0,1550,3200})hiddenDraft.Tick(t,Foreign,0,Page(MainId,"plain","托盘闲置","text",true,true,TargetTitle));
        hiddenDraft.Act("","A hidden main chat with a draft is never switched");
    }
    static void Boundaries(){
        var a=Foreground();
        Never(Page(title:ActiveTitle+" （123人）"),"A group member-count suffix does not bypass the active-title exclusion");
        Never(Page(title:"合成\u200b聊天 甲"),"Invisible spaces in the active chat title are not a distinct session");
        var two=new Session();
        foreach(int t in new[]{0,1540,3150})
            two.Tick(t,MainId,0,a,Page(),Page(Other,title:TargetTitle+" (9)"));
        two.Act("","Do not act on ambiguous matching secondary chat windows");
        var badPoint=new Session();
        foreach(int t in new[]{0,1540,3150})badPoint.Tick(t,MainId,-1,a,Page());
        badPoint.Act("","An unavailable pointer sample cannot permit a secondary action");
        var reused=new Session();
        var moved=Page();moved.Pid=8902;
        reused.Tick(0,MainId,0,a,Page());reused.Tick(1600,MainId,0,a,moved);
        reused.Act("","A window handle reused by a new process must start its own grace period");
        var guard=new ChatGuard();
        var visible=new List<Surface>{a,Page()};
        guard.Select(visible,(IntPtr)MainId,true,IntPtr.Zero,0);
        var allowed=guard.Select(visible,(IntPtr)MainId,true,IntPtr.Zero,1550);
        Check(allowed.Count==1&&allowed[0].H==(IntPtr)Detached&&a.Permit==null,"The visible main window never receives a permit");
        if(allowed.Count==1){
            var permit=allowed[0].Permit;
            Check(permit!=null&&permit.CanRoute(Operation.Card)&&permit.CanRoute(Operation.Open)&&permit.CanRoute(Operation.Close),
                   "A separate window may act only on the card and matching dialog");
            Check(permit!=null&&!permit.CanRoute(Operation.Session)&&!permit.CanRoute(Operation.Word)&&
                  !permit.CanRoute(Operation.Drawing)&&!permit.CanRoute(Operation.Chain)&&!permit.CanRoute(Operation.None),
                  "No navigation or outbound operation may be routed into a separate chat");
        }
        var missing=new Session();
        missing.flow.Frame(new List<Surface>{Page(tray:true,main:true),Page()},2400);
        missing.Act("","No fallback for a frame missing its chat guard permits");
        var sender=new Session();
        var active=Page(Detached,"plain",ActiveTitle,"selection");
        foreach(int t in new[]{0,1550,3200})
            sender.Tick(t,Detached,0,active,Page(MainId,"word",TargetTitle,"empty",true,true));
        sender.Act("","No word operation through hidden QQ while chatting in a separate window");
        var normal=new Session();
        normal.Tick(0,Detached,0,active,Page(MainId,"plain","空闲会话","empty",true,true,TargetTitle));
        normal.Tick(1540,Detached,0,active,Page(MainId,"card",TargetTitle,"empty",true,true));
        normal.Tick(1760,Detached,0,active,Page(MainId,"open",TargetTitle,"empty",true,true));
        normal.Tick(1930,Detached,0,active,Page(MainId,"receipt",TargetTitle,"empty",true,true));
        normal.Tick(2160,Detached,0,active,Page(MainId,"ended",TargetTitle,"empty",true,true));
        normal.Act("701.Session 701.Card 701.Open 701.Close","A different muted conversation can be handled through the hidden main window");
        Check(normal.flow.T.Confirmed==1,"No duplicate receipt while a different separate chat is active");
        var same=new Session();
        foreach(int t in new[]{0,1550,3200})same.Tick(t,Detached,0,active,Page(MainId,"card",ActiveTitle,"empty",true,true));
        same.Act("","The tray chat cannot act on the currently active conversation");
        var guardedRow=new Session();
        foreach(int t in new[]{0,1550,3200})guardedRow.Tick(t,Detached,0,active,
            Page(MainId,"plain","托盘闲置","empty",true,true,ActiveTitle+"（9人）"));
        guardedRow.Act("","A normalized title match also protects tray previews");
    }
    static void ReuseAndHandoff(){
        var active=Page(Detached,"plain",ActiveTitle,"selection");
        var saved=Page(MainId,"card",TargetTitle,"empty",true,true);
        var ordinary=new Session();
        ordinary.Tick(0,Detached,0,active,saved);
        ordinary.Tick(270,Foreign,0,Page(MainId,"word-popup",TargetTitle,"empty",true,true));
        ordinary.Act("701.Card","A foreground change cannot expand the permission of an in-flight action");
        var repeated=new Session();
        var old=Page(MainId,"card",TargetTitle,"empty",true,true);
        repeated.Tick(0,Detached,0,active,old);
        repeated.Tick(200,Foreign,0,old);
        repeated.Tick(390,Foreign,0,Page(MainId,"word-popup",TargetTitle,"empty",true,true));
        repeated.Act("701.Card","Reselecting the identical Surface cannot elevate an existing no-send restriction");
        var dropped=new Session();
        var reused=Page();
        dropped.Tick(0,MainId,0,Foreground(),reused);
        dropped.Tick(1500,MainId,0,Foreground(),reused);
        dropped.Tick(1610,Detached,0,Foreground(),reused);
        dropped.Tick(1810,MainId,0,Foreground(),Page(state:"open"));
        dropped.Tick(3520,MainId,0,Foreground(),Page(state:"open"));
        dropped.Act("702.Card","A reused surface loses its pending action when it moves to the foreground");
        var search=new Session();
        foreach(int t in new[]{0,1420,2910})search.Tick(t,Foreign,0,Page(MainId,"card",TargetTitle,"empty",true,true,null,"search"));
        search.Act("","A hidden search mock with a contact list is not a tray chat");
        var blank=new Session();
        foreach(int t in new[]{0,1420,2910})blank.Tick(t,Detached,0,active,Page(MainId,"card",ActiveTitle,"empty",true,true,null,"no-title"));
        blank.Act("","An absent header must not allow the hidden selected chat to duplicate the active one");
        var document=new Session();
        var page=Page();page.Root.Role="Document";page.Root.Focus=true;
        document.Tick(0,MainId,0,Foreground(),page);document.Tick(1600,MainId,0,Foreground(),page);
        document.Act("702.Card","A spurious document-level focus flag is not an editor focus");
        var editing=new Session();
        var focused=Page(editor:"focused");focused.Root.Role="Document";focused.Root.Focus=true;
        editing.Tick(0,MainId,0,Foreground(),focused);editing.Tick(1600,MainId,0,Foreground(),focused);
        editing.Act("","Document focus never neutralizes real editor focus");
        var popup=Page(state:"open");
        popup.Elements.Single(n=>n.Has("lucky-money__open-btn")).Focus=true;
        document.Tick(1930,MainId,0,Foreground(),popup);
        document.Act("702.Card 702.Open","Focus reported on the wallet button is not draft input");
    }
    static void PermissionSnapshots(){
        var guard=new ChatGuard();
        var active=Page(Detached,"plain",ActiveTitle,"selection");
        var hidden=Page(MainId,"card",TargetTitle,"empty",true,true);
        var busy=guard.Select(new List<Surface>{active,hidden},active.H,true,IntPtr.Zero,0).Single();
        var free=guard.Select(new List<Surface>{hidden},(IntPtr)Foreign,false,IntPtr.Zero,240).Single();
        Check(!Object.ReferenceEquals(busy,free)&&hidden.Permit==null&&busy.NoSend&&!free.NoSend,
              "Rescanning raw input never rewrites the previous permit");
        var later=guard.Select(new List<Surface>{active,free},active.H,true,IntPtr.Zero,460).Single();
        Check(!Object.ReferenceEquals(later,free)&&!free.NoSend&&later.NoSend,
              "Reusing an already permitted surface makes a separate restricted snapshot");
        var startOutside=new Session();
        startOutside.Tick(0,Foreign,0,hidden);
        startOutside.Tick(240,Detached,0,active,Page(MainId,"word-popup",TargetTitle,"empty",true,true));
        startOutside.Act("701.Card","Returning to QQ before a word prompt disables sending");
        var receipt=Page(MainId,"receipt",TargetTitle,"empty",true,true);
        var cleanup=new Session();
        cleanup.Tick(0,Foreign,0,hidden);
        cleanup.Tick(210,Foreign,0,receipt);
        cleanup.Tick(730,Detached,0,active,receipt);
        cleanup.Tick(995,Detached,0,active,Page(MainId,"ended",TargetTitle,"empty",true,true));
        cleanup.Act("701.Card 701.Close 701.Close","When foreground changes only the exact same background receipt can be dismissed again");
        Check(!cleanup.flow.Occupied&&cleanup.flow.T.Confirmed==1,
              "Changing foreground during close cannot duplicate a wallet credit");
        var changed=Page(MainId,"receipt",TargetTitle,"empty",true,true);
        changed.Elements.Single(Rules.IsClose).Runtime="new-native-close";
        var replaced=new Session();
        replaced.Tick(0,Foreign,0,hidden);
        replaced.Tick(210,Foreign,0,receipt);
        replaced.Tick(730,Detached,0,active,changed);
        replaced.Act("701.Card 701.Close","Foreground handoff cannot close a new receipt with identical text");
        var collision=new Session();
        collision.Tick(0,Foreign,0,hidden);
        collision.Tick(210,Foreign,0,receipt);
        collision.Tick(730,Detached,0,Page(Detached,"plain",TargetTitle,"selection"),receipt);
        collision.Tick(1300,Foreign,0,receipt);
        collision.Act("701.Card 701.Close","Switching to the result's own chat cancels the retry even after focus leaves");
        var chatBetween=new Session();
        chatBetween.Tick(0,Foreign,0,hidden);
        chatBetween.Tick(120,Detached,0,active,Page(MainId,"plain",TargetTitle,"empty",true,true));
        chatBetween.Tick(275,Foreign,0,Page(MainId,"word-popup",TargetTitle,"empty",true,true));
        chatBetween.Act("701.Card","Even a temporary foreground QQ session blocks later phrase submission for this card");
        var changeHeader=new Session();
        changeHeader.Tick(0,Foreign,0,hidden);
        var renamed=Page(MainId,"open","新会话","empty",true,true);
        foreach(var n in renamed.Rows)n.Classes.Remove("recent-contact-item--selected");
        changeHeader.Tick(180,Foreign,0,renamed);
        changeHeader.Act("701.Card","A changed chat header blocks a claim even when no selected row can be read");
        var onlyPrimary=new Session();var chat=Foreground();
        onlyPrimary.Tick(0,MainId,0,chat);
        onlyPrimary.Tick(1500,MainId,0,chat);
        onlyPrimary.Tick(2900,Foreign,0,chat);
        onlyPrimary.Act("","Single visible main window is always protected, even after switching to another application");
        Check(onlyPrimary.guard.Deferred==1&&onlyPrimary.guard.ProtectedCount==1,"Count the preview without switching a protected main conversation");
    }
    static Session Fast(bool dry=false,bool skip=false){
        var s=new Session(dry,skip);
        s.guard.Priority=s.settings.Priority=true;
        return s;
    }
    static Surface Source(string state="plain",string editor="selection",string extra="",bool tray=false){
        return Page(MainId,state,ActiveTitle,editor,true,tray,TargetTitle,extra);
    }
    static Surface Changed(string state,string text,string variant=""){
        var p=Source(state);
        var r=p.Rows.Last();r.Kids[2].Text=text;
        if(variant=="reuse")r.Runtime+=".new";
        if(variant=="rename")r.Kids[0].Text="其他目标";
        if(variant=="selected")r.Classes.Add("recent-contact-item--selected");
        return p;
    }
    static void PriorityMain(){
        foreach(string editor in new[]{"empty","focused","selection","text","attachment","image","ime","class-only","none"}){
            var s=Fast();var main=Source("plain",editor);var before=Snapshot(main);
            var selected=s.Tick(0,MainId,MainId,main);
            s.Act("701.Session","Priority enters a muted group despite "+editor);
            Check(selected.Count==1&&selected[0].Permit.MainPriority&&s.guard.Deferred==0&&s.flow.T.Muted==2&&Snapshot(main)==before,
                "Reading "+editor+" does not write to the editor");
            Check(selected[0].NoSend==(editor!="empty"&&editor!="focused"),"Protect one-click phrase with "+editor);
        }
        var fast=Fast();fast.Tick(10,MainId,MainId,Source());
        fast.Tick(45,MainId,MainId,Page(MainId,"card",TargetTitle,"selection",true));
        fast.Tick(85,MainId,MainId,Page(MainId,"open",TargetTitle,"selection",true));
        fast.Tick(130,MainId,MainId,Page(MainId,"receipt",TargetTitle,"selection",true));
        fast.Tick(190,MainId,MainId,Page(MainId,"plain",TargetTitle,"selection",true));
        fast.Act("701.Session 701.Card 701.Open 701.Close","Foreground draft does not delay the full priority flow");
        Check(fast.flow.T.Confirmed==1&&!fast.flow.Occupied,"Count a single credit for the whole cycle");
        var dry=Fast(true);dry.Tick(0,MainId,0,Foreground());
        dry.Act("","Observe-only never switches in priority mode");
        var skip=Fast(false,true);skip.Tick(0,MainId,0,Foreground());skip.Tick(75,MainId,0,Foreground());
        skip.Act("","Respect skip-on-start in priority mode");
        var secret=Fast();secret.Tick(0,MainId,0,Source("word","focused"));secret.Tick(80,MainId,0,Source("word-popup","focused"));
        secret.Act("701.Card 701.Word","Dedicated phrase button, empty focused main editor");
        var noPhrase=Fast();noPhrase.Tick(0,MainId,0,Source("word","empty"));noPhrase.Tick(80,MainId,0,Source("word-popup","ime"));
        noPhrase.Act("701.Card","A new composition between operations blocks a phrase");
        var tab=Fast();tab.Tick(0,MainId,0,Source("plain","selection","search"));tab.Act("","Do not enter search/history pages");
        var dup=Fast();dup.Tick(0,MainId,0,Source("plain","selection","same-row"));dup.Act("","Ambiguous same-title rows cannot be switched");
        var tray=Fast();tray.Tick(0,Foreign,0,Source("plain","text","",true));tray.Act("701.Session","Tray and foreground follow identical main list policy");
        var bg=Fast();bg.Tick(0,Foreign,0,Source());bg.Act("701.Session","Expanded background main list");
        var unknown=Fast();unknown.Tick(0,0,0,Source());unknown.Act("","Missing foreground still fails closed");
        var noPrompt=Fast();noPrompt.Tick(0,MainId,0,Source("receipt"));noPrompt.Act("","Existing receipt is not ours");
        var cancel=Fast();cancel.Tick(0,MainId,0,Source("card"));cancel.Tick(138,MainId,0,Source("challenge"));
        cancel.Act("701.Card","No action on a security challenge");
        var ff=Fast();ff.Tick(0,MainId,0,Source());ff.Tick(40,MainId,0,Source("card"));
        ff.Act("701.Session","Never open a stale card while the group is changing");
        var bgRow=Source();var row=bgRow.Rows.Last();row.Live=false;row.Offscreen=true;row.R=new Rectangle(4,847,178,42);
        var extra=Fast();extra.Tick(0,MainId,MainId,bgRow);extra.Act("701.Session","Visible main also checks buffered rows");
    }
    static void PriorityQueue(){
        foreach(var variant in new[]{"valid","stale","reuse","rename","selected","done","risk","mobile"}){
            var s=Fast();
            s.Tick(0,MainId,MainId,Source("card"));
            string text=variant=="done"?"已领完":variant=="risk"?"安全验证":variant=="mobile"?"请在手机QQ操作":"后续普通消息";
            s.Tick(110,MainId,MainId,Changed("receipt",text,variant));
            s.Tick(variant=="stale"?4800:170,MainId,MainId,Changed("plain",text,variant));
            s.Act("701.Card 701.Close"+(variant=="valid"?" 701.Session":""),"Marker covered by newer text: "+variant);
        }
        var same=Fast();
        same.Tick(0,MainId,0,Source("card"));same.Tick(45,MainId,0,Source("receipt"));
        var second=Source("card");
        Rules.Cards(second).First().Box.Runtime+="2";
        same.Tick(90,MainId,0,second);same.Tick(145,MainId,0,Source("open"));
        same.Tick(185,MainId,0,Source("receipt"));same.Tick(240,MainId,0,Source("plain"));
        same.Act("701.Card 701.Close 701.Card 701.Open 701.Close 701.Session","Second packet in same group starts as soon as the prior receipt disappears");
        Check(same.flow.T.Confirmed==2,"Two distinct credits, no stale popup carried over");
        var s2=Fast();
        var multi=new WindowFlows(s2.settings,s2.io,s=>s2.log.Add(s));
        var card=Source("card");var other=Page(Detached,"card","另一个群");
        Func<int,Surface,Surface,List<Surface>> batch=(n,a,b)=>s2.guard.Select(new List<Surface>{a,b},(IntPtr)MainId,true,(IntPtr)MainId,n);
        multi.Frame(batch(0,card,other),0);multi.Frame(batch(1030,card,other),1030);
        multi.Frame(batch(1090,card,Page(Detached,"receipt","另一个群")),1090);
        s2.Act("701.Card 702.Card 702.Close","Another window can handle a packet when the first has no response");
        Check(multi.Occupied&&multi.T.Windows==2&&multi.T.Confirmed==1&&multi.T.Attempts==2&&multi.T.Actions==3,"Multiple window counters are aggregated without duplicating history");
        multi.Frame(new List<Surface>(),1200);
        Check(!multi.Occupied&&multi.T.Windows==0&&multi.T.Confirmed==1,"All missing windows lose pending work without resetting totals");
        multi.End();
        Check(Observer.Delay(true,true,true,1,false,55,58)<Observer.Delay(false,true,true,1,false,55,58),"Priority lowers wait for a real-world 55 ms scan");
        Check(Observer.Delay(true,true,true,1,true,60,60)==6,"Rapid recheck after a request");
        Check(Observer.Delay(true,true,true,1,false,300,300)>=100,"Idle scans slow down on overloaded interfaces");
        foreach(var op in new[]{Operation.Card,Operation.Open})foreach(bool delivered in new[]{true,false}){
            var retry=Fast();retry.io.Fail=op;retry.io.delivered=delivered;
            retry.Tick(0,MainId,0,Page(MainId,"card",ActiveTitle,"selection",true));retry.Tick(80,MainId,0,Page(MainId,"card",ActiveTitle,"selection",true));
            retry.Tick(160,MainId,0,Page(MainId,"open",ActiveTitle,"selection",true));retry.Tick(240,MainId,0,Page(MainId,"open",ActiveTitle,"selection",true));
            string trace=op==Operation.Card?(delivered?"701.Card":"701.Card 701.Card 701.Open"):
                (delivered?"701.Card 701.Open":"701.Card 701.Open 701.Open");
            retry.Act(trace,"Revalidate only pre-dispatch failures for "+op+" delivered="+delivered);
        }
    }
    static void SweepChecks(){
        foreach(string variant in new[]{"empty","wrong-title","unrelated","nonempty","no-break","text","emoji","ime","no-title","nested","break-text","message"}){
            var sample=Page(MainId,"plain",ActiveTitle,"none",true,false,null,variant=="no-title"?"no-title":"");
            var owner=variant=="message"?sample.Elements.First(n=>n.Has("message")):sample.Root;
            var host=owner.Add(N(variant=="unrelated"?"arbitrary":"q-scroll-view scroll-view--show-scrollbar msg-input"));
            var ed=host.Add(N("ProseMirror ExEditor-qq-msg-editor"+(variant=="nonempty"?"":" is-empty")+
                (variant=="ime"?" is-composing":""),variant=="wrong-title"?TargetTitle:ActiveTitle));
            if(variant!="no-break"){
                var br=ed.Add(N("ProseMirror-trailingBreak",variant=="break-text"?Draft:"","Text"));
                if(variant=="nested")br.Add(Text(Draft));
            }
            if(variant=="text")ed.Add(Text(Draft));
            if(variant=="emoji")ed.Add(N("emoji-element","","Image"));
            sample=new Surface(sample.Root){H=sample.H,Pid=sample.Pid};
            Check(ChatGuard.HasContent(sample)==(variant!="empty")&&ChatGuard.HasDraft(sample)==(variant!="empty"),
                "QQNT editor label must agree with an otherwise empty native input: "+variant);
        }
        var enabled=Fast();var cfg=enabled.settings;
        var visible=enabled.guard.Select(new List<Surface>{Source()},(IntPtr)MainId,true,IntPtr.Zero,0).Single();
        var background=enabled.guard.Select(new List<Surface>{Source()},(IntPtr)Foreign,false,IntPtr.Zero,0).Single();
        var tray=enabled.guard.Select(new List<Surface>{Source("plain","empty","",true)},(IntPtr)Foreign,false,IntPtr.Zero,0).Single();
        Check(!RangeScan.Allowed(cfg,background),"No scrolling before opt in");
        cfg.Sweep=true;
        Check(!RangeScan.Allowed(cfg,visible)&&RangeScan.Allowed(cfg,background)&&RangeScan.Allowed(cfg,tray),"Background only includes the tray and excludes an active QQ");
        cfg.SweepVisible=true;
        Check(RangeScan.Allowed(cfg,visible),"Always-mode permits the foreground main list");
        cfg.Sweep=false;
        Check(!RangeScan.Allowed(cfg,visible)&&!RangeScan.Allowed(cfg,tray),"Disable immediately even if always is ticked");
        cfg.Sweep=true;cfg.ObserveOnly=true;
        Check(!RangeScan.Allowed(cfg,background),"Observation cannot move lists");
        cfg.ObserveOnly=false;cfg.Stopped=()=>true;
        Check(!RangeScan.Allowed(cfg,tray),"Stop cancels tray scrolling");
        cfg.Stopped=()=>false;
        Check(!RangeScan.Allowed(cfg,Page()),"No unguarded scroll");
        Check(!PagePlan.Valid(-1,5)&&!PagePlan.Valid(5,0)&&!PagePlan.Valid(1,double.NaN)&&!PagePlan.Valid(201,12),"Reject invalid percentages");
        foreach(double v in new[]{1.23,3.25,6.328,12.5,23.9,40.0,83.0,100.0}){
            var plan=new PagePlan();bool contiguous=true;double p=0,covered=0;
            int hops=0;long now=0;bool complete=false;
            for(int i=0;i<260;i++){
                string sig=i.ToString();
                var target=plan.Next(p,v,now,sig,true);
                double start=p*(100-v)/100;
                if(start>covered+0.001)contiguous=false;
                covered=Math.Max(covered,start+v);
                if(plan.Done){complete=true;break;}
                if(target>=0){plan.Asked(target,sig,now);if(target==0)hops++;p=target;}
                now+=95;
            }
            Check(complete&&covered>99.98&&contiguous&&(v>=25||hops>0),"No gap in covered viewport, view size="+v);
        }
        var blocked=new PagePlan();double first=blocked.Next(0,6,0,"head",true);
        blocked.Asked(first,"head",0);
        Check(blocked.Next(0,6,80,"head",true)<0&&!blocked.Done&&blocked.Turns==0,"No success while UIA reports no movement");
        var rebind=new PagePlan();var step=rebind.Next(0,6,0,"a",true);
        rebind.Asked(step,"a",0);
        var second=rebind.Next(step,6,95,"b",true);
        rebind.Missed(step,second,95);
        Check(rebind.Next(step,6,110,"b",true)<0,"A failed binding gets a bounded pause");
        Check(rebind.Next(step,6,199,"b",true)==second&&rebind.Pages==2,"A recycled row does not force a sweep back to the top");
        rebind.Missed(step,second,199);
        Check(rebind.Next(step,6,350,"fresh",true)==second&&rebind.Hops==1,"Retried bindings do not consume another list page");
        rebind.Asked(second,"fresh",350);
        Check(rebind.Next(second,6,456,"c",true)>second&&rebind.Pages==3,"Resume the same sweep after a fresh anchor binds");
        rebind.Missed(second,second+step,456);
        Check(rebind.Next(80,6,600,"user",true)<0&&!rebind.Begun,"Discard a pending retry if the user moved the list");
        var groupRoot=N("test-app");
        groupRoot.Add(N("list-back")).Add(Text("返回"));
        groupRoot.Add(Text("群助手"));
        var innerList=groupRoot.Add(N("q-scroll-view recent-contact-list","","Pane"));
        innerList.R=new Rectangle(10,40,190,100);
        innerList.Add(Row("合成群一","普通预览")).R=new Rectangle(10,40,190,50);
        var shortList=new Surface(groupRoot);
        Check(!ListScroll.Filled(shortList,innerList),"Do not advance past a partially loaded viewport");
        innerList.Add(Row("合成群二","普通预览")).R=new Rectangle(10,90,190,50);
        var fullList=new Surface(groupRoot);
        Check(ListScroll.Filled(fullList,innerList)&&Folders.CleanSublist(fullList),"A full single native sublist is eligible for counting");
        var stale=groupRoot.Add(N("q-scroll-view recent-contact-list","","Pane"));stale.Live=false;
        var mixed=new Surface(groupRoot);
        Check(ListScroll.Switching(mixed)&&!Folders.CleanSublist(mixed),"An outgoing pane and an incoming pane must not merge their counts");
        groupRoot.Kids.Remove(stale);
        innerList.Add(Row("群助手","5个群聊有新消息"));
        Check(!Folders.CleanSublist(new Surface(groupRoot)),"A stale back button must not turn ordinary chats into folded groups");
        var paused=new PagePlan();
        double initial=paused.Next(0,6,0,"first",true);
        paused.Asked(initial,"first",0);
        Check(paused.AfterFolder(0,6,6400)&&paused.Next(0,6,6500,"newMain",true)==initial,"Return from a recreated folder to the pending page");
        paused.Asked(initial,"newMain",6500);
        double resumeNext=paused.Next(initial,6,6600,"second",true);
        Check(resumeNext>initial&&paused.Started==0&&paused.Pages==2,"A folder visit preserves original main list timing and page count");
        Check(!paused.AfterFolder(0,35,6800)&&!paused.Begun,"Resized list after a folder visit must be reacquired");
        var rotating=new PagePlan();double cursor=0;int times=0;long tick=0;
        bool whole=false;double farthest=0;
        for(int i=0;i<100;i++){
            var move=rotating.Next(cursor,6.328,tick,i.ToString(),true);
            farthest=Math.Max(farthest,cursor);
            if(rotating.Done){whole=true;break;}
            if(move>=0){
                rotating.Asked(move,i.ToString(),tick);cursor=move;
                if(rotating.AtHead){
                    tick+=7500;times++;
                    if(!rotating.AfterFolder(0,6.328,tick))break;
                    cursor=0;
                }
            }
            tick+=1180;
        }
        Check(whole&&times>=4&&farthest>99&&rotating.Turns==1,"Interleaved folder checks cannot starve deep tray pages");
        var split=new VisitCounts();var cp=new Totals();
        split.Observe(visible,false,cp);split.Observe(fullList,true,cp);split.Complete(cp,45000);
        Check(cp.Seen==4&&cp.SeenFolders==2&&cp.LastSize==2,"Separate deep folder names from the resumed main round");
        var stats=new VisitCounts();var totals=new Totals();stats.Observe(visible,false,totals);stats.Observe(visible,false,totals);
        Check(totals.Seen==2&&totals.SeenMuted==2,"Overlapping pages do not inflate cumulative coverage");
        stats.Observe(background,true,totals);
        Check(totals.Seen==2&&totals.SeenFolders==2,"Folder counts remain separate from total unique titles");
        stats.Complete(totals,2000);
        Check(totals.LastSize==2&&totals.Rounds==1&&totals.LastSpan==2000,"Keep completed sweep totals");
        var donor=Page(MainId,"plain",ActiveTitle,"empty",true,false,"群助手");
        var last=donor.Rows.Last();last.Kids[2].Text="5个群聊有新消息";
        Check(Folders.Header(donor)==null,"A group named like the assistant cannot open the folder without the native icon");
        last.Add(N("item__content")).Add(N("","","Image"));
        Check(Folders.Header(donor)==last,"Recognize the specific native assistant summary");
        last.Kids[2].Text="朋友发来一条消息";
        Check(Folders.Header(donor)==null,"No folder entry from arbitrary message content");
        Check(Folders.Pick(visible,FolderAction.Restore,TargetTitle)==null,"Never restore over a foreground chat");
        Check(Folders.Pick(background,FolderAction.Restore,TargetTitle)==null,"Never restore over a draft");
    }
    public static int Main(){
        try{Routing();EditorAndWindow();MidFlow();Tray();Boundaries();ReuseAndHandoff();PermissionSnapshots();PriorityMain();PriorityQueue();SweepChecks();}
        catch(Exception e){Console.WriteLine("ERROR "+e);return 2;}
        Console.WriteLine("{0} policy tests, {1} failures",checks,failures);
        return failures==0?0:1;
    }
}
}

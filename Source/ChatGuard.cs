using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices;
using System.Windows.Automation;
namespace QQNative {
// A permit is bound to one snapshot, one target and one foreground window.
// A visible main list is opt-in and may only use the same bound controls as the tray.
internal sealed class ChatPermit {
    internal ChatGuard Guard;
    internal IntPtr Target,Front;
    internal int ProcessId;
    internal bool Detached,InQQ,MainPriority,HasInput,YieldInput,TopOnly,AtTop;
    internal string TopPane;
    internal string Topic,FrontTopic;
    internal Node FrontTitle;
    internal HashSet<string> Reserved;
    internal bool NoSend {get{return Detached||(MainPriority?HasInput:InQQ);}}
    internal bool BlockedNow(Surface page){
        return YieldInput||MainPriority&&Guard!=null&&Guard.ForegroundBusy(page,InQQ);
    }
    internal bool CanRoute(Operation op) {
        if(YieldInput)return false;
        if(op==Operation.PhraseFill||op==Operation.PhraseSend)
            return MainPriority&&!InQQ&&!Detached&&(op==Operation.PhraseSend||!HasInput);
        if(TopOnly&&op==Operation.Session&&!AtTop)return false;
        if(op==Operation.DismissCredit)return MainPriority&&!InQQ&&!Detached;
        if(Detached)return op==Operation.Card||op==Operation.Open||op==Operation.Close;
        return op==Operation.Card||op==Operation.Session||op==Operation.Open||op==Operation.Close||
            op==Operation.Word&&!NoSend;
    }
    internal bool Check(Surface s) {
        return s!=null&&s.H==Target&&s.Pid==ProcessId&&s.Permit==this&&Guard.Live(s,this);
    }
    internal ChatPermit RebindFront() {
        if(FrontTitle==null||String.IsNullOrEmpty(FrontTitle.Runtime)||Front==IntPtr.Zero)return null;
        var page=Scanner.ReadOne(Front);
        if(page==null||page.Tray||page.H!=Front||ChatGuard.Topic(page)!=FrontTopic)return null;
        var node=ChatGuard.TitleNode(page);
        if(node==null||node.Runtime!=FrontTitle.Runtime||node.Text!=FrontTitle.Text)return null;
        var permit=(ChatPermit)MemberwiseClone();permit.FrontTitle=node;
        return permit;
    }
}
internal sealed class ChatGuard {
    // These fields and the mock branches below do not exist in the user build.
#if CHAT_MOCK
    internal IntPtr HiddenMock=IntPtr.Zero,MockRenderer=IntPtr.Zero;
    internal Func<IntPtr> MockFront=null;
#endif
    [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr h);
    [DllImport("user32.dll")] static extern bool GetCursorPos(out System.Drawing.Point p);
    [StructLayout(LayoutKind.Sequential)]struct InputInfo {
        internal int Size,Flags;
        internal IntPtr Active,Focus,Capture,MenuOwner,MoveSize,Caret;
        internal Win.RectEdges CaretRect;
    }
    [DllImport("user32.dll")]static extern bool GetGUIThreadInfo(uint thread,ref InputInfo state);
    sealed class Stable {internal long Since;internal string Topic;internal int Pid;}
    readonly Dictionary<IntPtr,Stable> stable=new Dictionary<IntPtr,Stable>();
    internal int ProtectedCount,BackgroundCount,TrayCount,Deferred;
    internal bool ForegroundQQ,Priority;
    internal int InputMode;
    internal bool Interrupted {get;private set;}
    IntPtr lastTarget;
    uint lastOperation;
    static bool MessageNode(Node n){return n.Parents().Any(x=>x.Has("message")||x.Has("recent-contact-item"));}
    internal static bool Main(Surface p) {
        return p.Recent||p.Elements.Any(n=>n.Has("recent-contact-list")||n.Has("sidebar-nav")||n.Has("container-sidebar"));
    }
    static bool MainList(Surface p){return p.Recent&&p.Elements.Any(n=>n.Has("recent-contact-list"));}
    internal static Node TitleNode(Surface p){
        var headers=p.Elements.Where(n=>n.Live&&n.Has("chat-header__contact-name")&&!MessageNode(n)).ToList();
        if(headers.Count!=1)return null;
        var header=headers[0];
        return header.Text.Length>0?header:header.All().FirstOrDefault(x=>x.Live&&x.Role=="Text"&&x.Text.Length>0);
    }
    internal static string Key(string title){
        if(String.IsNullOrWhiteSpace(title)||title.Length>=200)return "";
        string plain=Regex.Replace(title,@"\s+|[\u200b\u200c\u200d\ufeff]","");
        plain=Regex.Replace(plain,@"[(（]\d+人?[）)]$","");
        return plain.Length==0?"":Rules.ShortKey(plain);
    }
    internal static string Topic(Surface p){var t=TitleNode(p);return t==null?"":Key(t.Text);}
    static bool Editor(Node n){return n.Has("ProseMirror")||n.Has("ExEditor-qq-msg-editor")||n.Has("ck-editor__editable");}
    // QQNT can label the empty editor group with the peer's name. This is an
    // accessible name, not draft text. Only exempt that exact native structure.
    internal static bool LabeledEmpty(Surface p,Node editor){
        if(editor==null||editor.Role!="Group"||!editor.Live||editor.Text.Length==0||editor.Text.Length>=200||
            !editor.Has("ProseMirror")||!editor.Has("ExEditor-qq-msg-editor")||!editor.Has("is-empty")||
            editor.Kids.Count!=1||editor.Parent==null||!editor.Parent.Has("msg-input")||
            !editor.Parent.Has("q-scroll-view")||MessageNode(editor))return false;
        var line=editor.Kids[0];
        if(line.Role!="Text"||!line.Has("ProseMirror-trailingBreak")||line.Kids.Count!=0||line.Text!="")return false;
        var title=TitleNode(p);
        return title!=null&&title.Text==editor.Text;
    }
    static bool ContainsDraft(Surface p,Node e) {
        if(!e.Has("is-empty")&&!e.Has("ck-placeholder"))return true;
        return e.All().Any(n=>(n.Text.Length>0&&(n!=e||!LabeledEmpty(p,e)))||n.Role=="Image"||n.Role=="Hyperlink"||
            n.Match(@"(?:attachment|image-element|mention|at-element|emoji-element|file-element|non-empty|composing|composition)"));
    }
    // An empty, focused QQ editor alone isn't evidence of a draft. Never read its value.
    // This only affects one-button phrase submissions, not opening a chat or a packet.
    internal static bool HasContent(Surface p){
        if(p.Elements.Any(n=>n.Has("is-composing")||n.Has("ProseMirror-composition")||n.Has("composition")||n.Has("is-editing")))return true;
        var editors=p.Elements.Where(n=>n.Live&&Editor(n)).ToList();
        if(editors.Count!=1)return true;
        return ContainsDraft(p,editors[0]);
    }
    // This is a local, read-only gate. There are no key listeners and the
    // last-input timestamp is only relevant while QQ is in the foreground.
    internal static bool ShouldYield(int mode,bool inQQ,bool held,bool active,bool composing){
        if(!inQQ||mode==0)return false;
        return mode!=1||held||active||composing;
    }
    internal static bool Editing(Surface p){
        return p==null||p.Elements.Any(n=>n.Has("is-composing")||n.Has("ProseMirror-composition")||
            n.Has("composition")||n.Has("is-editing")||n.Live&&!MessageNode(n)&&
            (n.Role=="Edit"&&n.Focus||Editor(n)&&ContainsDraft(p,n)));
    }
    internal bool ForegroundBusy(Surface page,bool inQQ){
        if(!inQQ||InputMode==0)return false;
        if(InputMode!=1)return true;
        var input=new InputInfo{Size=Marshal.SizeOf(typeof(InputInfo))};
        bool held=Win.MouseBusy||!GetGUIThreadInfo(0,ref input)||input.Capture!=IntPtr.Zero||
            input.MoveSize!=IntPtr.Zero||input.MenuOwner!=IntPtr.Zero;
        return ShouldYield(InputMode,inQQ,held,Win.InputWithin(900),Editing(page));
    }
    internal static bool HasDraft(Surface p){
        if(p.Elements.Any(n=>n.Focus&&n.Role!="Document"&&n.Role!="Pane"&&n.Role!="Window"&&
            (n.Role=="Edit"||n.Parents().Any(x=>Editor(x)||x.Has("chat-input-area"))||
            !n.Parents().Any(x=>x.Has("wallet-message")||x.Has("lucky-money")||Rules.IsClose(x)||x.Match(@"(^| )lucky[-_]money[-_]")))||
            n.Has("is-composing")||n.Has("ProseMirror-composition")||n.Has("composition")||n.Has("is-editing")))return true;
        if(p.Elements.Where(Editor).Any(n=>ContainsDraft(p,n)))return true;
        if(p.Elements.Any(n=>n.Role=="Edit"&&n.Live&&!Editor(n)&&!MessageNode(n)&&
            !n.Parents().Any(v=>v.Has("q-search")||v.Has("search-bar-input")||v.Has("search-input"))))return true;
        return p.Elements.Any(n=>n.Has("chat-input-area")&&n.All().Any(x=>x.Live&&(x.Role=="Text"&&x.Text.Length>0||x.Role=="Image")&&!x.Parents().Any(t=>t.Has("chat-func-bar"))));
    }
    static bool NonChat(Surface p){
        return p.Elements.Any(n=>n.Has("search-header")||n.Has("search-base-panel")||n.Has("search-result-item")||
            n.Has("record-panel")||n.Has("chat-history")||n.Has("history-panel")||n.Has("forward-panel")||n.Has("multi-select")||n.Has("context-menu"));
    }
    static bool LooksLikeChat(Surface p){
        return p!=null&&p.Chat&&p.Elements.Any(n=>n.Live&&n.Has("chat-msg-area"))&&p.Elements.Any(n=>n.Live&&n.Has("chat-func-bar"))&&!NonChat(p);
    }
    static bool DetachedChat(Surface p){
        return !Main(p)&&LooksLikeChat(p)&&p.Elements.Any(n=>n.Live&&Editor(n))&&Topic(p).Length>0;
    }
    bool Detached(Surface p) {
#if CHAT_MOCK
        if(HiddenMock!=IntPtr.Zero&&p.H==HiddenMock)return DetachedChat(p);
#endif
        return !p.Tray&&DetachedChat(p);
    }
    internal static IntPtr PointerWindow() {
        System.Drawing.Point pt;
        if(!GetCursorPos(out pt))return new IntPtr(-1);
        var child=Win.WindowFromPoint(pt);
        return child==IntPtr.Zero?IntPtr.Zero:Win.GetAncestor(child,2);
    }
    static string FirstName(Node row){
        var t=row.All().FirstOrDefault(x=>x.Role=="Text"&&x.Text.Length>0);
        return t==null?"":Key(t.Text);
    }
    internal static bool RowPermitted(Surface page,Node row){
        if(page.Permit==null)return true;
        string name=FirstName(row);
        return !page.Permit.Detached&&name.Length>0&&!page.Permit.Reserved.Contains(name);
    }
    internal List<Surface> Select(List<Surface> pages,IntPtr front,bool qqInFront,IntPtr pointed,long now){
        ProtectedCount=BackgroundCount=TrayCount=Deferred=0;ForegroundQQ=qqInFront;
        var output=new List<Surface>();
        if(lastTarget!=IntPtr.Zero&&front==lastTarget&&unchecked((uint)Environment.TickCount-lastOperation)<550)Interrupted=true;
        if(Interrupted)return output;
        var frontPage=pages.FirstOrDefault(p=>p.H==front);
        var frontTitle=frontPage==null?null:TitleNode(frontPage);
        string frontTopic=frontTitle==null?"":Key(frontTitle.Text);
        bool unknown=front==IntPtr.Zero||pointed.ToInt64()==-1||
            qqInFront&&(!LooksLikeChat(frontPage)||frontTopic.Length==0);
        var visible=pages.Where(p=>!p.Tray||p.H==front||Detached(p)).ToList();
        var owners=visible.Select(p=>new{Page=p,Id=Topic(p)}).Where(x=>x.Id.Length>0).ToList();
        var reserved=new HashSet<string>(owners.Select(x=>x.Id));
        var keep=new HashSet<IntPtr>();
        foreach(var p in pages){
            bool independent=Detached(p);
            bool list=MainList(p)&&!NonChat(p);
            bool tray=p.Tray&&list;
            bool fast=Priority&&list;
            if(!fast&&!p.Tray&&MainList(p))Deferred+=Rules.Previews(p).Count();
            if(!independent&&!tray&&!fast)continue;
            if(p.H==IntPtr.Zero||p.Pid==0||front==IntPtr.Zero)continue;
            if(!fast&&(unknown||front==p.H||pointed==p.H||HasDraft(p)))continue;
            var name=Topic(p);
            if(!fast&&tray&&p.Rows.Any(n=>n.Has("recent-contact-item--selected")&&reserved.Contains(FirstName(n))))continue;
            if(!fast&&((name.Length>0&&owners.Any(x=>x.Page.H!=p.H&&x.Id==name))||qqInFront&&name.Length>0&&name==frontTopic))continue;
            if(independent) {
                keep.Add(p.H);
                Stable prior;
                if(!stable.TryGetValue(p.H,out prior)||prior.Pid!=p.Pid||prior.Topic!=name||now<prior.Since){
                    stable[p.H]=new Stable{Since=now,Topic=name,Pid=p.Pid};continue;
                }
                if(now-prior.Since<1000)continue;
            }
            var permit=new ChatPermit{Guard=this,Target=p.H,Front=front,ProcessId=p.Pid,Topic=name,
                MainPriority=fast,HasInput=fast&&HasContent(p),YieldInput=fast&&ForegroundBusy(p,qqInFront),
                FrontTopic=frontTopic,FrontTitle=frontTitle,
                InQQ=qqInFront,Detached=independent,Reserved=fast?new HashSet<string>():reserved};
            output.Add(p.WithPermit(permit));
            if(independent)BackgroundCount++;else if(tray)TrayCount++;
        }
        foreach(var h in stable.Keys.Where(k=>!keep.Contains(k)).ToArray())stable.Remove(h);
        ProtectedCount=visible.Count(p=>!output.Any(x=>x.H==p.H)&&(LooksLikeChat(p)||Main(p)));
        return output;
    }
    static bool TitleMatches(Node node,string topic){
        if(node==null||node.El==null)return false;
        var check=Scanner.Inspect(node.El);
        var c=check.Cached;
        return c.IsEnabled&&!c.IsOffscreen&&!c.IsPassword&&Key(c.Name)==topic&&node.Runtime.Length>0&&
            Scanner.RuntimeOf(check)==node.Runtime;
    }
    internal IntPtr CurrentFront(){
#if CHAT_MOCK
        if(MockFront!=null)return MockFront();
#endif
        return Win.GetForegroundWindow();
    }
    internal void AfterAction(ChatPermit permit) {
        if(permit.MainPriority&&permit.Front==permit.Target){lastTarget=IntPtr.Zero;return;}
        lastTarget=permit.Target;lastOperation=unchecked((uint)Environment.TickCount);
        if(CurrentFront()==lastTarget){Interrupted=true;return;}
#if CHAT_MOCK
        if(MockFront!=null)return;
#endif
        var info=new InputInfo{Size=Marshal.SizeOf(typeof(InputInfo))};
        if(GetGUIThreadInfo(0,ref info)&&(info.Active==lastTarget||
            info.Focus!=IntPtr.Zero&&Win.GetAncestor(info.Focus,2)==lastTarget))Interrupted=true;
    }
    internal bool Live(Surface page,ChatPermit permit){
        try{
            IntPtr front=CurrentFront();
            if(page.Snapshot||Interrupted||front==IntPtr.Zero||front!=permit.Front||!IsWindowEnabled(page.H))return false;
            if(Win.Owner(page.H)!=permit.ProcessId||!Win.IsWindow(page.H))return false;
            if(permit.MainPriority) {
                if(!Priority||permit.BlockedNow(page)||
                   !MainList(page)||NonChat(page)||Topic(page)!=permit.Topic)return false;
                if(permit.TopOnly&&TopWatch.SublistOrChanging(page))return false;
                if(page.Tray?!Win.TrayHidden(page.H):!Win.OnScreen(page.H))return false;
                return permit.Topic.Length==0||TitleMatches(TitleNode(page),permit.Topic);
            }
            if(front==page.H||HasDraft(page))return false;
#if CHAT_MOCK
            if(MockFront==null)
#endif
            {
              if(Win.GetAncestor(front,3)==Win.GetAncestor(page.H,3)||Win.MouseBusy)return false;
              var mouse=PointerWindow();
              if(mouse==page.H||mouse.ToInt64()==-1)return false;
            }
            if(permit.InQQ
#if CHAT_MOCK
                &&(MockFront==null||permit.FrontTitle!=null&&permit.FrontTitle.El!=null)
#endif
                &&!TitleMatches(permit.FrontTitle,permit.FrontTopic))return false;
            if(permit.Detached) {
                bool visible=Win.OnScreen(page.H);
#if CHAT_MOCK
                if(page.H==HiddenMock&&HiddenMock!=IntPtr.Zero)visible=Win.TrayHidden(page.H);
#endif
                if(!visible||!Detached(page)||!TitleMatches(TitleNode(page),permit.Topic))return false;
            }else if(!page.Tray||!MainList(page)||NonChat(page)||!Win.TrayHidden(page.H)||
                page.Rows.Any(n=>n.Has("recent-contact-item--selected")&&permit.Reserved.Contains(FirstName(n))))return false;
            if(Topic(page)!=permit.Topic)return false;
            return true;
        }catch(Exception){return false;}
    }
}
}

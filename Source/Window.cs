using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;
using System.Windows.Forms;
using UI = System.Windows.Automation.AutomationElement;
using Scope = System.Windows.Automation.TreeScope;

namespace QQNative {
internal class Node {
    internal string Text="", Css="", Role="", Id="", Runtime="";
    internal Rectangle R;
    internal bool Live, Clickable, CanSet, Focus, Offscreen,ExactText;
    internal UI El;
    internal Node Parent;
    internal readonly List<Node> Kids = new List<Node>();
    internal readonly HashSet<string> Classes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    internal Node(string cls, string text, string role, bool action) {
        Css=cls??""; Text=(text??"").Trim(); Role=role; Live=true; Clickable=action;
        ExactText=Text==text;
        foreach(var c in Css.Split(' ')) if(c.Length>0) Classes.Add(c);
    }
    internal Node Add(Node child) { child.Parent=this; Kids.Add(child); return child; }
    internal bool Has(string token){return Classes.Contains(token);}
    internal bool Match(string re) { return Regex.IsMatch(Css, re, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant); }
    internal IEnumerable<Node> Parents() { for(var n=this;n!=null;n=n.Parent) yield return n; }
    internal IEnumerable<Node> All() {yield return this;foreach(var kid in Kids)foreach(var n in kid.All())yield return n;}
    internal IEnumerable<string> Words() {return All().Where(x=>x.Live && x.Text.Length>0 && x.Text.Length<=160).Select(x=>x.Text);}
    internal Node NearestButton(Node last) {
        foreach(var n in Parents()) {
            if(n.Clickable && n.Live && n.Role!="Hyperlink" && n.Role!="Edit")return n;
            if(n==last)break;
        }
        return null;
    }
    internal static int Tag(string s) {
        unchecked { int f=17;foreach(var ch in s)f=f*31+ch;return f; }
    }
    internal string Key {get{return (Id.Length>0?Id:Runtime)+"-"+Tag(Css+"|"+Text);}}
}
internal class Surface {
    internal int Pid;
    internal IntPtr H;
    internal Node Root;
    internal List<Node> Elements;
    internal bool Chat, Recent, Tray,Snapshot;
    internal ChatPermit Permit;
    internal Dictionary<string,RecentMarker> Markers;
    internal bool Silent {get{return Tray||Permit!=null;}}
    internal bool NoSend {get{return Permit!=null&&Permit.NoSend;}}
    internal Surface WithPermit(ChatPermit permit){var copy=(Surface)MemberwiseClone();copy.Permit=permit;copy.snapshotRows=null;copy.TopRows=null;return copy;}
    internal Surface(Node root) {
        Root=root;Elements=root.All().ToList();
        Chat=Elements.Any(n=>n.Has("message")||n.Has("chat-func-bar")||n.Has("chat-input-area"));
        Recent=Elements.Any(n=>n.Has("recent-contact-item"));
    }
    // QQ may keep additional rows outside the viewport in its accessible tree.
    // Only realized, enabled list items may be addressed there, never cards or dialogs.
    internal bool BufferedRow(Node n) {
        return (Tray||Permit!=null&&Permit.MainPriority) && n!=null && n.Offscreen && n.Clickable && n.Role=="Group" &&
            n.Has("recent-contact-item") && n.Parents().Any(a=>a.Has("recent-contact-list")) &&
            !n.R.IsEmpty && n.Runtime.Length>0;
    }
    internal bool Available(Node n){return n!=null&&(n.Live||BufferedRow(n));}
    // A top-only run still needs all row identities to detect duplicates
    // during live validation. Only the verified first viewport feeds the
    // preview parser, change counters and marker history.
    internal Node[] TopRows;
    internal IEnumerable<Node> WatchRows {
        get {
            if(Permit==null||!Permit.TopOnly)return Rows;
            return TopRows??Enumerable.Empty<Node>();
        }
    }
    Node[] snapshotRows;
    ChatPermit rowPermission;
    bool rowsInTray;
    internal IEnumerable<Node> Rows {
        get {
            // Read-only snapshots are immutable for the lifetime of a scan.
            // A newly issued permit can make buffered rows available. Never
            // cache a live control or reuse row bindings across snapshots.
            if(!Snapshot)return Elements.Where(n=>n.Has("recent-contact-item")&&Available(n));
            if(snapshotRows==null||rowPermission!=Permit||rowsInTray!=Tray){
                rowPermission=Permit;rowsInTray=Tray;
                snapshotRows=Elements.Where(n=>n.Has("recent-contact-item")&&Available(n)).ToArray();
            }
            return snapshotRows;
        }
    }
    internal string Selected {
        get {
            if(Permit!=null&&Permit.Detached)return H.ToInt64()+"."+Permit.Topic;
            var row=Rows.FirstOrDefault(x=>x.Has("recent-contact-item--selected"));
            return row==null?"":Rules.RowKey(this,row);
        }
    }
}
internal class Win {
    [DllImport("user32.dll")] internal static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] internal static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] internal static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] internal static extern IntPtr GetAncestor(IntPtr hwnd,uint flags);
    [DllImport("user32.dll")] internal static extern IntPtr WindowFromPoint(Point point);
    [DllImport("user32.dll")] internal static extern uint GetWindowThreadProcessId(IntPtr hwnd,out int id);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd,StringBuilder text,int n);
    [DllImport("user32.dll")] internal static extern bool ScreenToClient(IntPtr hwnd, ref Point point);
    [DllImport("user32.dll")] internal static extern bool PostMessage(IntPtr hwnd,uint msg,IntPtr wp,IntPtr lp);
    [DllImport("user32.dll")] internal static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] internal static extern bool RegisterHotKey(IntPtr hwnd,int id,uint mods,uint key);
    [DllImport("user32.dll")] internal static extern bool UnregisterHotKey(IntPtr hwnd,int id);
    [DllImport("user32.dll")] internal static extern bool IsWindow(IntPtr hwnd);
    [DllImport("user32.dll")] internal static extern bool GetWindowRect(IntPtr h,out RectEdges r);
    [StructLayout(LayoutKind.Sequential)] internal struct RectEdges{internal int L,T,R,B;}
    [StructLayout(LayoutKind.Sequential)] struct LastInput { internal uint cbSize,tick; }
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastInput value);
    internal static uint? InputStamp(){
        var x=new LastInput{cbSize=8};
        return GetLastInputInfo(ref x)?(uint?)x.tick:null;
    }
    internal static bool RecentInput {
        get {var tick=InputStamp();return tick.HasValue&&unchecked((uint)Environment.TickCount-tick.Value)<1800;}
    }
    internal static bool InputWithin(uint ms) {
        var tick=InputStamp();
        return !tick.HasValue||unchecked((uint)Environment.TickCount-tick.Value)<ms;
    }
    [DllImport("user32.dll")] static extern bool EnumWindows(Callback callback,IntPtr data);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h,uint a,out int val,int size);
    delegate bool Callback(IntPtr h,IntPtr data);
    internal static bool OnScreen(IntPtr h) {
        int cloaked;
        return IsWindowVisible(h)&&!IsIconic(h)&&(DwmGetWindowAttribute(h,14,out cloaked,4)!=0||cloaked==0);
    }
    internal static int Owner(IntPtr hwnd){int id;GetWindowThreadProcessId(hwnd,out id);return id;}
    internal static bool InWindow(IntPtr h,Point p) {var child=WindowFromPoint(p);return child!=IntPtr.Zero && GetAncestor(child,2)==h;}
    internal static bool Active(IntPtr h){return h==GetForegroundWindow() && OnScreen(h);}
    internal static bool MouseBusy {get {return (GetAsyncKeyState(1)&0x8000)!=0 || (GetAsyncKeyState(2)&0x8000)!=0;}}
    internal static IntPtr LParam(IntPtr child,Point p){if(!ScreenToClient(child,ref p))throw new InvalidOperationException();return (IntPtr)(((p.Y&65535)<<16)|(p.X&65535));}
    internal static Point Center(Rectangle r){return new Point(r.Left+r.Width/2,r.Top+r.Height/2);}
    internal static Rectangle Bounds(System.Windows.Rect b) {
        if(b.IsEmpty||b.Width<1||b.Height<1||Math.Abs(b.X)>1000000||Math.Abs(b.Y)>1000000)return Rectangle.Empty;
        return new Rectangle((int)Math.Round(b.X),(int)Math.Round(b.Y),(int)Math.Round(b.Width),(int)Math.Round(b.Height));
    }
    internal static string Class(IntPtr h){var sb=new StringBuilder(160);GetClassName(h,sb,sb.Capacity);return sb.ToString();}
    internal static bool TrayHidden(IntPtr h) {
        RectEdges r;
        return IsWindow(h)&&!IsWindowVisible(h)&&!IsIconic(h)&&GetWindowRect(h,out r)&&r.R-r.L>=260&&r.B-r.T>=220;
    }
    internal static bool CanUse(Surface s) {
        if(s==null||s.Snapshot||s.Pid==0||Owner(s.H)!=s.Pid)return false;
        if(s.Permit!=null)return s.Permit.Check(s);
        if(!s.Tray)return OnScreen(s.H);
        var front=GetForegroundWindow();
        return front!=IntPtr.Zero && Owner(front)!=s.Pid && s.Recent && TrayHidden(s.H);
    }
    // A cache-only tree can be scanned but can never invoke or resolve a control.
    // Every action obtains a fresh, live UIA element from the same process first.
    internal static bool CanRead(Surface s){
        if(s==null||!s.Snapshot)return CanUse(s);
        if(s.Pid==0||Owner(s.H)!=s.Pid||!IsWindow(s.H))return false;
        if(s.Permit!=null&&(s.Permit.Guard.Interrupted||s.Permit.Target!=s.H||
           s.Permit.ProcessId!=s.Pid||s.Permit.Guard.CurrentFront()!=s.Permit.Front))return false;
        if(!s.Tray)return OnScreen(s.H);
        return TrayHidden(s.H)&&s.Recent&&(s.Permit!=null||Owner(GetForegroundWindow())!=s.Pid);
    }
    internal static List<IntPtr> Windows(HashSet<int> pids,out int minimized,bool tray,bool includeVisible) {
        var list=new List<IntPtr>();int count=0;
        if(pids.Count==0){minimized=0;return list;}
        EnumWindows(delegate(IntPtr h,IntPtr arg){
            if(!pids.Contains(Owner(h)))return true;
            string cls=Class(h);if(!cls.StartsWith("Chrome_WidgetWin_")&&!cls.StartsWith("QQ"))return true;
            if(tray){
                if(cls=="Chrome_WidgetWin_1" && (TrayHidden(h)||includeVisible&&OnScreen(h)))list.Add(h);
                else if(IsIconic(h))count++;
            }else if(IsWindowVisible(h)){if(OnScreen(h))list.Add(h);else count++;}
            return true;
        },IntPtr.Zero);
        minimized=count;return list;
    }
}
internal class Scanner {
    internal readonly bool Quiet,Protect,Snapshot;
    internal Scanner(bool trayOnly=false,bool protect=false,bool snapshot=false){Quiet=trayOnly;Protect=trayOnly&&protect;Snapshot=snapshot;}

    internal int Hidden,Faults,LastMs;
    internal bool ListReloading;
    internal IntPtr ReloadingTray;
    internal string Build="未检测到",Folder="";
    internal string DiscoveryIssue="";
    internal bool Ambiguous;
    internal HashSet<int> Pids=new HashSet<int>();
    readonly Dictionary<IntPtr,long> dormant=new Dictionary<IntPtr,long>();
    readonly Dictionary<IntPtr,long> wasMain=new Dictionary<IntPtr,long>();
    long refreshed=-8000;
    Task<Scanner> pendingDiscovery;
    long requestedAt;
    internal bool Prefetch;
    readonly Stopwatch watch=Stopwatch.StartNew();
    // Resolve the core that this exact process loaded. The launcher file version
    // may lag behind the active build. Do not infer identity from another PID.
    static readonly Regex CoreVersion=new Regex(@"^[0-9]+\.[0-9]+\.[0-9]+(?:[-.][0-9]+)?\z",RegexOptions.CultureInvariant);
    internal static bool CorePath(string exe,string core,out string folder,out string version) {
        folder=version="";
        if(String.IsNullOrWhiteSpace(exe)||String.IsNullOrWhiteSpace(core)||
           !Path.IsPathRooted(exe)||!Path.IsPathRooted(core))return false;
        const StringComparison comparison=StringComparison.OrdinalIgnoreCase;
        if(!String.Equals(Path.GetFileName(exe),"QQ.exe",comparison)||
           !String.Equals(Path.GetFileName(core),"QQNT.dll",comparison))return false;
        string root=Path.GetDirectoryName(Path.GetFullPath(exe));
        string module=Path.GetFullPath(core);
        string build=Path.GetFileName(Path.GetDirectoryName(module));
        if(String.IsNullOrEmpty(root)||String.IsNullOrEmpty(build)||!CoreVersion.IsMatch(build)||
           !String.Equals(module,Path.Combine(root,"versions",build,"QQNT.dll"),comparison))return false;
        folder=root;version=build;return true;
    }
    internal bool IncludeCore(int pid,string exe,string core) {
        string folder,version;
        if(Ambiguous||!CorePath(exe,core,out folder,out version))return false;
        if(Folder.Length!=0&&(!String.Equals(Folder,folder,StringComparison.OrdinalIgnoreCase)||Build!=version)){
            Conflict("检测到多个 QQ 安装或版本，请仅保留一个后重试。");
            return false;
        }
        Folder=folder;Build=version;Pids.Add(pid);return true;
    }
    void Conflict(string issue){
        Pids.Clear();Build="无法确定";Folder="";Ambiguous=true;DiscoveryIssue=issue;
    }
    internal bool CheckWindows(IEnumerable<Surface> pages){
        if(pages.Where(x=>x.Recent&&x.Elements.Any(n=>n.Has("recent-contact-list")))
                .Select(x=>x.H).Distinct().Take(2).Count()>1)
            Conflict("检测到多个 QQ 消息主窗口，请仅保留一个账号后重试。");
        return !Ambiguous;
    }
    internal bool InstallDiscovery(Scanner result,long started,long now){
        if(Ambiguous||result==null||started<=refreshed||started>now||now-started>=3000)return false;
        // No window, permission, client object or UIA data crosses threads.
        Pids.Clear();Pids.UnionWith(result.Pids);
        Build=result.Build;Folder=result.Folder;DiscoveryIssue=result.DiscoveryIssue;
        Ambiguous=result.Ambiguous;refreshed=started;
        return true;
    }
    internal void Refresh(){
        if(Ambiguous)return;
        long now=watch.ElapsedMilliseconds;
        if(pendingDiscovery!=null&&pendingDiscovery.IsCompleted){
            var done=pendingDiscovery;pendingDiscovery=null;
            if(done.Status==TaskStatus.RanToCompletion&&InstallDiscovery(done.Result,requestedAt,now))return;
        }
        // Re-enumerating the loaded modules in all QQ processes can block
        // the reader for a full frame. Prepare the next set early, keep the
        // original three-second lifetime and fall back to synchronous checks
        // if the work was late. The first discovery is always synchronous.
        if(now-refreshed<3000){
            if(Prefetch&&Snapshot&&Protect&&Pids.Count!=0&&pendingDiscovery==null&&now-refreshed>=2400){
                requestedAt=now;
                pendingDiscovery=Task.Run<Scanner>(delegate{
                    try{
                        var result=new Scanner();result.ReadProcesses();return result;
                    }catch(Exception){return null;}
                });
            }
            return;
        }
        refreshed=now;ReadProcesses();
    }
    void ReadProcesses(){
        Pids.Clear();
        Build="未检测到";Folder="";DiscoveryIssue="";
        bool found=false,unreadable=false;
        int session;
        using(var current=Process.GetCurrentProcess())session=current.SessionId;
        foreach(var p in Process.GetProcessesByName("QQ"))using(p)try{
            if(Ambiguous||p.SessionId!=session)continue;
            found=true;
            string exe=p.MainModule.FileName;
            foreach(ProcessModule module in p.Modules){
                if(String.Equals(module.ModuleName,"QQNT.dll",StringComparison.OrdinalIgnoreCase))
                    IncludeCore(p.Id,exe,module.FileName);
            }
        }catch(Exception){unreadable=true;}
        if(!Ambiguous&&Pids.Count==0){
            if(unreadable)DiscoveryIssue="无法读取 QQ 进程，请尝试让 QQ 和助手均以普通权限运行。";
            else if(found)DiscoveryIssue="QQ 正在启动或客户端结构暂不支持，请确认使用 Windows 版 QQNT。";
        }
    }
    internal List<Surface> Read(){
        var sw=Stopwatch.StartNew();Refresh();Faults=0;ListReloading=false;ReloadingTray=IntPtr.Zero;
        var res=new List<Surface>();
        var handles=Win.Windows(Pids,out Hidden,Quiet,Protect);
        foreach(var h in dormant.Keys.Where(k=>!handles.Contains(k)).ToArray())dormant.Remove(h);
        foreach(var h in wasMain.Keys.Where(k=>!handles.Contains(k)||watch.ElapsedMilliseconds>wasMain[k]).ToArray())wasMain.Remove(h);
        foreach(var h in handles){
            try{
                long until;
                if(dormant.TryGetValue(h,out until)&&watch.ElapsedMilliseconds<until)continue;
                var page=ReadOne(h,Snapshot);
                if(page!=null&&!Pids.Contains(page.Pid)){Faults++;continue;}
                bool listReady=page!=null&&page.Recent&&page.Elements.Any(e=>e.Has("recent-contact-list"));
                if(Protect&&Snapshot&&listReady)wasMain[h]=watch.ElapsedMilliseconds+4200;
                if(page!=null && (Quiet ? page.Tray&&listReady||
                   Protect&&!page.Tray&&(page.Chat||page.Recent) :
                   !page.Tray&&(page.Chat||page.Recent||page.Elements.Any(Rules.IsClose))))res.Add(page);
                // QQNT briefly withdraws every virtualized row on large jumps.
                // Keep only a recently verified main window warm for another read.
                else if(Protect&&Snapshot&&wasMain.ContainsKey(h)){
                    ListReloading=true;dormant.Remove(h);
                    // An empty but still identifiable tray window is evidence
                    // of a transition, never a surface on which to act.
                    if(page!=null&&page.Tray&&Win.TrayHidden(h))
                        ReloadingTray=ReloadingTray==IntPtr.Zero?h:new IntPtr(-1);
                }
                else dormant[h]=watch.ElapsedMilliseconds+(Protect&&Snapshot?900:7000);
            } catch(Exception){Faults++;}
        }
        if(!CheckWindows(res))res.Clear();
        LastMs=(int)sw.ElapsedMilliseconds;
        return res;
    }
    [ThreadStatic] static CacheRequest snapshotRequest;
    [ThreadStatic] static CacheRequest liveRequest;
    [ThreadStatic] static CacheRequest controlRequest;
    // Batch the live properties into one provider call per validation. Only
    // the request shape survives this call, never the values or a permission.
    internal static UI Inspect(UI element){
        if(controlRequest==null){
            var r=new CacheRequest{TreeScope=Scope.Element,AutomationElementMode=AutomationElementMode.None};
            foreach(var prop in new[]{UI.IsEnabledProperty,UI.IsOffscreenProperty,UI.IsPasswordProperty,
                    UI.NameProperty,UI.RuntimeIdProperty,UI.ControlTypeProperty,UI.ClassNameProperty,UI.BoundingRectangleProperty})
                r.Add(prop);
            controlRequest=r;
        }
        return element.GetUpdatedCache(controlRequest);
    }
    internal static string RuntimeOf(UI element){
        var ids=element.GetCachedPropertyValue(UI.RuntimeIdProperty) as int[];
        return ids==null?"":String.Join(".",ids);
    }
    internal static bool CurrentNode(Surface p,Node n,bool final){
        if(n==null||n.El==null||n.R.IsEmpty)return false;
        var check=Inspect(n.El);
        var c=check.Cached;
        if(!c.IsEnabled||c.IsPassword||c.IsOffscreen!=p.BufferedRow(n)||c.ClassName!=n.Css||
            c.ControlType.ProgrammaticName!="ControlType."+n.Role)return false;
        if(n.Role!="Edit"&&(c.Name??"").Trim()!=n.Text)return false;
        if(final&&(n.Runtime.Length==0||Win.Bounds(c.BoundingRectangle)!=n.R))return false;
        return n.Runtime.Length==0||RuntimeOf(check)==n.Runtime;
    }
    static CacheRequest Cache(bool snapshot) {
        var saved=snapshot?snapshotRequest:liveRequest;
        if(saved!=null)return saved;
        var c=new CacheRequest{TreeScope=Scope.Subtree,TreeFilter=Automation.ControlViewCondition,
            AutomationElementMode=snapshot?AutomationElementMode.None:AutomationElementMode.Full};
        foreach(var prop in new[]{UI.NameProperty,UI.ControlTypeProperty,UI.ClassNameProperty,UI.AutomationIdProperty,UI.IsEnabledProperty,
            UI.BoundingRectangleProperty,UI.IsOffscreenProperty,UI.HasKeyboardFocusProperty,UI.IsInvokePatternAvailableProperty,UI.IsValuePatternAvailableProperty,UI.IsPasswordProperty,UI.RuntimeIdProperty})c.Add(prop);
        if(snapshot)snapshotRequest=c;else liveRequest=c;
        return c;
    }
    internal static Surface ReadOne(IntPtr h,bool snapshot=false){
        int pid=Win.Owner(h);if(pid<=0)return null;
        bool tray=!Win.IsWindowVisible(h);
        UI loaded;
        // Get the root and requested properties in the same UIA operation.
        // Discard both immediately after building this frame.
        using(Cache(snapshot).Activate())loaded=UI.FromHandle(h);
        if(loaded==null)return null;
        var n=Make(loaded,0,snapshot);
        if(n.R.Width<96 || n.R.Height<54)return null;
        if(tray==Win.IsWindowVisible(h)||Win.Owner(h)!=pid)return null;
        return new Surface(n){Pid=pid,H=h,Tray=tray,Snapshot=snapshot};
    }
    static Node Make(UI a,int depth,bool snapshot){
        var b=a.Cached;
        var role=b.ControlType.ProgrammaticName.Substring(12);
        bool password=b.IsPassword,offscreen=b.IsOffscreen,allowed=b.IsEnabled&&!password;
        string name=(password||role=="Document"||role=="Window"||role=="Edit")?"":(b.Name??"");
        bool truncated=name.Length>200;
        if(truncated)name=name.Substring(0,200);
        var n=new Node(b.ClassName,name,role,(bool)a.GetCachedPropertyValue(UI.IsInvokePatternAvailableProperty)){
            El=snapshot?null:a,R=Win.Bounds(b.BoundingRectangle),Id=b.AutomationId??"",Focus=b.HasKeyboardFocus,
            Live=!offscreen&&allowed,Offscreen=offscreen&&allowed,
            CanSet=(bool)a.GetCachedPropertyValue(UI.IsValuePatternAvailableProperty)
        };
        n.ExactText&=!truncated&&!password;
        n.Runtime=RuntimeOf(a);
        var children=!password&&depth<64?a.CachedChildren:null;
        if(children!=null)foreach(UI ch in children)n.Add(Make(ch,depth+1,snapshot));
        return n;
    }
}
}

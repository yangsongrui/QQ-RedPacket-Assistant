using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Automation;
using UI=System.Windows.Automation.AutomationElement;

namespace QQNative {
// In-memory scheduling hints only. Neither the score nor a remembered page
// authorizes an action. All packet operations still require fresh UI validation.
internal sealed class HotHistory {
    const int MaxChats=256,MaxEvents=32;
    const long Lifetime=600000;
    sealed class Entry {
        internal readonly Dictionary<int,long> Previews=new Dictionary<int,long>(),Cards=new Dictionary<int,long>();
        internal long Changed,Located,Asked=-60000;
        internal IntPtr Window;
        internal int Pid;
        internal double Pos,View;
        internal int Score(long now){
            // Both views of a packet can arrive in either order. Counting the
            // stronger channel prevents double credit for opening its preview.
            return Math.Max(Active(Previews,now),Active(Cards,now));
        }
        static int Active(Dictionary<int,long> events,long now){
            int count=0;
            foreach(long t in events.Values)if(now>=t&&now-t<Lifetime)count++;
            return count;
        }
    }
    readonly Dictionary<string,Entry> known=new Dictionary<string,Entry>();
    long lastVisit=-60000;
    static string Topic(Surface p,Node row){
        string name=Folders.Title(row);
        return Folders.Label(name)?"":ChatGuard.Key(name);
    }
    void Record(Surface p,string topic,bool card,int stamp,long now){
        if(topic.Length==0)return;
        string key=p.Pid+"."+topic;
        Entry e;
        if(!known.TryGetValue(key,out e)){
            if(known.Count>=MaxChats)known.Remove(known.OrderBy(x=>x.Value.Changed).First().Key);
            known.Add(key,e=new Entry());
        }
        var events=card?e.Cards:e.Previews;
        // Keep expired fingerprints until eviction. A stale visible packet
        // must not renew its original timestamp on every pass.
        if(events.ContainsKey(stamp))return;
        if(events.Count>=MaxEvents)events.Remove(events.OrderBy(x=>x.Value).First().Key);
        events.Add(stamp,now);e.Changed=now;
    }
    static bool Candidate(Kind type,bool words){
        return Rules.Ordinary(type)||words&&type==Kind.Secret;
    }
    internal void Observe(IEnumerable<Surface> pages,long now,bool words=true){
        foreach(var p in pages){
            if(!p.Elements.Any(n=>n.Text.Contains("红包")))continue;
            if(p.Recent)foreach(var r in Rules.Previews(p)){
                if(r.Recalled||!Candidate(r.Type,words))continue;
                var text=r.Row.All().Where(n=>n.Role=="Text"&&n.Text.Length>0).Skip(1)
                    .Select(n=>System.Text.RegularExpressions.Regex.Replace(n.Text,@"\[\d+\+?条\]","").Trim())
                    .Where(s=>s.Length>0&&!System.Text.RegularExpressions.Regex.IsMatch(s,@"^\d+\+?$"));
                Record(p,Topic(p,r.Row),false,Node.Tag(String.Join("|",text)),now);
            }
            if(!p.Chat||!p.Elements.Any(n=>n.Has("wallet-message")||n.Has("red-packet-message")))continue;
            string topic=ChatGuard.Topic(p);
            if(topic.Length==0)continue;
            foreach(var c in Rules.Cards(p)){
                if(c.Done||c.Mobile||c.Own||c.Blocked||!Candidate(c.Type,words))continue;
                // UIA runtime IDs can change on every re-render. Use a stable
                // message ID when available and otherwise err on undercounting.
                var msg=c.Box.Parents().FirstOrDefault(n=>n.Has("message"));
                string id=msg==null?"":msg.Id;
                Record(p,topic,true,Node.Tag(id+"|"+c.Type+"|"+c.Hint),now);
            }
        }
    }
    internal int Count(long now){return known.Values.Count(e=>e.Score(now)>=2);}
    internal int Score(Surface p,Node row,long now){
        Entry e;
        return known.Count>0&&known.TryGetValue(p.Pid+"."+Topic(p,row),out e)?e.Score(now):0;
    }
    internal void Locate(Surface p,Node list,double pos,double view,long now){
        if(known.Count==0||!PagePlan.Valid(pos,view)||view>=99.95||list==null)return;
        foreach(var row in p.Rows){
            if(!row.Live||row.Offscreen||!list.R.Contains(Win.Center(row.R))||!row.Parents().Contains(list))continue;
            Entry e;
            if(!known.TryGetValue(p.Pid+"."+Topic(p,row),out e))continue;
            e.Pid=p.Pid;e.Window=p.H;e.Pos=pos;e.View=view;e.Located=now;
        }
    }
    internal double Revisit(Surface p,double view,double resume,long now){
        if(now-lastVisit<900)return PagePlan.Wait;
        double step=PagePlan.Step(view);
        Entry best=null;long rank=0;
        foreach(var e in known.Values){
            if(e.Pid!=p.Pid||e.Window!=p.H||Math.Abs(e.View-view)>view*.08||e.Pos<step||Math.Abs(e.Pos-resume)<step*1.3||
               now-e.Located>90000)continue;
            long age=now-Math.Max(e.Located,e.Asked);
            if(age<1200)continue;
            int score=e.Score(now);
            if(score<2||score*age<=rank)continue;
            best=e;rank=score*age;
        }
        if(best==null)return PagePlan.Wait;
        best.Asked=lastVisit=now;
        return best.Pos;
    }
}

// UIA's vertical position is a percentage of the scrollable distance, not of
// the full document. Overlap adjacent pages and revisit the head between them.
internal sealed class PagePlan {
    internal double Goal,Resume,View,Last;
    internal long Sent,Started,Hold;
    long lastHead;
    internal bool VisitingHot;
    internal int Hops,Pages,Turns,Tries;
    internal bool Begun,Pending,AtHead,Done;
    string before="";
    double rebind=-1,from;
    int rebinds;
    internal const double Wait=-1;
    internal static bool Valid(double p,double v){
        return p>=0&&p<=100&&v>0&&v<=100&&!double.IsNaN(p)&&!double.IsNaN(v);
    }
    internal static double Step(double view){
        return Math.Min(100,Math.Max(0.00001,100*view/Math.Max(0.001,100-view)*0.92));
    }
    internal void Reset(){
        Goal=Resume=View=Last=0;Sent=Started=Hold=0;Hops=Pages=Tries=0;
        Pending=Begun=Done=AtHead=VisitingHot=false;before="";rebind=-1;rebinds=0;
    }
    internal void Asked(double p,string signature,long now){
        Goal=p;Sent=now;Pending=true;before=signature;rebind=-1;rebinds=0;
    }
    // A renderer can recycle a row between the snapshot and its MSAA lookup.
    // Retry only the requested scroll, always with a fresh row. Never re-dispatch
    // a packet action or reset the whole list on the first missed binding.
    internal void Missed(double p,double target,long now){
        if(VisitingHot){Pending=false;rebind=-1;rebinds=Tries=0;Hold=now+65;return;}
        if(++rebinds>6){Reset();Hold=now+500;return;}
        Pending=false;from=p;rebind=target;Hold=now+Math.Min(270,65*rebinds);
    }
    // Preserve the outer cursor when QQ destroys and recreates the message
    // list during a visit to the folded group list. Never reuse a control.
    internal bool AfterFolder(double p,double v,long now){
        if(!Begun||!Valid(p,v)||Math.Abs(View-v)>Math.Max(.2,View*.12)){
            Reset();return false;
        }
        double target=Pending?Goal:rebind>=0?rebind:Last;
        Pending=false;from=p;rebind=target;rebinds=Tries=0;Hold=now;before="";
        if(p<=Math.Min(.55,Step(v)*.08))lastHead=now;
        return true;
    }
    internal double Next(double p,double v,long now,string signature,bool interleave,Func<double,double> revisit=null,double loaded=1){
        Done=false;
        if(!Valid(p,v)||now<Hold||signature.Length==0)return Wait;
        bool slow=false;
        double step=Step(v),eps=Math.Min(0.55,step*.08);
        if(rebind>=0){
            if(Math.Abs(p-rebind)>eps){
                if(Math.Abs(p-from)<=eps)return rebind;
                Reset();Hold=now+200;return Wait;
            }
            rebind=-1;rebinds=0;Last=p;Tries=0;
        }
        if(Pending){
            if(now-Sent<48)return Wait;
            bool moved=Math.Abs(p-Goal)<=eps;
            if(!moved||before==signature&&Math.Abs(p-Last)>eps&&now-Sent<205){
                if(now-Sent<390)return Wait;
                if(!moved&&(!VisitingHot||Math.Abs(p-Last)>eps)){
                    if(++Tries<2)return Goal;
                    Reset();Hold=now+1200;return Wait;
                }
            }
            slow=now-Sent>=300;
            Pending=false;Tries=0;
        }else if(Begun&&(Math.Abs(p-Last)>eps||Math.Abs(View-v)>Math.Max(0.2,View*.12))){
            Reset();Hold=now+320;return Wait;
        }
        Last=p;View=v;
        if(!Begun){
            if(p>eps)return 0;
            Begun=true;Started=lastHead=now;Hops=0;Pages=0;Resume=0;AtHead=false;
        }
        if(AtHead){
            // One optional extra page after the top check. Always return to
            // the saved cursor before scheduling any further priority work.
            if(!VisitingHot){
                bool spare=!slow&&now-lastHead<650;
                lastHead=now;
                if(spare&&revisit!=null&&Resume>eps){
                    double extra=revisit(Resume);
                    if(extra>=step&&extra<=100&&Math.Abs(extra-Resume)>=step){
                        VisitingHot=true;return extra;
                    }
                }
            }
            AtHead=VisitingHot=false;
            if(Resume>eps){double q=Resume;Resume=0;return q;}
        }
        // A complete buffered tail needs no last scroll to an identical set
        // of rows. The extra distance is measured after the viewport bottom.
        double stride=loaded>1&&loaded<=2?loaded:1;
        double tail=100*v/Math.Max(.001,100-v)*(stride-1);
        Pages++;
        if(p>=100-Math.Min(.012,eps)||v>=99.95||p>eps&&tail>0&&p+tail>=100-.001){
            Done=true;Turns++;Begun=false;Hops=0;Hold=now+(v>=99.95?1300:0);
            return p>eps?0:Wait;
        }
        // Use only the contiguous rows already examined in THIS frame.
        // A slow renderer needs the head on the very next hop, not after a
        // fixed number of pages. Save the deep cursor before coming back.
        var next=Math.Min(100,p+step*stride);
        if(interleave&&p>eps){
            Hops++;
            if(slow||now-lastHead>=510||Hops>=3&&(v>=4||Hops>=5||now-lastHead>=430)){
                Hops=0;Resume=next;AtHead=true;return 0;
            }
        }
        return next;
    }
}

// Only the renderer containing the verified QQ list can receive a local scroll.
// Do not focus it, move the system cursor or generate system input.
internal sealed class ListScroll {
    UI live;
    CacheRequest request;
    string runtime="";
    int pid;
    IntPtr hwnd;
    [DllImport("user32.dll")]static extern bool IsWindowEnabled(IntPtr h);
    [DllImport("user32.dll")]static extern bool GetCursorPos(out System.Drawing.Point pt);
    internal static Node Pane(Surface p){
        var candidates=p.Elements.Where(n=>n.Has("recent-contact-list")&&n.Role=="Pane"&&n.Live&&!n.R.IsEmpty).Take(2).ToList();
        if(candidates.Count!=1||String.IsNullOrEmpty(candidates[0].Runtime))return null;
        Node list=candidates[0];
        if(list.Parents().Skip(1).Any(x=>x.Has("message")||x.Has("chat-msg-area")||x.Has("chat-input-area")||x.Has("lucky-money")))return null;
        return p.Rows.Any(r=>r.Parents().Contains(list))?list:null;
    }
    internal static bool Switching(Surface p){
        return p.Elements.Where(n=>n.Has("recent-contact-list")&&n.Role=="Pane").Take(2).Count()>1;
    }
    internal static bool Filled(Surface p,Node list){
        if(list==null||list.R.Height<1)return false;
        int filled=0,bottom=list.R.Top;
        foreach(var n in p.Rows.Where(r=>r.Parents().Contains(list)&&r.R.IntersectsWith(list.R)).OrderBy(r=>r.R.Top)){
            int end=Math.Min(list.R.Bottom,n.R.Bottom);
            filled+=Math.Max(0,end-Math.Max(bottom,n.R.Top));
            bottom=Math.Max(bottom,end);
        }
        return filled>=list.R.Height*.84;
    }
    // QQ often exposes more rows than fit on screen. A count cannot tell
    // which side of the viewport they are on. Measure only a connected run
    // of distinct, accessible rows below the top of the current list.
    internal static double Loaded(Surface p,Node list){
        if(list==null||list.R.Height<1||list.R.Width<1||p.Permit==null||
           !p.Permit.MainPriority||p.Permit.YieldInput||!p.Snapshot)return 1;
        var ids=new HashSet<string>();
        int end=list.R.Top,rows=0;
        foreach(var n in p.Rows.Where(r=>r.R.Bottom>list.R.Top&&r.Parents().Contains(list)).OrderBy(r=>r.R.Top)){
            var r=n.R;
            if(!n.Clickable||n.Role!="Group"||String.IsNullOrEmpty(n.Runtime)||!ids.Add(n.Runtime)||
               r.Width<list.R.Width*.8||r.Left<list.R.Left-2||r.Right>list.R.Right+2||
               r.Height<8||r.Height>list.R.Height/2||r.Top>end+1||rows>0&&r.Top<end-1||
               Folders.Title(n).Length==0)break;
            end=r.Bottom;rows++;
            if(end-list.R.Top>=2*list.R.Height)break;
        }
        return rows>=3?Math.Max(1,Math.Min(2,(end-list.R.Top)/(double)list.R.Height)):1;
    }
    internal static bool ActiveList(Surface p,Node list,bool observeHeld=false){
        if(list==null||p.Permit==null||!p.Permit.MainPriority||p.Permit.YieldInput&&!observeHeld||p.Permit.Detached||!Win.CanRead(p)||!IsWindowEnabled(p.H))return false;
        if(InlinePhrase.Visible(p)||p.Elements.Any(n=>Rules.IsClose(n)||n.Has("context-menu")||n.Has("multi-select")||
            n.Has("search-header")||n.Has("record-panel")||n.Has("search-result-item")||
            n.Role=="Edit"&&n.Focus&&n.Parents().Any(t=>t.Has("q-search")||t.Has("search-bar-input")||t.Has("search-input"))))return false;
#if CHAT_MOCK
        if(p.Permit.Guard.MockFront!=null)return true;
#endif
        return Win.Class(p.H)=="Chrome_WidgetWin_1"&&list.Has("q-scroll-view");
    }
    internal static bool PointerBusy(Surface p,Node list){
        if(p.Tray)return false;
#if CHAT_MOCK
        if(p.Permit!=null&&p.Permit.Guard.MockFront!=null)return false;
#endif
        System.Drawing.Point pt;
        if(!GetCursorPos(out pt))return true;
        return Win.InWindow(p.H,pt)&&list.R.Contains(pt);
    }
    internal void Clear(){live=null;runtime="";pid=0;hwnd=IntPtr.Zero;}
    bool Bind(Surface p,Node list,out double pos,out double view,bool observeHeld=false) {
        pos=view=0;
        if(!ActiveList(p,list,observeHeld))return false;
        if(live==null||p.H!=hwnd||p.Pid!=pid||runtime!=list.Runtime){
            Clear();
            // A freshly rebound live pane is already scoped to this window.
            // Its current runtime, geometry and scroll properties are checked
            // below in one batch, without searching the entire client again.
            var element=p.Snapshot?null:list.El;
            if(element==null){
                var root=UI.FromHandle(p.H);
                if(root==null)return false;
                element=root.FindFirst(TreeScope.Descendants,new PropertyCondition(UI.ClassNameProperty,list.Css));
                if(element==null||String.Join(".",element.GetRuntimeId())!=list.Runtime)return false;
            }
            live=element;runtime=list.Runtime;pid=p.Pid;hwnd=p.H;
        }
        // Refresh all safety properties in one provider round trip. Never
        // reuse cached values between a read and the final move check.
        if(request==null){
            request=new CacheRequest{TreeScope=TreeScope.Element,AutomationElementMode=AutomationElementMode.None};
            foreach(var prop in new[]{UI.IsEnabledProperty,UI.IsOffscreenProperty,UI.IsPasswordProperty,
                UI.ControlTypeProperty,UI.ClassNameProperty,UI.BoundingRectangleProperty,UI.RuntimeIdProperty,
                UI.IsScrollPatternAvailableProperty,ScrollPattern.VerticallyScrollableProperty,
                ScrollPattern.VerticalScrollPercentProperty,ScrollPattern.VerticalViewSizeProperty})request.Add(prop);
        }
        var snapshot=live.GetUpdatedCache(request);
        var c=snapshot.Cached;
        if(!c.IsEnabled||c.IsOffscreen||c.IsPassword||c.ControlType!=ControlType.Pane||
           !c.ClassName.Split(' ').Contains("recent-contact-list")||Win.Bounds(c.BoundingRectangle)!=list.R||
           Scanner.RuntimeOf(snapshot)!=runtime){Clear();return false;}
        if(!(bool)snapshot.GetCachedPropertyValue(UI.IsScrollPatternAvailableProperty)){
            if(p.Rows.Any(n=>n.Offscreen||n.R.Top<list.R.Top-3||n.R.Bottom>list.R.Bottom+3))return false;
            view=100;return true;
        }
        if(!(bool)snapshot.GetCachedPropertyValue(ScrollPattern.VerticallyScrollableProperty,true)){view=100;return true;}
        pos=(double)snapshot.GetCachedPropertyValue(ScrollPattern.VerticalScrollPercentProperty,true);
        view=(double)snapshot.GetCachedPropertyValue(ScrollPattern.VerticalViewSizeProperty,true);
        return PagePlan.Valid(pos,view);
    }
    internal bool Read(Surface p,Node list,out double pos,out double view){
        pos=view=0;
        try{return Bind(p,list,out pos,out view,p.Snapshot&&p.Permit!=null&&p.Permit.TopOnly);}catch{Clear();return false;}
    }
    internal bool Move(Surface p,Node list,double target,Func<bool> stop){
        if(target<0||target>100||double.IsNaN(target)||stop()||live==null)return false;
        try{
            double startPos,startView,pos,view;
            if(!Bind(p,list,out startPos,out startView)||startView>=99.95||stop())return false;
            if(PointerBusy(p,list)||!ActiveList(p,list)||stop())return false;
            var anchor=p.Rows.Where(n=>n.Live&&list.R.Contains(n.R)&&n.Parents().Contains(list))
                .OrderBy(n=>Math.Abs(Win.Center(n.R).Y-Win.Center(list.R).Y)).FirstOrDefault();
            if(anchor==null)return false;

            var service=AccessibleList.Service(TrayAction.ScrollAnchor(p,anchor));
            if(service==null||stop()||!ActiveList(p,list)||!Bind(p,list,out pos,out view)||PointerBusy(p,list))return false;
            if(view!=startView||pos!=startPos)return false;
            int offset=(int)Math.Round((target-pos)*list.R.Height*(100.0-view)/(100.0*view));
            if(stop()||!Win.CanRead(p)||p.Permit.BlockedNow(p))return false;
            int hr=service.ScrollToPoint(0,anchor.R.Left-(list.R.Left-p.Root.R.Left),anchor.R.Top-offset-(list.R.Top-p.Root.R.Top));
            if(p.Permit.Front!=p.H&&Win.GetForegroundWindow()==p.H)p.Permit.Guard.AfterAction(p.Permit);
#if CHAT_MOCK
            if(Environment.GetCommandLineArgs().Contains("-v"))Console.WriteLine("scroll hr="+hr+" pos="+pos+" target="+target+" dy="+offset+" top="+list.R.Top+" root="+p.Root.R.Top+" row="+anchor.R.Top);
#endif
            return hr>=0;
        }catch{Clear();return false;}
    }
}

// Measure observed time away from a fully loaded head. Ordinary scan period,
// time in a wallet popup and the time of the sender's message are different.
internal sealed class HeadTiming {
    long last=-1;
    bool away;
    internal void Clear(){last=-1;away=false;}
    internal void Leave(){away=last>=0;}
    internal void Observe(double pos,double view,long now,Totals totals){
        if(!PagePlan.Valid(pos,view)||now<last){Clear();return;}
        if(pos>Math.Min(.012,PagePlan.Step(view)*.08)){Leave();return;}
        if(away&&last>=0&&now>last){
            totals.HeadGapMs=(int)Math.Min(Int32.MaxValue,now-last);
            totals.PeakHeadMs=Math.Max(totals.PeakHeadMs,totals.HeadGapMs);
        }
        last=now;away=false;
    }
}
internal sealed class VisitCounts {
    readonly HashSet<string> seen=new HashSet<string>(),quiet=new HashSet<string>(),nested=new HashSet<string>();
    readonly HashSet<string> round=new HashSet<string>(),roundMuted=new HashSet<string>();
    internal void Observe(Surface p,bool folder,Totals t,bool includeMain=true){
        foreach(var row in p.Rows){
            string name=Folders.Title(row);
            if(name.Length==0||Folders.Label(name))continue;
            string key=Rules.ShortKey(name);
            if(seen.Count<20000)seen.Add(key);
            if(!folder&&includeMain&&round.Count<20000)round.Add(key);
            if(row.All().Any(x=>x.Has("no-disturb-icon"))){
                if(quiet.Count<20000)quiet.Add(key);
                if(!folder&&includeMain&&roundMuted.Count<20000)roundMuted.Add(key);
            }
            if(folder&&nested.Count<20000)nested.Add(key);
        }
        t.Seen=seen.Count;t.SeenMuted=quiet.Count;t.SeenFolders=nested.Count;
    }
    internal void Complete(Totals t,long ms){
        t.Rounds++;t.LastSize=round.Count;t.LastMuted=roundMuted.Count;
        t.LastSpan=(int)Math.Min(999999,Math.Max(0,ms));
        Restart();
    }
    internal void Restart(){round.Clear();roundMuted.Clear();}
    internal static string Signature(Surface p){
        var m=p.Rows.Select(x=>Rules.RowKey(p,x)).Where(x=>x.Length>0).ToArray();
        return m.Length==0?"":Rules.ShortKey(String.Join(":",m));
    }
}
}

namespace QQNative {
internal enum FolderAction { Enter, Back, Restore }
internal static class Folders {
    internal static string Title(Node row){
        var t=row.All().FirstOrDefault(x=>x.Role=="Text"&&x.Text.Length>0);
        return t==null?"":t.Text;
    }
    internal static bool Label(string name){return name=="群助手"||name=="群聊助手"||name=="折叠的群聊";}
    internal static bool Inside(Surface page){
        return page.Elements.Any(n=>n.Live&&n.Role=="Text"&&Label(n.Text)&&
           !n.Parents().Any(t=>t.Has("recent-contact-item")||t.Has("chat-msg-area")||t.Has("message")||t.Has("chat-header__contact-name")))&&
           page.Elements.Any(n=>n.Live&&n.Has("list-back")&&Title(n)=="返回");
    }
    internal static bool CleanSublist(Surface p){
        if(!Inside(p)||ListScroll.Switching(p)||p.Rows.Any(n=>Label(Title(n))))return false;
        var pane=ListScroll.Pane(p);
        return pane!=null&&p.Rows.All(n=>n.Parents().Contains(pane));
    }
    internal static Node Header(Surface page){
        if(Inside(page))return null;
        var matches=page.Rows.Where(n=>{
            if(!n.Clickable||n.Has("recent-contact-item--selected")||!n.Parents().Any(t=>t.Has("recent-contact-list")))return false;
            var labels=n.All().Where(x=>x.Role=="Text"&&x.Text.Length>0).Select(x=>x.Text).ToList();
            return labels.Count==3&&Label(labels[0])&&n.All().Any(a=>a.Has("item__content")&&a.Kids.Any(k=>k.Role=="Image"))&&
                System.Text.RegularExpressions.Regex.IsMatch(labels[2],@"^\d{1,4}\+?个群聊有新消息$")&&
                !n.All().Any(x=>x.Role=="Hyperlink"||x.Role=="Edit");
        }).Take(2).ToList();
        return matches.Count==1?matches[0]:null;
    }
    internal static string Stamp(Node n){return Rules.ShortKey(String.Join("|",n.All().Where(x=>x.Role=="Text").Select(x=>x.Text)));}
    // Identity only. This is also used while a packet is busy, when a
    // navigation action would not be allowed. Pick rechecks all permissions.
    internal static Node Back(Surface p){
        var back=p.Elements.Where(n=>n.Live&&n.Has("list-back")).Take(2).ToArray();
        if(back.Length!=1)return null;
        var b=back[0];
        if(!b.Clickable||b.Role!="Group"||String.IsNullOrEmpty(b.Runtime)||Title(b)!="返回"||
           b.Parents().Any(x=>x.Has("message")||x.Has("recent-contact-item")||x.Has("chat-msg-area")||x.Has("lucky-money"))||
           b.All().Any(x=>x.Role=="Hyperlink"||x.Role=="Edit"))return null;
        return b;
    }
    internal static Node Pick(Surface p,FolderAction kind,string name){
        if(p.Permit==null||!p.Permit.MainPriority||p.Permit.InQQ||p.Permit.YieldInput||!p.Silent||
            p.Elements.Any(Rules.IsClose)||p.Chat&&ChatGuard.HasContent(p))return null;
        if(kind==FolderAction.Enter){
            var header=Header(p);
            return header!=null&&Stamp(header)==name?header:null;
        }
        if(kind==FolderAction.Back)return Inside(p)?Back(p):null;
        if(Inside(p)||p.Chat||ChatGuard.Topic(p)!=""||p.Selected!=""||name.Length==0||Label(name))return null;
        var exact=p.Rows.Where(n=>Title(n)==name&&n.Clickable&&n.Parents().Any(t=>t.Has("recent-contact-list"))).Take(2).ToList();
        return exact.Count==1?exact[0]:null;
    }
    internal static bool Invoke(Surface p,FolderAction action,string key,Func<bool> abort,string manualPage=null,WindowFlows flows=null){
        var target=Pick(p,action,key);
        if(target==null||abort()||!Win.CanRead(p)||p.Permit.BlockedNow(p))return false;
        try{
            var q=Scanner.ReadOne(p.H);
            if(q==null||q.Pid!=p.Pid||q.Tray!=p.Tray||abort())return false;
            q.Permit=p.Permit;
            if(!Win.CanUse(q)||p.Selected!=q.Selected||ChatGuard.Topic(p)!=ChatGuard.Topic(q))return false;
            var pane=ListScroll.Pane(q);
            if(!ListScroll.ActiveList(q,pane)||ListScroll.PointerBusy(q,pane))return false;
            if(manualPage!=null&&(action!=FolderAction.Back||manualPage!=FolderReturn.Identity(q)))return false;
            var item=Pick(q,action,key);
            if(item==null||item.Runtime.Length==0||!DesktopActions.Same(item,target)||abort())return false;
            if(action==FolderAction.Enter&&(flows==null||Rules.Previews(q).Any(flows.BeforeFolder)))return false;
            if(q.Permit.BlockedNow(q))return false;
            return TrayAction.Execute(q,item,()=>abort()||q.Permit.BlockedNow(q),delegate{});
        }catch{return false;}
    }
}

// A user's request is for one specific, continuously observed tray sublist.
// There is deliberately no persistent permission and no retry queue. Never
// surface the target window, its title or any conversation data in the token.
internal sealed class FolderReturn {
    string page,token;
    long last;
    int epoch;
    bool seen;
    internal static bool Enabled(Options c){
        return (c.TopOnly||c.Sweep&&c.Folders)&&c.Priority&&c.Quiet&&c.Follow&&c.Protect&&!c.ObserveOnly&&!c.Stopped();
    }
    internal static string Identity(Surface p){
        if(p==null||!p.Tray||p.Pid<=0||p.H==IntPtr.Zero||p.Permit==null||
           p.Permit.Target!=p.H||p.Permit.ProcessId!=p.Pid||p.Permit.Front==IntPtr.Zero||
           p.Permit.Front==p.H||p.Permit.Detached||p.Permit.InQQ||p.Permit.YieldInput||
           !p.Permit.MainPriority||!Folders.CleanSublist(p)||ChatGuard.Editing(p))return null;
        var back=Folders.Pick(p,FolderAction.Back,"");
        if(back==null||back.R.IsEmpty)return null;
        var list=ListScroll.Pane(p);
        return String.Join("\n",p.Pid.ToString(),p.H.ToInt64().ToString(),list.Runtime,
            back.Runtime,back.R.ToString(),p.Selected,ChatGuard.Topic(p));
    }
    internal void Clear(){page=token=null;seen=false;}
    internal string Begin(Options c,Totals t,long now){
        t.FolderReturnKey=null;
        string request=Interlocked.Exchange(ref c.FolderReturnRequest,null);
        int current=Volatile.Read(ref c.FolderEpoch);
        if(!seen||now<last||now-last>1200||epoch!=current||!Enabled(c))Clear();
        epoch=current;last=now;seen=false;
        return request;
    }
    internal bool Current(Options c){return Enabled(c)&&epoch==Volatile.Read(ref c.FolderEpoch);}
    internal bool Check(string id,string request,Totals t){
        if(id==null){Clear();return false;}
        seen=true;
        if(id!=page){page=id;token=null;return false;}
        // Never act on the first frame, a changed page, or an old button.
        if(request!=null){
            bool allowed=token!=null&&token==request;
            Clear();return allowed;
        }
        if(token==null)token=Guid.NewGuid().ToString("N");
        t.FolderReturnKey=token;
        return false;
    }
}

// A slow transition may complete while the reader is stalled. This proof is
// created before one tray Enter and retained only if that invocation succeeds.
// A timestamp is sufficient to veto recovery after input. No input is recorded.
internal sealed class FolderArrival {
    internal enum Status { Reject, Wait, Verified }
    readonly Options cfg;
    readonly Func<uint?> lastInput;
    readonly uint? stamp;
    readonly int epoch,pid;
    readonly IntPtr handle,front;
    readonly bool visible;
    readonly long sent;
    readonly string pane,selected,topic;
    string candidate;
    long first;
    internal FolderArrival(Options options,Surface p,long now,Func<uint?> input){
        cfg=options;epoch=Volatile.Read(ref cfg.FolderEpoch);visible=cfg.SweepVisible;
        pid=p.Pid;handle=p.H;front=p.Permit.Front;sent=now;
        var list=ListScroll.Pane(p);
        pane=list==null?null:list.Runtime;selected=p.Selected;topic=ChatGuard.Topic(p);
        lastInput=input;
        if(p.Tray&&pane!=null&&Same(p))stamp=input();
    }
    bool Same(Surface p){
        return p!=null&&p.Tray&&p.H==handle&&p.Pid==pid&&pid>0&&handle!=IntPtr.Zero&&
            p.Permit!=null&&p.Permit.ProcessId==pid&&p.Permit.Target==handle&&p.Permit.Front==front&&
            front!=IntPtr.Zero&&front!=handle&&p.Permit.MainPriority&&!p.Permit.Detached&&!p.Permit.InQQ&&!p.Permit.YieldInput;
    }
    internal bool Quiet {
        get{return stamp.HasValue&&FolderReturn.Enabled(cfg)&&cfg.SweepVisible==visible&&
            Volatile.Read(ref cfg.FolderEpoch)==epoch&&lastInput()==stamp;}
    }
    internal bool Current(Surface p,long now){return now>=sent&&now-sent<60000&&Same(p)&&Quiet;}
    // A still-loading list has a shorter bound. The one-minute limit only
    // accommodates a late observation of a sublist that has already arrived.
    internal bool Loading(long now){return candidate==null&&now>=sent&&now-sent<15000&&Quiet;}
    internal Status Probe(Surface p,long now){
        if(!Current(p,now))return Status.Reject;
        string id=FolderReturn.Identity(p);
        if(id==null){
            var list=ListScroll.Pane(p);
            if(!Loading(now)||list==null||list.Runtime!=pane||ListScroll.Switching(p)||
                Folders.Header(p)==null||p.Selected!=selected||ChatGuard.Topic(p)!=topic||
                p.Elements.Any(Rules.IsClose)||ChatGuard.Editing(p))return Status.Reject;
            return Status.Wait;
        }
        if(candidate==null){candidate=id;first=now;return Status.Wait;}
        if(candidate!=id||now<first||now-first>1200)return Status.Reject;
        return now-first<50?Status.Wait:Status.Verified;
    }
}

internal sealed class FolderVisit {
    enum Mode { Idle,Opening,Checking,Leaving,Finding,Confirm }
    Mode state;
    // QQ in the tray may keep the old view or remove all of its rows for
    // several seconds. Wait for the transition, never dispatch a second click.
    const int TrayTransition=6500;
    bool fromTray;
    readonly Options cfg;
    readonly Func<uint?> input;
    FolderArrival arrival;
    bool late;
    long resumeEntry;
    long until,lastEntry=-60000,lastCheck=-60000;
    string anchor="",topic="",lastStamp="",ownedPane="",ownedBack="";
    long missingSince=-1;
    bool visitReported,returnReported;
    int lastRound=-1;
    double at;
    internal readonly PagePlan Inner=new PagePlan();
    internal FolderVisit(Options options,Func<uint?> lastInput){cfg=options;input=lastInput;}
    internal bool Active{get{return state!=Mode.Idle;}}
    internal bool SameDisplay(Surface p){return fromTray==p.Tray;}
    internal bool Current(Surface p,long now){return !late||arrival!=null&&arrival.Current(p,now);}
    internal bool Revoked{get{return late&&(arrival==null||!arrival.Quiet);}}
    internal void DropProof(long now){
        arrival=null;
        if(late){Cancel();HoldEntry(now);}
    }
    internal bool WaitingForView(long now){
        if(!fromTray)return false;
        if(now<until)return state==Mode.Opening&&!late||state==Mode.Leaving&&!Revoked;
        return state==Mode.Opening&&arrival!=null&&arrival.Loading(now);
    }
    internal bool Nesting{get{return state==Mode.Opening||state==Mode.Checking||state==Mode.Leaving;}}
    internal void Cancel(){
        state=Mode.Idle;Inner.Reset();anchor=topic=ownedPane=ownedBack="";until=0;missingSince=-1;
        arrival=null;late=false;
    }
    internal void Remember(Surface p,double pos){
        if(Active||Folders.Inside(p))return;
        string current=ChatGuard.Topic(p);
        if(topic!=current){anchor="";topic=current;}
        if(!p.Chat){anchor="";return;}
        if(current=="")return;
        var row=p.Rows.FirstOrDefault(n=>n.Has("recent-contact-item--selected"));
        if(row==null)return;
        string key=Folders.Title(row);
        if(key.Length>0&&!Folders.Label(key)&&p.Rows.Count(n=>Folders.Title(n)==key)==1&&ChatGuard.Key(key)==current){
            anchor=key;at=pos;
        }
    }
    internal bool TryEnter(Surface p,long now,int round,bool beginning,double pos,WindowFlows flows,Func<bool> abort){
        if(Active||now<resumeEntry||now-lastEntry<2400||p.Permit.InQQ||p.Chat&&(anchor==""||ChatGuard.Key(anchor)!=ChatGuard.Topic(p))||
           p.Chat&&ChatGuard.HasContent(p)||Folders.Inside(p))return false;
        var item=Folders.Header(p);if(item==null)return false;
        var stamp=Folders.Stamp(item);
        bool nearHead=pos<.4;
        if(lastStamp==stamp){
            if(now-lastCheck<12000)return false;
            if(now-lastCheck<30000&&(round==lastRound||nearHead&&!beginning))return false;
        }
        lastEntry=now;
        var call=Stopwatch.StartNew();
        var proof=p.Tray?new FolderArrival(cfg,p,now,input):null;
        if(!Folders.Invoke(p,FolderAction.Enter,stamp,abort,flows:flows))return false;
        arrival=proof;
        lastStamp=stamp;lastCheck=now;lastRound=round;
        fromTray=p.Tray;
        state=Mode.Opening;until=now+call.ElapsedMilliseconds+(fromTray?TrayTransition:2000);return true;
    }
    internal void HoldEntry(long now){lastEntry=now;resumeEntry=now+12000;}
    // Track the sublist on every complete scan, even when a packet or its
    // result owns the next action. Looking at identities never invokes Back.
    internal void Track(Surface p,long now,Action<string> log){
        if(state==Mode.Opening){
            if(late||now>=until){
                var result=arrival==null?FolderArrival.Status.Reject:arrival.Probe(p,now);
                if(result==FolderArrival.Status.Reject){
                    Cancel();if(fromTray)HoldEntry(now);
                    log("群助手切页超时，未自动返回。");return;
                }
                late=true;
                if(result==FolderArrival.Status.Wait)return;
                // A long stall must not exhaust the normal revisit interval
                // and immediately send another Enter for the same summary.
                lastCheck=now;
                log("群助手切页较慢，已连续核对同一托盘子页。");
            }
            if(!Folders.CleanSublist(p))return;
            var back=Folders.Back(p);
            if(back==null)return;
            if(!late)arrival=null;
            ownedPane=ListScroll.Pane(p).Runtime;ownedBack=back.Runtime;
            if(!visitReported){log("已进入群助手，正在检查折叠会话。");visitReported=true;}
            state=Mode.Checking;Inner.Reset();until=now+7000;
            return;
        }
        if(state!=Mode.Checking)return;
        var sameBack=Folders.Back(p);
        var pane=ListScroll.Pane(p);
        if(sameBack==null||sameBack.Runtime!=ownedBack||pane!=null&&pane.Runtime!=ownedPane||
           missingSince>=0&&now-missingSince>350){Cancel();log("群助手控件发生变化，已放弃自动返回。");return;}
        if(!Folders.CleanSublist(p)){
            if(missingSince<0)missingSince=now;
            if(now>=until)Cancel();
            return;
        }
        missingSince=-1;
    }
    internal bool Expired(long now){return state==Mode.Checking&&missingSince<0&&now>=until;}
    internal void Leave(Surface p,long now,Func<bool> abort,Action<string> log){
        var call=Stopwatch.StartNew();
        var id=late?FolderReturn.Identity(p):null;
        if((!late||id!=null)&&Folders.Invoke(p,FolderAction.Back,"",abort,id)){
            state=Mode.Leaving;until=now+call.ElapsedMilliseconds+(fromTray?TrayTransition:1800);
        }else if(now>=until){Cancel();log("群助手返回控件已变化，已停止自动返回。");}
    }
    // A user-opened sublist is never auto-closed. Only an assistant-owned
    // folder can be left, and only a uniquely verified previous row restored.
    internal bool Continue(Surface p,Node pane,double pos,double view,long now,Totals t,ListScroll bar,
       Func<bool> abort,Action<string> log){
        bool inside=Folders.Inside(p);
        if(state==Mode.Idle)return false;
        if(state==Mode.Opening){t.RangeState="等待群助手列表";return true;}
        if(state==Mode.Checking){
            if(missingSince>=0){t.RangeState="等待群助手刷新";return true;}
            t.RangeState="检查群助手";
            var next=Inner.Next(pos,view,now,VisitCounts.Signature(p),false);
            if(Inner.Done||now>=until){
                Leave(p,now,abort,log);
                return true;
            }
            if(next>=0){
                if(bar.Move(p,pane,next,abort))Inner.Asked(next,VisitCounts.Signature(p),now);
                else Inner.Missed(pos,next,now);
            }
            return true;
        }
        if(state==Mode.Leaving){
            t.RangeState="返回主会话列表";
            if(inside){if(now>=until){Cancel();log("QQ 尚未退出群助手，已停止重复操作。");}return true;}
            if(p.Chat||p.Selected!=""||anchor==""){
                if(!returnReported&&anchor!=""&&ChatGuard.Topic(p)==ChatGuard.Key(anchor)){
                    log("群助手巡检结束，已核对原对话。");returnReported=true;
                }
                if(!returnReported&&anchor==""){
                    log("群助手巡检结束，继续检查主列表。");returnReported=true;
                }
                Cancel();return true;
            }
            state=Mode.Finding;until=now+1400;
        }
        if(state==Mode.Finding){
            t.RangeState="核对原对话";
            if(inside||p.Chat||p.Selected!=""||now>=until){
                if(now>=until&&!p.Chat)log("未能唯一定位原对话，已返回消息列表。");
                Cancel();return true;
            }
            if(Folders.Pick(p,FolderAction.Restore,anchor)!=null){
                if(Folders.Invoke(p,FolderAction.Restore,anchor,abort)){state=Mode.Confirm;until=now+1600;}
            }else if(Math.Abs(pos-at)>.2&&now<until-1000)bar.Move(p,pane,at,abort);
            return true;
        }
        if(state==Mode.Confirm){
            t.RangeState="恢复原对话";
            var title=ChatGuard.Topic(p);
            if(p.Chat&&title!=""||now>=until){
                if(p.Chat&&title!=""&&title==ChatGuard.Key(anchor)){
                    if(!returnReported){log("群助手巡检结束，已核对原对话。");returnReported=true;}
                }else log("QQ 未确认恢复原对话，未重复点击。");
                Cancel();
            }
            return true;
        }
        return false;
    }
}
}

namespace QQNative {
// Exclusive first-viewport mode. A sublist never reaches the packet parser.
// The only automatic navigation is an upward correction while QQ is idle in
// the background. Each preview still needs a second, live first-page proof.
internal sealed class TopWatch {
    readonly Options cfg;
    readonly Action<string> log;
    readonly ListScroll bar=new ListScroll();
    readonly FolderReturn manual=new FolderReturn();
    long retry;
    int failures;
    internal TopWatch(Options options,Action<string> notify){cfg=options;log=notify;}
    internal static bool Enabled(Options c){
        return c.TopOnly&&c.Priority&&c.Quiet&&c.Protect&&c.Follow&&!c.ObserveOnly&&!c.Stopped();
    }
    internal void Clear(){
        bar.Clear();manual.Clear();retry=0;failures=0;
    }
    internal static bool SublistOrChanging(Surface p){
        return p==null||ListScroll.Switching(p)||p.Elements.Any(n=>n.Has("list-back")||
            n.Live&&n.Role=="Text"&&Folders.Label(n.Text)&&
            !n.Parents().Any(a=>a.Has("recent-contact-item")||a.Has("message")||
                a.Has("chat-msg-area")||a.Has("chat-header__contact-name")));
    }
    internal static bool AtHead(double pos,double view){
        return PagePlan.Valid(pos,view)&&pos<=Math.Min(.012,PagePlan.Step(view)*.06);
    }
    internal static bool BindRows(Surface p,Node list,double pos,double view){
        p.TopRows=null;
        if(p.Permit==null||!p.Permit.TopOnly||!p.Permit.MainPriority||p.Permit.Detached||
           list==null||list!=ListScroll.Pane(p)||SublistOrChanging(p)||!AtHead(pos,view)||
           view<99.95&&!ListScroll.Filled(p,list))return false;
        var visible=p.Rows.Where(n=>n.Live&&!n.Offscreen&&n.R.IntersectsWith(list.R)&&n.Parents().Contains(list))
            .OrderBy(n=>n.R.Top).ToArray();
        if(visible.Length==0||Math.Abs(visible[0].R.Top-list.R.Top)>3||
           p.Rows.Any(n=>n.R.Bottom<=list.R.Top&&n.Parents().Contains(list)&&!n.R.IsEmpty))return false;
        p.TopRows=visible.Where(n=>!Folders.Label(Folders.Title(n))).ToArray();
        return true;
    }
    internal static bool BindLive(Surface p){
        var permit=p.Permit;
        if(p.Snapshot||permit==null||!permit.TopOnly||!permit.AtTop||permit.YieldInput)return false;
        var list=ListScroll.Pane(p);
        double pos,view;
        return list!=null&&permit.TopPane==list.Runtime&&new ListScroll().Read(p,list,out pos,out view)&&
            BindRows(p,list,pos,view);
    }
    internal static bool MayReturn(Surface p,bool unsafeGap){
        return !unsafeGap&&p!=null&&p.Permit!=null&&p.Permit.TopOnly&&p.Permit.MainPriority&&
               !p.Permit.Detached&&!p.Permit.InQQ&&!p.Permit.YieldInput&&p.Permit.Target==p.H&&
               p.Permit.ProcessId==p.Pid&&p.Permit.Front!=IntPtr.Zero&&p.Permit.Front!=p.H&&
               !SublistOrChanging(p)&&!p.Elements.Any(Rules.IsClose);
    }
    void OfferReturn(Surface p,string request,Totals t){
        if(!Enabled(cfg)||!manual.Current(cfg)||t.ReceiptKey!=null)return;
        string id=FolderReturn.Identity(p);
        if(id==null||!ListScroll.ActiveList(p,ListScroll.Pane(p)))return;
        t.RangeState="已跳过群助手，可手动返回主列表";
        if(!manual.Check(id,request,t))return;
        bool sent=Folders.Invoke(p,FolderAction.Back,"",()=>!Enabled(cfg)||!manual.Current(cfg)||!Win.CanRead(p),id);
        Clear();
        t.RangeState=sent?"等待 QQ 返回主列表":"页面已变化，取消返回";
        log(sent?"已按你的指令请求返回主列表。":"群助手页面已变化，未继续操作。");
    }
    internal void Frame(List<Surface> pages,WindowFlows flow,long now,bool unsafeGap=false){
        var t=flow.T;
        t.Wide=false;t.TopOnly=true;t.AtTop=false;t.RangeState="等待主列表";
        var request=manual.Begin(cfg,t,now);
        var mains=pages.Where(x=>x.Permit!=null&&x.Permit.MainPriority).Take(2).ToArray();
        var p=mains.Length==1?mains[0]:null;
        if(!Enabled(cfg)||p==null||SublistOrChanging(p)){
            bar.Clear();
            flow.Frame(pages.Where(x=>x.Permit!=null&&x.Permit.Detached&&!x.Permit.MainPriority).ToList(),now);
            if(p!=null&&Enabled(cfg)){
                bool inside=Folders.Inside(p);
                t.RangeState=inside?"已跳过群助手，等待主列表":"等待列表切换完成";
                if(inside&&!unsafeGap)OfferReturn(p,request,t);
            }
            return;
        }
        manual.Clear();
        var permit=p.Permit;
        permit.TopOnly=true;permit.AtTop=false;permit.TopPane=null;p.TopRows=null;
        var pane=ListScroll.Pane(p);
        double pos=0,view=0;
        bool measured=pane!=null&&bar.Read(p,pane,out pos,out view);
        if(measured&&BindRows(p,pane,pos,view)){
            permit.AtTop=t.AtTop=true;permit.TopPane=pane.Runtime;
            t.RangeState="正在检查首屏";retry=0;failures=0;
        }else t.RangeState=!measured||AtHead(pos,view)?"等待首屏加载":
            permit.InQQ?"QQ 在前台，暂不回顶":"列表偏离顶部，等待后台回顶";
        // Visible cards and pending results do not depend on the position of
        // the left pane. Process them before even considering a correction.
        flow.Frame(pages,cfg.ElapsedMs==null?now:Math.Max(now,cfg.ElapsedMs()));
        if(!measured||AtHead(pos,view)||view>=99.95||now<retry||flow.Occupied||flow.Busy(p)||
           !MayReturn(p,unsafeGap)||ListScroll.PointerBusy(p,pane)||!ListScroll.Filled(p,pane))return;
        Func<bool> stop=()=>!Enabled(cfg)||!manual.Current(cfg)||permit.InQQ||
            !Win.CanRead(p)||permit.BlockedNow(p)||!p.Tray&&Win.MouseBusy;
        if(stop())return;
        // Do not hammer a provider which acknowledges a move but stays put.
        bool sent=bar.Move(p,pane,0,stop);
        retry=now+(++failures<=2?1500:12000);
        if(sent){t.TopReturns++;t.RangeState="已请求回顶，等待首屏";}
        else t.RangeState="暂时无法回顶，可手动移到顶部";
    }
}

internal sealed class RangeScan {
    readonly Options cfg;
    readonly Action<string> log;
    readonly ListScroll bar=new ListScroll();
    readonly VisitCounts counts=new VisitCounts();
    readonly HeadTiming head=new HeadTiming();
    readonly PagePlan outer=new PagePlan();
    readonly FolderVisit folder;
    readonly FolderReturn manual=new FolderReturn();
    long pause,warning=-20000,lastList,noticeAt;
    int noticeStamp,staleBudget;
    bool lastAuto,ourScroll;
    string completedMode="";
    long reportAt;
    int pid;
    IntPtr handle;
    internal RangeScan(Options options,Action<string> notify,Func<uint?> lastInput=null){
        cfg=options;log=notify;folder=new FolderVisit(options,lastInput??Win.InputStamp);
    }
    internal static bool Allowed(Options options,Surface p){
        return !options.TopOnly&&options.Sweep&&options.Quiet&&options.Protect&&options.Follow&&options.Priority&&
           !options.ObserveOnly&&!options.Stopped()&&p!=null&&p.Permit!=null&&p.Permit.MainPriority&&
           !p.Permit.YieldInput&&!p.Permit.Detached&&(options.SweepVisible||!p.Permit.InQQ);
    }
    internal void Clear(){
        bar.Clear();outer.Reset();folder.Cancel();counts.Restart();head.Clear();ourScroll=false;manual.Clear();Recheck=false;staleBudget=0;
    }
    internal void CancelReturn(Totals t){
        folder.DropProof(lastList);
        Interlocked.Exchange(ref cfg.FolderReturnRequest,null);t.FolderReturnKey=null;manual.Clear();
    }
    void OfferReturn(Surface p,string request,Totals t,long now){
        t.RangeState="群助手归属不明，请在 QQ 点返回后继续";
        if(!manual.Current(cfg)||!Allowed(cfg,p)||t.ReceiptKey!=null)return;
        var id=FolderReturn.Identity(p);
        if(id==null||!ListScroll.ActiveList(p,ListScroll.Pane(p)))return;
        t.RangeState="停在群助手，可手动返回主列表";
        if(!manual.Check(id,request,t))return;
        bool sent=Folders.Invoke(p,FolderAction.Back,"",()=>!manual.Current(cfg)||!Win.CanRead(p),id);
        Clear();folder.HoldEntry(now);
        t.RangeState=sent?"等待 QQ 返回主列表":"群助手页面有变化，已取消返回";
        log(sent?"已按你的指令请求返回主列表，不重复点击。":"当前页面无法核对，未重复请求返回。");
        pause=now+(sent?300:750);
    }
    // Only a scheduling hint. Never reuse the old snapshot or store the
    // message text. A changed preview in an otherwise identical list counts.
    static int ListStamp(Surface p){
        unchecked{
            int stamp=17;
            foreach(var row in p.Rows){
                stamp=stamp*31+Node.Tag(row.Runtime??"");
                foreach(var n in row.All())if(n.Role=="Text")stamp=stamp*31+Node.Tag(n.Text);
            }
            return stamp;
        }
    }
    internal bool Recheck {get;private set;}
    internal void Scan(List<Surface> pages,WindowFlows flows,long now,IntPtr reloadingTray=default(IntPtr),
                       bool unsafeGap=false,Func<bool> changed=null){
        bool secondLook=Recheck;Recheck=false;
        var t=flows.T;t.Wide=cfg.Priority;
        var request=manual.Begin(cfg,t,now);
        if(!t.Wide)return;
        var lists=pages.Where(x=>x.Permit!=null&&x.Permit.MainPriority).ToArray();
        if(lists.Length!=1){
            t.RangeState=lists.Length==0?"等待消息列表":"多个主窗口，暂停翻页";
            if(lists.Length>1){Clear();return;}
            if(folder.Active){
                if(!unsafeGap&&cfg.Folders&&cfg.Sweep&&reloadingTray!=IntPtr.Zero&&reloadingTray==handle&&
                   folder.WaitingForView(now)&&Win.Owner(handle)==pid&&Win.TrayHidden(handle)){
                    t.RangeState="等待托盘会话列表加载";bar.Clear();return;
                }
                folder.DropProof(now);
                if(unsafeGap||!cfg.Folders||!cfg.Sweep||now-lastList>350){
                    Clear();log("未能持续核对群助手所在窗口，已暂停自动返回。");
                }
            }
            return;
        }
        lastList=now;
        var p=lists[0];
        if(p.Pid!=pid||p.H!=handle){
            Clear();pid=p.Pid;handle=p.H;pause=0;
        }
        // User takeover invalidates folder ownership before any busy/pause
        // early return. Yielding must never trigger the normal auto-return.
        if(unsafeGap||!folder.Current(p,now))folder.DropProof(now);
        if(folder.Active&&(p.Permit.InQQ||p.Permit.YieldInput||!cfg.Folders||!folder.SameDisplay(p)))Clear();
        if(p.Permit.YieldInput){
            head.Clear();
            t.RangeState="正在使用 QQ，暂停翻页";return;
        }
        bool inner=Folders.Inside(p);
        bool switching=ListScroll.Switching(p);
        if(!switching)counts.Observe(p,inner&&Folders.CleanSublist(p),t,!inner&&!folder.Active);
        if(cfg.ObserveOnly){t.RangeState="只观察，不翻页";return;}
        if(!cfg.Sweep){
            if(lastAuto)Clear();
            lastAuto=false;t.RangeState="翻页关闭";return;
        }
        lastAuto=true;
        if(folder.Active)folder.Track(p,now,log);
        if(flows.Busy(p)||p.Elements.Any(Rules.IsClose)){t.RangeState="红包处理中，暂停翻页";pause=now+80;return;}
        if(now<pause)return;
        if(switching){t.RangeState="等待会话列表切换";bar.Clear();return;}
        if(inner&&!folder.Active){OfferReturn(p,request,t,now);return;}
        // Re-entering QQ gives the user the list at its current position.
        // Never perform a final scroll-to-top after permission was revoked.
        if(!Allowed(cfg,p)){
            head.Clear();
            if(ourScroll)Clear();
            t.RangeState="QQ 在前台，暂停翻页";
            return;
        }
        // A single notification can precede several stale accessibility
        // snapshots. Keep checking in place for a bounded interval, without
        // postponing a packet action (the flow has already run this frame).
        // Continuous hints still cannot postpone two consecutive passes.
        if(secondLook&&staleBudget>0&&now>=noticeAt&&now-noticeAt<220&&
           (changed==null||!changed())&&ListStamp(p)==noticeStamp){
            staleBudget--;Recheck=true;t.RangeState="等待会话更新，原位复查红包";return;
        }
        Func<bool> refresh=()=>{
            if(!secondLook&&!Recheck&&changed!=null&&changed()){
                noticeAt=now;noticeStamp=ListStamp(p);staleBudget=8;Recheck=true;
            }
            return Recheck;
        };
        if(refresh()){t.RangeState="会话有更新，优先复查红包";return;}
        var list=ListScroll.Pane(p);
        if(list==null||!ListScroll.ActiveList(p,list)){t.RangeState="等待可用会话栏";return;}
        if(ListScroll.PointerBusy(p,list)||(!p.Tray&&p.Permit.InQQ&&Win.MouseBusy)){
            t.RangeState="正在使用列表，暂停翻页";pause=now+420;return;
        }
        try{
            Func<bool> stop=()=>!Allowed(cfg,p)||!Win.CanRead(p)||folder.Revoked;
            // An unscrollable child view must not keep a verified visit open
            // forever. The same live Back checks apply even at the time limit.
            if(folder.Expired(now)){
                folder.Leave(p,now,()=>stop()||!cfg.Folders,log);
                t.RangeState="结束群助手巡检";bar.Clear();return;
            }
            double pos,view;
            if(!bar.Read(p,list,out pos,out view)){
                if(folder.Active){t.RangeState="等待群助手切页";bar.Clear();pause=now+80;return;}
                if(now-warning>20000){log("QQ 暂未提供可用的会话栏滚动控件，继续检查当前页。");warning=now;}
                t.RangeState="等待 QQ 滚动控件";pause=now+550;return;
            }
            if(view<99.95&&!ListScroll.Filled(p,list)){
                t.RangeState="等待会话行加载";return;
            }
            if(!inner&&!folder.Active)head.Observe(pos,view,now,t);
            if(folder.Active){
                if(folder.Continue(p,list,pos,view,now,t,bar,()=>stop()||!cfg.Folders,log)){
                    if(!folder.Active){
                        if(inner||!outer.AfterFolder(pos,view,now)){outer.Reset();counts.Restart();}
                        bar.Clear();
                    }
                    return;
                }
            }
            if(cfg.Folders&&!p.Permit.InQQ&&!inner){
                folder.Remember(p,pos);
                if(folder.TryEnter(p,now,t.Rounds,!outer.Begun,pos,flows,()=>stop()||!cfg.Folders)){
                    head.Leave();
                    if(unsafeGap)folder.DropProof(now);
                    bar.Clear();t.RangeState="进入群助手";return;
                }
            }
            string signature=VisitCounts.Signature(p);
            bool started=outer.Begun;
            cfg.Hot.Locate(p,list,pos,view,now);
            double goal=outer.Next(pos,view,now,signature,true,resume=>cfg.Hot.Revisit(p,view,resume,now),ListScroll.Loaded(p,list));
            if(!started&&outer.Begun){counts.Restart();counts.Observe(p,false,t);}
            if(outer.Done){
                counts.Complete(t,now-outer.Started);
                var mode=p.Tray?"托盘":p.Permit.InQQ?"前台":"后台";
                if(t.Rounds==1||completedMode!=mode||now-reportAt>=60000){
                    log(mode+"巡检已覆盖列表末行，第 "+t.Rounds+" 轮检查 "+t.LastSize+" 个会话名称，用时 "+
                        (t.LastSpan/1000.0).ToString("0.0")+" 秒。");
                    reportAt=now;completedMode=mode;
                }
            }
            t.RangeState=view>=99.95?"会话栏已全部显示":(p.Tray?"托盘":p.Permit.InQQ?"前台":"后台")+"巡检 "+(int)Math.Round(pos)+"%";
            if(outer.VisitingHot)t.RangeState="回访高频红包会话";
            if(goal<0)return;
            if(bar.Move(p,list,goal,()=>stop()||refresh())){
                outer.Asked(goal,signature,now);ourScroll=true;t.Pages++;
            }else{outer.Missed(pos,goal,now);t.RangeState=Recheck?"会话有更新，优先复查红包":"会话行刷新，原位重试";}
        }catch{
            if(now-warning>18000){log("会话栏正在刷新，暂时保留当前页检测。");warning=now;}
            bar.Clear();t.RangeState="重新核对会话栏";pause=now+510;
        }
    }
}
}


namespace QQNative {
// Public Windows IAccessible2 interface, requested via COM IServiceProvider.
// Only role and scroll methods are called. Preserve inherited IDispatch and
// IAccessible slots so the managed declaration matches the public IDL.
[ComImport,Guid("6D5140C1-7436-11CE-8034-00AA006009FA"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IAccessService {
    [PreserveSig]int QueryService(ref Guid service,ref Guid iid,[MarshalAs(UnmanagedType.Interface)]out IAccessibleScroll result);
}
[ComImport,Guid("E89F726E-C4F4-4C19-BB19-B647D7FA8478"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IAccessibleScroll {
    void TypeCount();void TypeInfo();void Names();void InvokeDispatch();
    void Parent();void Count();void Child();void Name();void Value();void Description();
    void Role();void State();void Help();void HelpTopic();void Shortcut();void Focus();
    void Selection();void DefaultAction();void Select();void Location();void Navigate();
    void HitTest();void DoAction();void SetName();void SetValue();
    void RelationCount();void Relation();void Relations();
    [PreserveSig]int GetExtendedRole(out int role);
    [PreserveSig]int ScrollTo(int align);
    [PreserveSig]int ScrollToPoint(int coordinateType,int x,int y);
}
internal static class AccessibleList {
    internal static IAccessibleScroll Service(Accessibility.IAccessible item){
        var sp=item as IAccessService;
        if(sp==null)return null;
        Guid iid=typeof(IAccessibleScroll).GUID,service=typeof(Accessibility.IAccessible).GUID;
        IAccessibleScroll obj;
        if(sp.QueryService(ref service,ref iid,out obj)>=0&&obj!=null)return obj;
        service=iid;
        return sp.QueryService(ref service,ref iid,out obj)>=0?obj:null;
    }
}
}

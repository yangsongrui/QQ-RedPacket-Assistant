using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;

namespace QQNative {
internal sealed class Options {
    internal readonly HotHistory Hot=new HotHistory();
    internal readonly HashSet<string> PhraseAttempts=new HashSet<string>();
    internal volatile int InputMode;
    internal bool ObserveOnly, Words, InlineWords, Play, SkipFirst, Quiet, Protect, Priority;
    internal bool Follow=true;
    internal volatile bool Sweep,SweepVisible,Folders,TopOnly;
    internal string DismissRequest;
    internal string FolderReturnRequest;
    internal int FolderEpoch;
    // The same monotonic clock that supplied Frame(now). Synthetic callers
    // can omit this to model instantaneous operations on their own timeline.
    internal Func<long> ElapsedMs;
    internal Func<bool> Stopped=delegate {return false;};
}
internal sealed class Totals {
    // Count only accepted card-open requests. A preview, a skipped card, an
    // observation and a manual receipt dismissal are never attempts.
    internal int HotChats,Ended,Phone,Limited,Unclear;
    internal int SkipEnded,SkipPhone,SkipRisk,SkipMode,SkipChanged,PreviewTimeout,SkipPersonal;
    internal int NotOpened {get{return SkipEnded+SkipPhone+SkipRisk+SkipMode+SkipChanged;}}
    internal string BeforeOpen {
        get {return "开卡前跳过 "+NotOpened+" 次，结束 "+SkipEnded+"，需手机 "+SkipPhone+
            "，安全提示 "+SkipRisk+"，玩法受限 "+SkipMode+(SkipPersonal>0?"（含专属 "+SkipPersonal+"）":"")+"，界面变化 "+SkipChanged;}
    }
    internal string Breakdown {
        get {return "已请求开卡 "+Attempts+" 次，确认到账 "+Confirmed+" 次，等待结果 "+
            Math.Max(0,Attempts-Confirmed-Unconfirmed)+" 次。\n"+
            "开卡后未确认 "+Unconfirmed+" 次，结束 "+Ended+"，需手机 "+Phone+"，限制 "+Limited+"，未明 "+Unclear+"。\n"+
            BeforeOpen+"。\n切群后未匹配到可操作卡片 "+PreviewTimeout+" 次。预览可能过期或重复，不计入开卡次数。"+
            (!TopOnly&&HeadGapMs>0?"\n主列表最近回顶间隔 "+HeadGapMs+" 毫秒，本次最长 "+PeakHeadMs+" 毫秒。":"")+
            (LastTiming.Length>0?"\n"+LastTiming+"\n从助手首次识别开始计时，含窗口刷新和验证时间。":"");}
    }
    internal long CreditMs;
    internal string LastTiming="";
    internal string LastReason="";
    internal int Unconfirmed {get{return Ended+Phone+Limited+Unclear;}}
    internal string StatsLine {
        get {
            string mean=Confirmed==0?"—":((CreditMs+Confirmed/2)/Confirmed)+" 毫秒";
            string ratio=Attempts==0?"":"（"+(100m*Confirmed/Attempts).ToString("0.#")+"%）";
            string pair=Confirmed+"/"+Attempts;
            return pair.Length>14?"到账 "+pair+ratio+" 开卡到确认均 "+mean:
                "到账/尝试 "+pair+ratio+" 开卡至到账平均 "+mean;
        }
    }
    static string Compact(int count){return count>=10000?"万+":count.ToString();}
    internal string ReasonsLine {
        get {
            if(Unconfirmed==0&&NotOpened>0)return BeforeOpen;
            if(Unconfirmed==0&&PreviewTimeout>0)return "切群后未匹配到可操作卡片 "+PreviewTimeout+" 次";
            if(Unconfirmed==0)return "暂无已结束但未确认到账的尝试";
            return "结束"+Compact(Ended)+" 手机"+Compact(Phone)+" 限制"+Compact(Limited)+
                " 未明"+Compact(Unclear)+"  最近未成功 "+LastReason;
        }
    }
    internal int Protected,Separate,TrayReady,Deferred;
    internal bool Guarded,Priority;
    internal int PeriodMs,HeadGapMs,PeakHeadMs;
    internal bool Wide,TopOnly,AtTop;
    internal int TopReturns;
    internal int Seen,SeenMuted,Pages,Rounds,LastSpan,LastSize,LastMuted,SeenFolders;
    internal string RangeState="";
    internal string ReceiptKey;
    internal string FolderReturnKey;
    internal int Cards, Visited, Attempts, Confirmed, Skipped, Windows, Muted, Rows, Buffered, Updates, MutedUpdates, ScanMs, Actions;
    internal string Build="等待检查", Status="等待启动";
    internal Totals Copy(){return (Totals)MemberwiseClone();}
}
// All client calls still run on the same reader thread. A slow or blocked popup
// owns one window's state only. Never reuse a permit on another window.
internal sealed class WindowFlows {
    sealed class Slot {internal Flow Flow;internal long Last;}
    readonly Dictionary<string,Slot> slots=new Dictionary<string,Slot>();
    readonly Options cfg;
    readonly IActions io;
    readonly Action<string> log;
    readonly Flow legacy;
    internal readonly Totals T;
    internal bool Occupied {get{return legacy!=null?legacy.Occupied:slots.Values.Any(x=>x.Flow.Occupied);}}
    internal bool AwaitingChat {get{return legacy==null&&slots.Values.Any(x=>x.Flow.AwaitingChat);}}
    internal bool FreshNeeded {get;private set;}
    internal bool FastFollow {get;private set;}
    // Re-evaluate the live preview immediately before entering a folder.
    // Stale or disabled previews cannot block every pass of the sublist.
    internal bool BeforeFolder(Preview r){
        if(r.Row.Has("recent-contact-item--selected")||!Flow.Followable(cfg,r))return false;
        Slot slot;
        return !slots.TryGetValue(r.Page.Pid+"/"+r.Page.H.ToInt64(),out slot)||!slot.Flow.Handled(r);
    }
    internal bool Busy(Surface p){
        if(FreshNeeded||p.Permit!=null&&p.Permit.YieldInput)return true;
        Slot s;
        return legacy!=null?legacy.Occupied||legacy.Tried:
            slots.TryGetValue(p.Pid+"/"+p.H.ToInt64(),out s)&&(s.Flow.Occupied||s.Flow.Tried);
    }
    internal WindowFlows(Options options,IActions operations,Action<string> notify){
        cfg=options;io=operations;log=notify;
        if(!cfg.Priority){legacy=new Flow(cfg,io,log);T=legacy.T;}
        else T=new Totals{Guarded=true,Priority=true};
    }
    void Count(Totals f,int scale){
        T.Cards+=scale*f.Cards;T.Visited+=scale*f.Visited;T.Attempts+=scale*f.Attempts;
        T.Confirmed+=scale*f.Confirmed;T.Skipped+=scale*f.Skipped;T.Updates+=scale*f.Updates;
        T.MutedUpdates+=scale*f.MutedUpdates;T.Actions+=scale*f.Actions;
        T.CreditMs+=scale*f.CreditMs;T.Ended+=scale*f.Ended;T.Phone+=scale*f.Phone;
        T.Limited+=scale*f.Limited;T.Unclear+=scale*f.Unclear;
        T.SkipEnded+=scale*f.SkipEnded;T.SkipPhone+=scale*f.SkipPhone;T.SkipRisk+=scale*f.SkipRisk;
        T.SkipMode+=scale*f.SkipMode;T.SkipChanged+=scale*f.SkipChanged;T.PreviewTimeout+=scale*f.PreviewTimeout;
        T.SkipPersonal+=scale*f.SkipPersonal;
    }
    void Update(Slot s, List<Surface> pages,long now,bool finish=false){
        var f=s.Flow;int previous=f.T.Unconfirmed;Count(f.T,-1);
        f.T.LastTiming="";
        try{if(finish)f.End();else if(pages==null)f.Pause(now);else f.Frame(pages,now);}
        finally{
            Count(f.T,1);
            if(f.T.Unconfirmed>previous)T.LastReason=f.T.LastReason;
            if(f.T.LastTiming.Length>0)T.LastTiming=f.T.LastTiming;
        }
    }
    internal void Frame(List<Surface> pages,long now){
        FreshNeeded=FastFollow=false;
        if(cfg.Stopped())return;
        cfg.Hot.Observe(pages,now,cfg.Words);T.HotChats=cfg.Hot.Count(now);
        if(legacy!=null){legacy.Frame(pages,now);return;}
        string request=Interlocked.Exchange(ref cfg.DismissRequest,null);
        T.ReceiptKey=null;
        bool canRecover=!cfg.ObserveOnly&&cfg.Protect&&cfg.Quiet&&cfg.Priority&&
            pages.Count(x=>x.Permit!=null&&x.Permit.MainPriority)==1;
        T.Windows=T.Rows=T.Muted=T.Buffered=0;
        var current=new HashSet<string>();bool shown=false;
        foreach(var p in pages.OrderByDescending(x=>x.Permit!=null&&x.Permit.MainPriority)){
            if(cfg.Stopped())return;
            if(p.Permit==null||!p.Silent)continue;
            string id=p.Pid+"/"+p.H.ToInt64();
            if(!current.Add(id))continue;
            Slot slot;
            if(!slots.TryGetValue(id,out slot))slots[id]=slot=new Slot{Flow=new Flow(cfg,io,log)};
            slot.Last=now;
            Update(slot,new List<Surface>{p},now);
            var f=slot.Flow;
            // Get a new snapshot before spending another provider call on
            // navigation, including after a rejected call in another window.
            FreshNeeded|=f.Tried||f.HoldSweep;
            FastFollow|=f.FastFollow;
            if(canRecover&&!f.Occupied&&!f.Tried&&!p.Permit.YieldInput&&p.Permit.MainPriority&&p.Elements.Any(Rules.IsClose)){
                var receipt=Rules.Dialog(p,Kind.Common);
                var key=Rules.ReceiptKey(p,receipt);
                T.ReceiptKey=key;
                if(key!=null&&key==request&&!cfg.Stopped()&&!p.Permit.YieldInput){
                    T.ReceiptKey=null;
                    bool sent=io.Run(Operation.DismissCredit,p,receipt.Close,null,receipt,key);
                    log(sent?"已请求收起核对过的到账结果，未计入本次领取。":"到账结果或窗口发生变化，未继续操作。");
                }
            }
            T.Windows+=f.T.Windows;T.Rows+=f.T.Rows;T.Muted+=f.T.Muted;T.Buffered+=f.T.Buffered;
            if(!shown||f.Occupied){T.Status=f.T.Status;shown=true;}
        }
        foreach(var key in slots.Keys.Where(k=>!current.Contains(k)).ToArray()){
            var slot=slots[key];
            if(slot.Flow.Occupied||slot.Flow.T.Windows>0)Update(slot,null,now);
            if(now-slot.Last>600000){slot.Flow.End();slots.Remove(key);}
        }
    }
    internal void Pause(long now){
        FreshNeeded=FastFollow=false;
        if(legacy!=null){legacy.Pause(now);return;}
        T.ReceiptKey=null;Interlocked.Exchange(ref cfg.DismissRequest,null);
        foreach(var s in slots.Values)Update(s,null,now);
        T.Windows=T.Rows=T.Muted=T.Buffered=0;
    }
    internal void End(){
        if(legacy!=null)legacy.End();
        foreach(var slot in slots.Values)Update(slot,null,0,true);
        slots.Clear();
    }
}
internal class Flow {
    internal readonly Totals T=new Totals();
    readonly Action<string> info;
    readonly IActions io;
    readonly Options cfg;
    readonly Dictionary<string,long> used=new Dictionary<string,long>();
    readonly Dictionary<string,long> rechecked=new Dictionary<string,long>();
    readonly Dictionary<string,long> rows=new Dictionary<string,long>();
    readonly Dictionary<string,long> alerts=new Dictionary<string,long>();
    readonly Dictionary<string,long> recent=new Dictionary<string,long>();
    readonly Dictionary<string,RecentMarker> markers=new Dictionary<string,RecentMarker>();
    // Per-window timing hints only. Never use a timestamp to authorize an
    // operation. The preview clock follows its original bounded marker.
    readonly Dictionary<string,long> previewSeen=new Dictionary<string,long>();
    readonly Dictionary<string,long> cardSeen=new Dictionary<string,long>();
    long previewAt,sessionAt,originAt,openedAt,claimAt;
    bool viaPreview;
    bool checkDraft;
    readonly Dictionary<string,string> lastStamp=new Dictionary<string,string>();
    Dictionary<string,int> signatures=new Dictionary<string,int>();
    HashSet<string> mutedLast=new HashSet<string>();
    bool initial=true;
    long next,cleanup,waitForChat,started,submitted;
    string opening="",openingTopic="";
    Card pending;
    Popup result;
    long nextClose,closeDeadline;
    int closeTries;
    bool acted,blockSend,beforeDispatch,cardEnded,awaiting,changedOnHold;
    internal bool Tried {get;private set;}
    internal bool HoldSweep {get;private set;}
    internal bool FastFollow {get;private set;}
    long endedAt;
    string verifyOpen="";
    internal Flow(Options o,IActions operations,Action<string> log){
        cfg=o;io=operations;info=log;
    }
    internal bool Occupied {get{return pending!=null||opening.Length>0;}}
    internal bool AwaitingChat {get{return pending==null&&opening.Length>0&&!Tried;}}
    void Note(string key,string what,long now,int limit) {
        long prior;if(alerts.TryGetValue(key,out prior)&&now-prior<limit)return;
        alerts[key]=now;info(what);
    }
    long Completed(long now){return cfg.ElapsedMs==null?now:Math.Max(now,cfg.ElapsedMs());}
    void RememberCards(List<Card> cards,long now){
        if(!cfg.Priority||cfg.ObserveOnly)return;
        if(cards.Count==0){cardSeen.Clear();return;}
        if(cardSeen.Count!=0){
            foreach(string key in cardSeen.Keys.Where(k=>!cards.Any(c=>c.Token==k)).ToArray())cardSeen.Remove(key);
        }
        foreach(var c in cards){
            if(cardSeen.Count>=80)break;
            if(!c.Done&&!c.Blocked&&!c.Mobile&&Rules.Ordinary(c.Type)&&!used.ContainsKey(c.Token)&&!cardSeen.ContainsKey(c.Token))
                cardSeen[c.Token]=now;
        }
    }
    void ReportLatency(long now,string outcome){
        if(!cfg.Priority||pending==null||!Rules.Ordinary(pending.Type)||acted&&claimAt<0)return;
        // End at the snapshot that showed the result, before any close call.
        // Each interval includes validation and the preceding action's effects.
        long end=Math.Max(now,Math.Max(openedAt,claimAt));
        string line=viaPreview?"预览→切群 "+(sessionAt-originAt)+" → 开卡 "+(openedAt-sessionAt):
            "见卡→开卡 "+(openedAt-originAt);
        line+=claimAt<0?" → "+outcome+" "+(end-openedAt):
            " → 拆领 "+(claimAt-openedAt)+" → "+outcome+" "+(end-claimAt);
        if(outcome=="到账"){
            long sent=claimAt<0?openedAt:claimAt;
            T.LastTiming="最近到账 · "+(viaPreview?"预览":"见卡")+"到"+(claimAt<0?"开卡 ":"拆领 ")+
                (sent-originAt)+" ms · 等待到账 "+(end-sent)+" ms · 共 "+(end-originAt)+" ms";
        }
        info("共 "+(end-originAt)+" 毫秒 · "+line);
    }
    enum Miss { Ended,Phone,Risk,Disabled,Changed,Timeout,Unclear,Stopped }
    void Missed(Miss reason){
        if(!awaiting)return;
        awaiting=false;
        switch(reason){
            case Miss.Ended: T.Ended++;T.LastReason="结束或不符";break;
            case Miss.Phone: T.Phone++;T.LastReason="需手机";break;
            case Miss.Risk: T.Limited++;T.LastReason="安全提示";break;
            case Miss.Disabled: T.Limited++;T.LastReason="操作受限";break;
            case Miss.Changed: T.Unclear++;T.LastReason="界面变更";break;
            case Miss.Timeout: T.Unclear++;T.LastReason="等待超时";break;
            case Miss.Stopped: T.Unclear++;T.LastReason="运行停止";break;
            default: T.Unclear++;T.LastReason="未见到账";break;
        }
    }
    void StandDown(long now,string result,bool skip,Miss reason=Miss.Unclear){
        bool report=awaiting;
        Missed(reason);
        if(result.Length>0)info(result);
        if(report)ReportLatency(now,T.LastReason);
        if(skip)T.Skipped++;
        pending=null;this.result=null;closeTries=0;acted=false;blockSend=false;cardEnded=false;endedAt=0;verifyOpen="";started=0;submitted=0;changedOnHold=false;next=now+(cfg.Priority?30:200);
    }
    static void Clean(Dictionary<string,long> d,long now,long age) {
        foreach(var k in d.Where(x=>now-x.Value>age).Select(x=>x.Key).ToArray())d.Remove(k);
        if(d.Count>4096)foreach(var k in d.OrderBy(x=>x.Value).Take(d.Count-3072).Select(x=>x.Key).ToArray())d.Remove(k);
    }
    internal void End(){Missed(Miss.Stopped);Tried=false;pending=null;result=null;opening="";markers.Clear();previewSeen.Clear();cardSeen.Clear();rows.Clear();rechecked.Clear();used.Clear();recent.Clear();alerts.Clear();lastStamp.Clear();signatures.Clear();mutedLast.Clear();}
    static bool Yield(Surface p){return p.Permit!=null&&p.Permit.MainPriority&&p.Permit.YieldInput;}
    internal bool Handled(Preview r){return rows.ContainsKey(r.Stamp);}
    internal static bool Followable(Options cfg,Preview r){
        if(Rules.Ordinary(r.Type))return true;
        if(r.Type==Kind.Secret)return cfg.Words&&(!cfg.InlineWords||r.Page.Tray&&InlinePhrase.Enabled(cfg))&&
            (!r.Page.NoSend||r.Page.Permit!=null&&r.Page.Permit.MainPriority);
        return (r.Type==Kind.Chain||r.Type==Kind.Draw)&&cfg.Play&&!cfg.Quiet;
    }
    List<Preview> TrackMarkers(List<Surface> pages,long now){
        foreach(var key in markers.Where(k=>k.Value.Expired(now)||rows.ContainsKey(k.Value.Stamp)).Select(k=>k.Key).ToArray()){
            markers.Remove(key);previewSeen.Remove(key);
        }
        var previews=new List<Preview>();
        foreach(var p in pages){
            if(p.Permit==null||!p.Permit.MainPriority){previews.AddRange(Rules.Previews(p));continue;}
            p.Markers=markers;
            foreach(var r in Rules.Previews(p)){
                previews.Add(r);
                if(r.Recalled)continue;
                if(r.Row.Has("recent-contact-item--selected")||rows.ContainsKey(r.Stamp)||String.IsNullOrEmpty(r.Row.Runtime)||
                    Rules.Unsupported(r.Type)||r.Type==Kind.Chain||r.Type==Kind.Draw||r.Type==Kind.Secret&&!cfg.Words){
                    markers.Remove(r.Key);previewSeen.Remove(r.Key);continue;
                }
                if(markers.Count>=80&&!markers.ContainsKey(r.Key))continue;
                var title=r.Row.All().First(n=>n.Role=="Text"&&n.Text.Length>0);
                RecentMarker prior;
                if(!markers.TryGetValue(r.Key,out prior)||prior.Stamp!=r.Stamp||prior.Runtime!=r.Row.Runtime||prior.Title!=title.Text)
                    previewSeen[r.Key]=now;
                markers[r.Key]=new RecentMarker{Seen=now,Tick=Environment.TickCount,Title=title.Text,Runtime=r.Row.Runtime,Stamp=r.Stamp,Muted=r.Muted,Type=r.Type};
            }
            // A covered preview may survive a short burst of typing. Never
            // advance Seen or Tick unless the packet itself is visible again.
            if(Yield(p))foreach(var marker in markers.Values)marker.Lifetime=12000;
        }
        return previews;
    }
    void Coverage(List<Surface> pages) {
        var current=new Dictionary<string,int>();
        var muted=new HashSet<string>();
        T.Rows=0;T.Muted=0;T.Buffered=0;
        foreach(var page in pages)foreach(var row in page.WatchRows){
            T.Rows++;if(page.BufferedRow(row))T.Buffered++;
            bool dnd=row.All().Any(n=>n.Has("no-disturb-icon"));
            if(dnd)T.Muted++;
            var key=Rules.RowKey(page,row);
            if(key.Length==0||current.ContainsKey(key))continue;
            var segments=row.All().Where(n=>n.Role=="Text"&&n.Text.Length>0).Skip(2).Select(n=>n.Text).ToArray();
            if(segments.Length==0)continue;
            int old,signature=Node.Tag(String.Join("|",segments));
            if(signatures.TryGetValue(key,out old)&&signature!=old) {
                T.Updates++;if(dnd&&mutedLast.Contains(key))T.MutedUpdates++;
            }
            current.Add(key,signature);if(dnd)muted.Add(key);
        }
        signatures=current;mutedLast=muted;
    }
    internal void Pause(long now){
        Tried=HoldSweep=FastFollow=false;
        if(Occupied) {
            if(pending!=null)StandDown(now,"QQ 已展开或窗口状态发生变化，已取消待处理操作。",result==null,Miss.Changed);
            opening="";waitForChat=0;
        }
        T.Windows=T.Rows=T.Muted=T.Buffered=0;
        markers.Clear();previewSeen.Clear();cardSeen.Clear();signatures.Clear();mutedLast.Clear();
        T.Status="静默暂停 · 等待 QQ 收进系统托盘";
    }
    bool Run(Operation op,Surface p,Node n,Popup box,string extra){
        beforeDispatch=false;
        if(Tried||!DesktopActions.Enabled(cfg,op)||n==null||cfg.Quiet!=p.Silent||Yield(p))return false;
        if(cfg.Protect&&(p.Permit==null||!p.Permit.CanRoute(op)))return false;
        if(cfg.Quiet&&(op==Operation.Drawing||op==Operation.Chain||op==Operation.Word&&box!=null&&box.TextBox!=null))return false;
        // Even a failed call may have changed QQ. Never try another target
        // using a pre-call snapshot; a retry requires the next scan.
        Tried=true;
        try{
            if(io.Run(op,p,n,pending,box,extra)){
                T.Actions++;FastFollow=op==Operation.Session||op==Operation.Card;
                return true;
            }
            var state=io as IDispatchState;
            beforeDispatch=cfg.Priority&&state!=null&&!state.Dispatched&&!cfg.Stopped();
        }catch(Exception){}
        return false;
    }
    static bool Busy(Surface p) {
        return p.Elements.Any(n=>n.Live && (Win.RecentInput&&n.Focus&&(n.Role=="Edit"||n.Has("ck-editor__editable"))||
            n.Has("chat-func-bar")&&n.Focus||
            n.Has("chat-input-area") && n.All().Any(t=>t.Live&&t.Role=="Text"&&t.Text.Length>0&&t.Parents().Any(a=>a.Has("ck-editor__editable")))));
    }
    internal void Frame(List<Surface> pages,long now) {
        Tried=HoldSweep=FastFollow=false;
        if(cfg.Stopped())return;
        pages=pages.Where(p=>p.Silent==cfg.Quiet&&(!cfg.Protect||p.Permit!=null)).ToList();
        if(cfg.Quiet&&(pages.Count==0||pending!=null&&!pages.Any(p=>p.Pid==pending.Page.Pid&&p.H==pending.Page.H))){
            Pause(now);return;
        }
        if(now>=cleanup){Clean(used,now,7200000);Clean(rechecked,now,45000);Clean(rows,now,1200000);Clean(recent,now,45000);Clean(alerts,now,180000);cleanup=now+60000;}
        T.Windows=pages.Count(p=>p.Chat||p.Recent);
        Coverage(pages);
        var cached=cfg.Priority&&cfg.Follow&&!cfg.ObserveOnly?TrackMarkers(pages,now):null;
        T.Status=T.Windows==0?"等待未最小化的 QQ 聊天窗口":cfg.Priority?(cfg.ObserveOnly?"抢包优先 · 只观察，不切群":cfg.InputMode==0?"抢包优先 · 聊天保护已开，打字时也会自动切群":"抢包优先 · 正在检查可用窗口"):
          cfg.Protect?(cfg.ObserveOnly?"聊天保护 · 只观察后台窗口":"聊天保护 · 只在可用的后台窗口中领取"):
          cfg.Quiet?(cfg.ObserveOnly?"托盘只观察 · 不点击，不切换会话":"托盘静默 · 展开 QQ 时自动暂停"):cfg.ObserveOnly?"只观察 · 不执行任何操作":"正在检查展开的聊天窗口";
        bool held=cfg.Priority&&cfg.Protect&&!cfg.ObserveOnly&&pages.Any(Yield);
        if(held){
            RememberCards(pages.Where(p=>p.Chat).SelectMany(p=>Rules.Cards(p)).ToList(),now);
            T.Status=cfg.InputMode==2?"QQ 正在前台，暂缓主窗口操作":"正在使用 QQ，暂缓主窗口操作";
            // Do not consume a preview or spend an open/close retry while
            // held. Respect the startup baseline even when we start on hold.
            if(pending!=null){
                var current=pages.FirstOrDefault(p=>p.Pid==pending.Page.Pid&&p.H==pending.Page.H);
                changedOnHold|=current==null||current.Tray!=pending.Page.Tray||current.Permit.Topic!=pending.Page.Permit.Topic||
                    current.Permit.Detached!=pending.Page.Permit.Detached||current.Selected!=pending.Page.Selected;
                blockSend|=current!=null&&current.NoSend;
            }
            if(!initial||!cfg.SkipFirst)return;
        }
        if(pending!=null){Advance(pages,now);if(Tried||pending!=null)return;}
        if(checkDraft){
            if(pages.Any(ChatGuard.HasContent)){
                T.Status="口令操作已暂停，请核对输入框";HoldSweep=true;return;
            }
            checkDraft=false;
        }
        if(pages.Any(InlinePhrase.Visible)){
            T.Status="已有口令提示，等待手动处理";HoldSweep=true;
            Note("oldPhrase","已跳过先前打开的口令提示，不接管原有内容。",now,30000);return;
        }
        if(now<next||T.Windows==0){HoldSweep=cfg.Priority&&now<next;return;}
        if(cfg.Priority&&opening.Length>0&&!pages.Any(Reached)){
            T.Status="等待切换到红包会话";
            if(now>=waitForChat){
                opening="";T.PreviewTimeout++;
                HoldSweep=true;
                Note("no-switch","未能核对目标会话，已取消本次切换。",now,5000);
            }
            return;
        }
        var cards=pages.Where(p=>p.Chat).SelectMany(p=>Rules.Cards(p)).OrderByDescending(c=>c.Box.R.Top).ToList();
        RememberCards(cards,now);
        var previews=cached??(cfg.Follow?pages.SelectMany(p=>Rules.Previews(p)).ToList():new List<Preview>());
        if(cfg.Follow) {
            var seenRows=new HashSet<string>(previews.Select(x=>x.Key));
            foreach(var p in pages)foreach(var row in p.WatchRows) {
                var key=Rules.RowKey(p,row);
                string earlier;
                if(!seenRows.Contains(key)&&lastStamp.TryGetValue(key,out earlier)) {
                    rows.Remove(earlier);lastStamp.Remove(key);
                }
            }
            foreach(var item in previews)lastStamp[item.Key]=item.Stamp;
            if(lastStamp.Count>4096)lastStamp.Clear();
        }
        if(initial){
            initial=false;
            if(cfg.InlineWords&&!cfg.ObserveOnly){
                foreach(var c in cards.Where(x=>x.Type==Kind.Secret))used[c.Token]=now;
                foreach(var r in previews.Where(x=>x.Type==Kind.Secret))rows[r.Stamp]=now;
            }
            if(cfg.SkipFirst) {
                foreach(var c in cards)used[c.Token]=now;
                foreach(var r in previews)rows[r.Stamp]=now;
                info("已忽略首次检查时的旧卡片和预览，等待后续变化。");return;
            }
        }
        foreach(var p in pages.Where(x=>x.Elements.Any(Rules.IsClose)))
            Note("open"+p.H,"已有红包弹窗，等待你关闭后继续检查这个窗口。",now,45000);
        bool skippedPersonal=false;
        foreach(var c in cards){
            if(used.ContainsKey(c.Token))continue;
            if(c.Type==Kind.Personal){
                used[c.Token]=now;T.Cards++;T.Skipped++;T.SkipMode++;T.SkipPersonal++;skippedPersonal=true;
                Note("personal","专属红包 · 已跳过，不开卡。",now,5000);continue;
            }
            if(c.Done||c.Mobile||c.Blocked||Rules.Unsupported(c.Type)) {
                used[c.Token]=now;T.Cards++;T.Skipped++;
                if(c.Done)T.SkipEnded++;else if(c.Blocked)T.SkipRisk++;else if(c.Mobile)T.SkipPhone++;else T.SkipMode++;
                Note("skip"+c.Caption+c.Done,c.Caption+" · "+(c.Done?"已领完、已领取或已过期，跳过。":c.Blocked?"含支付或验证提示，已跳过。":c.Mobile?"QQ 要求用手机操作，跳过。":c.Type==Kind.Voice?"语音领取已关闭。":"无法确认红包玩法，已跳过。"),now,6000);continue;
            }
            if(c.Page.Elements.Any(Rules.IsClose)||!c.Box.Clickable) {
                if(!c.Box.Clickable)Note("noclick","发现卡片，QQ 未提供调用能力，未点击。",now,15000);
                continue;
            }
            if(c.Type==Kind.Secret&&cfg.InlineWords&&!c.Page.Tray){
                Note("notTray","口令红包 · 仅 QQ 在系统托盘时可核对发送。",now,15000);continue;
            }
            if(c.Type==Kind.Secret&&cfg.Words&&c.Page.NoSend&&c.Page.Permit!=null&&c.Page.Permit.MainPriority) {
                Note("draftPhrase","口令红包 · 当前有草稿或不能确认输入框为空，暂不发送。",now,20000);continue;
            }
            if(c.Type==Kind.Secret&&(!cfg.Words||c.Page.NoSend) || (c.Type==Kind.Chain||c.Type==Kind.Draw)&&(!cfg.Play||cfg.Quiet)) {
                T.SkipMode++;
                T.Cards++;used[c.Token]=now;T.Skipped++;Note("off"+c.Caption,c.Caption+(c.Type==Kind.Secret&&c.Page.NoSend?" · 聊天保护期间不发送口令。":cfg.Quiet&&c.Type!=Kind.Secret?" · 静默模式跳过这类操作。":" · 需要单独启用相应玩法。"),now,6000);continue;
            }
            if(c.Type==Kind.Secret&&cfg.InlineWords&&!cfg.ObserveOnly){
                c.Phrase=InlinePhrase.Enabled(cfg)?InlinePhrase.Start(c.Page,c):null;
                if(c.Phrase==null){
                    Note("unsafePhrase","口令红包 · 未核对到唯一会话、安全口令和空输入框，未操作。",now,15000);continue;
                }
                if(cfg.PhraseAttempts.Contains(c.Phrase.Key)||cfg.PhraseAttempts.Count>=2048){
                    used[c.Token]=now;T.Cards++;T.SkipMode++;T.Skipped++;
                    Note("repeatPhrase","本次运行已处理过相同会话的这句口令或达到上限，未重复发送。",now,15000);continue;
                }
            }
            used[c.Token]=now;T.Cards++;
            if(cfg.ObserveOnly){info("观察到"+c.Caption+"卡片，未点击。");continue;}
            if(cfg.Stopped())return;
            pending=c;started=now;blockSend=c.Page.NoSend;
            if(!Run(Operation.Card,c.Page,c.Box,null,"")){
                if(beforeDispatch&&!rechecked.ContainsKey(c.Token)){
                    rechecked[c.Token]=now;used.Remove(c.Token);T.Cards--;
                    StandDown(now,"",false);next=now;return;
                }
                T.SkipChanged++;StandDown(now,c.Caption+" · 卡片已变化或不支持调用，未继续。",true);return;
            }
            if(cfg.Priority){
                viaPreview=opening.Length>0;
                if(viaPreview)originAt=previewAt;
                else if(!cardSeen.TryGetValue(c.Token,out originAt))originAt=now;
                cardSeen.Remove(c.Token);
                openedAt=Math.Max(viaPreview?sessionAt:originAt,Completed(now));claimAt=-1;
            }
            T.Attempts++;awaiting=true;opening="";info(c.Caption+" · 已请求打开卡片，等待 QQ 返回。");return;
        }
        if(skippedPersonal&&opening.Length>0)opening="";
        if(opening.Length>0){if(now<waitForChat){T.Status="等待会话加载红包卡片";return;}
            T.PreviewTimeout++;Note("no-card","会话已切换，未识别到可操作的新卡片。",now,5000);opening="";}
        if(!cfg.Follow)return;
        if(cfg.Priority&&previews.Count>1){
            // Two high-score turns, then favour the less active conversations.
            // Stable ordering keeps equivalent items in the native list order.
            int direction=T.Visited%3==2?-1:1;
            previews=previews.OrderBy(x=>x.Recalled)
                .ThenByDescending(x=>direction*cfg.Hot.Score(x.Page,x.Row,now)).ToList();
        }
        foreach(var r in previews) {
            if(rows.ContainsKey(r.Stamp))continue;
            if(cfg.InlineWords&&r.Type==Kind.Secret&&!r.Page.Tray)continue;
            if(!Followable(cfg,r)){
                rows[r.Stamp]=now;continue;
            }
            if(r.Row.Has("recent-contact-item--selected")){rows[r.Stamp]=now;continue;}
            long prior;
            if(recent.TryGetValue(r.Key,out prior)&&now-prior<(cfg.Priority?350:2400)){
                // Do not scroll the pending row away during the first short
                // cooldown. A permanently unavailable row cannot own the list.
                if(cfg.Priority&&cfg.Sweep){
                    string hold="hold/"+r.Stamp;long startedAt;
                    if(!rechecked.TryGetValue(hold,out startedAt))rechecked[hold]=startedAt=prior;
                    HoldSweep|=now-startedAt<350;
                }
                continue;
            }
            if(r.Page.Elements.Any(Rules.IsClose))continue;
            if(cfg.ObserveOnly){rows[r.Stamp]=now;info((r.Muted?"免打扰会话":"会话")+"出现红包预览，未切换。");continue;}
            if(!cfg.Quiet&&Win.Active(r.Page.H)&&(Busy(r.Page)||Win.MouseBusy)){
                T.Status="正在操作 QQ，暂缓切换会话";
                Note("draft","输入框正在使用，已暂缓自动切换。",now,25000);continue;
            }
            if(!Run(Operation.Session,r.Page,r.Row,null,"")){
                string attempt="session/"+r.Stamp;
                if(beforeDispatch&&!rechecked.ContainsKey(attempt)){
                    rechecked[attempt]=now;return;
                }
                recent[r.Key]=now;Note("norow","会话预览已变化或不可调用。",now,18000);return;
            }
            rows[r.Stamp]=now;recent[r.Key]=now;T.Visited++;
            if(cfg.Priority){
                if(!previewSeen.TryGetValue(r.Key,out previewAt))previewAt=now;
                sessionAt=Completed(now);
            }
            openingTopic=ChatGuard.Key(r.Row.All().First(x=>x.Role=="Text"&&x.Text.Length>0).Text);
            opening=r.Key;waitForChat=now+(cfg.Priority?1000:1800);next=cfg.Priority?now:now+130;
            info((r.Muted?"免打扰会话":"会话")+(r.Recalled?"的红包预览已被顶掉，已核对原会话并请求打开。":"出现红包预览，已请求打开。"));return;
        }
    }
    bool Reached(Surface page){
        string title=ChatGuard.Topic(page),selected=page.Selected;
        if(title!=""&&openingTopic!=""&&title!=openingTopic)return false;
        return selected!=""?selected==opening:title!=""&&title==openingTopic;
    }
    // Some renderers rebuild the single wallet button underneath the receipt.
    // Alias only the replacement already visible on that receipt's first frame.
    // A card first seen after dismissal must remain eligible, even with the
    // same greeting, position and amount as the previous one.
    void RememberRedraw(Surface page,long now){
        var old=pending.Box;
        if(old.R.IsEmpty||old.Runtime.Length==0||pending.Page.Selected!=page.Selected||
            ChatGuard.Topic(pending.Page)!=ChatGuard.Topic(page))return;
        var visible=Rules.Cards(page).Take(2).ToArray();
        if(visible.Length!=1||visible[0].Token==pending.Token)return;
        var card=visible[0];var box=card.Box;
        if(box.Runtime.Length==0||old.Runtime==box.Runtime||box.R!=old.R||box.Role!=old.Role||
            box.Css!=old.Css||box.Text!=old.Text||box.Id!=old.Id||card.Type!=pending.Type||
            card.Hint!=pending.Hint||card.Own!=pending.Own||card.Done||card.Mobile||card.Blocked||
            Rules.Cards(pending.Page).Take(2).Count()!=1)return;
        var original=old.Parents().FirstOrDefault(n=>n.Has("message"));
        var replacement=box.Parents().FirstOrDefault(n=>n.Has("message"));
        if(original==null||replacement==null||original.Id!=replacement.Id)return;
        used[card.Token]=now;
    }
    // A result can appear immediately after opening a card. Account for it exactly
    // once, then allow only the same popup's close control until it disappears.
    void FinishResult(Surface page,Popup current,long now){
        T.Status="正在确认结果弹窗是否关闭";
        if(current==null&&!page.Elements.Any(Rules.IsClose)){
            StandDown(now,"",false);next=now;return;
        }
        if(current==null||current.Blocked||!DesktopActions.Same(result.Close,current.Close)||
           current.Signature!=result.Signature||result.Claimed!=current.Claimed||result.Mobile!=current.Mobile||
           result.Done!=current.Done||result.Page.Selected!=page.Selected){
            StandDown(now,"结果弹窗已更换或界面有变化，停止关闭操作。",false);return;
        }
        if(now<nextClose)return;
        if(now>=closeDeadline||closeTries>=3){
            StandDown(now,"结果已记录，但弹窗未关闭。请展开 QQ 手动关闭该弹窗。",false);return;
        }
        closeTries++;
        bool sent=Run(Operation.Close,page,current.Close,current,"");
        nextClose=now+(sent?450:220);
    }
    void ChatPhrase(Surface page,long now){
        var proof=pending.Phrase;
        if(!InlinePhrase.Enabled(cfg)||proof==null||proof.Spent||!page.Tray||
           !proof.Filled&&(blockSend||page.NoSend)){
            StandDown(now,"口令红包 · QQ 要求通过聊天框领取，当前没有可用的托盘口令权限。",true,Miss.Disabled);return;
        }
        if(proof.Filled&&now-proof.FilledAt>1500||!proof.Filled&&now-started>2250){
            StandDown(now,"未及时核对口令，未发送。请检查是否留有草稿。",true,Miss.Timeout);return;
        }
        if(proof.Filled&&!ChatGuard.HasContent(page))return;
        var op=proof.Filled?Operation.PhraseSend:Operation.PhraseFill;
        var target=proof.Target(page,pending,op);
        if(target==null){
            StandDown(now,"口令红包 · 会话、控件或文字与开卡时不一致，未发送。",true,Miss.Changed);return;
        }
        if(!proof.Filled){
            // Spend the per-run allowance before any uncertain renderer call.
            if(!cfg.PhraseAttempts.Add(proof.Key)){
                StandDown(now,"已处理这句口令，未重复操作。",true,Miss.Disabled);return;
            }
            checkDraft=true;
            if(!Run(op,page,target,null,pending.Hint)){
                StandDown(now,"无法确认 QQ 的口令填入操作，未请求发送。",true,Miss.Changed);return;
            }
            proof.Filled=true;proof.FilledAt=Completed(now);
            T.Status="等待 QQ 填入口令，核对后再发送";return;
        }
        bool sent=Run(op,page,target,null,pending.Hint);
        proof.Spent=true;
        if(!sent){
            StandDown(now,"无法确认口令发送结果，已停止且不重试。请检查输入框。",true,Miss.Changed);return;
        }
        acted=true;submitted=Completed(now);
        info("已核对托盘会话和口令，已请求发送一次，等待 QQ 结果。");
    }
    void Advance(List<Surface> pages,long now){
        var page=pages.FirstOrDefault(p=>p.Pid==pending.Page.Pid&&p.H==pending.Page.H);
        if(cfg.Protect&&page!=null) {
            var original=pending.Page.Permit;
            var active=page.Permit;
            if(changedOnHold||original==null||active==null||original.Detached!=active.Detached||
                original.Topic!=active.Topic||pending.Page.Tray!=page.Tray) {
                StandDown(now,"会话或窗口类型发生变化，本次操作已取消。",result==null,Miss.Changed);return;
            }
            blockSend|=page.NoSend;
        }
        if(result!=null){
            if(page==null){StandDown(now,"原窗口已隐藏或关闭，停止关闭操作。",false);return;}
            FinishResult(page,Rules.Dialog(page,pending.Type),now);return;
        }
        T.Status=acted?"已操作，等待 QQ 结果":"正在核对红包弹窗";
        if(now-started>7200){StandDown(now,"等待超时，停止操作此卡片，不重复提交。",true,Miss.Timeout);return;}
        if(page==null){if(now-started>1300)StandDown(now,"原窗口已隐藏或关闭，已取消。",true,Miss.Changed);return;}
        if(pending.Page.Selected.Length>0 && page.Selected.Length>0 && page.Selected!=pending.Page.Selected){
            StandDown(now,"会话已变更，本次不再操作。",true,Miss.Changed);return;
        }
        Popup dlg=Rules.Dialog(page,pending.Type);
        if(dlg==null){
            if(!acted&&pending.Type==Kind.Secret&&(InlinePhrase.Visible(page)||pending.Phrase!=null&&pending.Phrase.Filled)){
                ChatPhrase(page,now);return;
            }
            var updated=Rules.Cards(page).FirstOrDefault(x=>x.Box.Runtime==pending.Box.Runtime && pending.Box.Runtime.Length>0);
            // QQNT may change the chat card first and render the receipt later.
            // Only wait for the result from this point on. Never claim again.
            if(updated!=null&&updated.Done&&!cardEnded){cardEnded=true;endedAt=now;}
            if(cardEnded){
                T.Status="卡片已更新，等待 QQ 到账结果";
                if(now-endedAt>=2600)StandDown(now,"卡片已结束，没有独立到账提示，不计入成功。",false);
                return;
            }
            if(acted&&now-submitted>(pending.Phrase==null?750:2800)||!acted&&now-started>2250)StandDown(now,acted?"未见到账提示，未重复提交。":"未发现可识别的领取弹窗，未确认到账。",false,acted?Miss.Unclear:Miss.Timeout);
            return;
        }
        if(dlg.Blocked) {StandDown(now,"出现支付、验证或风险提示，不再操作该弹窗。",true,Miss.Risk);return;}
        if(dlg.Type==Kind.Personal&&!dlg.Claimed&&!dlg.Done&&!dlg.Mobile){
            StandDown(now,"弹窗标明专属红包，未点击领取。",true,Miss.Disabled);return;
        }
        if(dlg.Claimed||dlg.Done||dlg.Mobile) {
            RememberRedraw(page,now);
            if(dlg.Claimed){
                if(awaiting){awaiting=false;T.Confirmed++;T.CreditMs+=Math.Max(0,now-started);}
            }else{Missed(dlg.Mobile?Miss.Phone:Miss.Ended);T.Skipped++;}
            result=dlg;nextClose=now;closeDeadline=now+2300;closeTries=0;
            info(dlg.State+"。");
            ReportLatency(now,dlg.Claimed?"到账":T.LastReason);
            FinishResult(page,dlg,now);return;
        }
        if(cardEnded){
            T.Status="卡片已更新，仅核对结果";
            if(now-endedAt>=2600)StandDown(now,"未能确认迟到的结果，保留弹窗。",false);
            return;
        }
        if(acted){
            if(now-submitted>3400)StandDown(now,"尚未显示明确结果，停止重试并保留弹窗。",false,Miss.Timeout);
            return;
        }
        string answer="";
        Operation op=Operation.None;Node target=null;
        if(dlg.Type==Kind.Voice){StandDown(now,"语音红包已跳过。",true,Miss.Disabled);return;}
        if(dlg.Type==Kind.Other){StandDown(now,"无法确认红包玩法，已保留弹窗。",true,Miss.Disabled);return;}
        if(dlg.Type==Kind.Secret){
            if(!cfg.Words||blockSend||page.NoSend){StandDown(now,"当前模式不发送口令，请手动处理。",true,Miss.Disabled);return;}
            answer=dlg.Prompt.Length>0?dlg.Prompt:pending.Type==Kind.Secret?pending.Hint:"";
            if(cfg.InlineWords&&(pending.Phrase==null||!InlinePhrase.Enabled(cfg)||
               !pending.Phrase.Dedicated(page,pending,dlg))){
                StandDown(now,"弹窗口令或会话无法核对，不发送。",true,Miss.Changed);return;
            }
            if(cfg.Quiet&&dlg.TextBox!=null){StandDown(now,"静默模式不会填写口令，保留弹窗。",true,Miss.Disabled);return;}
            if(dlg.Secret!=null&&Rules.SafePhrase(answer)){
                target=dlg.Secret;op=Operation.Word;
            }
        }else if(dlg.Type==Kind.Draw || dlg.Type==Kind.Chain){
            if(!cfg.Play||cfg.Quiet){StandDown(now,"未开启画图或接龙，保留弹窗。",true,Miss.Disabled);return;}
            string topic=dlg.Prompt.Length>0?dlg.Prompt:pending.Type==dlg.Type?pending.Hint:"";
            if(dlg.Type==Kind.Chain && dlg.TextBox!=null && dlg.Submit!=null){
                answer=Idioms.Next(topic);if(answer.Length>0){target=dlg.Submit;op=Operation.Chain;}
            }else if(dlg.Type==Kind.Draw && dlg.Canvas!=null&&dlg.Submit!=null&&Sketch.Known(topic)) {
                target=dlg.Canvas;answer=topic;op=Operation.Drawing;
            }
        }else if(dlg.Open!=null&&Rules.Ordinary(pending.Type)&&Rules.Ordinary(dlg.Type)){
            op=Operation.Open;target=dlg.Open;
        }
        if(op==Operation.None){
            if(now-started>2100)StandDown(now,Rules.Caption(dlg.Type)+" · 未找到匹配的专用操作或题目，保留弹窗。",true,Miss.Disabled);
            return;
        }
        if(verifyOpen.Length>0&&(op!=Operation.Open||verifyOpen!=dlg.Signature)){
            StandDown(now,"待核对的领取弹窗已变更，停止操作。",true,Miss.Changed);return;
        }
        if(op==Operation.Word&&pending.Phrase!=null&&!cfg.PhraseAttempts.Add(pending.Phrase.Key)){
            StandDown(now,"同一口令已处理，未重复请求。",true,Miss.Disabled);return;
        }
        if(!Run(op,page,target,dlg,answer)){
            if(beforeDispatch&&op==Operation.Open&&verifyOpen.Length==0){verifyOpen=dlg.Signature;return;}
            StandDown(now,"界面已变化或操作被阻止，保留弹窗。",true,Miss.Changed);return;
        }
        acted=true;submitted=now;
        if(cfg.Priority&&op==Operation.Open)claimAt=Math.Max(openedAt,Completed(now));
        info((op==Operation.Open?"已调用拆领按钮":op==Operation.Word?"已调用红包口令按钮":op==Operation.Drawing?"已尝试提交图案":"已尝试提交接龙")+"，等待结果。");
    }
}
}

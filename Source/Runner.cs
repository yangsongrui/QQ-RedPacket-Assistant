using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;

namespace QQNative {
internal sealed class Options {
    internal bool ObserveOnly, Words, Play, SkipFirst, Quiet, Protect, Priority;
    internal bool Follow=true;
    internal volatile bool Sweep,SweepVisible,Folders;
    internal string DismissRequest;
    internal Func<bool> Stopped=delegate {return false;};
}
internal sealed class Totals {
    internal int Protected,Separate,TrayReady,Deferred;
    internal bool Guarded,Priority;
    internal int PeriodMs;
    internal bool Wide;
    internal int Seen,SeenMuted,Pages,Rounds,LastSpan,LastSize,LastMuted,SeenFolders;
    internal string RangeState="";
    internal string ReceiptKey;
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
    internal bool Busy(Surface p){
        Slot s;
        return legacy!=null?legacy.Occupied:slots.TryGetValue(p.Pid+"/"+p.H.ToInt64(),out s)&&s.Flow.Occupied;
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
    }
    void Update(Slot s, List<Surface> pages,long now){
        var f=s.Flow;Count(f.T,-1);
        try{if(pages==null)f.Pause(now);else f.Frame(pages,now);}
        finally{Count(f.T,1);}
    }
    internal void Frame(List<Surface> pages,long now){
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
            if(canRecover&&!f.Occupied&&p.Permit.MainPriority&&p.Elements.Any(Rules.IsClose)){
                var receipt=Rules.Dialog(p,Kind.Common);
                var key=Rules.ReceiptKey(p,receipt);
                T.ReceiptKey=key;
                if(key!=null&&key==request&&!cfg.Stopped()){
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
        if(legacy!=null){legacy.Pause(now);return;}
        T.ReceiptKey=null;Interlocked.Exchange(ref cfg.DismissRequest,null);
        foreach(var s in slots.Values)Update(s,null,now);
        T.Windows=T.Rows=T.Muted=T.Buffered=0;
    }
    internal void End(){
        if(legacy!=null)legacy.End();
        foreach(var slot in slots.Values)slot.Flow.End();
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
    bool acted,blockSend,beforeDispatch,cardEnded;
    long endedAt;
    string verifyOpen="";
    internal Flow(Options o,IActions operations,Action<string> log){
        cfg=o;io=operations;info=log;
    }
    internal bool Occupied {get{return pending!=null||opening.Length>0;}}
    void Note(string key,string what,long now,int limit) {
        long prior;if(alerts.TryGetValue(key,out prior)&&now-prior<limit)return;
        alerts[key]=now;info(what);
    }
    void StandDown(long now,string result,bool skip){
        if(result.Length>0)info(result);
        if(skip)T.Skipped++;
        pending=null;this.result=null;closeTries=0;acted=false;blockSend=false;cardEnded=false;endedAt=0;verifyOpen="";started=0;submitted=0;next=now+(cfg.Priority?30:200);
    }
    static void Clean(Dictionary<string,long> d,long now,long age) {
        foreach(var k in d.Where(x=>now-x.Value>age).Select(x=>x.Key).ToArray())d.Remove(k);
        if(d.Count>4096)foreach(var k in d.OrderBy(x=>x.Value).Take(d.Count-3072).Select(x=>x.Key).ToArray())d.Remove(k);
    }
    internal void End(){pending=null;result=null;opening="";markers.Clear();rows.Clear();rechecked.Clear();used.Clear();recent.Clear();alerts.Clear();lastStamp.Clear();signatures.Clear();mutedLast.Clear();}
    void TrackMarkers(List<Surface> pages,long now){
        foreach(var key in markers.Where(k=>k.Value.Expired(now)||rows.ContainsKey(k.Value.Stamp)).Select(k=>k.Key).ToArray())markers.Remove(key);
        foreach(var p in pages.Where(page=>page.Permit!=null&&page.Permit.MainPriority)){
            p.Markers=null;
            foreach(var r in Rules.Previews(p)){
                if(r.Row.Has("recent-contact-item--selected")||rows.ContainsKey(r.Stamp)||String.IsNullOrEmpty(r.Row.Runtime)||
                    r.Type==Kind.Voice||r.Type==Kind.Chain||r.Type==Kind.Draw||r.Type==Kind.Secret&&!cfg.Words){
                    markers.Remove(r.Key);continue;
                }
                if(markers.Count>=80&&!markers.ContainsKey(r.Key))continue;
                var title=r.Row.All().First(n=>n.Role=="Text"&&n.Text.Length>0);
                markers[r.Key]=new RecentMarker{Seen=now,Tick=Environment.TickCount,Title=title.Text,Runtime=r.Row.Runtime,Stamp=r.Stamp,Muted=r.Muted,Type=r.Type};
            }
            p.Markers=markers;
        }
    }
    void Coverage(List<Surface> pages) {
        var current=new Dictionary<string,int>();
        var muted=new HashSet<string>();
        T.Rows=0;T.Muted=0;T.Buffered=0;
        foreach(var page in pages)foreach(var row in page.Rows){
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
        if(Occupied) {
            if(pending!=null)StandDown(now,"QQ 已展开或窗口状态发生变化，已取消待处理操作。",result==null);
            opening="";waitForChat=0;
        }
        T.Windows=T.Rows=T.Muted=T.Buffered=0;
        markers.Clear();signatures.Clear();mutedLast.Clear();
        T.Status="静默暂停 · 等待 QQ 收进系统托盘";
    }
    bool Run(Operation op,Surface p,Node n,Popup box,string extra){
        beforeDispatch=false;
        if(cfg.ObserveOnly||cfg.Stopped()||n==null||cfg.Quiet!=p.Silent)return false;
        if(cfg.Protect&&(p.Permit==null||!p.Permit.CanRoute(op)))return false;
        if(cfg.Quiet&&(op==Operation.Drawing||op==Operation.Chain||op==Operation.Word&&box!=null&&box.TextBox!=null))return false;
        try{
            if(io.Run(op,p,n,pending,box,extra)){T.Actions++;return true;}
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
        if(cfg.Stopped())return;
        pages=pages.Where(p=>p.Silent==cfg.Quiet&&(!cfg.Protect||p.Permit!=null)).ToList();
        if(cfg.Quiet&&(pages.Count==0||pending!=null&&!pages.Any(p=>p.Pid==pending.Page.Pid&&p.H==pending.Page.H))){
            Pause(now);return;
        }
        if(now>=cleanup){Clean(used,now,7200000);Clean(rechecked,now,45000);Clean(rows,now,1200000);Clean(recent,now,45000);Clean(alerts,now,180000);cleanup=now+60000;}
        T.Windows=pages.Count(p=>p.Chat||p.Recent);
        Coverage(pages);
        if(cfg.Priority&&cfg.Follow&&!cfg.ObserveOnly)TrackMarkers(pages,now);
        T.Status=T.Windows==0?"等待未最小化的 QQ 聊天窗口":cfg.Priority?(cfg.ObserveOnly?"抢包优先 · 只观察，不切群":"抢包优先 · 聊天保护已开，打字时也会自动切群"):
          cfg.Protect?(cfg.ObserveOnly?"聊天保护 · 只观察后台窗口":"聊天保护 · 只在可用的后台窗口中领取"):
          cfg.Quiet?(cfg.ObserveOnly?"托盘只观察 · 不点击，不切换会话":"托盘静默 · 展开 QQ 时自动暂停"):cfg.ObserveOnly?"只观察 · 不执行任何操作":"正在检查展开的聊天窗口";
        if(pending!=null){Advance(pages,now);if(!cfg.Priority||pending!=null||now<next)return;}
        if(now<next||T.Windows==0)return;
        if(cfg.Priority&&opening.Length>0&&now<waitForChat&&
            !pages.Any(p=>p.Selected==opening||openingTopic.Length>0&&ChatGuard.Topic(p)==openingTopic)){
            T.Status="等待切换到红包会话";return;
        }
        var cards=pages.Where(p=>p.Chat).SelectMany(p=>Rules.Cards(p)).OrderByDescending(c=>c.Box.R.Top).ToList();
        var previews=cfg.Follow?pages.SelectMany(p=>Rules.Previews(p)).OrderBy(x=>x.Recalled).ToList():new List<Preview>();
        if(cfg.Follow) {
            var seenRows=new HashSet<string>(previews.Select(x=>x.Key));
            foreach(var p in pages)foreach(var row in p.Rows) {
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
            if(cfg.SkipFirst) {
                foreach(var c in cards)used[c.Token]=now;
                foreach(var r in previews)rows[r.Stamp]=now;
                info("已忽略首次检查时的旧卡片和预览，等待后续变化。");return;
            }
        }
        foreach(var p in pages.Where(x=>x.Elements.Any(Rules.IsClose)))
            Note("open"+p.H,"已有红包弹窗，等待你关闭后继续检查这个窗口。",now,45000);
        foreach(var c in cards){
            if(used.ContainsKey(c.Token))continue;
            if(c.Done||c.Mobile||c.Blocked||c.Type==Kind.Voice) {
                used[c.Token]=now;T.Cards++;T.Skipped++;
                Note("skip"+c.Caption+c.Done,c.Caption+" · "+(c.Done?"已领完、已领取或已过期，跳过。":c.Blocked?"含支付或验证提示，已跳过。":c.Mobile?"QQ 要求用手机操作，跳过。":"语音领取已关闭。"),now,6000);continue;
            }
            if(c.Page.Elements.Any(Rules.IsClose)||!c.Box.Clickable) {
                if(!c.Box.Clickable)Note("noclick","发现卡片，QQ 未提供调用能力，未点击。",now,15000);
                continue;
            }
            if(c.Type==Kind.Secret&&cfg.Words&&c.Page.NoSend&&c.Page.Permit!=null&&c.Page.Permit.MainPriority) {
                Note("draftPhrase","口令红包 · 当前有草稿或不能确认输入框为空，暂不发送。",now,20000);continue;
            }
            if(c.Type==Kind.Secret&&(!cfg.Words||c.Page.NoSend) || (c.Type==Kind.Chain||c.Type==Kind.Draw)&&(!cfg.Play||cfg.Quiet)) {
                T.Cards++;used[c.Token]=now;T.Skipped++;Note("off"+c.Caption,c.Caption+(c.Type==Kind.Secret&&c.Page.NoSend?" · 聊天保护期间不发送口令。":cfg.Quiet&&c.Type!=Kind.Secret?" · 静默模式跳过这类操作。":" · 需要单独启用相应玩法。"),now,6000);continue;
            }
            used[c.Token]=now;T.Cards++;
            if(cfg.ObserveOnly){info("观察到"+c.Caption+"卡片，未点击。");continue;}
            if(cfg.Stopped())return;
            pending=c;started=now;blockSend=c.Page.NoSend;
            if(!Run(Operation.Card,c.Page,c.Box,null,"")){
                if(beforeDispatch&&!rechecked.ContainsKey(c.Token)){
                    rechecked[c.Token]=now;used.Remove(c.Token);T.Cards--;
                    StandDown(now,"",false);return;
                }
                StandDown(now,c.Caption+" · 卡片已变化或不支持调用，未继续。",true);return;
            }
            T.Attempts++;opening="";info(c.Caption+" · 已请求打开卡片，等待 QQ 返回。");return;
        }
        if(opening.Length>0){if(now<waitForChat){T.Status="等待会话加载红包卡片";return;}
            Note("no-card","会话已切换，未识别到可操作的新卡片。",now,5000);opening="";}
        if(!cfg.Follow)return;
        foreach(var r in previews) {
            if(rows.ContainsKey(r.Stamp))continue;
            if(r.Type==Kind.Voice||r.Type==Kind.Secret&&(!cfg.Words||r.Page.NoSend&&!(r.Page.Permit!=null&&r.Page.Permit.MainPriority))||
                (r.Type==Kind.Chain||r.Type==Kind.Draw)&&(!cfg.Play||cfg.Quiet)){
                rows[r.Stamp]=now;continue;
            }
            long prior;if(recent.TryGetValue(r.Key,out prior)&&now-prior<(cfg.Priority?350:2400))continue;
            if(r.Row.Has("recent-contact-item--selected")){rows[r.Stamp]=now;continue;}
            if(r.Page.Elements.Any(Rules.IsClose))continue;
            if(cfg.ObserveOnly){rows[r.Stamp]=now;info((r.Muted?"免打扰会话":"会话")+"出现红包预览，未切换。");continue;}
            if(!cfg.Quiet&&Win.Active(r.Page.H)&&(Busy(r.Page)||Win.MouseBusy)){
                T.Status="正在操作 QQ，暂缓切换会话";
                Note("draft","输入框正在使用，已暂缓自动切换。",now,25000);continue;
            }
            if(!Run(Operation.Session,r.Page,r.Row,null,"")){
                recent[r.Key]=now;Note("norow","会话预览已变化或不可调用。",now,18000);continue;
            }
            rows[r.Stamp]=now;recent[r.Key]=now;T.Visited++;
            openingTopic=ChatGuard.Key(r.Row.All().First(x=>x.Role=="Text"&&x.Text.Length>0).Text);
            opening=r.Key;waitForChat=now+(cfg.Priority?1000:1800);next=now+(cfg.Priority?20:130);
            info((r.Muted?"免打扰会话":"会话")+(r.Recalled?"的红包预览已被顶掉，已核对原会话并请求打开。":"出现红包预览，已请求打开。"));return;
        }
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
    void Advance(List<Surface> pages,long now){
        var page=pages.FirstOrDefault(p=>p.Pid==pending.Page.Pid&&p.H==pending.Page.H);
        if(cfg.Protect&&page!=null) {
            var original=pending.Page.Permit;
            var active=page.Permit;
            if(original==null||active==null||original.Detached!=active.Detached||
                original.Topic!=active.Topic||pending.Page.Tray!=page.Tray) {
                StandDown(now,"会话或窗口类型发生变化，本次操作已取消。",result==null);return;
            }
            blockSend|=page.NoSend;
        }
        if(result!=null){
            if(page==null){StandDown(now,"原窗口已隐藏或关闭，停止关闭操作。",false);return;}
            FinishResult(page,Rules.Dialog(page,pending.Type),now);return;
        }
        T.Status=acted?"已操作，等待 QQ 结果":"正在核对红包弹窗";
        if(now-started>7200){StandDown(now,"等待超时，停止操作此卡片，不重复提交。",true);return;}
        if(page==null){if(now-started>1300)StandDown(now,"原窗口已隐藏或关闭，已取消。",true);return;}
        if(pending.Page.Selected.Length>0 && page.Selected.Length>0 && page.Selected!=pending.Page.Selected){
            StandDown(now,"会话已变更，本次不再操作。",true);return;
        }
        Popup dlg=Rules.Dialog(page,pending.Type);
        if(dlg==null){
            var updated=Rules.Cards(page).FirstOrDefault(x=>x.Box.Runtime==pending.Box.Runtime && pending.Box.Runtime.Length>0);
            // QQNT may change the chat card first and render the receipt later.
            // Only wait for the result from this point on. Never claim again.
            if(updated!=null&&updated.Done&&!cardEnded){cardEnded=true;endedAt=now;}
            if(cardEnded){
                T.Status="卡片已更新，等待 QQ 到账结果";
                if(now-endedAt>=2600)StandDown(now,"卡片已结束，没有独立到账提示，不计入成功。",false);
                return;
            }
            if(acted&&now-submitted>750||!acted&&now-started>2250)StandDown(now,acted?"弹窗已消失，未确认到账。":"未发现可识别的领取弹窗，未确认到账。",false);
            return;
        }
        if(dlg.Blocked) {StandDown(now,"出现支付、验证或风险提示，不再操作该弹窗。",true);return;}
        if(dlg.Claimed||dlg.Done||dlg.Mobile) {
            if(dlg.Claimed)T.Confirmed++;else T.Skipped++;
            info(dlg.State+"。");
            result=dlg;nextClose=now;closeDeadline=now+2300;closeTries=0;
            FinishResult(page,dlg,now);return;
        }
        if(cardEnded){
            T.Status="卡片已更新，仅核对结果";
            if(now-endedAt>=2600)StandDown(now,"未能确认迟到的结果，保留弹窗。",false);
            return;
        }
        if(acted){
            if(now-submitted>3400)StandDown(now,"尚未显示明确结果，停止重试并保留弹窗。",false);
            return;
        }
        string answer="";
        Operation op=Operation.None;Node target=null;
        if(dlg.Type==Kind.Voice){StandDown(now,"语音红包已跳过。",true);return;}
        if(dlg.Type==Kind.Secret){
            if(!cfg.Words||blockSend||page.NoSend){StandDown(now,"当前模式不发送口令，请手动处理。",true);return;}
            answer=dlg.Prompt.Length>0?dlg.Prompt:pending.Type==Kind.Secret?pending.Hint:"";
            if(cfg.Quiet&&dlg.TextBox!=null){StandDown(now,"静默模式不会填写口令，保留弹窗。",true);return;}
            if(dlg.Secret!=null&&Rules.SafePhrase(answer)){
                target=dlg.Secret;op=Operation.Word;
            }
        }else if(dlg.Type==Kind.Draw || dlg.Type==Kind.Chain){
            if(!cfg.Play||cfg.Quiet){StandDown(now,"未开启画图或接龙，保留弹窗。",true);return;}
            string topic=dlg.Prompt.Length>0?dlg.Prompt:pending.Type==dlg.Type?pending.Hint:"";
            if(dlg.Type==Kind.Chain && dlg.TextBox!=null && dlg.Submit!=null){
                answer=Idioms.Next(topic);if(answer.Length>0){target=dlg.Submit;op=Operation.Chain;}
            }else if(dlg.Type==Kind.Draw && dlg.Canvas!=null&&dlg.Submit!=null&&Sketch.Known(topic)) {
                target=dlg.Canvas;answer=topic;op=Operation.Drawing;
            }
        }else if(dlg.Open!=null){
            op=Operation.Open;target=dlg.Open;
        }
        if(op==Operation.None){
            if(now-started>2100)StandDown(now,Rules.Caption(dlg.Type)+" · 未找到匹配的专用操作或题目，保留弹窗。",true);
            return;
        }
        if(verifyOpen.Length>0&&(op!=Operation.Open||verifyOpen!=dlg.Signature)){
            StandDown(now,"待核对的领取弹窗已变更，停止操作。",true);return;
        }
        if(!Run(op,page,target,dlg,answer)){
            if(beforeDispatch&&op==Operation.Open&&verifyOpen.Length==0){verifyOpen=dlg.Signature;return;}
            StandDown(now,"界面已变化或操作被阻止，保留弹窗。",true);return;
        }
        acted=true;submitted=now;
        info((op==Operation.Open?"已调用拆领按钮":op==Operation.Word?"已调用红包口令按钮":op==Operation.Drawing?"已尝试提交图案":"已尝试提交接龙")+"，等待结果。");
    }
}
}

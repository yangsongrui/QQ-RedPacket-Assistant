using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;

namespace QQNative {
internal enum Operation { None, Session, Card, Open, Close, Word, Chain, Drawing, DismissCredit, PhraseFill, PhraseSend }
internal interface IActions {
    bool Run(Operation act,Surface page,Node target,Card card,Popup popup, string answer);
}
internal interface IDispatchState {bool Dispatched {get;}}
internal class DesktopActions : IActions,IDispatchState {
    public bool Dispatched {get;private set;}
    readonly Func<bool> cancelled;
    readonly Options options;
    internal DesktopActions(Func<bool> stop) { cancelled=stop; }
    internal DesktopActions(Options cfg):this(cfg.Stopped) { options=cfg; }
    internal static bool Enabled(Options cfg,Operation act){
        if(cfg==null||cfg.ObserveOnly||cfg.Stopped())return false;
        switch(act){
            case Operation.Word:return cfg.Words;
            case Operation.PhraseFill:
            case Operation.PhraseSend:return InlinePhrase.Enabled(cfg);
            case Operation.Chain:
            case Operation.Drawing:return cfg.Play&&!cfg.Quiet;
            case Operation.Card:
            case Operation.Open:
            case Operation.Close:
            case Operation.DismissCredit:
            case Operation.Session:return true;
            default:return false;
        }
    }
    // Legacy fixture callers supply cancellation only. Production also checks
    // settings at dispatch, independently of the state machine's routing.
    bool Allowed(Operation act){return options==null?!cancelled():Enabled(options,act);}
    bool SameRange(Surface p){
        return options==null||!options.Priority||p.Permit!=null&&
            (p.Permit.Detached||p.Permit.TopOnly==options.TopOnly);
    }
    internal static bool Same(Node n,Node x){
        return n!=null && x!=null && (n==x||(!String.IsNullOrEmpty(n.Runtime)&&n.Runtime==x.Runtime && n.Css==x.Css && n.Text==x.Text));
    }
    internal static bool Valid(Operation act,Surface current,Node n,Card card,Popup d,string answer) {
        if(!current.Available(n) || n.Role=="Hyperlink"||n.Role=="ToolBar")return false;
        if(current.Permit!=null&&!current.Permit.CanRoute(act))return false;
        if(current.Silent&&(act==Operation.Chain||act==Operation.Drawing||act==Operation.Word&&d!=null&&d.TextBox!=null))return false;
        if(act==Operation.PhraseFill||act==Operation.PhraseSend){
            return card!=null&&d==null&&card.Phrase!=null&&answer==card.Hint&&
                Same(n,card.Phrase.Target(current,card,act));
        }
        if((act==Operation.Card||act==Operation.Session)&&InlinePhrase.Visible(current))return false;
        if(act==Operation.Session)
            return n.Has("recent-contact-item")&&Rules.Previews(current).Any(x=>Same(x.Row,n)&&!Rules.Unsupported(x.Type))&&!n.Has("recent-contact-item--selected")&&!current.Elements.Any(Rules.IsClose);
        if(act==Operation.Card)
            return card!=null && (card.Phrase==null||card.Phrase.BeforeOpen(current,card))&&
                !current.Elements.Any(Rules.IsClose)&&Rules.Cards(current).Any(x=>Same(x.Box,n)&&x.Token==card.Token&&x.Type==card.Type&&!x.Done&&!x.Mobile&&!x.Blocked&&!Rules.Unsupported(x.Type));
        if(act==Operation.DismissCredit)
            return card==null&&answer!=null&&answer==Rules.ReceiptKey(current,d)&&Same(n,d.Close)&&Rules.IsClose(n);
        if(d==null||card==null||d.Page.H!=current.H || card.Page.H!=current.H || d.Page.Pid!=current.Pid)return false;
        if(act==Operation.Close)return Same(n,d.Close)&&Rules.IsClose(n)&&!d.Blocked&&(d.Claimed||d.Done||d.Mobile);
        if(d.Done||d.Mobile||d.Blocked||d.Claimed||Rules.Unsupported(d.Type)||Rules.Unsupported(card.Type))return false;
        if(act==Operation.Open)return Same(n,d.Open)&&Rules.Ordinary(card.Type)&&Rules.Ordinary(d.Type);
        if(act==Operation.Word)return (card.Phrase==null||card.Phrase.Dedicated(current,card,d))&&
            !(current.Permit!=null&&current.Permit.MainPriority&&ChatGuard.HasContent(current))&&
            d.Type==Kind.Secret&&Same(n,d.Secret)&&Rules.SafePhrase(answer)&&answer==(d.Prompt.Length>0?d.Prompt:card.Hint);
        string topic=d.Prompt.Length>0?d.Prompt:card.Hint;
        if(act==Operation.Chain)return d.Type==Kind.Chain&&Same(n,d.Submit)&&d.TextBox!=null&&Rules.SafePhrase(answer)&&answer==Idioms.Next(topic);
        if(act==Operation.Drawing)return d.Type==Kind.Draw&&Same(n,d.Canvas)&&d.Submit!=null&&Sketch.Known(answer)&&answer==topic;
        return false;
    }
    static bool StillHere(Surface p,Node n){
        return Win.CanUse(p)&&Scanner.CurrentNode(p,n,false);
    }
    bool Invoke(Operation act,Surface p,Node n) {
        if(!Allowed(act)||!SameRange(p)||!StillHere(p,n))return false;
        if(p.Silent)return TrayAction.Execute(p,n,()=>!Allowed(act)||!SameRange(p),delegate{Dispatched=true;});
        object obj;
        if(n.El.TryGetCurrentPattern(InvokePattern.Pattern,out obj) && Allowed(act)) {
            Dispatched=true;((InvokePattern)obj).Invoke();return true;
        }
        return false;
    }
    bool Fill(Operation act,Surface p,Node n,string phrase){
        if(p.Silent||!Rules.SafePhrase(phrase)||!Allowed(act)||!StillHere(p,n)||n.Role!="Edit"||!n.CanSet)return false;
        object obj;
        if(!n.El.TryGetCurrentPattern(ValuePattern.Pattern,out obj))return false;
        var f=(ValuePattern)obj;
        if(f.Current.IsReadOnly||f.Current.Value.Length>0||!Allowed(act))return false;
        f.SetValue(phrase);
        return Allowed(act)&&f.Current.Value==phrase;
    }
    static Surface Refresh(Surface page) {
        var fresh=Scanner.ReadOne(page.H);
        if(fresh==null||fresh.Pid!=page.Pid||fresh.Tray!=page.Tray)return null;
        fresh.Permit=page.Permit;fresh.Markers=page.Markers;
        if(page.Snapshot&&page.Permit!=null&&!page.Permit.MainPriority&&page.Permit.InQQ){
            fresh.Permit=page.Permit.RebindFront();
            if(fresh.Permit==null)return null;
        }
        if(!Win.CanUse(fresh))return null;
        return fresh;
    }
    bool PhraseAction(Operation act,Surface page,Node expected,Card card,string answer){
        if(!InlinePhrase.Enabled(options)||!page.Tray||!page.Snapshot)return false;
        var live=Refresh(page);
        if(live==null||!Valid(act,live,expected,card,null,answer))return false;
        var target=card.Phrase.Target(live,card,act);
        if(target==null||target.R!=expected.R||!StillHere(live,target))return false;
        // Recheck after resolving the renderer object, right before dispatch.
        // No general invoke, key presses, clipboard or ValuePattern fallback.
        return TrayAction.Execute(live,target,()=>!Allowed(act)||!SameRange(live)||!Win.TrayHidden(live.H),
            delegate{Dispatched=true;},delegate{
                var last=Refresh(live);
                if(last==null||!Valid(act,last,target,card,null,answer))return false;
                var button=card.Phrase.Target(last,card,act);
                if(button==null||button.R!=target.R||!Scanner.CurrentNode(last,button,true))return false;
                if(act==Operation.PhraseSend){
                    var editor=last.Elements.Single(x=>x.Has("ProseMirror"));
                    var text=editor.Kids.Single();
                    if(text.El==null||text.El.Current.Name!=answer)return false;
                }
                return Win.CanUse(last);
            });
    }
    public bool Run(Operation act, Surface page,Node n,Card card,Popup dialog,string answer){
        Dispatched=false;
        try{
            if(!Allowed(act)||!SameRange(page)||!Win.CanRead(page)||!Valid(act,page,n,card,dialog,answer))return false;
            if(act==Operation.PhraseFill||act==Operation.PhraseSend)return PhraseAction(act,page,n,card,answer);
            if(options!=null&&options.InlineWords&&act==Operation.Word&&(!page.Tray||
               !InlinePhrase.Enabled(options)||card.Phrase==null||card.Phrase.Filled||card.Phrase.Spent||answer!=card.Hint))return false;
            if(page.Silent&&(act==Operation.Chain||act==Operation.Drawing||dialog!=null&&dialog.TextBox!=null&&act==Operation.Word))return false;
            if(act==Operation.Session){
                if((!page.Silent||Win.Active(page.H))&&Win.MouseBusy)return false;
                // Revalidate the preview row because list virtualization may reuse the row.
                var first=Rules.Previews(page).FirstOrDefault(x=>Same(x.Row,n));
                if(first==null)return false;
                var now=Refresh(page);if(now==null||now.Elements.Any(Rules.IsClose)||InlinePhrase.Visible(now))return false;
                if(now.Permit!=null&&now.Permit.TopOnly&&!TopWatch.BindLive(now))return false;
                var entry=Rules.Previews(now).FirstOrDefault(x=>x.Key==first.Key && x.Stamp==first.Stamp &&
                    x.Type==first.Type&&!Rules.Unsupported(x.Type)&&!x.Row.Has("recent-contact-item--selected"));
                return entry!=null && (page.Silent&&!Win.Active(now.H)||!Win.MouseBusy) && Invoke(act,now,entry.Row);
            }
            if(act==Operation.Card) {
                if(!Rules.IsPacketNode(n)||!page.Snapshot&&!StillHere(page,n))return false;
                if(page.Permit!=null||page.Snapshot){
                    var fresh=Refresh(page);
                    if(fresh==null||fresh.Selected!=page.Selected||!Valid(act,fresh,n,card,null,""))return false;
                    var copy=Rules.Cards(fresh).FirstOrDefault(c=>c.Token==card.Token&&Same(c.Box,n));
                    return copy!=null&&Invoke(act,fresh,copy.Box);
                }
                return Invoke(act,page,n);
            }
            var live=Refresh(page);
            if(live==null||live.Pid!=page.Pid||live.Selected!=page.Selected||live.Tray!=page.Tray)return false;
            var modal=Rules.Dialog(live,act==Operation.DismissCredit?Kind.Common:card.Type);
            if(modal==null || !Same(dialog.Close,modal.Close) || dialog.Signature!=modal.Signature || !Valid(act,live,n,card,modal,answer))return false;
            if(act==Operation.Close||act==Operation.DismissCredit)return Invoke(act,live,modal.Close);
            if(act==Operation.Open)return Invoke(act,live,modal.Open);
            if(act==Operation.Word||act==Operation.Chain) {
                if(modal.TextBox!=null && !Fill(act,live,modal.TextBox,answer))return false;
                return Invoke(act,live,act==Operation.Word?modal.Secret:modal.Submit);
            }
            if(act==Operation.Drawing) {
                if(!Draw(live,modal,answer)||!Allowed(act))return false;
                var after=Scanner.ReadOne(live.H);
                var check=after==null?null:Rules.Dialog(after,card.Type);
                if(check==null || !Same(check.Close,modal.Close)||check.Blocked||check.Mobile||check.Done||check.Claimed||check.Type!=Kind.Draw||!Same(check.Submit,modal.Submit))return false;
                return Invoke(act,after,check.Submit);
            }
        }catch(Exception){}
        return false;
    }
    // Draw only on a recognized, foreground, unobstructed QQ drawing canvas.
    bool Draw(Surface page,Popup dlg,string subject) {
        if(page.Silent)return false;
        var n=dlg.Canvas;var r=n.R;
        var lines=Sketch.Lines(subject);
        if(lines==null||r.Width<70||r.Height<70||r.Width>850||r.Height>850||!StillHere(page,n)||!Win.Active(page.H)||Win.MouseBusy)return false;
        var handle=Win.WindowFromPoint(Win.Center(r));
        if(handle==IntPtr.Zero||Win.GetAncestor(handle,2)!=page.H||Win.Owner(handle)!=page.Pid)return false;
        foreach(var line in lines) {
            if(!StillHere(page,n)||!StillHere(page,dlg.Close)||Win.Bounds(n.El.Current.BoundingRectangle)!=r)return false;
            bool held=false;IntPtr pos=IntPtr.Zero;
            try{
                foreach(var q in line){
                    var pt=new Point(r.Left+r.Width*q.X/100,r.Top+r.Height*q.Y/100);
                    if(!Allowed(Operation.Drawing)||!Win.Active(page.H)||Win.MouseBusy||Win.WindowFromPoint(pt)!=handle||!r.Contains(pt))return false;
                    pos=Win.LParam(handle,pt);
                    if(!Win.PostMessage(handle,held?0x0200U:0x0201U,(IntPtr)1,pos))return false;
                    held=true;Thread.Sleep(9);
                }
            }finally{if(held&&Win.IsWindow(handle)&&Win.Owner(handle)==page.Pid)Win.PostMessage(handle,0x0202,IntPtr.Zero,pos);}
        }
        return Allowed(Operation.Drawing);
    }
}
}

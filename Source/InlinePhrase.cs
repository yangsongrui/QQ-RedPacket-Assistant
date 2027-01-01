using System;
using System.Collections.Generic;
using System.Linq;

namespace QQNative {
// QQNT may offer a two-step flow in the chat area, outside its wallet dialog.
// Never take over a pre-existing tip or draft. Only QQ can insert the phrase.
// This short-lived proof belongs to one card, one tray window and one editor.
internal sealed class InlinePhrase {
    const string TipClass="password-luckymoney-tip",MaskClass="password-luckymoney-tip-mask";
    readonly string topic,title,row,editor,area;
    internal readonly string Key;
    internal bool Filled,Spent;
    internal long FilledAt;
    InlinePhrase(Surface p,Card c,Node selected,Node edit,Node panel){
        topic=p.Permit.Topic;title=ChatGuard.TitleNode(p).Text;row=selected.Runtime;
        editor=edit.Runtime;area=panel.Runtime;
        // A collision only suppresses a submission. Never use hashes to
        // validate the actual text or carry permission across a restart.
        Key=topic+"/"+Rules.ShortKey(c.Hint);
    }
    internal static bool Enabled(Options c){
        return c!=null&&c.InlineWords&&c.Words&&c.Priority&&c.Protect&&c.Quiet&&c.Follow&&
            !c.ObserveOnly&&!c.Play&&!c.Stopped();
    }
    internal static bool Visible(Surface p){
        return p.Elements.Any(n=>n.Live&&(n.Has(TipClass)||n.Has(MaskClass)));
    }
    static Node Only(IEnumerable<Node> nodes){
        var pair=nodes.Take(2).ToArray();
        return pair.Length==1?pair[0]:null;
    }
    static bool Bound(Node n){return n!=null&&n.Live&&!n.Offscreen&&!String.IsNullOrEmpty(n.Runtime);}
    static bool Empty(Node e){
        return Bound(e)&&e.Has("is-empty")&&e.Kids.Count==1&&e.Kids[0].Has("ProseMirror-trailingBreak")&&
            e.Kids[0].Role=="Text"&&e.Kids[0].Text==""&&e.Kids[0].Kids.Count==0;
    }
    static bool SameCard(Surface p,Card c){
        if(c==null||c.Type!=Kind.Secret||c.Own||c.Done||c.Mobile||c.Blocked||!Bound(c.Box)||
           !Rules.SafePhrase(c.Hint)||c.Page.H!=p.H||c.Page.Pid!=p.Pid||!c.Page.Tray)return false;
        var choices=Rules.Cards(p).Where(x=>x.Type==Kind.Secret&&x.Hint==c.Hint&&!x.Done&&!x.Own).Take(2).ToArray();
        if(choices.Length!=1)return false;
        var q=choices[0];
        if(q.Token!=c.Token||q.Blocked||q.Mobile||!DesktopActions.Same(c.Box,q.Box)||!q.Box.Clickable||
           !q.Box.Parents().Any(n=>n.Has("wallet-message")&&n.Has("message-container--others")))return false;
        var fields=q.Box.All().Where(n=>n.Role=="Text"&&n.Text!="").ToArray();
        return fields.Length==2&&fields.All(n=>n.ExactText&&n.Live&&n.Kids.Count==0)&&
            fields.Count(n=>n.Text=="口令红包"||n.Text=="文字口令红包")==1&&fields.Count(n=>n.Text==c.Hint)==1;
    }
    static bool Context(Surface p,Card c,out Node selected,out Node edit,out Node panel,Node allowedClose=null){
        selected=edit=panel=null;
        if(p==null||!p.Tray||p.H==IntPtr.Zero||p.Pid<=0||!p.Chat||!p.Recent||p.Permit==null||
           !p.Permit.MainPriority||p.Permit.Detached||p.Permit.YieldInput||p.Permit.InQQ||
           p.Permit.Target!=p.H||p.Permit.ProcessId!=p.Pid||p.Permit.Front==IntPtr.Zero||p.Permit.Front==p.H||
           String.IsNullOrEmpty(p.Permit.Topic)||p.Permit.Topic!=ChatGuard.Topic(p)||TopWatch.SublistOrChanging(p)||
           p.Elements.Any(n=>Rules.IsClose(n)&&n!=allowedClose||n.Has("is-composing")||n.Has("composition")||
              n.Has("ProseMirror-composition")||n.Has("is-editing")||n.Has("multi-select")||
              n.Has("forward-panel")||n.Has("context-menu")||n.Has("search-header")||n.Has("record-panel")||
              n.Has("history-panel")||n.Has("chat-history")||n.Has("search-result-item")||
              n.Live&&n.Role=="Edit"&&n.Focus)||!SameCard(p,c))return false;
        var header=ChatGuard.TitleNode(p);
        if(!Bound(header)||!header.ExactText)return false;
        selected=Only(p.Rows.Where(n=>n.Has("recent-contact-item--selected")));
        if(!Bound(selected)||!selected.Parents().Any(n=>n.Has("recent-contact-list"))||
           Folders.Label(Folders.Title(selected))||ChatGuard.Key(Folders.Title(selected))!=p.Permit.Topic||
           p.Rows.Count(n=>ChatGuard.Key(Folders.Title(n))==p.Permit.Topic)!=1)return false;
        edit=Only(p.Elements.Where(n=>n.Has("ProseMirror")||n.Has("ExEditor-qq-msg-editor")||n.Has("ck-editor__editable")));
        panel=Only(p.Elements.Where(n=>n.Has("chat-msg-area")));
        if(!Bound(edit)||!Bound(panel)||panel.Parent==null||!edit.Has("ProseMirror")||
           !edit.Has("ExEditor-qq-msg-editor")||edit.Role!="Group"||edit.Parent==null||
           !edit.Parent.Has("msg-input")||!edit.Parent.Has("q-scroll-view")||edit.Parent.Parent!=panel.Parent||
           panel.Parents().Any(n=>n.Has("message")||n.Has("recent-contact-item")||n.Role=="Hyperlink"))return false;
        return panel.Parent.Kids.Count(n=>n.Live&&n.Has("chat-func-bar")&&n.Role=="ToolBar")==1;
    }
    internal static InlinePhrase Start(Surface p,Card c){
        Node selected,edit,panel;
        if(!Context(p,c,out selected,out edit,out panel)||Visible(p)||p.NoSend||ChatGuard.HasContent(p)||!Empty(edit))return null;
        return new InlinePhrase(p,c,selected,edit,panel);
    }
    bool SamePage(Surface p,Card c,out Node edit,out Node panel,Node allowedClose=null){
        Node selected;
        return Context(p,c,out selected,out edit,out panel,allowedClose)&&!Spent&&
            p.Permit.Topic==topic&&ChatGuard.TitleNode(p).Text==title&&selected.Runtime==row&&
            edit.Runtime==editor&&panel.Runtime==area;
    }
    internal bool BeforeOpen(Surface p,Card c){
        Node edit,panel;
        return !Filled&&SamePage(p,c,out edit,out panel)&&!Visible(p)&&!p.NoSend&&!ChatGuard.HasContent(p)&&Empty(edit);
    }
    // A native one-click dialog can appear instead of the inline tip. With
    // tray-only consent it must also show an explicit, matching phrase and
    // leave the same editor empty. Never infer a missing prompt from the card.
    internal bool Dedicated(Surface p,Card c,Popup d){
        Node edit,panel;
        if(Filled||d==null||d.Page!=p||d.Type!=Kind.Secret||!Bound(d.Close)||!Rules.IsClose(d.Close)||
           !p.Elements.Contains(d.Close)||!Bound(d.Secret)||!d.Secret.Clickable||d.TextBox!=null||
           d.Done||d.Claimed||d.Mobile||d.Blocked||d.Submit!=null||d.Canvas!=null||d.Open!=null||
           d.Prompt!=c.Hint||!SamePage(p,c,out edit,out panel,d.Close)||Visible(p)||p.NoSend||
           ChatGuard.HasContent(p)||!Empty(edit))return false;
        var phrase=Only(d.Nodes.Where(n=>n.Live&&n.Role=="Text"&&n.ExactText&&n.Kids.Count==0&&
            n.Text==c.Hint&&!n.Clickable));
        return phrase!=null&&d.Nodes.Contains(d.Secret)&&p.Elements.Contains(phrase)&&p.Elements.Contains(d.Secret);
    }
    internal Node Target(Surface p,Card c,Operation op){
        Node edit,panel;
        if(!SamePage(p,c,out edit,out panel))return null;
        if(op==Operation.PhraseFill&&!Filled){
            if(p.NoSend||ChatGuard.HasContent(p)||!Empty(edit))return null;
            var tip=Only(p.Elements.Where(n=>n.Has(TipClass)));
            var mask=Only(p.Elements.Where(n=>n.Has(MaskClass)));
            if(!Bound(tip)||!Bound(mask)||tip.Parent!=panel||mask.Parent!=panel.Parent||tip.Role!="Group"||
               !tip.Clickable||tip.R.IsEmpty||!mask.R.Contains(tip.R)||tip.Text!=""||tip.Kids.Count!=2||
               tip.Kids.Any(n=>!n.Live||n.Role!="Text"||!n.ExactText||n.Clickable||n.Kids.Count!=0)||
               tip.Kids[0].Text!="点击输入口令"||tip.Kids[1].Text!=c.Hint)return null;
            return tip;
        }
        if(op!=Operation.PhraseSend||!Filled||Visible(p)||edit.Has("is-empty")||edit.Kids.Count!=1)return null;
        // Reject normalization differences, line breaks, mentions, images,
        // links, composition, rich content, an attached file or another edit.
        var value=edit.Kids[0];
        if(!Bound(value)||value.Role!="Text"||!value.ExactText||value.Kids.Count!=0||value.Clickable||
           value.Css!=""||value.Text!=c.Hint||edit.Parent.Kids.Any(n=>n!=edit&&n.Live)||
           p.Elements.Any(n=>n.Live&&n.Match(@"(^|[ _-])(?:attachment|reply-msg|reply-message|quote-message|file-preview|forward-msg)(?:$|[ _-])")))return null;
        var send=Only(p.Elements.Where(n=>n.Has("send-msg")));
        if(!Bound(send)||!send.Clickable||send.Role!="Button"||send.Text!="发送"||!send.ExactText||
           send.R.IsEmpty||send.Parent==null||!send.Parent.Has("send")||send.Parent.Has("send--disabled")||
           send.Parent.Parent==null||!send.Parent.Parent.Has("operation")||send.Parent.Parent.Parent!=panel.Parent||
           send.Kids.Any(n=>n.Role!="Text"||n.Text!="发送"))return null;
        return send;
    }
}
}

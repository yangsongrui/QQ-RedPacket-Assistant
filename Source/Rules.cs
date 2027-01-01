using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;

namespace QQNative {
internal enum Kind { Common, Luck, Personal, Secret, Voice, Draw, Chain, Other }
internal sealed class Card {
    internal Surface Page; internal Node Box;
    internal Kind Type;
    internal bool Done,Mobile,Own,Blocked;
    internal string Token,Hint;
    internal InlinePhrase Phrase;
    internal string Caption {get{return Rules.Caption(Type);}}
}
internal sealed class Preview {
    internal Surface Page; internal Node Row; internal bool Recalled;
    internal bool Muted; internal string Key, Stamp; internal Kind Type;
}
// Keep only the identity of a recently seen marker, not the preview's contents.
// Rebinding requires the same live QQ window, unique title and UIA row ID.
internal sealed class RecentMarker {
    internal string Title,Runtime,Stamp;
    internal Kind Type;internal bool Muted;
    internal long Seen;
    internal int Tick,Lifetime=4000;
    internal bool Expired(long now){
        int limit=Lifetime==12000?12000:4000;
        return now<Seen||now-Seen>limit||unchecked((uint)(Environment.TickCount-Tick))>(uint)limit;
    }
}
internal sealed class Popup {
    internal Surface Page; internal Node Close,Open,Secret,TextBox,Submit,Canvas;
    internal string Prompt="", State="",Signature="";
    internal Kind Type;
    internal bool Done,Blocked,Mobile,Claimed;
    internal List<Node> Nodes=new List<Node>();
}
internal static class Rules {
    static readonly string[] Names={"普通红包","拼手气红包","专属红包","口令红包","语音红包","画图红包","接龙红包","特殊红包"};
    internal static string Caption(Kind k){return Names[(int)k];}
    static readonly Regex End=new Regex(@"已被领完|已被抢完|已领完|已领取|已经领取|已过期|已失效|已抢光|已抢完|已领光|已拆开|已退回|已派完|已抢到|红包过期|已被领光|领过了|手慢了|被领完了|被抢光了|红包派完|已抢空|已领过|非指定|不是发给你|非领取对象|不是你的|不可领取|未抢到|无法领取|抢晚了|来晚了|被抢完|发给别人的|领完了",RegexOptions.Compiled);
    static readonly Regex MobileOnly=new Regex(@"(?:请|仅|前往|需要|暂不支持|使用|需在|只能|打开).{0,18}(?:手机|移动端)|(?:手机QQ|手机端|移动端).{0,12}(?:查看|领取|打开|操作|参与)|当前版本不支持|暂不支持此类型|暂不支持该类型",RegexOptions.Compiled);
    // “已存入手机QQ钱包余额” is a credit line. QQ places the separate
    // “查看领取详情” control immediately after it in the accessibility tree.
    static readonly Regex CreditLine=new Regex(@"已(?:存入|计入|转入)\s*(?:你的|您的)?\s*(?:(?:手机\s*)?QQ\s*钱包(?:\s*余额)?|余额|零钱)",RegexOptions.Compiled);
    static readonly Regex Risk=new Regex(@"支付密码|请输入密码|确认支付|立即支付|转账给|收款码|向他人付款|手机号验证|滑块验证|收银台|输入验证码|身份验证|人脸识别|安全验证|实名认证|塞钱进红包|塞钱|确认付款|开通服务|发红包|继续支付|添加银行卡|确认转账|付款码|输入金额|总金额|红包个数|银行卡号|交易密码|领取频繁|操作频繁|操作过于频繁|网络异常|账号异常|冻结|稍后再试|系统繁忙|风险提示|账号受限",RegexOptions.Compiled);
    static readonly Regex Marker=new Regex(@"^(?:\[|\【)?(?:QQ|群)?(?:拼手气|普通|语音口令|语音|文字口令|口令|专属|指定|画图|绘画|接龙|成语接龙|随机|个人|幸运)?红包(?:\]|】)?$",RegexOptions.Compiled);
    static readonly Regex Pre=new Regex(@"(?:^|[:：\s]|\[\d+\+?条\])(?:\[(?:QQ|群)?(?:拼手气|普通|语音口令|语音|文字口令|口令|专属|画图|接龙|成语接龙)?红包\]|【(?:QQ|群)?(?:拼手气|普通|语音|文字口令|口令|专属|画图|接龙)?红包】|(?:QQ|拼手气|普通|语音口令|语音|文字口令|口令|专属|画图|成语接龙|接龙)红包(?:$|[：: ]))",RegexOptions.Compiled);
    // QQ can show the generic wallet marker and the actual type as separate
    // labels. Only a complete label may override it, never a greeting keyword.
    static readonly Regex Variant=new Regex(@"(?:^|[\[【\s：:])(?:QQ|群)?(?<name>语音口令|语音|朗读|文字口令|口令|暗号|画图|绘画|涂鸦|简笔画|成语接龙|接龙|特殊|任务|互动|答题|视频|表情|接力|游戏)红包(?=$|[\]】\s：:])",RegexOptions.Compiled);
    static readonly Regex NonClaimControl=new Regex(@"(?:^|[ _-])(?:voice|audio|record|microphone|passphrase|kouling|secret|word[-_]btn|idiom|chain|draw|drawing|canvas|paint|answer|send|submit|reply)(?:$|[ _-])",RegexOptions.Compiled|RegexOptions.IgnoreCase);
    static readonly Regex NonClaimPrompt=new Regex(@"^(?:(?:请说出|请朗读|请画出|请接龙|接龙|口令|暗号|题目)[：:]|(?:按住|长按|点击)(?:录音|说话|录制)$|发送$|提交$|回复$)",RegexOptions.Compiled);
    internal static bool Ordinary(Kind k){return k==Kind.Common||k==Kind.Luck;}
    internal static bool Unsupported(Kind k){return k==Kind.Other||k==Kind.Voice||k==Kind.Personal;}
    // QQ sometimes splits "给…的专属红包" across adjacent text nodes or
    // exposes a generic wallet label before the actual type. Exclusion wins.
    internal static bool Personal(string text){
        return !String.IsNullOrEmpty(text)&&(text.Contains("专")||text.Contains("指")||text.Contains("定"))&&
            Regex.IsMatch(Regex.Replace(text,@"[\s\u200b-\u200f\u2060\ufeff]",""),
                @"(?:专属|指定|定向)(?:的|个人|好友|成员|群成员|领取人|拼手气)?红包|(?:红包仅限|仅限指定)(?:本人|成员|好友|用户|领取人)");
    }
    static Kind WithVariant(Kind initial,string text){
        if(initial==Kind.Personal||Personal(text))return Kind.Personal;
        var marker=Variant.Match(text);
        if(!marker.Success)return initial;
        Kind type=TypeOf(marker.Groups["name"].Value+"红包");
        if(!Ordinary(initial)&&initial!=Kind.Other&&initial!=type)return Kind.Other;
        for(marker=marker.NextMatch();marker.Success;marker=marker.NextMatch()){
            if(TypeOf(marker.Groups["name"].Value+"红包")!=type)return Kind.Other;
        }
        return type;
    }
    internal static Kind TypeOf(string s) {
        if(Personal(s))return Kind.Personal;
        if(Regex.IsMatch(s,"语音|朗读|读出口令|说出口令|说口令"))return Kind.Voice;
        if(Regex.IsMatch(s,"接龙"))return Kind.Chain;
        if(Regex.IsMatch(s,"画图|绘画|涂鸦|简笔画"))return Kind.Draw;
        if(Regex.IsMatch(s,"口令|文字暗号|暗号红包"))return Kind.Secret;
        if(Regex.IsMatch(s,"专属|指定|定向"))return Kind.Personal;
        if(Regex.IsMatch(s,"拼手气|随机红包|幸运红包"))return Kind.Luck;
        if(Regex.IsMatch(s,@"普通红包|QQ红包|群红包|个人红包|^红包$|\[红包\]|【红包】"))return Kind.Common;
        return Kind.Other;
    }
    internal static bool IsMarker(string s){return Marker.IsMatch(s);}
    static readonly Regex OpenClass=new Regex(@"(?:^| )(?:lucky[-_]money[-_]+|red[-_]packet[-_]+)?(?:(?:open|receive|grab|unpack|unseal|rob|claim|chai)(?:[-_]+(?:red[-_]?(?:bag|packet)|money|icon|btn|button|circle|wrap|wrapper|coin|animate|normal)){0,2}|btn[-_]open|open[-_]red[-_]?packet)(?: |$)",RegexOptions.Compiled|RegexOptions.IgnoreCase);
    static readonly Regex OpenLabel=new Regex("^(?:开|拆|领|领取|打开|拆开|点击拆开|点击领取|立即领取|立即开抢|抢红包|领红包|开红包|拆红包|领取红包|拆开红包|点击开红包|点击领取红包|点击拆开红包)$",RegexOptions.Compiled);
    internal static bool IsMobile(string s){
        return MobileOnly.IsMatch(CreditLine.Replace(s,"\n").Replace("查看领取详情","\n"));
    }
    internal static bool Dangerous(string s){return Risk.IsMatch(s)||Regex.IsMatch(s,@"付款|支付(?!的红包)|收款|转账|验证码|授权登录|输入密码|交易验证|重新验证|异常操作|确认汇款|购买|下单|扣款|打赏|充值|开通会员|领取失败|操作失败");}
    internal static bool SafePhrase(string s) {
        return !String.IsNullOrEmpty(s) && s.Length<=32 && !Dangerous(s) && !IsMobile(s) && !IsMarker(s)
            && !Regex.IsMatch(s,@"[0-9]{5}|加群|转账|收款|付款|同意|承诺|借钱|借款|欠款|贷款|验证码|密码|支付|点击链接|扫码|红包|解锁|手机号|身份证|网址|http|www",RegexOptions.IgnoreCase)
            && Regex.IsMatch(s,@"^[\u3400-\u9fffA-Za-z0-9，。！、？,.!?\x20]+$") && Regex.IsMatch(s,@"[\u3400-\u9fffA-Za-z0-9]");
    }
    internal static string ShortKey(string s){return Node.Tag(s).ToString("x8");}
    internal static bool IsPacketNode(Node n){
        return (n.Has("lucky-money__bg")||n.Has("lucky-money__container")||n.Has("lucky-money__card")||n.Has("red-packet-card")||n.Has("red-packet__bg"))
           && n.Parents().Any(a=>a.Has("wallet-message")||a.Has("red-packet-message"))
           && n.Parents().Any(a=>a.Has("message")||a.Has("chat-msg-area"))
           && !n.Parents().Any(a=>a.Has("chat-func-bar")||a.Has("recent-contact-item")||a.Has("markdown-element")||a.Role=="Hyperlink"||a.Role=="ToolBar");
    }
    internal static IEnumerable<Card> Cards(Surface p){
        foreach(Node n in p.Elements){
            if(!n.Live || !IsPacketNode(n))continue;
            if(n.All().Skip(1).Any(v=>v.Live && v.Has("lucky-money__bg")))continue;
            string[] words=n.All().Skip(1).Where(x=>x.Text.Length>0).Select(x=>x.Text).ToArray();
            string label=words.FirstOrDefault(s=>IsMarker(s))??words.FirstOrDefault(s=>s.EndsWith("红包")&&s.Length<=12)??n.Text.Split(' ').FirstOrDefault()??"";
            string meta=String.Join(" ",words);
            var type=WithVariant(TypeOf(label),n.Text+" "+meta);
            if(n.Match(@"(?:^|[ _-])(?:exclusive|designated|specific-recipient)(?:$|[ _-])"))type=Kind.Personal;
            bool done=End.IsMatch(n.Text+" "+meta)||n.Match(@"(?:expired|exhausted|has-received|opened|already-received|is-finished)");
            bool blocked=Dangerous(n.Text+" "+meta)||n.Match(@"payment|transfer|qrcode|captcha");
            bool mobile=IsMobile(n.Text+" "+meta);
            string hint=words.FirstOrDefault(w=>!IsMarker(w) && !End.IsMatch(w) && !IsMobile(w))??"";
            string code=String.IsNullOrEmpty(n.Runtime)?n.Id:n.Runtime;
            string chat=p.Permit!=null&&p.Permit.MainPriority?p.Permit.Topic+"-":"";
            yield return new Card{Page=p,Box=n,Type=type,Done=done,Mobile=mobile,Blocked=blocked,Own=n.Parents().Any(a=>a.Match(@"(?:--self|--mine|container--me\b|message-container--own)")),Hint=hint,Token=p.H.ToInt64()+"-"+chat+code+"-"+ShortKey(label+"|"+hint)};
        }
    }
    internal static string RowKey(Surface p, Node row){
        var title=row.All().FirstOrDefault(n=>n.Role=="Text"&&n.Text.Length>0);
        return title==null?"":p.H.ToInt64()+"."+ShortKey(title.Text);
    }
    internal static IEnumerable<Preview> Previews(Surface p){
        Dictionary<string,int> counts=null;
        bool mayRecall=p.Markers!=null&&p.Markers.Count>0&&p.Permit!=null&&p.Permit.MainPriority;
        foreach(var row in p.WatchRows){
            if(!row.Clickable)continue;
            var texts=row.All().Where(n=>n.Role=="Text"&&n.Text.Length>0).ToArray();
            if(texts.Length<2)continue;
            Node title=texts[0];
            if(title.Text=="群助手"||title.Text=="折叠的群聊"||title.Text=="群聊助手")continue;
            Match match=null;
            for(int i=1;i<texts.Length;i++){
                if(!texts[i].Text.Contains("红包"))continue;
                var m=Pre.Match(texts[i].Text);
                if(m.Success){match=m;break;}
            }
            if(match==null&&!mayRecall||!ChatGuard.RowPermitted(p,row))continue;
            var whole=String.Join(" ",texts.Skip(1).Select(x=>x.Text));
            if(Personal(whole))continue;
            if(End.IsMatch(whole)||IsMobile(whole)||Risk.IsMatch(whole))continue;
            if(row.Parents().Any(v=>v.Has("chat-msg-area")))continue;
            string key=RowKey(p,row);
            if(counts==null){
                counts=new Dictionary<string,int>();
                foreach(var item in p.Rows){
                    string id=RowKey(p,item);int frequency;
                    counts.TryGetValue(id,out frequency);counts[id]=frequency+1;
                }
            }
            int matches;
            if(!counts.TryGetValue(key,out matches)||matches!=1)continue;
            if(match==null){
                RecentMarker seen;
                if(!p.Markers.TryGetValue(key,out seen)||seen.Expired(seen.Seen)||seen.Title!=title.Text||
                   seen.Runtime!=row.Runtime||String.IsNullOrEmpty(row.Runtime)||row.Has("recent-contact-item--selected")||
                   Dangerous(whole))continue;
                yield return new Preview{Page=p,Row=row,Type=seen.Type,Key=key,Stamp=seen.Stamp,Muted=seen.Muted,Recalled=true};
                continue;
            }
            yield return new Preview{Page=p,Row=row,Type=WithVariant(TypeOf(match.Value),whole),Key=key,Stamp=key+"."+ShortKey(whole),Muted=row.All().Any(x=>x.Has("no-disturb-icon"))};
        }
    }
    internal static bool IsClose(Node n) { return n.Live&&(n.Has("lucky-money-close-icon")||n.Has("red-packet-close")||n.Has("lucky-money__close")); }
    // Manual dashboard recovery only. A receipt from before this run is never
    // claimed, counted or dismissed just because the observer found it.
    internal static string ReceiptKey(Surface p,Popup d){
        if(p==null||d==null||p!=d.Page||p.Permit==null||!p.Permit.MainPriority||p.Permit.Detached||p.Permit.InQQ||
            !p.Silent||!p.Recent||!p.Chat||p.Permit.Topic==""||p.Permit.Topic!=ChatGuard.Topic(p)||
            !d.Claimed||d.Blocked||d.Mobile||d.Done||d.Open!=null||d.TextBox!=null||d.Secret!=null||
            d.Submit!=null||d.Canvas!=null||d.Close==null||!d.Close.Clickable||!IsClose(d.Close)||d.Close.Runtime.Length==0||
            d.Nodes.Any(n=>n.Role=="Edit"||n.Role=="Hyperlink"||n.Role=="CheckBox"))return null;
        if(!d.Nodes.Any(n=>n.Text=="查看领取详情")||!d.Nodes.Any(n=>CreditLine.IsMatch(n.Text))||
            !d.Nodes.Any(n=>n.Text.Contains("¥")||n.Text.Contains("￥")||n.Text=="元")||
            !d.Nodes.Any(n=>Regex.IsMatch(n.Text,@"^(?:¥|￥)?\s*\d{1,5}[.]\d{2}(?:元)?$")))return null;
        return p.Pid+"|"+p.H+"|"+p.Tray+"|"+p.Permit.Topic+"|"+d.Signature;
    }
    static bool IsButtonArea(Node n,Node close) {
        if(n.R.Width==0||close.R.Width==0)return true;
        int unit=Math.Max(20,close.R.Width);
        Point c=Win.Center(n.R);
        return c.X>=close.R.Left-unit*16 && c.X<=close.R.Right+unit*2 && c.Y>=close.R.Top-unit && c.Y<=close.R.Top+unit*28;
    }
    internal static Popup Dialog(Surface p,Kind expected) {
        var closing=p.Elements.Where(IsClose).ToList();
        if(closing.Count!=1)return null;
        Node close=closing[0], par=close.Parent;
        if(par==null || par.Parents().Any(z=>z.Has("message")||z.Has("recent-contact-item")||z.Role=="ToolBar"))return null;
        var dlg=new Popup{Page=p,Close=close,Type=expected};
        bool local=par.Match("lucky-money|red-packet|hongbao|redbag")||par.Role=="Window"||par.Role=="Pane"&&par.R.Width>0&&par.R.Width<580;
        var parts=par.Kids.Where(a=>a!=close && (local||par.Kids.IndexOf(a)>par.Kids.IndexOf(close))
                    && !a.Match(@"chat-msg-area|chat-func-bar|recent-contact|sidebar|editor|avatar-span|message-container|chat-input|ml-area|chat-header")
                    && a.Role!="ToolBar"&&a.Role!="Hyperlink"&&a.Role!="Document").ToArray();
        foreach(var a in parts)foreach(var n in a.All()){
            if(!n.Live||!IsButtonArea(n,close)||n.Parents().TakeWhile(x=>x!=par).Any(x=>x.Role=="Hyperlink"||x.Has("message")||x.Has("chat-input-area")||x.Has("recent-contact-item")))continue;
            dlg.Nodes.Add(n);
        }
        var texts=dlg.Nodes.Select(x=>x.Text).Where(s=>s.Length>0).ToArray();
        string msg=String.Join(" ",texts);
        var statusText=String.Join(" ",dlg.Nodes.Where(n=>n.Text.Length>0&&!n.Parents().TakeWhile(x=>x!=par).Any(x=>x.Has("detail"))).Select(n=>n.Text));
        bool wallet=CreditLine.IsMatch(statusText);
        dlg.Mobile=IsMobile(statusText);
        dlg.Blocked=Dangerous(msg)||dlg.Nodes.Any(n=>n.Match(@"(^|[ _-])(captcha|pay-password|risk|verify|payment|transfer|send-red|send-money)(?:\b|_)"));
        dlg.Done=End.IsMatch(msg)||close.Has("white")&&Regex.IsMatch(msg,@"已领\s*\d+\s*/\s*\d+|手气最佳|红包已抢完|红包已派完");
        dlg.Claimed=wallet||Regex.IsMatch(statusText,@"你(?:抢到|领取)了\s*\d+(?:\.\d+)?\s*元|[0-9]\s*元.{0,10}已到账");
        string specialty=texts.FirstOrDefault(s=>IsMarker(s)&&TypeOf(s)!=Kind.Common);
        if(specialty!=null)dlg.Type=TypeOf(specialty);
        if(Regex.IsMatch(msg,"按住说|说出口令|长按说|请读出|语音口令|语音红包"))dlg.Type=Kind.Voice;
        else if(Regex.IsMatch(msg,"接龙红包|成语接龙|发送接龙"))dlg.Type=Kind.Chain;
        else if(Regex.IsMatch(msg,"画图红包|请画出|绘画红包|提交画作"))dlg.Type=Kind.Draw;
        else if(Regex.IsMatch(msg,"发送口令|发口令|文字口令|口令红包|输入口令")&&dlg.Type!=Kind.Voice)dlg.Type=Kind.Secret;
        var open=new List<Node>();
        foreach(var n in dlg.Nodes) {
            string t=n.Text.Replace(" ","");
            if(n.Role=="Edit"&&n.CanSet && n.Match("passphrase|idiom|chain|word|answer|kouling|password-red|secret-code"))dlg.TextBox=n;
            if(n.Match("draw-canvas|drawing-board|lucky-money__canvas|paint-board"))dlg.Canvas=n;
            if(n.Match("voice-word|voice-content|passphrase|command-text|kouling-content|secret-text|password-text|draw-topic|chain-word")&&SafePhrase(n.Text))dlg.Prompt=n.Text;
            Match pr=Regex.Match(n.Text,@"^(?:请说出|请读出|请画出|请朗读|请接龙|请说出下面的口令|语音口令|文字口令|口令|接龙|题目|请画|请接)(?:是|为)?[：:\s「“]+([^”」\r\n]{1,32})[”」]?$");
            if(pr.Success&&SafePhrase(pr.Groups[1].Value.Trim()))dlg.Prompt=pr.Groups[1].Value.Trim();
            var btn=n.NearestButton(par);
            if(btn==par || btn==null || !dlg.Nodes.Contains(btn) || btn==close || btn.Match("detail|cancel|link|close|send-money|pay-button"))continue;
            if((OpenLabel.IsMatch(t)||t.Length==0&&OpenClass.IsMatch(n.Css)) &&
               !btn.Words().Any(word=>!OpenLabel.IsMatch(word.Replace(" ","")))) {
                 if(!open.Contains(btn))open.Add(btn);
            }
            if(Regex.IsMatch(t,@"^(?:发送口令|发口令|回复口令|一键发送口令|发送口令并领取|发送口令领取红包|点击发送口令|立即发送口令|发送口令领红包)$"))dlg.Secret=btn;
            if(Regex.IsMatch(t,"^(?:按住说出口令|按住说口令|长按说出口令|长按说口令|按住读出口令|说出口令|点击录制口令|按住录制口令|点击说出口令|按住说语音口令|长按录制口令|长按说出语音口令)$") ||
                (dlg.Type==Kind.Voice&&Regex.IsMatch(t,"^(?:按住说话|按住录音|长按录音|按住录制|长按说话)$"))) {
                dlg.Type=Kind.Voice;
            }
            if(Regex.IsMatch(t,@"^(?:发送接龙|提交接龙|接龙并领取|提交答案|提交画作|发送画作|提交绘画|发送语音口令|提交语音口令)$"))dlg.Submit=btn;
        }
        if(Personal(msg)||expected==Kind.Personal){
            dlg.Type=Kind.Personal;dlg.Secret=dlg.Submit=dlg.Canvas=dlg.TextBox=null;
        }
        // A second action, an editor or a recording/sending control cannot be
        // turned into a normal claim by a child or sibling labelled "领取".
        if(open.Count==1&&Ordinary(dlg.Type)){
            dlg.Type=WithVariant(dlg.Type,msg);
            if(Ordinary(dlg.Type)&&dlg.Secret==null&&dlg.Submit==null&&dlg.Canvas==null&&dlg.TextBox==null&&
                !dlg.Nodes.Any(n=>n.Role=="Edit"||NonClaimControl.IsMatch(n.Css)||NonClaimPrompt.IsMatch(n.Text.Trim())))
                dlg.Open=open[0];
            else if(Ordinary(dlg.Type))dlg.Type=Kind.Other;
        }
        // A sender's greeting can contain a fake status. Do not count any window with a live open button.
        if(open.Count>0 || dlg.Secret!=null || dlg.TextBox!=null || dlg.Submit!=null || dlg.Canvas!=null || dlg.Mobile || dlg.Blocked)dlg.Claimed=false;
        dlg.State=dlg.Blocked?"安全或支付提示":dlg.Mobile?"QQ 提示需在手机端操作":dlg.Claimed?(wallet?"已显示到账提示 · QQ 钱包已入账":"已显示到账提示"):dlg.Done?"已领完、已领取或失效":"正在确认弹窗";
        dlg.Signature=p.H+":"+close.Runtime+":"+ShortKey(msg);
        return dlg;
    }
}
}

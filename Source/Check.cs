using System;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using System.Windows.Automation;
namespace QQNative {
internal class Check {
    static bool CanResolve(Surface p, Node n) {
        try{return TrayAction.Resolve(p,n)!=null;}catch{return false;}
    }
    static void ListCapabilities(Surface page){
        var popup=Rules.Dialog(page,Kind.Common);
        var allCards=Rules.Cards(page).ToList();
        Console.WriteLine("packet_state close_icons={0} ended={1} cards={2} popup={3}",
            page.Elements.Count(Rules.IsClose),allCards.Count(c=>c.Done),allCards.Count,popup!=null);
        if(popup!=null){
            Console.WriteLine("receipt_recovery={0}",Rules.ReceiptKey(page,popup)!=null);
            Console.WriteLine("receipt wallet_label={0} detail_text={1} money_label={2} amount_label={3} close_button={4} clear={5}",
                popup.Nodes.Any(n=>n.Text.Contains("钱包")&&n.Text.Contains("已存入")),popup.Nodes.Any(n=>n.Text=="查看领取详情"),
                popup.Nodes.Any(n=>n.Text.Contains("¥")||n.Text.Contains("￥")||n.Text=="元"),
                popup.Nodes.Any(n=>System.Text.RegularExpressions.Regex.IsMatch(n.Text,@"^(?:¥|￥)?\s*\d{1,5}[.]\d{2}(?:元)?$")),
                popup.Close.Clickable,!popup.Nodes.Any(n=>n.Role=="Edit"||n.Role=="Hyperlink"||n.Role=="CheckBox"));
            Console.WriteLine("result credit={0} ended={1} mobile={2} blocked={3} open={4} text={5} detail={6} close_available={7} white={8} input={9}",
                popup.Claimed,popup.Done,popup.Mobile,popup.Blocked,popup.Open!=null,popup.Secret!=null,
                popup.Nodes.Any(n=>n.Has("detail")||n.Text=="查看领取详情"),CanResolve(page,popup.Close),popup.Close.Has("white"),
                popup.Nodes.Any(n=>n.Role=="Edit"||n.Role=="Hyperlink"));
        }
        foreach(var x in page.Elements.Where(n=>n.Text=="返回"||n.Text=="群助手"||n.Text=="群聊助手"||n.Text=="折叠的群聊").Take(4)){
            Console.WriteLine("Folder label={0} role={1}",x.Text,x.Role);
            foreach(var v in x.Parents().Take(4))Console.WriteLine(" control={0} class={1} size={2}x{3} clickable={4} live={5} default={6}",v.Role,
              System.Text.RegularExpressions.Regex.Replace(v.Css,@"[^ a-zA-Z_-]",""),v.R.Width,v.R.Height,v.Clickable,v.Live,
              v.Clickable&&v.R.Width<470&&v.R.Height<180&&CanResolve(page,v));
            var row=x.Parents().FirstOrDefault(n=>n.Has("recent-contact-item"));
            if(row!=null)Console.WriteLine("folder subtree="+String.Join(", ",row.All().Select(n=>System.Text.RegularExpressions.Regex.Replace(n.Css,@"[^ a-zA-Z_-]",""))));
        }
        Console.WriteLine("row layouts="+String.Join(" | ",page.Rows.Select(n=>System.Text.RegularExpressions.Regex.Replace(n.Css,@"[^ a-zA-Z_-]","")).Distinct().Take(8)));
        var scroller=page.Elements.FirstOrDefault(n=>n.Has("recent-contact-list"));
        if(scroller==null)return;
        var first=page.Rows.FirstOrDefault();
        foreach(var node in scroller.Parents().Take(6).Concat(new[]{first,page.Rows.LastOrDefault()}).Where(n=>n!=null&&n.El!=null).Distinct()){
            try{
                string kind=node==scroller?"list":node==first?"first":node.Has("recent-contact-item")?"last":"ancestor";
                Console.WriteLine("{0} control={1} class={2} size={3}x{4} scroll_top={5} patterns={6}",kind,node.Role,
                    System.Text.RegularExpressions.Regex.Replace(node.Css,@"[^ a-zA-Z_-]",""),node.R.Width,node.R.Height,node.R.Top-scroller.R.Top,
                    String.Join(",",node.El.GetSupportedPatterns().Select(p=>p.ProgrammaticName.Split('.')[0])));
                object obj;
                if(node.El.TryGetCurrentPattern(ScrollPattern.Pattern,out obj)){
                    var scroll=((ScrollPattern)obj).Current;
                    Console.WriteLine("vertical={0} pct={1:0.000} view={2:0.000}",scroll.VerticallyScrollable,scroll.VerticalScrollPercent,scroll.VerticalViewSize);
                }
            }catch(Exception e){Console.WriteLine("Cannot inspect pattern "+e.GetType().Name);}
        }
    }
    static int Resolved(Surface page){
        int hits=0;
        foreach(var row in page.Rows)try{if(TrayAction.Resolve(page,row)!=null)hits++;}catch{}
        return hits;
    }
    // Read-only eligibility diagnostics. No clicks, scrolling or message contents.
    static void RangeStatus(){
        var scanner=new Scanner(true,true,true);
        var guard=new ChatGuard{Priority=true};
        var timer=Stopwatch.StartNew();
        var seen=new System.Collections.Generic.HashSet<string>();
        var lists=new ListScroll();
        var signatures=new System.Collections.Generic.Dictionary<string,int>();
        int frames=0;
        while(timer.ElapsedMilliseconds<26500&&frames++<240){
            var raw=scanner.Read();
            var h=Win.GetForegroundWindow();
            var live=guard.Select(raw,h,scanner.Pids.Contains(Win.Owner(h)),ChatGuard.PointerWindow(),timer.ElapsedMilliseconds);
            foreach(var p in live.Where(x=>x.Permit.MainPriority)){
                var head=Folders.Header(p);
                var rows=p.Rows.ToList();
                var folder=rows.FirstOrDefault(n=>Folders.Label(Folders.Title(n)));
                var panel=ListScroll.Pane(p);
                if(panel!=null){
                    double offset,visible;
                    bool measured=lists.Read(p,panel,out offset,out visible);
                    string token=VisitCounts.Signature(p);
                    if(!signatures.ContainsKey(token))signatures[token]=signatures.Count;
                    int anchors=rows.Count(n=>n.Live&&panel.R.Contains(n.R)&&n.Parents().Contains(panel));
                    Console.WriteLine("t={0} tray={1} pos={2:0.00} view={3:0.00} list={4} rows={5} fit={6} folder={7} group_mode={8} bounds={9}",
                        timer.ElapsedMilliseconds,p.Tray?1:0,measured?offset:-1,visible,signatures[token],rows.Count,anchors,
                        folder!=null?1:0,Folders.Inside(p)?1:0,rows.FirstOrDefault()==null?-1:rows.First().R.Top-panel.R.Top);
                }
                if(Folders.Inside(p))Console.WriteLine("  sublist t={0} visible_lists={1} list_count={2} rows={3} self={4} anchor={5} chat={6}",
                    timer.ElapsedMilliseconds,p.Elements.Count(n=>n.Has("recent-contact-list")&&n.Live),p.Elements.Count(n=>n.Has("recent-contact-list")),rows.Count,folder!=null,
                    ListScroll.Pane(p)!=null,p.Chat);
                var selected=rows.FirstOrDefault(n=>n.Has("recent-contact-item--selected"));
                var same=rows.Where(n=>ChatGuard.Key(Folders.Title(n))==ChatGuard.Topic(p)&&Folders.Title(n)!="").ToList();
                var editors=p.Elements.Where(n=>n.Has("ProseMirror")||n.Has("ExEditor-qq-msg-editor")||n.Has("ck-editor__editable")).ToList();
                var x=String.Format("chat={0} topic={1} occupiedOrUnknown={2} editors={3} liveEmpty={4} selected={5} matches={6} anchor={7} folder={8} valid={9} inside={10} foreground={11}",
                    p.Chat,ChatGuard.Topic(p)!="",ChatGuard.HasContent(p),editors.Count,editors.Count(n=>n.Live&&(n.Has("is-empty")||n.Has("ck-placeholder"))),
                    selected!=null,same.Count,selected!=null&&same.Contains(selected),folder!=null,head!=null,Folders.Inside(p),p.Permit.InQQ);
                if(!seen.Add(x))continue;
                Console.WriteLine(x);
                if(seen.Count==1){
                    Console.WriteLine("  IME={0} editing={1}",p.Elements.Any(n=>n.Has("is-composing")||n.Has("ProseMirror-composition")||n.Has("composition")),p.Elements.Any(n=>n.Has("is-editing")));
                    foreach(var ed in editors.Take(2)){
                        Console.WriteLine("  editor role={0} labelMatches={1} container={2} children={3} labeledEmpty={4}",ed.Role,
                            ChatGuard.TitleNode(p)!=null&&ChatGuard.TitleNode(p).Text==ed.Text,
                            ed.Parent!=null&&ed.Parent.Has("msg-input"),ed.Kids.Count,ChatGuard.LabeledEmpty(p,ed));
                    }
                }
                if(folder!=null)Console.WriteLine("  groupIndicator items={0} image={1} clickable={2} selected={3} previews={4} ready={5}",
                    folder.All().Count(n=>n.Role=="Text"&&n.Text!=""),folder.All().Any(n=>n.Has("item__content")&&n.Kids.Any(k=>k.Role=="Image")),
                    folder.Clickable,folder.Has("recent-contact-item--selected"),Rules.Previews(p).Count(),
                    head!=null&&Folders.Pick(p,FolderAction.Enter,Folders.Stamp(head))!=null);
            }
            Thread.Sleep(85);
        }
        Console.WriteLine("range frames={0} states={1}",frames,seen.Count);
    }
    static void Main(string[] args){
        Win.SetProcessDPIAware();
        if(args.Contains("--range")){RangeStatus();return;}
        if(!args.Contains("--details")){
            var snapshot=new Scanner(true,true,true);
            var pages=snapshot.Read();
            Console.WriteLine("QQNT {0} visible={1} tray={2} rows={3} faults={4} scan_ms={5}",
                snapshot.Build,pages.Count(x=>!x.Tray),pages.Count(x=>x.Tray),
                pages.Sum(x=>x.Rows.Count()),snapshot.Faults,snapshot.LastMs);
            if(snapshot.DiscoveryIssue.Length>0)Console.WriteLine(snapshot.DiscoveryIssue);
            return;
        }
        var priority=new Scanner(true,true);
        var guard=new ChatGuard{Priority=true};
        for(int i=0;i<3;i++){
            var all=priority.Read();var h=Win.GetForegroundWindow();
            var eligible=guard.Select(all,h,priority.Pids.Contains(Win.Owner(h)),ChatGuard.PointerWindow(),i*600).Where(Win.CanUse).ToList();
            Console.WriteLine("QQNT {0} mode=priority ready={1} protected={2} faults={3} scan_ms={4}",priority.Build,eligible.Count,guard.ProtectedCount,priority.Faults,priority.LastMs);
            if(i==2)foreach(var page in eligible)ListCapabilities(page);
            if(i==2)foreach(var page in eligible)Console.WriteLine("rows={0} outside={1} muted_icons={2} cards={3} previews={4} MSAA_matches={5} stable={6}",
                page.Rows.Count(),page.Rows.Count(page.BufferedRow),page.Rows.Count(x=>x.All().Any(n=>n.Has("no-disturb-icon"))),
                Rules.Cards(page).Count(),Rules.Previews(page).Count(),Resolved(page),Win.CanUse(page));
            if(i<2)Thread.Sleep(600);
        }
        foreach(var quiet in new[]{true,false}){
            var scanner=new Scanner(quiet);
            for(int i=0;i<3;i++){
                var pages=scanner.Read();
                Console.WriteLine("QQNT {0} mode={1} windows={2} faults={3} scan_ms={4}",scanner.Build,quiet?"tray":"visible",pages.Count,scanner.Faults,scanner.LastMs);
                if(i==1)foreach(var p in pages) {
                    Console.WriteLine("rows={0} muted_icons={1} chat={2} cards={3} previews={4} with_pattern={5}",p.Rows.Count(),p.Rows.Count(x=>x.All().Any(n=>n.Has("no-disturb-icon"))),p.Chat,Rules.Cards(p).Count(),Rules.Previews(p).Count(),p.Rows.Count(x=>x.Clickable));
                    if(quiet)Console.WriteLine("available={0} MSAA_matches={1}",Win.CanUse(p),Resolved(p));
                }
                Thread.Sleep(140);
            }
        }
    }
}
}

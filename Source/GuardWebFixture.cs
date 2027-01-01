// Two local WebView2 trees. Both are hidden before any action. The guard receives
// one of them as a simulated foreground window. No real QQ windows are enumerated,
// no global keystrokes or mouse operations are used, and no page has a network URL.
#if !CHAT_MOCK
#error Compile this fixture with GuardWebFixture.ps1 only.
#endif
using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace QQNative {
internal partial class GuardWebFixture:Form {
    static readonly string Html=@"<!doctype html><html lang='zh-CN'><head><meta charset='utf-8'>
<meta http-equiv='Content-Security-Policy' content=""default-src 'none';style-src 'unsafe-inline';script-src 'unsafe-inline';form-action 'none';base-uri 'none'"">
<style>*{box-sizing:border-box}body{margin:0;font-family:'Microsoft YaHei';background:white}
#top{position:absolute;left:10px;top:10px;width:480px;height:40px}
#top button{width:160px;height:32px}
#panel{position:absolute;left:28px;top:55px;width:425px;height:265px}
.lucky-money__bg{width:190px;height:120px;background:orange}
#bar{position:absolute;left:15px;top:344px;height:40px;width:510px}
#input{position:absolute;left:15px;top:403px;width:530px;height:56px}
#draft{height:47px;width:300px}#send{width:92px;height:40px}
.lucky-money-close-icon{position:absolute;top:7px;left:230px;width:25px;height:25px}
#pop{position:absolute;left:260px;top:60px;width:270px;height:255px}
#inner{position:absolute;left:16px;top:50px;width:202px;height:172px}
#inner button{display:block;height:45px;width:126px}
#recent{position:absolute;left:472px;top:264px;width:172px;height:98px}
#recent .recent-contact-item{width:166px;height:87px;padding:3px}
#recent span{display:block}
</style></head><body>
<div role='group' class='window-title-bar container-topbar' id='top'>
<button type='button' class='chat-header__contact-name' id='header' onclick=""trace+='H'"">模拟群</button></div>
<div role='group' class='chat-msg-area need-inverted-colors' id='panel'></div>
<div id='bar' role='toolbar' class='chat-func-bar' aria-label='工具栏'><button onclick=""trace+='B'"">红包</button></div>
<div id='input' role='group' class='chat-input-area'><textarea id='draft' class='ProseMirror ExEditor-qq-msg-editor is-empty'></textarea></div>
<button id='send' onclick=""trace+='S'"">发送</button>
<div role='group' class='lucky-money' id='pop'></div>
<div role='group' id='recent'></div>
<script>
let by=id=>document.getElementById(id),trace='',scenario='',before='',checksum='',edits=0,issue=false,actualInput=0;
let editor=by('draft');
editor.addEventListener('input',()=>actualInput++);
function init(t,isFront){
  by('recent').className='';by('recent').innerHTML='';
  trace='';scenario=t;issue=false;actualInput=0;edits=0;
  by('pop').innerHTML='';
  let title=(isFront&&t!='duplicate')?'前台会话':'模拟群';
  by('header').textContent=title;by('header').setAttribute('aria-label',title);
  by('top').className='window-title-bar container-topbar'+(!isFront&&t=='search'?' search-header':'');
  editor.className='ProseMirror ExEditor-qq-msg-editor'+((isFront||t=='draft')?'':' is-empty');
  editor.value=isFront?'正在输入未发出的测试文本':t=='draft'?'后台未发出的草稿':'';
  if(editor.value)editor.setSelectionRange(2,6,'backward');
  let kind=isFront?'普通红包':t=='word'?'口令红包':t=='voice'?'语音红包':t=='chain'?'接龙红包':t=='draw'?'画图红包':t=='luck'?'拼手气红包':'普通红包';
  by('panel').innerHTML='<div class=message role=group><div class=""message-container message-container--others wallet-message"" role=group><div class=""lucky-money__bg lucky-money__single-lines"" role=group onclick=""card()""><p>'+kind+'</p><p>新年快乐</p>'+(t=='expired'&&!isFront?'<p>已领完</p>':'')+'</div></div></div>';
  if(t=='existing'&&!isFront)dialog('<span>¥</span> <span>0.01</span><p>已存入手机QQ钱包余额</p>');
  before=by('header').textContent;
  checksum=fingerprint();
}
function fingerprint(){return JSON.stringify([editor.value,editor.selectionStart,editor.selectionEnd,editor.selectionDirection,by('header').textContent]);}
function editBackground(){
  if(!safe())return false;
  editor.value='未完成的草稿';editor.classList.remove('is-empty');editor.setSelectionRange(1,3);checksum=fingerprint();return true;
}
function changeTopic(){
  if(!safe())return false;
  before='另一会话';by('header').setAttribute('aria-label',before);by('header').textContent=before;checksum=fingerprint();return true;
}
function safe(){return !issue&&fingerprint()===checksum&&before===by('header').textContent&&actualInput===0;}
function edit(){
  if(!safe()){issue=true;return false;}
  editor.value+='测';edits++;
  if(edits%2)editor.setSelectionRange(3,7,'backward');
  else editor.setSelectionRange(editor.value.length,editor.value.length);
  checksum=fingerprint();
  return true;
}
function dialog(content){
  by('pop').innerHTML='<button class=""lucky-money-close-icon"" onclick=""dismiss()"">×</button><div role=group id=inner>'+content+'</div>';
}
function credit(){dialog('<span>¥</span> <span>0.01</span><p>已存入手机QQ钱包余额</p><button class=detail onclick=""trace+=8"">查看领取详情</button>');}
function card(){
  trace+='C';
  if(scenario==='burst'&&!trace.includes('R')){by('recent').querySelectorAll('span')[2].textContent='下一条普通消息';credit();return;}
  if(scenario=='credit'||scenario=='delayed'){credit();return;}
  if(scenario=='word'||scenario=='secretAfterOpen'){dialog('<p>口令：新年快乐</p><button class=""word-btn"" onclick=""trace+=1"">发送口令</button>');return;}
  if(scenario=='phone'){dialog('<p>请在手机QQ上领取</p>');return;}
  dialog('<p>'+(scenario=='risk'?'安全验证':'模拟红包')+'</p><button class=""lucky-money__open-btn"" onclick=""receive()"">开</button>');
}
function receive(){trace+='O';credit();}
function dismiss(){trace+='X';if(scenario=='delayed'&&trace=='CX')return;by('panel').innerHTML='';by('pop').innerHTML='';}
let nextCard='';
function preparePriority(t) {
  init(t,true);
  nextCard=by('panel').innerHTML;
  if(t!=='burst')by('panel').innerHTML='';
  by('recent').className='recent-contact-list';
  by('recent').innerHTML='<div role=group class=recent-contact-item onclick=""visit()""><span>测试目标</span><span>12:05</span><span>[QQ红包]</span><i role=img aria-label=""已免打扰"" class=no-disturb-icon></i></div>';
  if(t==='search')by('top').classList.add('search-header');
  if(t==='existing')credit();
  if(t==='word'){editor.classList.add('is-empty');editor.value='';checksum=fingerprint();}
  return safe();
}
function visit(){
  if(!safe()){issue=true;return;}
  trace+='R';by('recent').firstChild.classList.add('recent-contact-item--selected');
  before='测试目标';by('header').textContent=before;by('header').setAttribute('aria-label',before);
  by('panel').innerHTML=nextCard;
  checksum=fingerprint();
}
</script></body></html>";
    delegate bool Child(IntPtr h,IntPtr p);
    [DllImport("user32.dll")]static extern bool EnumChildWindows(IntPtr parent,Child cb,IntPtr p);
    [DllImport("user32.dll")]static extern bool IsChild(IntPtr parent,IntPtr child);
    protected override bool ShowWithoutActivation{get{return true;}}
    protected override CreateParams CreateParams {
        get{var c=base.CreateParams;c.ExStyle|=0x08000000|0x80;return c;} // WS_EX_NOACTIVATE, WS_EX_TOOLWINDOW
    }
    readonly WebView2 view=new WebView2();
    IntPtr self,browser;
    int pid;
    static bool passed,verbose;
    static volatile bool seized;
    static int samples,editsDuringFrame,editsChecked;
    static System.Threading.Timer monitor;
    GuardWebFixture(){
        using(var g=Graphics.FromHwnd(IntPtr.Zero))ClientSize=new Size((int)(655*g.DpiX/96f),(int)(496*g.DpiY/96f));
        FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;Opacity=0;
        StartPosition=FormStartPosition.Manual;Location=new Point(60,80);view.Dock=DockStyle.Fill;Controls.Add(view);
    }
    async Task LoadMock(CoreWebView2Environment env){
        self=Handle;
        await view.EnsureCoreWebView2Async(env);
        var ready=new TaskCompletionSource<bool>();
        view.CoreWebView2.NavigationCompleted+=(s,e)=>ready.TrySetResult(e.IsSuccess);
        view.NavigateToString(Html);
        if(await Task.WhenAny(ready.Task,Task.Delay(12000))!=ready.Task||!ready.Task.Result)throw new Exception("Test page not ready.");
        await Task.Delay(300);
        var windows=new List<IntPtr>();EnumChildWindows(self,(h,l)=>{windows.Add(h);return true;},IntPtr.Zero);
        var renderer=windows.Single(h=>Win.Class(h)=="Chrome_RenderWidgetHostHWND");
        browser=windows.First(h=>Win.Class(h).StartsWith("Chrome_WidgetWin")&&Win.Owner(h)==Win.Owner(renderer));
        pid=Win.Owner(browser);
        if(pid==0||!IsChild(self,browser))throw new Exception("Missing test-owned WebView");
        Hide();
        await Task.Delay(180);
    }
    bool LocalHidden(){
        return !seized&&self!=IntPtr.Zero&&browser!=IntPtr.Zero&&IsChild(self,browser)&&Win.Owner(browser)==pid&&
            !Win.IsWindowVisible(self)&&!Win.IsWindowVisible(browser);
    }
    bool Owns(IntPtr w){return self!=IntPtr.Zero&&w!=IntPtr.Zero&&(w==self||IsChild(self,w));}
    Surface Snapshot(bool main=false){
        if(!LocalHidden())throw new Exception("Mock must remain hidden and test-owned.");
        var p=Scanner.ReadOne(browser,main);
        if(p==null||p.Pid!=pid||p.H!=browser||!p.Tray||!p.Chat||p.Recent!=main)throw new Exception("Wrong synthetic window.");
        return p;
    }
    Task<string> Js(string code){return view.ExecuteScriptAsync(code);}
    static void Dump(Surface p){
        foreach(var n in p.Elements.Where(x=>x.Role!="Pane"||x.Focus))Console.WriteLine("{0} {1} enabled={2} clickable={3} {4}",n.Role+(n.Focus?"-FOCUSED":""),n.Css,n.Live,n.Clickable,n.Text);
    }
    async Task InitCase(GuardWebFixture front,string name) {
        await Js("init('"+name+"',false)");await front.Js("init('"+name+"',true)");await Task.Delay(130);
        var tree=await Task.Run(()=>Snapshot());
        if(verbose)Dump(tree);
        if(!tree.Elements.Any(n=>n.Has("chat-header__contact-name")&&n.Text=="模拟群")||
           !tree.Elements.Any(n=>n.Has("chat-msg-area"))||!tree.Elements.Any(n=>n.Has("chat-func-bar"))||
           !tree.Elements.Any(n=>n.Has("ProseMirror")&&(name=="draft"||n.Has("is-empty")))||
           !Rules.Cards(tree).Any())throw new Exception("Incomplete synthetic chat shape.");
    }

#if !QA_SHAPE
    sealed class Scenario {
        internal string Id,Expected;internal int Receipts;
        internal Scenario(string id,string expected="",int receipts=0){Id=id;Expected=expected;Receipts=receipts;}
    }
    static readonly Scenario[] Cases={
        new Scenario("normal","COX",1),new Scenario("luck","COX",1),
        new Scenario("credit","CX",1),new Scenario("delayed","CXX",1),new Scenario("phone","CX"),
        new Scenario("risk","C"),new Scenario("expired"),new Scenario("observe"),
        new Scenario("word"),new Scenario("secretAfterOpen","C"),
        new Scenario("voice"),new Scenario("draw"),new Scenario("chain"),
        new Scenario("draft"),new Scenario("existing"),new Scenario("duplicate"),new Scenario("search"),
        new Scenario("hover"),new Scenario("targetActive"),
        new Scenario("switchAfterCard","C"),new Scenario("switchAfterCheck"),new Scenario("stopAfterOpen","CO"),
        new Scenario("draftAfterCheck"),new Scenario("draftAfterCard","C"),new Scenario("titleAfterCheck"),
        new Scenario("frontTitleAfterCheck"),new Scenario("frontTitleAfterCard","C")
    };
    static readonly Scenario[] PriorityCases={
        new Scenario("normal","RCOX",1),new Scenario("credit","RCX",1),
        new Scenario("phone","RCX"),new Scenario("risk","RC"),new Scenario("secretAfterOpen","RC"),
        new Scenario("word","RC1"),new Scenario("observe"),new Scenario("search"),new Scenario("existing"),
        new Scenario("burst","CXRCOX",2)
    };
    async Task<bool> ExerciseMain(Scenario sc){
        string name=sc.Id;
        if(await Js("preparePriority('"+name+"')")!="true")throw new Exception("Could not initialize priority fixture");
        await Task.Delay(120);
        var cfg=new Options{Quiet=true,Protect=true,Priority=true,Follow=true,Words=true,ObserveOnly=name=="observe"};
        var guard=new ChatGuard{Priority=true,MockFront=()=>browser};
        var flow=new WindowFlows(cfg,new DesktopActions(()=>!LocalHidden()),s=>{if(verbose)Console.WriteLine("  "+s);});
        string trace="";
        var watch=System.Diagnostics.Stopwatch.StartNew();long first=-1,claim=-1;
        for(int i=0;i<10;i++){
            var snapshot=await Task.Run(()=>Snapshot(true));
            if(i==0&&verbose)Dump(snapshot);
            if(!snapshot.Snapshot||snapshot.Elements.Any(n=>n.El!=null)||Win.CanUse(snapshot))
                throw new Exception("An idle snapshot must not expose live controls.");
            var pages=guard.Select(new List<Surface>{snapshot},browser,true,browser,i*140);
            if(i==0&&name!="search"&&(pages.Count!=1||!pages[0].Permit.MainPriority||Rules.Previews(pages[0]).Count()!=1))throw new Exception("Missing eligible priority row");
            if(name!="word"&&await Js("edit()")!="true")throw new Exception("Draft changed in priority scenario");
            await Task.Run(()=>flow.Frame(pages,i*140));
            trace=(await Js("trace")).Trim('"');
            if(trace.Contains("R")&&first<0)first=watch.ElapsedMilliseconds;
            if(trace.Contains("O")&&claim<0)claim=watch.ElapsedMilliseconds;
            if(await Js("safe()")!="true"||!LocalHidden()||guard.Interrupted)throw new Exception("Priority scenario touched mock input or changed OS focus");
            await Task.Delay(45);
            if(i>=4&&!flow.Occupied)break;
        }
        trace=(await Js("trace")).Trim('"');
        bool ok=trace==sc.Expected&&flow.T.Confirmed==sc.Receipts&&flow.T.Visited==(sc.Expected.Length>0?1:0)&&
            (sc.Expected=="RC1"||!flow.Occupied)&&await Js("safe()")=="true";
        Console.WriteLine("{0} priority-{1} trace={2} expected={3} visit_ms={4} open_ms={5}",
            ok?"PASS":"FAIL",name,trace==""?"-":trace,sc.Expected==""?"-":sc.Expected,first,claim);
        flow.End();return ok;
    }
    async Task<bool> Exercise(GuardWebFixture front,Scenario sc){
        string name=sc.Id;
        await InitCase(front,name);
        bool maySpeak=false,stopped=false;
        IntPtr head=front.browser;
        var cfg=new Options{Quiet=true,Protect=true,Words=true,Play=true,Follow=true,ObserveOnly=name=="observe",Stopped=()=>stopped};
        var guard=new ChatGuard{HiddenMock=browser,MockFront=()=>head};
        var flow=new Flow(cfg,new DesktopActions(()=>stopped||!LocalHidden()||!front.LocalHidden()),s=>{
            if(verbose)Console.WriteLine("  "+s);
            if(s.Contains("已调用红包口令")||s.Contains("已尝试提交"))maySpeak=true;
        });
        string trace="";
        bool changedFrontTitle=false;
        for(int i=0;i<11;i++){
            long at=i==0?0:1400+300*(i-1);
            var pair=await Task.Run(()=>new[]{front.Snapshot(),Snapshot()});
            if(i==0&&verbose)Console.WriteLine("draft={0} header={1} frontTitle={2}",ChatGuard.HasDraft(pair[1]),ChatGuard.TitleNode(pair[1])!=null,ChatGuard.TitleNode(pair[0])!=null);
            if(name=="targetActive"||name=="switchAfterCard"&&trace=="C")head=browser;
            if(name=="stopAfterOpen"&&trace=="CO")stopped=true;
            var pages=guard.Select(pair.ToList(),head,true,name=="hover"?browser:IntPtr.Zero,at);
            if(pages.Any(x=>x.H!=browser)||!LocalHidden()||!front.LocalHidden())throw new Exception("Guard selected a protected surface");
            if(i==0&&pages.Count!=0)throw new Exception("No initial stable-window wait");
            if(name=="switchAfterCheck"&&pages.Count!=0)head=browser;
            if(pages.Count!=0&&(i==1&&name=="frontTitleAfterCheck"||i==2&&name=="frontTitleAfterCard"&&trace=="C")){
                if(await front.Js("changeTopic()")!="true")throw new Exception("Mock foreground conversation change failed");
                changedFrontTitle=true;await Task.Delay(80);
            }
            if(i==1&&pages.Count!=0&&(name=="draftAfterCheck"||name=="titleAfterCheck")){
                if(await Js(name=="draftAfterCheck"?"editBackground()":"changeTopic()")!="true")throw new Exception("Mock field changes failed");
                await Task.Delay(80);
            }
            if(i==2&&name=="draftAfterCard"&&trace=="C"){
                if(await Js("editBackground()")!="true")throw new Exception("Background draft could not be prepared");
                await Task.Delay(80);
            }
            if(await front.Js("edit()")!="true")throw new Exception("Synthetic typing state changed before background work");
            editsChecked++;
            // Keep the isolated foreground DOM changing while native actions are
            // in progress. Every edit first verifies the prior selection and value.
            var started=new TaskCompletionSource<bool>();
            var update=Task.Run(()=>{started.SetResult(true);flow.Frame(pages,at);});
            await started.Task;
            bool intact=await front.Js("edit()")=="true";
            if(!update.IsCompleted)editsDuringFrame++;
            await update;
            if(!intact)throw new Exception("Mock text or selection changed while processing the frame");
            editsChecked++;
            trace=(await Js("trace")).Trim('"');
            if(!LocalHidden()||!front.LocalHidden()||await front.Js("safe() && trace===''")!="true"||await Js("safe()")!="true")throw new Exception("Foreground card, mock draft, caret, or title modified");
            await Task.Delay(95);
            trace=(await Js("trace")).Trim('"');
            if(!flow.Occupied&&i>=4||stopped&&i>=5)break;
        }
        bool ok=trace==sc.Expected&&flow.T.Confirmed==sc.Receipts&&!maySpeak&&flow.T.Visited==0&&
            (stopped||!flow.Occupied)&&await front.Js("safe()&&trace===''&&edits>=10")=="true"&&await Js("safe()")=="true";
        if(sc.Id=="existing")ok&=await Js("!!document.querySelector('.lucky-money-close-icon')")=="true";
        if(sc.Id.StartsWith("frontTitle"))ok&=changedFrontTitle;
        if(sc.Id=="switchAfterCard")ok&=guard.Interrupted;
        else ok&=!guard.Interrupted;
        if(sc.Receipts>0&&!stopped)ok&=await Js("!document.querySelector('.lucky-money-close-icon')")=="true";
        if(sc.Receipts>0&&!stopped)ok&=flow.T.Skipped==0;
        Console.WriteLine("{0} {1} trace={2} expected={3} credits={4} draft_updates={5}",
            ok?"PASS":"FAIL",name,trace==""?"-":trace,sc.Expected==""?"-":sc.Expected,flow.T.Confirmed,await front.Js("edits"));
        flow.End();return ok;
    }
#endif
    async Task RunMock(GuardWebFixture front){
        monitor=new System.Threading.Timer(delegate{
            var h=Win.GetForegroundWindow();
            if(Owns(h)||front.Owns(h))seized=true;
            Interlocked.Increment(ref samples);
        },null,0,10);
        try{
            var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"GuardTestData"),new CoreWebView2EnvironmentOptions("--force-renderer-accessibility --disable-background-networking"));
            await LoadMock(env);
            front.Show();await front.LoadMock(env);
            if(front.browser==browser||front.self==self||!LocalHidden()||!front.LocalHidden())throw new Exception("Distinct hidden windows required.");
#if QA_SHAPE
            await InitCase(front,"normal");
            var back=await Task.Run(()=>Snapshot());
            var top=await Task.Run(()=>front.Snapshot());
            if(!top.Elements.Any(n=>n.Has("ProseMirror")&&!n.Has("is-empty"))||!Rules.Cards(top).Any()||!Rules.Cards(back).Any())throw new Exception("Missing independent controls");
            if(await front.Js("edit()&&edit()&&safe()")!="true")throw new Exception("Synthetic draft unavailable");
            passed=true;Console.WriteLine("PASS two hidden web windows, independent cards, chat UI tree and text selection.");
#else
            passed=true;int ok=0;
            if(Environment.GetCommandLineArgs().Contains("-arrivals")){
                passed=await SweepCase("virtual");
                for(int round=0;passed&&round<6;round++){
                    passed=await ArrivalCase("arrivalOn")&&await ArrivalCase("arrivalDuringMove");
                }
                return;
            }
            if(Environment.GetCommandLineArgs().Contains("-speed")){
                // Compare the two modes in the same WebView. Reverse the
                // order each round, retaining even the slowest responses.
                passed=await SweepCase("virtual");
                string[] order={"arrivalOff","arrivalTop","directOff","directTop"};
                for(int round=0;passed&&round<6;round++){
                    foreach(string name in order){
                        if(!await ArrivalCase(name)){passed=false;break;}
                    }
                    Array.Reverse(order);
                }
                return;
            }
            bool rangeOnly=Environment.GetCommandLineArgs().Contains("-range");foreach(var item in Cases.Where(x=>!rangeOnly&&!Environment.GetCommandLineArgs().Contains("-priority"))){
                bool current=await Exercise(front,item);
                passed&=current;if(current)ok++;
                if(!current&&verbose)break;
            }
            foreach(var item in PriorityCases.Where(x=>!rangeOnly)){
                bool current=await ExerciseMain(item);
                passed&=current;if(current)ok++;
                if(!current&&verbose)break;
            }
            foreach(var name in new[]{"virtual","deep","folder","folderPacket","noFolder","passive","visible","userFolder","pause","unsafe","lateList","folderMotion","slowFolderPacket","disabledAtFolder","delayedFolder","reloadingFolder","takeoverFolder",
                "stallFolder","longStallFolder","lateMainFolder","replacedBackFolder","inputAfterStall","eventStorm"}){
                bool current=await SweepCase(name);
                passed&=current;if(current)ok++;
                if(!current&&verbose)break;
            }
            foreach(var name in new[]{"returnOnce","returnChanged","returnDisabled"}){
                bool current=await FolderReturnCase(name);
                passed&=current;if(current)ok++;
                if(!current&&verbose)break;
            }
            foreach(var name in new[]{"bufferOnly","returnTop","skipFolder"}){
                bool current=await TopCase(name);
                passed&=current;if(current)ok++;
                if(!current&&verbose)break;
            }
            foreach(var name in new[]{"phraseOk","phraseOff","phraseWrong","phraseMismatch","phraseTakeover","phraseToggle","phraseDraft","phraseNoResult","personal"}){
                bool current=await PhraseCase(name);
                passed&=current;if(current)ok++;
                if(!current&&verbose)break;
            }
            foreach(var name in new[]{"arrivalOff","arrivalTop","directOff","directTop","arrivalOn","arrivalDuringMove"}){
                bool current=await ArrivalCase(name);
                passed&=current;if(current)ok++;
                if(!current&&verbose)break;
            }
            Console.WriteLine("Guard WebView2: {0} scenarios passed.",ok);
            Console.WriteLine("Synthetic DOM edits checked={0}; completed during a frame={1}",editsChecked,editsDuringFrame);
#endif
        }finally{
            monitor.Dispose();passed&=!seized;
            Console.WriteLine("OS foreground samples={0}; test windows observed in foreground={1}",samples,seized);
        }
    }
    [STAThread]static int Main(string[] args){
        verbose=args.Contains("-v");
        Win.SetProcessDPIAware();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        using(var front=new GuardWebFixture())
        using(var back=new GuardWebFixture()){
            back.Shown+=async delegate{
                try{await back.RunMock(front);}
                catch(Exception ex){Console.WriteLine("FAIL "+ex);passed=false;}
                finally{front.Close();back.Close();}
            };
            var timer=new System.Windows.Forms.Timer{Interval=180000};
            timer.Tick+=delegate{timer.Stop();passed=false;Console.WriteLine("FAIL test timeout");front.Close();back.Close();};
            timer.Start();Application.Run(back);timer.Dispose();
        }
        return passed?0:1;
    }
}
}

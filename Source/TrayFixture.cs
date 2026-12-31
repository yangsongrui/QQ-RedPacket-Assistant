// Standalone mock. All UI calls target this process's own test window and child WebView.
// No QQ client is opened or scanned. There is no external URL and no payment service.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using System.IO;
using System.Drawing;

namespace QQNative {
internal class TrayFixture:Form {
    static readonly string html=@"<!doctype html><html lang='zh-CN'><head><meta charset='utf-8'>
<meta http-equiv='Content-Security-Policy' content=""default-src 'none';style-src 'unsafe-inline';script-src 'unsafe-inline'"">
<style>*{box-sizing:border-box}body{margin:0;font-family:'Microsoft YaHei';background:white}
#chats{width:212px;height:350px;overflow:hidden;position:absolute;left:10px;top:16px}
.recent-contact-item{height:70px;width:190px}
#panel{position:absolute;left:245px;top:20px;width:300px;height:375px}
.lucky-money__bg{width:180px;height:125px;background:orange}
.lucky-money-close-icon{position:absolute;top:8px;left:230px;width:24px;height:24px}
#pop{position:absolute;top:28px;left:295px;width:260px;height:276px}
#inner{position:absolute;left:10px;top:58px;width:200px;height:165px}
#inner button{display:block;height:52px;width:110px}</style></head>
<body><div class='recent-contact-list' role='group' id='chats'><div id='gap'></div>
<div role='group' class='recent-contact-item' id='row' onclick='enter()'><div>测试群</div><div>12:01</div><span class='no-disturb-icon' role='img' aria-label='静音'> </span><span id='summary'>[QQ红包]</span></div></div>
<div id='panel' class='chat-msg-area' role='group'></div><div id='pop' class='lucky-money' role='group'></div>
<script>
var trace='',scenario='';let by=id=>document.getElementById(id);
function init(t){trace='';scenario=t;by('panel').innerHTML='';by('pop').innerHTML='';
by('gap').style.height=t=='buffered'?'575px':'1px';by('chats').scrollTop=0;
by('row').className='recent-contact-item';by('summary').textContent=t=='plain'?'普通消息':t=='voice'?'[语音红包]':'[QQ红包]';}
function enter(){trace+='R';by('row').className+=' recent-contact-item--selected';
let label=scenario=='word'?'口令红包':'普通红包';
by('panel').innerHTML='<div role=group class=message><div role=group class=""message-container message-container--others wallet-message""><div role=group class=""lucky-money__bg lucky-money__single-lines"" onclick=""card()""><p>'+label+'</p><p>新年快乐</p>'+(scenario=='expired'?'<p>已领完</p>':'')+'</div></div></div>';}
function card(){trace+='C';by('pop').innerHTML='<button class=""lucky-money-close-icon"" onclick=""dismiss()"">×</button><div role=group id=inner><p>测试红包</p>'+(scenario=='risk'?'<p>安全验证</p>':'')+(scenario=='word'?'<p>口令：新年快乐</p><button class=""word-btn"" onclick=""receive()"">发送口令</button>':'<button class=""lucky-money__open-btn"" onclick=""receive()"">开</button>')+'</div>';
if(scenario=='credit'||scenario=='delayed')by('inner').innerHTML='<span>¥</span> <span>0.01</span><p>已存入手机QQ钱包余额</p><button class=detail onclick=""trace+=123"">查看领取详情</button>';
if(scenario=='mobile')by('inner').innerHTML='<p>请在手机QQ上领取</p>';}
function receive(){trace+=scenario=='word'?'W':'O';by('inner').innerHTML='<p>已存入你的QQ钱包</p>';}
function dismiss(){trace+='X';if(scenario=='delayed'&&trace=='RCX')return;by('panel').innerHTML='';by('pop').innerHTML='';}
</script></body></html>";
    delegate bool Child(IntPtr h,IntPtr p);
    [DllImport("user32.dll")]static extern bool EnumChildWindows(IntPtr parent,Child cb,IntPtr p);
    protected override bool ShowWithoutActivation{get{return true;}}
    WebView2 view=new WebView2();
    IntPtr browser;
    static bool passed;
    bool debug;
    TrayFixture(bool showDiagnostics){
        debug=showDiagnostics;
        using(var g=Graphics.FromHwnd(IntPtr.Zero)) ClientSize=new Size((int)(675*g.DpiX/96f),(int)(484*g.DpiY/96f));
        FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;Opacity=0;
        StartPosition=FormStartPosition.Manual;Location=new Point(100,100);
        view.Dock=DockStyle.Fill;Controls.Add(view);
        Shown+=async delegate{
            try{
                var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"MockWebViewData"),new CoreWebView2EnvironmentOptions("--force-renderer-accessibility --disable-background-networking"));
                await view.EnsureCoreWebView2Async(env);
                var ready=new TaskCompletionSource<bool>();
                view.CoreWebView2.NavigationCompleted+=(s,e)=>ready.TrySetResult(e.IsSuccess);
                view.NavigateToString(html);
                if(await Task.WhenAny(ready.Task,Task.Delay(12000))!=ready.Task||!ready.Task.Result)throw new Exception("Mock startup failed");
                await Task.Delay(350);
                var windows=new List<IntPtr>();EnumChildWindows(Handle,(h,p)=>{windows.Add(h);return true;},IntPtr.Zero);
                if(debug)foreach(var h in windows)Console.WriteLine("child {0} {1} owner {2}",h,Win.Class(h),Win.Owner(h));
                var renderer=windows.Single(h=>Win.Class(h)=="Chrome_RenderWidgetHostHWND");
                browser=windows.First(h=>Win.Class(h).StartsWith("Chrome_WidgetWin")&&Win.Owner(h)==Win.Owner(renderer));
                if(!windows.Contains(browser))throw new Exception("Mock is not owned");
                var initial=await Task.Run(()=>Scanner.ReadOne(browser,true));
                if(debug)Dump(initial);
                Hide();
                await Task.Delay(200);
                passed=true;
                foreach(var name in new[]{"credit","delayed","mobile","normal","buffered","observe","risk","word","expired","voice","plain","reopen"}){
                    await view.ExecuteScriptAsync("init('"+name+"')");
                    await Task.Delay(220);
                    var trace=await Task.Run(()=>Run(name));
                    string result=(await view.ExecuteScriptAsync("trace")).Trim('"');
                    string wanted=name=="credit"||name=="mobile"?"RCX":name=="delayed"?"RCXX":name=="normal"||name=="buffered"?"RCOX":name=="word"?"RCWX":name=="expired"?"R":name=="risk"||name=="reopen"?"RC":"";
                    bool ok=wanted==result&&trace;
                    Console.WriteLine("{0} {1} expected={2} actual={3}",ok?"PASS":"FAIL",name,wanted,result);
                    passed&=ok;
                    if(!ok&&debug)break;
                }
            }catch(Exception ex){Console.WriteLine(ex);passed=false;}
            finally{view.Dispose();Close();}
        };
    }
    static void Dump(Surface p){
        if(p==null){Console.WriteLine("No surface");return;}
        Console.WriteLine("page {0} tray={1} rows={2} canUse={3} nodes={4}",p.H,p.Tray,p.Rows.Count(),Win.CanUse(p),p.Elements.Count);
        foreach(var n in p.Elements.Take(34))Console.WriteLine("{0} live={1} click={2} {3} {4} {5}",n.Role,n.Live,n.Clickable,n.Css,n.Text,n.R);
    }
    bool Run(string name){
        var cfg=new Options{Quiet=true,ObserveOnly=name=="observe",Words=true};
        var flow=new Flow(cfg,new DesktopActions(()=>false),s=>{if(debug)Console.WriteLine(s);});
        int browserPid=Win.Owner(browser);
        IntPtr self=(IntPtr)Invoke(new Func<IntPtr>(()=>Handle));
        bool inputSafe=true;
        long now=0;
        for(int i=0;i<10;i++) {
            bool expanded=name=="reopen"&&i==2;
            if(expanded) { Invoke(new Action(()=>Show()));Thread.Sleep(70); }
            if(name=="reopen"&&i==3) { Invoke(new Action(()=>Hide()));Thread.Sleep(70); }
            var page=Scanner.ReadOne(browser,true);
            if(page==null||page.Pid!=browserPid)throw new Exception("Lost mock");
            if(debug&&i<4)Dump(page);
            if(page.Tray==expanded)throw new Exception("Mock visibility mismatch");
            if(Win.GetForegroundWindow()==self||Win.GetForegroundWindow()==browser||Win.IsWindowVisible(browser)!=expanded)inputSafe=false;
            flow.Frame(new List<Surface>{page},now+=275);
            if(Win.GetForegroundWindow()==self||Win.GetForegroundWindow()==browser||Win.IsWindowVisible(browser)!=expanded)inputSafe=false;
            Thread.Sleep(140);
            if(!flow.Occupied&&i>=3)break;
        }
        return inputSafe&&!flow.Occupied&&flow.T.Confirmed==((name=="normal"||name=="buffered"||name=="word"||name=="credit"||name=="delayed")?1:0);
    }
    [STAThread]static int Main(string[] args){
        Win.SetProcessDPIAware();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        using(var win=new TrayFixture(args.Contains("-v")))Application.Run(win);
        return passed?0:1;
    }
}
}

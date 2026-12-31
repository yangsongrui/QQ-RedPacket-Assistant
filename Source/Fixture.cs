// A self-contained synthetic UI tree. Never looks up QQ or accesses any user window.
using System;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Collections.Generic;
using System.Linq;

namespace QQNative {
internal class SampleGroup:StackPanel {
    internal string css;
    internal SampleGroup(string c){css=c;}
    protected override AutomationPeer OnCreateAutomationPeer(){return new BoxPeer(this);}
    class BoxPeer:FrameworkElementAutomationPeer {
        public BoxPeer(SampleGroup o):base(o){}
        protected override string GetClassNameCore(){return ((SampleGroup)Owner).css;}
        protected override bool IsControlElementCore(){return true;}
        protected override bool IsContentElementCore(){return true;}
        protected override AutomationControlType GetAutomationControlTypeCore(){return AutomationControlType.Group;}
    }
}
internal class SampleButton:Button {
    internal string css;
    internal SampleButton(string c,string caption,Action click) {
        css=c;Content=caption;Height=36;
        AutomationProperties.SetName(this,caption);
        Click+=delegate{click();};
    }
    protected override AutomationPeer OnCreateAutomationPeer(){return new TestPeer(this);}
    class TestPeer:ButtonAutomationPeer {
        public TestPeer(SampleButton b):base(b){}
        protected override string GetClassNameCore(){return ((SampleButton)Owner).css;}
    }
}
internal class Fixture {
    static Window ui;
    static SampleGroup root;
    static IntPtr handle;
    static string trace="";
    static string[] scenarios={"普通","口令","验证","免打扰","已结束","只观察","普通文字"};
    static volatile string mode;
    static bool complete=true;
#if WAKE_FIXTURE
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern void NotifyWinEvent(uint type,IntPtr h,int kind,int child);
    static void CheckWake(int pid){
        using(var stop=new ManualResetEvent(false))
        using(var wake=new WindowWake(stop)){
            var page=new Surface(new Node("","", "Window",false)){Pid=pid,H=handle,Snapshot=true};
            wake.Watch(new[]{page});
            if(wake.Listening)throw new Exception("Unverified target");
            page.Permit=new ChatPermit{Target=handle,ProcessId=pid,MainPriority=true};
            wake.Watch(new[]{page});
            if(!SpinWait.SpinUntil(()=>wake.Listening,2000))throw new Exception("Window event subscription");
            Console.WriteLine("PASS verified window subscription");
            var timer=System.Diagnostics.Stopwatch.StartNew();
            NotifyWinEvent(0x800c,handle,-4,0);
            bool stopped=wake.Wait(1200,6);
            if(stopped||timer.ElapsedMilliseconds>=1100)throw new Exception("Mock event did not wake reader");
            Console.WriteLine("PASS event woke reader in "+timer.ElapsedMilliseconds+" ms without any control action");
            wake.Watch(new Surface[0]);
            if(!SpinWait.SpinUntil(()=>!wake.Listening,2000))throw new Exception("Stale subscription");
            stop.Set();
            if(!wake.Wait(1200,10))throw new Exception("Stop did not cancel wait");
            Console.WriteLine("PASS listener detached and stop honored");
        }
    }
#endif
    static void Setup(string label) {
        mode=label;trace="";
        root.Children.Clear();
        root.Children.Add(new SampleButton("icon-item","红包",delegate{trace+="BAD";}));
        if(label=="免打扰"){
            var row=new SampleButton("recent-contact-item","会话",delegate{trace+="R";ShowCard();});
            row.Height=84;
            var group=new SampleGroup("item__content");
            group.Children.Add(new TextBlock{Text="测试群"});
            group.Children.Add(new TextBlock{Text="QQ红包"});
            group.Children.Add(new SampleGroup("no-disturb-icon"){Width=14,Height=14});
            row.Content=group;
            root.Children.Add(row);
        }else ShowCard();
    }
    static void ShowCard(){
        root.Children.Clear();
        var msg=new SampleGroup("message");
        var wallet=new SampleGroup(mode=="普通文字"?"message-container message-container--mix-or-markdown":"message-container message-container--others wallet-message");
        string caption=mode=="口令"?"口令红包 新年快乐":mode=="已结束"?"拼手气红包 已被领完":"拼手气红包 恭喜发财";
        var packet=new SampleButton(mode=="普通文字"?"text-element":"lucky-money__bg lucky-money__single-lines",caption,delegate{trace+="C";Modal(false);});
        wallet.Children.Add(packet);msg.Children.Add(wallet);root.Children.Add(msg);
        root.Children.Add(new SampleButton("icon-item","红包",delegate{trace+="BAD";}));
    }
    static void Modal(bool done){
        ShowCard();
        var popup=new SampleGroup("lucky-money-modal");
        var close=new SampleButton("q-svg-icon q-icon lucky-money-close-icon not-mac","关闭",delegate{trace+="X";root.Children.Remove(popup);}){Width=36,HorizontalAlignment=HorizontalAlignment.Right};
        popup.Children.Add(close);
        if(done){popup.Children.Add(new TextBlock{Text="领取成功，已存入QQ钱包"});}
        else if(mode=="口令") {
            popup.Children.Add(new TextBlock{Text="口令：新年快乐"});
            popup.Children.Add(new SampleButton("word-btn","发送口令",delegate{trace+="W";Modal(true);}));
        } else {
            if(mode=="验证")popup.Children.Add(new TextBlock{Text="请输入支付密码"});
            popup.Children.Add(new SampleButton("open-btn","开",delegate{trace+="O";Modal(true);}));
        }
        popup.Children.Add(new SampleButton("detail","查看领取详情",delegate{trace+="BAD";}));
        root.Children.Add(popup);
    }
    static void Run(){
        try{
            int pid=System.Diagnostics.Process.GetCurrentProcess().Id;
            if(handle==IntPtr.Zero||Win.Owner(handle)!=pid)throw new Exception("Unexpected window");
#if WAKE_FIXTURE
            CheckWake(pid);
#endif
            foreach(string label in scenarios){
                ui.Dispatcher.Invoke(new Action(delegate{Setup(label);}));
                Thread.Sleep(140);
                var events=new List<string>();
                bool dry=label=="只观察";
                var options=new Options{Words=true,ObserveOnly=dry};
                var engine=new Flow(options,new DesktopActions(()=>false),s=>events.Add(s));
                string readout="";
                for(int i=0;i<8;i++){
                    var sheet=Scanner.ReadOne(handle,true);
                    if(sheet==null||sheet.Pid!=pid)throw new Exception("Invalid mock");
                    if(i==0)readout=String.Join(" | ",sheet.Elements.Select(a=>a.Role+"."+a.Css+":"+a.Text+" "+a.Clickable+" "+a.Live+" "+a.Runtime));
                    engine.Frame(new List<Surface>{sheet},i*190);
                    Thread.Sleep(95);
                    if(!engine.Occupied&&i>1)break;
                }
                string expected=label=="普通"?"COX":label=="口令"?"CWX":label=="免打扰"?"RCOX":label=="验证"?"C":"";
                bool ok=trace==expected && engine.T.Confirmed==(expected.EndsWith("X")?1:0);
                Console.WriteLine("{0} {1} -> {2} | {3}",ok?"PASS":"FAIL",label,trace,String.Join(", ",events));
                if(!ok){complete=false;Console.WriteLine(readout);}
            }
        }catch(Exception ex){complete=false;Console.WriteLine(ex);}
        finally{ui.Dispatcher.BeginInvoke(new Action(delegate{ui.Close();}));}
    }
    [STAThread]
    static int Main(){
        var app=new Application();
        root=new SampleGroup("acrylic q-theme-tokens-dark");
        ui=new Window{ShowActivated=false,ShowInTaskbar=false,WindowStyle=WindowStyle.None,Height=470,Width=380,Left=25,Top=30,Content=root,AllowsTransparency=true,Opacity=0,IsHitTestVisible=false};
        ui.Loaded+=delegate{handle=new WindowInteropHelper(ui).Handle;var w=new Thread(Run){IsBackground=true};w.SetApartmentState(ApartmentState.MTA);w.Start();};
        app.Run(ui);return complete?0:1;
    }
}
}

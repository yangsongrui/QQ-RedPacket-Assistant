// Runs only inside the named, disposable desktop created by IsolatedRun.
// Neither public entry point enumerates QQ or addresses a user's existing window.
using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Linq;
using System.Text;
using System.IO;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Windows.Interop;
using System.Drawing;
using System.Windows.Forms.Integration;
using W = System.Windows;
using WC = System.Windows.Controls;

namespace QQNative{
internal class ChatFixture:Form {
 [DllImport("user32.dll")] static extern IntPtr GetThreadDesktop(uint thread);
 [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool GetUserObjectInformation(IntPtr o,int info,StringBuilder buffer,int size,out int need);
 [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint thread,ref GUI info);
 [StructLayout(LayoutKind.Sequential)]struct GUI{
    public int size,flags;public IntPtr active,focus,capture,menu,moving,caret;
    public int left,top,right,bottom;
 }
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr CreateWindowEx(int ex,string cls,string label,int style,int x,int y,int width,int height,IntPtr parent,IntPtr menu,IntPtr instance,IntPtr data);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr SendMessage(IntPtr h,uint message,IntPtr wParam,IntPtr lParam);
 [DllImport("user32.dll")]static extern bool DestroyWindow(IntPtr h);
 static bool Match(string arg){
  StringBuilder name=new StringBuilder(180);int need;
  return arg.StartsWith("ChatFixture_")&&arg.Length==44&&GetUserObjectInformation(GetThreadDesktop(GetCurrentThreadId()),2,name,name.Capacity*2,out need)&&arg==name.ToString();
 }
 static void Log(string s){File.AppendAllText("MockResults.txt",s+Environment.NewLine,Encoding.UTF8);}
 static bool ok;
 readonly uint ui=GetCurrentThreadId();
 GUI Input(){var g=new GUI{size=Marshal.SizeOf(typeof(GUI))};if(!GetGUIThreadInfo(ui,ref g))throw new Exception("Missing GUI state");return g;}
 TextBox editor=new TextBox{Multiline=true,Width=425,Height=100,Text="mock draft"};
 WC.StackPanel body;
 W.Window back;
 IntPtr backH;
 [DllImport("user32.dll")]static extern IntPtr SetParent(IntPtr h,IntPtr parent);
 class Host:Panel{
    readonly Dictionary<IntPtr,SampleButton> native=new Dictionary<IntPtr,SampleButton>();
    internal Host(IntPtr parent){
        Win.RectEdges area;
        if(Win.Owner(parent)!=Process.GetCurrentProcess().Id||!Win.GetWindowRect(parent,out area))throw new Exception("Missing own background window");
        Bounds=new Rectangle(0,0,area.R-area.L,area.B-area.T);
        SetParent(Handle,parent);
        if(Win.GetAncestor(Handle,2)!=parent)throw new Exception("Cannot attach fixture renderer");
    }

    // Expose actual controls via Windows MSAA, in the same positions as the
    // WPF UIA controls. Never call the simulated claim action from the test.
    internal void Sync(IEnumerable<SampleButton> source,bool raw){
        foreach(Control c in Controls.Cast<Control>().ToArray())c.Dispose();
        foreach(var h in native.Keys.ToArray())DestroyWindow(h);
        native.Clear();
        foreach(var b in source){
            var p=b.PointToScreen(new W.Point(0,0));var q=b.PointToScreen(new W.Point(b.ActualWidth,b.ActualHeight));
            var pt=new Point((int)Math.Round(p.X),(int)Math.Round(p.Y));
            if(!Win.ScreenToClient(Handle,ref pt))throw new Exception("Origin mismatch.");
            var r=new Rectangle(pt.X,pt.Y,(int)Math.Round(q.X-p.X),(int)Math.Round(q.Y-p.Y));
            if(raw){
                var h=CreateWindowEx(0,"BUTTON",b.Content.ToString(),0x50000000,r.X,r.Y,r.Width,r.Height,Handle,(IntPtr)(native.Count+1),IntPtr.Zero,IntPtr.Zero);
                if(h==IntPtr.Zero)throw new Exception("Native button missing.");
                native.Add(h,b);
            }else{
                var view=new Button{Text=b.Content.ToString(),AccessibleName=b.Content.ToString(),Bounds=r};
                Controls.Add(view);
                view.Click+=(s,e)=>b.RaiseEvent(new W.RoutedEventArgs(WC.Button.ClickEvent));
                if(view.Handle==IntPtr.Zero)throw new Exception("Managed button missing.");
            }
        }
    }
    protected override void WndProc(ref Message m) {
        SampleButton button;
        if(m.Msg==0x111&&native.TryGetValue(m.LParam,out button)&&(m.WParam.ToInt32()>>16)==0){
            button.RaiseEvent(new W.RoutedEventArgs(WC.Button.ClickEvent));return;
        }
        base.WndProc(ref m);
    }
 }
 Host host;
 volatile string trace="";
 string mode;
 SampleButton packet;
 SampleGroup popup;
 void AddPopup(bool credit){
    if(popup!=null)body.Children.Remove(popup);
    popup=new SampleGroup("lucky-money-modal");
    var close=new SampleButton("q-svg-icon q-icon lucky-money-close-icon not-mac","关闭",delegate{
        trace+="X";
        BeginInvoke(new Action(()=>{body.Children.Remove(popup);back.UpdateLayout();host.Sync(new[]{packet},mode=="nativeChild");}));
    }){Width=36,HorizontalAlignment=W.HorizontalAlignment.Right};
    popup.Children.Add(close);
    var views=new List<SampleButton>{close};
    if(credit){
        popup.Children.Add(new WC.TextBlock{Text="已存入手机QQ钱包余额"});
    } else {
        var open=new SampleButton("lucky-money__open-btn","开",delegate{trace+="O";BeginInvoke(new Action(()=>AddPopup(true)));});
        popup.Children.Add(open);views.Add(open);
    }
    popup.Children.Add(new SampleButton("detail","查看领取详情",()=>trace+="!"));
    body.Children.Add(popup);
    back.UpdateLayout();host.Sync(views,mode=="nativeChild");
 }
 void Setup(){
    popup=null;
    body=new SampleGroup("acrylic");
    body.Children.Add(new SampleButton("chat-header__contact-name",mode=="same"?"前台模拟群":"后台模拟群",()=>trace+="!"));
    var msgs=new SampleGroup("chat-msg-area");
    var msg=new SampleGroup("message");
    var wallet=new SampleGroup("message-container message-container--others wallet-message");
    packet=new SampleButton("lucky-money__bg lucky-money__single-lines","拼手气红包 恭喜发财",delegate{
        trace+="C"; if(mode=="forcedActivation")back.Activate();
        BeginInvoke(new Action(()=>AddPopup(false)));
    });
    wallet.Children.Add(packet);msg.Children.Add(wallet);msgs.Children.Add(msg);body.Children.Add(msgs);
    body.Children.Add(new SampleGroup("chat-func-bar"){Height=32});
    body.Children.Add(new SampleGroup("ProseMirror ExEditor-qq-msg-editor"+(mode=="draft"?"":" is-empty")){Height=60});
    back.Content=body;back.UpdateLayout();host.Sync(new[]{packet},mode=="nativeChild");
 }
 IntPtr frontH;
 Surface Front(){
    var surface=Scanner.ReadOne(frontH,true);
    if(surface==null||ChatGuard.Topic(surface).Length==0||!surface.Chat)throw new Exception("Cannot read the foreground fixture.");
    return surface;
 }
 int samples,edits,losses,lostFocus,deactivated;
 bool measuring,interrupted;
 string draft;
 int caret,selected;
 void CheckInput(){
    if(!measuring)return;
    samples++;
    var g=Input();
    if(g.active!=frontH||g.focus!=editor.Handle||editor.Text!=draft||editor.SelectionStart!=caret||editor.SelectionLength!=selected)losses++;
 }
 void Insert(){
    if(!measuring)return;
    CheckInput();
    if(mode=="typing"&&losses==0&&editor.Focused){
        string item=edits%2==0?"中":"A";
        // Only an in-process WM_CHAR to this test editor. No global keystrokes.
        SendMessage(editor.Handle,0x0102,(IntPtr)item[0],(IntPtr)1);
        draft=draft.Insert(caret,item);caret+=item.Length;edits++;
        CheckInput();
    }
 }
 string details="";
 bool Work(IntPtr renderer){
    var guard=new ChatGuard{MockFront=()=>Input().active,MockRenderer=renderer};
    var cfg=new Options{Quiet=true,Protect=true,Words=true};
    var flow=new Flow(cfg,new DesktopActions(()=>false),s=>details+=" "+s);
    for(int i=0;i<7;i++){
        if((mode=="switch"||mode=="lateSwitch")&&i==2){
            if(mode=="lateSwitch")Thread.Sleep(600);
            Invoke(new Action(()=>{measuring=false;back.Activate();}));
        }
        var shown=Front();var target=Scanner.ReadOne(backH,true);
        if(target==null||target.Pid!=Process.GetCurrentProcess().Id)throw new Exception("Unexpected fixture owner");
        long now=i==0?0:1400+i*190;
        IntPtr active=Input().active;
        var pages=guard.Select(new List<Surface>{shown,target},active,true,mode=="hover"?backH:IntPtr.Zero,now);
        if(pages.Any(p=>p.H==frontH))throw new Exception("Foreground chat was selected!");
        if(i==1&&mode=="race")Invoke(new Action(()=>{measuring=false;back.Activate();}));
        flow.Frame(pages,now);Thread.Sleep(100);
        if(i>=3&&!flow.Occupied)break;
    }
    interrupted=guard.Interrupted;
    if(mode=="forcedActivation"){
        // The control regains foreground here solely by the simulated operator.
        // A fresh copy of the eligible target must still be locked out.
        if(Input().active!=backH||!interrupted)return false;
        Invoke(new Action(()=>{measuring=false;Activate();editor.Focus();}));
        Thread.Sleep(600);
        var recheck=new List<Surface>{Front(),Scanner.ReadOne(backH,true)};
        if(Input().active!=frontH||guard.Select(recheck,frontH,true,IntPtr.Zero,5000).Count!=0||
            guard.Select(recheck,frontH,true,IntPtr.Zero,7000).Count!=0||!guard.Interrupted)return false;
    }
    bool positive=mode=="typing"||mode=="selection";
    return flow.T.Confirmed==(positive?1:0);
 }
 async Task<bool> Scenario(string name){
    mode=name;trace=details="";
    Setup();Activate();editor.Focus();await Task.Delay(90);
    samples=edits=losses=lostFocus=deactivated=0;
    draft="继续聊天 · 光标与选区";caret=4;selected=mode=="typing"?0:3;editor.Text=draft;editor.Select(caret,selected);
    measuring=true;CheckInput();
    IntPtr renderer=host.Handle;
    bool counts=await Task.Run(()=>Work(renderer));
    await Task.Delay(45);CheckInput();measuring=false;
    bool positive=mode=="typing"||mode=="selection";
    bool switched=mode=="switch"||mode=="lateSwitch"||mode=="race";
    bool intact=losses==0&&lostFocus==0&&deactivated==0&&editor.Text==draft&&editor.SelectionStart==caret&&editor.SelectionLength==selected;
    bool active=Input().active==frontH&&Input().focus==editor.Handle;
    string wanted=positive?"COX":mode=="switch"||mode=="lateSwitch"||mode=="forcedActivation"?"C":"";
    bool pass=counts&&samples>0&&trace==wanted&&(mode=="forcedActivation"?lostFocus>0&&deactivated>0&&interrupted:
        intact&&(switched?Input().active==backH:active))&&(mode!="typing"||edits>4);
    if(mode!="forcedActivation"&&mode!="switch"&&interrupted)pass=false;
    string label=mode;
    Log((pass?"PASS ":"FAIL ")+label+" trace="+(trace==""?"-":trace)+" samples="+samples+" edits="+edits+
        " mismatches="+losses+" focusLoss="+lostFocus+" deactivated="+deactivated+" locked="+interrupted);
    if(!pass)Log(details);
    return pass;
 }
 internal async Task Test(){
    Log("Isolated desktop: native WinForms editor; WPF UIA + Windows MSAA; no user windows.");
    frontH=Handle;
    var face=new SampleGroup("container-sidebar");
    face.Children.Add(new SampleButton("chat-header__contact-name","前台模拟群",()=>trace+="!"));
    face.Children.Add(new SampleGroup("chat-msg-area"){Height=32});
    face.Children.Add(new SampleGroup("chat-func-bar"){Height=24});
    face.Children.Add(new SampleGroup("ProseMirror is-empty"){Height=20});
    var embedded=new ElementHost{Width=400,Height=140,Child=face};
    editor.Top=150;Controls.Add(editor);Controls.Add(embedded);
    editor.LostFocus+=delegate{if(measuring)lostFocus++;};
    Deactivate+=delegate{if(measuring)deactivated++;};
    back=new W.Window{ShowActivated=false,ShowInTaskbar=false,WindowStyle=W.WindowStyle.None,Height=520,Width=478,Left=530,Top=40};
    back.Show();backH=new WindowInteropHelper(back).Handle;
    bool passed=true;
    using(host=new Host(backH))
    using(var tick=new System.Windows.Forms.Timer{Interval=25}){
        tick.Tick+=delegate{Insert();};tick.Start();
        foreach(var test in new[]{"typing","selection","switch","lateSwitch","race","draft","same","hover","nativeChild","forcedActivation"})passed&=await Scenario(test);
        tick.Stop();
    }
    back.Close();ok=passed;
 }
 [STAThread]static int Main(string[] args){
  if(args.Length!=1||!Match(args[0]))return 3;
  File.WriteAllText("MockResults.txt","",Encoding.UTF8);
  Win.SetProcessDPIAware();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
  using(var form=new ChatFixture{Location=new Point(10,40),StartPosition=FormStartPosition.Manual,ClientSize=new Size(465,300)}){
   form.Shown+=async delegate{try{await form.Test();}catch(Exception ex){Log("FAIL "+ex.Message+" "+ex.GetType().Name+" "+ex.StackTrace);}finally{form.Close();}};
   var done=new System.Windows.Forms.Timer{Interval=82000};done.Tick+=delegate{Log("FAIL timeout");form.Close();};done.Start();Application.Run(form);done.Dispose();
  }
  return ok?0:1;
 }
}
}

using System;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace QQNative {
// Only numeric counts, the validated build and generic diagnostic messages
// reach the UI. The scanner's snapshot cannot invoke UI Automation controls.
internal sealed class CompatibilityReport {
    internal int Release,Dpi,Rows,Clickable,Muted,Main,Tray,Minimized,Faults;
    internal string Architecture="",Build="",Issue="";
    internal bool Detected;
    [StructLayout(LayoutKind.Sequential)]
    struct NativeSystem {
        public ushort Architecture,Reserved;
        public uint PageSize;
        public IntPtr LowestAddress,HighestAddress,ProcessorMask;
        public uint ProcessorCount,ProcessorType,Granularity;
        public ushort Level,Revision;
    }
    [DllImport("kernel32.dll")] static extern void GetNativeSystemInfo(out NativeSystem system);
    static string ArchitectureName(){
        NativeSystem system;GetNativeSystemInfo(out system);
        switch(system.Architecture){
            case 0:return "x86";case 5:return "ARM";case 9:return "x64";case 12:return "ARM64";
            default:return Environment.Is64BitOperatingSystem?"64 位":"32 位";
        }
    }
    static int Framework(){
        int best=0;
        foreach(var view in new[]{RegistryView.Registry32,RegistryView.Registry64}){
            if(view==RegistryView.Registry64&&!Environment.Is64BitOperatingSystem)continue;
            try{
                using(var hive=RegistryKey.OpenBaseKey(RegistryHive.LocalMachine,view))
                using(var key=hive.OpenSubKey(@"SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full",false)){
                    if(key!=null)best=Math.Max(best,Convert.ToInt32(key.GetValue("Release")));
                }
            }catch(Exception){/* A restricted registry view is not proof of absence. */}
        }
        return best;
    }
    internal static CompatibilityReport Read(int dpi){
        var r=new CompatibilityReport{Dpi=dpi,Architecture=ArchitectureName(),Release=Framework()};
        try{
            var scanner=new Scanner(true,true,true);
            var windows=scanner.Read();
            r.Issue=scanner.DiscoveryIssue??"";
            r.Detected=scanner.Pids.Count>0;
            if(r.Detected)r.Build=scanner.Build;
            r.Minimized=scanner.Hidden;r.Faults=scanner.Faults;
            foreach(var p in windows){
                if(!p.Snapshot||!p.Recent||!p.Elements.Any(x=>x.Has("recent-contact-list")))continue;
                if(p.Tray)r.Tray++;else r.Main++;
                foreach(var row in p.Rows){
                    r.Rows++;if(row.Clickable)r.Clickable++;
                    if(row.All().Any(x=>x.Has("no-disturb-icon")))r.Muted++;
                }
            }
        }catch(Exception){r.Issue="本次无法读取 QQ 窗口。请检查 QQ 是否已登录，并确保两者以相同权限运行。";}
        return r;
    }
    internal bool Ready { get {return Issue.Length==0&&Release>=528040&&Detected&&Rows>0&&Clickable>0&&Faults==0;} }
    internal string Advice{
        get{
            if(Issue.Length!=0)return Issue;
            if(Release==0)return "无法读取 .NET Framework 的 Release 值。请核对系统组件后重试。";
            if(Release<528040)return "请安装 .NET Framework 4.8 或更新版本，再运行助手。";
            if(!Detected)return "未识别到支持的 QQNT。请启动原生 Windows 版 QQ 并登录，再点「重新检查」。";
            if(Faults>0)return "有 QQ 窗口未能读取。请等消息列表加载完成，确认助手与 QQ 以相同权限运行后重试。";
            if(Rows==0&&Minimized>0)return "发现最小化窗口。请展开 QQ 主窗口，切到消息列表，再点「重新检查」。";
            if(Rows==0)return "暂时没有可读的会话。请展开 QQ 主窗口，打开消息列表，待会话加载后重新检查。";
            if(Clickable==0)return "可以读取会话，但没有发现支持调用的会话控件。建议先使用「只观察」，核对 QQ 版本。";
            if(Tray>0)return "托盘中的消息列表可以读取。建议先用「只观察」，确认预览变化计数会更新。";
            return "当前可以读取消息列表。若要检查托盘模式，请将 QQ 收进系统托盘后再点「重新检查」。";
        }
    }
    internal string SystemLine{
        get{
            var version=Environment.OSVersion.Version;
            string windows=version.Major==10?(version.Build>=22000?"Windows 11":"Windows 10"):"Windows "+version.Major+"."+version.Minor;
            return windows+"  "+Architecture+"    ·    版本号 "+version.Build+"    ·    助手进程 "+(Environment.Is64BitProcess?"64":"32")+" 位";
        }
    }
    internal string RuntimeLine{
        get{return Release==0?"未读取到 Release 值":(Release>=528040?"已满足 4.8 要求":"低于 4.8 要求")+"    ·    Release "+Release;}
    }
    internal string WindowLine{
        get{
            if(Main+Tray==0)return Minimized>0?"检测到最小化窗口，未读取到主消息列表":"未读取到 QQ 主消息列表";
            return "展开的主窗口 "+Main+" 个    ·    托盘主窗口 "+Tray+" 个";
        }
    }
}
internal sealed class CompatibilityDialog:Form {
    static readonly Color ink=Color.FromArgb(31,39,50),blue=Color.FromArgb(29,72,125),green=Color.FromArgb(0,108,87),warning=Color.FromArgb(162,65,24);
    static int checking;
    readonly Panel report=new Panel{AutoScroll=true},body=new Panel();
    readonly Button refresh=new Button(),close=new Button();
    readonly System.Windows.Forms.Timer timeout=new System.Windows.Forms.Timer{Interval=9000};
    readonly Font heading;
    internal CompatibilityDialog(){
        SuspendLayout();
        Text="兼容检查  ·  红包助手";StartPosition=FormStartPosition.CenterParent;
        Font=new Font("Microsoft YaHei UI",10F);heading=new Font(Font,FontStyle.Bold);
        AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
        ClientSize=new Size(586,514);MinimumSize=new Size(360,245);
        BackColor=Color.White;ForeColor=ink;Padding=new Padding(22,18,22,14);
        ShowInTaskbar=false;MinimizeBox=false;
        var layout=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=2,ColumnCount=1,Margin=Padding.Empty};
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        report.Dock=DockStyle.Fill;report.BackColor=BackColor;
        report.Controls.Add(body);report.SizeChanged+=delegate{
            if(IsHandleCreated&&!Disposing&&!IsDisposed)
                BeginInvoke(new Action(delegate{if(!IsDisposed&&!Disposing)Reflow();}));
        };
        report.AccessibleName="本机兼容检查结果";report.Margin=Padding.Empty;
        var actions=new FlowLayoutPanel{AutoSize=true,Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft,Margin=new Padding(0,8,0,0)};
        StyleButton(close,"关闭",Color.FromArgb(227,235,244),blue);
        StyleButton(refresh,"重新检查",blue,Color.White);
        actions.Controls.Add(close);actions.Controls.Add(refresh);
        layout.Controls.Add(report,0,0);layout.Controls.Add(actions,0,1);Controls.Add(layout);
        CancelButton=close;close.Click+=delegate{Close();};refresh.Click+=delegate{StartCheck();};
        timeout.Tick+=delegate{timeout.Stop();ShowMessage("QQ 响应较慢，检查仍在进行中。可以先关闭此窗口。",warning);};
        Load+=delegate{
            Rectangle work=Screen.FromControl(Owner??this).WorkingArea;
            int width=Math.Max(1,work.Width-12),height=Math.Max(1,work.Height-12);
            MinimumSize=new Size(Math.Min(MinimumSize.Width,width),Math.Min(MinimumSize.Height,height));
            Size=new Size(Math.Min(Width,width),Math.Min(Height,height));
            var owner=Owner==null?work:Owner.Bounds;
            Location=new Point(Math.Max(work.Left,Math.Min(work.Right-Width,owner.Left+(owner.Width-Width)/2)),
                               Math.Max(work.Top,Math.Min(work.Bottom-Height,owner.Top+(owner.Height-Height)/2)));
        };
        Shown+=delegate{StartCheck();};
        ResumeLayout(true);
    }
    static void StyleButton(Button b,string text,Color back,Color fore){
        b.Text=text;b.Size=new Size(114,37);b.BackColor=back;b.ForeColor=fore;
        b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;b.Margin=new Padding(10,0,0,0);b.Cursor=Cursors.Hand;
    }
    void Line(string s,bool bold,Color color){
        body.Controls.Add(new Label{Text=s.Trim(),UseMnemonic=false,ForeColor=color,
            Font=bold?heading:Font,Margin=new Padding(0,0,0,s.EndsWith("\n")?Font.Height:3)});
    }
    void Reflow(){
        if(report.Width<=0||body.IsDisposed)return;
        int width=Math.Max(1,report.Width-SystemInformation.VerticalScrollBarWidth-4),top=0;
        body.SuspendLayout();
        foreach(Label label in body.Controls){
            int height=label.GetPreferredSize(new Size(width,0)).Height+3;
            label.SetBounds(0,top,width,height);top+=height+label.Margin.Bottom;
        }
        body.Size=new Size(width,top);body.ResumeLayout();
        report.AutoScrollMinSize=new Size(0,top);
        report.PerformLayout();
    }
    void ClearLines(){
        while(body.Controls.Count>0)body.Controls[0].Dispose();
        report.AutoScrollPosition=Point.Empty;
    }
    void BackToTop(){Reflow();report.AutoScrollPosition=Point.Empty;}
    void ShowMessage(string text,Color color){
        ClearLines();Line(text,true,color);Line("检查只读取本机状态，不会点击 QQ 或更改助手的运行模式。",false,ink);BackToTop();
    }
    void Render(CompatibilityReport r){
        ClearLines();
        Line(r.Ready?"已读取 QQ 消息列表":"请核对运行环境",true,r.Ready?green:warning);
        Line(r.Advice+"\n",false,ink);
        Line("Windows 与显示缩放",true,blue);
        Line(r.SystemLine,false,ink);
        Line("助手窗口 "+r.Dpi+" DPI    ·    缩放 "+Math.Round(r.Dpi*100.0/96)+"%\n",false,ink);
        Line(".NET Framework",true,blue);Line(r.RuntimeLine+"\n",false,ink);
        Line(r.Detected?"QQNT  "+r.Build:"QQNT  未识别",true,blue);
        Line(r.WindowLine,false,ink);
        Line("已加载 "+r.Rows+" 条会话    ·    支持调用 "+r.Clickable+" 条    ·    免打扰标记 "+r.Muted+" 条\n",false,ink);
        Line("检查只读取本机状态，不记录聊天内容。会话数仅代表当前加载的列表。未实际点击或测试领取。",false,Color.FromArgb(82,94,109));
        BackToTop();
    }
    void StartCheck(){
        if(Interlocked.CompareExchange(ref checking,1,0)!=0){
            ShowMessage("上一次检查还在进行。请稍后重新检查。",blue);return;
        }
        int dpi;using(var g=CreateGraphics())dpi=(int)Math.Round(g.DpiX);
        refresh.Enabled=false;ShowMessage("正在检查本机环境和 QQ 窗口……",blue);timeout.Start();
        var worker=new Thread(delegate(){
            CompatibilityReport result;
            try{result=CompatibilityReport.Read(dpi);}
            catch(Exception){result=null;}
            finally{Interlocked.Exchange(ref checking,0);}
            try{
                if(!IsDisposed&&IsHandleCreated)BeginInvoke(new Action(delegate{
                    if(IsDisposed||Disposing)return;
                    timeout.Stop();refresh.Enabled=true;
                    if(result==null)ShowMessage("本次检查未完成，请稍后重新检查。",warning);else Render(result);
                }));
            }catch(InvalidOperationException){/* The user closed the window during the check. */}
        }){IsBackground=true,Name="Local compatibility check"};
        worker.SetApartmentState(ApartmentState.MTA);worker.Start();
    }
    protected override void Dispose(bool disposing){
        if(disposing){timeout.Dispose();heading.Dispose();}
        base.Dispose(disposing);
    }
}
}

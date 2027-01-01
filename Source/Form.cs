using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("红包助手 · 原生电脑版 QQ")]
[assembly: System.Reflection.AssemblyProduct("QQNative · 本地窗口助手（非官方）")]
[assembly: System.Reflection.AssemblyDescription("仅操作原生 QQ 窗口中的红包控件，默认停止。")]
[assembly: System.Reflection.AssemblyVersion("1.5.3.0")]

namespace QQNative {
internal class Dashboard:Form {
    static readonly Color Paper=Color.FromArgb(247,247,245), Ink=Color.FromArgb(31,39,50),
       Gray=Color.FromArgb(82,94,109), Green=Color.FromArgb(0,108,87), Red=Color.FromArgb(190,53,40),
       Blue=Color.FromArgb(29,72,125), Ice=Color.FromArgb(227,235,244), Clay=Color.FromArgb(253,234,226);
    readonly Button start=new Button(),observe=new Button(),stop=new Button(),dismissReceipt=new Button();
    readonly Button returnToList=new Button();
    readonly Label folderHint=new Label();
    readonly Stopwatch manualDelay=new Stopwatch();
    string receiptKey,folderKey,usedFolderKey;
    readonly CheckBox follow=new CheckBox(),words=new CheckBox(),play=new CheckBox(),skipFirst=new CheckBox(),quiet=new CheckBox(),protect=new CheckBox(),priority=new CheckBox();
    readonly NotifyIcon tray=new NotifyIcon();
    readonly ContextMenuStrip trayMenu=new ContextMenuStrip();
    readonly ToolStripMenuItem trayStop=new ToolStripMenuItem("停止本次运行");
    readonly Label modeHint=new Label(),inputHint=new Label();
    readonly ComboBox inputMode=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,AccessibleName="抢包优先切群策略"};
    readonly Label stats=new Label(),reasons=new Label(),hot=new Label();
    readonly ToolTip tips=new ToolTip{ShowAlways=true,AutoPopDelay=16000};
    bool settingsPending,saveWarning;
    readonly CheckBox topOnly=new CheckBox(),wide=new CheckBox(),always=new CheckBox(),nested=new CheckBox();
    bool adjustingRange;
    readonly CheckBox inlineWords=new CheckBox();
    readonly Label rangeHint=new Label();
    bool observeRun;
    readonly Label lamp=new Label(), status=new Label(),hotkey=new Label(),details=new Label(),version=new Label();
    readonly ListBox history=new ListBox();
    readonly Panel viewport=new Panel{Dock=DockStyle.Fill,AutoScroll=true};
    readonly Panel page=new Panel();
    CompatibilityDialog compatibility;
    readonly Label[] figures=new Label[5];
    readonly Queue<string> local=new Queue<string>();
    Observer observer;
    bool closing,registered,startHidden;
    internal Dashboard(bool startInTray=false){
        SuspendLayout();
        startHidden=startInTray;
        Text="红包助手 1.5.3  ·  原生电脑版 QQ";
        StartPosition=FormStartPosition.CenterScreen;BackColor=Paper;ForeColor=Ink;
        Font=new Font("Microsoft YaHei UI",10f);
        AutoScaleMode=AutoScaleMode.None;
        ClientSize=new Size(760,808);MinimumSize=new Size(440,320);
        Controls.Add(viewport);page.Size=ClientSize;viewport.Controls.Add(page);
        Load+=delegate{
            // Keep the designed size after DPI scaling. A small display gets a
            // scrollable viewport instead of overlapping controls or clipped logs.
            var design=page.Size;
            var work=Screen.FromHandle(Handle).WorkingArea;
            var max=new Size(Math.Max(1,work.Width-12),Math.Max(1,work.Height-12));
            MinimumSize=new Size(Math.Min(MinimumSize.Width,max.Width),Math.Min(MinimumSize.Height,max.Height));
            history.ItemHeight=Math.Max(history.ItemHeight,history.Font.Height+8);
            viewport.AutoScrollMinSize=design;
            Action fit=delegate{
                var client=viewport.ClientSize;
                page.Size=new Size(Math.Max(design.Width,client.Width),Math.Max(design.Height,client.Height));
            };
            viewport.ClientSizeChanged+=delegate{fit();};
            if(WindowState==FormWindowState.Normal){
                int width=Width+(Height>max.Height?SystemInformation.VerticalScrollBarWidth:0);
                Size=new Size(Math.Min(width,max.Width),Math.Min(Height,max.Height));
                Location=new Point(work.Left+(work.Width-Width)/2,work.Top+(work.Height-Height)/2);
            }
            fit();
        };
        try{Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);}catch{}
        var stripe=new Panel{BackColor=Red};stripe.SetBounds(26,24,6,31);page.Controls.Add(stripe);
        Caption(this,"红包助手",42,12,151,52,19,Ink,true);
        Caption(this,"电脑版 QQ  ·  非官方",192,19,181,39,10,Gray,false);
        var check=new Button();
        MakeButton(check,"兼容检查",382,20,104,35,Ice,Blue);check.Anchor=AnchorStyles.Right|AnchorStyles.Top;
        check.Click+=delegate{
            if(compatibility!=null&&!compatibility.IsDisposed){compatibility.Activate();return;}
            compatibility=new CompatibilityDialog();
            compatibility.Show(this);
        };
        var tuck=new Button();
        MakeButton(tuck,"收起助手",496,20,104,35,Ice,Blue);tuck.Anchor=AnchorStyles.Right|AnchorStyles.Top;
        tuck.Click+=delegate{Tuck();};
        tray.Icon=Icon??SystemIcons.Application;
        tray.Text="红包助手 · 已停止";
        trayMenu.Items.Add("显示窗口",null,delegate{Reveal();});
        trayMenu.Items.Add(trayStop);trayStop.Click+=delegate{Halt();};
        trayMenu.Items.Add(new ToolStripSeparator());
        trayMenu.Items.Add("退出助手",null,delegate{Close();});
        tray.ContextMenuStrip=trayMenu;
        tray.DoubleClick+=delegate{Reveal();};
        Resize+=delegate{if(WindowState==FormWindowState.Minimized&&!closing)Tuck();};
        Set(lamp,this,613,20,120,35,10,true);lamp.Anchor=AnchorStyles.Right|AnchorStyles.Top;
        lamp.TextAlign=ContentAlignment.MiddleCenter;lamp.BackColor=Ice;lamp.ForeColor=Blue;lamp.Text="未启动";
        var top=new Panel{BackColor=Color.White};
        top.SetBounds(26,72,708,107);top.Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right;page.Controls.Add(top);
        string[] names={"识别卡片","打开会话","尝试领取","到账提示","跳过或中止"};
        for(int i=0;i<names.Length;i++){
            int x=18+139*i;
            Caption(top,names[i],x,4,124,40,10,Gray,false);
            figures[i]=Caption(top,"0",x,37,121,60,22,i==3?Green:Ink,true);
            if(i>0){var b=new Panel{BackColor=Color.FromArgb(232,235,238)};b.SetBounds(x-15,19,1,70);top.Controls.Add(b);}
        }
        var measures=new Panel{BackColor=Ice};
        measures.SetBounds(26,179,708,60);
        measures.Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right;page.Controls.Add(measures);
        Set(stats,measures,15,1,552,30,10,true);stats.ForeColor=Blue;
        Set(hot,measures,570,1,122,30,9,true);hot.ForeColor=Blue;
        hot.Anchor=AnchorStyles.Right|AnchorStyles.Top;hot.TextAlign=ContentAlignment.MiddleRight;
        Set(reasons,measures,15,29,678,29,9,false);reasons.ForeColor=Gray;
        stats.Anchor=reasons.Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right;
        ShowMeasures(new Totals());
        Set(status,this,25,242,710,30,10,true);
        status.Text="等待启动   ·   QQ 收进托盘后可静默检查";
        Set(details,this,25,271,710,29,9,false);details.ForeColor=Gray;
        details.Text="可保留免打扰。开启聊天保护和抢包优先后可设置列表巡检。";
        status.Anchor=details.Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right;
        Choice(quiet,"托盘静默模式",26,305,true);
        Choice(protect,"聊天保护（允许后台独立窗口）",374,305,false);
        Choice(follow,"自动打开出现红包预览的会话",26,341,true);
        Choice(skipFirst,"忽略启动时已加载的卡片和预览",374,341,false);
        Choice(words,"允许发送红包指定的文字口令",26,377,false);
        Choice(play,"尝试画图和接龙（可能发消息）",374,377,false);
        Choice(inlineWords,"仅在托盘用聊天框发送口令",374,377,false);
        inlineWords.AccessibleDescription="允许 QQ 原生口令提示填入原本为空的聊天框。仅在托盘中逐字核对后点一次发送，不模拟回车。";
        tips.SetToolTip(inlineWords,inlineWords.AccessibleDescription);
        words.CheckedChanged+=delegate{DescribeWords(observer!=null);};
        Choice(priority,"抢包优先（允许主窗口切群）",26,412,false);
        Set(modeHint,this,374,412,360,34,9,false);modeHint.ForeColor=Gray;
        inputMode.Items.AddRange(new object[]{"始终优先切群","操作时暂缓","QQ 前台暂缓"});
        inputMode.SetBounds(374,416,160,30);inputMode.SelectedIndex=1;page.Controls.Add(inputMode);
        Set(inputHint,this,543,412,191,34,9,false);
        inputMode.SelectedIndexChanged+=delegate{DescribeInput(false);DescribeSweep(false);};
        protect.CheckedChanged+=delegate{DescribeMode();};
        priority.CheckedChanged+=delegate{DescribeMode();};
        follow.CheckedChanged+=delegate{DescribeMode();};
        quiet.CheckedChanged+=delegate{
            play.Enabled=!quiet.Checked&&observer==null;
            protect.Enabled=quiet.Checked&&observer==null;
            if(!quiet.Checked)protect.Checked=false;
            if(quiet.Checked)play.Checked=false;
            DescribeMode();
        };
        var sweepBox=new Panel{BackColor=Color.FromArgb(232,241,238)};
        sweepBox.SetBounds(26,452,708,66);sweepBox.Anchor=AnchorStyles.Left|AnchorStyles.Right|AnchorStyles.Top;page.Controls.Add(sweepBox);
        topOnly.Text="只守顶部";wide.Text="全列表巡检";always.Text="允许前台巡检";nested.Text="巡检群助手";
        topOnly.SetBounds(14,2,141,33);wide.SetBounds(162,2,166,33);
        always.SetBounds(338,2,186,33);nested.SetBounds(534,2,162,33);
        wide.Checked=true;
        foreach(var b in new[]{topOnly,wide,always,nested}){
            b.Cursor=Cursors.Hand;sweepBox.Controls.Add(b);
            b.CheckedChanged+=delegate(object sender,EventArgs e){
                if(adjustingRange)return;
                adjustingRange=true;
                try{
                    if(sender==topOnly&&topOnly.Checked)wide.Checked=always.Checked=nested.Checked=false;
                    if(sender==wide&&wide.Checked)topOnly.Checked=false;
                }finally{adjustingRange=false;}
                DescribeSweep(true);
            };
        }
        Set(rangeHint,sweepBox,13,32,684,31,9,false);rangeHint.ForeColor=Green;
        // Keep the two manual actions in separate, fixed positions. A new
        // receipt must never put another button under the user's pointer.
        Set(folderHint,sweepBox,13,33,543,31,9,true);folderHint.ForeColor=Green;
        folderHint.Text="托盘中的 QQ 停在群助手。点击右侧按钮可恢复主列表巡检。";
        MakeButton(returnToList,"返回主列表",567,36,126,27,Green,Color.White,sweepBox);
        returnToList.Anchor=AnchorStyles.Top|AnchorStyles.Right;
        returnToList.AccessibleDescription="仅在托盘中的 QQ 群助手里返回主列表，不发送消息。";
        tips.SetToolTip(returnToList,returnToList.AccessibleDescription);
        string pressedFolder=null;
        returnToList.MouseDown+=delegate{pressedFolder=folderKey;};
        returnToList.Click+=delegate(object sender,EventArgs e){
            if(!CanReturn||folderKey==null||folderKey==usedFolderKey||
                (e is MouseEventArgs&&pressedFolder!=folderKey))return;
            usedFolderKey=folderKey;
            manualDelay.Restart();SetManualActions(null,null);
            observer.RequestFolderReturn(usedFolderKey);
            Append("已请求返回主列表，等待核对 QQ 托盘中的群助手。");
        };
        MakeButton(start,"开始自动抢",26,532,162,46,Red,Color.White);
        MakeButton(observe,"只观察",200,532,121,46,Ice,Blue);
        MakeButton(stop,"停止",333,532,111,46,Color.FromArgb(229,230,230),Ink);
        Set(hotkey,this,451,533,279,44,9,false);hotkey.ForeColor=Gray;hotkey.TextAlign=ContentAlignment.MiddleRight;
        hotkey.Anchor=AnchorStyles.Top|AnchorStyles.Right;
        hotkey.Text="启动后可按 Ctrl + Alt + F8 停止";
        MakeButton(dismissReceipt,"收起已到账弹窗并继续",456,532,278,46,Ice,Blue);
        dismissReceipt.Anchor=AnchorStyles.Top|AnchorStyles.Right;
        string pressedReceipt=null;
        dismissReceipt.MouseDown+=delegate{pressedReceipt=receiptKey;};
        dismissReceipt.Click+=delegate(object sender,EventArgs e){
            if(!CanRequest||receiptKey==null||(e is MouseEventArgs&&pressedReceipt!=receiptKey))return;
            string key=receiptKey;
            manualDelay.Restart();SetManualActions(null,null);
            observer.RequestReceiptDismissal(key);
        };
        Caption(this,"本次记录",25,586,128,37,11,Ink,true);
        Set(version,this,167,587,567,35,9,false);
        version.TextAlign=ContentAlignment.MiddleRight;version.ForeColor=Gray;
        version.Anchor=AnchorStyles.Top|AnchorStyles.Right;
        version.Text="选项保存在本机，运行记录仅在内存中";
        history.SetBounds(26,625,708,139);history.Anchor=AnchorStyles.Left|AnchorStyles.Right|AnchorStyles.Top|AnchorStyles.Bottom;
        history.BackColor=Color.White;history.ForeColor=Ink;history.BorderStyle=BorderStyle.None;
        history.IntegralHeight=false;history.DrawMode=DrawMode.OwnerDrawFixed;history.ItemHeight=26;
        history.DrawItem+=PaintLog;page.Controls.Add(history);
        history.MouseMove+=delegate(object sender,MouseEventArgs e){
            int i=history.IndexFromPoint(e.Location);
            string row=i<0?"":history.Items[i].ToString();
            if(tips.GetToolTip(history)!=row)tips.SetToolTip(history,row);
        };
        var hint=Caption(this,"第三方自动化有账号受限风险。最小化可收进托盘，右键图标可停止，关闭窗口即退出。",26,766,710,37,9,Gray,false);
        hint.Anchor=AnchorStyles.Left|AnchorStyles.Bottom|AnchorStyles.Right;
        start.Click+=delegate {
            string prompt=(priority.Checked?"抢包优先 · "+inputMode.Text+"。"+InputNotice()+"切换会话可能造成消息发错群。发送前请核对群名。助手不模拟回车。":
                protect.Checked?"聊天保护会跳过前台和已展开的主窗口，只尝试操作后台独立聊天窗口及托盘主窗口。QQ 自身可能弹窗或改变焦点。":
                quiet.Checked?"只在 QQ 收进托盘时尝试领取。展开 QQ 会暂停。":"将尝试领取已展开的 QQ 窗口中的红包，可能切换焦点。")+"\r\n第三方自动化可能导致账号功能受限。";
            if(follow.Checked)prompt+="\r\n\r\n已启用会话切换，可能改变当前对话并标为已读。";
            if(priority.Checked&&topOnly.Checked)prompt+="\r\n\r\n只守主列表首屏，不向下翻、不进群助手。QQ 在后台或托盘时可回顶。未上浮到首屏的会话可能漏掉。";
            if(priority.Checked&&wide.Checked)prompt+="\r\n\r\n"+(always.Checked&&inputMode.SelectedIndex!=2?"全列表巡检会翻动前台、后台和托盘的 QQ 会话列表，暂缓切群时也会暂停翻页。":"全列表巡检会在 QQ 后台或收进托盘时翻动会话列表。")+
                (nested.Checked?"巡检群助手可能清除未读角标或改变当前聊天。":"");
            if(words.Checked||play.Checked)prompt+="\r\n\r\n已启用"+(words.Checked?"文字口令":"")+(words.Checked&&play.Checked?"和":"")+(play.Checked?"画图、接龙":"")+"。可能以你的身份向其他人发送内容，题目由发红包的人指定。";
            else prompt+="\r\n\r\n文字口令、画图和接龙均已关闭，助手会跳过这些需要发消息的红包。";
            if(inlineWords.Checked)prompt+="\r\n\r\n已单独允许托盘口令发送。仅 QQ 在托盘中且原聊天框为空时，可用 QQ 的提示填入口令，核对同一会话和原文后点击一次聊天发送按钮。中断后可能留下未发草稿。";
            prompt+="\r\n\r\n是否按以上设置启动？";
            if(MessageBox.Show(this,prompt,"启动自动领取",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes)Begin(false);
        };
        observe.Click+=delegate {Begin(true);};
        stop.Click+=delegate {Halt();};
        FormClosing+=delegate {closing=true;if(observer!=null)observer.Stop();Unregister();SavePending();};
        FormClosed+=delegate {tray.Visible=false;tray.Dispose();trayMenu.Dispose();tips.Dispose();};
        RestoreOptions();
        Switch(false,false);DescribeMode();
        Append("只观察模式不会点击控件或切换会话。开启自动抢前请核对选项。");
        // Keep a single set of logical bounds. WinForms can scale individual
        // anchored controls more than once during the first DPI layout.
        float factor;
        using(var g=Graphics.FromHwnd(IntPtr.Zero))factor=g.DpiX/96f;
        if(factor!=1f){
            var logical=page.Controls.Cast<Control>().SelectMany(c=>new[]{c}.Concat(c.Controls.Cast<Control>()))
                            .Select(c=>new{Control=c,Rect=c.Bounds}).ToList();
            ClientSize=page.Size=new Size((int)Math.Round(760*factor),(int)Math.Round(808*factor));
            foreach(var item in logical){
                var r=item.Rect;
                item.Control.Bounds=Rectangle.Round(new RectangleF(r.X*factor,r.Y*factor,r.Width*factor,r.Height*factor));
            }
        }
        ResumeLayout(true);
    }
    void RestoreOptions(){
        bool invalid;
        var loaded=LocalSettings.Load(LocalSettings.DefaultPath,out invalid);
        quiet.Checked=loaded.Quiet;protect.Checked=loaded.Protect;follow.Checked=loaded.Follow;
        skipFirst.Checked=loaded.SkipFirst;words.Checked=loaded.Words;play.Checked=loaded.Play;
        priority.Checked=loaded.Priority;wide.Checked=loaded.Wide;always.Checked=loaded.Always;
        nested.Checked=loaded.Nested;topOnly.Checked=loaded.TopOnly;inlineWords.Checked=loaded.InlineWords;inputMode.SelectedIndex=loaded.InputMode;
        if(invalid)Append("本机选项文件不可用或已损坏，已恢复默认选项。更改选项后会重新保存。");
        // Attach only after loading, including live range switches.
        foreach(var b in new[]{quiet,protect,follow,skipFirst,words,play,priority,wide,always,nested,topOnly,inlineWords})
            b.CheckedChanged+=QueueSave;
        inputMode.SelectedIndexChanged+=QueueSave;
    }
    void QueueSave(object sender,EventArgs e){
        if(closing||settingsPending)return;
        settingsPending=true;
        // A single click can reset several dependent choices. Persist their
        // final state on the next UI turn, or immediately on close.
        if(IsHandleCreated)BeginInvoke(new Action(SavePending));
        else SavePending();
    }
    void SavePending(){
        if(!settingsPending)return;
        settingsPending=false;
        var current=new LocalSettings{Quiet=quiet.Checked,Protect=protect.Checked,Follow=follow.Checked,
            SkipFirst=skipFirst.Checked,Words=words.Checked,Play=play.Checked,Priority=priority.Checked,
            Wide=wide.Checked,Always=always.Checked,Nested=nested.Checked,TopOnly=topOnly.Checked,
            InlineWords=inlineWords.Checked,InputMode=inputMode.SelectedIndex};
        bool ok=current.Save(LocalSettings.DefaultPath);
        if(!closing&&!ok&&!saveWarning)Append("无法保存选项。请检查本机应用数据目录的写入权限。");
        if(!closing&&ok&&saveWarning)Append("本机选项已重新保存。");
        saveWarning=!ok;
    }
    string InputNotice(){
        switch(inputMode.SelectedIndex){
            case 0:return "即使正在 QQ 打字也允许主窗口切换会话。";
            case 2:return "QQ 在前台时暂缓主窗口切群，转到后台后补查。";
            default:return "在 QQ 输入、点击或拖动时暂缓主窗口切群，空闲后补查。";
        }
    }
    void DescribeInput(bool active){
        modeHint.Visible=!priority.Checked;
        inputMode.Visible=inputHint.Visible=priority.Checked;
        inputMode.Enabled=priority.Checked&&!active;
        int mode=inputMode.SelectedIndex;
        inputHint.Text=active?"停止后可调整切群策略。":mode==0?"打字时也会切群。":mode==2?"切到后台后补查。":"输入或点击后稍等再查。";
        inputHint.ForeColor=mode==0?Red:Green;
        tips.SetToolTip(inputMode,InputNotice());
        tips.SetToolTip(inputHint,InputNotice());
        if(!active&&priority.Checked)status.Text="抢包优先   ·   "+InputNotice();
    }
    void ShowMeasures(Totals t){
        stats.Text="成功率   "+t.StatsLine;
        reasons.Text="未确认原因   "+t.ReasonsLine;
        hot.Text="热点会话 "+t.HotChats;
        string breakdown=t.Breakdown;
        if(tips.GetToolTip(reasons)!=breakdown){
            tips.SetToolTip(reasons,breakdown);
            tips.SetToolTip(stats,breakdown);
            tips.SetToolTip(figures[4],breakdown);
            reasons.AccessibleDescription=breakdown;
        }
    }
    void DescribeMode(){
        priority.Enabled=observer==null&&quiet.Checked&&protect.Checked&&follow.Checked;
        if(!priority.Enabled)priority.Checked=false;
        modeHint.ForeColor=!quiet.Checked?Red:protect.Checked?Green:Gray;
        modeHint.Text=!quiet.Checked?"展开模式可能改变焦点，聊天保护不可用。":
            !protect.Checked?"开启聊天保护和自动打开会话后可选抢包优先。":
            !follow.Checked?"自动打开会话已关闭，不主动切群。":"保护当前聊天，仅操作独立后台窗口或托盘。";
        status.Text=protect.Checked?"聊天保护   ·   展开的主窗口不切群":
            quiet.Checked?"等待启动   ·   QQ 收进托盘后可静默检查":"等待启动   ·   请保持 QQ 窗口展开";
        DescribeInput(false);
        DescribeWords(false);
        DescribeSweep(false);
    }
    void DescribeWords(bool active){
        bool eligible=words.Checked&&quiet.Checked&&protect.Checked&&follow.Checked&&priority.Checked;
        if(!eligible)inlineWords.Checked=false;
        inlineWords.Visible=quiet.Checked;play.Visible=!quiet.Checked;
        inlineWords.Enabled=eligible&&!active;
    }
    void DescribeSweep(bool change){
        wide.Enabled=quiet.Checked&&protect.Checked&&priority.Checked&&follow.Checked&&!observeRun;
        topOnly.Enabled=wide.Enabled;
        nested.Enabled=wide.Enabled&&wide.Checked&&!topOnly.Checked;
        always.Enabled=nested.Enabled&&inputMode.SelectedIndex!=2;
        string note=observeRun?"只观察不会翻页、切群或发送消息。":!wide.Enabled?"开启聊天保护、自动打开会话和抢包优先后可用。":
            topOnly.Checked?"只查首屏，不进群助手。QQ 在后台或托盘时可回顶，未上浮的会话可能漏掉。":
            !wide.Checked?"列表巡检已关闭，仍检查 QQ 当前加载的内容。":
            inputMode.SelectedIndex==2?"QQ 在前台时不翻页，转到后台后继续。":
            always.Checked?"也翻动 QQ 前台列表。暂缓切群时暂停翻页。":"自动检查后台和托盘，使用 QQ 时暂停翻页。";
        if(nested.Enabled&&nested.Checked)note+=" 群助手仅在后台检查，可能清掉角标。";
        rangeHint.Text=note;
        if(change)SetManualActions(receiptKey,null);
        if(change&&observer!=null&&!observeRun){
            observer.SetSweep(wide.Enabled&&wide.Checked,always.Checked,nested.Checked,topOnly.Enabled&&topOnly.Checked);
            Append(note);
        }
    }
    protected override void SetVisibleCore(bool value){
        if(startHidden&&value){
            startHidden=false;
            if(!IsHandleCreated)CreateHandle();
            tray.Visible=true;
            base.SetVisibleCore(false);return;
        }
        base.SetVisibleCore(value);
    }
    internal void Tuck(){
        if(closing)return;
        if(compatibility!=null&&!compatibility.IsDisposed)compatibility.Close();
        tray.Visible=true;
        Hide();
    }
    internal void Reveal(){
        if(closing)return;
        WindowState=FormWindowState.Normal;
        Show();Activate();
        tray.Visible=false;
    }
    void Set(Label label,Control host,int x,int y,int w,int h,float pt,bool bold) {
        label.TextAlign=ContentAlignment.MiddleLeft;label.AutoEllipsis=true;
        label.Font=new Font(Font.FontFamily,pt,bold?FontStyle.Bold:FontStyle.Regular);
        label.SetBounds(x,y,w,h);(host==this?page:host).Controls.Add(label);
    }
    Label Caption(Control host,string s,int x,int y,int w,int h,float pt,Color c,bool bold){
        var l=new Label{Text=s,ForeColor=c};Set(l,host,x,y,w,h,pt,bold);return l;
    }
    void Choice(CheckBox b,string s,int x,int y,bool initial) {
        b.Text=s;b.Cursor=Cursors.Hand;b.Checked=initial;b.SetBounds(x,y,340,34);page.Controls.Add(b);
    }
    void MakeButton(Button b,string s,int x,int y,int w,int h,Color bg,Color fg,Control host=null) {
        b.Text=s;b.SetBounds(x,y,w,h);b.BackColor=bg;b.ForeColor=fg;b.FlatStyle=FlatStyle.Flat;
        b.FlatAppearance.BorderSize=0;b.Cursor=Cursors.Hand;
        b.Font=new Font(Font.FontFamily,10F,FontStyle.Bold);(host??page).Controls.Add(b);
        b.EnabledChanged+=delegate{b.BackColor=b.Enabled?bg:Color.FromArgb(231,233,234);b.ForeColor=b.Enabled?fg:Gray;};
    }
    void PaintLog(object sender, DrawItemEventArgs e) {
        if(e.Index<0||e.Index>=history.Items.Count)return;
        string s=history.Items[e.Index].ToString();
        Rectangle bounds=e.Bounds;
        using(var fill=new SolidBrush(e.Index%2==0?Color.White:Color.FromArgb(250,250,249)))e.Graphics.FillRectangle(fill,bounds);
        var rect=new Rectangle(bounds.X+8,bounds.Y,bounds.Width-16,bounds.Height);
        TextRenderer.DrawText(e.Graphics,s,history.Font,rect,s.Contains("已显示到账")?Green:Ink,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
    }
    void Append(string s) {
        var line=DateTime.Now.ToString("HH:mm:ss")+"     "+s;
        local.Enqueue(line);history.Items.Add(line);
        if(history.Items.Count>100){history.Items.RemoveAt(0);local.Dequeue();}
        history.TopIndex=Math.Max(0,history.Items.Count-history.ClientSize.Height/Math.Max(1,history.ItemHeight));
    }
    bool CanRequest {
        get{return !closing&&observer!=null&&!observeRun&&stop.Enabled&&
            (!manualDelay.IsRunning||manualDelay.ElapsedMilliseconds>=Math.Max(700,SystemInformation.DoubleClickTime+100));}
    }
    bool CanReturn {
        get{return CanRequest&&receiptKey==null&&(topOnly.Enabled&&topOnly.Checked||
                wide.Enabled&&wide.Checked&&nested.Enabled&&nested.Checked);}
    }
    void SetManualActions(string receipt,string folder){
        receiptKey=CanRequest?receipt:null;
        folderKey=CanReturn&&!String.IsNullOrEmpty(folder)&&folder!=usedFolderKey?folder:null;
        dismissReceipt.Visible=receiptKey!=null;hotkey.Visible=receiptKey==null;
        returnToList.Visible=folderHint.Visible=folderKey!=null;
        rangeHint.Visible=folderKey==null;
    }
    void Switch(bool active,bool dry){
        observeRun=active&&dry;
        usedFolderKey=null;SetManualActions(null,null);
        quiet.Enabled=follow.Enabled=words.Enabled=skipFirst.Enabled=start.Enabled=observe.Enabled=!active;
        play.Enabled=!active&&!quiet.Checked;
        protect.Enabled=!active&&quiet.Checked;
        priority.Enabled=!active&&quiet.Checked&&protect.Checked&&follow.Checked;
        DescribeWords(active);
        DescribeInput(active);
        DescribeSweep(false);
        trayStop.Enabled=stop.Enabled=active;
        lamp.Text=active?(dry?"只观察":"自动领取"):"已停止";
        tray.Text="红包助手 · "+lamp.Text;
        lamp.BackColor=active?(dry?Ice:Clay):Color.FromArgb(225,231,233);
        lamp.ForeColor=active?(dry?Blue:Red):Gray;
        stop.BackColor=active?Ink:Color.FromArgb(228,230,231);stop.ForeColor=active?Color.White:Gray;
    }
    internal void Post(Action a) {
        try{if(!closing&&IsHandleCreated&&!IsDisposed)BeginInvoke(new Action(delegate{if(!closing)a();}));}catch(InvalidOperationException){}
    }
    internal void UpdateState(Totals t) {
        ShowMeasures(t);
        SetManualActions(t.ReceiptKey,t.Wide||t.TopOnly?t.FolderReturnKey:null);
        int[] values={t.Cards,t.Visited,t.Attempts,t.Confirmed,t.Skipped};
        for(int i=0;i<figures.Length;i++)figures[i].Text=values[i].ToString();
        status.Text=t.Status;
        details.Text=String.Format("{0} 条已加载会话   ·   免打扰标记 {1}   ·   预览变化 {2} 次（免打扰 {3} 次）   ·   检查 {4} ms",t.Rows,t.Muted,t.Updates,t.MutedUpdates,t.ScanMs);
        if(t.Guarded)details.Text=String.Format("已保护 {0} 个窗口    ·    可用独立窗口 {1}    ·    托盘主窗口 {2}    ·    主窗口红包预览 {3}    ·    {4} ms",t.Protected,t.Separate,t.TrayReady,t.Deferred,t.ScanMs);
        if(t.Priority)details.Text=String.Format("已加载 {0} 条会话   ·   免打扰标记 {1}   ·   预览变化 {2} 次   ·   扫描 {3} ms   ·   检查间隔 {4} ms",t.Rows,t.Muted,t.Updates,t.ScanMs,t.PeriodMs);
        version.Text="QQNT "+t.Build+"    ·    "+t.Windows+" 个窗口    ·    列表外已加载 "+t.Buffered+" 条";
        if(t.Wide){
            if(t.Windows>0&&t.Status.StartsWith("抢包优先"))status.Text="抢包优先   ·   "+t.RangeState+"   ·   已完成 "+t.Rounds+" 轮";
            details.Text=String.Format("当前 {0} 条   ·   累计会话 {1}   ·   免打扰标记 {2}   ·   群助手 {3}   ·   检查间隔 {4} ms",t.Rows,t.Seen,t.SeenMuted,t.SeenFolders,t.PeriodMs);
            version.Text=t.Rounds==0?"会话按名称去重，包含群聊和私聊   ·   翻页 "+t.Pages+" 次":
                String.Format("上轮 {0} 条   ·   用时 {1:0.0} 秒   ·   预览变化 {2} 次   ·   扫描 {3} ms",t.LastSize,t.LastSpan/1000.0,t.Updates,t.ScanMs);
            if(wide.Checked&&t.HeadGapMs>0)
                version.Text=String.Format("{0}   ·   最近回顶间隔 {1} ms   ·   扫描 {2} ms",
                    t.Rounds==0?"已翻页 "+t.Pages+" 次":String.Format("上轮 {0} 条 / {1:0.0} 秒",t.LastSize,t.LastSpan/1000.0),t.HeadGapMs,t.ScanMs);
        }
        if(t.TopOnly){
            if(t.Status.StartsWith("抢包优先")||t.Windows==0&&t.RangeState!="等待主列表")
                status.Text="只守顶部   ·   "+t.RangeState;
            details.Text=String.Format("首屏 {0} 条   ·   免打扰 {1} 条   ·   回顶 {2} 次   ·   扫描 {3} ms   ·   检查间隔 {4} ms",
                t.Rows,t.Muted,t.TopReturns,t.ScanMs,t.PeriodMs);
            version.Text="QQNT "+t.Build+"    ·    不向下翻页    ·    跳过群助手";
        }
        if(t.LastTiming.Length>0&&(t.TopOnly||!t.Wide||!wide.Checked))version.Text=t.LastTiming;
        if(receiptKey!=null)status.Text="QQ 有已到账的结果弹窗   ·   可收起后继续巡检";
        if(observer!=null&&!stop.Enabled)status.Text="正在停止…";
        string tip="红包助手 · "+lamp.Text+" · "+t.Status;
        tip=tip.Substring(0,Math.Min(62,tip.Length));
        if(tray.Text!=tip)tray.Text=tip;
    }
    internal void Begin(bool dry) {
        if(observer!=null)return;
        history.Items.Clear();local.Clear();Switch(true,dry);UpdateState(new Totals{Status="正在读取 QQ 窗口…"});
        Append(dry?"正在观察，不点击、不发送。":"自动领取已开启。遇到支付或验证页面将停止处理该弹窗。");
        registered=Win.RegisterHotKey(Handle,47,0x4003,0x77);
        hotkey.Text=registered?"停止快捷键   Ctrl + Alt + F8":"快捷键被占用，请点「停止」";
        var cfg=new Options{Quiet=quiet.Checked,Protect=quiet.Checked&&protect.Checked,ObserveOnly=dry,Words=words.Checked,Play=!quiet.Checked&&play.Checked,SkipFirst=skipFirst.Checked,Follow=follow.Checked,
            Priority=quiet.Checked&&protect.Checked&&follow.Checked&&priority.Checked,InputMode=inputMode.SelectedIndex,
            Sweep=!dry&&priority.Checked&&wide.Checked,SweepVisible=always.Checked,Folders=nested.Checked,
            TopOnly=!dry&&priority.Checked&&topOnly.Checked,InlineWords=!dry&&inlineWords.Checked};
        if(cfg.Priority)Append(dry?"观察主窗口和可用的独立聊天窗口。":InputNotice()+"发送前请核对群名。");
        else if(cfg.Protect)Append("前台和展开的主窗口受保护。独立窗口或在 QQ 内聊天时，不会发送文字口令。");
        else if(cfg.Quiet)Append("静默模式只检查托盘中的 QQ。双击托盘里的助手图标可恢复窗口。");
        if(cfg.Sweep||cfg.TopOnly)Append(rangeHint.Text);
        var worker=new Observer(cfg);
        observer=worker;
        worker.Log=s=>Post(delegate {if(worker==observer)Append(s);});
        worker.OnFrame=t=>Post(delegate {if(worker==observer)UpdateState(t);});
        worker.Stopped=()=>Post(delegate{
            if(worker==observer) {
                observer=null;Switch(false,false);Unregister();
                hotkey.Text="启动后可按 Ctrl + Alt + F8 停止";
                status.Text="已停止   ·   保留本次记录";
                Append("已停止。");
            }
        });
        worker.Start();
    }
    void Unregister(){if(registered){Win.UnregisterHotKey(Handle,47);registered=false;}}
    internal void Halt(){
        if(observer==null||!stop.Enabled)return;
        stop.Enabled=trayStop.Enabled=false;
        SetManualActions(null,null);
        observer.Stop();status.Text="正在停止…";
    }
    protected override void WndProc(ref Message m){
        if(m.Msg==0x0312 && m.WParam.ToInt32()==47)Halt();
        base.WndProc(ref m);
    }
}
internal static class Program {
    [STAThread]
    static void Main(string[] args){
        bool owner;
        using(var handle=new Mutex(true,@"Local\QQNative.EntryWatcher.1055173",out owner)){
            Win.SetProcessDPIAware();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            const string request=@"Local\QQNative.Show.1055173";
            if(!owner){
                try{using(var show=EventWaitHandle.OpenExisting(request))show.Set();}
                catch(WaitHandleCannotBeOpenedException){MessageBox.Show("助手正在运行。请从任务栏切换，或双击托盘中的红包助手图标。","红包助手");}
                return;
            }
            using(var show=new EventWaitHandle(false,EventResetMode.AutoReset,request))
            using(var form=new Dashboard(args.Contains("--tray"))){
                var hwnd=form.Handle;
                var listen=ThreadPool.RegisterWaitForSingleObject(show,(s,timeout)=>form.Post(form.Reveal),null,Timeout.Infinite,false);
                try{Application.Run(form);}finally{listen.Unregister(null);}
            }
            handle.ReleaseMutex();
        }
    }
}
}

#if !CHAT_MOCK
#error Synthetic WebView2 testing only
#endif
using System;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
namespace QQNative {
internal partial class GuardWebFixture {
    const string SweepHtml=@"<!doctype html><html lang='zh-CN'><head><meta charset='utf-8'>
<meta http-equiv='Content-Security-Policy' content=""default-src 'none';style-src 'unsafe-inline';script-src 'unsafe-inline';form-action 'none';base-uri 'none'"">
<style>*{box-sizing:border-box}body{margin:0;font:14px 'Microsoft YaHei';overflow:hidden}
#head{position:absolute;left:8px;top:1px;width:215px;height:35px}
.list-back{width:54px;height:33px;display:inline-block;background:#aaa}
#recent{position:absolute;left:8px;top:40px;width:225px;height:425px;overflow:auto}
#inner{position:relative;width:100%}
.recent-contact-item{position:absolute;height:42px;left:0px;width:100%;background:#eef}
.item__content span{display:block;float:left;padding:2px 4px}
#dialog{position:absolute;left:250px;top:13px;width:373px;height:455px}
.chat-header__contact-name{height:32px;width:155px}
.lucky-money__bg{height:130px;width:190px;background:orange}
.lucky-money-close-icon{position:absolute;right:0;top:0;width:32px;height:32px}
.lucky-money{position:absolute;top:55px;left:12px;height:220px;width:260px}
.lucky-money button{height:38px;min-width:44px}
#area{position:absolute;left:250px;top:400px;width:289px;height:50px;overflow:auto}
</style></head><body>
<div id='head' role='group'></div><div id='recent' role='application' aria-label='会话列表' class='q-scroll-view recent-contact-list'><div id='inner' role='group'></div></div>
<div id='dialog' role='group'></div>
<div id='area' role='group' class='note'><div style='height:200px'>不要滚动这里</div></div>
<script>
let get=id=>document.getElementById(id),list=get('recent'),dom=get('inner'),scene='',trace='',inside=false,selected='',done=false,prev=-1;
function showChat(name,packet){
 selected=name;
 get('dialog').innerHTML=name?'<button class=chat-header__contact-name>'+name+'</button><div role=group class=chat-msg-area><div role=group class=message><div role=group class=wallet-message>'+ (packet?'<div role=group class=lucky-money__bg onclick=""packetCard()""><p>普通红包</p><p>测试卡片</p></div>':'') +'</div></div></div><div role=toolbar aria-label=""工具栏"" class=chat-func-bar></div><textarea class=""ProseMirror ExEditor-qq-msg-editor is-empty""></textarea><div role=group class=lucky-money id=pop></div>':'';
}
function packetCard(){
 trace+='C';cardDelay=performance.now()-arrivalAt;
 if(directCredit){
   get('pop').innerHTML='<button class=lucky-money-close-icon onclick=""dismissTest()"">×</button><div role=group><p>已存入手机QQ钱包余额</p></div>';
   return;
 }
 get('pop').innerHTML='<button class=lucky-money-close-icon onclick=""dismissTest()"">×</button><div role=group><p>普通红包</p><button class=lucky-money__open-btn onclick=""openTest()"">开</button></div>';
}
let arrivalAt=0,openDelay=-1,cardDelay=-1,directCredit=false;
function openTest(){
 if(scene==='headArrival')openDelay=performance.now()-arrivalAt;
 trace+='O';
 const receipt=()=>{get('pop').innerHTML='<button class=lucky-money-close-icon onclick=""dismissTest()"">×</button><div role=group><p>已存入手机QQ钱包余额</p></div>';};
 // Longer than the old two-second opening timeout, shorter than the result deadline.
 if(scene==='slowFolderPacket')setTimeout(receipt,2120);else receipt();
}
function dismissTest(){trace+='X';done=true;showChat(selected,false);draw(true);}
function count(){return inside?9:scene==='virtual'?162:58;}
function name(i){return inside?'子群'+i:'会话'+i;}
function folder(i){return !inside&&i===24&&['folder','folderPacket','slowFolderPacket','noFolder','folderMotion','disabledAtFolder','delayedFolder','reloadingFolder','takeoverFolder','stallFolder','longStallFolder','lateMainFolder','replacedBackFolder','inputAfterStall'].includes(scene);}
function packet(i){return !done&&((!inside&&i===3&&scene==='headArrival')||(!inside&&i===48&&['deep','lateList'].includes(scene))||
 (!inside&&i===15&&scene==='bufferOnly')||(inside&&i===6&&['folderPacket','slowFolderPacket'].includes(scene)));}
let pendingFolder=null,enterMs=0,leaveMs=0,unexpectedMove=false;
function switchFolder(on){
 if(pendingFolder){trace+='!';return;}
 trace+=on?'F':'B';
 const dropRows=scene==='reloadingFolder'||scene==='takeoverFolder';
 if(scene!=='delayedFolder'&&scene!=='lateMainFolder'&&!dropRows){folderPage(on);return;}
 pendingFolder={on,at:performance.now(),top:list.scrollTop,delay:dropRows?1100:on?2500:2200};
 if(dropRows)dom.replaceChildren();
}
// Driven by the host's frame loop so that background timer coalescing
// cannot turn a 2.5 s transition into a much longer unrelated stall.
function advanceFolder(){
 if(!pendingFolder)return;
 const wait=pendingFolder,elapsed=performance.now()-wait.at;
 if(wait.top!==list.scrollTop)unexpectedMove=true;
 if(elapsed<wait.delay)return;
 if(wait.on)enterMs=elapsed;else leaveMs=elapsed;
 pendingFolder=null;folderPage(wait.on);
}
function clickItem(i){
 if(pendingFolder){trace+='!';return;}
 if(folder(i)){switchFolder(true);return;}
 if(packet(i)){trace+='R';showChat(name(i),true);}
 else if(!inside&&i===1){trace+='A';showChat(name(i),false);}
 else trace+='!';
 draw(true);
}
function draw(force){
 let n=count(),offset=Math.min(Math.max(0,n-19),Math.max(0,Math.floor(list.scrollTop/42)-4));
 if(!force&&prev===offset)return;prev=offset;let html='';
 for(let i=offset;i<Math.min(n,offset+19);i++){
  let item=folder(i), title=item?'群助手':name(i);
  const summary=item?'5个群聊有新消息':packet(i)?'[QQ红包]':!inside&&i===23&&scene==='disabledAtFolder'?'[QQ红包] [口令红包]':'一般消息';
  html+='<div role=group class=""recent-contact-item '+(selected==title?'recent-contact-item--selected':'')+'"" onclick=""clickItem('+i+')"" style=""top:'+(i*42)+'px""><div role=group class=item__content>'+(item?'<i role=img aria-label=""折叠标记""></i>':'')+'<span>'+title+'</span><span>10:06</span><span>'+summary+'</span>'+(i%2===0?'<i class=no-disturb-icon role=img aria-label=""免打扰""></i>':'')+'</div></div>';
 }
 dom.innerHTML=html;
}
function folderPage(on){
 let shadow=null;
 if(scene==='folderMotion'&&on){
   shadow=list.cloneNode(true);
   shadow.id='oldList';
   shadow.style.cssText='position:absolute;left:8px;top:40px;width:225px;height:425px;overflow:auto';
   shadow.children[0].id='oldRows';
   document.body.append(shadow);shadow.scrollTop=list.scrollTop;
   setTimeout(()=>shadow.remove(),265);
 }
 inside=on;
 get('head').innerHTML=on?'<div role=group class=list-back onclick=""switchFolder(false)""><span>返回</span></div><span>群助手</span>':'';
 showChat('',false);dom.style.height=(42*count())+'px';list.scrollTop=0;draw(true);
}
function initSweep(test){
 pendingFolder=null;enterMs=leaveMs=0;unexpectedMove=false;directCredit=false;cardDelay=-1;
 scene=test;trace='';done=false;folderPage(test==='userFolder');
 if(!inside)showChat('会话1',false);
 draw(true);
 if(test==='unsafe')get('head').className='search-header';else get('head').className='';
}
// Isolated local DOM matching the separate card, tip, editor and send button.
// This fixture never connects to QQ. S only appends to an in-memory trace.
function phraseInit(test){
 initSweep(test);
 get('dialog').innerHTML='<button class=chat-header__contact-name>会话1</button>'+
   '<div role=group class=chat-msg-area id=messages style=""height:245px""></div>'+
   '<div role=toolbar class=chat-func-bar aria-label=""工具栏""></div>'+
   '<div role=group class=""q-scroll-view msg-input""><div role=group id=editor class=""ProseMirror ExEditor-qq-msg-editor is-empty""><br class=ProseMirror-trailingBreak></div></div>'+
   '<div role=group class=operation><div role=group class=send><button class=send-msg onclick=""phraseSend()"">发送</button></div></div>'+
   '<div role=group class=lucky-money id=pop></div>';
 if(test==='phraseDraft')phraseEdit('初始草稿');
}
function phraseEdit(value){
 const edit=get('editor');edit.classList.remove('is-empty');edit.textContent=value;
}
function phraseCard(){
 const kind=scene==='personal'?'给测试人的专属红包':'口令红包';
 get('messages').innerHTML='<div role=group class=message><div role=group class=""message-container message-container--others wallet-message""><div class=""lucky-money__bg lucky-money__multiple-lines"" role=group onclick=""phraseTip()""><p>'+kind+'</p><p>万事如意</p></div></div></div>';
}
function phraseTip(){
 trace+='C';
 get('messages').insertAdjacentHTML('beforeend','<div role=group id=tip class=password-luckymoney-tip style=""position:absolute;top:177px;left:10px;width:182px;height:58px"" onclick=""phraseFill()""><span style=""display:block"">点击输入口令</span><span style=""display:block"">'+(scene==='phraseWrong'?'不同口令':'万事如意')+'</span></div>');
 get('dialog').insertAdjacentHTML('beforeend','<div role=group id=mask aria-label=""背景"" class=password-luckymoney-tip-mask style=""pointer-events:none;position:absolute;inset:0""></div>');
}
function phraseFill(){
 trace+='I';get('tip').remove();get('mask').remove();
 phraseEdit(scene==='phraseMismatch'?'内容已变更':'万事如意');
}
function phraseSend(){
 trace+='S';
 if(get('editor').textContent!=='万事如意'){trace+='!';return;}
 if(scene==='phraseNoResult')return;
 get('editor').classList.add('is-empty');get('editor').innerHTML='<br class=ProseMirror-trailingBreak>';
 get('pop').innerHTML='<button class=lucky-money-close-icon onclick=""dismissTest()"">×</button><div role=group><p>已存入手机QQ钱包余额</p></div>';
}
let timer;
list.addEventListener('scroll',()=>{
 if(pendingFolder){if(pendingFolder.top!==list.scrollTop)unexpectedMove=true;return;}
 if(scene!=='lateList'){draw(false);return;}
 clearTimeout(timer);
 timer=setTimeout(()=>draw(false),230);
});
</script></body></html>";

    sealed class ReloadProbe {
        internal string Pane;
        internal long LastReady;
        internal int Gaps,MissingFrames,RestoredFrames,PagesAtHandoff;
        internal bool Empty,Takeover;
    }
    sealed class TopProbe {
        internal TopWatch Top;
        internal int Burst;
    }
    async Task SweepFrame(ChatGuard guard,WindowFlows flow,RangeScan range,Stopwatch watch,bool frontMode,int i,ReloadProbe reload=null,long offset=0,bool timed=false,Func<bool> changed=null,TopProbe top=null){
        if(!LocalHidden())throw new Exception("Mock is no longer hidden");
        var elapsed=Stopwatch.StartNew();
        int scanMs=0;
        await Task.Run(()=>{
            var p=Scanner.ReadOne(browser,true);
            scanMs=(int)elapsed.ElapsedMilliseconds;
            if(p==null||p.Pid!=pid||p.H!=browser||!p.Tray||!p.Snapshot)throw new Exception("No synthetic window");
            IntPtr reloadingTray=IntPtr.Zero;
            if(reload!=null){
                // Model the scanner's short-lived, previously verified main
                // HWND hint without enumerating any real processes or windows.
                var pane=p.Elements.Single(n=>n.Has("recent-contact-list"));
                if(p.Recent){
                    reload.Pane=pane.Runtime;reload.LastReady=watch.ElapsedMilliseconds;reload.Empty=false;
                    if(reload.Gaps>0)reload.RestoredFrames++;
                }else if(!String.IsNullOrEmpty(reload.Pane)&&reload.Pane==pane.Runtime&&
                         watch.ElapsedMilliseconds-reload.LastReady<=4200&&LocalHidden()){
                    reloadingTray=browser;
                    if(!reload.Empty)reload.Gaps++;
                    reload.Empty=true;reload.MissingFrames++;
                }
            }
            if(!p.Recent&&reloadingTray==IntPtr.Zero)throw new Exception("Unexpected missing synthetic list");
            var candidates=p.Recent?new List<Surface>{p}:new List<Surface>();
            var pages=guard.Select(candidates,guard.MockFront(),frontMode,IntPtr.Zero,watch.ElapsedMilliseconds).Where(Win.CanRead).ToList();
            if(verbose&&i==5&&Folders.Inside(p)&&pages.Count==1){
                var q=Scanner.ReadOne(browser);q.Permit=pages[0].Permit;
                var link=q.Elements.FirstOrDefault(n=>n.Has("list-back"));
                Console.WriteLine("test: valid="+Win.CanUse(q)+" inside="+Folders.Inside(q)+" chat="+q.Chat+" role="+link.Role+" clickable="+link.Clickable+" live="+link.Live+" title="+Folders.Title(link)+" pick="+(Folders.Pick(q,FolderAction.Back,"")!=null)+" resolved="+(TrayAction.Resolve(q,link)!=null)+" rect="+link.R);
            }
            if(top!=null){
                top.Top.Frame(pages,flow,watch.ElapsedMilliseconds,frontMode);
                if(verbose)Console.WriteLine("top frame "+i+" rows="+flow.T.Rows+" status="+flow.T.RangeState+" state="+flow.T.Status);
                return;
            }
            flow.Frame(pages,watch.ElapsedMilliseconds);
            // One unsafe frame must invalidate the visit, even if all later
            // empty frames again match the previously verified tray window.
            if(reloadingTray!=IntPtr.Zero&&reload.Takeover&&reload.MissingFrames==1){
                reload.PagesAtHandoff=flow.T.Pages;
                range.Scan(pages,flow,watch.ElapsedMilliseconds,IntPtr.Zero,true);
            }else range.Scan(pages,flow,watch.ElapsedMilliseconds+offset,reloadingTray,false,changed);
            if(verbose)Console.WriteLine("n="+i+" rows="+flow.T.Rows+" seen="+flow.T.Seen+" rounds="+flow.T.Rounds+" status="+flow.T.RangeState);
        });
        bool busy=flow.Occupied||flow.FreshNeeded||range.Recheck;
        int delay=timed?Observer.Delay(true,true,true,1,busy,scanMs,elapsed.ElapsedMilliseconds):63;
        if(top!=null&&timed)delay=Observer.TopDelay(delay,flow.T.Windows>0,busy,flow.FastFollow,false,
            scanMs,elapsed.ElapsedMilliseconds,ref top.Burst);
        await Task.Delay(delay);
    }

    // Insert an actual synthetic preview AFTER the snapshot. Signal just
    // before navigation or while binding the scroll target. The stale tree
    // cannot authorize a packet click, and the new row must not scroll away.
    async Task<bool> ArrivalCase(string name){
        bool topMode=name.EndsWith("Top"),direct=name.StartsWith("direct");
        bool enabled=name=="arrivalOn"||name=="arrivalDuringMove",late=name=="arrivalDuringMove";
        var samples=new List<int>();var cards=new List<int>();bool ok=true;
        for(int sample=0;sample<5&&ok;sample++){
            await Js("initSweep('arrivalIdle');openDelay=-1");await Task.Delay(110);
            var watch=Stopwatch.StartNew();
            var cfg=new Options{Priority=true,Quiet=true,Protect=true,Follow=true,Sweep=enabled,TopOnly=topMode,
                ElapsedMs=()=>watch.ElapsedMilliseconds,Stopped=()=>!LocalHidden()};
            var guard=new ChatGuard{Priority=true,MockFront=()=>new IntPtr(-10)};
            var logs=new List<string>();
            var flow=new WindowFlows(cfg,new DesktopActions(cfg),logs.Add);
            var range=new RangeScan(cfg,logs.Add);
            var top=topMode?new TopProbe{Top=new TopWatch(cfg,logs.Add)}:null;
            var old=await Task.Run(()=>{
                var p=Scanner.ReadOne(browser,true);
                if(p==null||!p.Tray||p.Pid!=pid||!LocalHidden())throw new Exception("Missing synthetic tray window");
                return guard.Select(new List<Surface>{p},guard.MockFront(),false,IntPtr.Zero,0).Where(Win.CanRead).ToList();
            });
            if(old.Count!=1||Rules.Previews(old[0]).Any())throw new Exception("Bad initial arrival snapshot");
            if(topMode)await Task.Run(()=>top.Top.Frame(old,flow,watch.ElapsedMilliseconds));
            else flow.Frame(old,watch.ElapsedMilliseconds);
            await Js("scene='headArrival';directCredit="+(direct?"true":"false")+";arrivalAt=performance.now();draw(true)");
            int probes=0;
            if(!topMode)await Task.Run(()=>range.Scan(old,flow,watch.ElapsedMilliseconds,changed:()=>++probes>=(late?4:1)));
            ok&=range.Recheck==enabled&&flow.T.Pages==0&&await Js("trace===''&&list.scrollTop===0")=="true";
            if(late&&sample==0){
                // A provider may acknowledge a change before it exposes
                // new rows. Model four additional identical cached results.
                long repeat=watch.ElapsedMilliseconds;
                for(int pass=1;pass<=4;pass++){
                    flow.Frame(old,repeat);
                    range.Scan(old,flow,repeat,changed:()=>false);
                    if(!range.Recheck||flow.T.Pages!=0||flow.T.Attempts!=0)
                        throw new Exception("A delayed preview was scrolled away on stale pass "+pass);
                }
            }
            await Task.Delay(20);
            for(int i=0;i<20&&ok&&flow.T.Confirmed==0;i++)await SweepFrame(guard,flow,range,watch,false,i,timed:true,top:top);
            int ms=Int32.Parse(await Js(direct?"Math.round(cardDelay)":"Math.round(openDelay)"));
            cards.Add(Int32.Parse(await Js("Math.round(cardDelay)")));
            // The renderer can deliver the already-requested Close after
            // the receipt has been counted. Observe only, issue no retries.
            for(int settle=0;settle<6&&await Js("trace.endsWith('X')")!="true";settle++)await Task.Delay(20);
            ok&=ms>=0&&flow.T.Pages==0&&flow.T.TopReturns==0&&flow.T.Attempts==1&&flow.T.Visited==1&&flow.T.Confirmed==1&&
                flow.T.LastTiming.Contains(direct?"预览到开卡":"预览到拆领")&&
                !guard.Interrupted&&LocalHidden()&&logs.Count(x=>x.Contains("预览→切群")&&x.Contains("→ 拆领 ")!=direct&&x.Contains("→ 到账 "))==1&&
                await Js("trace==='"+(direct?"RCX":"RCOX")+"'&&list.scrollTop===0&&get('area').scrollTop===0")=="true";
            if(!ok)Console.WriteLine("unexpected dom="+await Js("[trace,list.scrollTop,get('area').scrollTop]")+" state="+flow.T.RangeState+
                " pages="+flow.T.Pages+" timing="+flow.T.LastTiming+" visits="+flow.T.Visited+" interrupt="+guard.Interrupted+
                " hidden="+LocalHidden()+" log="+String.Join(" / ",logs));
            samples.Add(ms);flow.End();
        }
        samples.Sort();cards.Sort();
        Console.WriteLine("{0} sweep-{1} synthetic arrival to {2} ms=[{3}] Card ms=[{4}] (includes fixed first 20ms wait)",
            ok?"PASS":"FAIL",name,direct?"Card only":"Open",String.Join(",",samples),String.Join(",",cards));
        return ok;
    }

    async Task<bool> TopCase(string name){
        string script=name=="skipFolder"?"initSweep('userFolder');scene='folderPacket';draw(true)":
            name=="returnTop"?"initSweep('deep');list.scrollTop=42*43;draw(true)":"initSweep('bufferOnly')";
        await Js(script);await Task.Delay(150);
        // WebView can quantize a CSS offset on fractional DPI. Compare the
        // actual position before and after the foreground frames exactly.
        string baseline=await Js("list.scrollTop");
        var watch=Stopwatch.StartNew();
        var cfg=new Options{Priority=true,Quiet=true,Protect=true,Follow=true,TopOnly=true,
            ElapsedMs=()=>watch.ElapsedMilliseconds,Stopped=()=>!LocalHidden()};
        var guard=new ChatGuard{Priority=true,MockFront=()=>new IntPtr(-10)};
        var flow=new WindowFlows(cfg,new DesktopActions(cfg),delegate{});
        var range=new RangeScan(cfg,delegate{});
        var top=new TopProbe{Top=new TopWatch(cfg,delegate{})};
        int frame=0;
        Func<bool,Task> tick=front=>SweepFrame(guard,flow,range,watch,front,frame++,top:top);
        var raw=await Task.Run(()=>Scanner.ReadOne(browser,true));
        bool ok=raw!=null&&raw.Pid==pid&&raw.Tray&&Rules.Previews(raw).Count()==1;
        if(!ok)Console.WriteLine("unexpected top case setup "+name+" previews="+(raw==null?-1:Rules.Previews(raw).Count()));
        for(int i=0;i<4;i++)await tick(name=="returnTop");
        ok&=flow.T.TopOnly&&!flow.T.Wide&&flow.T.TopReturns==0&&flow.T.Pages==0&&
            flow.T.Visited==0&&flow.T.Attempts==0&&await Js("trace===''")=="true";
        if(name=="returnTop"){
            if(!ok||flow.T.Rows!=0||baseline!=await Js("list.scrollTop"))
                Console.WriteLine("unexpected foreground: "+await Js("[trace,list.scrollTop]")+" rows="+flow.T.Rows+" status="+flow.T.RangeState+" corrections="+flow.T.TopReturns);
            ok&=flow.T.Rows==0&&baseline!="0"&&baseline==await Js("list.scrollTop");
            for(int i=0;i<12&&!flow.T.AtTop;i++)await tick(false);
            for(int i=0;i<3;i++)await tick(false);
            ok&=flow.T.AtTop&&flow.T.Rows>0&&flow.T.TopReturns==1&&await Js("list.scrollTop===0&&trace===''")=="true";
            if(!ok)Console.WriteLine("unexpected background: "+await Js("[trace,list.scrollTop]")+" rows="+flow.T.Rows+" status="+flow.T.RangeState);
        }else if(name=="skipFolder"){
            ok&=flow.T.Rows==0&&flow.T.Windows==0&&flow.T.FolderReturnKey!=null&&await Js("inside&&trace===''")=="true";
            if(ok){
                cfg.FolderReturnRequest=flow.T.FolderReturnKey;
                for(int i=0;i<6;i++)await tick(false);
                ok&=flow.T.AtTop&&flow.T.FolderReturnKey==null&&await Js("!inside&&trace==='B'")=="true";
            }
        }else ok&=flow.T.AtTop&&flow.T.Rows>=10&&flow.T.Rows<15&&flow.T.Buffered==0&&flow.T.Muted>0;
        ok&=flow.T.Visited==0&&flow.T.Attempts==0&&flow.T.Pages==0&&flow.T.SeenFolders==0&&
            !guard.Interrupted&&LocalHidden()&&await Js("get('area').scrollTop===0")=="true";
        Console.WriteLine("{0} top-{1} rows={2} corrections={3} visited={4} trace={5} state={6}",
            ok?"PASS":"FAIL",name,flow.T.Rows,flow.T.TopReturns,flow.T.Visited,await Js("trace"),flow.T.RangeState);
        flow.End();return ok;
    }

    async Task<bool> PhraseCase(string name){
        await Js("phraseInit('"+name+"')");await Task.Delay(120);
        var watch=Stopwatch.StartNew();
        var cfg=new Options{Priority=true,Quiet=true,Protect=true,Follow=true,TopOnly=true,Words=true,InlineWords=name!="phraseOff",
            ElapsedMs=()=>watch.ElapsedMilliseconds,Stopped=()=>!LocalHidden()};
        var guard=new ChatGuard{Priority=true,MockFront=()=>new IntPtr(-10)};
        var logs=new List<string>();
        var flow=new WindowFlows(cfg,new DesktopActions(cfg),logs.Add);
        var range=new RangeScan(cfg,logs.Add);
        var top=new TopProbe{Top=new TopWatch(cfg,logs.Add)};
        await SweepFrame(guard,flow,range,watch,false,0,top:top);
        await Js("phraseCard()");await Task.Delay(70);
        string trace="";
        for(int i=1;i<=9;i++){
            bool front=name=="phraseTakeover"&&trace=="CI";
            if(name=="phraseToggle"&&trace=="CI")cfg.InlineWords=false;
            await SweepFrame(guard,flow,range,watch,front,i,top:top);
            trace=(await Js("trace")).Trim('"');
            if(verbose&&i<4)Dump((await Task.Run(()=>Scanner.ReadOne(browser,true))));
        }
        string expected=name=="phraseOk"?"CISX":name=="phraseNoResult"?"CIS":
            name=="phraseOff"||name=="phraseWrong"?"C":
            name=="phraseDraft"||name=="personal"?"":"CI";
        bool ok=expected==trace&&flow.T.Confirmed==(name=="phraseOk"?1:0)&&
            flow.T.Attempts==(expected==""?0:1)&&!guard.Interrupted&&LocalHidden()&&flow.T.TopReturns==0&&
            !logs.Any(l=>l.Contains("万事如意")||l.Contains("初始草稿")||l.Contains("测试人"));
        if(name=="phraseDraft")ok&=await Js("get('editor').textContent==='初始草稿'")=="true";
        if(name=="phraseMismatch")ok&=await Js("get('editor').textContent==='内容已变更'")=="true";
        if(name=="personal")ok&=flow.T.SkipPersonal==1;
        Console.WriteLine("{0} top-{1} trace={2} expected={3} attempts={4} confirmed={5} {6}",
            ok?"PASS":"FAIL",name,trace==""?"-":trace,expected==""?"-":expected,flow.T.Attempts,flow.T.Confirmed,
            ok?"":String.Join(" / ",logs));
        flow.End();return ok;
    }

    // Mirror a dashboard click by copying the displayed capability. No direct
    // invocation of Back is allowed in this fixture, even for the success case.
    async Task<bool> FolderReturnCase(string name){
        if(await Js("initSweep('userFolder');inside&&trace===''")!="true")
            throw new Exception("Could not prepare the user-opened synthetic folder");
        await Task.Delay(120);
        var cfg=new Options{Priority=true,Quiet=true,Protect=true,Follow=true,Words=true,
            Sweep=true,Folders=true,ObserveOnly=false,Stopped=()=>!LocalHidden()};
        var guard=new ChatGuard{Priority=true,MockFront=()=>new IntPtr(-10)};
        Action<string> log=s=>{if(verbose)Console.WriteLine("  "+s);};
        var flow=new WindowFlows(cfg,new DesktopActions(cfg.Stopped),log);
        var range=new RangeScan(cfg,log);
        var watch=Stopwatch.StartNew();int frame=0;
        Func<Task> tick=()=>SweepFrame(guard,flow,range,watch,false,frame++);
        await tick();
        bool ok=flow.T.FolderReturnKey==null;
        for(int i=0;i<20&&(i<3||String.IsNullOrEmpty(flow.T.FolderReturnKey));i++)await tick();
        string copy=flow.T.Copy().FolderReturnKey;
        ok&=!String.IsNullOrEmpty(copy)&&flow.T.Pages==0&&await Js("inside&&trace===''&&list.scrollTop===0")=="true";
        bool positive=name=="returnOnce";
        if(ok){
            Interlocked.Exchange(ref cfg.FolderReturnRequest,copy);
            if(name=="returnChanged"){
                // The same title and position, but a newly created Back button.
                await Js("folderPage(true)");await Task.Delay(140);
            }else if(name=="returnDisabled")cfg.Folders=false;
            await tick();
            ok&=cfg.FolderReturnRequest==null&&flow.T.FolderReturnKey==null;
            cfg.Folders=true;
            if(positive){
                for(int i=0;i<65&&flow.T.Rounds==0;i++)await tick();
                ok&=flow.T.LastSize==58&&flow.T.Pages>=3&&flow.T.SeenFolders==9&&
                    flow.T.FolderReturnKey==null&&await Js("trace==='B'&&!inside&&selected===''")=="true";
                // Reopen an equivalent folder and replay the first dashboard
                // request. The previous approval must not transfer to it.
                await Js("folderPage(true)");await Task.Delay(140);
                for(int i=0;i<30&&String.IsNullOrEmpty(flow.T.FolderReturnKey);i++)await tick();
                ok&=!String.IsNullOrEmpty(flow.T.FolderReturnKey)&&flow.T.FolderReturnKey!=copy;
                Interlocked.Exchange(ref cfg.FolderReturnRequest,copy);
            }
            for(int i=0;i<5;i++)await tick();
            if(!positive)ok&=flow.T.Pages==0&&flow.T.Rounds==0;
        }
        string trace=(await Js("trace")).Trim('"'),expected=positive?"B":"";
        ok&=cfg.FolderReturnRequest==null&&trace==expected&&!guard.Interrupted&&LocalHidden()&&
            flow.T.Visited==0&&flow.T.Attempts==0&&await Js("inside&&list.scrollTop===0&&get('area').scrollTop===0")=="true";
        Console.WriteLine("{0} sweep-{1} offered={2} trace={3} expected={4} main={5} rounds={6} time_ms={7}",
            ok?"PASS":"FAIL",name,!String.IsNullOrEmpty(copy),trace==""?"-":trace,expected==""?"-":expected,
            flow.T.LastSize,flow.T.Rounds,watch.ElapsedMilliseconds);
        flow.End();return ok;
    }

    async Task<bool> SweepCase(string name){
        if(name=="virtual"){
            view.NavigateToString(SweepHtml);await Task.Delay(550);
        }
        await Js("initSweep('"+name+"')");await Task.Delay(120);
        bool frontMode=name=="visible"||name=="pause";
        var guard=new ChatGuard{Priority=true,MockFront=()=>frontMode?browser:new IntPtr(-10)};
        var cfg=new Options{Priority=true,Quiet=true,Protect=true,Follow=true,Words=name!="disabledAtFolder",Sweep=true,
            SweepVisible=name=="visible",Folders=name!="noFolder",ObserveOnly=name=="passive",Stopped=()=>!LocalHidden()};
        Action<string> log=s=>{if(verbose)Console.WriteLine("  "+s);};
        var flow=new WindowFlows(cfg,new DesktopActions(cfg.Stopped),log);
        uint stamp=70;
        var range=new RangeScan(cfg,log,()=>stamp);
        var watch=Stopwatch.StartNew();
        bool passive=new[]{"passive","userFolder","pause","unsafe"}.Contains(name);
        bool takeover=name=="takeoverFolder";
        var reload=name=="reloadingFolder"||takeover?new ReloadProbe{Takeover=takeover}:null;
        bool lateMain=name=="lateMainFolder",lost=name=="replacedBackFolder"||name=="inputAfterStall";
        bool stall=name=="stallFolder"||name=="longStallFolder"||lateMain||lost;
        long offset=0;int pagesBefore=-1,observations=0;
        bool delayed=name=="delayedFolder"||reload!=null||lateMain;
        int max=passive?4:delayed?145:90;
        for(int i=0;i<max;i++){
            await SweepFrame(guard,flow,range,watch,frontMode,i,reload,offset,changed:name=="eventStorm"?(Func<bool>)(()=>true):null);
            if(delayed)await Js("advanceFolder()");
            // Advance the range scanner's monotonic clock only after the test
            // page confirms Enter. WebView and packet timers remain real.
            if(stall&&offset==0&&await Js("trace==='F'")=="true"){
                pagesBefore=flow.T.Pages;offset=lateMain?7000:name=="longStallFolder"?45000:25000;
            }else if(stall&&offset>0&&flow.T.SeenFolders==9){
                if(++observations==1){
                    if(await Js("inside&&trace==='F'")!="true"||flow.T.FolderReturnKey!=null)
                        throw new Exception("A late first frame cannot authorize Back");
                    if(name=="replacedBackFolder"){await Js("folderPage(true)");await Task.Delay(140);}
                    if(name=="inputAfterStall")stamp++;
                }
                if(lost&&observations>=9)break;
            }
            if(takeover&&reload.RestoredFrames>=9)break;
            if(!passive&&flow.T.Rounds>0&&!flow.Occupied)break;
            if(guard.Interrupted)break;
        }
        var trace=(await Js("trace")).Trim('"');
        bool folderPacket=name=="folderPacket"||name=="slowFolderPacket";
        bool simpleFolder=name=="folder"||name=="folderMotion"||name=="disabledAtFolder"||delayed&&!takeover||stall&&!lost;
        var expected=name=="deep"||name=="lateList"?"RCOX":simpleFolder?"FBA":folderPacket?"FRCOXBA":takeover||lost?"F":"";
        bool ok=trace==expected&&!guard.Interrupted&&LocalHidden()&&await Js("get('area').scrollTop===0")=="true";
        if(stall)ok&=offset>0&&observations>=2&&flow.T.Visited==0&&flow.T.Attempts==0;
        if(passive)ok&=flow.T.Pages==0&&await Js("list.scrollTop===0")=="true";
        else if(takeover)ok&=flow.T.Rounds==0&&flow.T.Pages==reload.PagesAtHandoff&&flow.T.SeenFolders==9&&
            await Js("inside&&selected===''&&list.scrollTop===0")=="true";
        else if(lost)ok&=flow.T.Rounds==0&&flow.T.Pages==pagesBefore&&flow.T.FolderReturnKey!=null&&
            await Js("inside&&selected===''&&list.scrollTop===0")=="true";
        else ok&=flow.T.Rounds>=1&&flow.T.Pages>=3;
        if(simpleFolder||folderPacket)ok&=flow.T.SeenFolders==9&&flow.T.LastSize==57&&await Js("!inside && selected==='会话1'")=="true";
        if(name=="disabledAtFolder")ok&=flow.T.Visited==0&&flow.T.Attempts==0;
        if(delayed){
            ok&=flow.T.Visited==0&&flow.T.Attempts==0&&(takeover||flow.T.Seen==66)&&
                await Js("!unexpectedMove&&!pendingFolder")=="true";
            if(takeover)ok&=reload.Gaps==1&&reload.MissingFrames>=2&&reload.RestoredFrames>=9&&await Js("enterMs>=1100&&leaveMs===0")=="true";
            else if(reload!=null)ok&=reload.Gaps==2&&reload.MissingFrames>=2&&!reload.Empty&&await Js("enterMs>=1100&&leaveMs>=1100")=="true";
            else ok&=await Js("enterMs>=2500&&leaveMs>=2200")=="true";
            Console.WriteLine("  {0} enter_ms={1} leave_ms={2} missing_frames={3} gaps={4} moved_while_waiting={5}",
                name,await Js("Math.round(enterMs)"),await Js("Math.round(leaveMs)"),reload==null?0:reload.MissingFrames,
                reload==null?0:reload.Gaps,await Js("unexpectedMove"));
        }
        if(name=="deep"||folderPacket||name=="lateList")ok&=flow.T.Confirmed==1&&flow.T.Visited==1;
        if(name=="slowFolderPacket")ok&=watch.ElapsedMilliseconds>=2100;
        if(name=="lateList")ok&=flow.T.Seen==58&&flow.T.LastSize==58;
        if(name=="eventStorm")ok&=flow.T.LastSize==58&&flow.T.HeadGapMs>0&&flow.T.PeakHeadMs>=flow.T.HeadGapMs;
        if(name=="virtual")ok&=flow.T.Seen==162&&flow.T.SeenMuted==81&&flow.T.LastSize==162;
        Console.WriteLine("{0} sweep-{1} trace={2} expected={3} seen={4} folder={5} rounds={6} turns={7} time_ms={8}",
            ok?"PASS":"FAIL",name,trace==""?"-":trace,expected==""?"-":expected,flow.T.Seen,flow.T.SeenFolders,flow.T.Rounds,flow.T.Pages,watch.ElapsedMilliseconds);
        flow.End();return ok;
    }
}
}

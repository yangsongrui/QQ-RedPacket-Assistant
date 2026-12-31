#if !CHAT_MOCK
#error Synthetic WebView2 testing only
#endif
using System;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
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
function packetCard(){trace+='C';get('pop').innerHTML='<button class=lucky-money-close-icon onclick=""dismissTest()"">×</button><div role=group><p>普通红包</p><button class=lucky-money__open-btn onclick=""openTest()"">开</button></div>';}
function openTest(){trace+='O';get('pop').innerHTML='<button class=lucky-money-close-icon onclick=""dismissTest()"">×</button><div role=group><p>已存入手机QQ钱包余额</p></div>';}
function dismissTest(){trace+='X';done=true;showChat(selected,false);draw(true);}
function count(){return inside?9:scene==='virtual'?162:58;}
function name(i){return inside?'子群'+i:'会话'+i;}
function folder(i){return !inside&&i===24&&['folder','folderPacket','noFolder','folderMotion'].includes(scene);}
function packet(i){return !done&&((!inside&&i===48&&['deep','lateList'].includes(scene))||(inside&&i===6&&scene==='folderPacket'));}
function clickItem(i){
 if(folder(i)){trace+='F';folderPage(true);return;}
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
  html+='<div role=group class=""recent-contact-item '+(selected==title?'recent-contact-item--selected':'')+'"" onclick=""clickItem('+i+')"" style=""top:'+(i*42)+'px""><div role=group class=item__content>'+(item?'<i role=img aria-label=""折叠标记""></i>':'')+'<span>'+title+'</span><span>10:06</span><span>'+(item?'5个群聊有新消息':packet(i)?'[QQ红包]':'一般消息')+'</span>'+(i%2===0?'<i class=no-disturb-icon role=img aria-label=""免打扰""></i>':'')+'</div></div>';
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
 get('head').innerHTML=on?'<div role=group class=list-back onclick=""trace+=\x27B\x27;folderPage(false)""><span>返回</span></div><span>群助手</span>':'';
 showChat('',false);dom.style.height=(42*count())+'px';list.scrollTop=0;draw(true);
}
function initSweep(test){
 scene=test;trace='';done=false;folderPage(test==='userFolder');
 if(!inside)showChat('会话1',false);
 draw(true);
 if(test==='unsafe')get('head').className='search-header';else get('head').className='';
}
let timer;
list.addEventListener('scroll',()=>{
 if(scene!=='lateList'){draw(false);return;}
 clearTimeout(timer);
 timer=setTimeout(()=>draw(false),230);
});
</script></body></html>";

    async Task<bool> SweepCase(string name){
        if(name=="virtual"){
            view.NavigateToString(SweepHtml);await Task.Delay(550);
        }
        await Js("initSweep('"+name+"')");await Task.Delay(120);
        bool frontMode=name=="visible"||name=="pause";
        var guard=new ChatGuard{Priority=true,MockFront=()=>frontMode?browser:new IntPtr(-10)};
        var cfg=new Options{Priority=true,Quiet=true,Protect=true,Follow=true,Words=true,Sweep=true,
            SweepVisible=name=="visible",Folders=name!="noFolder",ObserveOnly=name=="passive",Stopped=()=>!LocalHidden()};
        Action<string> log=s=>{if(verbose)Console.WriteLine("  "+s);};
        var flow=new WindowFlows(cfg,new DesktopActions(cfg.Stopped),log);
        var range=new RangeScan(cfg,log);
        var watch=Stopwatch.StartNew();
        bool passive=new[]{"passive","userFolder","pause","unsafe"}.Contains(name);
        int max=passive?4:90;
        for(int i=0;i<max;i++){
            if(!LocalHidden())throw new Exception("Mock is no longer hidden");
            await Task.Run(()=>{
                var p=Scanner.ReadOne(browser,true);
                if(p==null||p.Pid!=pid||!p.Recent||!p.Tray)throw new Exception("No synthetic list");
                var pages=guard.Select(new List<Surface>{p},guard.MockFront(),frontMode,IntPtr.Zero,watch.ElapsedMilliseconds).Where(Win.CanRead).ToList();
                if(verbose&&i==5&&Folders.Inside(p)&&pages.Count==1){
                    var q=Scanner.ReadOne(browser);q.Permit=pages[0].Permit;
                    var link=q.Elements.FirstOrDefault(n=>n.Has("list-back"));
                    Console.WriteLine("test: valid="+Win.CanUse(q)+" inside="+Folders.Inside(q)+" chat="+q.Chat+" role="+link.Role+" clickable="+link.Clickable+" live="+link.Live+" title="+Folders.Title(link)+" pick="+(Folders.Pick(q,FolderAction.Back,"")!=null)+" resolved="+(TrayAction.Resolve(q,link)!=null)+" rect="+link.R);
                }
                flow.Frame(pages,watch.ElapsedMilliseconds);range.Scan(pages,flow,watch.ElapsedMilliseconds);
                if(verbose)Console.WriteLine("n="+i+" rows="+flow.T.Rows+" seen="+flow.T.Seen+" rounds="+flow.T.Rounds+" status="+flow.T.RangeState);
            });
            await Task.Delay(63);
            if(!passive&&flow.T.Rounds>0&&!flow.Occupied)break;
            if(guard.Interrupted)break;
        }
        var trace=(await Js("trace")).Trim('"');
        var expected=name=="deep"||name=="lateList"?"RCOX":name=="folder"||name=="folderMotion"?"FBA":name=="folderPacket"?"FRCOXBA":"";
        bool ok=trace==expected&&!guard.Interrupted&&LocalHidden()&&await Js("get('area').scrollTop===0")=="true";
        if(passive)ok&=flow.T.Pages==0&&await Js("list.scrollTop===0")=="true";
        else ok&=flow.T.Rounds>=1&&flow.T.Pages>=3;
        if(name=="folder"||name=="folderPacket"||name=="folderMotion")ok&=flow.T.SeenFolders==9&&flow.T.LastSize==57&&await Js("!inside && selected==='会话1'")=="true";
        if(name=="deep"||name=="folderPacket"||name=="lateList")ok&=flow.T.Confirmed==1&&flow.T.Visited==1;
        if(name=="lateList")ok&=flow.T.Seen==58&&flow.T.LastSize==58;
        if(name=="virtual")ok&=flow.T.Seen==162&&flow.T.SeenMuted==81&&flow.T.LastSize==162;
        Console.WriteLine("{0} sweep-{1} trace={2} expected={3} seen={4} folder={5} rounds={6} turns={7} time_ms={8}",
            ok?"PASS":"FAIL",name,trace==""?"-":trace,expected==""?"-":expected,flow.T.Seen,flow.T.SeenFolders,flow.T.Rounds,flow.T.Pages,watch.ElapsedMilliseconds);
        flow.End();return ok;
    }
}
}

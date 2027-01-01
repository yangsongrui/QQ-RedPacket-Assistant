using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
namespace QQNative {
internal static class PatrolTests {
    static int count;
    static void Check(bool ok,string test){
        if(!ok)throw new Exception("PatrolTests "+test);
        Console.WriteLine("PASS "+test);
        count++;
    }
    static double Loaded(Surface p){return ListScroll.Loaded(p,ListScroll.Pane(p));}
    static void Coverage(){
        var reference=PatrolModel.Walk(160,817,19,4,600,false);
        Check(reference.Max==1200&&reference.P95==1140&&reference.Moves<=21&&reference.Covered==160,
            "Slow buffered patrol checks the head every two hops without making the round longer");
        var interest=PatrolModel.Walk(160,817,19,4,600,true);
        Check(interest.Max==1200&&interest.Covered==160&&interest.Moves==reference.Moves,
            "Hot detours cannot lengthen the head gap on a slow list");
        var fast=PatrolModel.Walk(160,817,19,4,95,false);
        Check(fast.Moves<=14&&fast.Max<=380&&fast.Covered==160,
            "A fully realized tail avoids another scroll and redundant signature wait");
        var narrow=PatrolModel.Walk(160,960,13,0,600,true);
        Check(narrow.Max==1200&&narrow.Moves==27&&narrow.Covered==160,
            "No assumed buffer on the fixed-stride route");
        foreach(int size in new[]{49,89,162,510,1000}){
            foreach(int height in new[]{561,722,805,962,1105}){
                int shown=(height+79)/80;
                foreach(int pace in new[]{95,250,310,600}){
                    var r=PatrolModel.Walk(size,height,shown+8,4,pace,true);
                    if(r.Covered!=size||pace>=300&&r.Max>2*pace)throw new Exception("Unexpected gap "+size+"/"+height+"/"+pace);
                }
            }
            Check(true,"No missing synthetic rows at five viewport heights and four render delays, rows="+size);
        }
        var p=PatrolModel.Page(160,0,800,19,0);
        Check(Math.Abs(Loaded(p)-1.9)<.00001,"Measure the full contiguous span below the head");
        var q=PatrolModel.Page(160,20.25,800,19,4);
        Check(Math.Abs(Loaded(q)-1.475)<.00001,"Do not count rows above a partially scrolled viewport");
        p.Rows.ElementAt(10).R=new Rectangle(20,848,380,80);
        Check(Loaded(p)==1,"A geometric gap after the viewport cancels the longer stride");
        p=PatrolModel.Page(160,0,800,19,0);
        p.Rows.ElementAt(10).Runtime=p.Rows.First().Runtime;
        Check(Loaded(p)==1,"Duplicate UI element identity is not contiguous coverage");
        p=PatrolModel.Page(160,0,800,19,0);
        p.Rows.ElementAt(10).Kids[0].Text="";p.Rows.ElementAt(10).Kids[1].Text="";
        Check(Loaded(p)==1,"An untitled buffered row does not count toward an extra step");
        p=PatrolModel.Page(160,0,800,19,0);
        p.Rows.ElementAt(10).Clickable=false;
        Check(Loaded(p)==1,"Inaccessible rows do not enlarge a jump");
        p=PatrolModel.Page(160,0,800,19,0);
        p.Permit.YieldInput=true;
        Check(Loaded(p)==1&&Loaded(p.WithPermit(null))==1,"Only a permitted priority snapshot can expand a step");
        var head=new HeadTiming();var totals=new Totals();
        head.Observe(0,6,0,totals);head.Observe(0,6,40,totals);head.Observe(50,6,640,totals);
        head.Observe(0,6,1240,totals);
        Check(totals.HeadGapMs==1200&&totals.PeakHeadMs==1200,"Head interval includes time out and back");
        head.Leave();head.Observe(0,6,1700,totals);head.Leave();head.Clear();head.Observe(0,6,6500,totals);
        Check(totals.HeadGapMs==460&&totals.PeakHeadMs==1200&&totals.Breakdown.Contains("1200"),
            "Takeover and inactive intervals cannot inflate the head peak");
    }
    static void Arbitration(){
        var cfg=FlowTests.Settings();cfg.Sweep=true;
        var io=new FlowTests.Recorder();
        var flow=new WindowFlows(cfg,io,delegate{});
        var range=new RangeScan(cfg,delegate{});
        var blank=new List<Surface>{FlowTests.Page()};
        flow.Frame(blank,0);range.Scan(blank,flow,0,changed:()=>true);
        Check(range.Recheck&&flow.T.Pages==0,"A change during a snapshot interrupts navigation");
        flow.Frame(blank,35);range.Scan(blank,flow,35,changed:()=>true);
        Check(!range.Recheck&&flow.T.Pages==0,"Continuous hints cannot defer two consecutive scans");
        var next=new List<Surface>{FlowTests.Page(previews:new[]{"next"})};
        flow.Frame(new List<Surface>{FlowTests.Page(previews:new[]{"missed"})},65);
        flow.Frame(next,1100);
        Check(flow.T.PreviewTimeout==1&&flow.Busy(next[0]),"A failed switch must not scroll past the next packet");
        flow.Frame(next,1140);
        Check(io.Trace=="Session Session"&&flow.T.Visited==2,"Fresh preview receives the next frame after switch timeout");
        io=new FlowTests.Recorder{FailOnce=Operation.Session};
        flow=new WindowFlows(cfg,io,delegate{});
        flow.Frame(next,0);flow.Frame(next,38);
        Check(io.Trace=="Session Session"&&flow.T.Visited==1&&!io.Invalid,"Pre-dispatch failure gets one fresh rebind before cooldown");
        io=new FlowTests.Recorder{FailOnce=Operation.Session,Delivered=true};
        flow=new WindowFlows(cfg,io,delegate{});
        flow.Frame(next,0);flow.Frame(next,80);flow.Frame(next,320);
        Check(io.Trace=="Session"&&flow.Busy(next[0]),"An uncertain call cannot be reissued immediately or navigated away from");
        io.FailOnce=Operation.Session;flow.Frame(next,375);flow.Frame(next,440);
        Check(!flow.Busy(next[0]),"An unavailable preview does not park the patrol forever");
        io=new FlowTests.Recorder();
        flow=new WindowFlows(cfg,io,delegate{});
        flow.Frame(new List<Surface>{FlowTests.Page("unconfirmed")},0);
        flow.Frame(next,2320);
        Check(flow.T.Unclear==1&&flow.Busy(next[0]),"The first frame after a missing wallet result is held for a recheck");
        flow.Frame(next,2360);
        Check(io.Trace=="Card Session"&&flow.T.Attempts==1&&flow.T.Confirmed==0,
            "Waiting for a late receipt never counts another attempt");
    }
    static void DelayedList(){
        var cfg=FlowTests.Settings();cfg.Sweep=true;
        var io=new FlowTests.Recorder();var flow=new WindowFlows(cfg,io,delegate{});
        var range=new RangeScan(cfg,delegate{});
        Action<long,bool,string> scan=(at,signal,text)=>{
            var pages=new List<Surface>{FlowTests.Page(previews:new[]{"other|"+text})};
            flow.Frame(pages,at);range.Scan(pages,flow,at,changed:()=>signal);
        };
        scan(0,true,"old");scan(35,false,"old");scan(80,false,"old");scan(145,false,"old");
        Check(range.Recheck&&flow.T.Pages==0&&io.Trace=="","Identical stale rows after one hint are checked in place");
        scan(150,false,"updated");
        Check(!range.Recheck&&io.Trace=="","A new preview without a packet releases the hold immediately");
        scan(200,true,"old");scan(420,false,"old");
        Check(!range.Recheck&&io.Trace=="","The stale list budget expires after 220 ms even on a slow client");
        scan(500,true,"old");
        for(int i=1;i<=9;i++)scan(500+i,false,"old");
        Check(!range.Recheck&&flow.T.Pages==0,"Repeated scans at the same location have a hard frame limit");
        scan(600,true,"old");scan(628,false,"old");scan(650,false,"[QQ红包]");
        Check(!range.Recheck&&io.Trace=="Session"&&flow.T.Visited==1&&!io.Invalid,
            "A real packet interrupts the stale list check on its first readable frame");
    }
    internal static int Run(){count=0;Coverage();Arbitration();DelayedList();return count;}
}
}

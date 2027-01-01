// Shared 1.4/1.5 benchmark, compiled separately from the application.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
namespace QQNative {
internal static class Timing {
    static int Burst(bool priority,bool cross,int delta){
        const int n=24;
        var cfg=FlowTests.Settings();cfg.Priority=priority;
        var io=new FlowTests.Recorder();
        var flow=new Flow(cfg,io,delegate{});
        int item=0,stage=cross?0:1,frames=0;
        var expected=new[]{"Session","Card","Open","Close"};
        while(item<n&&frames<1000){
            string title="room"+item;
            Surface p;
            if(stage==0)p=FlowTests.Page(title:"room"+(item-1),previews:new[]{title});
            else if(stage==1)p=FlowTests.Page("c"+item,title:cross?title:"fixed");
            else if(stage==2)p=FlowTests.Page(result:"open",title:cross?title:"fixed");
            else p=FlowTests.Page(result:"credit",title:cross?title:"fixed");
            int before=io.Events.Count;
            flow.Frame(new List<Surface>{p},frames*delta);frames++;
            if(io.Events.Count==before)continue;
            if(io.Invalid||io.Events.Count!=before+1||io.Events.Last()!=expected[stage])
                throw new Exception("Invalid route or duplicate command");
            if(++stage==4){item++;stage=cross?0:1;}
        }
        if(flow.T.Confirmed!=n||flow.T.Attempts!=n||io.Events.Count!=n*(cross?4:3))
            throw new Exception("Unexpected confirmation count");
        return frames;
    }
    static int Scroll(int rows){
        var plan=new PagePlan();double pos=0,view=1000.0/rows;
        int moves=0;
        for(int i=0;i<10000;i++){
            string stamp="frame"+i;long now=95L*i;
            double goal=plan.Next(pos,view,now,stamp,true);
            if(plan.Done)return moves;
            if(goal>=0){moves++;plan.Asked(goal,stamp,now);pos=goal;}
        }
        throw new Exception("No end of list");
    }
    static void Parse(){
        var rows=Enumerable.Range(0,40).Select(i=>"test"+i+"|"+(i%10==0?"[QQ红包]":"ordinary")).ToArray();
        var sample=FlowTests.Page(previews:rows);sample.Snapshot=true;
        if(Rules.Previews(sample).Count()!=4)throw new Exception("Preview mismatch");
        var values=new List<double>();
        for(int round=0;round<6;round++){
            var timer=Stopwatch.StartNew();
            for(int i=0;i<150;i++)if(Rules.Previews(sample).Count()!=4)throw new Exception("Invalid match count");
            timer.Stop();
            if(round>0)values.Add(timer.Elapsed.TotalMilliseconds/150);
        }
        values.Sort();
        Console.WriteLine("Measured preview parsing only (41 cached rows, 4 markers): median batch mean {0:F3} ms",values[2]);
    }
    static int Main(){
        try{
            Console.WriteLine("Simulated 24-card bursts, 1 fresh frame per step, no live QQ or network.");
            foreach(int step in new[]{16,42,105})foreach(string mode in new[]{"priority-same","priority-switch","guard-same"}){
                int frames=Burst(mode!="guard-same",mode=="priority-switch",step);
                Console.WriteLine("{0} {1}ms/frame: {2} frames, {3} simulated ms",mode,step,frames,(frames-1)*step);
            }
            foreach(int rows in new[]{10,100,500,1000,3000})
                Console.WriteLine("Page plan: {0} rows, 10 per view, stable after 95ms, {1} moves before end",rows,Scroll(rows));
#if WITH_PATROL
            PatrolModel.Report();
#endif
            Console.WriteLine("Timed scan period: {0} ms with a 22 ms scan and no notifications",
                22+Observer.Delay(true,true,true,1,false,22,22));
            Parse();return 0;
        }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
}
}

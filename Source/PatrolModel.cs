using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
namespace QQNative {
// Shared synthetic model for the command-line benchmark and regression tests.
// No real windows. A fixed, uniform population of arrivals is used to isolate
// time waiting for the top of the message list to be observable again.
internal sealed class PatrolModel {
    internal int Moves,Covered,P95,Max;
    internal static Surface Page(int count,double top,int height,int realized,int above){
        const int row=80;
        var root=new Node("root","","Window",false);
        var list=root.Add(new Node("recent-contact-list q-scroll-view","","Pane",false){
            R=new Rectangle(20,40,380,height),Runtime="list"});
        int first=Math.Max(0,Math.Min(count-realized,(int)Math.Floor(top)-above));
        int offset=(int)Math.Round(top*row);
        for(int i=first;i<Math.Min(count,first+realized);i++){
            var rect=new Rectangle(20,40+row*i-offset,380,row);
            bool visible=rect.IntersectsWith(list.R);
            var item=list.Add(new Node("recent-contact-item","","Group",true){
                R=rect,Live=visible,Offscreen=!visible,Runtime="r"+i});
            item.Add(new Node("","row"+i,"Text",false));
            item.Add(new Node("","ordinary","Text",false));
        }
        var p=new Surface(root){Snapshot=true,Tray=true,H=(IntPtr)7,Pid=55};
        p.Permit=new ChatPermit{Target=p.H,ProcessId=p.Pid,MainPriority=true,Reserved=new HashSet<string>()};
        return p;
    }
    internal static PatrolModel Walk(int rows,int height,int realized,int above,int ms,bool hot){
        var plan=new PagePlan();
        double visible=height/80.0,view=visible*100/rows,pos=0;
        var seen=new HashSet<string>();
        var heads=new List<int>();
        int moves=0;
        for(int i=0;i<rows*4;i++){
            int now=i*ms;
            if(pos==0)heads.Add(now);
            var p=Page(rows,(rows-visible)*pos/100,height,realized,above);
            foreach(var row in p.Rows)seen.Add(row.Runtime);
            var list=ListScroll.Pane(p);
            if(!ListScroll.Filled(p,list))throw new Exception("Incomplete model viewport");
            string signature=VisitCounts.Signature(p);
            Func<double,double> extra=hot?(Func<double,double>)(resume=>resume<50?89:11):null;
#if OLD_PATROL
            double next=plan.Next(pos,view,now,signature,true,extra);
#else
            double next=plan.Next(pos,view,now,signature,true,extra,above>0?ListScroll.Loaded(p,list):1);
#endif
            if(plan.Done){
                if(next!=0||seen.Count!=rows)throw new Exception("Lost part of the list");
                heads.Add(now+ms);
                var gaps=heads.Skip(1).Select((x,k)=>x-heads[k]).ToArray();
                // Sample arrivals in 1 ms bins from each visit to the next.
                var waits=gaps.SelectMany(g=>Enumerable.Range(0,g)).OrderBy(x=>x).ToArray();
                return new PatrolModel{Moves=moves,Covered=seen.Count,Max=gaps.Max(),P95=waits[waits.Length*95/100]};
            }
            if(next>=0){plan.Asked(next,signature,now);pos=next;moves++;}
        }
        throw new Exception("Patrol failed to reach the end");
    }
    internal static void Report(){
        Console.WriteLine("Model only: 160 chats, ms/hop includes rendering. P95 and max head gaps exclude network, folder, user and wallet time.");
        foreach(int delay in new[]{95,600,1000})foreach(bool hot in new[]{false,true})
            foreach(int height in new[]{960,817}){
                bool buffered=height==817;
                var result=Walk(160,height,buffered?19:13,buffered?4:0,delay,hot);
                Console.WriteLine("{0}px viewport, {1} realized, {2}ms/hop, hot={3}: {4} moves before end, {5}/160, P95 wait {6}ms, max head gap {7}ms",
                    height,buffered?19:13,delay,hot,result.Moves,result.Covered,result.P95,result.Max);
            }
    }
}
}

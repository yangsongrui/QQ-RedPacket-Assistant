using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using Accessibility;
namespace QQNative {
// For the tray, a permitted main window or a verified background chat. The targets are chosen by UI Automation, then
// correlated with a unique MSAA object in QQ's own renderer. This path never
// falls back to a simulated click, keyboard operation or UIA Invoke.
internal static class TrayAction {
    delegate bool ChildVisitor(IntPtr child,IntPtr state);
    [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr parent,ChildVisitor cb,IntPtr state);
    [DllImport("oleacc.dll")] static extern int AccessibleObjectFromWindow(IntPtr h,uint id,ref Guid iid,[MarshalAs(UnmanagedType.Interface)]out IAccessible root);
    [DllImport("oleacc.dll")] static extern int WindowFromAccessibleObject([MarshalAs(UnmanagedType.Interface)]IAccessible item,out IntPtr host);
    [DllImport("oleacc.dll")] static extern int AccessibleChildren([MarshalAs(UnmanagedType.Interface)]IAccessible parent,int start,int count,[Out,MarshalAs(UnmanagedType.LPArray,SizeParamIndex=2)]object[] children,out int received);
    static readonly string[] verbs={"click","press","单击","点击","按下"};
    static bool SameRect(Rectangle r,Rectangle q){
        return Math.Abs(r.Left-q.Left)<=2&&Math.Abs(r.Top-q.Top)<=2&&Math.Abs(r.Width-q.Width)<=3&&Math.Abs(r.Height-q.Height)<=3;
    }
    static Rectangle Rect(IAccessible a){
        int x,y,w,h;a.accLocation(out x,out y,out w,out h,0);
        return new Rectangle(x,y,w,h);
    }
    static bool Matches(IAccessible a, Node target) {
        if(!SameRect(Rect(a),target.R))return false;
        var action=(a.get_accDefaultAction(0)??"").Trim();
        bool select=(target.Has("recent-contact-item")||Rules.IsPacketNode(target)||target.Has("password-luckymoney-tip")||
            target.Has("list-back")&&target.All().Any(x=>x.Role=="Text"&&x.Text=="返回"))&&target.Role=="Group"&&
            (String.Equals(action,"select",StringComparison.OrdinalIgnoreCase)||action=="选择");
        if(!select&&!verbs.Contains(action,StringComparer.OrdinalIgnoreCase))return false;
        if((Convert.ToInt32(a.get_accState(0)) & 1)!=0)return false;
        int role=Convert.ToInt32(a.get_accRole(0));
        if(role==30 || role==42 || role==33 || role==12)return false; // link, text, list, menu item
        var name=(a.get_accName(0)??"").Trim();
        return target.Text.Length==0 || name==target.Text;
    }
    static bool HasTitle(IAccessible a,string title,int depth,ref int budget){
        if(a==null||depth>12||--budget<0)return false;
        if((a.get_accName(0)??"").Trim()==title)return true;
        int n=a.accChildCount;
        if(n<1||n>60)return false;
        object[] els=new object[n];int got;
        if(AccessibleChildren(a,0,n,els,out got)!=0||got!=n)return false;
        foreach(var child in els)if(HasTitle(child as IAccessible,title,depth+1,ref budget))return true;
        return false;
    }
    sealed class MatchSet {
        internal readonly List<IAccessible> Hits=new List<IAccessible>();
        int count;
        internal bool Failed,Buffered;
        internal void Visit(IAccessible a,Node target,int depth) {
            if(a==null||Hits.Count>1||Failed)return;
            if(depth>38||++count>1300){Failed=true;return;}
            var r=Rect(a);
            if(depth>1&&r.Width>0&&r.Height>0) {
                var center=Win.Center(target.R);
                if(Buffered ? center.X<r.Left||center.X>=r.Right : !r.Contains(center))return;
            }
            if(SameRect(r,target.R)&&Matches(a,target)) Hits.Add(a);
            int children=a.accChildCount;
            if(children==0)return;
            if(children<0||children>700){Failed=true;return;}
            object[] entries=new object[children];int received;
            if(AccessibleChildren(a,0,children,entries,out received)!=0||received!=children){Failed=true;return;}
            for(int i=0;i<received;i++){
                var el=entries[i] as IAccessible; if(el==null)continue;
                Visit(el,target,depth+1);
            }
        }
    }
    internal static IAccessible Resolve(Surface s,Node target) {
        return MatchRenderer(s,target,false);
    }
    internal static IAccessible ScrollAnchor(Surface s,Node target){
        if(target==null||!target.Live||!target.Has("recent-contact-item")||s.Permit==null||!s.Permit.MainPriority)return null;
        return MatchRenderer(s,target,true);
    }
    static IAccessible MatchRenderer(Surface s,Node target,bool onlyToScroll) {
        if(s==null||!s.Silent||!s.Available(target)||!target.Clickable||target.R.IsEmpty||target.Role=="Hyperlink"||target.Role=="Edit")return null;
        bool row=target.Has("recent-contact-item");
        if(!(onlyToScroll?Win.CanRead(s):Win.CanUse(s))||!row&&!s.Root.R.Contains(Win.Center(target.R)))return null;
        var renderers=new List<IntPtr>();
        EnumChildWindows(s.H,delegate(IntPtr ch,IntPtr state){
#if CHAT_MOCK
            if(s.Permit!=null&&ch==s.Permit.Guard.MockRenderer&&Win.Owner(ch)==s.Pid){renderers.Add(ch);return true;}
#endif
            if(Win.Owner(ch)==s.Pid&&Win.Class(ch)=="Chrome_RenderWidgetHostHWND")renderers.Add(ch);
            return true;
        },IntPtr.Zero);
        if(renderers.Count!=1)return null;
        IAccessible root;var iid=typeof(IAccessible).GUID;
        if(AccessibleObjectFromWindow(renderers[0],0xfffffffc,ref iid,out root)!=0||root==null)return null;
        var results=new MatchSet{Buffered=row&&(s.BufferedRow(target)||!s.Root.R.Contains(Win.Center(target.R)))};
        results.Visit(root,target,0);
        if(results.Failed||results.Hits.Count!=1)return null;
        // An unrelated native child button may have a compatible verb and the
        // same rectangle but activate its parent. Bind to the renderer as well.
        {
            IntPtr host;
            if(WindowFromAccessibleObject(results.Hits[0],out host)!=0||host==IntPtr.Zero||Win.Owner(host)!=s.Pid)return null;
            bool expected=host==renderers[0]||host==s.H;
#if CHAT_MOCK
            if(s.Permit!=null&&s.Permit.Guard.MockRenderer==renderers[0]&&Win.GetAncestor(host,2)==s.H&&
                Win.Class(host).StartsWith("WindowsForms10.BUTTON."))expected=true;
            if(!expected&&Environment.GetEnvironmentVariable("CHAT_TEST_DIAGNOSTICS")=="1")
                Console.WriteLine("Fixture rejected MSAA host class="+Win.Class(host));
#endif
            if(!expected)return null;
        }
        if(row) {
            var first=target.All().FirstOrDefault(n=>n.Role=="Text"&&n.Text.Length>0);
            int budget=120;
            if(first==null||!HasTitle(results.Hits[0],first.Text,0,ref budget))return null;
        }
        return results.Hits[0];
    }
    internal static bool Execute(Surface s,Node target,Func<bool> abort,Action dispatch,Func<bool> finalCheck=null) {
        if(abort()||!s.Silent)return false;
        if((target.Has("send-msg")||target.Has("password-luckymoney-tip"))&&
           (finalCheck==null||!s.Tray||s.Permit==null||!s.Permit.MainPriority||s.Permit.Detached||s.Permit.InQQ))return false;
        var found=Resolve(s,target);
        if(found==null||abort()||!Matches(found,target)||!Win.CanUse(s))return false;
        // Recheck the original UI Automation node to reject recycled list rows.
        if(!Scanner.CurrentNode(s,target,true))return false;
        if(target.Has("recent-contact-item")) {
            var texts=target.All().Where(n=>n.Role=="Text"&&n.Text.Length>0).ToList();
            if(texts.Count<2||texts.Count>24||texts.Any(t=>t.El==null||(t.El.Current.Name??"").Trim()!=t.Text))return false;
        }
        if(finalCheck!=null&&!finalCheck())return false;
        if(abort()||!Win.CanUse(s))return false;
        dispatch();
        try{found.accDoDefaultAction(0);}
        finally{if(s.Permit!=null)s.Permit.Guard.AfterAction(s.Permit);}
        return true;
    }
}
}

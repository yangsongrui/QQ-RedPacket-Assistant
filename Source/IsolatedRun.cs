// Test launcher. Creates one temporary desktop only for the bundled mock, never
// switches the user's desktop, never starts QQ and accepts no executable/URL arguments.
using System;
using System.Runtime.InteropServices;
using System.IO;
using System.Text;
using System.ComponentModel;
internal static class IsolatedRun {
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]struct StartInfo{
   public int size; public string reserved,desktop,title;
   public uint x,y,width,height,cx,cy,fill,flags;
   public short show,resLen;public IntPtr res2,hIn,hOut,hErr;
 }
 [StructLayout(LayoutKind.Sequential)]struct ProcInfo{public IntPtr process,thread;public int pid,tid;}
 [DllImport("user32.dll",SetLastError=true,CharSet=CharSet.Unicode)]static extern IntPtr CreateDesktop(string name,string dev,IntPtr mode,uint flags,uint access,IntPtr security);
 [DllImport("user32.dll",SetLastError=true)]static extern bool CloseDesktop(IntPtr desktop);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern bool CreateProcess(string name,StringBuilder command,IntPtr psa,IntPtr tsa,bool inherit,uint mode,IntPtr env,string cwd,ref StartInfo start,out ProcInfo proc);
 [DllImport("kernel32.dll")]static extern uint WaitForSingleObject(IntPtr handle,uint ms);
 [DllImport("kernel32.dll")]static extern bool GetExitCodeProcess(IntPtr process,out uint code);
 [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr handle);
 static int Main(){
    string folder=AppDomain.CurrentDomain.BaseDirectory;
    string mock=Path.Combine(folder,"ChatFixture.exe");
    if(!File.Exists(mock))throw new FileNotFoundException("Build the local mock first.");
    string label="ChatFixture_"+Guid.NewGuid().ToString("N");
    IntPtr desk=CreateDesktop(label,null,IntPtr.Zero,0,0xc7,IntPtr.Zero);
    if(desk==IntPtr.Zero)throw new Win32Exception();
    try{
        StartInfo info=new StartInfo{size=Marshal.SizeOf(typeof(StartInfo)),desktop=label};
        ProcInfo worker;
        if(!CreateProcess(mock,new StringBuilder("\""+mock+"\" "+label),IntPtr.Zero,IntPtr.Zero,false,0x08000000,IntPtr.Zero,folder,ref info,out worker))throw new Win32Exception();
        try{
            uint status=WaitForSingleObject(worker.process,95000),code;
            string f=Path.Combine(folder,"MockResults.txt");
            if(File.Exists(f))Console.Write(File.ReadAllText(f));
            if(status!=0||!GetExitCodeProcess(worker.process,out code)){Console.WriteLine("Mock timed out or unavailable.");return 1;}
            return (int)code;
        }finally{CloseHandle(worker.thread);CloseHandle(worker.process);}
    }finally{CloseDesktop(desk);}
 }
}

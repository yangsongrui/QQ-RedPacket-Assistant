using System;

namespace QQNative {
// Synthetic settings only. Never open the user's settings directory.
internal static class SettingsTests {
    internal static int Run(){
        int count=0;
        Action<bool,string> check=delegate(bool ok,string name){
            if(!ok)throw new InvalidOperationException("Settings: "+name);
            Console.WriteLine("PASS settings "+name);
            count++;
        };
        var d=new LocalSettings();
        check(d.Quiet&&!d.Protect&&d.Follow&&!d.SkipFirst&&!d.Words&&!d.Play&&!d.Priority&&
            d.Wide&&!d.Always&&!d.Nested&&d.InputMode==1,"conservative defaults with pause on input");
        // Cover every combination, including dormant selections and unsafe
        // contradictory combinations that must be rejected as a whole.
        int accepted=0,rejected=0;
        bool invalid;
        for(int mode=0;mode<=2;mode++)for(int bits=0;bits<1024;bits++){
            var s=new LocalSettings{
                Quiet=(bits&1)!=0,Protect=(bits&2)!=0,Follow=(bits&4)!=0,SkipFirst=(bits&8)!=0,
                Words=(bits&16)!=0,Play=(bits&32)!=0,Priority=(bits&64)!=0,Wide=(bits&128)!=0,
                Always=(bits&256)!=0,Nested=(bits&512)!=0,InputMode=mode};
            bool bad=s.Protect&&!s.Quiet||s.Play&&s.Quiet||s.Priority&&(!s.Protect||!s.Follow);
            var restored=LocalSettings.Parse(s.Serialize(),out invalid);
            if(invalid!=bad||restored.Serialize()!=(bad?d:s).Serialize())
                throw new InvalidOperationException("Settings round trip failed at "+bits+"/"+mode);
            if(bad)rejected++;else accepted++;
        }
        check(accepted==864&&rejected==2208,"all 3072 option combinations and dependencies");
        var selected=new LocalSettings{Protect=true,Priority=true,SkipFirst=true,Words=true,Always=true,Nested=true,InputMode=0};
        string sample=selected.Serialize();
        var migrated=LocalSettings.Parse("\uFEFF"+sample.Replace("\n","\r\n"),out invalid);
        check(!invalid&&sample==migrated.Serialize(),"UTF-8 BOM and Windows line endings");
        string[] damagedCases={null,"",sample.Substring(0,48),sample.Replace("words=1","words=0"),
                sample.Replace("play=0","play=no"),sample.Replace("wide=1","words=1"),sample.Replace("format=1","format=2"),
                sample+"start=1\n",new string('x',1025),new LocalSettings{InputMode=3}.Serialize(),
                new LocalSettings{InputMode=-1}.Serialize()};
        int detected=0;
        foreach(string damaged in damagedCases){
            var clean=LocalSettings.Parse(damaged,out invalid);
            if(invalid&&clean.Serialize()==d.Serialize())detected++;
        }
        check(detected==damagedCases.Length,"corrupt, truncated, duplicate, unknown and out-of-range data rejected");
        return count;
    }
}
}

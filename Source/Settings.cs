using System;
using System.IO;
using System.Text;

namespace QQNative {
// This allowlist is deliberately independent of Options, the active run and
// the UI text. No session, window, conversation or authorization is persisted.
public sealed class LocalSettings {
    public bool Quiet {get;set;}
    public bool Protect {get;set;}
    public bool Follow {get;set;}
    public bool SkipFirst {get;set;}
    public bool Words {get;set;}
    public bool Play {get;set;}
    public bool Priority {get;set;}
    public bool Wide {get;set;}
    public bool Always {get;set;}
    public bool Nested {get;set;}
    public bool TopOnly {get;set;}
    public bool InlineWords {get;set;}
    public int InputMode {get;set;}
    public LocalSettings(){Quiet=Follow=Wide=true;InputMode=1;}

    public static string DefaultPath {
        get {
            try {
                string root=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                return String.IsNullOrEmpty(root)?null:Path.Combine(root,"QQNative","settings.ini");
            } catch(Exception){return null;}
        }
    }
    const int Limit=1024;
    static readonly string[] Keys={"quiet","protect","follow","skipFirst","words","play","priority","wide","always","nested"};
    static readonly UTF8Encoding Utf8=new UTF8Encoding(false,true);
    bool Valid {
        get {
            // Disabled sweep preferences can stay checked until re-enabled.
            return InputMode>=0&&InputMode<=2&&(!Protect||Quiet)&&(!Play||!Quiet)&&(!Priority||(Quiet&&Protect&&Follow))&&
                (!TopOnly||!Wide&&!Always&&!Nested)&&(!InlineWords||Words&&Priority&&Quiet&&Protect&&Follow);
        }
    }
    // Adler-32 catches accidental edits even when a damaged bit is still 0 or
    // 1. It is not authentication. Automatic mode always needs confirmation.
    static string Check(string s){
        uint a=1,b=0;
        foreach(byte part in Utf8.GetBytes(s)){a=(a+part)%65521;b=(b+a)%65521;}
        return ((b<<16)|a).ToString("x8");
    }
    internal string Serialize(){
        bool[] values={Quiet,Protect,Follow,SkipFirst,Words,Play,Priority,Wide,Always,Nested};
        // Preserve the exact 1.5.0-1.5.2 format until the new mode is chosen.
        bool extended=TopOnly||InlineWords;
        var buffer=new StringBuilder(extended?"[QQNative]\nformat=2\n":"[QQNative]\nformat=1\n");
        for(int i=0;i<values.Length;i++)buffer.Append(Keys[i]).Append(values[i]?"=1\n":"=0\n");
        buffer.Append("inputMode=").Append(InputMode).Append('\n');
        if(extended)buffer.Append(TopOnly?"topOnly=1\n":"topOnly=0\n").Append(InlineWords?"inlineWords=1\n":"inlineWords=0\n");
        string payload=buffer.ToString();
        return payload+"check="+Check(payload)+"\n";
    }
    internal static LocalSettings Parse(string data,out bool invalid){
        invalid=true;
        if(data==null||data.Length>Limit)return new LocalSettings();
        if(data.StartsWith("\uFEFF",StringComparison.Ordinal))data=data.Substring(1);
        data=data.Replace("\r\n","\n");
        string[] rows=data.Split('\n');
        bool extended=rows.Length==Keys.Length+7;
        if(!extended&&rows.Length!=Keys.Length+5)return new LocalSettings();
        string modeRow=rows[Keys.Length+2];
        if(modeRow.Length!="inputMode=0".Length)return new LocalSettings();
        int mode=modeRow[modeRow.Length-1]-'0';
        var v=new bool[Keys.Length];
        for(int i=0;i<Keys.Length;i++)v[i]=rows[i+2]==Keys[i]+"=1";
        var result=new LocalSettings{Quiet=v[0],Protect=v[1],Follow=v[2],SkipFirst=v[3],Words=v[4],
            Play=v[5],Priority=v[6],Wide=v[7],Always=v[8],Nested=v[9],InputMode=mode,
            TopOnly=extended&&rows[Keys.Length+3]=="topOnly=1",InlineWords=extended&&rows[Keys.Length+4]=="inlineWords=1"};
        // Full canonical comparison rejects extra fields, invalid values,
        // missing rows, duplicates, unknown formats and mismatched checksums.
        if(!result.Valid||data!=result.Serialize())return new LocalSettings();
        invalid=false;
        return result;
    }
    public static LocalSettings Load(string path,out bool invalid){
        invalid=false;
        try {
            using(var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete)){
                if(input.Length>Limit){invalid=true;return new LocalSettings();}
                using(var reader=new StreamReader(input,Utf8,false))return Parse(reader.ReadToEnd(),out invalid);
            }
        } catch(FileNotFoundException){} catch(DirectoryNotFoundException){}
        catch(Exception){invalid=true;}
        return new LocalSettings();
    }
    public bool Save(string path){
        if(!Valid||String.IsNullOrEmpty(path))return false;
        string temp=null;
        try {
            path=Path.GetFullPath(path);
            string folder=Path.GetDirectoryName(path);
            Directory.CreateDirectory(folder);
            string candidate=Path.Combine(folder,"settings."+Guid.NewGuid().ToString("N")+".tmp");
            byte[] bytes=Utf8.GetBytes(Serialize());
            using(var output=new FileStream(candidate,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                temp=candidate;
                output.Write(bytes,0,bytes.Length);
                output.Flush(true);
            }
            if(File.Exists(path))File.Replace(temp,path,null);
            else File.Move(temp,path);
            temp=null;
            return true;
        } catch(Exception){return false;}
        finally {if(temp!=null)try{File.Delete(temp);}catch(Exception){}}
    }
}
}

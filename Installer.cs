// Install a new, single-member script overlay and an explicitly loaded Lua extension.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices;

internal partial class Patch {
    const string Stem="Databases_PC_Main_";
    const string Member="data/dbtool/lua/controlmanager_0.lua";
    const string Module="CouncilTiming.dll", Receipt="CouncilTiming.state";
    const string Owned="CouncilTiming/1\n";
    const int MaxPack=256*1024*1024;

    [DllImport("user32.dll")]
    static extern int GetKeyboardLayoutList(int count,[Out] IntPtr[] layouts);
    static string KeyboardNote() {
        try {
            int count=GetKeyboardLayoutList(0,null);
            if(count<=0) return Local("\n未能读取键盘布局，游戏启动时会重新检查。","\nUnable to read the keyboard layouts. The game will check again at startup.");
            var layouts=new IntPtr[count];
            int got=GetKeyboardLayoutList(count,layouts);
            if(got<=0) return Local("\n未能读取键盘布局，游戏启动时会重新检查。","\nUnable to read the keyboard layouts. The game will check again at startup.");
            bool chinese=false,english=false;
            for(int i=0;i<got;i++) {
                long lang=layouts[i].ToInt64() & 0x3ff;
                if(lang==4) chinese=true;
                if(lang==9) english=true;
            }
            if(chinese && !english) return Local("\n未检测到英语键盘。自动切到 ENG 需要先在 Windows 添加英语键盘。其他功能可正常使用。","\nNo English keyboard layout was found. Add an English keyboard in Windows to enable automatic switching. Other patch features will still work.");
        } catch(Exception) {return Local("\n暂时无法核对键盘布局，游戏启动时会重新检查。","\nCould not inspect the keyboard layouts. The game will check again at startup.");}
        return "";
    }

    static string Run(bool restore,Action<int> progress) {
        RootCheck();
        FileStream lease;
        try { lease=File.Open(Resolve(Marker), FileMode.Open, FileAccess.Read, FileShare.None); }
        catch (IOException) { throw new IOException(Local("请先退出《议会》，再重试。","Please exit The Council before trying again.")); }
        using (lease) {
            using (var data=File.Open(Resolve("Data/Packages/"+Stem+"0.cpk"),FileMode.Open,FileAccess.Read,FileShare.Read))
                return Transact(restore,progress)+(restore?"":KeyboardNote());
        }
    }
    static byte[] GetBlob(string name) {
        using (var s=Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
        using (var mem=new MemoryStream()) { s.CopyTo(mem); return mem.ToArray(); }
    }
    static byte[] ReadFile(string path, int max) {
        Plain(path,false);
        using(var f=File.OpenRead(path)) {
            Check(f.Length>0 && f.Length<=max,Local("资源文件异常 ","Invalid resource file: ")+Path.GetFileName(path));
            var raw=new BinaryReader(f).ReadBytes((int)f.Length);
            Check(raw.Length==f.Length,Local("未能读取完整文件","Could not read the complete file."));
            return raw;
        }
    }
    static string Archive(string dir,int i) {
        return Path.Combine(dir,Stem+i.ToString(CultureInfo.InvariantCulture)+".cpk");
    }
    static int LastSlot(string dir) {
        var slots=new HashSet<int>();
        foreach(string file in Directory.EnumerateFileSystemEntries(dir,Stem+"*.cpk*",SearchOption.TopDirectoryOnly)) {
            var m=Regex.Match(Path.GetFileName(file),@"\ADatabases_PC_Main_([0-9]+)\.cpk(h?)\z",
                              RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
            if(!m.Success) continue;
            Plain(file,false);
            int slot;
            Check(Int32.TryParse(m.Groups[1].Value,out slot) && slot.ToString(CultureInfo.InvariantCulture)==m.Groups[1].Value,
                Local("数据库包编号异常","Invalid database package index."));
            if(m.Groups[2].Length>0) { Check(slot==0,Local("发现额外的数据库包头，已停止。","An additional database package header was found. Installation was stopped.")); continue; }
            Check(slots.Add(slot),Local("数据库包编号重复","Duplicate database package index."));
        }
        for(int i=0;i<slots.Count;i++) Check(slots.Contains(i),Local("数据库包编号不连续，请检查其他模组。","Database package indices are not contiguous. Check other mods."));
        Check(slots.Count>0,Local("缺少数据库","No database packages were found."));
        return slots.Count-1;
    }
    static byte[] MakeOverlay(string dir,int last) {
        CouncilArchive primary=null;
        int found=0;
        for(int i=0;i<=last;i++) {
            var pkg=new CouncilArchive(ReadFile(Archive(dir,i),MaxPack));
            if(i==0) primary=pkg;
            foreach(string name in pkg.Names) {
                if(String.Equals(name.Replace('\\','/'),Member,StringComparison.OrdinalIgnoreCase)) {
                    Check(i==0 && name==Member && ++found==1,Local("已有模组修改了同一启动脚本，已停止。","Another mod has modified the same startup script. Installation was stopped."));
                }
            }
        }
        Check(found==1,Local("找不到兼容的控制管理脚本。","The compatible control-management script could not be found."));
        byte[] src=primary.Read(Member);
        string text=System.Text.Encoding.GetEncoding(28591).GetString(src);
        Check(src.Length>0 && src[0]!=27 && text.IndexOf('\0')<0 && !text.Contains("CouncilTiming")
            && Regex.IsMatch(text,@"(?s)\bif\s*\(\s*not\s+ControlManagerLua\.IsInit\s*\)\s*then\s*ControlManagerLua:Init\(\)\s*;?\s*end\s*\z"),
            Local("此版本的启动脚本结构不兼容，已停止。","The startup script structure in this game version is not supported. Installation was stopped."));
        using(var buf=new MemoryStream()) {
            buf.Write(src,0,src.Length);
            buf.WriteByte(13); buf.WriteByte(10);
            byte[] code=GetBlob("Startup");
            buf.Write(code,0,code.Length);
            return primary.Overlay(new Dictionary<string,byte[]> {{Member,buf.ToArray()}},MaxPack);
        }
    }
    static byte[] Record(int number,byte[] dll,byte[] pack) {
        return Utf.GetBytes(Owned+number.ToString(CultureInfo.InvariantCulture)+"\n"+Sum(dll)+"\n"+Sum(pack));
    }
    static List<Op> Prepare(bool restore) {
        var ops=new List<Op>();
        string dir=Path.GetDirectoryName(Resolve("Data/Packages/"+Stem+"0.cpk"));
        string state=Path.Combine(Root,Receipt), dll=Path.Combine(Root,Module);
        int last=LastSlot(dir);
        byte[] oldDll=null, oldPackage=null, oldRecord=null;
        bool installed=Any(state);
        int slot=last+1;
        if(installed) {
            oldRecord=ReadFile(state,512);
            string[] fields=Utf.GetString(oldRecord).Split('\n');
            Check(fields.Length==4 && fields[0]=="CouncilTiming/1" &&
                Int32.TryParse(fields[1], out slot) && slot>=1,Local("安装记录异常，未改动任何文件。","The installation record is invalid. No files were changed."));
            Check(slot==last,Local("兼容包缺失或还有更新的叠加包，请先核对或撤回后装的模组。","The compatibility overlay is missing or another overlay was installed after it. Check or remove the later overlay first."));
            oldDll=ReadFile(dll,1024*1024);
            oldPackage=ReadFile(Archive(dir,slot),MaxPack);
            Check(Utf.GetString(oldRecord)==Utf.GetString(Record(slot,oldDll,oldPackage)),
                Local("兼容补丁文件已被改动，保留现有文件。","The compatibility patch files have been modified. Existing files were left untouched."));
            var checkPack=new CouncilArchive(oldPackage);
            Check(checkPack.Contains(Member) && System.Text.Encoding.ASCII.GetString(checkPack.Read(Member)).Contains("CouncilTiming.dll"),
                Local("包内容不属于本补丁。","The package does not belong to this patch."));
        } else {
            Check(!Any(dll),Local("已有同名模块但缺少安装记录，未改动任何文件。","A module with the same name already exists, but no installation record was found. No files were changed."));
            if(restore) return ops;
        }
        string path=Archive(dir,slot);
        if(restore) {
            ops.Add(new Op(path,oldPackage,null));
            ops.Add(new Op(dll,oldDll,null));
            ops.Add(new Op(state,oldRecord,null));
        } else {
            byte[] module=GetBlob("Timer"), pack=MakeOverlay(dir,slot-1);
            byte[] record=Record(slot,module,pack);
            if(installed && Utf.GetString(record)==Utf.GetString(oldRecord)) return ops;
            ops.Add(new Op(dll,oldDll,module));
            ops.Add(new Op(path,oldPackage,pack));
            ops.Add(new Op(state,oldRecord,record));
        }
        return ops;
    }
}

// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Text;
using System.Linq;

namespace AmericasLauncher.Services;
internal static class TrainerLanguageImport
{
    private static void SafeFolder(string path)
    {
        for(DirectoryInfo? d=new DirectoryInfo(path);d!=null;d=d.Parent)
            if(d.Exists && ((d.Attributes&FileAttributes.ReparsePoint)!=0 || d.LinkTarget!=null))throw new IOException("Linked directories are not supported.");
    }
    private static void SafeFile(string f)
    {
        var info=new FileInfo(f);
        if(info.Exists && ((info.Attributes&FileAttributes.ReparsePoint)!=0 || info.LinkTarget!=null))throw new IOException("Linked files are not supported.");
    }
    internal static int Apply(string root,string file)
    {
        root=Path.GetFullPath(root);
        if(!Directory.Exists(root)||!Path.GetFileName(root).Equals("mods",StringComparison.OrdinalIgnoreCase))throw new IOException("Choose an existing mods folder.");
        SafeFolder(root);
        if(!File.Exists(Path.Combine(root,"vicex.dll"))||!Directory.Exists(Path.Combine(root,"vicex")))throw new IOException("Install the original trainer first.");
        SafeFile(file);
        if(new FileInfo(file).Length>1024*1024)throw new IOException("Language file exceeds 1 MiB.");
        byte[] data=File.ReadAllBytes(file);
        if(data.Length>1024*1024)throw new IOException("Language file exceeds 1 MiB.");
        string text=new UTF8Encoding(false,true).GetString(data).TrimStart('\uFEFF');
        if(text.Contains('\0'))throw new IOException("Invalid text.");
        string[] lines=text.Split('\n');
        if(!lines.Any(x=>x.Trim()=="language: العربية"))throw new IOException("Select an Arabic dictionary with the language header.");
        int count=lines.Count(x=>x.Contains(" = "));
        if(count<100)throw new IOException("Arabic dictionary is incomplete.");
        var dir=Path.Combine(root,"vicex","lang");SafeFolder(dir);Directory.CreateDirectory(dir);
        var dest=Path.Combine(dir,"ar.txt");SafeFile(dest);
        string nonce=Guid.NewGuid().ToString("N");
        var staged=Path.Combine(dir,".ibra-"+nonce+".tmp");var backup=Path.Combine(dir,"ar.txt."+nonce+".bak");
        try{
            using(var stream=new FileStream(staged,FileMode.CreateNew,FileAccess.Write,FileShare.None)){stream.Write(data);stream.Flush(true);}
            if(File.Exists(dest))File.Replace(staged,dest,backup);else File.Move(staged,dest);
        }finally{if(File.Exists(staged))File.Delete(staged);}
        if(!File.ReadAllBytes(dest).SequenceEqual(data))throw new IOException("Installed file differs.");
        return count;
    }
}

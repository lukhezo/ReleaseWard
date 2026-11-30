using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace BeautifyCode;

internal sealed class LibraryBatch
{
    readonly List<(ClientAsset Asset, byte[] Before, byte[] After)> changes=new();
    readonly List<LibraryChange> records=new();
    internal void Stage(ClientAsset asset,byte[] before,byte[] after,string source,string reason)
    {
        if(ClientAsset.Identify(asset.File,after)?.Version==null)throw new InvalidDataException("Unrecognized library in "+source);
        changes.Add((asset,before,after));
        records.Add(LibraryHistory.Entry(asset,before,after,source,reason));
    }
    internal readonly List<string> Preview=new();
    internal int Count => changes.Count;

    internal static async Task<LibraryBatch> Prepare(string root,IEnumerable<ClientAsset> assets,
        Func<ClientAsset,Task<Version>> latest,Func<Uri,Task<byte[]>> download,Action<ClientAsset,int,string> progress=null)
    {
        var batch=new LibraryBatch();
        var downloads=new Dictionary<Uri,byte[]>();
        foreach(var library in assets.OrderBy(a=>a.File).GroupBy(a=>a.Library))
        {
            foreach(var item in library)progress?.Invoke(item,10,"Checking release");
            var target=library.Any(a=>a.Version!=null)?await latest(library.First()):null;
            foreach(var asset in library)
            {
                if(asset.Version==null || asset.Version>=target)
                {
                    progress?.Invoke(asset,100,asset.Version==null?"Unknown version":asset.Version==target?"Current":"Newer installed");
                    batch.Preview.Add(asset.File+"  |  "+(asset.Version==null?"Skipped: unknown version":"Already current or newer"));
                    continue;
                }
                progress?.Invoke(asset,35,"Preparing download");
                var before=File.ReadAllBytes(Path.Combine(root,asset.File));
                if(ClientAsset.Identify(asset.File,before)?.Version!=asset.Version)
                    throw new IOException("Version changed since scan: "+asset.File);
                var uri=asset.DownloadUri(target);
                if(!downloads.TryGetValue(uri,out var after)) downloads[uri]=after=await download(uri);
                if(ClientAsset.Identify(asset.File,after)?.Version!=target)
                    throw new InvalidDataException("Unexpected release banner from "+uri);
                batch.Stage(asset,before,after,uri.AbsoluteUri,"Stable npm latest tag "+target+" at https://registry.npmjs.org/-/package/"+asset.Library+"/dist-tags; matching distribution variant.");
                progress?.Invoke(asset,65,"Ready for review");
                batch.Preview.Add($"{asset.File}  |  {asset.Version} → {target}"+(asset.Version.Major!=target.Major?"  (major upgrade)":""));
            }
        }
        return batch;
    }

    internal string Apply(string root,Action<ClientAsset,int,string> progress=null)
    {
        var folder=LibraryHistory.NewFolder(root);
        int completed=0;
        try
        {
            foreach(var change in changes)
            {
                progress?.Invoke(change.Asset,85,"Writing");
                change.Asset.Replace(root,change.Before,change.After,folder);
                completed++;
            }
            LibraryHistory.Save(folder,records);
        }
        catch(Exception failure)
        {
            var conflicts=new List<string>();
            for(int i=completed-1;i>=0;i--)
            {
                var change=changes[i];
                try { change.Asset.Replace(root,change.After,change.Before,Path.Combine(folder,"rollback-"+Guid.NewGuid().ToString("N"))); }
                catch(Exception e){conflicts.Add(change.Asset.File+" — "+e.Message);}
            }
            string recovery=conflicts.Count==0?"Earlier replacements were rolled back.":"Review these files: "+string.Join("\n",conflicts);
            throw new IOException(failure.Message+"\n"+recovery+"\nBackup folder: "+folder,failure);
        }
        foreach(var change in changes)progress?.Invoke(change.Asset,100,"Complete");
        return folder;
    }
}

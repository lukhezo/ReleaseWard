using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;

namespace BeautifyCode;

internal sealed class BaselineResult
{
    public string File {get;set;}
    public string Name {get;set;}
    public string Status {get;set;}
    public string Guidance {get;set;}
}
internal static class Baseline
{
    internal static IEnumerable<BaselineResult> Check(string path,string source)
    {
        var root=XDocument.Parse(source).Root;
        var web=root?.Element("system.web");
        if(web==null)yield break;
        var rows=new[]{
            ("Compilation debug","compilation","debug","false","Disable debug compilation in production."),
            ("Application tracing","trace","enabled","false","Disable application tracing in production."),
            ("Custom errors","customErrors","mode","On|RemoteOnly","Hide detailed errors from remote users."),
            ("Cookie HTTP-only default","httpCookies","httpOnlyCookies","true","Review server-only cookie defaults and explicit overrides.")
        };
        foreach(var (name,element,attr,allowed,guidance) in rows)
        {
            var value=(string)web.Element(element)?.Attribute(attr);
            yield return new BaselineResult{File=path,Name=name,Guidance=guidance,Status=value==null?"Review inherited setting":
                allowed.Split('|').Contains(value,StringComparer.OrdinalIgnoreCase)?"Pass":"Fail"};
        }
    }
}


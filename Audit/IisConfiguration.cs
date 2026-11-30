using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;

namespace BeautifyCode;

internal static class IisConfiguration
{
    internal static List<Finding> Inspect(string text,string path)
    {
        using var reader=XmlReader.Create(new StringReader(text),new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null});
        var root=XDocument.Load(reader,LoadOptions.SetLineInfo).Root;
        var findings=new List<Finding>();
        if(root?.Name!="configuration") return findings;
        var server=root.Element("system.webServer");
        if(server==null || root.Elements("location").Any() || root.Descendants().Any(e=>e.Attribute("configSource")!=null)) return findings;
        var protocol=server.Element("httpProtocol");
        var headers=protocol?.Element("customHeaders");
        const string name="X-Content-Type-Options";
        if(headers?.Elements().Any(e=>string.Equals((string)e.Attribute("name"),name,StringComparison.OrdinalIgnoreCase))==true) return findings;
        var parent=headers??protocol??server;
        if(parent.IsEmpty || parent.HasAttributes) return findings;
        // Insert immediately before the closing tag, after any existing clear/remove directives.
        using var xml=XmlReader.Create(new StringReader(text),new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit});
        var where=(IXmlLineInfo)parent;
        while(xml.Read())
        {
            var line=(IXmlLineInfo)xml;
            if(xml.NodeType!=XmlNodeType.Element || line.LineNumber!=where.LineNumber || line.LinePosition!=where.LinePosition) continue;
            int depth=xml.Depth;
            while(xml.Read() && !(xml.NodeType==XmlNodeType.EndElement && xml.Depth==depth)) {}
            int offset=0;
            for(int n=1;n<line.LineNumber;n++)
            {
                int next=text.IndexOf('\n',offset);
                if(next<0) return findings;
                offset=next+1;
            }
            offset+=line.LinePosition-3;
            if(offset<0 || !text.Substring(offset).StartsWith("</"+parent.Name+">",StringComparison.Ordinal)) return findings;
            string edit="<remove name=\""+name+"\"/><add name=\""+name+"\" value=\"nosniff\"/>";
            if(headers==null) edit="<customHeaders>"+edit+"</customHeaders>";
            if(protocol==null) edit="<httpProtocol>"+edit+"</httpProtocol>";
            findings.Add(new Finding{File=path,Line=where.LineNumber,Rule="IIS-NOSNIFF",Guidance="Optional local IIS header setting. Check inherited and application-emitted headers and verify asset MIME types before applying.",At=offset,Insert=edit});
            break;
        }
        return findings;
    }
}


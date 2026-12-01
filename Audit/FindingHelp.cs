namespace BeautifyCode;

internal static class FindingHelp
{
    internal static string Describe(Finding finding)
    {
        const string headers = "https://developer.mozilla.org/en-US/docs/Web/HTTP/Reference/Headers/";
        var (meaning, source) = finding.Rule switch
        {
            "CVE-2020-11022" => ("CVE means Common Vulnerabilities and Exposures. This ID identifies a jQuery flaw.\nIf a page inserts untrusted HTML with an affected jQuery version, code could run in a visitor's browser.\njQuery fixed this in 3.5.0. Check which version the page actually loads.",
                "https://github.com/jquery/jquery/security/advisories/GHSA-gxr4-xjj5-5px2"),
            "BOOTSTRAP-EOL" or "BOOTSTRAP-LOCAL-EOL" or "BOOTSTRAP-WAS-114899" =>
                ("Bootstrap 4 has reached end of life. The project no longer provides regular security fixes for this version.", "https://getbootstrap.com/docs/4.6/end-of-life/"),
            "ASSET-SRI" or "INVALID-SRI" or "SRI-CORS" =>
                ("Subresource integrity lets a browser compare a script or stylesheet with an expected fingerprint.\nA missing check can allow changed content to load. A mismatched fingerprint can block the resource.",
                "https://developer.mozilla.org/en-US/docs/Web/Security/Defenses/Subresource_Integrity"),
            "JQUERY-LOCAL" or "JQUERY-WAS-112383" => ("An older jQuery version was found. Check the deployed version against the project's security advisories.", "https://github.com/jquery/jquery/security/advisories"),
            "CSP-MISSING" => ("A content security policy limits the scripts and other resources a page may load.", headers + "Content-Security-Policy"),
            "COOKIE-HTTPONLY" or "COOKIE-SAMESITE" => ("Cookie flags control whether scripts can read a cookie and when a browser sends it across sites.", headers + "Set-Cookie"),
            "FRAME-MISSING" => ("Framing restrictions help prevent another site from embedding this page and tricking visitors into clicking its controls.", headers + "X-Frame-Options"),
            "NOSNIFF-MISSING" or "IIS-NOSNIFF" => ("The nosniff setting tells browsers to respect the declared content type.", headers + "X-Content-Type-Options"),
            "HSTS-MISSING" or "HSTS-PERMISSIVE" => ("Strict Transport Security tells browsers how long to require HTTPS for this host.", headers + "Strict-Transport-Security"),
            "CACHE-MISSING" => ("Cache settings determine whether browsers or shared caches may keep a response containing private information.", headers + "Cache-Control"),
            "NUGET-ADVISORY" => ("A resolved package version matches a published NuGet advisory. See the advisory in the finding for the affected versions.", "https://learn.microsoft.com/en-us/nuget/concepts/auditing-packages"),
            "RAW-HTML" => ("Rendering raw HTML bypasses normal output encoding. Check whether visitors can influence that content.", "https://learn.microsoft.com/en-us/aspnet/core/security/cross-site-scripting"),
            _ => ("BeautifyCode flagged this item for inspection. Check the evidence and guidance below.", "")
        };
        string location = finding.Line > 0 ? $"{finding.File} (line {finding.Line})" : finding.File;
        string severity = finding.Severity == "Review" ? "Review - check whether this applies to your application." : finding.Severity;
        return $"{finding.Rule}\n{meaning}\n\nAssessment: {severity}\nWhere: {location}\nNext step: {finding.Guidance}"
            + (source.Length == 0 ? "" : "\nReference: " + source);
    }
}

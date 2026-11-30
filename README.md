# BeautifyCode

Install `Extension/bin/Release/net472/BeautifyCode.Extension.vsix`, open a saved solution in x64 Visual Studio 2022 17.14 or Visual Studio 2026, then choose **Tools → Beautify Code…**. The review window scans saved files beneath the solution directory, including nested projects and every Area. Save open documents before scanning. Linked files outside this directory need a separate scan.

## Run from PowerShell

```powershell
$tool = 'C:\workspace\RiskTrace\Audit\bin\Release\net472\BeautifyCode.exe'
& $tool scan 'C:\src\MyWebApp'
& $tool ui 'C:\src\MyWebApp'
& $tool fix 'C:\src\MyWebApp' 'C:\review\approved-assets.tsv'
```

Exit codes are 0 for a scan with no reported findings, 1 for findings, and 2 for errors or Razor parser coverage warnings. Check the file count. A project with zero supported files has received no coverage.

## Checks

| Rule | Evidence in saved source | Action |
| --- | --- | --- |
| HTTP-ASSET | HTTP script or stylesheet URL | Verify the HTTPS endpoint and update the reference. |
| ASSET-SRI | Absolute or protocol-relative script or stylesheet URL without an integrity value | Review the origin. Supply a trusted pin for an eligible literal tag. Absolute same-origin URLs may also be reported. |
| SRI-CORS | An absolute asset URL has integrity metadata and lacks crossorigin | For public cross-origin assets, approve the URL and matching digest before adding anonymous CORS. |
| RAW-HTML | A Razor code span contains an Html.Raw call pattern | Trace the input and review encoding or sanitization. This is a review signal. |
| CVE-2020-11022 | Script filename identifies jQuery 1.12.0 through versions before 3.5.0 | Verify deployed contents and test an upgrade. See the [advisory](https://github.com/advisories/GHSA-gxr4-xjj5-5px2). |

The scanner reads UTF-8 .cshtml, .aspx, .ascx, .master, .html and .htm files. It reports paths relative to the scan root and names the Area from the directory structure. Conventional, custom and nested layouts are included. It uses the classic ASP.NET Razor parser, and reports parser errors as COVERAGE findings. Generated HTML, runtime layout selection, dynamic URLs, general C# data flow, full dependency inventories and active runtime probing are outside this release. Saved HTTP and TLS evidence can be reviewed separately.

## Approve asset edits

Create a UTF-8 TSV with one exact HTTPS URL, one literal tab and one SRI digest per line. Use sha256, sha384 or sha512 with a Base64 digest from a verified release or independently reviewed copy. Only list version-pinned public assets whose host supports anonymous CORS. The scanner reads this file only when you select it or pass its path on the command line.

**Load trusted pins** previews eligible edits. **Fix all approved** adds missing attributes to eligible literal tags, checks each file against its scanned content and rescans. An eligible malformed integrity attribute or a single same-algorithm digest that conflicts with the trusted pin can be replaced. Dynamic tags require review. Bulk edit also applies eligible IIS-NOSNIFF suggestions visible in the scan. The displayed backup folder contains the original files under their relative paths. Copy the relevant original back to undo a change. Windows may clear temporary backups.

## Build and check

Run `./Build.ps1` in PowerShell with Visual Studio MSBuild and the .NET Framework 4.7.2 targeting pack installed. Run `./Tests/Smoke.ps1` after a Release build. The scanner runs locally and reads assets from disk. Source scanning and evidence review run offline. The optional online library updater contacts the npm registry and the selected release CDN.



## Evidence from the deployment

In Tools → Beautify Code, enter the application hostname and choose **Open HAR or TLS report**. Rescan returns to source findings. For the command line use the following form.

~~~powershell
& $tool evidence 'C:\review\application.har' 'portal.example'
& $tool evidence 'C:\review\tls-report.json' 'portal.example'
~~~

| Report family | Local evidence and limits |
| --- | --- |
| Cookies without HttpOnly or SameSite | Individual visible Set-Cookie headers from the selected host. Sanitized captures can omit these. Review client-side cookies and cross-site login flows before changing defaults. |
| Missing Cache-Control, CSP, X-Content-Type-Options and X-Frame-Options | Missing or empty response fields on captured HTML. A missing field is a header observation. Review effective CSP frame-ancestors and route-specific cache requirements. |
| Missing or permissive HSTS | HTTPS HTML only. The local policy uses 31,536,000 seconds and includeSubDomains. Confirm all subdomains support HTTPS. |
| HTTP header disclosure | Visible X-Powered-By, ASP.NET version fields and version-bearing Server headers. Review the application, IIS and edge configuration. |
| HTTP to HTTPS redirect | Successful cleartext responses. Indirect redirects are flagged for chain review. HTTPS-only captures do not exercise this check. |
| Broken external resources | HTTP errors on cross-host browser subresources with a first-party Referer and a recognized browser resource type. DNS failures, missing metadata and uncaptured resources need separate evidence. |
| jQuery and Bootstrap advisories, unsupported Bootstrap | Version-bearing source URLs for jQuery 1.2.0 through versions before 3.5.0 and upstream Bootstrap 4. Bootstrap XSS version check applies to JavaScript through 4.6.2. Confirm deployed bytes, custom builds and commercial support. |
| Invalid subresource integrity | Detects unrecognized digest metadata and a single digest conflicting with an approved same-algorithm pin. A valid-looking digest without a trusted reference cannot establish the content matches. |
| Weak cipher suites and forward secrecy | Saved SSL Labs v3 completed host JSON with endpoint details and suite lists. Reads weak/insecure suite flags and checks for inventories containing only static RSA, DH or ECDH suites. Failed client simulations alone prompt review. |

The importer reads an existing file locally. The hostname limits first-party HTTP checks across schemes and ports. It ignores request bodies, and omits query strings and cookie values from findings. Treat the original HAR as sensitive. Observations reflect captured routes and headers. Exact Tenable counts require the same endpoints, sessions, policy and observation time.

For a web.config beside a C# project, IIS-NOSNIFF can add a local nosniff header to eligible inline IIS configuration. A missing local declaration may already be supplied by a proxy, middleware or an inherited setting. Review response evidence before applying. Deployment or middleware changes for other headers, cookies and TLS require application-specific review.

Run Tests/ReportCoverage.ps1 after building to check source, IIS edits, HAR and TLS imports.


## Client library updates in 0.3.0

Open Tools → Beautify Code → **jQuery / Bootstrap updates** in Visual Studio 2022 17.14+ or 2026. The scanner can read classic .NET Framework projects and .NET 10 SDK projects without building them. It includes static markup in Web Forms pages, master pages and controls, plus Razor layouts in MVC Areas. Server-generated markup needs runtime evidence.

The inventory identifies conventional full, slim, bundled, minified and RTL distribution filenames and reads the version from a recognized leading jQuery or Bootstrap release banner. Review unknown banners and custom bundles manually. NuGet, npm and LibMan declarations appear separately. Updating a declaration and restoring through its package manager keeps future restores reproducible.

Choose **Update all to latest** to check every listed local jQuery and Bootstrap file. Review all paths and target versions, then confirm once. Downloads are validated before replacement. Originals are backed up together and the inventory is rescanned. **Install local release for selected file** accepts an approved offline distribution. Existing paths are preserved, including versioned filenames. Review major upgrades, source maps, caching and integrity pins before deployment.

The updater changes individual local files. CDN references, NuGet/LibMan/npm manifests and lockfiles need separate updates through their owner. Major releases can require template, plugin and event-handler changes. Verify login, client validation, navigation, dropdowns and modals before deployment.

For an offline preview run **update-library ROOT RELATIVE-ASSET APPROVED-RELEASE**. Add **--apply** to perform the replacement.

**CISO checklist** opens 18 application security review topics with evidence to collect and the available level of automation. It is a review aid. A completed scan alone cannot certify compliance. Framework 4.6 targeting is reported independently of the runtime actually installed on the server.

## .NET 11 target projects

Tests/Net11Mvc.ps1 builds a net11.0 ASP.NET Core MVC application with the installed .NET 11 SDK and scans it with the executable extracted from the Release VSIX. It checks that a finding in an MVC Area is reported with the correct file, line and Area. The extension and scanner keep their own host requirements. This test exercises saved MVC source and assets.

## CISO assessments in 0.4.0

[Share the CISO capabilities briefing](README-CISO.md). The checklist title and the CLI score command display the current product overlap estimate. These are product capability points. Application findings are counted separately.

From PowerShell in the repository root:

~~~powershell
$tool = (Resolve-Path './Audit/bin/Release/net472/BeautifyCode.exe').Path
& $tool score
& $tool assess 'C:\src\Portal' 'C:\AuditReports\Portal'
& $tool assess-online 'C:\src\Portal' 'C:\AuditReports\Portal'
& $tool refresh-feed 'C:\AuditReports\nuget-advisories.json'
& $tool assess 'C:\src\Portal' 'C:\AuditReports\Portal' 'C:\AuditReports\nuget-advisories.json'
~~~

Create the snapshot parent directory first. An online assessment fetches the official NuGet advisory index and all pages for that run. A failed refresh returns exit 2. Offline matching reads packages.config and packages.lock.json. Commit or generate a current lockfile for SDK projects to include resolved transitive dependencies. Snapshots older than seven days mark the report incomplete. The snapshot timestamp is the newest NuGet advisory page timestamp, so a quiet upstream feed can warrant manual verification.

Each assessment writes assessment.html and assessment.json together in a fresh run directory. Keep the report directory outside the scan root. Source assessment exit codes are 0 for completed with no findings, 1 for completed with findings, and 2 for incomplete coverage or operational failure. Coverage is bounded by the indicated scan scope. Each run evaluates eligible classic configuration files. Missing explicit baseline values appear as Review. The score and reports never imply that a passing project is vulnerability-free.

~~~powershell
.\Operations\Register-Assessment.ps1 -Scanner $tool -ProjectRoot 'C:\src\Portal' -ReportDirectory 'C:\AuditReports\Portal' -At '09:00' -RefreshAdvisories -Preview
.\Operations\Get-HostEvidence.ps1 -OutputFile 'C:\AuditReports\host-evidence.json'
~~~

Omit -Preview to register a real task. The task name includes a digest of the source path. Use Task Scheduler to inspect the last result, update or remove the task. The current user must be signed in. With -RefreshAdvisories each scheduled run downloads advisory data. Without it the scheduled assessment is source and configuration only. The host collector is separate, uses local Windows management and update APIs and requires a new output filename. It sends no network probes or remote credentials. An inaccessible collector section is included in errors and yields exit 2. Both scripts and the CISO briefing ship in the VSIX. Tests/Assessment.ps1 exercises the new assessment workflow.

## Compare a Tenable export in 0.5.0

Enter the application hostname and choose **Compare Tenable CSV** in the review window. The CLI accepts the application project directory (use the web project root for static-file correlation), hostname, CSV, baseline HAR or a dash, output directory outside the project, and an optional retest HAR.

~~~powershell
& $tool reconcile 'C:\src\Portal' 'portal.example' 'C:\review\findings.csv' 'C:\review\before.har' 'C:\review\results' 'C:\review\after.har'
~~~

Supply one record per finding with an absolute URL and Plugin ID or Plugin Name. Optional HTTP Method defaults to GET. Cookie Name disambiguates cookies. Resource URL identifies a failing third-party resource when the URL column contains the referring application page. Use the same deployment, login role and request context for comparison. Query parameters participate in matching and are omitted from report endpoints. Plugin output is ignored. Plugin IDs take precedence over names. Exit 0 means the report was written, independently of the findings. Code 2 means an input or operational error. Eight supported mappings cover the six Tour Ops types and the jQuery and Bootstrap XSS version findings. Other plugins remain visible for review. An HTTP header being present does not establish that its value is effective. Missing evidence and unseen routes do not close a finding.

## Independent workflow in 0.6.0

Install the VSIX and open a saved web solution. Choose **Tools → Beautify Code**. Review the file, line and guidance, select fixable rows, then choose **Fix selected**. Confirm the edit preview; BeautifyCode backs up changed files and rescans. Choose **Export CISO action list** and select an output folder outside the solution. Share assessment.html and ciso-actions.csv. The assessment.json file supports automation. More tools contains trusted pins, deployment evidence and optional external reconciliation. No Tenable account or export is required.

The action list distinguishes developer review, eligible automatic fixes, parser/scan exceptions and source edits performed in the current window. Library-updater operations have their own backup and are reflected in the next scan; they do not appear in the automatic-edit journal. The handoff defaults to offline source checks. Use assess-online for a NuGet feed assessment. A browser HAR or saved TLS report can also be included from the CLI with **handoff PROJECT OUTPUT [EVIDENCE HOST]**.
For a running application, choose **Check local page** and enter its exact loopback URL, or use **handoff-local PROJECT OUTPUT URL**. The next export includes the most recent evidence check. Use a fresh observation after restarting or redeploying the application.

## Visual Studio 2019-era projects

Open the older solution in a supported Visual Studio host and choose **Tools → Beautify Code → jQuery / Bootstrap updates → Update packages.config entries**. Select a packages.config declaration and enter the approved stable target version. Use your installed nuget.exe, or copy the generated Update-Package command into Visual Studio's Package Manager Console. The direct CLI path verifies packages.config after NuGet exits. Inspect NuGet's project/content changes, BundleConfig, shared layouts, version-specific script URLs and CDN fallbacks, then rebuild and test. Repeat for the second package. Manually copied libraries use the existing local asset updater. Projects sharing one directory require manual package selection in Visual Studio.

### Library update history and printing

**Update selected** checks one file. **Update all** checks the full list. Progress bars show the check, download preparation, write and completion stages. **Reset view** resets window size and grid presentation. **Revert selected** restores the preceding recorded bytes. **Restore original versions** restores the earliest recorded originals for eligible files in this checkout. Review the paths and versions before confirming. Updates from 0.9.0 store hash-checked backups and receipts under the current user's local application data. For updates made with an older release, select the original batch backup folder when prompted.

**Print security report** saves an HTML report and opens it for printing or PDF output. It includes file paths, versions, SHA-256 hashes and recorded update decisions. Optional online verification compares installed bytes with the matching published distribution. For earlier installs, matching bytes establish a content match while installation history remains unknown.

Use **More tools → Add to Windows Start menu** for a per-user shortcut. Starting the executable from Windows asks which project folder to review.

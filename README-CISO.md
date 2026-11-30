# BeautifyCode | CISO briefing

**Version 0.6.0 · Windows · Application security and release review**

BeautifyCode helps development teams locate findings in ASP.NET source, review evidence from a deployed application, make selected reversible fixes and record a dated assessment. It supports mixed solutions containing classic .NET Framework 4.6 Web Forms or MVC applications and modern .NET 10 and .NET 11 MVC projects. A .NET 11 MVC template and Billing Area are covered by a packaged-scanner regression test. A target-framework declaration does not identify the runtime installed in production.

## Product coverage

**55% estimated capability overlap, up from 15%.** Each of the original ten Nessus Professional comparison categories carries one point. Zero means absent, half means a narrower implementation or dependence on supplied evidence, and one means the scoped workflow is available end to end. The rubric is an internal product judgment. It does not measure CVE coverage, detection accuracy, licensing value or certification.

| Capability | Previous | Now | Evidence and boundary |
| --- | ---: | ---: | --- |
| Vulnerable component detection | ½ | ½ | Selected jQuery and Bootstrap versions plus NuGet advisory range matching for resolved versions in packages.config and packages.lock.json, including transitive entries in the lockfile. Projects without either file have a dependency coverage gap. |
| Security configuration assessment | ½ | ½ | IIS and application source, HTML response headers and cookies from HAR, and completed SSL Labs assessments. Proxies, transforms and runtime overrides require deployment evidence. |
| Findings and remediation reporting | ½ | 1 | Timestamped HTML and JSON source assessments include ordered findings, remediation, scan errors, baseline results and counts from up to ten comparable previous completed runs. Ownership and ticketing remain external. |
| Network host discovery | 0 | ½ | Opt-in Windows collector reads IPv4/IPv6 neighbor-cache entries. These are records observed by one machine. Stale entries and silent devices limit reachability and completeness. |
| Port and service identification | 0 | ½ | Local listening TCP addresses and ports with process IDs and available process names. A process name does not establish an application protocol or remote accessibility. |
| Credentialed host and OS patch assessment | 0 | ½ | Current-user Windows inventory reads OS details, installed hotfix records and locally cached Windows Update security classifications. Results depend on privileges, local update history and cache freshness. |
| Continuously updated vulnerability plugin feed | 0 | ½ | Opt-in online assessments refresh NuGet.org advisory data on each run. Offline environments can transfer a snapshot. Detection logic for other ecosystems ships with releases. |
| Automated compliance benchmark audits | 0 | ½ | Four BeautifyCode configuration controls return Pass, Fail or Review for applicable classic web.config files. This is an internal baseline. Formal CIS and SCAP assessments require other evidence. |
| Risk-based prioritization | 0 | ½ | NuGet matches retain upstream severity. Baseline failures carry a local Moderate priority. Other findings default to Review. Critical items appear first. No calculated CVSS, EPSS or business impact score. |
| Scheduled assessments | 0 | ½ | A daily Windows Task Scheduler definition runs local source assessments under the signed-in user, optionally refreshing the advisory feed. Registration is opt-in. Central scheduling and supervision remain external. |
| **Total** | **1.5 / 10** | **5.5 / 10** | **Increase of 40 percentage points** |

## Coverage for application teams

- **Source and dependency inventory.** Reviews saved Razor views, MVC Areas, static HTML, Web Forms pages, master pages and controls. Reports source paths, lines and Area names where available. Reads selected npm, LibMan and NuGet declarations and shipped client-library banners. Source indicators include insecure HTTP assets, jQuery and Bootstrap version references, Bootstrap 4 end of support, raw HTML output, missing or invalid subresource integrity and cross-origin configuration.
- **Runtime evidence.** Imported HAR files identify selected missing response headers, cookie HttpOnly and SameSite observations, technology disclosure, HSTS, cleartext responses and failed external resources. Imported TLS reports identify weak cipher classifications and forward secrecy concerns. These results appear in the evidence review window or evidence CLI. The source assessment report has a separate scope.
- **Configuration baseline.** Checks explicit debug compilation, tracing, remote error disclosure and the default HttpOnly cookie setting in classic system.web configuration. An omitted setting requires inheritance review. An absent classic section produces no applicable controls. A passing local setting still requires verification on the deployed endpoint.
- **Remediation.** Approved bulk edits support eligible SRI attributes, crossorigin and eligible IIS nosniff configuration. A separate updater previews replacements for local jQuery and Bootstrap distribution files, supports approved offline assets and creates backups. Managed declarations, migrations, deployment testing and rescan ownership stay with the application team.
- **Governance.** An 18-topic checklist covers lifecycle, dependencies, browser and transport security, identity, sessions, authorization, input handling, business workflows, secrets, privacy, external services, availability, logging, infrastructure, release integrity, recovery and risk ownership. Manual controls require independent evidence.
- **Retesting.** The CISO report distinguishes scan exceptions from successful completion. Historical counts compare the same absolute source root and advisory-enabled mode. Code, scope and advisory data can change between runs. A lower count alone cannot prove remediation.

## Operation and handling

In Visual Studio choose **Tools → BeautifyCode → Export CISO action list**. Choose an output directory outside the source tree. The optional advisory snapshot is read locally. The standalone CLI also offers online refresh and scheduling. Each completed report write publishes a new run directory. Keep these reports under the organisation's access and retention policy.

Source assessment reads project files without building or running the application. Source-only and snapshot modes operate offline. Online advisory refresh downloads public NuGet data without sending a project package list. The optional client-library updater contacts its registry and CDN. Saved HAR files, host inventories, internal paths, process names and report histories may be sensitive. Transfer only the output needed by its intended audience.

The host collector executes separately on the Windows system being assessed under the invoking identity. It records section errors and returns an incomplete status if data is inaccessible. A zero cached missing-update count needs corroboration from current endpoint management data. The scheduler requires a signed-in account with access to the source tree and report destination. Registration, host collection and production fixes require a deliberate operator action.

## Acceptance before a purchasing decision

Compare the same release, routes, authentication state and observation window against the incumbent scanner. Record matched findings, unique findings, false positives and missed findings. Distinguish findings independently detected in source from those recognized in supplied deployment evidence. The earlier application summaries comprise 60 reported instances in 17 categories. Those counts have not been independently reproduced on the company deployments.

[Operator guide](README.md) · [NuGet advisory data specification](https://learn.microsoft.com/en-us/nuget/api/vulnerability-info) · [Nessus scan policy settings](https://docs.tenable.com/nessus/Content/TemplateSettings.htm)


## Verification record

Synthetic fixtures exercised affected and unaffected dependency ranges, upstream severity ordering, baseline outcomes, stale-feed error handling, HTML encoding, comparable historical counts and daily scheduler XML generation. Existing regression suites cover source remediation, evidence imports and mixed-framework library updates. These are engineering tests. Production CISO acceptance still requires a representative company application and deployment evidence.

The managed build host restricted public feed access and Windows management queries. The host collector recorded incomplete coverage. Production feed refresh, privileged Windows inventory, and an actual scheduled execution require verification in the intended operating environment. A daily job was not registered during development.

## Deployment comparison

BeautifyCode 0.5.0 compares detailed Tenable CSV records with source and optional baseline and retest HAR captures. Eight plugin mappings cover the six Tour Ops categories and two frontend library version advisories. Each exported record receives its own HTML and JSON result. Unknown plugins, unavailable evidence and unmatched routes stay visible. Cookie observations without a cookie name are endpoint-level evidence. A retest displaying a header proves presence in that capture. Session equivalence, deployed artifact identity and final closure require independent verification. No company pilot results have been recorded.

## Independent developer handoff

BeautifyCode generates its own dated HTML, JSON and spreadsheet-ready CSV from saved project source. The primary workflow is Rescan, Fix selected and Export CISO action list. Coverage exceptions, open findings and edits actually applied in the current review session are distinguished. Optional developer-captured HAR or TLS evidence is included when loaded. A source edit still requires deployment and retesting. For the specific pinned jQuery 3.4.1 slim/minified CDN tag, BeautifyCode can preview an in-family upgrade to 3.7.1 with an updated integrity digest.
Check local page reads headers from one operator-selected loopback URL and records the URL path and HTTP status in the handoff. The request uses no credentials, follows no redirects and does not read the response body. Local observations apply to that development response. Later evidence checks replace the current observation.

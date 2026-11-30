using System.Linq;
namespace BeautifyCode;

internal static class SecurityCatalog
{
    public static object Rows => Entries.Select(x=>new { Concern=x.Item1, Coverage=x.Item2, Evidence=x.Item3 }).ToList();
    static readonly (string,string,string)[] Entries={
        ("Framework lifecycle","Source indicators","Review target frameworks, production runtime patch levels and hosting OS support."),
        ("Client libraries and supply chain","Partial source checks","Inventory shipped jQuery and Bootstrap, manifests, integrity pins, lockfiles and software bills of materials."),
        ("TLS and HTTPS","Imported evidence","Examine cipher suites, redirect paths and HSTS at each public listener."),
        ("Browser security","Source and imported evidence","Review CSP, framing, MIME sniffing, resource integrity and raw HTML output."),
        ("Sessions and cookies","Imported evidence and manual review","Check cookie flags, rotation, expiry, logout and cross-site sign-in behaviour."),
        ("Identity and account recovery","Manual review","Review MFA, federation, recovery links and service-account access."),
        ("Authorization and tenant isolation","Manual review","Verify object ownership, role checks and separation of tenant data on every sensitive action."),
        ("Input and output handling","Manual review plus raw HTML indicators","Review database queries, output encoding, command execution and unsafe deserialization."),
        ("CSRF and business workflows","Manual review","Verify antiforgery tokens, transaction approval, replay protection and abuse limits."),
        ("Secrets and cryptography","Manual review","Review secret storage, key rotation, password hashing and certificate renewal."),
        ("Data protection and privacy","Partial header checks","Review cache policy, encryption, retention, deletion and access to personal data."),
        ("Files and external services","Manual review","Check upload handling, storage permissions and restrictions on outbound requests."),
        ("APIs and availability","Manual review","Review API authentication, quotas, pagination, resource limits and timeouts."),
        ("Logging and incident response","Manual review","Verify audit trails, alert ownership, escalation, retention and redaction."),
        ("Deployment and infrastructure","Partial header and TLS checks","Review IIS, reverse proxies, cloud permissions, patching, environments and configuration drift."),
        ("Build and release integrity","Manual review","Review branch protection, CI permissions, dependency sources, artifact signing and deployment approvals."),
        ("Resilience and recovery","Manual review","Verify backups, recovery objectives and a recent successful restore test."),
        ("Risk ownership and remediation","Manual review","Record accountable owners, deadlines, compensating controls, exceptions and retest evidence.")
    };
}

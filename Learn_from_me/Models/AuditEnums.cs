namespace OvensHug.Models
{
    public enum AuditResult
    {
        Success,
        Failure,
        Denied,
        Error,
        Blocked
    }

    public enum AuditSeverity
    {
        Info = 0,
        Low = 1,
        Medium = 2,
        High = 3,
        Critical = 4
    }
}

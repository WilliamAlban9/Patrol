namespace Patrol.Web.Infrastructure;

/// <summary>Authorization policies applied to the page folders of each role.</summary>
public static class Policies
{
    public const string Admin = "AdminOnly";
    public const string Supervisor = "SupervisorOnly";
}

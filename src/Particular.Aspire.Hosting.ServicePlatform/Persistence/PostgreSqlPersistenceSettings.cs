namespace Particular.Aspire.Hosting.ServicePlatform.Persistence;

using global::Aspire.Hosting.ApplicationModel;

/// <summary>
/// Optional settings for PostgreSQL persistence. They're added to the connection string the Error and Audit instances use.
/// https://docs.particular.net/servicecontrol/storage/postgresql/
/// </summary>
public sealed class PostgreSqlPersistenceSettings
{
    /// <summary>
    /// Connects with a token instead of a password, by adding <c>Token Authentication</c> to the connection string.
    /// The connection string must not contain <c>Password</c> or <c>Passfile</c>.
    /// </summary>
    /// <remarks>
    /// Ignored when the database resource exposes a <c>Password</c> connection property, for example an Azure PostgreSQL
    /// server configured with <c>RunAsContainer</c>, so the same setup works when running locally and when publishing.
    /// </remarks>
    public PostgreSqlTokenAuthentication? TokenAuthentication { get; set; }

    /// <summary>
    /// The database role to connect as, added to the connection string as <c>Username</c>.
    /// Token authentication needs it, unless the connection string already contains it.
    /// </summary>
    /// <remarks>
    /// For a fixed name, use <c>ReferenceExpression.Create($"role-name")</c>.
    /// The value is inserted as is, so it must not contain a semicolon.
    /// With Microsoft Entra ID on Azure Container Apps, each container app has its own managed identity, and so its own role,
    /// unless they're given a shared one. Give the Error and Audit instances a shared user-assigned identity, and use its
    /// principal name here.
    /// </remarks>
    public IExpressionValue? Username { get; set; }

    /// <summary>
    /// The scope of the Microsoft Entra ID token, added to the connection string as <c>Token Scope</c>.
    /// Only needed when the host name isn't in the Azure public, US Government or China clouds, for example a custom DNS alias.
    /// </summary>
    public string? TokenScope { get; set; }
}

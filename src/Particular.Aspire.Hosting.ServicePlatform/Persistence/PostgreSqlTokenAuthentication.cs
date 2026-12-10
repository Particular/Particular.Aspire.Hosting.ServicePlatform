namespace Particular.Aspire.Hosting.ServicePlatform.Persistence;

/// <summary>
/// How ServiceControl obtains a token to connect to PostgreSQL instead of using a password.
/// https://docs.particular.net/servicecontrol/storage/postgresql/
/// </summary>
public enum PostgreSqlTokenAuthentication
{
    /// <summary>
    /// Microsoft Entra ID, for Azure Database for PostgreSQL. The token comes from the default Azure credential chain,
    /// for example a managed identity.
    /// </summary>
    AzureEntraId,

    /// <summary>
    /// AWS IAM, for Amazon RDS for PostgreSQL and Aurora PostgreSQL. The token comes from the default AWS credential chain.
    /// The connection string must name exactly one host.
    /// </summary>
    AwsRdsIam
}

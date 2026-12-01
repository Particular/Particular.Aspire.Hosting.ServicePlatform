namespace Particular.Aspire.Hosting.ServicePlatform.Persistence;

using System;
using global::Aspire.Hosting.ApplicationModel;
using Transport;

sealed class PostgreSqlPlatformPersistenceAnnotation(
    IResourceWithConnectionString connectionString,
    PostgreSqlTokenAuthentication? tokenAuthentication,
    IExpressionValue? username,
    string? tokenScope) : IRelationalPlatformPersistenceAnnotation
{
    public IResource Resource { get; } = connectionString;

    public string DefaultSchema => "public";

    void IPlatformPersistenceAnnotation.ApplyConfig(EnvironmentCallbackContext context)
    {
        context.EnvironmentVariables[PlatformEnvironment.ServiceControl.StorageType] = "PostgreSQL";
        context.EnvironmentVariables[PlatformEnvironment.ServiceControl.DatabaseConnectionString] = tokenAuthentication is null
            ? connectionString
            : TokenAuthenticationConnectionString(tokenAuthentication.Value);
    }

    // https://docs.particular.net/servicecontrol/storage/postgresql/ - ServiceControl reads the token keywords and removes
    // them before it passes the connection string to Npgsql. The resource itself is the first value, rather than its
    // connection string expression, so publishing environments still see the instance referencing the database.
    ReferenceExpression TokenAuthenticationConnectionString(PostgreSqlTokenAuthentication method)
    {
        var builder = new ReferenceExpressionBuilder();
        builder.Append($"{connectionString}");

        if (username is not null)
        {
            // Quoting only works on a resolved value, so an expression is inserted as is
            builder.Append($";Username={username}");
        }

        builder.AppendKeyword("Token Authentication", method switch
        {
            PostgreSqlTokenAuthentication.AzureEntraId => "AzureEntraId",
            PostgreSqlTokenAuthentication.AwsRdsIam => "AwsRdsIam",
            _ => throw new ArgumentOutOfRangeException(nameof(method), method, "Unknown token authentication method")
        });
        builder.AppendKeyword("Token Scope", tokenScope);

        return builder.Build();
    }
}

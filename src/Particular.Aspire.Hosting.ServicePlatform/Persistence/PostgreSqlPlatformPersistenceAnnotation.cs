namespace Particular.Aspire.Hosting.ServicePlatform.Persistence;

using System;
using System.Linq;
using global::Aspire.Hosting.ApplicationModel;
using MessageBodyStorage;
using Storage;
using Transport;

sealed class PostgreSqlPlatformPersistenceAnnotation(
    IResourceWithConnectionString connectionString,
    MessageBodyStorageProvider messageBodyStorage,
    PostgreSqlTokenAuthentication? tokenAuthentication,
    IExpressionValue? username,
    string? tokenScope) : IRelationalPlatformPersistenceAnnotation
{
    public IResource Resource { get; } = connectionString;

    public string DefaultSchema => "public";

    public MessageBodyStorageProvider MessageBodyStorage { get; } = messageBodyStorage;

    void IPlatformPersistenceAnnotation.ApplyConfig(EnvironmentCallbackContext context)
    {
        context.EnvironmentVariables[PlatformEnvironment.ServiceControl.StorageType] = "PostgreSQL";
        context.EnvironmentVariables[PlatformEnvironment.ServiceControl.DatabaseConnectionString] = tokenAuthentication is null || HasPassword
            ? connectionString
            : TokenAuthenticationConnectionString(tokenAuthentication.Value);
    }

    // Same convention as Aspire.Azure.Npgsql: a password means password auth, otherwise a token.
    // Resources without connection properties, like AddConnectionString, report none, so token authentication still applies.
    bool HasPassword => connectionString.GetConnectionProperties().Any(p => p.Key == "Password");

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

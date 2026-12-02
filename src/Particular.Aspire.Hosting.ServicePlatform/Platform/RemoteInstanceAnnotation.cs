namespace Particular.Aspire.Hosting.ServicePlatform.Platform;

using global::Aspire.Hosting.ApplicationModel;

/// <summary>
/// defines a remote instance url for Service Control.
/// </summary>
/// <param name="instance">The audit instance the endpoint belongs to.</param>
/// <param name="endpoint"></param>
sealed class RemoteInstanceAnnotation(IResource instance, ReferenceExpression endpoint) : IResourceAnnotation
{
    public IResource Instance { get; } = instance;

    public ReferenceExpression Endpoint { get; } = endpoint;
}

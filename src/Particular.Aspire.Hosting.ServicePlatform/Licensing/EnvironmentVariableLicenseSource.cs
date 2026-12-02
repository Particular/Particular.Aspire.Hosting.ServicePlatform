namespace Particular.Aspire.Hosting.ServicePlatform.Licensing;

using System;
using System.Diagnostics.CodeAnalysis;

sealed class EnvironmentVariableLicenseSource(string variable) : ILicenseSource
{
    public string VariableName { get; } = variable;

    public bool TryLoadText([NotNullWhen(true)] out string? text)
    {
        text = Environment.GetEnvironmentVariable(VariableName);
        return !string.IsNullOrEmpty(text);
    }
}
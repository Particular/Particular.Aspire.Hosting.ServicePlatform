namespace Particular.Aspire.Hosting.ServicePlatform.Licensing;

using System.Diagnostics.CodeAnalysis;

sealed class TextLicenseSource(string licenseText) : ILicenseSource
{
    public bool TryLoadText([NotNullWhen(true)] out string? text)
    {
        text = licenseText;
        return true;
    }
}
namespace Particular.Aspire.Hosting.ServicePlatform.Licensing;

using System;
using System.Diagnostics.CodeAnalysis;

sealed class FileLicenseSource(string file) : ILicenseSource
{
    public string File { get; } = file;

    // Why the file couldn't be read. Logged with the search locations when no license is found.
    public string? LoadError { get; private set; }

    public bool TryLoadText([NotNullWhen(true)] out string? text)
    {
        try
        {
            text = System.IO.File.Exists(File) ? System.IO.File.ReadAllText(File) : null;
            LoadError = null;
        }
        catch (Exception e)
        {
            text = null;
            LoadError = e.Message;
        }
        return text != null;
    }
}

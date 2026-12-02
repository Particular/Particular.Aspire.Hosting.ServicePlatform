namespace Particular.Aspire.Hosting.ServicePlatform.Licensing;

sealed class ServicePlatformFileLicense(string licensePath) : LicenseParameterDefault(new FileLicenseSource(licensePath));
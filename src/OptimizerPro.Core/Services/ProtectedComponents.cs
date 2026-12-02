namespace OptimizerPro.Core.Services;

/// <summary>
/// Windows components that this application will never disable, whatever a catalogue says.
/// Security, update, networking, audio, storage and the service host itself live here.
/// </summary>
public static class ProtectedComponents
{
    public static readonly IReadOnlyDictionary<string, string> Services = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["wuauserv"] = "Windows Update downloads and installs security fixes.",
        ["BITS"] = "Background transfers used by Windows Update and the Store.",
        ["UsoSvc"] = "Orchestrates Windows Update.",
        ["WaaSMedicSvc"] = "Repairs the Windows Update components.",
        ["WinDefend"] = "Microsoft Defender antivirus engine.",
        ["SecurityHealthService"] = "Windows Security health monitoring.",
        ["wscsvc"] = "Windows Security Center.",
        ["WdNisSvc"] = "Defender network inspection.",
        ["Sense"] = "Windows Defender advanced threat protection.",
        ["mpssvc"] = "Windows Defender Firewall.",
        ["BFE"] = "Base Filtering Engine used by the firewall.",
        ["EventLog"] = "Windows event logging. Many components fail without it.",
        ["Schedule"] = "The Task Scheduler.",
        ["RpcSs"] = "Remote procedure call endpoint mapper.",
        ["DcomLaunch"] = "Process launcher for COM services.",
        ["RpcEptMapper"] = "RPC endpoint mapper.",
        ["PlugPlay"] = "Plug and Play device support.",
        ["Power"] = "Power management and sleep.",
        ["Winmgmt"] = "Windows Management Instrumentation.",
        ["CryptSvc"] = "Cryptographic services for certificates and signatures.",
        ["ProfSvc"] = "User profile loading.",
        ["SamSs"] = "Security Accounts Manager.",
        ["gpsvc"] = "Group Policy client.",
        ["StateRepository"] = "Application and system state database.",
        ["SystemEventsBroker"] = "Brokers system events for background tasks.",
        ["Themes"] = "The Windows visual theme engine.",
        ["Audiosrv"] = "Windows Audio.",
        ["AudioEndpointBuilder"] = "Audio device enumeration.",
        ["Dnscache"] = "DNS resolution.",
        ["Dhcp"] = "DHCP address assignment.",
        ["NlaSvc"] = "Network location awareness.",
        ["netprofm"] = "Network profile management.",
        ["nsi"] = "Network Store Interface.",
        ["LanmanWorkstation"] = "SMB client for network shares.",
        ["LanmanServer"] = "SMB server for shared folders.",
        ["WlanSvc"] = "Wi-Fi connectivity.",
        ["WwanSvc"] = "Mobile broadband connectivity.",
        ["WinHttpAutoProxySvc"] = "WinHTTP proxy resolution used by many applications.",
        ["iphlpsvc"] = "IPv6 transition helpers relied on by Windows networking.",
        ["DeviceInstall"] = "Device driver installation.",
        ["DsmSvc"] = "Device Setup Manager.",
        ["DeviceAssociationService"] = "Pairs devices with the machine.",
        ["hidserv"] = "Human interface devices such as keyboards and touchpads.",
        ["KeyIso"] = "Key isolation for credential storage.",
        ["TrustedInstaller"] = "Windows Modules Installer used for servicing.",
        ["msiserver"] = "Windows Installer.",
        ["sppsvc"] = "Software Protection licensing.",
        ["AppXSvc"] = "Deployment of Store applications.",
        ["ClipSVC"] = "Client licence service for Store applications.",
        ["TokenBroker"] = "Authentication token broker.",
        ["UserManager"] = "Multi-user session management.",
        ["TimeBrokerSvc"] = "Background task time brokering.",
        ["CDPSvc"] = "Connected Devices Platform used by nearby sharing and Bluetooth.",
        ["TextInputHost"] = "Touch keyboard and text input.",
        ["CoreMessagingRegistrar"] = "Core messaging used by the shell.",
        ["CcmExec"] = "Configuration Manager agent on managed machines.",
    };

    public static bool IsProtected(string serviceName, out string? reason) =>
        Services.TryGetValue(serviceName, out reason);
}

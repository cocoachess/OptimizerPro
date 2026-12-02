using System.Runtime.InteropServices;

namespace OptimizerPro.Core.Infrastructure;

/// <summary>
/// Direct call to <c>srclient!SRSetRestorePointW</c>, the API behind every other way of asking
/// Windows for a checkpoint. <c>Checkpoint-Computer</c> reaches it through the WMI provider, so a
/// provider or WMI hiccup blocks the cmdlet while this call still works, and it hands back the
/// Windows error code instead of a generic failure.
/// </summary>
internal static class SystemRestoreApi
{
    private const int BeginSystemChange = 100;
    private const int ModifySettings = 12;
    private const int MaxDescription = 256;

    private const int CoInitApartmentThreaded = 0x2;
    private const int RpcEChangedMode = unchecked((int)0x80010106);
    private const int RpcETooLate = unchecked((int)0x80010119);

    // RPC_C_AUTHN_LEVEL_PKT_PRIVACY = 6, RPC_C_IMP_LEVEL_IDENTIFY = 3, EOAC_DYNAMIC_CLOAKING = 0x20
    private const uint AuthnLevelPacketPrivacy = 6;
    private const uint ImpLevelIdentify = 3;
    private const uint DynamicCloaking = 0x20;

    /// <summary>
    /// Creates a checkpoint. Returns false with <paramref name="error"/> set when the call itself
    /// could not be made; <paramref name="status"/> carries the Windows error code when it was made
    /// and refused.
    /// </summary>
    public static bool TryCreate(string description, out int status, out string? error)
    {
        status = 0;
        error = null;

        if (!OperatingSystem.IsWindows())
        {
            error = "System Restore is only available on Windows.";
            return false;
        }

        var text = string.IsNullOrWhiteSpace(description) ? "OptimizerPro" : description.Trim();
        if (text.Length > MaxDescription - 1) text = text[..(MaxDescription - 1)];

        var created = false;
        var statusCode = 0;
        string? failure = null;
        using var done = new ManualResetEventSlim(false);

        // System Restore asks for COM to be initialised on the calling thread.
        var thread = new Thread(() =>
        {
            var initialised = false;
            try
            {
                var hr = CoInitializeEx(IntPtr.Zero, CoInitApartmentThreaded);
                if (hr < 0 && hr != RpcEChangedMode)
                {
                    failure = $"COM could not be initialised (0x{hr:X8}).";
                    return;
                }

                initialised = true;

                try
                {
                    var security = CoInitializeSecurity(IntPtr.Zero, -1, IntPtr.Zero, IntPtr.Zero,
                        AuthnLevelPacketPrivacy, ImpLevelIdentify, IntPtr.Zero, DynamicCloaking, IntPtr.Zero);
                    // RPC_E_TOO_LATE simply means someone already set the defaults for this process.
                    if (security < 0 && security != RpcETooLate && security != RpcEChangedMode)
                    {
                        failure = $"COM security could not be initialised (0x{security:X8}).";
                        return;
                    }
                }
                catch (Exception ex)
                {
                    failure = ex.Message;
                    return;
                }

                try
                {
                    var info = new RestorePointInfo
                    {
                        EventType = BeginSystemChange,
                        RestorePointType = ModifySettings,
                        SequenceNumber = 0,
                        Description = text,
                    };

                    created = SRSetRestorePointW(ref info, out var state);
                    statusCode = state.Status;
                }
                catch (DllNotFoundException)
                {
                    failure = "System Restore is not present on this edition of Windows.";
                }
                catch (EntryPointNotFoundException)
                {
                    failure = "System Restore is not present on this edition of Windows.";
                }
                catch (Exception ex)
                {
                    failure = ex.Message;
                }
            }
            finally
            {
                if (initialised) CoUninitialize();
                done.Set();
            }
        })
        {
            IsBackground = true,
            Name = "SystemRestore checkpoint",
        };

        try
        {
            thread.SetApartmentState(ApartmentState.STA);
        }
        catch (PlatformNotSupportedException)
        {
            // Only Windows can get here; ignore a runtime that refuses the apartment.
        }

        thread.Start();
        if (!done.Wait(TimeSpan.FromMinutes(5)))
        {
            status = 0;
            error = "Windows did not answer the restore point request within five minutes.";
            return false;
        }

        status = statusCode;
        error = created ? null : failure;
        return created;
    }

    /// <summary>The Windows error code of the last call, for diagnostics.</summary>
    public static string DescribeStatus(int status) =>
        status == 0 ? string.Empty : $"Windows reported 0x{status:X8}.";

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct RestorePointInfo
    {
        public int EventType;
        public int RestorePointType;
        public int SequenceNumber;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = MaxDescription)]
        public string Description;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct StateManagerStatus
    {
        public int Status;
        public long SequenceNumber;
    }

    [DllImport("srclient.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SRSetRestorePointW(ref RestorePointInfo info, out StateManagerStatus status);

    [DllImport("ole32.dll")]
    private static extern int CoInitializeEx(IntPtr reserved, int coInit);

    [DllImport("ole32.dll")]
    private static extern void CoUninitialize();

    [DllImport("ole32.dll")]
    private static extern int CoInitializeSecurity(
        IntPtr securityDescriptor,
        int authServiceCount,
        IntPtr authService,
        IntPtr reserved1,
        uint authnLevel,
        uint impLevel,
        IntPtr authList,
        uint capabilities,
        IntPtr reserved3);
}

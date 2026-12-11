using Microsoft.Win32;

namespace ACAI2.Rynth.UpdateHold;

internal sealed class UpdatePolicy : IDisposable
{
    private const string PolicyPath = @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU";
    private const string PolicyValue = "NoAutoUpdate";
    private const string RecoveryValue = "PreviousNoAutoUpdate";
    private readonly RegistryKey machine = RegistryKey.OpenBaseKey(
        RegistryHive.LocalMachine, RegistryView.Registry64);

    internal bool Hold()
    {
        using var policy = machine.CreateSubKey(PolicyPath);
        var current = policy.GetValue(PolicyValue);
        if (current is not null && (current is not int || policy.GetValueKind(PolicyValue) != RegistryValueKind.DWord))
            throw new InvalidOperationException("Windows Update has an unexpected NoAutoUpdate policy value.");

        using var recovery = machine.CreateSubKey(@"SOFTWARE\ACAI2\RynthUpdateHold");
        if (recovery.GetValue(RecoveryValue) is not null)
        {
            if (current is 1)
                return true;
            // Another policy writer changed the setting during the hold.
            // Release our checkpoint and stop monitoring until explicitly restarted.
            recovery.DeleteValue(RecoveryValue);
            throw new InvalidOperationException("Windows Update policy changed outside this app. Monitoring stopped.");
        }

        if (current is 1)
            return false;

        recovery.SetValue(RecoveryValue, current is int value ? $"DWORD:{value}" : "Missing");
        recovery.Flush();
        policy.SetValue(PolicyValue, 1, RegistryValueKind.DWord);
        return true;
    }

    internal void Restore()
    {
        using var recovery = machine.OpenSubKey(@"SOFTWARE\ACAI2\RynthUpdateHold", writable: true);
        if (recovery?.GetValue(RecoveryValue) is not string previous)
            return;

        using var policy = machine.OpenSubKey(PolicyPath, writable: true);
        if (policy?.GetValue(PolicyValue) is 1 && policy.GetValueKind(PolicyValue) == RegistryValueKind.DWord)
        {
            if (previous == "Missing")
                policy.DeleteValue(PolicyValue);
            else if (previous.StartsWith("DWORD:", StringComparison.Ordinal) &&
                int.TryParse(previous.AsSpan("DWORD:".Length), out int value))
                policy.SetValue(PolicyValue, value, RegistryValueKind.DWord);
            else
                throw new InvalidOperationException("The saved Windows Update setting is unreadable.");
            policy.Flush();
        }
        recovery.DeleteValue(RecoveryValue);
        recovery.Flush();
    }

    public void Dispose() => machine.Dispose();
}

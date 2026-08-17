using System;
using Microsoft.Win32;

namespace TurzxPatcher
{
    internal static class PowerModeRecovery
    {
        internal static void Handle(PowerModeChangedEventArgs e, Action scheduleRecovery)
        {
            if (e.Mode == PowerModes.Resume)
                scheduleRecovery();
        }
    }
}

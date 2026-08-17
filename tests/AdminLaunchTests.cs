using System;
using TurzxPatcher;

namespace TurzxPatcherTests
{
    class AdminLaunchTests
    {
        static int Main()
        {
            var arguments = AdminLaunch.BuildArguments(new[]
            {
                "--worker",
                @"C:\Program Files\TURZX"
            });
            const string expectedArguments = "--worker \"C:\\Program Files\\TURZX\"";
            if (arguments != expectedArguments)
                throw new InvalidOperationException("Elevated worker arguments were quoted incorrectly.");

            var recoveryScheduled = false;
            PowerModeRecovery.Handle(
                new Microsoft.Win32.PowerModeChangedEventArgs(Microsoft.Win32.PowerModes.Suspend),
                () => recoveryScheduled = true);
            if (recoveryScheduled)
                throw new InvalidOperationException("Suspend must not schedule resume recovery.");

            PowerModeRecovery.Handle(
                new Microsoft.Win32.PowerModeChangedEventArgs(Microsoft.Win32.PowerModes.Resume),
                () => recoveryScheduled = true);
            if (!recoveryScheduled)
                throw new InvalidOperationException("Resume must schedule recovery.");

            Console.WriteLine("AdminLaunch and PowerModeRecovery smoke tests passed.");
            return 0;
        }
    }
}

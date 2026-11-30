using System;
using System.Runtime.InteropServices;

public static class TestProgram
{
    [DllImport("kernel32.dll")]
    private static extern uint GetErrorMode();

    [DllImport("kernel32.dll")]
    private static extern uint SetErrorMode(uint mode);

    public static void Initialize()
    {
        AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs args)
        {
            try { Console.Error.WriteLine(args.ExceptionObject); }
            finally { Environment.Exit(1); }
        };

        if (Environment.OSVersion.Platform == PlatformID.Win32NT)
        {
            const uint failCriticalErrors = 0x0001;
            const uint noFaultDialog = 0x0002;
            SetErrorMode(GetErrorMode() | failCriticalErrors | noFaultDialog);
        }
    }

    public static int Run(Action tests)
    {
        try
        {
            Initialize();
            tests();
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            return 1;
        }
    }
}

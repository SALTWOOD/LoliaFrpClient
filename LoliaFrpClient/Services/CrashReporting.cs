using System;
using System.Diagnostics;
using System.IO;
using LoliaFrpClient.Core;
using Sentry;

namespace LoliaFrpClient.Services;

public static partial class CrashReporting
{
    private static readonly object Gate = new();
    private static bool _started;

    public static void Start()
    {
        lock (Gate)
        {
            if (_started || !Secrets.TryGetValue("SentryDsn", out var dsn) || dsn.Length == 0 ||
                !AppSettings.Current.CrashReporting) return;

            try
            {
                SentrySdk.Init(options =>
                {
                    options.Dsn = dsn;
                    options.Release = UpdateChecker.CurrentVersionText;
                    options.Environment = UpdateChecker.IsPrereleaseBuild ? "beta" : "production";
                    options.IsGlobalModeEnabled = true;
                    options.AutoSessionTracking = true;
                    options.CacheDirectoryPath = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        "LoliaFrpClient",
                        "sentry-cache");
                    options.SetBeforeSend((e, _) => e.Exception is OperationCanceledException ? null! : e);
                    options.SendDefaultPii = false;
                    options.DeduplicateMode = DeduplicateMode.All;
                });

                ErrorReporting.Sink = Capture;
                _started = true;
            }
            catch (Exception ex)
            {
                Trace.WriteLine($"[crash-reporting] init failed: {ex.GetType().Name}: {ex.Message}");
            }
        }
    }

    public static void Capture(Exception exception, string? context = null)
    {
        if (!_started || !SentrySdk.IsEnabled) return;
        if (exception is OperationCanceledException) return;

        try
        {
            SentrySdk.CaptureException(exception, scope =>
            {
                if (!string.IsNullOrWhiteSpace(context)) scope.SetTag("error.context", context);
            });
        }
        catch (Exception ex)
        {
            Trace.WriteLine($"[crash-reporting] capture failed: {ex.GetType().Name}: {ex.Message}");
        }
    }

    public static void SetEnabled(bool enabled)
    {
        if (enabled) Start();
        else Shutdown();
    }

    public static void Shutdown()
    {
        lock (Gate)
        {
            if (!_started) return;

            ErrorReporting.Sink = null;
            _started = false;

            try
            {
                SentrySdk.Close();
            }
            catch (Exception ex)
            {
                Trace.WriteLine($"[crash-reporting] shutdown failed: {ex.GetType().Name}: {ex.Message}");
            }
        }
    }
}

namespace LoliaFrpClient.Core;

public static class ErrorReporting
{
    public static Action<Exception, string>? Sink { get; set; }

    internal static void Report(Exception exception, string context)
    {
        try
        {
            Sink?.Invoke(exception, context);
        }
        catch (Exception)
        {
        }
    }
}

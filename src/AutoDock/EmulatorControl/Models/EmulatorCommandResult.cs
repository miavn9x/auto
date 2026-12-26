namespace AutoDock.EmulatorControl.Models;

public sealed record EmulatorCommandResult(bool Succeeded, string Message)
{
    public static EmulatorCommandResult Unsupported(string message) => new(false, message);
    public static EmulatorCommandResult Failed(string message) => new(false, message);
    public static EmulatorCommandResult Success(string message) => new(true, message);
}

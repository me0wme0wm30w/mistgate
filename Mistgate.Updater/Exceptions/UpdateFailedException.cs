namespace Mistgate.Updater.Exceptions;

/// <summary>
/// An expected reason the update cannot go ahead (live service answer, verification mismatch, unusable data). The boot run logs
/// its message without a stack trace and keeps serving the installed data.
/// </summary>
public sealed class UpdateFailedException(string message, Exception? inner = null) : Exception(message, inner);

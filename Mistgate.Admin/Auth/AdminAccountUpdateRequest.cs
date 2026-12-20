using Mistgate.Domain.Admin;

namespace Mistgate.Admin.Auth;

/// <summary>Changes to an admin account; null fields stay as they are. A new password ends the account's sessions.</summary>
public sealed record AdminAccountUpdateRequest(AdminRole? Role = null, bool? Disabled = null, string? Password = null);

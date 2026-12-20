using Mistgate.Domain.Admin;

namespace Mistgate.Admin.Auth;

public sealed record AdminAccountCreateRequest(string Username, string Password, AdminRole Role);

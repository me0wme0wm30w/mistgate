namespace Mistgate.Domain.Accounts;

/// <summary>
/// A player account. Identity comes from the auth service (guest DeviceID, or an SDK channel + token).
/// </summary>
public sealed class Account
{
    public long Id { get; set; }

    /// <summary>Unique login identity, e.g. "guest:dln1-dn1d-ckdp-ykj0-4wdfXwEn" or "device:d843ae8fbae3".</summary>
    public string Login { get; set; } = "";

    /// <summary>
    /// Key handed to the client by /auth/checkAuthVerify and presented back in CLIENT_FRONT_SERVICE_AUTH.
    /// </summary>
    public string PlayerKey { get; set; } = "";

    public string LanguageCode { get; set; } = "en";
    public bool PushAgree { get; set; }
    public bool NightPushAgree { get; set; }
    public DateTime? TermsAgreedAt { get; set; }
    public string? BirthDate { get; set; }

    /// <summary>Postal code the player entered with its personal details (/auth/privacy).</summary>
    public string? ZipCode { get; set; }

    /// <summary>Operator ban: logins are refused until this time (UTC). Null = not banned.</summary>
    public DateTime? BannedUntil { get; set; }

    /// <summary>Why the operator banned the account (shown in the admin panel only).</summary>
    public string? BanReason { get; set; }

    /// <summary>
    /// Keys handed out up to this time (UTC) no longer resume a session after a disconnect: set by an operator kick or
    /// ban. Null = none revoked.
    /// </summary>
    public DateTime? KeysRevokedAt { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? LastLoginAt { get; set; }

    public List<Characters.Character> Characters { get; set; } = [];
}

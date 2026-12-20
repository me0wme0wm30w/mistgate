# Admin API

The operator panel's JSON API, served by the HTTP port under `/admin/api`. The machine-readable contract is the OpenAPI
document `GET /admin/api/openapi/admin.json` (a copy is kept in [admin-openapi.json](admin-openapi.json)).

All logic lives in the admin application services of `Mistgate.Admin` (`AdminAuthService`, `AdminAccountService`,
`AdminSettingsService`, `AdminPlayerService`, `AdminModerationService`, `AdminPlayerSupportService`,
`AdminAnnouncementService`, `AdminWorldBossService`, `AdminGuildWarService`, `AdminStatusService`,
`AdminMaintenanceService`, `AdminAuditService`, and `AdminLookupService` for item / currency / stage / monster names). The
endpoints are thin wrappers; web UI components (`Mistgate.Admin/Components`) call the same services directly, passing the
signed-in admin's username as the actor.

## Web panel

`/admin` serves the web panel (Razor components rendered by the server, Bootstrap 5; every file is served locally, no
CDN). Pages are interactive over a live connection (`/admin/_blazor`); sign-in, first-run setup and password change are plain
forms. The panel sits behind the same gate, cookie and role policies as the API; viewers see every page read-only.

| Page | Path | Role | Actions |
|---|---|---|---|
| Sign-in / first-run setup | `/admin/login`, `/admin/setup` | anyone | setup token -> first owner |
| Change password | `/admin/account/password` | viewer | |
| Dashboard | `/admin/` | viewer | refreshed every 5 s |
| Game settings | `/admin/settings` | viewer (owner edits) | save, reset, history |
| Players | `/admin/players`, `/admin/players/{id}` | viewer (gamemaster acts) | kick, mute, ban, gift mail, move to safety |
| Announcements | `/admin/announcements` | viewer (gamemaster acts) | send now, schedule, cancel |
| World bosses / guild wars | `/admin/world-bosses`, `/admin/guild-wars` | viewer (gamemaster acts) | spawn / despawn; open, end, back to schedule, call off |
| Maintenance | `/admin/maintenance` | viewer (owner stops) | graceful stop (typed confirmation) |
| Admins | `/admin/admins` | owner | create, role, enable / disable, reset password, delete |
| Audit log | `/admin/audit` | viewer | filters, paging |

The panel shows times in the viewer's time zone (from the browser) and reads typed times in it; the API stays UTC. The light / dark theme is kept in the browser.

## Access

- Off by default: `Mistgate:Admin:Enabled = true` turns it on. While it is off every `/admin` path answers 404, except the local stop
  path (below).
- Loopback only: requests from other addresses get 404 unless `Mistgate:Admin:AllowRemote = true`. Put a TLS reverse proxy in front
  before allowing remote access. Behind a reverse proxy on the same machine every request looks local, and inside Docker requests
  from the host do not (see DEPLOY.md section 12).
- Request bodies under `/admin` are never written to the request log.
- Unknown paths under `/admin` answer 404.

## Authentication

Cookie authentication (`mistgate_admin`, HttpOnly, SameSite=Strict, path `/admin`, sliding expiry of `Mistgate:Admin:SessionHours`).
Passwords are hashed with ASP.NET Core Identity's `PasswordHasher` (at least 10 characters). A password change, role change or
disable ends the account's other sessions at their next request.

**First run.** While no admin account exists, `GET /admin/api/auth/setup` answers `{"setupRequired": true}` and
`POST /admin/api/auth/setup` creates the first owner with the one-time setup token: `Mistgate:Admin:SetupToken`, or a random token
written to the server log at boot (`admin: no admin account yet; first-run setup token: ...`). There is no default password.

**Rate limit.** Setup, sign-in and the stop path accept `Mistgate:Admin:LoginAttemptsPerMinute` (default 5) requests per client address
per minute; more answer 429.

**Roles** (each includes the ones below):

| Role | May |
|---|---|
| `Owner` | everything: settings, admin accounts, graceful stop |
| `Gamemaster` | player actions, announcements, world events |
| `Viewer` | read everything (status, players, settings, schedules, audit log) |

Unauthenticated API calls answer 401, missing role 403. Errors are RFC 7807 problem documents (`detail` holds the reason).
JSON uses camelCase; enums are their names (`"Owner"`, `"StrongPoint"`); times are UTC ISO-8601.

## Endpoints

### Auth (`/admin/api/auth`)

| Method | Path | Role | Body | Answer |
|---|---|---|---|---|
| GET | `/auth/setup` | anyone | | `AdminSetupState` |
| POST | `/auth/setup` | anyone (token) | `{token, username, password}` | `AdminAccountView` + session cookie; 401 wrong token, 409 already done |
| POST | `/auth/login` | anyone | `{username, password}` | `AdminAccountView` + session cookie; 401 |
| POST | `/auth/logout` | anyone | | 204 |
| GET | `/auth/me` | viewer | | `AdminAccountView` |
| POST | `/auth/password` | viewer | `{currentPassword, newPassword}` | `AdminAccountView` (session renewed) |

### Admin accounts (`/admin/api/admins`, owner)

| Method | Path | Body | Answer |
|---|---|---|---|
| GET | `/admins` | | `AdminAccountView[]` |
| POST | `/admins` | `{username, password, role}` | `AdminAccountView`; 409 name taken |
| PATCH | `/admins/{id}` | `{role?, disabled?, password?}` | `AdminAccountView`; 400 when it would leave no enabled owner or demote yourself |
| DELETE | `/admins/{id}` | | `AdminAccountView`; 409 yourself / last owner |

### Status and audit

| Method | Path | Role | Answer |
|---|---|---|---|
| GET | `/status` | viewer | `AdminStatusView`: version, node, cluster mode, start time, uptime, memory, players online (total and per world), zones, drain state, settings waiting for a restart |
| GET | `/audit?action=&target=&actor=&beforeId=&limit=` | viewer | `AdminAuditEntry[]`, newest first; `action` is a prefix (`player.`), paging with `beforeId` |

Audit actions: `admin.setup`, `admin.login`, `admin.login-failed`, `admin.password`, `admin.account-create|update|delete`,
`settings.update|reset`, `player.kick|ban|unban|mute|unmute|mail|teleport`, `notice.send|schedule|cancel`,
`boss.spawn|despawn`, `guildwar.force|end|clear|cancel`, `maintenance.stop`.

### Settings (`/admin/api/settings`)

| Method | Path | Role | Body | Answer |
|---|---|---|---|---|
| GET | `/settings` | viewer | | `AdminSettingView[]` |
| GET | `/settings/{key}` | viewer | | `AdminSettingView`; 404 |
| PUT | `/settings/{key}` | owner | `{value}` | `AdminSettingView`; 400 invalid (reason in `detail`), 404 unknown |
| DELETE | `/settings/{key}` | owner | | `AdminSettingView` (back to the file value) |
| GET | `/settings/history?beforeId=&limit=` | viewer | | `AdminAuditEntry[]` of every setting |
| GET | `/settings/{key}/history` | viewer | | `AdminAuditEntry[]` of one setting (`oldValue` / `newValue` are JSON) |

`AdminSettingView`: `key` (e.g. `ExpRatePercent`, `Developer.GamemasterCommands`; case-insensitive in paths), `configKey`
(`Mistgate:ExpRatePercent`), `group`, `label`, `description`, `kind` (`Integer`, `Number`, `Boolean`, `Text`, `Choice`, `TextList`,
`IntegerMap`), `tier` (`Game`, `Developer`), `apply` (`Live`, `Restart`), `min`, `max`, `unit`, `allowedValues` (for `Choice`),
`official` (how the default relates to the official game), and the values `default` (official), `file` (configuration files at
boot), `override` (stored operator value or null), `effective` (in force) and `restartPending`.

The `value` of a PUT has the JSON shape of the kind: a number, `true`/`false`, a string, a choice name (`"After"`), a list of
strings (`["StrongPoint:101"]`) or an object of numbers (`{"Base_Accuracy": 1000}`). See [settings.md](settings.md).

### Players (`/admin/api/players`, `/admin/api/accounts`)

| Method | Path | Role | Body | Answer |
|---|---|---|---|---|
| GET | `/players?query=&limit=` | viewer | | `AdminPlayerSummary[]` (name contains `query`, or character / account id) |
| GET | `/players/{id}` | viewer | | `AdminPlayerDetail`: summary, exp, combat point, play time, location, currencies, inventory |
| POST | `/players/{id}/kick` | gamemaster | `{reason?}` (optional) | `AdminActionResult` (`kicked` / `not online`) |
| POST | `/players/{id}/mute` | gamemaster | `{minutes, reason?}` | `AdminActionResult`: chat lines and whispers are dropped until then |
| DELETE | `/players/{id}/mute` | gamemaster | | `AdminActionResult` |
| POST | `/players/{id}/mail` | gamemaster | `{title, message, items?: [{itemId, count}], currencies?: [{costSubType, amount}]}` | `AdminActionResult` (`id` = mail id); system mail from "GM", at most 10 attachments |
| POST | `/players/{id}/teleport-to-safety` | gamemaster | | `AdminActionResult`: an online character is warped to its stage's safe spot, an offline one placed there for its next login |
| GET | `/accounts/{id}` | viewer | | `AdminAccountDetail`: login, ban state, characters |
| POST | `/accounts/{id}/ban` | gamemaster | `{minutes?, reason?}` (no minutes = until lifted) | `AdminActionResult`: logins are refused and online characters disconnected |
| DELETE | `/accounts/{id}/ban` | gamemaster | | `AdminActionResult` |

`online` and kicks cover the node that answers; in a cluster a kick reaches the node holding the connection.

### Announcements (`/admin/api/announcements`)

| Method | Path | Role | Body | Answer |
|---|---|---|---|---|
| POST | `/announcements` | gamemaster | `{message, durationSeconds}` | `AdminNoticeResult` (players of this node that received it; other nodes show it to theirs) |
| GET | `/announcements/scheduled` | viewer | | `AdminScheduledNoticeView[]` |
| POST | `/announcements/scheduled` | gamemaster | `{message, startsAt, repeatMinutes, endsAt?, durationSeconds}` | `AdminScheduledNoticeView` |
| DELETE | `/announcements/scheduled/{id}` | gamemaster | | `AdminScheduledNoticeView` |

A notice is the banner every online player sees (the same one as the maintenance notice). Scheduled notices are checked every
10 seconds; a one-off notice is removed after it is shown, a repeating one moves to its next time (missed times are skipped).

### World events

| Method | Path | Role | Body | Answer |
|---|---|---|---|---|
| GET | `/world-bosses` | viewer | | `AdminBossScheduleView[]`: schedule, next start (UTC), bosses up now |
| POST | `/world-bosses/{timelineId}/spawn` | gamemaster | | `AdminActionResult`; 409 when the boss is already up everywhere |
| POST | `/world-bosses/{timelineId}/despawn` | gamemaster | | `AdminActionResult` |
| GET | `/guild-wars` | viewer | | `AdminWarSiteView[]`: phase, round, windows, forced / sealed / cancelled |
| POST | `/guild-wars/{kind}/{siteId}/force` | gamemaster | `{application?, round?, readyMinutes?, battleMinutes?, applicationMinutes?}` | `AdminWarSiteView`: opens the site now (registration, or a round) |
| POST | `/guild-wars/{kind}/{siteId}/end` | gamemaster | | ends the current phase of an operator run (409 when none) |
| DELETE | `/guild-wars/{kind}/{siteId}/force` | gamemaster | | back to the table schedule (409 when no run) |
| POST | `/guild-wars/{kind}/{siteId}/cancel` | gamemaster | | calls the current cycle off |

`kind`: `Tournament`, `Sabuk`, `Siege`, `StrongPoint`, `Plunder`, `DarkAltar` (any case). Sealing sites is the
`GuildWarSealedSites` setting. The boss and war clocks run on the node that answers: in a cluster use the node hosting the world /
the cross-server content.

### Maintenance

| Method | Path | Role | Answer |
|---|---|---|---|
| GET | `/maintenance` | viewer | `AdminMaintenanceView` (`stopping`, `draining`, `playersOnline`, `graceSeconds`) |
| POST | `/maintenance/stop` | owner, or the local stop token | 202 `AdminMaintenanceView`: the graceful stop (drain, saves, exit) begins; it cannot be called back |

**Local stop path.** `POST /admin/api/maintenance/stop` with header `X-Mistgate-Stop-Token: <content of admin.stop-token>` is accepted
from loopback clients without signing in, even while the panel is disabled. The server writes the token at boot next to
`auth.secret` (or at `Mistgate:Admin:StopTokenPath`), readable only by its own account. Deploy scripts use it to stop a running
server gracefully:

```sh
curl -s -f -X POST -H "X-Mistgate-Stop-Token: $(tr -d '[:space:]' < admin.stop-token)" \
  http://127.0.0.1:8080/admin/api/maintenance/stop
# then wait for the process to exit (at most DrainGraceSeconds + 60 s)
```

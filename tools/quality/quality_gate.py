"""Quality gate for the Mistgate server source (server/Mistgate.*). Prints every violation and exits 1 if there is any.
usage: python -I quality_gate.py

Checks (hand-written code only: Migrations, obj/, bin/ and the generated protocol code are skipped; Razor components
(.razor) get the file, method (in their @code blocks), line, local and fqn checks; their code-behind .razor.cs files are
plain C# sources):
  types      one top-level type per file (one_type_per_file.py)
  handlers   handler audit: every client request id has a typed [Packet] handler (handler_audit.py exit code)
  file       files longer than MAX_FILE_LINES
  method     methods / constructors / local functions longer than MAX_METHOD_LINES
  deps       classes whose constructor (primary or regular) takes more than MAX_CTOR_DEPS parameters
  line       code lines longer than MAX_CODE_LINE (comments and attribute lines excluded)
  local      one-letter local variables (loop indices i/j/k and coordinates x/y/z excepted)
  selfcmp    a member compared with itself (x.A == x.A): always true/false, usually a lambda parameter shadowing an outer name
  fqn        inline fully-qualified Mistgate.* names outside using / namespace lines (use a using directive)
  services   a Services/ folder under Mistgate.Game, or a *Service class at the Mistgate.Game root (services live in area folders)
  shops      shop services taking RewardService directly (they must use ShopRewardService: bag-full -> shop mail)
  asyncvoid  async void that is not an event handler (subscribed with +=) whose whole body is one try/catch
  layers     csproj ProjectReferences outside the allowed layer graph (ALLOWED_REFERENCES)
  results    a reply refusal with a critical result code (docs/result-codes.md) in Mistgate.Server/Handlers or Mistgate.Game: a
             literal 1 for Result / ErrorCode / ErrorId / Error, a *Fail* / *Err* constant of 1, or a PacketError member
             of the critical class other than the session-ending ones (SESSION_ERRORS)
Justified exceptions go in ALLOWLIST with a reason; keep it tiny.
"""
import os, re, subprocess, sys
import xml.etree.ElementTree as ET

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)   # python -I does not put the script folder on sys.path
from one_type_per_file import multi_type_files  # noqa: E402

# ---------------------------------------------------------------- thresholds
MAX_FILE_LINES = 400
MAX_METHOD_LINES = 60
MAX_CTOR_DEPS = 8
MAX_CODE_LINE = 140
SHORT_LOCAL_OK = set('ijkxyz')
SELF_COMPARE = re.compile(r'\b([A-Za-z_]\w*)\.(\w+)\s*(?:==|!=|<=|>=|<|>)\s*\1\.\2\b(?!\s*\()')
SHORT_LOCAL = re.compile(r'^\s*(?:var|int|long|uint|ulong|string|bool|float|double|decimal)\s+([a-zA-Z])\s*=', re.M)

SERVER = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
SKIP_DIRS = {'obj', 'bin', 'Migrations'}
GENERATED_PROJECTS = {'Mistgate.Protocol'}   # protoc output only

# project -> projects it may reference (directly); references only point downward
ALLOWED_REFERENCES = {
    'Mistgate.Protocol': set(),
    'Mistgate.Config': set(),
    'Mistgate.Domain': {'Mistgate.Config'},
    'Mistgate.GameData': {'Mistgate.Config', 'Mistgate.Domain'},
    'Mistgate.Persistence': {'Mistgate.Config', 'Mistgate.Domain'},
    'Mistgate.Persistence.Postgres': {'Mistgate.Config', 'Mistgate.Domain', 'Mistgate.Persistence'},   # PostgreSQL provider + its migrations
    'Mistgate.Net': {'Mistgate.Protocol', 'Mistgate.Config'},
    'Mistgate.Cluster': set(),                     # cluster bus / store contracts + in-process implementation
    'Mistgate.Cluster.Redis': {'Mistgate.Cluster'},    # Redis transport, referenced by the host only
    'Mistgate.Updater': {'Mistgate.Config', 'Mistgate.Protocol'},   # boot-time client data updater, referenced by the host only
    'Mistgate.Updater.Tests': {'Mistgate.Updater', 'Mistgate.Config', 'Mistgate.Protocol'},
    'Mistgate.Game': {'Mistgate.Protocol', 'Mistgate.Config', 'Mistgate.Domain', 'Mistgate.GameData', 'Mistgate.Persistence', 'Mistgate.Net', 'Mistgate.Cluster'},
    'Mistgate.Admin': {'Mistgate.Protocol', 'Mistgate.Config', 'Mistgate.Domain', 'Mistgate.GameData', 'Mistgate.Persistence', 'Mistgate.Net', 'Mistgate.Cluster',
                   'Mistgate.Game'},   # operator panel: admin services, /admin/api and the UI components
    'Mistgate.Server': {'Mistgate.Admin', 'Mistgate.Protocol', 'Mistgate.Config', 'Mistgate.Domain', 'Mistgate.GameData', 'Mistgate.Persistence', 'Mistgate.Persistence.Postgres',
                    'Mistgate.Net', 'Mistgate.Cluster', 'Mistgate.Cluster.Redis', 'Mistgate.Game', 'Mistgate.Updater'},
    'Mistgate.Server.Tests': {'Mistgate.Admin', 'Mistgate.Protocol', 'Mistgate.Config', 'Mistgate.Domain', 'Mistgate.GameData', 'Mistgate.Persistence', 'Mistgate.Persistence.Postgres',
                          'Mistgate.Net', 'Mistgate.Cluster', 'Mistgate.Cluster.Redis', 'Mistgate.Game', 'Mistgate.Server'},
}

# PacketError members of the error table's critical class (STRING_ERROR.ErrorType 99): the player's game ends when a
# reply carries one, so a refusal never uses them (docs/result-codes.md)
CRITICAL_ERRORS = {
    'DbNotData', 'DbDuplicateData', 'DbNotInput', 'DbWrongIncreaseDecreaseValue', 'DbNotChangeData', 'DbUndefinedValue',
    'DbDeadlock', 'DbDifferentServerData', 'DbNotExistsAccount', 'DbNotExistsCharacter', 'DbAlreadyExistsJob',
    'DbAlreadyExistsNickname', 'DbUndefinedCostType', 'DbCaughtShortCost', 'DbNotExistsItem', 'DbAlreadyExistsItem',
    'DbCaughtShortItemStackCount', 'DbNotMyItem', 'DbNotStackItem', 'DbMyItem', 'DbNotExistsCostume',
    'DbAlreadyExitstCostume', 'DbNotExistsQuest', 'DbAlreadyExistsQuest', 'DbNotComplateQuest', 'DbReciveQuestReward',
    'DbNotExistsAchievement', 'DbAlreadyExistsAchievement', 'DbNotReciveAchievementReward', 'DbAlreadyExistsSkill',
    'DbAlreadyExistsVehicle', 'CommonSystem', 'CommonDb', 'CommonDifferentUid', 'CommonWrongInputData',
    'CommonNotExistsUid', 'CommonNotExistsCharacter', 'CommonDuplicateUid', 'CommonNotResource', 'CommonNotTable',
    'CommonTooShortString', 'CommonNotEnoughTimeticket', 'CommonFailSetDataNotTable', 'CommonServerChracterCreateLimit',
    'CommonNotEvent', 'CommonClientCheck', 'CommonKickUser', 'CommonKickUserNotPermittedProgram',
    'CommonWarphackCheckUser', 'AuthErrorUncheaterFailed', 'ServerChangeRequestCharacter',
    'ServerChangeNotArrivalCharacter', 'ServerExpeditionNotExistAuthKey',
}
# critical members whose meaning is the end of the session: a request on a connection without a character, a second
# sign-in, a kick, a failed transit key, a character in transfer
SESSION_ERRORS = {
    'CommonNotExistsCharacter', 'CommonDuplicateUid', 'CommonKickUser', 'CommonKickUserNotPermittedProgram',
    'CommonWarphackCheckUser', 'CommonServerChracterCreateLimit', 'AuthErrorUncheaterFailed',
    'ServerChangeRequestCharacter', 'ServerChangeNotArrivalCharacter', 'ServerExpeditionNotExistAuthKey',
}
RESULT_FIELD = r'\b(?:Result|ErrorCode|ErrorId|Error)\s*=\s*'
RESULT_ONE = re.compile(RESULT_FIELD + r'(?:\(\w+\)\s*)?1[uU]?\s*[,;}]|' + RESULT_FIELD + r'[^;,{}]*\?\s*0[uU]?\s*:\s*1[uU]?\b')
FAIL_CONST = re.compile(r'\bconst\s+\w+\s+\w*(?:Fail|Err)\w*\s*=\s*1[uU]?\s*;')
PACKET_ERROR = re.compile(r'\bPacketError\.(\w+)')
RESULT_SCOPES = ('Mistgate.Server/Handlers/', 'Mistgate.Game/')

# (check, "path relative to server/[:member]") -> reason. Keep it tiny.
ALLOWLIST = {
}

# ---------------------------------------------------------------- source helpers
KEYWORDS = {'if', 'for', 'foreach', 'while', 'switch', 'catch', 'using', 'lock', 'fixed', 'return', 'new', 'nameof', 'typeof',
            'sizeof', 'default', 'checked', 'unchecked', 'when', 'await', 'throw', 'yield', 'else', 'in', 'is', 'as', 'case',
            'base', 'this', 'stackalloc', 'var', 'select', 'where', 'from', 'let', 'on', 'equals', 'by', 'get', 'set', 'init'}
TYPE_KEYWORDS = {'class', 'record', 'struct', 'interface', 'enum', 'delegate'}


def mask(s):
    """Comments, string and char literals replaced by spaces (newlines kept), so code regexes see code only."""
    out, n, i = list(s), len(s), 0

    def blank(a, b):
        for k in range(a, min(b, n)):
            if out[k] != '\n':
                out[k] = ' '

    def skip_char(j):
        j += 1
        j += 2 if j < n and s[j] == '\\' else 1
        while j < n and s[j] != "'":
            j += 1
        return j + 1

    def skip_string(j):
        pre = ''
        while j < n and s[j] in '$@':
            pre += s[j]; j += 1
        if s.startswith('"""', j):
            q = 0
            while j < n and s[j] == '"':
                q += 1; j += 1
            return s.find('"' * q, j) + q
        j += 1
        interp, verb = '$' in pre, '@' in pre
        while j < n:
            c = s[j]
            if verb and c == '"':
                if j + 1 < n and s[j + 1] == '"':
                    j += 2; continue
                return j + 1
            if not verb and c == '\\':
                j += 2; continue
            if not verb and c == '"':
                return j + 1
            if interp and c == '{':
                if j + 1 < n and s[j + 1] == '{':
                    j += 2; continue
                depth, j = 1, j + 1
                while j < n and depth:
                    if s[j] == '"' or (s[j] in '$@' and j + 1 < n and s[j + 1] in '"$@'):
                        j = skip_string(j); continue
                    if s[j] == "'":
                        j = skip_char(j); continue
                    depth += {'{': 1, '}': -1}.get(s[j], 0)
                    j += 1
                continue
            j += 1
        return j

    while i < n:
        if s.startswith('//', i):
            j = s.find('\n', i); j = n if j < 0 else j
        elif s.startswith('/*', i):
            j = s.find('*/', i + 2) + 2
        elif s[i] == '"' or (s[i] in '$@' and i + 1 < n and s[i + 1] in '"$@' and not (i and (s[i - 1].isalnum() or s[i - 1] == '_'))):
            j = skip_string(i)
        elif s[i] == "'":
            j = skip_char(i)
        else:
            i += 1; continue
        blank(i, j); i = j
    return ''.join(out)


def match_close(code, i, open_ch, close_ch):
    """index of the bracket closing the one at code[i]"""
    depth = 0
    for j in range(i, len(code)):
        if code[j] == open_ch:
            depth += 1
        elif code[j] == close_ch:
            depth -= 1
            if depth == 0:
                return j
    return len(code) - 1


def split_params(text):
    """top-level comma separated parameters"""
    parts, depth, cur = [], 0, ''
    for c in text:
        if c in '<([{':
            depth += 1
        elif c in '>)]}':
            depth -= 1
        if c == ',' and depth == 0:
            parts.append(cur); cur = ''
        else:
            cur += c
    if cur.strip():
        parts.append(cur)
    return [p.strip() for p in parts if p.strip()]


def line_of(code, i):
    return code.count('\n', 0, i) + 1


def sources():
    """(relative path, text, masked code) for every hand-written .cs file"""
    for proj in sorted(os.listdir(SERVER)):
        if not proj.startswith('Mistgate.') or proj in GENERATED_PROJECTS or not os.path.isdir(f'{SERVER}/{proj}'):
            continue
        for dp, dn, fn in os.walk(f'{SERVER}/{proj}'):
            dn[:] = [d for d in dn if d not in SKIP_DIRS]
            for f in fn:
                if f.endswith('.cs'):
                    p = os.path.join(dp, f)
                    text = open(p, encoding='utf-8-sig').read()
                    yield os.path.relpath(p, SERVER).replace(os.sep, '/'), text, mask(text)


def razor_sources():
    """(relative path, text, code) for every .razor component; code keeps only the C# of its @code blocks (masked like
    .cs sources, everything else blanked with the newlines kept, so line numbers match)"""
    for proj in sorted(os.listdir(SERVER)):
        if not proj.startswith('Mistgate.') or proj in GENERATED_PROJECTS or not os.path.isdir(f'{SERVER}/{proj}'):
            continue
        for dp, dn, fn in os.walk(f'{SERVER}/{proj}'):
            dn[:] = [d for d in dn if d not in SKIP_DIRS]
            for f in fn:
                if f.endswith('.razor'):
                    p = os.path.join(dp, f)
                    text = open(p, encoding='utf-8-sig').read()
                    yield os.path.relpath(p, SERVER).replace(os.sep, '/'), text, razor_code(text)


def razor_code(text):
    """the @code blocks of a component, masked; the markup around them blanked"""
    out = re.sub(r'[^\n]', ' ', text)
    for m in re.finditer(r'(?m)^@code\s*\{', text):
        start = m.end() - 1
        rest = mask(text[start:])
        end = start + match_close(rest, 0, '{', '}')
        out = out[:start] + rest[:end - start + 1] + out[end + 1:]
    return out


def check_razor_fqn(rel, text, out):
    for i, line in enumerate(text.splitlines(), 1):
        if re.match(r'\s*@(using|namespace|inherits)\b', line):
            continue
        for m in re.finditer(r'(?<![\w.:/])Mistgate\.[A-Z]\w*(?:\.\w+)*', line):
            out.append(('fqn', rel, f'line {i}: {m.group(0)}'))


# ---------------------------------------------------------------- checks
HEADER = re.compile(r'(?m)^[ \t]*(?:\[[^\]\n]*\][ \t]*)*((?:(?:public|private|protected|internal|static|async|override|virtual|sealed|'
                    r'abstract|extern|unsafe|new|partial|readonly|file|required)\s+)*)'
                    r'((?:[\w.]+(?:<[^>\n]*>)?[?\[\]]*|\([^()\n]*\)[?\[\]]*)[ \t]+)?(@?\w+)[ \t]*(<[^>\n]*>)?[ \t]*\(')
TYPE_DECL = re.compile(r'\b(class|record(?:\s+struct|\s+class)?|struct)\s+(\w+)\s*(?:<[^>]*>)?\s*(\()?')


def methods(code):
    """(name, start line, end line, body start, body end) for each method-like member with a body"""
    for m in HEADER.finditer(code):
        rtype = (m.group(2) or '').strip()
        name = m.group(3)
        first = rtype.split()[0] if rtype else ''
        if name in KEYWORDS or name in TYPE_KEYWORDS or first in KEYWORDS or first in TYPE_KEYWORDS or rtype.endswith('='):
            continue
        if '(' in rtype and not re.search(r'\)\s*$', rtype) and not rtype.startswith('('):
            continue
        p_open = m.end() - 1
        p_close = match_close(code, p_open, '(', ')')
        k = p_close + 1
        tail = re.match(r'\s*(?::\s*(?:base|this)\s*\([^{;]*?\)\s*)?(?:where\s[^{;=]*?)?\s*(\{|=>)', code[k:])
        if not tail:
            continue
        b = k + tail.start(1)
        if tail.group(1) == '{':
            e = match_close(code, b, '{', '}')
        else:   # expression body: up to the ';' at bracket depth 0
            depth, e = 0, b
            while e < len(code):
                c = code[e]
                depth += 1 if c in '({[' else -1 if c in ')}]' else 0
                if c == ';' and depth <= 0:
                    break
                e += 1
        yield name, line_of(code, m.start(3)), line_of(code, e), b, e


def check_files(rel, text, code, out):
    n = text.count('\n') + (0 if text.endswith('\n') else 1)
    if n > MAX_FILE_LINES:
        out.append(('file', rel, f'{n} lines (max {MAX_FILE_LINES})'))
    for name, a, z, _, _ in methods(code):
        if z - a + 1 > MAX_METHOD_LINES:
            out.append(('method', f'{rel}:{name}', f'line {a}: {z - a + 1} lines (max {MAX_METHOD_LINES})'))


def check_readability(rel, text, out):
    for number, line in enumerate(text.splitlines(), 1):
        stripped = line.lstrip()
        if len(line) > MAX_CODE_LINE and not stripped.startswith(('//', '[')):
            out.append(('line', f'{rel}:{number}', f'{len(line)} characters (max {MAX_CODE_LINE})'))
    for number, line in enumerate(text.splitlines(), 1):
        if not line.lstrip().startswith('//') and SELF_COMPARE.search(line):
            out.append(('selfcmp', f'{rel}:{number}', line.strip()[:100]))
    for match in SHORT_LOCAL.finditer(text):
        if match.group(1) not in SHORT_LOCAL_OK:
            out.append(('local', f'{rel}:{text.count(chr(10), 0, match.start()) + 1}', f'one-letter local "{match.group(1)}"'))


def check_deps(rel, code, out):
    for m in TYPE_DECL.finditer(code):
        kind, name, primary = m.group(1), m.group(2), m.group(3)
        if kind.startswith('record'):
            continue   # positional record parameters are data, not dependencies
        if primary:
            close = match_close(code, m.end() - 1, '(', ')')
            n = len(split_params(code[m.end():close]))
            if n > MAX_CTOR_DEPS:
                out.append(('deps', f'{rel}:{name}', f'primary constructor takes {n} parameters (max {MAX_CTOR_DEPS})'))
        for c in re.finditer(r'(?m)^\s*(?:public|private|protected|internal)\s+' + re.escape(name) + r'\s*\(', code):
            close = match_close(code, c.end() - 1, '(', ')')
            n = len(split_params(code[c.end():close]))
            if n > MAX_CTOR_DEPS:
                out.append(('deps', f'{rel}:{name}', f'constructor takes {n} parameters (max {MAX_CTOR_DEPS})'))


def check_fqn(rel, code, out):
    for i, line in enumerate(code.split('\n'), 1):
        if re.match(r'\s*(global\s+)?(using|namespace)\b', line):
            continue
        for m in re.finditer(r'(?<![\w.])Mistgate\.[A-Z]\w*(?:\.\w+)*', line):
            out.append(('fqn', rel, f'line {i}: {m.group(0)}'))


def check_services(rel, text, code, out):
    if not rel.startswith('Mistgate.Game/'):
        return
    folders = rel.split('/')[1:-1]
    name = os.path.basename(rel)[:-3]
    if 'Services' in folders:
        out.append(('services', rel, 'Services/ folder: put the file flat in its area folder (Mistgate.Game/<Area>/...)'))
    if not folders and re.search(r'\bclass\s+\w+Service\b', code):
        out.append(('services', rel, f'{name}: *Service class at the Mistgate.Game root (move it to its area folder)'))
    if 'Shop' in name and name != 'ShopRewardService':
        decl = re.search(r'class\s+' + name + r'\s*\(([^)]*)\)', code)
        if decl and re.search(r'\bRewardService\b', decl.group(1)):
            out.append(('shops', rel, 'takes RewardService: use ShopRewardService so bag-full rewards go to the shop delivery mail'))


def check_async_void(rel, code, out):
    for m in re.finditer(r'\basync\s+void\s+(\w+)\s*\(', code):
        name = m.group(1)
        close = match_close(code, m.end() - 1, '(', ')')
        brace = code.find('{', close)
        body = code[brace + 1:match_close(code, brace, '{', '}')].strip()
        subscribed = re.search(r'\+=\s*' + re.escape(name) + r'\b', code)
        wrapped = False
        if body.startswith('try'):
            t = body.find('{')
            j = match_close(body, t, '{', '}') + 1
            while True:
                nxt = re.match(r'\s*(catch\b[^{]*|finally\s*)\{', body[j:])
                if not nxt:
                    break
                j = match_close(body, j + nxt.end() - 1, '{', '}') + 1
            wrapped = body[j:].strip() == '' and j > t
        if not (subscribed and wrapped):
            why = [] if subscribed else ['not an event handler (no += subscription)']
            why += [] if wrapped else ['body is not one try/catch']
            out.append(('asyncvoid', f'{rel}:{name}', f'line {line_of(code, m.start())}: ' + ', '.join(why)))


def check_results(rel, code, out):
    if not rel.startswith(RESULT_SCOPES):
        return
    for i, line in enumerate(code.split('\n'), 1):
        if RESULT_ONE.search(line) or FAIL_CONST.search(line):
            out.append(('results', rel, f'line {i}: result 1 is critical (ends the player\'s game): {line.strip()[:80]}'))
        for m in PACKET_ERROR.finditer(line):
            if m.group(1) in CRITICAL_ERRORS and m.group(1) not in SESSION_ERRORS:
                out.append(('results', rel, f'line {i}: PacketError.{m.group(1)} is critical (ends the player\'s game)'))


def check_layers(out):
    for proj in sorted(os.listdir(SERVER)):
        csproj = f'{SERVER}/{proj}/{proj}.csproj'
        if not os.path.isfile(csproj):
            continue
        if proj not in ALLOWED_REFERENCES:
            out.append(('layers', f'{proj}', 'project missing from ALLOWED_REFERENCES'))
            continue
        for ref in ET.parse(csproj).getroot().iter('ProjectReference'):
            target = os.path.splitext(os.path.basename(ref.get('Include').replace('\\', '/')))[0]
            if target not in ALLOWED_REFERENCES[proj]:
                out.append(('layers', f'{proj}', f'references {target} (allowed: {", ".join(sorted(ALLOWED_REFERENCES[proj])) or "nothing"})'))


def check_handlers(out):
    r = subprocess.run([sys.executable, '-I', os.path.join(HERE, 'handler_audit.py')], capture_output=True, text=True)
    if r.returncode != 0:
        out.append(('handlers', 'Mistgate.Server/Handlers', (r.stdout.strip().splitlines() or ['handler_audit.py failed'])[0]
                    + ('\n' + r.stderr.strip() if r.stderr.strip() else '')))


def main():
    found = []
    for rel, types in multi_type_files(SERVER):
        if rel.split('/')[0] not in GENERATED_PROJECTS:
            found.append(('types', rel, ', '.join(types)))
    check_handlers(found)
    check_layers(found)
    for rel, text, code in sources():
        check_files(rel, text, code, found)
        check_deps(rel, code, found)
        check_readability(rel, text, found)
        check_fqn(rel, code, found)
        check_services(rel, text, code, found)
        check_async_void(rel, code, found)
        check_results(rel, code, found)
    for rel, text, code in razor_sources():
        check_files(rel, text, code, found)
        check_readability(rel, text, found)
        check_razor_fqn(rel, text, found)

    used, violations = set(), []
    for check, where, msg in found:
        key = (check, where)
        if key in ALLOWLIST:
            used.add(key); continue
        violations.append((check, where, msg))
    for key in sorted(set(ALLOWLIST) - used):
        violations.append(('allowlist', f'{key[0]} {key[1]}', 'stale allowlist entry (nothing to excuse any more): remove it'))

    for check, where, msg in sorted(violations):
        print(f'[{check}] {where}: {msg}')
    print(f'quality gate: {len(violations)} violation(s), {len(used)} allowlisted '
          f'(files <= {MAX_FILE_LINES} lines, methods <= {MAX_METHOD_LINES} lines, constructors <= {MAX_CTOR_DEPS} dependencies)')
    return 1 if violations else 0


if __name__ == '__main__':
    sys.exit(main())

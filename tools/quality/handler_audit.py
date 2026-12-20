"""Audit how 'real' each packet handler is.
usage: python -I handler_audit.py [--list KIND]
Source of truth for the client request set: the PacketType enum generated from the client's descriptors
(Mistgate.Protocol/proto/info_protocol.proto, every value whose name starts with CLIENT_), not packetmap.json.
Kinds:
  unhandled  - CLIENT_* request ids with no [Packet] handler at all (router falls back to an empty auto-reply)
  untyped    - CLIENT_* request ids whose message type is unknown (no Mistgate.Net/packetmap.json entry, or its message is not generated)
  noeffect   - handlers marked [NoServerEffect("reason")]: the official server does nothing with the request either
  logonly    - handler body sends nothing and calls no service/registry/db (only logs / returns)
  replyonly  - handler only sends a reply built from the request/constants: no service/registry/db/table access
  real       - everything else (touches state, tables or other players)
Exit code 1 when any request id is unhandled or untyped (usable as a CI / pre-deploy check)."""
import glob, json, os, re, sys

REPO = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
ROOT = os.path.join(REPO, 'Mistgate.Server')          # host project: Handlers/**
PACKETMAP = os.path.join(REPO, 'Mistgate.Net', 'packetmap.json')
PROTO = os.path.join(REPO, 'Mistgate.Protocol', 'proto')


def csharp_name(value):
    """The C# enum member name the protobuf generator gives a proto enum value (CLIENT_GAME_AUTH -> ClientGameAuth)."""
    out, previous_capital, boundary = [], False, True
    for c in value:
        if not c.isalnum():
            previous_capital, boundary = False, True
            continue
        if boundary and c.isalpha():
            out.append(c.upper())
            previous_capital = True
        elif c.isupper():
            out.append(c.lower() if previous_capital else c)
            previous_capital = True
        else:
            out.append(c)
            previous_capital = False
        boundary = False
    return ''.join(out)


# PacketType enum: C# member name -> (proto name, id)
protocol = open(os.path.join(PROTO, 'info_protocol.proto'), encoding='utf-8').read()
enum_body = protocol[protocol.index('enum PacketType'):]
enum_body = enum_body[:enum_body.index('}')]
members = {csharp_name(name): (name, int(number))
           for name, number in re.findall(r'^\s*(\w+)\s*=\s*(\d+);', enum_body, re.M)}
client_ids = {i: orig for orig, i in members.values() if orig.startswith('CLIENT_')}

# message types the protocol defines
generated = set()
for p in glob.glob(os.path.join(PROTO, '*.proto')):
    generated |= set(re.findall(r'\bmessage\s+(\w+)\s*\{', open(p, encoding='utf-8').read()))
pm = json.load(open(PACKETMAP))['packets']

handled, kinds = {}, {'noeffect': [], 'logonly': [], 'replyonly': [], 'real': []}
reasons = {}
for p in glob.glob(f'{ROOT}/Handlers/**/*.cs', recursive=True):
    s = open(p, encoding='utf-8').read()
    m = re.search(r'\[Packet\(PacketType\.(\w+)\)\]', s)
    if not m:
        continue
    rel = os.path.relpath(p, f'{ROOT}/Handlers').replace('\\', '/')
    if m.group(1) in members:
        handled[members[m.group(1)][1]] = rel
    ne = re.search(r'\[NoServerEffect\("((?:[^"\\]|\\.)*)"\)\]', s)
    if ne:
        kinds['noeffect'].append(rel)
        reasons[rel] = ne.group(1)
        continue
    ctor = re.search(r'class \w+\(([^)]*)\)', s)
    deps = ctor.group(1) if ctor else ''
    body = s[s.find('HandleAsync'):]
    sends = bool(re.search(r'SendAsync|Broadcast|SendMany|Push', body))
    state = bool(deps.strip()) or bool(re.search(r'\bdb\.|Registry|Service|data\.Table|GameData', body))
    kind = 'real' if state else ('replyonly' if sends else 'logonly')
    kinds[kind].append(rel)

unhandled = sorted(f'{n} ({i})' for i, n in client_ids.items() if i not in handled)
untyped = sorted(f'{n} ({i})' for i, n in client_ids.items()
                 if str(i) not in pm or pm[str(i)]['message'] not in generated)

print(f"client request ids (PacketType CLIENT_*): {len(client_ids)}  without a handler: {len(unhandled)}  without a message type: {len(untyped)}")
print(f"handlers: {sum(len(v) for v in kinds.values())}  real {len(kinds['real'])}  replyonly {len(kinds['replyonly'])}  "
      f"logonly {len(kinds['logonly'])}  noeffect {len(kinds['noeffect'])}")
if '--list' in sys.argv:
    k = sys.argv[sys.argv.index('--list') + 1]
    items = {'unhandled': unhandled, 'untyped': untyped}[k] if k in ('unhandled', 'untyped') else sorted(kinds[k])
    for x in items:
        print('  ', x, f'-- {reasons[x]}' if x in reasons else '')
sys.exit(1 if unhandled or untyped else 0)

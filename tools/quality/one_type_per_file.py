"""Report C# files that declare more than one top-level type (class/record/struct/interface/enum/delegate).
usage: python -I one_type_per_file.py [root]   (default: the repository root, every project; skips obj/bin/Migrations)
Nested types are allowed (they are part of their parent type); only namespace-level declarations count.
Also used as a module by quality_gate.py (multi_type_files)."""
import os, re, sys

DEFAULT_ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
SKIP_DIRS = ('obj', 'bin', 'Migrations')
DECL = re.compile(r'^(?:\s*\[[^\]]*\]\s*)*(?:(?:public|internal|private|protected|file|static|sealed|abstract|partial|readonly|ref|unsafe|new)\s+)*'
                  r'(class|record(?:\s+struct|\s+class)?|struct|interface|enum|delegate)\s+([A-Za-z_][A-Za-z0-9_<>,\s]*)')


def top_level_types(text):
    """Names of the namespace-level types declared in C# source text."""
    text = re.sub(r'//[^\n]*', '', re.sub(r'/\*.*?\*/', '', text, flags=re.S))
    text = re.sub(r'"(?:\\.|[^"\\])*"', '""', text)
    depth, types, ns_depth = 0, [], None
    for line in text.split('\n'):
        stripped = line.strip()
        if re.match(r'namespace\s+[\w.]+\s*;', stripped):
            ns_depth = 0
        elif re.match(r'namespace\s+[\w.]+', stripped) and ns_depth is None:
            ns_depth = depth + 1
        top = depth == (ns_depth or 0)
        m = DECL.match(line)
        if m and top:
            types.append(m.group(2).split('<')[0].split('(')[0].strip())
        depth += line.count('{') - line.count('}')
    return types


def multi_type_files(root=DEFAULT_ROOT):
    """[(path relative to root, [type names])] for every .cs file with more than one top-level type."""
    bad = []
    for dp, dn, fn in os.walk(root):
        dn[:] = [d for d in dn if d not in SKIP_DIRS]
        for f in fn:
            if f.endswith('.cs'):
                p = os.path.join(dp, f)
                types = top_level_types(open(p, encoding='utf-8-sig', errors='replace').read())
                if len(types) > 1:
                    bad.append((os.path.relpath(p, root).replace(os.sep, '/'), types))
    return sorted(bad)


if __name__ == '__main__':
    found = multi_type_files(sys.argv[1] if len(sys.argv) > 1 else DEFAULT_ROOT)
    for p, t in found:
        print(f'{p}: {", ".join(t)}')
    print(f'{len(found)} file(s) with more than one top-level type')
    sys.exit(1 if found else 0)

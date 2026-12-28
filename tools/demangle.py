"""Itanium C++ ABI demangler (GCC/Clang names), enough for MinGW symbol tables.

demangle(symbol) returns a readable name, or the symbol unchanged when it cannot
be parsed. Covers nested/local/template names, substitutions, template params,
operators, ctors/dtors, abi tags, lambdas, special names and clone suffixes.
"""

BUILTIN = {
    'v': 'void', 'w': 'wchar_t', 'b': 'bool', 'c': 'char', 'a': 'signed char',
    'h': 'unsigned char', 's': 'short', 't': 'unsigned short', 'i': 'int',
    'j': 'unsigned int', 'l': 'long', 'm': 'unsigned long', 'x': 'long long',
    'y': 'unsigned long long', 'n': '__int128', 'o': 'unsigned __int128',
    'f': 'float', 'd': 'double', 'e': 'long double', 'g': '__float128', 'z': '...',
}
DBUILTIN = {
    'd': 'decimal64', 'e': 'decimal128', 'f': 'decimal32', 'h': 'half',
    'i': 'char32_t', 's': 'char16_t', 'u': 'char8_t', 'a': 'auto',
    'c': 'decltype(auto)', 'n': 'decltype(nullptr)',
}
OPS = {
    'nw': 'new', 'na': 'new[]', 'dl': 'delete', 'da': 'delete[]', 'ps': '+', 'ng': '-',
    'ad': '&', 'de': '*', 'co': '~', 'pl': '+', 'mi': '-', 'ml': '*', 'dv': '/',
    'rm': '%', 'an': '&', 'or': '|', 'eo': '^', 'aS': '=', 'pL': '+=', 'mI': '-=',
    'mL': '*=', 'dV': '/=', 'rM': '%=', 'aN': '&=', 'oR': '|=', 'eO': '^=',
    'ls': '<<', 'rs': '>>', 'lS': '<<=', 'rS': '>>=', 'eq': '==', 'ne': '!=',
    'lt': '<', 'gt': '>', 'le': '<=', 'ge': '>=', 'ss': '<=>', 'nt': '!', 'aa': '&&',
    'oo': '||', 'pp': '++', 'mm': '--', 'cm': ',', 'pm': '->*', 'pt': '->', 'cl': '()',
    'ix': '[]', 'qu': '?', 'aw': 'co_await',
}
STD_SUBS = {
    'a': 'std::allocator', 'b': 'std::basic_string', 's': 'std::string',
    'i': 'std::istream', 'o': 'std::ostream', 'd': 'std::iostream',
}


class Fail(Exception):
    pass


# ---- type nodes -----------------------------------------------------------
class Name:
    def __init__(self, text):
        self.text = text

    def left(self):
        return self.text

    def right(self):
        return ''


class Qual:
    def __init__(self, inner, quals):
        self.inner, self.quals = inner, quals

    def left(self):
        if isinstance(self.inner, Func):  # abominable function type
            return self.inner.left()
        return self.inner.left() + ' ' + self.quals

    def right(self):
        if isinstance(self.inner, Func):
            return self.inner.right() + ' ' + self.quals
        return self.inner.right()


class Ptr:
    def __init__(self, inner, sym):
        self.inner, self.sym = inner, sym

    def left(self):
        if isinstance(self.inner, (Func, Array)):
            return self.inner.left() + '(' + self.sym
        return self.inner.left() + self.sym

    def right(self):
        if isinstance(self.inner, (Func, Array)):
            return ')' + self.inner.right()
        return self.inner.right()


class Func:
    def __init__(self, ret, params, suffix=''):
        self.ret, self.params, self.suffix = ret, params, suffix

    def left(self):
        return render(self.ret) + ' '

    def right(self):
        return '(' + render_params(self.params) + ')' + self.suffix


class Array:
    def __init__(self, inner, dim):
        self.inner, self.dim = inner, dim

    def left(self):
        return self.inner.left() + ' '

    def right(self):
        return '[' + self.dim + ']' + self.inner.right()


class MemPtr:
    def __init__(self, cls, member):
        self.cls, self.member = cls, member

    def left(self):
        if isinstance(self.member, Func):
            return self.member.left() + '(' + render(self.cls) + '::*'
        return render(self.member) + ' ' + render(self.cls) + '::*'

    def right(self):
        if isinstance(self.member, Func):
            return ')' + self.member.right()
        return ''


def render(node):
    return (node.left() + node.right()).strip()


def render_params(params):
    if len(params) == 1 and isinstance(params[0], Name) and params[0].text == 'void':
        return ''
    return ', '.join(render(p) for p in params)


def render_args(args):
    s = ', '.join(render(a) for a in args)
    return '<' + s + (' >' if s.endswith('>') else '>')


def base_name(text):
    """'ns::Foo<int>' -> 'Foo' (for ctor/dtor names)."""
    depth, end = 0, len(text)
    if text.endswith('>'):
        for i in range(len(text) - 1, -1, -1):
            if text[i] == '>':
                depth += 1
            elif text[i] == '<':
                depth -= 1
                if depth == 0:
                    end = i
                    break
    text = text[:end]
    depth = 0
    for i in range(len(text) - 1, 0, -1):
        if text[i] in '>)':
            depth += 1
        elif text[i] in '<(':
            depth -= 1
        elif depth == 0 and text[i] == ':' and text[i - 1] == ':':
            return text[i + 1:]
    return text


# ---- parser ---------------------------------------------------------------
class Parser:
    def __init__(self, s):
        self.s, self.i = s, 0
        self.subs = []
        self.tmpl = []

    def peek(self, n=0):
        j = self.i + n
        return self.s[j] if j < len(self.s) else ''

    def take(self, n=1):
        t = self.s[self.i:self.i + n]
        if len(t) < n:
            raise Fail('eof')
        self.i += n
        return t

    def expect(self, c):
        if self.peek() != c:
            raise Fail(f'expected {c} at {self.i}')
        self.i += 1

    def number(self):
        neg = False
        if self.peek() == 'n':
            neg, self.i = True, self.i + 1
        j = self.i
        while self.peek().isdigit():
            self.i += 1
        if j == self.i:
            raise Fail('number')
        v = int(self.s[j:self.i])
        return -v if neg else v

    def seq_id(self):
        j = self.i
        while self.peek() and (self.peek().isdigit() or self.peek().isupper()):
            self.i += 1
        txt = self.s[j:self.i]
        self.expect('_')
        return int(txt, 36) + 1 if txt else 0

    def add(self, node):
        self.subs.append(node)
        return node

    # <encoding>
    def encoding(self):
        if self.peek() in ('T', 'G'):
            return self.special()
        name, is_tmpl, no_ret, suffix = self.name(top=True)
        if self.peek() in ('', 'E', '.'):
            return name
        ret = None
        if is_tmpl and not no_ret:
            ret = self.type()
        params = []
        while self.peek() not in ('', 'E', '.'):
            params.append(self.type())
        out = name + '(' + render_params(params) + ')' + suffix
        return (render(ret) + ' ' + out) if ret is not None else out

    def special(self):
        c2 = self.s[self.i:self.i + 2]
        self.i += 2
        if c2 == 'TV':
            return 'vtable for ' + render(self.type())
        if c2 == 'TT':
            return 'VTT for ' + render(self.type())
        if c2 == 'TI':
            return 'typeinfo for ' + render(self.type())
        if c2 == 'TS':
            return 'typeinfo name for ' + render(self.type())
        if c2 == 'Th':
            self.number(); self.expect('_')
            return 'non-virtual thunk to ' + self.encoding()
        if c2 == 'Tv':
            self.number(); self.expect('_'); self.number(); self.expect('_')
            return 'virtual thunk to ' + self.encoding()
        if c2 == 'Tc':
            for _ in range(2):
                k = self.take()
                self.number(); self.expect('_')
                if k == 'v':
                    self.number(); self.expect('_')
            return 'covariant return thunk to ' + self.encoding()
        if c2 == 'TC':
            a = render(self.type()); self.number(); self.expect('_')
            b = render(self.type())
            return f'construction vtable for {b}-in-{a}'
        if c2 == 'TH':
            return 'TLS init function for ' + self.name()[0]
        if c2 == 'TW':
            return 'TLS wrapper function for ' + self.name()[0]
        if c2 == 'GV':
            return 'guard variable for ' + self.name()[0]
        if c2 == 'GR':
            n = self.name()[0]
            if self.peek() != '_':
                self.seq_id()
            elif self.peek() == '_':
                self.i += 1
            return 'reference temporary for ' + n
        if c2 == 'GT':
            self.take()
            return 'transaction clone for ' + self.encoding()
        raise Fail('special ' + c2)

    # <name> -> (text, is_template, no_return_type, cv_suffix)
    def name(self, top=False):
        c = self.peek()
        if c == 'N':
            return self.nested(top)
        if c == 'Z':
            return self.local(top)
        if c == 'S' and self.peek(1) == 't':
            self.i += 2
            text, flags = self.unqualified('std')
            text = 'std::' + text
        elif c == 'S':
            text = render(self.substitution())
            if self.peek() != 'I':
                return text, False, False, ''
            args = self.template_args()
            if top:
                self.tmpl = args
            return text + render_args(args), True, False, ''
        else:
            text, flags = self.unqualified('')
        if self.peek() == 'I':
            self.add(Name(text))
            args = self.template_args()
            if top:
                self.tmpl = args
            return text + render_args(args), True, flags, ''
        return text, False, flags, ''

    def nested(self, top):
        self.expect('N')
        quals = self.cv()
        ref = ''
        if self.peek() == 'R':
            ref, self.i = ' &', self.i + 1
        elif self.peek() == 'O':
            ref, self.i = ' &&', self.i + 1
        cur, is_tmpl, no_ret = '', False, False
        while self.peek() != 'E':
            if not self.peek():
                raise Fail('eof in nested')
            c = self.peek()
            from_sub = False
            if c == 'S' and self.peek(1) == 't':
                self.i += 2
                cur, from_sub = 'std', True
                continue
            if c == 'S':
                cur = render(self.substitution())
                from_sub, is_tmpl, no_ret = True, False, False
            elif c == 'I':
                if not cur:
                    raise Fail('args without prefix')
                args = self.template_args()
                if top:
                    self.tmpl = args
                cur += render_args(args)
                is_tmpl = True
            elif c == 'T':
                cur = render(self.template_param())
                is_tmpl = False
            elif c == 'D' and self.peek(1) in 'tT':
                raise Fail('decltype prefix')
            else:
                comp, no_ret = self.unqualified(cur)
                cur = cur + '::' + comp if cur else comp
                is_tmpl = False
            if not from_sub and self.peek() != 'E':
                self.add(Name(cur))
        self.i += 1
        suffix = (' ' + quals if quals else '') + ref
        return cur, is_tmpl, no_ret, suffix

    def local(self, top):
        self.expect('Z')
        enc = self.encoding()
        self.expect('E')
        if self.peek() == 's':
            self.i += 1
            self.discriminator()
            return enc + '::string literal', False, False, ''
        if self.peek() == 'd':
            self.i += 1
            if self.peek() != '_':
                self.number()
            self.expect('_')
        text, is_tmpl, no_ret, suffix = self.name(top)
        self.discriminator()
        return enc + '::' + text, is_tmpl, no_ret, suffix

    def discriminator(self):
        if self.peek() == '_':
            self.i += 1
            if self.peek() == '_':
                self.i += 1
                self.number()
                self.expect('_')
            elif self.peek().isdigit():
                self.i += 1

    # <unqualified-name> -> (text, is_ctor_dtor_or_conversion)
    def unqualified(self, enclosing):
        c = self.peek()
        flags = False
        if c.isdigit():
            text = self.source_name()
        elif c == 'L':
            self.i += 1
            text = self.source_name()
            self.discriminator()
        elif c == 'C' and self.peek(1) in '1234I':
            self.i += 1
            if self.peek() == 'I':
                self.i += 2
                self.type()
            else:
                self.i += 1
            text, flags = base_name(enclosing), True
        elif c == 'D' and self.peek(1) in '01245':
            self.i += 2
            text, flags = '~' + base_name(enclosing), True
        elif c == 'U':
            text = self.unnamed()
        elif c.islower() or (c == 'a' and self.peek(1) == 'S'):
            text, flags = self.operator()
        else:
            raise Fail(f'unqualified {c!r} at {self.i}')
        while self.peek() == 'B':
            self.i += 1
            text += '[abi:' + self.source_name() + ']'
        return text, flags

    def source_name(self):
        n = self.number()
        text = self.take(n)
        if text.startswith('_GLOBAL__N'):
            return '(anonymous namespace)'
        return text

    def unnamed(self):
        self.expect('U')
        k = self.take()
        if k == 't':
            n = self.number() + 2 if self.peek().isdigit() else 1
            self.expect('_')
            return '{unnamed type#%d}' % n
        if k == 'l':
            params = []
            while self.peek() != 'E':
                params.append(self.type())
            self.i += 1
            n = self.number() + 2 if self.peek().isdigit() else 1
            self.expect('_')
            return '{lambda(%s)#%d}' % (render_params(params), n)
        raise Fail('unnamed U' + k)

    def operator(self):
        two = self.s[self.i:self.i + 2]
        if two == 'cv':
            self.i += 2
            return 'operator ' + render(self.type()), True
        if two == 'li':
            self.i += 2
            return 'operator"" ' + self.source_name(), False
        if two[:1] == 'v' and two[1:2].isdigit():
            self.i += 2
            return 'operator ' + self.source_name(), False
        if two in OPS:
            self.i += 2
            op = OPS[two]
            return 'operator' + (' ' if op[0].isalpha() else '') + op, False
        raise Fail('operator ' + two)

    def cv(self):
        q = []
        while self.peek() in ('r', 'V', 'K') and self.peek():
            q.append(self.take())
        out = []
        if 'K' in q:
            out.append('const')
        if 'V' in q:
            out.append('volatile')
        if 'r' in q:
            out.append('restrict')
        return ' '.join(out)

    def substitution(self):
        self.expect('S')
        c = self.peek()
        if c in STD_SUBS:
            self.i += 1
            return Name(STD_SUBS[c])
        idx = self.seq_id()
        if idx >= len(self.subs):
            raise Fail('bad substitution')
        return self.subs[idx]

    def template_param(self):
        self.expect('T')
        idx = 0 if self.peek() == '_' else self.number() + 1
        self.expect('_')
        if idx < len(self.tmpl):
            return self.tmpl[idx]
        return Name('T%d' % idx)

    def template_args(self):
        self.expect('I')
        args = []
        while self.peek() != 'E':
            if not self.peek():
                raise Fail('eof in args')
            args.append(self.template_arg())
        self.i += 1
        return args

    def template_arg(self):
        c = self.peek()
        if c == 'L':
            return Name(self.literal())
        if c == 'J':
            self.i += 1
            items = []
            while self.peek() != 'E':
                items.append(self.template_arg())
            self.i += 1
            return Name(', '.join(render(x) for x in items))
        if c == 'X':
            self.i += 1
            if self.peek() == 'T':
                node = self.template_param()
                self.expect('E')
                return node
            raise Fail('expression')
        return self.type()

    def literal(self):
        self.expect('L')
        if self.peek() == '_' and self.peek(1) == 'Z':
            self.i += 2
            enc = self.encoding()
            self.expect('E')
            return enc
        t = self.type()
        j = self.i
        while self.peek() != 'E':
            if not self.peek():
                raise Fail('eof in literal')
            self.i += 1
        val = self.s[j:self.i].replace('n', '-', 1) if self.s[j:j + 1] == 'n' else self.s[j:self.i]
        self.i += 1
        tn = render(t)
        if tn == 'bool':
            return 'true' if val == '1' else 'false'
        if tn == 'int':
            return val
        if tn == 'unsigned int':
            return val + 'u'
        if tn in ('long', 'unsigned long'):
            return val + ('ul' if tn.startswith('u') else 'l')
        return f'({tn}){val}'

    # <type>
    def type(self):
        c = self.peek()
        if c in BUILTIN:
            self.i += 1
            return Name(BUILTIN[c])
        if c == 'u':
            self.i += 1
            return self.add(Name(self.source_name()))
        if c == 'D':
            d = self.peek(1)
            if d in DBUILTIN:
                self.i += 2
                return Name(DBUILTIN[d])
            if d == 'p':
                self.i += 2
                return self.add(self.type())
            if d == 'v':
                self.i += 2
                n = self.number()
                self.expect('_')
                inner = self.type()
                return self.add(Name(f'{render(inner)} __vector({n})'))
            if d in 'xoO' and self.peek(2) == 'F' or d == 'x':
                self.i += 2
                f = self.type()
                if isinstance(f, Func):
                    f.suffix += ' noexcept'
                return f
            raise Fail('D type ' + d)
        if c in ('r', 'V', 'K'):
            q = self.cv()
            inner = self.type()
            return self.add(Qual(inner, q))
        if c == 'P':
            self.i += 1
            return self.add(Ptr(self.type(), '*'))
        if c in ('R', 'O'):
            self.i += 1
            inner = self.type()
            sym = '&' if c == 'R' else '&&'
            if isinstance(inner, Ptr) and inner.sym in ('&', '&&'):
                return self.add(Ptr(inner.inner, '&' if '&' in (sym, inner.sym) and (sym == '&' or inner.sym == '&') else '&&'))
            txt = render(inner) if isinstance(inner, Name) else ''
            if txt.endswith('&'):
                if sym == '&' and txt.endswith('&&'):
                    return self.add(Name(txt[:-1]))
                return self.add(Name(txt))
            return self.add(Ptr(inner, sym))
        if c == 'C':
            self.i += 1
            return self.add(Name(render(self.type()) + ' _Complex'))
        if c == 'G':
            self.i += 1
            return self.add(Name(render(self.type()) + ' _Imaginary'))
        if c == 'F':
            self.i += 1
            if self.peek() == 'Y':
                self.i += 1
            ret = self.type()
            params = []
            suffix = ''
            while self.peek() != 'E':
                if self.peek() in ('R', 'O') and self.peek(1) == 'E':
                    suffix = ' &' if self.take() == 'R' else ' &&'
                    continue
                if not self.peek():
                    raise Fail('eof in function type')
                params.append(self.type())
            self.i += 1
            return self.add(Func(ret, params, suffix))
        if c == 'A':
            self.i += 1
            dim = ''
            if self.peek().isdigit():
                dim = str(self.number())
            elif self.peek() != '_':
                raise Fail('array expression')
            self.expect('_')
            return self.add(Array(self.type(), dim))
        if c == 'M':
            self.i += 1
            cls = self.type()
            mem = self.type()
            return self.add(MemPtr(cls, mem))
        if c == 'T':
            node = self.add(self.template_param())
            if self.peek() == 'I':
                args = self.template_args()
                node = self.add(Name(render(node) + render_args(args)))
            return node
        if c == 'S' and self.peek(1) != 't':
            node = self.substitution()
            if self.peek() == 'I':
                args = self.template_args()
                node = self.add(Name(render(node) + render_args(args)))
            return node
        if c in ('N', 'Z', 'S') or c.isdigit() or c == 'U':
            text = self.name()[0]
            return self.add(Name(text))
        raise Fail(f'type {c!r} at {self.i}')


PRETTY = [
    ('std::__cxx11::basic_string<char, std::char_traits<char>, std::allocator<char> >', 'std::string'),
    ('std::__cxx11::basic_string<wchar_t, std::char_traits<wchar_t>, std::allocator<wchar_t> >', 'std::wstring'),
    ('std::basic_string<char, std::char_traits<char>, std::allocator<char> >', 'std::string'),
    ('std::basic_string<wchar_t, std::char_traits<wchar_t>, std::allocator<wchar_t> >', 'std::wstring'),
]


def pretty(text):
    for a, b in PRETTY:
        text = text.replace(a, b)
    return text


def demangle_itanium(s):
    """s starts with _Z."""
    core, _, clones = s[2:].partition('.')
    p = Parser(core)
    out = p.encoding()
    if p.i != len(core):
        raise Fail(f'trailing {core[p.i:]!r}')
    if clones:
        out += ''.join(f' [clone .{c}]' for c in clones.split('.') if c and not c.isdigit()) \
            if False else ' [clone .' + clones + ']'
    return pretty(out)


def demangle(sym):
    s = sym
    if s.startswith('__Z'):
        s = s[1:]
    if s.startswith('_Z'):
        core, at, num = s.rpartition('@')
        if at and num.isdigit():
            s = core
        try:
            return demangle_itanium(s)
        except (Fail, ValueError, IndexError, RecursionError):
            if sym.startswith('_Z') and sym[2:3].isalpha() and sym[3:4].islower():
                return sym[1:]
            return sym
    if s.startswith('_') and not s.startswith('__'):
        return s[1:]
    return s


if __name__ == '__main__':
    import sys
    for a in sys.argv[1:]:
        print(demangle(a))

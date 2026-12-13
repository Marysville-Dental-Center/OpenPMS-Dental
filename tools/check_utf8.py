#!/usr/bin/env python3
# Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
"""Checks that every tracked text file of the repository is UTF-8 (docs/specs/utf8-everywhere.md).

  python -I tools/check_utf8.py            # report: every tracked text file that is not UTF-8, byte by byte
  python -I tools/check_utf8.py --check    # the same, exit 1 while any such file is not in the allow-list
  python -I tools/check_utf8.py --convert PATH...   # rewrite the named files as UTF-8 (see below)

A tracked file is binary when it has a NUL byte in its first 8000 bytes (git's rule) and no UTF-16 byte order mark; every other
tracked file is text and must decode as strict UTF-8, with or without a byte order mark. Git submodules (third-party/PDFsharp,
third-party/WeCantSpell.Hunspell, third-party/nhin-d) are not read. A UTF-16 file (byte order mark FF FE or FE FF) is reported as UTF-16.

The report names every byte that is not UTF-8, its line, the character it is in Windows-1252, and where it sits: in a C# string or
char literal, a C# comment, XML or XAML text, an attribute or comment, or elsewhere.

--convert decodes a file as Windows-1252 and writes it back as UTF-8, changing nothing else: the line ends and the byte order mark
state stay as they are. A file that already holds valid UTF-8 sequences as well (mixed) keeps them and only its invalid bytes are
decoded as Windows-1252. A byte that Windows-1252 does not define (81, 8D, 8F, 90, 9D) stops the conversion of that file. The
result is verified before it is written.

ALLOW lists the files that stay in another encoding on purpose, each with its reason.
Exit code 0: every text file is UTF-8 or allowed. 1: a file is not (with --check), or a conversion failed. 2: the script could not run.
"""
import os
import re
import subprocess
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))

# Files that stay in another encoding on purpose: path -> reason. Paths as git ls-files prints them.
ALLOW = {
    "tests/GoldenOutputTests/Fixtures/rdl-datasource-reference.dsr":
        "not text: the RDL engine's encrypted data source reference (random salt and ciphertext), the golden record of "
        "CryptoKnownAnswerTests (docs/port-notes/S3a-4.md)",
}

# Resource file references (ResXFileRef) that name another encoding than UTF-8 on purpose: (resx path, file as written) -> reason.
RESX_ALLOW = {
    ("UnitTests/Properties/Resources.resx", "..\\Resources\\dump.txt"):
        "the legacy UnitTests seed dump is UTF-8 but has always been read as Windows-1252 (its GsmCharSet row comes out double-encoded); "
        "reading it as UTF-8 changes the test database, a decision left open in docs/specs/utf8-everywhere.md",
}
RESX_REF = re.compile(r"<value>([^<;]+);([^<;]+);([^<;]+)</value>")
PS_EXT = (".ps1", ".psm1", ".psd1")

UTF8_BOM = b"\xef\xbb\xbf"
CS_EXT = (".cs",)
XML_EXT = (".xaml", ".xml", ".resx", ".csproj", ".props", ".targets", ".config", ".rdl", ".rdlc", ".xsd", ".xsl", ".xslt",
           ".settings", ".manifest", ".vbproj", ".vcxproj", ".filters", ".nuspec", ".svg", ".html", ".htm")


def tracked_files():
    """(path) of every tracked file that is not a submodule."""
    out = subprocess.run(["git", "-c", "safe.directory=*", "ls-files", "-s", "-z"], cwd=ROOT, capture_output=True,
                         check=True).stdout
    for entry in out.split(b"\0"):
        if not entry:
            continue
        meta, path = entry.split(b"\t", 1)
        if meta.startswith(b"160000"):
            continue
        yield path.decode("utf-8", "surrogateescape")


def classify(data):
    """'utf-16', 'binary' or 'text'."""
    if data[:2] in (b"\xff\xfe", b"\xfe\xff"):
        return "utf-16"
    if b"\0" in data[:8000]:
        return "binary"
    return "text"


def invalid_spans(data):
    """(start, end) of every run of bytes that is not valid UTF-8."""
    spans = []
    pos = 0
    while pos < len(data):
        try:
            data[pos:].decode("utf-8")
            break
        except UnicodeDecodeError as err:
            spans.append((pos + err.start, pos + err.end))
            pos += err.end
    return spans


def has_valid_multibyte(data, spans):
    """True when the file also holds at least one valid UTF-8 sequence beyond ASCII (a mixed file)."""
    pos = 0
    for start, end in spans + [(len(data), len(data))]:
        if any(b >= 0x80 for b in data[pos:start]):
            return True
        pos = end
    return False


def cs_contexts(text):
    """A list, one entry per character of text, naming the C# context: code, string, char, comment."""
    ctx = ["code"] * len(text)
    i, n = 0, len(text)
    while i < n:
        c = text[i]
        two = text[i:i + 2]
        if two == "//":
            j = text.find("\n", i)
            j = n if j < 0 else j
            ctx[i:j] = ["comment"] * (j - i)
            i = j
        elif two == "/*":
            j = text.find("*/", i + 2)
            j = n if j < 0 else j + 2
            ctx[i:j] = ["comment"] * (j - i)
            i = j
        elif text.startswith('"""', i):
            q = i
            while q < n and text[q] == '"':
                q += 1
            fence = text[i:q]
            j = text.find(fence, q)
            j = n if j < 0 else j + len(fence)
            ctx[i:j] = ["string"] * (j - i)
            i = j
        elif c == '"' or (c in "@$" and (text[i + 1:i + 2] == '"' or text[i + 1:i + 3] in ('@"', '$"'))):
            j = i
            verbatim = False
            while text[j] != '"':
                verbatim = verbatim or text[j] == "@"
                j += 1
            j += 1
            while j < n:
                if verbatim and text.startswith('""', j):
                    j += 2
                elif not verbatim and text[j] == "\\":
                    j += 2
                elif text[j] == '"':
                    j += 1
                    break
                elif not verbatim and text[j] == "\n":
                    break
                else:
                    j += 1
            ctx[i:j] = ["string"] * (j - i)
            i = j
        elif c == "'":
            j = i + 1
            while j < n and text[j] not in "'\n":
                j += 2 if text[j] == "\\" else 1
            j = min(n, j + 1)
            ctx[i:j] = ["char"] * (j - i)
            i = j
        else:
            i += 1
    return ctx


def xml_contexts(text):
    """A list, one entry per character, naming the XML context: comment, tag, attribute, text."""
    ctx = ["text"] * len(text)
    i, n = 0, len(text)
    while i < n:
        if text.startswith("<!--", i):
            j = text.find("-->", i)
            j = n if j < 0 else j + 3
            ctx[i:j] = ["comment"] * (j - i)
            i = j
        elif text[i] == "<":
            j = i
            quote = None
            while j < n:
                ch = text[j]
                if quote:
                    ctx[j] = "attribute"
                    if ch == quote:
                        quote = None
                elif ch in "\"'":
                    quote = ch
                    ctx[j] = "attribute"
                elif ch == ">":
                    ctx[j] = "tag"
                    j += 1
                    break
                else:
                    ctx[j] = "tag"
                j += 1
            i = j
        else:
            i += 1
    return ctx


def hybrid_decode(data):
    """Valid UTF-8 kept; every invalid byte decoded as Windows-1252 (strict: an undefined byte raises)."""
    out = []
    pos = 0
    for start, end in invalid_spans(data):
        out.append(data[pos:start].decode("utf-8"))
        out.append(data[start:end].decode("cp1252"))
        pos = end
    out.append(data[pos:].decode("utf-8"))
    return "".join(out)


def describe(path, data):
    """Report lines for one file that is not UTF-8."""
    spans = invalid_spans(data)
    mixed = has_valid_multibyte(data, spans)
    try:
        text = hybrid_decode(data)
    except UnicodeDecodeError:
        text = None
    lines = ["%s: %d invalid byte run(s)%s%s" % (path, len(spans), ", mixed with valid UTF-8" if mixed else "",
                                                ", UTF-8 BOM" if data.startswith(UTF8_BOM) else "")]
    ctx = None
    if text is not None:
        lower = path.lower()
        if lower.endswith(CS_EXT):
            ctx = cs_contexts(text)
        elif lower.endswith(XML_EXT):
            ctx = xml_contexts(text)
    # Map byte offsets to character offsets of the hybrid text.
    for start, end in spans:
        raw = data[start:end]
        line_no = data.count(b"\n", 0, start) + 1
        try:
            char = raw.decode("cp1252")
        except UnicodeDecodeError:
            char = None
        where = "elsewhere"
        if ctx is not None:
            prefix = hybrid_decode(data[:start])
            where = ctx[len(prefix)] if len(prefix) < len(ctx) else "elsewhere"
        line_start = data.rfind(b"\n", 0, start) + 1
        line_end = data.find(b"\n", start)
        line_end = len(data) if line_end < 0 else line_end
        try:
            shown = hybrid_decode(data[line_start:line_end]).strip()
        except UnicodeDecodeError:
            shown = data[line_start:line_end].decode("utf-8", "replace").strip()
        lines.append("  line %d: bytes %s = %s [%s] %s" % (line_no, raw.hex(" ").upper(),
                                                          ("U+%04X %r" % (ord(char[0]), char)) if char else "undefined in cp1252",
                                                          where, ascii(shown[:160])))
    return lines


def convert(path):
    """Rewrites one file as UTF-8. The source is the file's blob in the index, so that a line-end conversion of the checkout
    (core.autocrlf) never reaches the commit: the work tree must match the blob, or differ from it only by that conversion (then
    the blob's line ends are written). Stage the result with git -c core.autocrlf=false add."""
    full = os.path.join(ROOT, path)
    with open(full, "rb") as f:
        work = f.read()
    blob = subprocess.run(["git", "-c", "safe.directory=*", "cat-file", "blob", ":" + path], cwd=ROOT, capture_output=True,
                          check=True).stdout
    if blob != work and (b"\r\n" in blob or work.replace(b"\r\n", b"\n") != blob):
        print("%s: the work tree differs from the index; commit or restore it first" % path)
        return False
    data = blob
    kind = classify(data)
    if kind == "utf-16":
        enc = "utf-16-le" if data[:2] == b"\xff\xfe" else "utf-16-be"
        text = data[2:].decode(enc)
        new = UTF8_BOM + text.encode("utf-8")
        # A UTF-16 file has a byte order mark, so its UTF-8 form keeps one.
        ok = new[3:].decode("utf-8") == text
        if not ok:
            print("%s: verification failed; not converted" % path)
            return False
        with open(full, "wb") as f:
            f.write(new)
        print("%s: converted from UTF-16 (byte order mark kept)" % path)
        return True
    if kind != "text":
        print("%s: not a text file, left as it is" % path)
        return False
    spans = invalid_spans(data)
    if not spans:
        print("%s: already UTF-8" % path)
        return True
    mixed = has_valid_multibyte(data, spans)
    try:
        text = hybrid_decode(data) if mixed else data.decode("cp1252")
    except UnicodeDecodeError as err:
        print("%s: byte %02X at %d is not defined in Windows-1252; not converted" % (path, data[err.start], err.start))
        return False
    new = text.encode("utf-8")
    # Verify: the new bytes are UTF-8 and give the same text; ASCII bytes (line ends, BOM, code) are unchanged.
    ok = new.decode("utf-8") == text
    for token in (b"\r\n", b"\n", b"\r"):
        ok = ok and new.count(token) == data.count(token)
    ok = ok and new.startswith(UTF8_BOM) == data.startswith(UTF8_BOM)
    ok = ok and bytes(b for b in new if b < 0x80) == bytes(b for b in data if b < 0x80)
    if not ok:
        print("%s: verification failed; not converted" % path)
        return False
    with open(full, "wb") as f:
        f.write(new)
    print("%s: converted%s" % (path, " (mixed)" if mixed else ""))
    return True


def resx_findings(path, data, used):
    """Resource file references of a .resx that name another encoding than UTF-8 (and are not allowed). The allowed ones met go
    into used."""
    found = []
    for m in RESX_REF.finditer(data.decode("utf-8", "replace")):
        ref, enc = m.group(1), m.group(3).strip()
        if enc.lower().replace("-", "") == "utf8":
            continue
        if (path, ref) in RESX_ALLOW:
            used.add((path, ref))
            continue
        found.append("%s: the file reference %s is read as %s, not utf-8" % (path, ref, enc))
    return found


def powershell_findings(path, data):
    """Windows PowerShell 5.1 reads a script without a byte order mark in the ANSI code page: non-ASCII needs the UTF-8 BOM."""
    if data.startswith(UTF8_BOM) or not any(b >= 0x80 for b in data):
        return []
    return ["%s: non-ASCII PowerShell script without a UTF-8 byte order mark (Windows PowerShell 5.1 would read it as ANSI)" % path]


def main(argv):
    if argv[:1] == ["--convert"]:
        results = [convert(p) for p in argv[1:]]
        return 0 if all(results) else 1
    check = "--check" in argv
    counts = {"text": 0, "binary": 0, "utf-16": 0}
    bad, utf16, binary_ext, missing, other = [], [], {}, 0, []
    resx_used = set()
    for path in tracked_files():
        full = os.path.join(ROOT, path)
        try:
            with open(full, "rb") as f:
                data = f.read()
        except (FileNotFoundError, IsADirectoryError):
            missing += 1
            continue
        kind = classify(data)
        counts[kind] += 1
        if kind == "binary":
            ext = os.path.splitext(path)[1].lower() or "(none)"
            binary_ext[ext] = binary_ext.get(ext, 0) + 1
        elif kind == "utf-16":
            utf16.append(path)
        elif invalid_spans(data):
            bad.append((path, data))
        else:
            lower = path.lower()
            if lower.endswith(".resx"):
                other.extend(resx_findings(path, data, resx_used))
            elif lower.endswith(PS_EXT):
                other.extend(powershell_findings(path, data))
    allowed = [p for p, _ in bad if p in ALLOW]
    stale = ["%s: in ALLOW but UTF-8 now (or gone): remove it" % p for p in ALLOW if p not in {q for q, _ in bad}]
    stale += ["%s %s: in RESX_ALLOW but no longer read in another encoding (or gone): remove it" % k
              for k in RESX_ALLOW if k not in resx_used]
    for path, data in bad:
        if check and path in ALLOW:
            continue
        for line in describe(path, data):
            print(line)
    for path in utf16:
        print("%s: UTF-16" % path)
    for line in other + stale:
        print(line)
    if not check:
        print("binary by content: " + ", ".join("%s %d" % (e, c) for e, c in sorted(binary_ext.items())))
    problems = len(bad) - len(allowed) + len(utf16) + len(other) + len(stale)
    print("%d text, %d binary, %d UTF-16 files; %d not UTF-8 (%d allowed); %d other findings; %d tracked but missing"
          % (counts["text"], counts["binary"], counts["utf-16"], len(bad), len(allowed), len(other) + len(stale), missing))
    if check and problems:
        return 1
    return 0


if __name__ == "__main__":
    try:
        sys.stdout.reconfigure(errors="backslashreplace")
        sys.exit(main(sys.argv[1:]))
    except (OSError, subprocess.CalledProcessError) as err:
        print("check_utf8: %s" % err, file=sys.stderr)
        sys.exit(2)

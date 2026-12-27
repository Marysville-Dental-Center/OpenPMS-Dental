#!/usr/bin/env python3
"""Counts every place where a program of this repository reads the database (docs/specs/api-reads.md, section 2).

    python -I tools/read_inventory.py --openapi openapi.yaml --coverage coverage.md --served served.txt [--out docs/specs/api-reads.tsv]

One row a method that reads: its kind, area, tables, the windows it is reached from, and the operation of the OpenPMS API that could answer it.
--openapi and --coverage are dist/openapi.yaml and docs/coverage.md of the specification; --served is a list of the operationIds a server serves (what
its GET /capabilities lists), one a line. Without them the last columns are empty. It prints the totals that the design quotes.

It reads the source as text and knows no types: a method is found by its class and name, so overloads count as one name for their callers, and a call
through an instance or a delegate is not seen. The figures are for planning, not a proof; the proof is the connection that refuses every query.
Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
"""
import argparse
import bisect
import collections
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SKIP_DIRS = {"tests", "UnitTests", "UnitTestsCore", "NoHqTests", "tools", "third-party", "xCrudGenerator", "DocumentationBuilder", "docs", "site", "db",
             ".git", ".github", ".claude", "bin", "obj", "native", "branding", "icons", "installer", "Required dlls"}
# Generated readers are counted where they are called.
SKIP_PATHS = re.compile(r"/Crud/|/Api/Generated/")
# What the setup package installs on a workstation; the others are built and not shipped (docs/decisions/owner-questions.md, "The side programs are not shipped").
NOT_SHIPPED = {"CentralManager", "DatabaseIntegrityCheck", "MySQLManager", "OpenPmsDentalHL7", "OpenPmsDentalServer", "PluginExample", "ODR"}

TOKEN = re.compile(r'''//[^\n]*|/\*.*?\*/|"""+.*?"""+|(?P<hole>\$@"|@\$"|\$")|@"(?:[^"]|"")*"|"(?:\\.|[^"\\\n])*"|'(?:\\.|[^'\\\n])[^'\n]{0,8}'|[{};]''', re.S)
READ = re.compile(r"\b(?:Db|DataCore)\.(GetTable|GetTableLow|GetTableOld|GetList|GetListLong|GetListString|GetScalar|GetLong|GetInt|GetCount)\s*(?:<[^;(]*>)?\("
                  r"|\b(\w+)Crud\.(SelectOne|SelectMany\w*)\s*\("
                  r"|\b(Reports|ReportsComplex)\.(GetTable)\s*\("
                  r"|\b(?:dcon|dconn|dcOD|con|dataConnection|dataConn|_dataConnection)\.(GetTable|GetScalar|GetList|GetCount)\s*\("
                  r"|\b(ExecuteReader|ExecuteScalar)(?:Async)?\s*\(")
WRITE = re.compile(r"\bDb\.NonQ\w*\s*\(|\b\w+Crud\.(?:Insert|Update|Delete|Sync|Upsert|ClearFkey)\w*\s*\(|\bDataCore\.NonQ\w*\s*\(")
CALL = re.compile(r"\b([A-Z]\w*)\s*\.\s*([A-Z]\w*)\s*(?:<[\w<>\[\], .?]*>)?\(")
CALL_OWN = re.compile(r"(?<![\w.])([A-Z]\w*)\s*(?:<[\w<>\[\], .?]*>)?\(")
TABLE = re.compile(r"\b(?:FROM|JOIN)\s*\(?\s*`?([A-Za-z_]\w*)`?((?:\s+(?:AS\s+)?\w+)?(?:\s*,\s*`?[a-z_]\w*`?(?:\s+(?:AS\s+)?\w+)?)*)", re.I)
TYPE = re.compile(r"\b(class|struct|interface|enum|record)\s+(\w+)")
WHERE_COL = re.compile(r"(?:\b\w+\.)?`?\b([A-Za-z_]\w*)`?\s*(NOT\s+IN|IN|LIKE|BETWEEN|IS|<>|!=|<=|>=|=|<|>)", re.I)

TRACKS = {"M-A": "Setup lists", "M-B": "Procedures", "M-C": "Patients and family", "M-D": "Appointments and schedule", "M-E": "Treatment plans",
          "M-F": "Insurance setup and fees", "M-G": "Chart and clinical", "M-H": "Images, sheets and forms", "M-I": "Tasks, commlog and alerts",
          "M-J": "Ledger", "M-K": "Security and practice", "M-L": "Accounting, time clock and supplies", "none": "Removed features"}
ROUTED = {"claim": "Claims", "etrans": "Claims", "email": "E-mail", "recall": "Recalls", "maint": "Maintenance", "statement": "Statements and aging",
          "stmt": "Statements and aging", "dunning": "Statements and aging", "ebill": "Statements and aging", "commoptout": "E-mail", "clearinghouse": "Claims"}

SCHEMA = re.compile(r"ConvertDatabases|ForkMigrat|ForkSchema|SchemaVerif|DbSchema|InnoDb|SchemaCrud|ForkTable|NewDatabase|Adoption|WebServiceTests", re.I)
MAINT = re.compile(r"DatabaseMaintenance|LargeTableHelper|Misc/Maintenance/|FormDatabaseMaint|DbmText")
MODULE = {"AccountModules", "ChartModules", "FamilyModules", "TreatmentPlanModules", "PatientData", "ApptEdit", "ProcEdit", "ClaimEdit", "PaymentEdit",
          "PayPlanEdit", "AppointmentL", "ControlAppt", "ApptSearch"}
MODULE_METHODS = {"Appointments.GetPeriodApptsTable", "Appointments.RefreshPeriod", "Appointments.GetPeriodEmployeeSchedTable", "Schedules.RefreshPeriod",
                  "Appointments.GetApptTable", "Appointments.GetPatTable", "Appointments.GetProcTable", "Appointments.GetCommTable", "Appointments.GetMiscTable",
                  "Appointments.GetPeriodApptsTableMini", "Appointments.GetApptFields", "Patients.GetPtDataTable"}
USER_SQL = re.compile(r"FormQuery|UserQuer|FormRdl|Rdl(?:Engine|Design|Viewer)|ReportSimpleGrid|LetterMerges|ReportingForRdl|QueryMonitor|ReportServerAudit")
REPORT = re.compile(r"/Reports/|Forms Reports|ReportingComplex|DashboardQueries|OpenPmsDentalGraph|ForkStandardReports|/Cqm/|EhrMeasures|HouseCallsQueries|DisplayReports")
INTERFACE = re.compile(r"/HL7|HL7old|/Bridges/|/WebBridges/|/Eclaims/|/X12/|OpenPmsDentalHL7|/VendorDirect/|TrojanQueries|/FHIR|EhrCCD|TsiMsg|ItransNCpl")
CONNECTION = re.compile(r"^(DataConnectionBase|OpenPmsDentalDbSettings|OpenPmsDentalUpdater|ServiceManager|MySQLManager|DatabaseIntegrityCheck|ODR|CentralManager)/"
                        r"|MiscData|ReplicationDelay|ForkRelease|FormReplicationSetup|Computers\b|DataConnectionOld|/Remoting/|/Db/|DatabaseTime|FormBackup|LatencyMeasure")
LOOKS_READ = re.compile(r"(Get|Refresh|List|Select|Is|Has|Count|Load|Find|Search|Are|Does)[A-Z]?")
LOG_CLASSES = {"SecurityLogs", "Signalods", "SecurityLogHashes", "EntryLogs", "Computers", "ComputerPrefs", "ActiveInstances", "Prefs", "UserOdPrefs", "DeletedObjects"}

# Operations made for a screen, by hand: what the specification has today for the joined reads of the program.
SCREENS = {
    "AccountModules": "getAccountLedger", "FamilyModules": "getFamilyModule", "ChartModules": "getChartProgressNotes", "Ledgers": "getAccountAging",
    "Patients.GetPtDataTable": "searchPatientsSimple",
    "Patients.GetFamily": "getPatientFamily", "Recalls.GetRecallList": "listRecallList", "RpAging": "getAgingReport", "RpServiceDateView": "getAccountServiceDateView",
    "ServiceDateViews": "getAccountServiceDateView", "InsVerifies": "listInsVerifyWorklist", "RpProcNotBilledIns": "listProceduresNotBilled",
}


class Method:
    __slots__ = ("path", "project", "cls", "name", "line", "is_cache", "reads", "writes", "text", "sql", "is_ui")


def interpolated(text, i, verbatim):
    """The end of an interpolated string whose text begins at i: its holes hold code, with strings of their own."""
    depth, n = 0, len(text)
    while i < n:
        c = text[i]
        if depth == 0:
            if c == '"':
                if verbatim and text[i + 1:i + 2] == '"':
                    i += 2
                    continue
                return i + 1
            if c == "\\" and not verbatim:
                i += 2
                continue
            if c == "{":
                if text[i + 1:i + 2] == "{":
                    i += 2
                    continue
                depth = 1
        elif c in "\"'$@":
            m = TOKEN.match(text, i)
            if m and m.group("hole"):
                i = interpolated(text, m.end(), "@" in m.group())
                continue
            if m:
                i = m.end()
                continue
        elif c == "{":
            depth += 1
        elif c == "}":
            depth -= 1
        i += 1
    return n


def scan(text):
    """The methods of a file: (class, name, start, end, in a cache class), with strings and comments blanked."""
    out, masked, pos, strings = [], [], 0, []
    stack = []  # (kind, name, start, is_cache, header)
    seg = 0  # where the header of the next block begins
    while True:
        m = TOKEN.search(text, pos)
        if not m:
            break
        t, end = m.group(), m.end()
        if m.group("hole"):
            end = interpolated(text, end, "@" in t)
            t = text[m.start():end]
        masked.append(text[pos:m.start()])
        pos = end
        if t[0] in "/\"'$@":
            if t[0] in "\"$@":
                strings.append((m.start(), t))
                masked.append('"' + " " * (len(t) - 2) + '"')  # the same length, so places in the text stay
            else:
                masked.append(re.sub(r"[^\n]", " ", t))
            continue
        masked.append(t)
        in_type = bool(stack) and stack[-1][0] == "type"
        header = None
        if t == "{" or (t == ";" and in_type):
            joined = "".join(masked)
            masked = [joined]
            header = joined[seg:m.start()]
        if t == "{":
            kind, name, is_cache = "other", "", bool(stack) and stack[-1][3]
            tm = TYPE.search(header)
            if re.search(r"\bnamespace\b", header):
                kind = "ns"
            elif tm and not (stack and stack[-1][0] in ("method", "other")):
                kind, name = "type", tm.group(2)
                is_cache = bool(re.search(r"Cache\w*Abs\s*<", header)) or name.endswith("Cache") and "Cache" in header
            elif in_type:
                name = member(header)
                kind = "method" if name else "other"
            stack.append((kind, name, seg, is_cache, header))
        elif t == "}":
            if stack:
                kind, name, start, is_cache, header = stack.pop()
                if kind == "method":
                    out.append((top(stack), name, start, m.end(), is_cache))
        elif t == ";" and in_type and "=>" in header:
            name = member(header.split("=>")[0])
            if name:
                out.append((top(stack), name, seg, m.end(), stack[-1][3]))
        seg = m.end()
    masked.append(text[pos:])
    return out, "".join(masked), strings


def top(stack):
    return next((s[1] for s in stack if s[0] == "type"), "")


def member(header):
    header = re.sub(r"^\s*(?:\[[^\]]*\]\s*)+", "", header)
    if re.search(r"[^=!<>]=[^=>]", header.split("(")[0]):
        return ""  # a field with a value
    m = re.search(r"([\w.]+)\s*(?:<[\w, ]+>)?\s*\(", header)
    if m:
        return m.group(1).split(".")[-1]
    m = re.search(r"(\w+)\s*(?:=.*)?$", header.strip(), re.S)
    return m.group(1) if m else ""


def load():
    methods = []
    for base, dirs, files in os.walk(ROOT):
        rel = os.path.relpath(base, ROOT).replace("\\", "/")
        dirs[:] = sorted(d for d in dirs if d not in SKIP_DIRS and not d.startswith("."))
        if rel == ".":
            continue
        for f in sorted(files):
            path = rel + "/" + f
            if not f.endswith(".cs") or SKIP_PATHS.search(path):
                continue
            with open(os.path.join(base, f), encoding="utf-8-sig", errors="replace", newline="") as h:
                text = h.read()
            found, masked, strings = scan(text)
            starts = [s for s, _ in strings]
            lines = [i for i, c in enumerate(text) if c == "\n"]
            for cls, name, start, end, is_cache in found:
                x = Method()
                x.path, x.project, x.cls, x.name, x.is_cache = path, path.split("/")[0], cls, name, is_cache
                x.text = masked[start:end]
                lead = len(x.text) - len(x.text.lstrip())
                x.line = bisect.bisect_left(lines, start + lead) + 1
                x.sql = "".join(re.sub(r'^\W*"+|"+$', "", t) + " " for _, t in strings[bisect.bisect_left(starts, start):bisect.bisect_left(starts, end)])
                x.reads = [next(g for g in m.groups()[::-1] if g) + ("|" + m.group(2) if m.group(2) else "") + ("|user" if m.group(4) == "Reports" else "")
                           for m in READ.finditer(x.text)]
                x.writes = bool(WRITE.search(x.text))
                x.is_ui = x.project in ("OpenPmsDental", "WpfControlsOD", "CentralManager", "OpenPmsDentalGraph", "ImagingCapture", "RdlViewer", "RdlDesign")
                methods.append(x)
    return methods


def link(methods):
    """Who calls whom, by class and method name."""
    by_name = collections.defaultdict(list)
    for x in methods:
        by_name[(x.cls, x.name)].append(x)
    classes = {k[0] for k in by_name}
    callers = collections.defaultdict(set)
    for i, x in enumerate(methods):
        for c, n in CALL.findall(x.text):
            if c in classes and (c, n) in by_name:
                callers[(c, n)].add(i)
        for n in CALL_OWN.findall(x.text):
            if n != x.name and (x.cls, n) in by_name:
                callers[(x.cls, n)].add(i)
    return callers


def saving(methods, callers):
    """The methods below the windows that write, or call one that does (the audit trail, signals and settings of a computer left out)."""
    mark = {i for i, x in enumerate(methods) if x.writes and x.cls not in LOG_CLASSES and not x.is_ui}
    todo = list(mark)
    while todo:
        x = methods[todo.pop()]
        for j in callers.get((x.cls, x.name), ()):
            if j not in mark and not methods[j].is_ui and methods[j].cls not in LOG_CLASSES:
                mark.add(j)
                todo.append(j)
    # A reader that brings something up to date on its way (the aging of an account opened) still answers a window.
    return {i for i in mark if methods[i].writes or not LOOKS_READ.match(methods[i].name)}


def reach(i, methods, callers, writers):
    """The windows a method is reached from: without passing a save, and at all."""
    def walk(through_saves):
        seen, todo, windows = {i}, [i], set()
        while todo:
            x = methods[todo.pop()]
            for j in callers.get((x.cls, x.name), ()):
                if j in seen:
                    continue
                seen.add(j)
                y = methods[j]
                if y.is_ui:
                    windows.add(y.cls or os.path.basename(y.path)[:-3])
                elif through_saves or j not in writers:
                    todo.append(j)
        return windows
    clean = set() if i in writers else walk(False)
    return clean, clean or walk(True)


class Spec:
    def __init__(self, openapi, coverage, served):
        self.path, self.params, self.op, self.columns, self.permission = {}, {}, {}, {}, {}
        self.served = set(open(served, encoding="utf-8").read().split()) if served else set()
        if coverage:
            for m in re.finditer(r"^\| `(\w+)` \(\w+\) \| `(/\w+)` \|", open(coverage, encoding="utf-8").read(), re.M):
                self.path[m.group(1).lower()] = m.group(2)
        if not openapi:
            return
        path = method = op = schema = None
        for line in open(openapi, encoding="utf-8"):
            if re.match(r"  /[^:]*:\s*$", line):
                path = line.strip()[:-1]
            elif re.match(r"    (get|put|post|delete|patch):\s*$", line):
                method = line.strip()[:-1]
            elif line.startswith("      operationId: "):
                op = line.split()[1]
                self.op[(path, method)] = op
                self.params[op] = set()
            elif op and re.match(r"      - name: \w+", line):
                self.params[op].add(line.split()[2])
            elif op and re.match(r"      - \$ref: '#/components/parameters/\w+'", line):
                self.params[op].add(line.rsplit("/", 1)[1].strip().strip("'"))
            elif line.startswith("components:"):
                path = method = op = None
            elif path is None and re.match(r"    \w+:\s*$", line):
                schema = line.strip()[:-1]
                names = []
            elif path is None and re.match(r"      x-table: ", line):
                self.columns.setdefault(line.split()[1].lower(), names)
            elif path is None and schema and re.match(r"        \w+:", line):
                names.append(line.strip().split(":")[0])

    def plain(self, table, kind, where):
        """The operation for a read of one table, and what is missing for it."""
        path = self.path.get(table)
        if not path:
            return "", "no resource"
        lst = self.op.get((path, "get"), "")
        one = next((o for (p, m), o in self.op.items() if m == "get" and re.fullmatch(re.escape(path) + r"/\{\w+\}", p)), "")
        if kind == "one row by key" and one:
            return one, ""
        if not lst:
            return one, "no list" if one else "no read"
        columns = {c.lower(): c for c in self.columns.get(table, [])}
        have = {p.lower() for p in self.params[lst]}
        lacks = sorted({columns[c.lower()] for c, how in where if c.lower() in columns and (
            c.lower() not in have if how == "=" else c.lower() + "s" not in have and not (how in "<>=" and c.lower() in have))})
        return lst, "filter " + ", ".join(lacks) if lacks else ""


def areas():
    out = {}
    with open(os.path.join(ROOT, "tests", "ProjectFileTests", "DirectWriters.tsv"), encoding="utf-8-sig") as h:
        for line in h:
            p = line.rstrip("\r\n").split("\t")
            if len(p) == 4 and not line.startswith("#"):
                out[p[1]] = TRACKS.get(p[0]) or next((a for k, a in ROUTED.items() if p[1].startswith(k)), "Claims")
    return out


def kind_of(x, tables):
    where_ = x.path + ":" + x.cls
    if x.is_cache:
        return "cache"
    if SCHEMA.search(where_):
        return "schema"
    if MAINT.search(where_):
        return "maintenance"
    if USER_SQL.search(where_):
        return "SQL a user wrote"
    if REPORT.search(where_):
        return "report"
    if CONNECTION.search(where_):
        return "connection and tools"
    if INTERFACE.search(where_):
        return "interface"
    if x.cls in MODULE or x.cls + "." + x.name in MODULE_METHODS:
        return "module or window"
    if re.search(r"\bJOIN\b", x.sql, re.I) or (len(tables) > 1 and len(x.reads) < len(tables)):
        return "joined"
    if all(r.startswith("SelectOne") for r in x.reads) and not re.search(r"\bWHERE\b", x.sql, re.I):
        return "one row by key"
    if all(r in ("GetScalar", "GetLong", "GetInt", "GetCount") for r in x.reads):
        return "one value"
    return "list"


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--openapi")
    ap.add_argument("--coverage")
    ap.add_argument("--served")
    ap.add_argument("--out")
    a = ap.parse_args()
    spec, area = Spec(a.openapi, a.coverage, a.served), areas()
    known = set(area) | set(spec.path) | set(spec.columns)
    methods = load()
    callers = link(methods)
    writers = saving(methods, callers)
    rows = []
    for i, x in enumerate(methods):
        if not x.reads:
            continue
        tables = []
        for m in TABLE.finditer(x.sql):
            for t in [m.group(1)] + re.findall(r",\s*`?([a-z_]\w*)", m.group(2)):
                if t.lower() in known and t.lower() not in tables:
                    tables.append(t.lower())
        for r in x.reads:
            t = r.split("|")[1].lower() if "|" in r and not r.endswith("|user") else ""
            if t in known and t not in tables:
                tables.insert(0, t)
        part = re.split(r"\bWHERE\b", x.sql, maxsplit=1, flags=re.I)
        where = {(c, "in" if h.upper().endswith("IN") else "=" if h == "=" else h) for c, h in WHERE_COL.findall(part[1])} if len(part) > 1 else set()
        kind = kind_of(x, tables)
        clean, windows = reach(i, methods, callers, writers)
        if kind in ("cache", "schema", "maintenance", "SQL a user wrote", "connection and tools"):
            use = "read"
        elif clean or (x.is_ui and not x.writes):
            use = "read"
        elif windows or i in writers:
            use = "part of a save"
        elif callers.get((x.cls, x.name)):
            use = "no window found"  # called, but through an object or by a job
        else:
            use = "no caller"
        op, lacks = "", ""
        if a.openapi:
            by_hand = SCREENS.get(x.cls + "." + x.name) or SCREENS.get(x.cls)
            if by_hand and (spec.op and by_hand in spec.params):
                op, lacks = by_hand, "covers a part"
            elif kind in ("cache", "one row by key", "one value", "list") and len(tables) == 1:
                op, lacks = spec.plain(tables[0], kind, where)
            else:
                lacks = "no operation"
        rows.append([x.project, "no" if x.project in NOT_SHIPPED else "yes", kind, use, area.get(tables[0], "Other") if tables else "Other", x.path, str(x.line),
                     x.cls + "." + x.name, str(len(x.reads)), " ".join(tables[:12]), str(len(windows)), " ".join(sorted(windows)[:4]), op,
                     "" if not op else "yes" if op in spec.served else "no", lacks])
    rows.sort(key=lambda r: (r[0], r[5], int(r[6])))
    head = ["project", "shipped", "kind", "use", "area", "file", "line", "method", "reads", "tables", "windows", "windowNames", "operation", "served", "lacks"]
    if a.out:
        with open(a.out, "w", encoding="utf-8", newline="") as h:
            h.write("".join("\t".join(r) + "\r\n" for r in [head] + rows))
    summary(rows, head)


def summary(rows, head):
    c = {n: i for i, n in enumerate(head)}
    n = lambda rs: "%d methods, %d reads" % (len(rs), sum(int(r[c["reads"]]) for r in rs))
    print("all:", n(rows), "in", len({r[c["file"]] for r in rows}), "files")
    for col in ("shipped", "project", "kind", "use", "area"):
        print("\nby", col)
        for v, k in collections.Counter(r[c[col]] for r in rows).most_common():
            print("  %-40s %s" % (v, n([r for r in rows if r[c[col]] == v])))
    ask = [r for r in rows if r[c["use"]] == "read" and r[c["shipped"]] == "yes"]
    print("\nreads of their own, by kind and operation")
    for v in dict.fromkeys(r[c["kind"]] for r in sorted(ask, key=lambda r: r[c["kind"]])):
        rs = [r for r in ask if r[c["kind"]] == v]
        ok = [r for r in rs if r[c["operation"]] and not r[c["lacks"]]]
        print("  %-24s %4d methods; operation as it is %4d (served %4d); a filter lacks %4d; covers a part %4d; none %4d" % (
            v, len(rs), len(ok), sum(r[c["served"]] == "yes" for r in ok), sum(r[c["lacks"]].startswith("filter") for r in rs),
            sum(r[c["lacks"]] == "covers a part" for r in rs), sum(not r[c["operation"]] for r in rs)))


if __name__ == "__main__":
    sys.exit(main())

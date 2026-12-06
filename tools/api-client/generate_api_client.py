"""API-0 (docs/specs/openpms-api-mode.md, sections 3.2 and 3.11): the generated types of the OpenPMS API client.

Reads the specification's bundle (dist/openapi.yaml) at the commit pinned in spec-pin.txt, and writes
OpenPmsDentalBusiness/Api/Generated/ApiModels.g.cs: a C# 8 class per schema the operations of operations.txt reach (request bodies,
success answers, the Problem schema), with [JsonPropertyName] and [JsonRequired], and the table of those operations (ApiOperations).
API-1: for the request schema of every listed PUT whose schema's name ends in "Settings", a table of its fields (ApiSchemaFields) in the
schema's order, with type, format, null, minimum, maximum and default, from which the settings windows are built. Enums stay strings (the specification adds values within v1). No description of the specification is copied: names, types and the pin.

    python -I tools/api-client/generate_api_client.py                 downloads the pinned bundle from GitHub, checks its SHA-256, writes
    python -I tools/api-client/generate_api_client.py --spec <file>   reads a local copy of the bundle instead (the same hash is required)
    python -I tools/api-client/generate_api_client.py --check         compares with the committed file (exit 1 when it differs)

Needs Python 3 with PyYAML (python -m pip install pyyaml), as the specification's own tools do. The output is deterministic. The bundle
is untrusted input: it must have the pinned hash, it is read with yaml.safe_load, and it may be at most 64 MB.
"""
import argparse
import hashlib
import os
import re
import sys
import urllib.request

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
PIN = os.path.join(HERE, "spec-pin.txt")
OPERATIONS = os.path.join(HERE, "operations.txt")
OUT = os.path.join(ROOT, "OpenPmsDentalBusiness", "Api", "Generated", "ApiModels.g.cs")
MAX_BYTES = 64 * 1024 * 1024
RX_NAME = re.compile(r"^[A-Za-z][A-Za-z0-9_]*$")
RX_SHA = re.compile(r"^[0-9a-f]{40}$")
RX_HEX64 = re.compile(r"^[0-9a-f]{64}$")


def read_pin():
    pin = {}
    with open(PIN, encoding="utf-8") as f:
        for line in f:
            line = line.strip()
            if not line or line.startswith("#"):
                continue
            key, _, value = line.partition("=")
            pin[key.strip()] = value.strip()
    for key in ("repository", "commit", "version", "bundle-sha256"):
        if not pin.get(key):
            sys.exit("spec-pin.txt has no " + key + "=")
    if not RX_SHA.match(pin["commit"]) or not RX_HEX64.match(pin["bundle-sha256"]):
        sys.exit("spec-pin.txt: commit must be 40 and bundle-sha256 64 lowercase hex digits.")
    if not pin["repository"].startswith("https://github.com/"):
        sys.exit("spec-pin.txt: repository must be a https://github.com/ address.")
    return pin


def read_operations():
    ops = []
    with open(OPERATIONS, encoding="utf-8") as f:
        for line in f:
            line = line.split("#", 1)[0].strip()
            if line:
                if not RX_NAME.match(line):
                    sys.exit("operations.txt: not an operationId: " + line)
                ops.append(line)
    if len(ops) != len(set(ops)):
        sys.exit("operations.txt names an operation twice.")
    return ops


def load_bundle(pin, spec_path):
    if spec_path:
        if os.path.getsize(spec_path) > MAX_BYTES:
            sys.exit("The bundle is larger than 64 MB.")
        with open(spec_path, "rb") as f:
            data = f.read()
    else:
        url = pin["repository"] + "/raw/" + pin["commit"] + "/dist/openapi.yaml"
        with urllib.request.urlopen(url, timeout=120) as response:
            data = response.read(MAX_BYTES + 1)
        if len(data) > MAX_BYTES:
            sys.exit("The bundle is larger than 64 MB.")
    digest = hashlib.sha256(data).hexdigest()
    if digest != pin["bundle-sha256"]:
        sys.exit("The bundle's SHA-256 is " + digest + ", not the pinned " + pin["bundle-sha256"] + ": refused.")
    import yaml  # PyYAML; imported here so --help works without it
    text = data.decode("utf-8-sig")
    bundle = yaml.safe_load(text)
    if not isinstance(bundle, dict) or "paths" not in bundle or "components" not in bundle:
        sys.exit("The bundle has no paths or components.")
    if str(bundle.get("info", {}).get("version", "")) != pin["version"]:
        sys.exit("The bundle's version is not the pinned " + pin["version"] + ".")
    return bundle


def pascal(name):
    parts = re.split(r"[^A-Za-z0-9]+", name)
    return "".join(p[:1].upper() + p[1:] for p in parts if p)


class Generator:
    def __init__(self, bundle):
        self.bundle = bundle
        self.schemas = bundle["components"].get("schemas", {})
        self.classes = {}  # name -> list of (json name, C# type, required, attributes)
        self.order = []
        self.field_tables = {}  # API-1: settings schema name -> its fields in the schema's order (field_table)
        self.nullable_fields = {}  # API-1: request type -> the JSON names whose schema allows null (ApiNullableFields)

    def field_table(self, schema):
        """API-1: the fields of a settings schema in the schema's order, each (json name, type, format, nullable, minimum, maximum, default as
        JSON text, enum values); no descriptions."""
        import json
        props, _ = self.flatten(schema)
        rows = []
        for json_name, prop in props.items():
            if not RX_NAME.match(json_name):
                sys.exit("Settings field " + json_name + " is not a name.")
            resolved = self.resolve(prop)
            types = resolved.get("type")
            types = types if isinstance(types, list) else [types]
            nullable = "null" in types
            types = [t for t in types if t is not None and t != "null"]
            kind = types[0] if types else ("object" if "allOf" in resolved or "properties" in resolved else "")
            default = resolved.get("default")
            values = [v for v in (resolved.get("enum") or []) if v is not None]
            rows.append((json_name, str(kind), str(resolved.get("format", "")), nullable, resolved.get("minimum"), resolved.get("maximum"),
                         "" if default is None else json.dumps(default, separators=(",", ":"), sort_keys=True), [str(v) for v in values]))
        return rows

    def resolve(self, node):
        seen = 0
        while isinstance(node, dict) and "$ref" in node:
            ref = node["$ref"]
            if not ref.startswith("#/components/"):
                sys.exit("An external reference: " + ref)
            parts = ref[len("#/components/"):].split("/")
            node = self.bundle["components"]
            for part in parts:
                node = node[part]
            seen += 1
            if seen > 20:
                sys.exit("A reference loop: " + ref)
        return node

    def ref_name(self, node):
        if isinstance(node, dict) and "$ref" in node and node["$ref"].startswith("#/components/schemas/"):
            return node["$ref"].split("/")[-1]
        return None

    def flatten(self, schema):
        """(properties, required) of an object schema, allOf merged."""
        schema = self.resolve(schema)
        props = {}
        required = []
        for part in schema.get("allOf", []):
            p, r = self.flatten(part)
            props.update(p)
            required += [x for x in r if x not in required]
        props.update(schema.get("properties", {}) or {})
        required += [x for x in schema.get("required", []) or [] if x not in required]
        return props, required

    def is_object(self, schema):
        schema = self.resolve(schema)
        types = schema.get("type")
        types = types if isinstance(types, list) else [types]
        return "object" in types or "allOf" in schema or "properties" in schema

    def null_branch(self, schema):
        """API-2: for a oneOf or anyOf of exactly one schema and {type: null}, that schema; otherwise None."""
        resolved = self.resolve(schema)
        for key in ("oneOf", "anyOf"):
            branches = resolved.get(key)
            if isinstance(branches, list) and len(branches) == 2:
                others = [b for b in branches if not (isinstance(b, dict) and len(b) == 1 and b.get("type") == "null")]
                if len(others) == 1:
                    return others[0]
        return None

    def single_allof(self, schema):
        """API-2: for an allOf of one schema that is not an object (an enum with readOnly beside it), that schema; otherwise None."""
        resolved = self.resolve(schema)
        parts = resolved.get("allOf")
        if isinstance(parts, list) and len(parts) == 1 and not resolved.get("properties") and not self.is_object(parts[0]):
            return parts[0]
        return None

    def type_of(self, schema, owner, prop):
        """The C# type (without the nullable mark) and whether the JSON allows null."""
        inner = self.null_branch(schema)
        if inner is not None:
            return self.type_of(inner, owner, prop)[0], True
        inner = self.single_allof(schema)
        if inner is not None:
            return self.type_of(inner, owner, prop)
        name = self.ref_name(schema)
        resolved = self.resolve(schema)
        # CRM-1: "oneOf: [X, {type: 'null'}]" is X that may be null, and "allOf: [X]" around a schema that is not an object (an enum given
        # readOnly beside it) is X itself; other oneOf and anyOf stay JsonElement below.
        one_of = resolved.get("oneOf")
        if isinstance(one_of, list) and len(one_of) == 2 and "type" not in resolved:
            others = [x for x in one_of if self.resolve(x).get("type") != "null"]
            if len(others) == 1:
                inner_type, _ = self.type_of(others[0], owner, prop)
                return inner_type, True
        all_of = resolved.get("allOf")
        if isinstance(all_of, list) and len(all_of) == 1 and not resolved.get("properties") and not self.is_object(all_of[0]):
            return self.type_of(all_of[0], owner, prop)
        types = resolved.get("type")
        types = types if isinstance(types, list) else [types]
        nullable = "null" in types
        types = [t for t in types if t != "null"]
        if name and self.is_object(resolved):
            self.add_class(name, schema)
            return name, nullable
        if "allOf" in resolved or (types == ["object"] and resolved.get("properties")):
            cls = owner + pascal(prop)
            self.add_class(cls, resolved)
            return cls, nullable
        kind = types[0] if types else None
        fmt = resolved.get("format")
        if kind == "string":
            if fmt == "date-time":
                return "DateTimeOffset", nullable
            if fmt == "date":
                return "DateOnly", nullable
            return "string", nullable
        if kind == "integer":
            return ("long" if fmt == "int64" else "int"), nullable
        if kind == "number":
            return "decimal", nullable
        if kind == "boolean":
            return "bool", nullable
        if kind == "array":
            item_type, item_nullable = self.type_of(resolved.get("items", {}), owner, pascal(prop) + "Item")
            if item_nullable:
                item_type += "?"
            return "List<" + item_type + ">", nullable
        if kind == "object" or kind is None:
            return "JsonElement", nullable
        sys.exit("Unknown type " + str(kind) + " at " + owner + "." + prop)

    def add_class(self, name, schema):
        if name in self.classes:
            return
        if not RX_NAME.match(name):
            sys.exit("Not a class name: " + name)
        self.classes[name] = None  # placeholder against loops
        props, required = self.flatten(schema)
        members = []
        for json_name in sorted(props):
            cs_name = pascal(json_name)
            if not RX_NAME.match(cs_name) or cs_name == name:
                sys.exit("Property " + json_name + " of " + name + " cannot be a C# member.")
            cs_type, nullable = self.type_of(props[json_name], name, json_name)
            is_required = json_name in required
            members.append((json_name, cs_name, cs_type, is_required, nullable))
        self.classes[name] = members
        self.order.append(name)

    def json_body(self, content_holder):
        content = (content_holder or {}).get("content", {}) or {}
        media = content.get("application/json")
        return media.get("schema") if media else None

    def operations(self, wanted):
        found = {}
        for path, item in sorted(self.bundle["paths"].items()):
            for method in ("get", "put", "post", "delete", "patch"):
                op = item.get(method)
                if not op or op.get("operationId") not in wanted:
                    continue
                params = [self.resolve(p) for p in item.get("parameters", []) or []] + [self.resolve(p) for p in op.get("parameters", []) or []]
                headers = {p["name"] for p in params if p.get("in") == "header"}
                security = op.get("security", self.bundle.get("security", []))
                needs_token = any("bearerToken" in s for s in security)
                op_id = op["operationId"]
                request = None
                body = op.get("requestBody")
                if body:
                    schema = self.json_body(self.resolve(body))
                    if schema is not None:
                        request = self.ref_name(schema) or pascal(op_id) + "Request"
                        self.add_class(request, schema)
                        self.nullable_fields[request] = sorted(json_name for json_name, _, _, _, nullable in self.classes[request] if nullable)
                if method == "put" and request and request.endswith("Settings") and request not in self.field_tables:
                    self.field_tables[request] = self.field_table(schema)
                response = None
                for status in sorted(op.get("responses", {})):
                    if not str(status).startswith("2"):
                        continue
                    schema = self.json_body(self.resolve(op["responses"][status]))
                    if schema is not None:
                        response = self.ref_name(schema) or pascal(op_id) + "Response"
                        self.add_class(response, schema)
                        break
                found[op_id] = {
                    "id": op_id, "method": method.upper(), "path": path, "since": str(op.get("x-since", "")),
                    "idempotency": "Idempotency-Key" in headers, "ifmatch": "If-Match" in headers, "token": needs_token,
                    "permission": ",".join(str(x) for x in (op.get("x-permission") or [])),
                    "request": request, "response": response,
                }
        missing = [x for x in wanted if x not in found]
        if missing:
            sys.exit("Not in the specification: " + ", ".join(missing))
        return [found[x] for x in wanted]


def cs_string(s):
    return '"' + s.replace("\\", "\\\\").replace('"', '\\"') + '"'


def cs_number(value):
    """A schema's minimum or maximum as a C# decimal? literal, or null."""
    if value is None:
        return "null"
    if isinstance(value, bool) or not isinstance(value, (int, float)):
        sys.exit("A minimum or maximum that is not a number: " + str(value))
    text = repr(value)
    if not re.match(r"^-?[0-9]+(\.[0-9]+)?$", text):
        sys.exit("A minimum or maximum the generator cannot write: " + text)
    return text + "m"


def render(pin, generator, ops):
    lines = []
    w = lines.append
    w("// GENERATED by tools/api-client/generate_api_client.py from operations.txt. Do not edit: change the list or the pin and regenerate.")
    w("// Derived from the OpenPMS API specification, " + pin["repository"] + ", commit " + pin["commit"] + ",")
    w("// version " + pin["version"] + " (dist/openapi.yaml, SHA-256 " + pin["bundle-sha256"] + ").")
    w("// Licensed under the GNU Affero General Public License, version 3 or later (AGPL-3.0-or-later), as the specification is; see NOTICE.")
    w("#nullable enable")
    w("using System;")
    w("using System.Collections.Generic;")
    w("using System.Text.Json;")
    w("using System.Text.Json.Serialization;")
    w("")
    w("namespace OpenPmsDentalBusiness.Api {")
    w("\t///<summary>The specification this file was generated from.</summary>")
    w("\tpublic static class ApiSpecPin {")
    w("\t\tpublic const string Commit=" + cs_string(pin["commit"]) + ";")
    w("\t\tpublic const string Version=" + cs_string(pin["version"]) + ";")
    w("\t\tpublic const string BundleSha256=" + cs_string(pin["bundle-sha256"]) + ";")
    w("\t}")
    w("")
    w("\t///<summary>The operations of tools/api-client/operations.txt, in its order.</summary>")
    w("\tpublic static class ApiOperations {")
    for op in ops:
        w("\t\tpublic static readonly ApiOperation " + pascal(op["id"]) + "=new ApiOperation(" + ",".join([
            cs_string(op["id"]), cs_string(op["method"]), cs_string(op["path"]), cs_string(op["since"]),
            "needsToken:" + ("true" if op["token"] else "false"),
            "takesIdempotencyKey:" + ("true" if op["idempotency"] else "false"),
            "requiresIfMatch:" + ("true" if op["ifmatch"] else "false"),
            "permission:" + cs_string(op["permission"]),
            "typeRequest:" + ("typeof(" + op["request"] + ")" if op["request"] else "null"),
            "typeResponse:" + ("typeof(" + op["response"] + ")" if op["response"] else "null"),
        ]) + ");")
    w("")
    w("\t\t///<summary>Every operation above.</summary>")
    w("\t\tpublic static IReadOnlyList<ApiOperation> All { get; }=new ApiOperation[] { " + ",".join(pascal(op["id"]) for op in ops) + " };")
    w("\t}")
    w("")
    w("	///<summary>The fields of each request type whose schema allows null: the only ones ApiCall.NullFields may name.</summary>")
    w("	public static class ApiNullableFields {")
    w("		private static readonly Dictionary<Type,string[]> _dict=new Dictionary<Type,string[]> {")
    for name in sorted(generator.nullable_fields):
        w("			{ typeof(" + name + "),new string[] {" + ",".join(cs_string(x) for x in generator.nullable_fields[name]) + "} },")
    w("		};")
    w("")
    w("		///<summary>The JSON names of type's fields that may be null; empty for a type that is not a request type.</summary>")
    w("		public static IReadOnlyList<string> Get(Type type) {")
    w("			return _dict.TryGetValue(type,out string[]? array) ? array : Array.Empty<string>();")
    w("		}")
    w("	}")
    if generator.field_tables:
        w("")
        w("\t///<summary>The fields of each settings schema a listed PUT sends, in the schema's order: name, type, format, null allowed, minimum, maximum,")
        w("\t///default (JSON) and enum values. The settings windows are built from them (docs/specs/openpms-api-mode.md, 3.8).</summary>")
        w("\tpublic static class ApiSchemaFields {")
        for name in sorted(generator.field_tables):
            w("\t\tpublic static IReadOnlyList<ApiField> " + name + " { get; }=new ApiField[] {")
            for json_name, kind, fmt, nullable, minimum, maximum, default, values in generator.field_tables[name]:
                w("\t\t\tnew ApiField(" + ",".join([
                    cs_string(json_name), cs_string(kind), cs_string(fmt), "isNullable:" + ("true" if nullable else "false"),
                    "minimum:" + cs_number(minimum), "maximum:" + cs_number(maximum), "defaultJson:" + cs_string(default),
                    "values:new string[] {" + ",".join(cs_string(v) for v in values) + "}",
                ]) + "),")
            w("\t\t};")
        w("\t}")
    for name in sorted(generator.order):
        w("")
        w("\tpublic partial class " + name + " {")
        for json_name, cs_name, cs_type, is_required, nullable in generator.classes[name]:
            optional = nullable or not is_required
            if is_required:
                w("\t\t[JsonRequired]")
            w("\t\t[JsonPropertyName(" + cs_string(json_name) + ")]")
            if optional:
                w("\t\tpublic " + cs_type + "? " + cs_name + " { get; set; }")
            elif cs_type == "string":
                w("\t\tpublic string " + cs_name + " { get; set; }=\"\";")
            elif cs_type.startswith("List<") or cs_type in generator.classes:
                w("\t\tpublic " + cs_type + " " + cs_name + " { get; set; }=new " + cs_type + "();")
            else:
                w("\t\tpublic " + cs_type + " " + cs_name + " { get; set; }")
        w("\t}")
    w("}")
    return "\r\n".join(lines) + "\r\n"


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--spec", help="a local copy of the pinned dist/openapi.yaml")
    parser.add_argument("--check", action="store_true", help="compare with the committed file instead of writing it")
    args = parser.parse_args()
    pin = read_pin()
    wanted = read_operations()
    bundle = load_bundle(pin, args.spec)
    generator = Generator(bundle)
    ops = generator.operations(wanted)
    generator.add_class("Problem", {"$ref": "#/components/schemas/Problem"})
    text = render(pin, generator, ops)
    data = text.encode("utf-8")
    if args.check:
        with open(OUT, "rb") as f:
            if f.read() != data:
                print(os.path.relpath(OUT, ROOT) + " differs from what the pinned specification generates.")
                return 1
        print(os.path.relpath(OUT, ROOT) + " is up to date.")
        return 0
    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    with open(OUT, "wb") as f:
        f.write(data)
    print("Wrote " + os.path.relpath(OUT, ROOT) + ": " + str(len(ops)) + " operations, " + str(len(generator.order)) + " types, "
          + str(len(generator.field_tables)) + " settings field tables.")
    return 0


if __name__ == "__main__":
    sys.exit(main())

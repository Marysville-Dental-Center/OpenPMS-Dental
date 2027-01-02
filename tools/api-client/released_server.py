"""What a released server of the OpenPMS API takes and answers, in short: a fixture for the tests (tests/OpenPmsApiTests/ReleasedServer.cs).

The program works with a server that is older than the specification its client was generated from (docs/specs/openpms-api-mode.md, section 3.11). That server
refuses a member that it does not know, and leaves out what came later. So the tests hold every request that the program builds, and every answer that it asks
for, against the specification as the released server has it.

    python -I tools/api-client/released_server.py --version 1.0.0 --commit <commit> --spec <its dist/openapi.yaml>

writes tests/OpenPmsApiTests/ReleasedServers/<version>.txt: one line for each operation and for each schema, in a fixed order. A new server release gets a file
of its own; the oldest that a practice may still run is the one the tests read.

A shape is: "" a value, or anything that is not looked into; "#Name" a schema; ["..."] a list of them; {"values":[...]} a text that is one of these;
{"members":{name: shape},"required":[...]} an object ("open" when it takes other members too).
"""
import argparse
import hashlib
import json
import os
import sys

import yaml

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import generate_api_client as gen  # noqa: E402

OUT = os.path.join(gen.ROOT, "tests", "OpenPmsApiTests", "ReleasedServers")


class Shapes:
    def __init__(self, bundle):
        self.generator = gen.Generator(bundle)
        self.schemas = {}

    def shape(self, schema):
        if not isinstance(schema, dict):
            return ""
        if "$ref" in schema:
            name = schema["$ref"].rsplit("/", 1)[-1]
            if name not in self.schemas:
                self.schemas[name] = ""  # against loops
                self.schemas[name] = self.shape(self.generator.schemas[name])
            return "#" + name if isinstance(self.schemas[name], dict) or self.schemas[name] == "" and self.is_object(schema) else self.schemas[name]
        branches = [x for x in (schema.get("oneOf") or schema.get("anyOf") or []) if x != {"type": "null"}]
        if branches:
            return self.shape(branches[0]) if len(branches) == 1 else ""
        if "enum" in schema:
            return {"values": sorted(str(x) for x in schema["enum"] if x is not None)}
        if "items" in schema:
            return [self.shape(schema["items"])]
        if schema.get("allOf") and not self.is_object(schema):
            return self.shape(schema["allOf"][0])
        if not self.is_object(schema):
            return ""
        members, required = self.generator.flatten(schema)
        if not members:
            return ""
        shape = {"members": {name: self.shape(members[name]) for name in sorted(members)}, "required": sorted(required)}
        if schema.get("additionalProperties"):
            shape["open"] = True
        return shape

    def is_object(self, schema):
        return self.generator.is_object(schema)

    def operation(self, path, item, method, op):
        g = self.generator
        params = [g.resolve(x) for x in (item.get("parameters") or []) + (op.get("parameters") or [])]
        body = g.json_body(g.resolve(op["requestBody"])) if op.get("requestBody") else None
        answer = g.answer_schema(op)
        line = {"Operation": op["operationId"], "Call": method.upper() + " " + path}
        query = {x["name"]: self.shape(x.get("schema") or {}) for x in params if x.get("in") == "query"}
        if query:
            line["Query"] = query
        if any(x.get("in") == "header" and x.get("name") == "If-Match" for x in params):
            line["IfMatch"] = True
        if body is not None:
            line["Body"] = self.shape(body)
        if answer is not None:
            line["Answer"] = self.shape(answer)
        return line


def render(bundle, version, commit, digest):
    shapes = Shapes(bundle)
    lines = []
    for path, item in bundle["paths"].items():
        for method in ("get", "put", "post", "delete", "patch"):
            if item.get(method):
                lines.append(shapes.operation(path, item, method, item[method]))
    lines.sort(key=lambda x: x["Operation"])
    text = ["# Made by tools/api-client/released_server.py from the OpenPMS API specification (GNU Affero General Public License, version 3 or later): what server " + version
            + " takes and answers. Do not edit.", "# commit=" + commit, "# bundle-sha256=" + digest]
    text += [json.dumps(x, separators=(",", ":"), ensure_ascii=True) for x in lines]
    text += [json.dumps({"Schema": name, "Shape": shapes.schemas[name]}, separators=(",", ":"), ensure_ascii=True) for name in sorted(shapes.schemas) if isinstance(shapes.schemas[name], dict)]
    return "\r\n".join(text) + "\r\n"


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--version", required=True)
    parser.add_argument("--commit", required=True)
    parser.add_argument("--spec", required=True)
    args = parser.parse_args()
    with open(args.spec, "rb") as f:
        data = f.read()
    bundle = yaml.load(data, getattr(yaml, "CSafeLoader", yaml.SafeLoader))
    os.makedirs(OUT, exist_ok=True)
    path = os.path.join(OUT, args.version + ".txt")
    with open(path, "wb") as f:
        f.write(render(bundle, args.version, args.commit, hashlib.sha256(data).hexdigest()).encode("ascii"))
    print("Wrote " + os.path.relpath(path, gen.ROOT))


if __name__ == "__main__":
    main()

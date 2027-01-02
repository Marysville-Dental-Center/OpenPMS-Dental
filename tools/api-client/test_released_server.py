"""The shapes of released_server.py, on a small made-up specification: python -I tools/api-client/test_released_server.py"""
import json
import os
import sys
import unittest

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import released_server  # noqa: E402


def body(schema):
    return {"content": {"application/json": {"schema": schema}}}


class ReleasedServerTests(unittest.TestCase):
    def test_what_is_taken_and_answered(self):
        kind = {"type": "string", "enum": ["Large", "Small"]}
        tree = {"type": "object", "required": ["Kind"], "properties": {"Kind": {"$ref": "#/components/schemas/Kind"}, "Branches": {"type": "array", "items": {"$ref": "#/components/schemas/Tree"}},
                                                                       "Note": {"type": ["string", "null"]}}}
        bundle = {"components": {"schemas": {"Kind": kind, "Tree": tree}}, "paths": {"/trees": {"post": {
            "operationId": "createTree", "parameters": [{"name": "Count", "in": "query", "schema": {"type": "integer"}}, {"name": "If-Match", "in": "header"}],
            "requestBody": body({"oneOf": [{"$ref": "#/components/schemas/Tree"}, {"type": "null"}]}), "responses": {"200": body({"type": "object", "properties": {"TreeNum": {"type": "integer"}}})}}}}}
        lines = released_server.render(bundle, "1.0.0", "c0", "d0").split("\r\n")
        self.assertEqual(["# commit=c0", "# bundle-sha256=d0"], lines[1:3])
        self.assertEqual({"Operation": "createTree", "Call": "POST /trees", "Query": {"Count": ""}, "IfMatch": True, "Body": "#Tree", "Answer": {"members": {"TreeNum": ""}, "required": []}}, json.loads(lines[3]))
        self.assertEqual([{"Schema": "Kind", "Shape": {"values": ["Large", "Small"]}},
                          {"Schema": "Tree", "Shape": {"members": {"Branches": ["#Tree"], "Kind": "#Kind", "Note": ""}, "required": ["Kind"]}}], [json.loads(x) for x in lines[4:6]])


if __name__ == "__main__":
    unittest.main()

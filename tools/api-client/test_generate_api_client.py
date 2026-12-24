"""API-ROWS (docs/specs/api-rows.md, section 2): the rules of generate_api_client.py's row descriptions, on a small made-up specification.

    python -I tools/api-client/test_generate_api_client.py
"""
import os
import sys
import unittest

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import generate_api_client as gen  # noqa: E402

PIN = {"repository": "https://github.com/example/example", "commit": "0" * 40, "version": "1", "bundle-sha256": "0" * 64}


def ref(name):
    return {"$ref": "#/components/schemas/" + name}


def content(schema):
    return {"content": {"application/json": {"schema": schema}}}


def operation(op_id, answer=None, body=None, headers=()):
    op = {"operationId": op_id, "parameters": [{"name": h, "in": "header"} for h in headers],
          "responses": {"200": content(answer)} if answer else {"204": {"description": "Done."}}}
    if body:
        op["requestBody"] = content(body)
    return op


def make_bundle(columns=None, lists=True, item=None):
    """A specification of one table, colorlist, whose list can be saved whole."""
    fields = {"Name": {"type": "string"}, "ItemOrder": {"type": "integer", "format": "int32"}}
    fields.update(columns or {})
    schemas = {
        "Shade": {"type": "string", "enum": ["Light", "Dark"], "x-enum-values": {"Light": 0, "Dark": 4}},
        "ColorList": {"type": "object", "x-table": "colorlist", "x-key": "ColorListNum",
                      "properties": dict({"ColorListNum": {"type": "integer", "format": "int64", "readOnly": True}}, **fields)},
        "ColorListCreate": {"type": "object", "properties": fields},
        "ColorListListItem": {"type": "object", "properties": item or {
            "ColorListNum": {"type": ["integer", "null"], "format": "int64"}, "Name": {"type": "string"}, "Repaint": {"type": "boolean"}}},
    }
    whole = {"type": "object", "properties": {"Items": {"type": "array", "items": ref("ColorList")}}}
    whole_update = {"type": "object", "properties": {"Items": {"type": "array", "items": ref("ColorListListItem")}, "ShowNames": {"type": "boolean"}}}
    paths = {
        "/colorlists": {"post": operation("createColorList", ref("ColorList"), ref("ColorListCreate"), ["Idempotency-Key"])},
        "/colorlists/{ColorListNum}": {
            "get": operation("getColorList", ref("ColorList")),
            "put": operation("updateColorList", ref("ColorList"), ref("ColorListCreate"), ["If-Match"]),
            "delete": operation("deleteColorList", None, None, ["If-Match"])},
    }
    if lists:
        paths["/colorlists/All"] = {"get": operation("getAllColorLists", whole)}
        paths["/colorlists"]["put"] = operation("replaceColorLists", whole, whole_update, ["If-Match", "Idempotency-Key"])
    return {"paths": paths, "components": {"schemas": schemas}}


def describe(bundle, rows="ColorList"):
    return gen.RowTables(gen.Generator(bundle), gen.parse_rows(rows))


class RowTablesTests(unittest.TestCase):
    def assert_stops(self, words, call):
        with self.assertRaises(SystemExit) as caught:
            call()
        self.assertIn(words, str(caught.exception))

    def test_every_kind_of_column(self):
        columns = {
            "Other": {"type": ["integer", "null"], "format": "int64", "x-references": "definition.DefNum"},
            "Color": {"type": "integer", "format": "int32", "x-color": "ARGB"},
            "Cost": {"type": "number", "x-money": True}, "Width": {"type": "number"}, "IsHidden": {"type": "boolean"},
            "Bought": {"type": ["string", "null"], "format": "date"}, "Seen": {"type": ["string", "null"], "format": "date-time", "readOnly": True},
            "Opens": {"type": "string", "format": "duration-hms"}, "Shade": {"allOf": [ref("Shade")], "description": "x"},
            "Shades": {"type": "array", "items": ref("Shade")}, "HasPassword": {"type": "boolean", "x-computed": True},
        }
        table = describe(make_bundle(columns, lists=False)).tables[0]
        self.assertEqual({c[0]: c[1] for c in table["columns"]}, {
            "ColorListNum": "Key", "Name": "Text", "ItemOrder": "Whole", "Other": "Key", "Color": "Colour", "Cost": "Money", "Width": "Number",
            "IsHidden": "YesNo", "Bought": "Date", "Seen": "DateTime", "Opens": "Time", "Shade": "Enum", "Shades": "Flags"})
        self.assertIsNone(table["ops"]["GetAll"])
        self.assertIsNone(table["ops"]["ReplaceAll"])

    def test_a_kind_it_cannot_tell_stops_with_the_column(self):
        self.assert_stops("ColorList.Odd", lambda: describe(make_bundle({"Odd": {"type": "object"}}, lists=False)))
        self.assert_stops("ColorList.Odd", lambda: describe(make_bundle({"Odd": {"type": "string", "format": "uri"}}, lists=False)))
        self.assert_stops("ColorList.Odd", lambda: describe(make_bundle({"Odd": {"type": "string", "enum": ["A"]}}, lists=False)))

    def test_a_list_saved_whole(self):
        row_tables = describe(make_bundle())
        table = row_tables.tables[0]
        self.assertEqual((table["ops"]["GetAll"]["path"], table["ops"]["ReplaceAll"]["path"]), ("/colorlists/All", "/colorlists"))
        self.assertTrue(table["ops"]["ReplaceAll"]["idempotency"] and table["ops"]["ReplaceAll"]["ifmatch"])
        self.assertEqual((table["extra"], table["item_extra"], table["place"]), (["ShowNames"], ["Repaint"], "ItemOrder"))
        self.assertEqual({c[0]: c[4] for c in table["columns"]},
                         {"ColorListNum": [], "Name": ["Create", "Update", "Replace"], "ItemOrder": ["Create", "Update"]})
        text = gen.render_rows(PIN, row_tables)
        for words in ('getAll:new ApiOperation("getAllColorLists"', 'replaceAll:new ApiOperation("replaceColorLists"', 'placeColumn:"ItemOrder"',
                      'replaceExtraFields:new[] { "ShowNames" }', 'replaceItemExtraFields:new[] { "Repaint" }'):
            self.assertIn(words, text)

    def test_an_item_that_would_lose_a_column_stops(self):
        columns = {"Note": {"type": "string"}}
        self.assert_stops("does not take ItemOrder, Note", lambda: describe(make_bundle(columns)))
        self.assert_stops("has no ColorListNum", lambda: describe(make_bundle(item={"Name": {"type": "string"}})))

    def test_a_table_with_more_than_plain_saves_stops(self):
        bundle = make_bundle(lists=False)
        bundle["components"]["schemas"]["ColorListCreate"] = {"type": "object", "properties": {"Name": {"type": "string"}, "Splits": {"type": "array"}}}
        self.assert_stops("Splits", lambda: describe(bundle))
        #What a save does beside the row is said in the list: nothing of the adapter sends it, and the table is described.
        table = describe(bundle, "ColorList\nColorList+Splits saved by an operation of its own").tables[0]
        self.assertEqual([c[0] for c in table["columns"]], ["ColorListNum", "Name", "ItemOrder"])
        self.assertEqual(table["not_served"], {})
        self.assert_stops("ColorList+Gone", lambda: describe(bundle, "ColorList\nColorList+Splits x\nColorList+Gone x"))
        self.assert_stops("ColorList+Name", lambda: describe(bundle, "ColorList\nColorList+Splits x\nColorList+Name x"))
        bundle = make_bundle(lists=False)
        del bundle["paths"]["/colorlists"]
        bundle["paths"]["/colorlists/{ColorListNum}"] = {"get": operation("getColorList", ref("ColorList"))}
        self.assert_stops("no plain save", lambda: describe(bundle))

    def test_a_field_kept_beside_the_row_is_no_column(self):
        #The answer, the create and the update have it, and the class does not: a save of its own sends it, and it needs no line in the list.
        bundle = make_bundle({"Codes": {"type": "string", "x-beside": True}, "Note": {"type": "string"}}, lists=False)
        for name in ("ColorList", "ColorListCreate"):  # the update takes the create's
            self.assertIn("Codes", bundle["components"]["schemas"][name]["properties"])
        row_tables = describe(bundle)
        self.assertEqual([c[0] for c in row_tables.tables[0]["columns"]], ["ColorListNum", "Name", "ItemOrder", "Note"])
        self.assertNotIn("Codes", gen.render_rows(PIN, row_tables))

    def test_the_list(self):
        self.assertEqual(gen.parse_rows("# x\nDef\nDef.Old no longer used # why\nDef+Confirm asked first\n"),
                         {"Def": {"Old": "no longer used", "+Confirm": "asked first"}})
        for text, words in (("Def\nDef\n", "twice"), ("Def.Old gone\n", "not named above"), ("Def\nDef.Old\n", "line 2"), ("Def x\n", "line 1")):
            self.assert_stops(words, lambda: gen.parse_rows(text))
        self.assert_stops("is served", lambda: describe(make_bundle(), "ColorList\nColorList.Name not served"))
        self.assert_stops("no table schema", lambda: describe(make_bundle(), "Shade"))


if __name__ == "__main__":
    unittest.main()

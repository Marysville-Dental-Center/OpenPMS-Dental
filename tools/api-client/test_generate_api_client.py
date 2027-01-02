"""API-ROWS (docs/specs/api-rows.md, section 2): the rules of generate_api_client.py's row descriptions, on a small made-up specification.

    python -I tools/api-client/test_generate_api_client.py
"""
import contextlib
import io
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
    return gen.RowTables(gen.Generator(bundle), gen.parse_rows(rows), lambda class_name, column: class_name + column + "Kind")


def says(column, compare="Equals", key="small"):
    return {"Column": column, "Compare": compare, "Key": key}


def with_filters(filters, columns=None):
    """The specification with a list by filters: {name: schema, or (schema, x-filter), or (schema, None) for one that does not say what it compares}. The
    first compares the column of its name."""
    bundle = make_bundle(columns, lists=False)
    page = {"type": "object", "properties": {"Items": {"type": "array", "items": ref("ColorList")}, "Next": {"type": ["string", "null"]}}}
    op = operation("listColorLists", page)
    op["parameters"] = [{"name": "Limit", "in": "query", "schema": {"type": "integer", "minimum": 1, "maximum": 500}},
                        {"name": "Offset", "in": "query", "schema": {"type": "integer", "minimum": 0}}]
    for name, schema in filters.items():
        schema, declared = schema if isinstance(schema, tuple) else (schema, says(name))
        parameter = {"name": name, "in": "query", "description": "In words of its own.", "schema": schema}
        if declared is not None:
            parameter["x-filter"] = declared
        op["parameters"].append(parameter)
    bundle["paths"]["/colorlists"]["get"] = op
    return bundle


class RowTablesTests(unittest.TestCase):
    def test_what_a_server_from_before_leaves_out_is_not_required(self):
        generator = gen.Generator(make_bundle())
        generator.add_class("Case", {"type": "object", "required": ["Name", "DateDue"], "properties": {
            "Name": {"type": "string"}, "DateDue": {"type": ["string", "null"], "description": "Null without a date. Left out by\n  a server from before it."}}})
        self.assertEqual([("DateDue", False), ("Name", True)], [(x[0], x[3]) for x in generator.classes["Case"]])

    def test_the_other_words_for_it_count_too(self):
        generator = gen.Generator(make_bundle())
        generator.add_class("Layout", {"type": "object", "required": ["UsedBy"], "properties": {"UsedBy": {"type": "string", "description": "Empty. An earlier version leaves it out."}}})
        self.assertEqual([("UsedBy", False)], [(x[0], x[3]) for x in generator.classes["Layout"]])

    def assert_stops(self, words, call):
        with self.assertRaises(SystemExit) as caught:
            call()
        self.assertIn(words, str(caught.exception))

    def saved_with_a_window(self, saved, plain=("get",), columns=None):
        """The table when the specification has only these plain operations for one row, and saved.txt says what its window saves."""
        bundle = make_bundle(columns, lists=False)
        row = bundle["paths"]["/colorlists/{ColorListNum}"]
        for method in [x for x in row if x not in plain]:
            del row[method]
        if "post" not in plain:
            del bundle["paths"]["/colorlists"]
        return gen.RowTables(gen.Generator(bundle), gen.parse_rows("ColorList"), lambda class_name, column: class_name + column + "Kind", saved=gen.parse_saved(saved))

    def test_the_columns_of_a_window_s_save_stay_when_the_plain_save_is_gone(self):
        # 2026-12-29: 21 tables lost them without a word, and their windows would have sent less and written over what others changed.
        table = self.saved_with_a_window("ColorList.Name Create,Update\nColorList.ItemOrder Create").tables[0]
        self.assertEqual({x[0]: x[4] for x in table["columns"]}, {"ColorListNum": [], "Name": ["Create", "Update"], "ItemOrder": ["Create"]})
        self.assertEqual((table["ops"]["Create"], table["ops"]["Update"]), (None, None))  # a plain save of a row is refused by the adapter

    def test_what_the_api_computes_is_no_column_of_the_row_but_a_member_for_a_list(self):
        bundle = make_bundle({"IsOurs": {"type": "boolean", "readOnly": True, "x-computed": True}}, lists=False)
        table = describe(bundle, "ColorList\nColorList+IsOurs whether it is one of ours").tables[0]
        self.assertEqual((table["computed"], [x[0] for x in table["columns"]]), (["IsOurs"], ["ColorListNum", "Name", "ItemOrder"]))

    def test_a_column_that_the_api_gives_in_its_own_words_is_read_when_rows_txt_names_it(self):
        bundle = make_bundle({"IsOurs": {"type": "boolean", "readOnly": True, "x-computed": True}}, lists=False)
        table = describe(bundle, "ColorList\nColorList=IsOurs stored as a number").tables[0]
        self.assertEqual([(x[0], x[4]) for x in table["columns"] if x[0] == "IsOurs"], [("IsOurs", [])])
        self.assertEqual(table["computed"], ["IsOurs"])
        self.assert_stops("ColorList=Name is not computed", lambda: describe(bundle, "ColorList\nColorList=Name a column like others"))

    def test_saved_txt_has_a_line_for_every_column_and_none_for_others(self):
        self.assert_stops("ColorList.ItemOrder has no line", lambda: self.saved_with_a_window("ColorList.Name Update"))
        self.assert_stops("ColorList.Gone is no column that is served", lambda: self.saved_with_a_window("ColorList.Name Update\nColorList.ItemOrder None\nColorList.Gone Update"))
        self.assert_stops("Other is no table of rows.txt", lambda: self.saved_with_a_window("Other.Name Update"))
        self.assert_stops("saved.txt, line 1", lambda: gen.parse_saved("ColorList.Name Delete"))
        self.assert_stops("names a column twice", lambda: gen.parse_saved("ColorList.Name Update\nColorList.Name None"))

    def test_a_plain_save_that_is_still_there_must_say_the_same_as_saved_txt(self):
        lines = "ColorList.Name %s\nColorList.ItemOrder Update"
        self.assertEqual(self.saved_with_a_window(lines % "Create,Update", ("get", "put")).tables[0]["columns"][1][4], ["Create", "Update"])
        self.assert_stops("updateColorList says otherwise about Update", lambda: self.saved_with_a_window(lines % "Create", ("get", "put")))

    def test_a_column_that_would_no_longer_be_saved_is_found(self):
        before = gen.render_rows(PIN, describe(make_bundle(lists=False)))
        self.assertEqual(gen.lost_saves(before, describe(make_bundle(lists=False)).tables, {}), [])
        bundle = make_bundle(lists=False)
        del bundle["paths"]["/colorlists/{ColorListNum}"]["put"]
        self.assertEqual(gen.lost_saves(before, describe(bundle).tables, {}), ["ColorList.Name Update", "ColorList.ItemOrder Update"])
        self.assertEqual(gen.lost_saves(before, describe(bundle).tables, {"ColorList": {"Name": [], "ItemOrder": []}}), [])  # said on purpose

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
        self.assertIsNotNone(describe(bundle, "ColorList\nColorList!save has its own").tables[0]["ops"]["Get"])

    def test_a_table_that_is_only_read_has_no_save(self):
        row_tables = describe(make_bundle(), "ColorList\nColorList!save a window saves it with others")
        table = row_tables.tables[0]
        self.assertEqual({use for use, op in table["ops"].items() if op}, {"Get", "GetAll"} | ({"List"} if table["ops"]["List"] else set()))
        self.assertTrue(all(not c[4] for c in table["columns"]))
        self.assertEqual((table["extra"], table["item_extra"], table["place"], table["not_served"]), ([], [], "", {}))
        text = gen.render_rows(PIN, row_tables)
        for words in ("create:", "update:", "delete:", "replaceAll:"):
            self.assertNotIn(words, text)

    def test_a_field_kept_beside_the_row_is_no_column(self):
        #The answer, the create and the update have it, and the class does not: a save of its own sends it, and it needs no line in the list.
        bundle = make_bundle({"Codes": {"type": "string", "x-beside": True}, "Note": {"type": "string"}}, lists=False)
        for name in ("ColorList", "ColorListCreate"):  # the update takes the create's
            self.assertIn("Codes", bundle["components"]["schemas"][name]["properties"])
        row_tables = describe(bundle)
        self.assertEqual([c[0] for c in row_tables.tables[0]["columns"]], ["ColorListNum", "Name", "ItemOrder", "Note"])
        self.assertNotIn("Codes", gen.render_rows(PIN, row_tables))
        # The mark can stand beside a reference (Benefit.YearlyMaximum), which has no numbers for its names.
        bundle = make_bundle({"Codes": dict(ref("Words"), **{"x-beside": True}), "Note": {"type": "string"}}, lists=False)
        bundle["components"]["schemas"]["Words"] = {"type": "string", "enum": ["One", "Two"]}
        row_tables = describe(bundle)
        self.assertEqual([c[0] for c in row_tables.tables[0]["columns"]], ["ColorListNum", "Name", "ItemOrder", "Note"])

    COLUMNS = {"Shade": ref("Shade"), "Seen": {"type": ["string", "null"], "format": "date-time"}, "IsOld": {"type": "boolean"}}
    KEYS = {"type": "array", "maxItems": 200, "items": {"type": "integer", "format": "int64", "minimum": 1}}

    def test_a_filter_by_a_columns_value(self):
        row_tables = describe(with_filters({"Name": {"type": "string", "maxLength": 30}, "ItemOrder": {"type": "integer", "format": "int32", "minimum": 0},
                                            "Shade": ref("Shade"), "IsOld": {"type": "boolean"}}, self.COLUMNS))
        self.assertEqual([x[:3] for x in row_tables.tables[0]["filters"]], [
            ("Name", "string", ["maxLength:30"]), ("ItemOrder", "long", ["minimum:0"]),
            ("Shade", "global::OpenPmsDentalBusiness.ColorListShadeKind", ["ApiRowTables._enumShade"]), ("IsOld", "bool", [])])
        text = gen.render_filters(PIN, row_tables)
        for words in ("public sealed class ColorListFilter:ApiRowFilter<global::OpenPmsDentalBusiness.ColorList> {",
                      "apiRowQuery.Add(nameof(Name),Name,maxLength:30);"):
            self.assertIn(words, text)
        self.assertNotIn("Limit", text)
        self.assertIn("rowsOfPage:500", gen.render_rows(PIN, row_tables))
        self.assertNotIn("keysFilter", gen.render_rows(PIN, row_tables))

    def test_a_filter_described_in_words_only_is_not_made_unless_it_is_named(self):
        # The name of a column, too: this one could be the start of a name, or the digits of a number.
        filters = {"Name": ({"type": "string"}, "Special"), "ColorListNums": (self.KEYS, None), "ItemOrder": {"type": "integer"}}
        row_tables = describe(with_filters(filters))
        self.assertEqual(row_tables.tables[0]["unsaid"], ["Name", "ColorListNums"])
        self.assertEqual([x[0] for x in row_tables.tables[0]["filters"]], ["ItemOrder"])
        self.assertIn("Not made, since the specification says in words only what they compare: Name, ColorListNums.", gen.render_filters(PIN, row_tables))
        self.assertNotIn("keysFilter", gen.render_rows(PIN, row_tables))
        row_tables = describe(with_filters(filters), "ColorList\nColorList?Name the name or the shade begins with this text")
        self.assertEqual([x[0] for x in row_tables.tables[0]["filters"]], ["Name", "ItemOrder"])
        self.assertIn("///<summary>the name or the shade begins with this text.</summary>", gen.render_filters(PIN, row_tables))

    def test_a_filter_that_may_be_null_is_the_filter_itself(self):
        filters = {"ItemOrder": ({"oneOf": [{"type": "integer"}, {"type": "null"}]}, says("ItemOrder", key="IdxItemOrder"))}
        self.assertEqual([x[:2] for x in describe(with_filters(filters)).tables[0]["filters"]], [("ItemOrder", "long")])

    def test_a_filter_that_no_index_serves_is_not_made_unless_it_is_named(self):
        filters = {"Name": ({"type": "string"}, says("Name", key="none")), "ItemOrder": ({"type": "integer"}, says("ItemOrder", key="IdxItemOrder"))}
        row_tables = describe(with_filters(filters))
        self.assertEqual(row_tables.tables[0]["slow"], ["Name"])
        self.assertEqual([x[0] for x in row_tables.tables[0]["filters"]], ["ItemOrder"])
        self.assertIn("Not made, since no index serves them: Name.", gen.render_filters(PIN, row_tables))
        row_tables = describe(with_filters(filters), "ColorList\nColorList?Name a small table")
        self.assertEqual([x[0] for x in row_tables.tables[0]["filters"]], ["Name", "ItemOrder"])
        self.assertEqual(row_tables.tables[0]["not_served"], {})
        for line, words in (("ColorList?ItemOrder why", "is made without its line"), ("ColorList?Gone why", "ColorList?Gone is no filter")):
            self.assert_stops(words, lambda: describe(with_filters(filters), "ColorList\n" + line))
        self.assert_stops("has no list", lambda: describe(make_bundle(), "ColorList\nColorList?Name why"))
        filters = with_filters(filters)
        filters["paths"]["/colorlists"]["get"]["parameters"][2]["required"] = True
        self.assert_stops("no index serves it", lambda: describe(filters))

    def test_what_the_specification_says_of_a_filter(self):
        shade = "global::OpenPmsDentalBusiness.ColorListShadeKind"
        day = {"type": "string", "format": "date"}
        row_tables = describe(with_filters({
            "ColorListNums": (self.KEYS, says("ColorListNum", "In", "PRIMARY")), "Shades": ({"type": "array", "items": ref("Shade")}, says("Shade", "In")),
            "SeenFrom": (day, says("Seen", "From")), "SeenTo": (day, says("Seen", "To")), "SeenBefore": (day, says("Seen", "Before")), "SeenAfter": (day, says("Seen", "After")),
            "Label": ({"type": "string"}, says("Name")), "Start": ({"type": "string"}, says("Name", "StartsWith")), "Words": ({"type": "string"}, says("Name", "Contains")),
            "IsSeen": ({"type": "boolean"}, says("Seen", "IsSet")), "IsUnseen": ({"type": "boolean"}, says("Seen", "IsNotSet"))}, self.COLUMNS))
        self.assertEqual([x[:3] for x in row_tables.tables[0]["filters"]], [
            ("ColorListNums", "IReadOnlyCollection<long>", ["minimum:1", "maxItems:200"]),
            ("Shades", "IReadOnlyCollection<" + shade + ">", ["ApiRowTables._enumShade"])]
            + [("Seen" + x, "DateTime", ["hasTime:false"]) for x in ("From", "To", "Before", "After")]
            + [(x, "string", []) for x in ("Label", "Start", "Words")] + [("IsSeen", "bool", []), ("IsUnseen", "bool", [])])
        self.assertEqual((row_tables.tables[0]["unsaid"], row_tables.tables[0]["slow"]), ([], []))
        text = gen.render_rows(PIN, row_tables)
        for words in ('list:new ApiOperation("listColorLists"', 'keysFilter:"ColorListNums"', "keysMaximum:200"):
            self.assertIn(words, text)
        text = gen.render_filters(PIN, row_tables)
        for words in ("Seen is this value or an earlier one (a day counts whole).", "Name is this value.", "Name begins with this text.", "Seen is not set (true) or is (false).",
                      "Seen is earlier than this value.", "Name has this text in it."):
            self.assertIn("///<summary>" + words + "</summary>", text)
        self.assertIn("apiRowQuery.Add(nameof(ColorListNums),ColorListNums,minimum:1,maxItems:200);", text)

    def test_what_the_generator_does_not_know_of_a_filter_stops(self):
        text = {"type": "string"}
        for schema, declared, words in (
                (text, says("Name", "EndsWith"), "compares by EndsWith"), (text, says("Gone"), "names Gone"),
                (text, dict(says("Name"), LeavesOut="x"), "has LeavesOut"), (text, "Name", "has its form"),
                (text, says("Name", "In"), "does not fit"), (self.KEYS, says("ColorListNum"), "does not fit"), (text, says("Name", "IsSet"), "does not fit"),
                ({"type": "boolean"}, says("Name", "Contains"), "does not fit"), (text, {"Column": "Name", "Compare": "Equals"}, "does not fit")):
            self.assert_stops("the filter Odd of ColorList: x-filter " + words, lambda: describe(with_filters({"Odd": (schema, declared)})))

    def test_many_values_are_one_text_with_commas(self):
        for form, stops in (({}, False), ({"explode": False, "style": "form"}, False), ({"explode": True}, True), ({"style": "pipeDelimited", "explode": False}, True)):
            bundle = with_filters({"ColorListNums": (self.KEYS, says("ColorListNum", "In"))})
            [x for x in bundle["paths"]["/colorlists"]["get"]["parameters"] if x["name"] == "ColorListNums"][0].update(form)
            if stops:
                self.assert_stops("in another form", lambda: describe(bundle))
            else:
                self.assertEqual([x[0] for x in describe(bundle).tables[0]["filters"]], ["ColorListNums"])

    def test_what_makes_a_screen_out_of_date(self):
        bundle = with_filters({})
        op = bundle["paths"]["/colorlists"]["get"]
        self.assertNotIn("changedBy", gen.render_rows(PIN, describe(bundle)))
        op["x-changed-by"] = {"Events": [{"Types": ["patient.*", "claim.updated"], "By": "PatNum"}, {"Types": ["definition.*"], "By": "All"}],
                              "Also": ["Date", "Preferences"], "Preferences": ["ShowsColors"]}
        self.assertIn('changedBy:new ApiChangedBy(new ApiChangedByEvents[] { new ApiChangedByEvents(ApiChangedByMember.PatNum,"patient.*","claim.updated"),'
                      'new ApiChangedByEvents(ApiChangedByMember.All,"definition.*") },isByDate:true,preferences:new[] { "ShowsColors" })',
                      gen.render_rows(PIN, describe(bundle)))
        op["x-changed-by"] = {"Also": ["Clock"]}
        self.assertIn("new ApiChangedBy(new ApiChangedByEvents[] {  },isByClock:true)", gen.render_rows(PIN, describe(bundle)))
        for declared, words in (("patient.*", "a form"), ({"Events": [{"Types": [], "By": "All"}]}, "an event"), ({"Events": [{"Types": ["Patient *"], "By": "All"}]}, "an event"),
                                ({"Also": ["Preferences"]}, "without saying so"),
                                ({"Events": []}, "names no event"), ({"Events": [{"Types": ["a.*"], "By": "All"}], "Preferences": ["X"]}, "without saying so")):
            op["x-changed-by"] = declared
            self.assert_stops(words, lambda: describe(bundle))

    def changed(self, declared, answer=None):
        """What is written of a screen whose list has a parameter for a text and one for several numbers, and what was warned of."""
        numbers = {"type": "array", "items": {"type": "integer", "format": "int64"}}
        op = dict(operation("getShades", answer or {"type": "object", "properties": {"Items": {"type": "array", "items": ref("Shade")}}}), **{"x-changed-by": declared})
        op["parameters"] = [{"name": "Kind", "in": "query", "schema": {"type": "string"}}, {"name": "ShadeNums", "in": "query", "style": "form", "explode": False, "schema": numbers}]
        with contextlib.redirect_stderr(io.StringIO()) as warned:
            text = gen.cs_changed_by(*gen.Generator(make_bundle()).changed_by(op))
        return text, warned.getvalue()

    def test_when_an_event_counts_and_what_is_asked_again(self):
        text, warned = self.changed({"Events": [{"Types": ["shade.*"], "By": "Key"}, {"Types": ["procedure.*"], "By": "PatNum", "When": ["Kind", "ShowsColors"]},
                                                {"Types": ["code.*"], "By": "All", "When": ["Kind"], "With": "ShadeNums"}], "Also": ["NewRows", "Clock", "Preferences"], "Preferences": ["ShowsColors"]})
        self.assertEqual(warned, "")
        self.assertEqual(text, 'new ApiChangedBy(new ApiChangedByEvents[] { new ApiChangedByEvents(ApiChangedByMember.Key,"shade.*"),'
                               'new ApiChangedByEvents(ApiChangedByMember.PatNum,"procedure.*") { When=new[] { "Kind","ShowsColors" } },'
                               'new ApiChangedByEvents(ApiChangedByMember.All,"code.*") { When=new[] { "Kind" },With="ShadeNums" } },isNewRows:true,isByClock:true,preferences:new[] { "ShowsColors" })')

    def test_an_event_that_counts_while_the_answer_has_a_part(self):
        answer = {"type": "object", "properties": {"Parts": {"type": "array", "items": {"type": "string", "enum": ["Texts", "Pictures"]}}}}
        text, warned = self.changed({"Events": [{"Types": ["a.*"], "By": "PatNum", "When": ["Pictures"]}, {"Types": ["b.*"], "By": "All", "When": ["Texts", "Kind"]}]}, answer)
        self.assertEqual(warned, "")
        self.assertEqual(text, 'new ApiChangedBy(new ApiChangedByEvents[] { new ApiChangedByEvents(ApiChangedByMember.PatNum,"a.*") { WhenParts=new[] { "Pictures" } },'
                               'new ApiChangedByEvents(ApiChangedByMember.All,"b.*") { When=new[] { "Kind" },WhenParts=new[] { "Texts" } } })')
        self.assertIn("ApiChangedByMember.Unknown", self.changed({"Events": [{"Types": ["a.*"], "By": "PatNum", "When": ["Sounds"]}]}, answer)[0])

    def test_an_event_by_user_of_an_answer_without_users_is_the_callers(self):
        declared = {"Events": [{"Types": ["mark.*"], "By": "UserNum"}]}
        self.assertIn(" },isUserOfCaller:true)", self.changed(declared)[0])
        self.assertIn('ApiChangedByMember.EmailAddressNum,"a.*"', self.changed({"Events": [{"Types": ["a.*"], "By": "EmailAddressNum"}]})[0])
        self.assertNotIn("isUserOfCaller", self.changed(declared, {"type": "object", "properties": {"UserNums": {"type": "array", "items": {"type": "integer"}}}})[0])
        self.assertNotIn("isUserOfCaller", self.changed({"Events": [{"Types": ["mark.*"], "By": "All"}]})[0])

    def test_an_unknown_word_of_what_changes_a_screen_counts_always_and_is_warned_of(self):
        for more in ({"By": "ProvNum"}, {"Until": 1}, {"When": ["Gone"]}, {"When": []}, {"With": "Kind"}, {"With": "Gone"}):
            text, warned = self.changed({"Events": [dict({"Types": ["a.*"], "By": "PatNum", "When": ["Kind"]}, **more), {"Types": ["b.*"], "By": "PatNum"}]})
            self.assertEqual(text, 'new ApiChangedBy(new ApiChangedByEvents[] { new ApiChangedByEvents(ApiChangedByMember.Unknown,"a.*"),new ApiChangedByEvents(ApiChangedByMember.PatNum,"b.*") })', str(more))
            self.assertIn("getShades: x-changed-by has an event", warned)
        for declared, word in (({"Also": ["Weather"]}, "Weather"), ({"Events": [], "Screens": 1}, "Screens")):
            text, warned = self.changed(declared)
            self.assertEqual(text, "new ApiChangedBy(new ApiChangedByEvents[] {  },isUnknown:true)")
            self.assertIn("has " + word, warned)

    def test_a_table_without_a_list_has_no_filters(self):
        row_tables = describe(make_bundle())
        self.assertNotIn("class ", gen.render_filters(PIN, row_tables))
        self.assertNotIn("rowsOfPage", gen.render_rows(PIN, row_tables))

    def test_a_filter_it_cannot_tell_stops_with_its_name(self):
        self.assert_stops("filter Odd of ColorList", lambda: describe(with_filters({"Odd": ({"type": "object"}, says("Name"))})))
        self.assert_stops("filter Odd of ColorList", lambda: describe(with_filters({"Odd": ({"type": "string", "format": "uri"}, says("Name"))})))
        self.assert_stops("filter Odd-One of ColorList", lambda: describe(with_filters({"Odd-One": {"type": "boolean"}})))

    def test_a_list_of_something_else_stops(self):
        bundle = with_filters({})
        bundle["paths"]["/colorlists"]["get"]["responses"]["200"] = content({"type": "object", "properties": {"Items": {"type": "array", "items": ref("Shade")}}})
        self.assert_stops("is not its row", lambda: describe(bundle))

    def test_what_is_personal_is_no_filter(self):
        filters = {"Name": {"type": "string"}, "NameStarts": ({"type": "string"}, says("Name", "StartsWith")), "Words": ({"type": "string"}, "Special"), "ItemOrder": {"type": "integer"}}
        bundle = with_filters(filters)
        self.assertEqual(describe(bundle, "ColorList\nColorList?Words staff want it").tables[0]["private"], [])
        parameters = {x["name"]: x for x in bundle["paths"]["/colorlists"]["get"]["parameters"]}
        for name in ("Name", "NameStarts", "Words"):
            parameters[name]["x-personal"] = True
        row_tables = describe(bundle)
        self.assertEqual(row_tables.tables[0]["private"], ["Name", "NameStarts", "Words"])
        self.assertEqual([x[0] for x in row_tables.tables[0]["filters"]], ["ItemOrder"])
        self.assertIn("Not made, since an address holds nothing personal: Name, NameStarts, Words.", gen.render_filters(PIN, row_tables))
        self.assert_stops("no filter that can be made", lambda: describe(bundle, "ColorList\nColorList?Words staff want it"))
        parameters["Name"]["required"] = True
        self.assert_stops("something personal", lambda: describe(bundle))

    def test_the_marks_of_an_operation(self):
        bundle = make_bundle({"Token": {"type": "string", "x-secret": True}})
        text = lambda op, method="get": gen.cs_operation(gen.Generator(bundle).describe("/colorlists", {}, method, op))
        plain = text(operation("getShade", ref("Shade")))
        self.assertEqual([x for x in ("isAsOfAlways", "isAnswerSecret", "screens", "changedBy") if x in plain], [])
        self.assertIn(",isAsOfAlways:true,changedBy:", text(dict(operation("getShade"), **{"x-changed-by": {"Also": ["Date"]}})))
        self.assertIn(",isAsOfAlways:true)", text(dict(operation("getShade"), **{"x-lists": []})))
        self.assertIn(",isReadsOnly:true,isAsOfAlways:true,changedBy:", text(dict(operation("searchShades"), **{"x-reads-only": True, "x-changed-by": {"Also": ["Date"]}}), "post"))
        self.assertIn(",isAnswerSecret:true)", text(operation("getColorList", {"type": "array", "items": ref("ColorList")})))
        self.assertNotIn("isAnswerSecret", text(operation("createColorList", ref("Shade"), ref("ColorList")), "post"))
        self.assertNotIn("isNeverRepeated", plain)
        for name in gen.NEVER_REPEATED:
            self.assertIn(",isNeverRepeated:true)", text(operation(name), "post"))
        self.assertIn(',screens:new[] { "getShade","getOther" })', text(dict(operation("saveShade"), **{"x-screens": ["getShade", "getOther"]}), "post"))

    def test_what_is_personal_of_a_read(self):
        bundle = make_bundle()
        bundle["components"]["schemas"]["Query"] = {"type": "object", "properties": {"Text": {"type": "string", "x-personal": True}, "Box": {"type": "string"}}}
        search = lambda name, schema: dict(operation(name, None, schema), **{"x-reads-only": True})
        text = lambda op, method: gen.cs_operation(gen.Generator(bundle).describe("/shades/Search", {}, method, op))
        self.assertIn(',personal:new[] { "Text" })', text(search("searchShades", ref("Query")), "post"))
        self.assertNotIn("personal:", text(search("findShade", ref("ColorList")), "post"), "no save names it: not known")
        bundle["paths"]["/shades"] = {"post": dict(operation("saveShade"), **{"x-screens": ["findShade"]})}
        self.assertIn(",personal:new string[0])", text(search("findShade", ref("ColorList")), "post"))
        listed = operation("listShades")
        self.assertNotIn("personal:", text(listed, "get"))
        listed["parameters"] = [{"name": "Phone", "in": "query", "schema": {"type": "string"}, "x-personal": True}, {"name": "Limit", "in": "query", "schema": {"type": "integer"}}]
        self.assertIn(',personal:new[] { "Phone" })', text(listed, "get"))

    def test_a_screen_alone_is_not_the_answer_of_a_save_without_one(self):
        alone = {"description": "x", "content": {"application/json": {"schema": {"type": "object", "properties": {"Screen": {"type": "object"}}}}}}
        answer = lambda responses, op_id="deleteShade": gen.Generator(make_bundle({})).answer_schema({"operationId": op_id, "responses": responses})
        both = {"200": content(ref("Preview")), "202": content(ref("Run"))}
        self.assertEqual(ref("Preview"), answer(both))
        self.assertEqual(ref("Run"), answer(both, "runFinanceCharges"), "the one that the program asks for")
        self.assertIsNone(answer({"204": {"description": "x"}}))
        self.assertIsNone(answer({"200": alone, "204": {"description": "x"}}))
        self.assertIsNotNone(answer({"200": alone}))

    def test_a_key_that_cannot_be_null_is_a_number(self):
        columns = {x: dict({"type": y, "format": "int64"}, **z) for x, y, z in (("ShadeNum", ["integer", "null"], {"x-references": "shade.ShadeNum"}),
                   ("OtherNum", ["integer", "null"], {}), ("FShadeNum", "integer", {"x-references": "shade.ShadeNum"}))}
        kinds = {x[0]: x[1] for x in describe(make_bundle(columns, lists=False)).tables[0]["columns"]}
        self.assertEqual([kinds[x] for x in ("ColorListNum", "ShadeNum", "OtherNum", "FShadeNum")], ["Key", "Key", "Key", "Whole"])

    def test_a_read_by_post(self):
        self.assertNotIn("isReadsOnly", gen.cs_operation(gen.Generator(with_filters({})).describe("/colorlists", {}, "post", operation("searchColorLists"))))
        op = dict(operation("searchColorLists"), **{"x-reads-only": True})
        generator = gen.Generator(with_filters({}))
        self.assertIn(",isReadsOnly:true)", gen.cs_operation(generator.describe("/colorlists/Search", {}, "post", op)))
        self.assert_stops("nothing of a save", lambda: generator.describe("/colorlists/Search", {}, "put", op))
        op["parameters"] = [{"name": "Idempotency-Key", "in": "header"}]
        self.assert_stops("nothing of a save", lambda: generator.describe("/colorlists/Search", {}, "post", op))

    def test_a_type_with_the_name_of_a_table_class_stops(self):
        tables = gen.read_table_classes()
        gen.check_names(["ApiTaskHist", "Recall", "TaskView"], tables)
        self.assert_stops("CLASS_NAMES: SubstitutionLink, TaskHist", lambda: gen.check_names(["TaskHist", "Recall", "SubstitutionLink"], tables))

    def test_the_type_of_an_enum_is_read_from_the_class(self):
        self.assertEqual(gen.read_enum_type("Appointment", "AptStatus"), "ApptStatus")
        self.assert_stops("Appointment.Gone", lambda: gen.read_enum_type("Appointment", "Gone"))

    def test_the_list(self):
        self.assertEqual(gen.parse_rows("# x\nDef\nDef.Old no longer used # why\nDef+Confirm asked first\nDef?Hidden a small table\n"),
                         {"Def": {"Old": "no longer used", "+Confirm": "asked first", "?Hidden": "a small table"}})
        for text, words in (("Def\nDef\n", "twice"), ("Def.Old gone\n", "not named above"), ("Def\nDef.Old\n", "line 2"), ("Def x\n", "line 1"), ("Def\nDef!list x\n", "line 2")):
            self.assert_stops(words, lambda: gen.parse_rows(text))
        self.assert_stops("is served", lambda: describe(make_bundle(), "ColorList\nColorList.Name not served"))
        self.assert_stops("no table schema", lambda: describe(make_bundle(), "Shade"))

    def with_lists(self, item, columns=None, names=("ColorLists",)):
        bundle = make_bundle(columns, lists=False)
        bundle["components"]["schemas"]["ReferenceListName"] = {"type": "string", "enum": list(names)}
        bundle["paths"]["/referencedata"] = {"get": dict(operation("getReferenceData"), **{"x-lists": [dict({"Name": "ColorLists", "Row": "ColorList", "Events": ["colorlist.*"]}, **item)]})}
        return bundle

    def describe_lists(self, bundle, lines="", rows="ColorList"):
        return gen.ReferenceLists(describe(bundle, rows), gen.parse_lists(lines))

    def test_a_list_in_memory(self):
        columns = {"Shade": ref("Shade"), "Secret": {"type": "string"}, "Every": {"allOf": [ref("Interval")]}}
        bundle = self.with_lists({"Order": ["ItemOrder DESC"], "Without": ["Secret"], "WithoutRows": ["Rare"], "PerUser": True}, columns)
        bundle["components"]["schemas"]["Interval"] = {"type": "object", "properties": {"Years": {"type": "integer"}}}
        text = gen.render_lists(PIN, self.describe_lists(bundle, rows="ColorList\nColorList.Old no longer used"))
        for words in ('new ApiReferenceList("ColorLists",new ApiRowTable(typeof(global::OpenPmsDentalBusiness.ColorList),"colorlist","/referencedata","ColorListNum",new[] {',
                      'new ApiRowColumn("Shade",ApiRowKind.Enum,ApiRowUse.None,apiRowEnum:ApiRowTables._enumShade),', 'new ApiRowColumn("Every",ApiRowKind.Interval,ApiRowUse.None),',
                      '["Secret"]="the list comes without it",', '["Old"]="no longer used",',
                      '}),new[] { "colorlist.*" },arrayOrder:new[] { "ItemOrder DESC" },arrayRowsLeftOut:new[] { "Rare" },isPerUser:true),'):
            self.assertIn(words, text)
        self.assertNotIn('ApiRowColumn("Secret"', text)
        item = self.describe_lists(self.with_lists({"Fields": ["ColorListNum", "Name"]}, columns={"Secret": {"type": "string"}})).lists[0]
        self.assertEqual(([x[0] for x in item["columns"]], item["left_out"]), (["ColorListNum", "Name"], ["ItemOrder", "Secret"]))

    def test_what_the_generator_does_not_know_of_a_list_stops(self):
        for item, words in (({"Hidden": 1}, "has Hidden"), ({"Row": "Gone"}, "has no row"), ({"Events": []}, "no events"), ({"Without": ["Gone"]}, "names Gone"),
                            ({"Order": ["Gone"]}, "names Gone"), ({"Fields": ["Gone"]}, "names Gone"), ({"Fields": ["Name"], "Without": ["Name"]}, "two ways")):
            self.assert_stops(words, lambda: self.describe_lists(self.with_lists(item)))
        self.assert_stops("the names of ReferenceListName", lambda: self.describe_lists(self.with_lists({}, names=("ColorLists", "Shades"))))
        self.assert_stops("0 operations with x-lists", lambda: self.describe_lists(make_bundle()))
        self.assert_stops("the row of no list", lambda: self.describe_lists(self.with_lists({}), "Def\nDef.Old no longer used"))
        self.assert_stops("is served", lambda:
                          gen.ReferenceLists(gen.RowTables(gen.Generator(self.with_lists({})), {}), gen.parse_lists("ColorList\nColorList.Name old")))
        self.assert_stops("has no list Gone", lambda: self.describe_lists(self.with_lists({}), "-Gone kept nowhere"))
        for lines in ("ColorList\nColorList+Name it is a column", "ColorList\nColorList+Gone it is not there"):
            self.assert_stops("is not computed", lambda: gen.ReferenceLists(gen.RowTables(gen.Generator(self.with_lists({})), {}), gen.parse_lists(lines)))

    def test_what_is_computed_for_a_row_is_taken_when_lists_txt_names_it(self):
        columns = {"Bridge": {"allOf": [ref("Shade")], "readOnly": True, "x-computed": True}, "IsOurs": {"type": "boolean", "x-computed": True}, "Uses": {"type": "integer", "x-computed": True}}
        lists = gen.ReferenceLists(gen.RowTables(gen.Generator(self.with_lists({}, columns)), {}), gen.parse_lists("ColorList\nColorList+Bridge which one\nColorList+IsOurs whether it is"))
        text = gen.render_lists(PIN, lists)
        self.assertIn('new ApiRowColumn("Bridge",ApiRowKind.Enum,ApiRowUse.None,isNullable:true,apiRowEnum:ApiRowTables._enumShade,isNullUnknown:true),', text)
        self.assertIn('new ApiRowColumn("IsOurs",ApiRowKind.YesNo,ApiRowUse.None),', text)
        self.assertNotIn("Uses", text)
        self.assertNotIn("notServed", text)

    def test_a_text_that_is_an_enums_member(self):
        gen.ENUM_TEXTS["ColorList.Name"] = "Shade"
        try:
            self.assertIn('new ApiRowColumn("Name",ApiRowKind.Enum,ApiRowUse.None,apiRowEnum:ApiRowTables._enumShade),', gen.render_lists(PIN, self.describe_lists(self.with_lists({}))))
        finally:
            del gen.ENUM_TEXTS["ColorList.Name"]

    def test_an_amount_that_nobody_knows_is_not_read_as_0(self):
        amount = {"type": "number", "format": "decimal"}
        schema = {"type": "object", "required": ["Paid"], "properties": {"Paid": amount, "Fee": {"type": ["number", "null"], "format": "decimal"}, "Note": {"type": "string"}}}
        bundle = make_bundle(lists=False)
        bundle["components"]["schemas"].update({"Plain": schema, "Era": dict(schema, properties=dict(schema["properties"], UnknownAmounts={"type": "array", "items": {"type": "string"}}, Value={"type": "string"}, Place={"type": "integer"}))})
        generator = gen.Generator(bundle)
        for name in ("Plain", "Era"):
            generator.type_of(ref(name), "", "")
        text = gen.render(PIN, generator, [])
        era, plain = text.split("partial class Era ")[1].split("partial class ")[0], text.split("partial class Plain ")[1].split("partial class ")[0]
        self.assertIn("public decimal Paid { get; set; }", plain)
        self.assertNotIn("UnknownAmount", plain)
        self.assertIn('[JsonRequired]\r\n\t\t[JsonPropertyName("Paid")]\r\n\t\tinternal decimal PaidAsAnswered { get; set; }', era)
        self.assertIn('public decimal Paid { get { return UnknownAmount.GetKnown(PaidAsAnswered,"Paid",UnknownAmounts); }', era)
        self.assertIn('public decimal? FeeIfKnown { get { return UnknownAmount.IsKnown("Fee",UnknownAmounts) ? FeeAsAnswered : (decimal?)null; } }', era)
        self.assertIn("Note { get; set; }", era)
        self.assertIn("public int? Place { get; set; }", era)
        self.assertIn('public string? ValueIfKnown { get { return UnknownAmount.IsKnown("Value",UnknownAmounts) ? ValueAsAnswered : (string?)null; } }', era)

    def test_a_word_or_nothing(self):
        lists = self.describe_lists(self.with_lists({}, {"Shade": {"anyOf": [ref("Shade"), {"type": "null"}], "description": "Null in an old row."}}))
        self.assertIn('new ApiRowColumn("Shade",ApiRowKind.Enum,ApiRowUse.None,isNullable:true,apiRowEnum:ApiRowTables._enumShade),', gen.render_lists(PIN, lists))

    def test_a_list_that_the_program_does_not_take(self):
        bundle = self.with_lists({}, names=("ColorLists", "Shelves"))
        bundle["paths"]["/referencedata"]["get"]["x-lists"].append({"Name": "Shelves", "Row": "ColorList", "Events": ["shelf.*"]})
        lists = self.describe_lists(bundle, "-Shelves kept nowhere\n")
        self.assertEqual([x["name"] for x in lists.lists], ["ColorLists"])
        self.assertIn("internal const int CountOfSpecification=2;", gen.render_lists(PIN, lists))


if __name__ == "__main__":
    unittest.main()

"""API-0 (docs/specs/openpms-api-mode.md, sections 3.2 and 3.11): the generated types of the OpenPMS API client.

Reads the specification's bundle (dist/openapi.yaml) at the commit pinned in spec-pin.txt, and writes
OpenPmsDentalBusiness/Api/Generated/ApiModels.g.cs: a C# 8 class per schema the operations of operations.txt reach (request bodies,
success answers, the Problem schema), with [JsonPropertyName] and [JsonRequired], and the table of those operations (ApiOperations).
No table of a settings schema's fields is generated: the settings windows are drawn from the API's settings catalog when they open
(API-SET-1, docs/specs/api-practice-settings.md, section 3). Enums stay strings (the specification adds values within v1).
No description of the specification is copied: names, types and the pin.

API-ROWS (docs/specs/api-rows.md, section 2): from the table classes named in rows.txt it also writes Generated/ApiRowTables.g.cs, the description
of each table's rows (operations, columns and their kinds) that the one adapter for plain tables (Api/Rows/ApiRows.cs) maps them by.
test_generate_api_client.py holds its rules on a small made-up specification.

    python -I tools/api-client/generate_api_client.py                 downloads the pinned bundle from GitHub, checks its SHA-256, writes
    python -I tools/api-client/generate_api_client.py --spec <file>   reads a local copy of the bundle instead (the same hash is required)
    python -I tools/api-client/generate_api_client.py --check         compares with the committed files (exit 1 when one differs)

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
ROWS = os.path.join(HERE, "rows.txt")
OUT_ROWS = os.path.join(ROOT, "OpenPmsDentalBusiness", "Api", "Generated", "ApiRowTables.g.cs")
MAX_BYTES = 64 * 1024 * 1024
RX_NAME = re.compile(r"^[A-Za-z][A-Za-z0-9_]*$")
RX_SHA = re.compile(r"^[0-9a-f]{40}$")
RX_HEX64 = re.compile(r"^[0-9a-f]{64}$")

# The C# name of a schema whose own name is a table class of the program that most files use beside OpenPmsDentalBusiness.Api: the same
# name there would make every such use ambiguous (SP-STMT: mergePatients answers with the Patient schema; PAYPLAN-PROJ:
# listProjectedPayPlanCharges answers with PayPlanCharge; NAMES: RecordReference, the program's own in OpenPmsDentalBusiness).
CLASS_NAMES = {"Patient": "ApiPatient", "PayPlanCharge": "ApiPayPlanCharge", "RecordReference": "ApiRecordReference",
               # MA-ROUTE: the setup lists' tables.
                "AutoNote": "ApiAutoNote", "AutomationCondition": "ApiAutomationCondition", "Cert": "ApiCert", "Computer": "ApiComputer",
                "ComputerPref": "ApiComputerPref", "County": "ApiCounty", "DashboardCell": "ApiDashboardCell", "Def": "ApiDef",
                "DefLink": "ApiDefLink", "DisplayField": "ApiDisplayField", "DisplayReport": "ApiDisplayReport", "FieldDefLink": "ApiFieldDefLink",
                "HL7DefField": "ApiHL7DefField", "HL7Msg": "ApiHL7Msg", "ImagingDeviceSettings": "ApiImagingDeviceSettings",
                "LetterMergeField": "ApiLetterMergeField", "MountItemDefGuide": "ApiMountItemDefGuide", "PatFieldPickItem": "ApiPatFieldPickItem",
                "PharmClinic": "ApiPharmClinic", "Program": "ApiProgram", "ProgramProperty": "ApiProgramProperty", "ProviderErx": "ApiProviderErx",
                "QuickPasteNote": "ApiQuickPasteNote", "RequiredField": "ApiRequiredField", "RequiredFieldCondition": "ApiRequiredFieldCondition",
                "RxAlert": "ApiRxAlert", "RxDef": "ApiRxDef", "ScheduledProcess": "ApiScheduledProcess", "UserQuery": "ApiUserQuery",
                # MA-ROUTE-3: the patients' and the procedures' tables.
                "Appointment": "ApiAppointment", "Carrier": "ApiCarrier", "CodeGroup": "ApiCodeGroup", "EhrPatient": "ApiEhrPatient",
                "Employer": "ApiEmployer", "Guardian": "ApiGuardian", "InsPlan": "ApiInsPlan", "InsSub": "ApiInsSub",
                "OrthoCase": "ApiOrthoCase", "OrthoPlanLink": "ApiOrthoPlanLink", "OrthoProcLink": "ApiOrthoProcLink",
                "OrthoSchedule": "ApiOrthoSchedule", "PatField": "ApiPatField", "PatPlan": "ApiPatPlan",
                "PatRestriction": "ApiPatRestriction", "EhrNotPerformed": "ApiEhrNotPerformed", "PatientEditSameForFamily": "ApiPatientEditSameForFamily",
                "PatientLink": "ApiPatientLink", "PatientNote": "ApiPatientNote", "PatientRace": "ApiPatientRace",
                "PayorType": "ApiPayorType", "Popup": "ApiPopup", "ProcCodeNote": "ApiProcCodeNote", "ProcMultiVisit": "ApiProcMultiVisit",
                "ProcNote": "ApiProcNote", "Procedure": "ApiProcedure", "ProcedureCode": "ApiProcedureCode", "Provider": "ApiProvider", "Question": "ApiQuestionRow",
                "Reactivation": "ApiReactivation", "RefAttach": "ApiRefAttach", "Referral": "ApiReferral",
                # MA-ROUTE-4: insurance setup's and the appointments' tables.
                "AppointmentType": "ApiAppointmentType", "ApptView": "ApiApptView", "ApptViewItem": "ApiApptViewItem",
                "Benefit": "ApiBenefit", "ClaimForm": "ApiClaimForm", "ClaimFormItem": "ApiClaimFormItem",
                "DiscountPlan": "ApiDiscountPlan", "DiscountPlanSub": "ApiDiscountPlanSub", "Fee": "ApiFee",
                "FeeSchedGroup": "ApiFeeSchedGroup", "FormPat": "ApiFormPat", "HistAppointment": "ApiHistAppointment",
                "InsBlueBookRule": "ApiInsBlueBookRule", "InsPendingConvertResult": "ApiInsPendingConvertResult",
                "InsPlanMergeResult": "ApiInsPlanMergeResult", "InsPlanSubstitution": "ApiInsPlanSubstitution",
                "InsVerify": "ApiInsVerify", "LabCase": "ApiLabCase", "LabCaseProduct": "ApiLabCaseProduct",
                "LabTurnaround": "ApiLabTurnaround", "Laboratory": "ApiLaboratory", "Operatory": "ApiOperatory", "Schedule": "ApiSchedule",
                "UserodApptView": "ApiUserodApptView",
                # MA-ROUTE-SECURITY: users, user groups and their permissions.
                "Userod": "ApiUserod", "UserGroup": "ApiUserGroup", "GroupPermission": "ApiGroupPermission",
                "Clinic": "ApiClinic", "ReplicationServer": "ApiReplicationServer", "SshHostKey": "ApiSshHostKey",
                # MA-ROUTE-5: the treatment plans' tables.
                "ProcTP": "ApiProcTP", "TreatPlan": "ApiTreatPlan", "TreatPlanAttach": "ApiTreatPlanAttach", "TreatPlanSignBox": "ApiTreatPlanSignBox",
                # MA-ROUTE-CHART: the chart and clinical tables.
                "Allergy": "ApiAllergy", "AllergyDef": "ApiAllergyDef", "Disease": "ApiDisease", "DiseaseDef": "ApiDiseaseDef",
                "DiseaseDefMergeResult": "ApiDiseaseDefMergeResult",
                "Medication": "ApiMedication", "MedicationPat": "ApiMedicationPat", "OrthoChart": "ApiOrthoChart",
                "OrthoChartRow": "ApiOrthoChartRow", "OrthoChartTab": "ApiOrthoChartTab",
                "OrthoChartTabLink": "ApiOrthoChartTabLink", "OrthoHardware": "ApiOrthoHardware", "PerioExam": "ApiPerioExam",
                "PerioReading": "ApiPerioReading", "RxPat": "ApiRxPat", "ToothInitial": "ApiToothInitial",
                "Vitalsign": "ApiVitalsign",
                # MA-ROUTE-10: tasks, commlogs, alerts and staff messages (Task is .NET's name too).
                "AlertCategory": "ApiAlertCategory", "AlertItem": "ApiAlertItem", "AlertSub": "ApiAlertSub", "Commlog": "ApiCommlog",
                "SigMessage": "ApiSigMessage", "Task": "ApiTask", "TaskAttachment": "ApiTaskAttachment", "TaskList": "ApiTaskList",
                "TaskNote": "ApiTaskNote", "TaskSubscription": "ApiTaskSubscription",
                # MA-ROUTE-12: images.
                "Document": "ApiDocument", "DocumentPair": "ApiDocumentPair", "EhrLabImage": "ApiEhrLabImage",
                "ImageAdjustPreset": "ApiImageAdjustPreset", "ImageDraw": "ApiImageDraw", "Mount": "ApiMount", "MountItem": "ApiMountItem",
                # MA-ROUTE-13: sheets, eForms, EOBs and screenings.
                "EForm": "ApiEForm", "EFormDef": "ApiEFormDef", "EFormField": "ApiEFormField", "EFormFieldDef": "ApiEFormFieldDef",
                "EFormImportRule": "ApiEFormImportRule", "EobAttach": "ApiEobAttach", "Screen": "ApiScreen",
                "ScreenGroup": "ApiScreenGroup", "ScreenPat": "ApiScreenPat", "Sheet": "ApiSheet", "SheetDef": "ApiSheetDef",
                "SheetField": "ApiSheetField", "SheetFieldDef": "ApiSheetFieldDef",
                # MA-ROUTE-14: the time clock, supplies and accounting.
                "ClockEvent": "ApiClockEvent", "JournalEntry": "ApiJournalEntry", "PayPeriod": "ApiPayPeriod", "Reconcile": "ApiReconcile",
                "Supply": "ApiSupply", "SupplyCount": "ApiSupplyCount", "SupplyCountLine": "ApiSupplyCountLine", "SupplyLedger": "ApiSupplyLedger",
                "SupplyOrder": "ApiSupplyOrder", "SupplyProcCode": "ApiSupplyProcCode", "SupplySetting": "ApiSupplySetting",
                "TimeAdjust": "ApiTimeAdjust", "TimeCardRule": "ApiTimeCardRule", "Transaction": "ApiTransaction",
                # MA-ROUTE-14: the ledger.
                "Adjustment": "ApiAdjustment", "Deposit": "ApiDeposit", "PayPlanLink": "ApiPayPlanLink", "PaySplit": "ApiPaySplit",
                "Payment": "ApiPayment", "RepeatCharge": "ApiRepeatCharge",
                # MA-ROUTE-15: an amendment's scan.
                "EhrAmendment": "ApiEhrAmendment",
                # MA-ROUTE-CHART: the EHR's records and setup, and the dental school.
                "EhrMeasureEvent": "ApiEhrMeasureEvent", "EhrCarePlan": "ApiEhrCarePlan", "Encounter": "ApiEncounter",
                "Intervention": "ApiIntervention", "EhrAptObs": "ApiEhrAptObs", "VaccinePat": "ApiVaccinePat", "VaccineObs": "ApiVaccineObs",
                "EhrSummaryCcd": "ApiEhrSummaryCcd", "EhrTrigger": "ApiEhrTrigger", "CDSPermission": "ApiCDSPermission",
                "ReminderRule": "ApiReminderRule", "EduResource": "ApiEduResource", "EhrProvKey": "ApiEhrProvKey", "OIDInternal": "ApiOIDInternal",
                "VaccineDef": "ApiVaccineDef", "DrugManufacturer": "ApiDrugManufacturer", "DrugUnit": "ApiDrugUnit", "SchoolClass": "ApiSchoolClass",
                "SchoolCourse": "ApiSchoolCourse", "ReqNeeded": "ApiReqNeeded", "ReqStudent": "ApiReqStudent", "GradingScale": "ApiGradingScale",
                "GradingScaleItem": "ApiGradingScaleItem", "EvaluationDef": "ApiEvaluationDef",
                "EvaluationCriterionDef": "ApiEvaluationCriterionDef", "Evaluation": "ApiEvaluation",
                "EvaluationCriterion": "ApiEvaluationCriterion"}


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


def parse_rows(text):
    """rows.txt: a table class name a line, and below it "Class.Column reason" for a column of the class the API does not serve, and "Class+Field what
    it is" for a field that its create or update takes beside the columns. Returns the classes in order, each with its {column: reason} and
    {"+field": what}."""
    rows = {}
    for number, line in enumerate(text.splitlines(), 1):
        line = line.split("#", 1)[0].strip()
        if not line:
            continue
        m = re.match(r"^([A-Za-z]\w*)(?:([.+])([A-Za-z]\w*)\s+(\S.*))?$", line)
        if not m:
            sys.exit("rows.txt, line " + str(number) + ": neither a table class nor \"Class.Column reason\" nor \"Class+Field what\": " + line)
        name, sign, column, reason = m.groups()
        column = "+" + column if sign == "+" else column
        if column is None:
            if name in rows:
                sys.exit("rows.txt names a table twice: " + name)
            rows[name] = {}
            continue
        if name not in rows:
            sys.exit("rows.txt, line " + str(number) + ": " + name + " is not named above its column " + column + ".")
        if column in rows[name]:
            sys.exit("rows.txt names a column twice: " + name + "." + column)
        rows[name][column] = reason
    return rows


def read_rows():
    with open(ROWS, encoding="utf-8") as f:
        return parse_rows(f.read())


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
        self.nullable_fields = {}  # API-1: request type -> the JSON names whose schema allows null (ApiNullableFields)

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
            name = node["$ref"].split("/")[-1]
            return CLASS_NAMES.get(name, name)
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
        # CLAIMS-MOVE: a named schema of named values only ("additionalProperties" with a schema and no "properties", as ClaimAnswers),
        # which became an empty class, is a dictionary, so it is written as a JSON object of those names. Such an object given in place
        # (a setting's Values) stays JsonElement, as its callers read it.
        extra = resolved.get("additionalProperties")
        if name and types == ["object"] and isinstance(extra, dict) and extra and not resolved.get("properties") and "allOf" not in resolved:
            value_type, value_nullable = self.type_of(extra, owner, pascal(prop) + "Value")
            return "Dictionary<string," + value_type + ("?" if value_nullable else "") + ">", nullable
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

    def describe(self, path, item, method, op):
        """What the transport needs to know of an operation, its request and answer types left open."""
        params = [self.resolve(p) for p in item.get("parameters", []) or []] + [self.resolve(p) for p in op.get("parameters", []) or []]
        headers = {p["name"] for p in params if p.get("in") == "header"}
        security = op.get("security", self.bundle.get("security", []))
        return {
            "id": op["operationId"], "method": method.upper(), "path": path, "since": str(op.get("x-since", "")),
            "idempotency": "Idempotency-Key" in headers, "signers": len(headers & {"Openpms-Signer", "Openpms-Signer2"}), "ifmatch": "If-Match" in headers, "token": any("bearerToken" in s for s in security),
            "permission": ",".join(str(x) for x in (op.get("x-permission") or [])), "request": None, "response": None,
        }

    def answer_schema(self, op):
        """The JSON schema of the operation's first success answer that has one, or None."""
        for status in sorted(op.get("responses", {})):
            if str(status).startswith("2"):
                schema = self.json_body(self.resolve(op["responses"][status]))
                if schema is not None:
                    return schema
        return None

    def operations(self, wanted):
        found = {}
        for path, item in sorted(self.bundle["paths"].items()):
            for method in ("get", "put", "post", "delete", "patch"):
                op = item.get(method)
                if not op or op.get("operationId") not in wanted:
                    continue
                op_id = op["operationId"]
                request = None
                body = op.get("requestBody")
                if body:
                    schema = self.json_body(self.resolve(body))
                    if schema is not None:
                        request = self.ref_name(schema) or pascal(op_id) + "Request"
                        self.add_class(request, schema)
                        self.nullable_fields[request] = sorted(json_name for json_name, _, _, _, nullable in self.classes[request] if nullable)
                response = None
                schema = self.answer_schema(op)
                if schema is not None:
                    response = self.ref_name(schema) or pascal(op_id) + "Response"
                    self.add_class(response, schema)
                found[op_id] = dict(self.describe(path, item, method, op), request=request, response=response)
        missing = [x for x in wanted if x not in found]
        if missing:
            sys.exit("Not in the specification: " + ", ".join(missing))
        return [found[x] for x in wanted]


class RowTables:
    """API-ROWS: the description of the rows of the tables of rows.txt, from the core schemas (x-table, x-key, x-color, x-money, x-references,
    x-enum-values) and the resource's operations."""

    def __init__(self, generator, rows):
        self.generator = generator
        self.schemas = generator.schemas
        self.paths = generator.bundle["paths"]
        self.enums = {}  # enum schema name -> [(member, value)], in the specification's order
        self.tables = [self.table(name, not_served) for name, not_served in rows.items()]

    def enum(self, name, schema, where):
        values = schema.get("x-enum-values")
        if not isinstance(values, dict) or list(values) != list(schema.get("enum", [])):
            sys.exit(where + ": the enum's names have no numbers (x-enum-values).")
        members = [(str(k), int(v)) for k, v in values.items()]
        if not RX_NAME.match(name) or self.enums.setdefault(name, members) != members:
            sys.exit(where + ": two enums named " + name + ".")
        return name

    def kind(self, name, schema, key, where):
        """(kind, enum name or "", nullable) of a column, or exits with its name."""
        g = self.generator
        node = g.resolve(schema)
        enum_name = g.ref_name(schema)
        parts = node.get("allOf")
        if isinstance(parts, list) and len(parts) == 1 and not node.get("properties"):
            enum_name = g.ref_name(parts[0])
            node = dict(g.resolve(parts[0]), **{k: v for k, v in node.items() if k != "allOf"})
        types = node.get("type")
        types = types if isinstance(types, list) else [types]
        nullable = "null" in types
        types = [t for t in types if t != "null"]
        kind = types[0] if len(types) == 1 else None
        fmt = node.get("format")
        if kind == "string" and "enum" in node:
            return "Enum", self.enum(enum_name or where.replace(".", ""), node, where), nullable
        if kind == "string" and fmt is None:
            return "Text", "", nullable
        if kind == "string" and fmt in ("date", "date-time", "duration-hms"):
            return {"date": "Date", "date-time": "DateTime", "duration-hms": "Time"}[fmt], "", nullable
        if kind == "integer" and "x-color" in node:
            if node["x-color"] == "ARGB":
                return "Colour", "", nullable
        elif kind == "integer":
            # A key of another row says what it points to (x-references), or at least that none is null.
            is_key = name == key or "x-references" in node or (fmt == "int64" and nullable)
            return ("Key" if is_key else "Whole"), "", nullable
        if kind == "number":
            return ("Money" if node.get("x-money") else "Number"), "", nullable
        if kind == "boolean":
            return "YesNo", "", nullable
        if kind == "array":
            items = node.get("items", {})
            node_items = g.resolve(items)
            if node_items.get("type") == "string" and "enum" in node_items:
                return "Flags", self.enum(g.ref_name(items) or where.replace(".", ""), node_items, where), nullable
        sys.exit("rows.txt: " + where + " is of a kind the generator cannot tell (" + str(node)[:200] + ").")

    def is_schema(self, schema, name):
        return isinstance(schema, dict) and schema.get("$ref") == "#/components/schemas/" + name

    def items_of(self, schema, name, where):
        """The item schema of a whole list {"Items": [...]} of the table's rows."""
        props = self.generator.flatten(schema)[0] if schema is not None else {}
        items = self.generator.resolve(props.get("Items", {}))
        if items.get("type") != "array":
            sys.exit("rows.txt: " + name + ": " + where + " has no Items.")
        return props, items["items"]

    def table(self, name, lines):
        g = self.generator
        not_served = {column: reason for column, reason in lines.items() if not column.startswith("+")}
        beside = [column[1:] for column in lines if column.startswith("+")]
        schema = self.schemas.get(name)
        if schema is None or not schema.get("x-table") or not schema.get("x-key"):
            sys.exit("rows.txt: the specification has no table schema " + name + " (x-table, x-key).")
        key = schema["x-key"]
        props, _ = g.flatten(schema)
        if key not in props:
            sys.exit("rows.txt: " + name + " has no column " + key + ", its x-key.")
        paths = []
        for path, item in self.paths.items():
            if not re.match(r"^/[a-z0-9]+/\{" + key + r"\}$", path):
                continue
            if any(m in item and self.is_schema(g.answer_schema(item[m]), name) for m in ("get", "put")):
                paths.append(path)
        if len(paths) != 1:
            sys.exit("rows.txt: " + name + " has " + str(len(paths)) + " resources, not one: " + ", ".join(paths))
        path_row = paths[0]
        collection = path_row[:path_row.rindex("/")]
        row, coll, whole = self.paths[path_row], self.paths.get(collection, {}), self.paths.get(collection + "/All", {})
        ops = {}
        fields = {"Create": {}, "Update": {}, "Replace": {}}
        for use, path, item, method in (("Get", path_row, row, "get"), ("Create", collection, coll, "post"), ("Update", path_row, row, "put"),
                                        ("Delete", path_row, row, "delete"), ("GetAll", collection + "/All", whole, "get"),
                                        ("ReplaceAll", collection, coll, "put")):
            op = item.get(method)
            if op is None:
                ops[use] = None
                continue
            info = g.describe(path, item, method, op)
            info["request"] = "JsonObject" if op.get("requestBody") else None
            info["response"] = "JsonObject" if g.answer_schema(op) is not None else None
            ops[use] = info
            if use in ("Create", "Update"):
                fields[use] = g.flatten(g.json_body(g.resolve(op["requestBody"])))[0]
        if not any(ops[use] for use in ("Create", "Update", "Delete", "ReplaceAll")):
            sys.exit("rows.txt: " + name + ": the specification has no plain save for it.")
        extra, item_extra, place = [], [], ""
        if ops["GetAll"]:
            self.items_of(g.answer_schema(whole["get"]), name, ops["GetAll"]["id"])
        if ops["ReplaceAll"]:
            self.items_of(g.answer_schema(coll["put"]), name, ops["ReplaceAll"]["id"] + "'s answer")
            body, item_schema = self.items_of(g.json_body(g.resolve(coll["put"]["requestBody"])), name, ops["ReplaceAll"]["id"])
            fields["Replace"] = g.flatten(item_schema)[0]
            if key not in fields["Replace"]:
                sys.exit("rows.txt: " + name + ": an item of " + ops["ReplaceAll"]["id"] + " has no " + key + ".")
            extra = [x for x in body if x != "Items"]
            item_extra = [x for x in fields["Replace"] if x not in props]
            for x in item_extra:
                del fields["Replace"][x]
            left_out = [x for x in fields["Update"] if x not in fields["Replace"]]
            if left_out not in ([], ["ItemOrder"]):  # ItemOrder is the item's place; any other column would be lost
                sys.exit("rows.txt: " + name + ": an item of " + ops["ReplaceAll"]["id"] + " does not take " + ", ".join(left_out) + ".")
            place = "ItemOrder" if "ItemOrder" in props and "ItemOrder" not in fields["Replace"] else ""
        columns = []
        # x-beside: a field the API keeps in a table of its own beside the row's, and answers with it. It is no column of the class: a save of its own sends it.
        kept_beside = [x for x, x_schema in props.items() if g.resolve(x_schema).get("x-beside")]
        for column, column_schema in props.items():
            if column in kept_beside:
                continue
            where = name + "." + column
            if not RX_NAME.match(column):
                sys.exit("rows.txt: " + where + " is not a column name.")
            if g.resolve(column_schema).get("x-computed"):
                continue  # the API's own, no column of the table
            kind, enum_name, nullable = self.kind(column, column_schema, key, where)
            uses = [u for u in ("Create", "Update", "Replace") if column in fields[u] and column != key]
            columns.append((column, kind, enum_name, nullable, uses))
        for field in beside:
            if field in props or not any(field in fields[use] for use in ("Create", "Update")):
                sys.exit("rows.txt: " + name + "+" + field + " is no field that its create or update takes beside the columns; take its line out.")
        for use, names in fields.items():
            unknown = [x for x in names if x not in props and x not in beside]
            if unknown:
                sys.exit("rows.txt: " + name + ": " + use + " takes what is no column of the table (name each as " + name
                         + "+Field): " + ", ".join(unknown) + ".")
        for column in not_served:
            if column in props:
                sys.exit("rows.txt: " + name + "." + column + " is served; take its line out.")
        return {"name": name, "table": schema["x-table"], "collection": collection, "key": key, "ops": ops, "extra": extra, "item_extra": item_extra, "place": place, "columns": columns,
                "not_served": not_served}


def cs_string(s):
    return '"' + s.replace("\\", "\\\\").replace('"', '\\"') + '"'


def cs_operation(op):
    return "new ApiOperation(" + ",".join([
        cs_string(op["id"]), cs_string(op["method"]), cs_string(op["path"]), cs_string(op["since"]),
        "needsToken:" + ("true" if op["token"] else "false"),
        "takesIdempotencyKey:" + ("true" if op["idempotency"] else "false"),
        "requiresIfMatch:" + ("true" if op["ifmatch"] else "false"),
        "permission:" + cs_string(op["permission"]),
        "typeRequest:" + ("typeof(" + op["request"] + ")" if op["request"] else "null"),
        "typeResponse:" + ("typeof(" + op["response"] + ")" if op["response"] else "null"),
    ] + (["signers:" + str(op["signers"])] if op["signers"] else [])) + ")"


def write_head(w, pin, source):
    w("// GENERATED by tools/api-client/generate_api_client.py from " + source + ". Do not edit: change the list or the pin and regenerate.")
    w("// Derived from the OpenPMS API specification, " + pin["repository"] + ", commit " + pin["commit"] + ",")
    w("// version " + pin["version"] + " (dist/openapi.yaml, SHA-256 " + pin["bundle-sha256"] + ").")
    w("// Licensed under the GNU Affero General Public License, version 3 or later (AGPL-3.0-or-later), as the specification is; see NOTICE.")
    w("#nullable enable")


def render_rows(pin, row_tables):
    """Generated/ApiRowTables.g.cs (API-ROWS)."""
    lines = []
    w = lines.append
    write_head(w, pin, "rows.txt")
    w("using System.Collections.Generic;")
    w("using System.Text.Json.Nodes;")
    w("")
    w("namespace OpenPmsDentalBusiness.Api.Rows {")
    w("\t///<summary>The rows of the tables of tools/api-client/rows.txt, in its order: how ApiRows maps each to the API.</summary>")
    w("\tpublic static partial class ApiRowTables {")
    w("\t\t#region Enums: each member's name and the number the program stores")
    for name in sorted(row_tables.enums):
        w("\t\tprivate static readonly ApiRowEnum _enum" + name + "=new ApiRowEnum(" + cs_string(name) + ","
          + ",".join("(" + cs_string(m) + "," + str(v) + ")" for m, v in row_tables.enums[name]) + ");")
    w("\t\t#endregion")
    w("")
    w("\t\tprivate static ApiRowTable[] MakeAll() {")
    w("\t\t\treturn new[] {")
    for table in row_tables.tables:
        w("\t\t\t\tnew ApiRowTable(typeof(global::OpenPmsDentalBusiness." + table["name"] + ")," + cs_string(table["table"]) + ","
          + cs_string(table["collection"]) + "," + cs_string(table["key"]) + ",new[] {")
        for column, kind, enum_name, nullable, uses in table["columns"]:
            w("\t\t\t\t\tnew ApiRowColumn(" + cs_string(column) + ",ApiRowKind." + kind + ","
              + ("|".join("ApiRowUse." + u for u in uses) if uses else "ApiRowUse.None")
              + (",isNullable:true" if nullable else "") + (",apiRowEnum:_enum" + enum_name if enum_name else "") + "),")
        args = [use[0].lower() + use[1:] + ":" + cs_operation(table["ops"][use])
                for use in ("Get", "Create", "Update", "Delete", "GetAll", "ReplaceAll") if table["ops"][use]]
        if table["extra"]:
            args.append("replaceExtraFields:new[] { " + ",".join(cs_string(x) for x in table["extra"]) + " }")
        if table["item_extra"]:
            args.append("replaceItemExtraFields:new[] { " + ",".join(cs_string(x) for x in table["item_extra"]) + " }")
        if table["place"]:
            args.append("placeColumn:" + cs_string(table["place"]))
        if table["not_served"]:
            args.append("notServed:new Dictionary<string,string> {\r\n" + "".join(
                "\t\t\t\t\t\t[" + cs_string(column) + "]=" + cs_string(reason) + ",\r\n" for column, reason in table["not_served"].items())
                + "\t\t\t\t\t}")
        w("\t\t\t\t}" + "".join(",\r\n\t\t\t\t\t" + x for x in args) + "),")
    w("\t\t\t};")
    w("\t\t}")
    w("\t}")
    w("}")
    return "\r\n".join(lines) + "\r\n"


def render(pin, generator, ops):
    lines = []
    w = lines.append
    write_head(w, pin, "operations.txt")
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
        w("\t\tpublic static readonly ApiOperation " + pascal(op["id"]) + "=" + cs_operation(op) + ";")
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
    parser.add_argument("--check", action="store_true", help="compare with the committed files instead of writing them")
    args = parser.parse_args()
    pin = read_pin()
    wanted = read_operations()
    bundle = load_bundle(pin, args.spec)
    generator = Generator(bundle)
    ops = generator.operations(wanted)
    generator.add_class("Problem", {"$ref": "#/components/schemas/Problem"})
    # API-SESSION-END (section 3.14): refreshAuthSession's 401 is a Problem with the ended session's EndedReason.
    generator.add_class("AuthRefreshRefused", {"$ref": "#/components/schemas/AuthRefreshRefused"})
    row_tables = RowTables(generator, read_rows())
    is_different = False
    for path, text in ((OUT, render(pin, generator, ops)), (OUT_ROWS, render_rows(pin, row_tables))):
        data = text.encode("utf-8")
        name = os.path.relpath(path, ROOT)
        if args.check:
            data_committed = b""
            if os.path.exists(path):
                with open(path, "rb") as f:
                    data_committed = f.read()
            if data_committed != data:
                is_different = True
            print(name + (" differs from what the pinned specification generates." if data_committed != data else " is up to date."))
            continue
        os.makedirs(os.path.dirname(path), exist_ok=True)
        with open(path, "wb") as f:
            f.write(data)
        print("Wrote " + name + ".")
    if not args.check:
        print(str(len(ops)) + " operations, " + str(len(generator.order)) + " types, " + str(len(row_tables.tables)) + " tables' rows.")
    return 1 if is_different else 0


if __name__ == "__main__":
    sys.exit(main())

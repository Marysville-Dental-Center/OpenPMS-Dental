"""API-0 (docs/specs/openpms-api-mode.md, sections 3.2 and 3.11): the generated types of the OpenPMS API client.

Reads the specification's bundle (dist/openapi.yaml) at the commit pinned in spec-pin.txt, and writes
OpenPmsDentalBusiness/Api/Generated/ApiModels.g.cs: a C# 8 class per schema the operations of operations.txt reach (request bodies,
success answers, the Problem schema), with [JsonPropertyName] and [JsonRequired], and the table of those operations (ApiOperations).
No table of a settings schema's fields is generated: the settings windows are drawn from the API's settings catalog when they open
(API-SET-1, docs/specs/api-practice-settings.md, section 3). Enums stay strings (the specification adds values within v1).
No description of the specification is copied: names, types and the pin.

API-ROWS (docs/specs/api-rows.md, section 2): from the table classes named in rows.txt it also writes Generated/ApiRowTables.g.cs, the description
of each table's rows (operations, columns and their kinds) that the one adapter for plain tables (Api/Rows/ApiRows.cs) maps them by, and
API-READS (docs/specs/api-reads.md, section 3.2) Generated/ApiRowFilters.g.cs: for each table with a list a class with the filters that the
specification declares for it, which Api/Rows/ApiRowReads.cs sends. A filter that is added to the specification is there with the next run, once
the specification says what it compares (RowTables.comparison).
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
LISTS = os.path.join(HERE, "lists.txt")
SAVED = os.path.join(HERE, "saved.txt")
OUT_LISTS = os.path.join(ROOT, "OpenPmsDentalBusiness", "Api", "Generated", "ApiReferenceLists.g.cs")
OUT_FILTERS = os.path.join(ROOT, "OpenPmsDentalBusiness", "Api", "Generated", "ApiRowFilters.g.cs")
TABLE_TYPES = os.path.join(ROOT, "OpenPmsDentalBusiness", "TableTypes")
MAX_BYTES = 64 * 1024 * 1024
RX_NAME = re.compile(r"^[A-Za-z][A-Za-z0-9_]*$")
RX_SHA = re.compile(r"^[0-9a-f]{40}$")
RX_HEX64 = re.compile(r"^[0-9a-f]{64}$")
PAGING = ("Limit", "Offset")
# What a filter compares (the specification's docs/style.md, x-filter), in the words of the class's member.
COMPARISONS = {"Equals": "is this value", "In": "is one of these values", "From": "is this value or a later one", "To": "is this value or an earlier one (a day counts whole)",
               "Before": "is earlier than this value", "After": "is later than this value", "StartsWith": "begins with this text", "Contains": "has this text in it",
               "IsSet": "is set (true) or not (false)", "IsNotSet": "is not set (true) or is (false)"}

# What can make a screen's answer out of date beside events (x-changed-by, Also), and what of an event says whether it concerns the screen (By).
# What is not among them concerns the screen always, and a test of the program then fails (ApiChangedByMember.Unknown).
CHANGED_ALSO = ("Date", "Clock", "Rights", "NewRows", "Preferences")
CHANGED_BY = ("All", "PatNum", "Day", "ClinicNum", "TaskListNum", "UserNum", "Key", "EmailAddressNum")
# The type of an event, or a family of them (patient.*): ApiEventParser.IsPattern.
RX_EVENT = re.compile(r"^[a-z0-9_]+(\.[a-z0-9_]+)*(\.\*)?$")

# A row of getReferenceData whose schema has not the name of the program's class, with its table and key (none: no key is answered).
LIST_CLASSES = {"ReferenceProgramSetting": ("ForkSetting", "forksetting"), "ReferenceUpdateHistory": ("UpdateHistory", "updatehistory"), "GroupPermission": ("GroupPermission", "grouppermission")}
# Columns whose text is the name of an enum's member in the class, with the enum. The API answers what is stored, also a name that this version does not know: the first member then, as from the database.
ENUM_TEXTS = {"ClinicPref.PrefName": "PrefName"}
# What the transport never sends a second time by itself, although it takes an Idempotency-Key: each asks somebody outside the practice, and its specification says that the same request sent
# again is not answered from what is kept (a query that a state keeps on record, a new design at the vendor, another sign-in), or that it is sent once.
NEVER_REPEATED = ("requestPdmpReport", "openPdmpReport", "openPostcardDesign", "testPostcardAccount", "openErxPage", "registerErxClinic", "testErxClinic", "checkPostalAddress", "testPostalAddressCheck",
                  "callPhoneNumber")
# The numbers of an enum that is Windows' own (System.Windows.Forms.HorizontalAlignment), which the specification names only.
ENUM_NUMBERS = {"SheetFieldDef.TextAlign": {"Left": 0, "Center": 2, "Right": 1}}

# The C# name of a schema whose own name is a table class of the program that most files use beside OpenPmsDentalBusiness.Api: the same
# name there would make every such use ambiguous (SP-STMT: mergePatients answers with the Patient schema; PAYPLAN-PROJ:
# listProjectedPayPlanCharges answers with PayPlanCharge; NAMES: RecordReference, the program's own in OpenPmsDentalBusiness).
CLASS_NAMES = {"Patient": "ApiPatient", "PayPlanCharge": "ApiPayPlanCharge", "RecordReference": "ApiRecordReference", "AuditLine": "ApiAuditLine", "EhrLab": "ApiEhrLab",
               # API-READS: tables inside the answer of a whole screen.
                "Account": "ApiAccount", "DocumentAdjust": "ApiDocumentAdjust", "Equipment": "ApiEquipment", "InsBlueBookLog": "ApiInsBlueBookLog", "MountItemGuide": "ApiMountItemGuide",
                "Supplier": "ApiSupplier", "SupplyLot": "ApiSupplyLot", "Clearinghouse": "ApiClearinghouse",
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
                "InsPending": "ApiInsPending", "ProcButtonQuick": "ApiProcButtonQuick",
                "SubstitutionLink": "ApiSubstitutionLink", "TaskHist": "ApiTaskHist",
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
                "Allergy": "ApiAllergy", "AllergyDef": "ApiAllergyDef", "Disease": "ApiDisease", "FamilyHealth": "ApiFamilyHealth", "Cvx": "ApiCvx", "DiseaseDef": "ApiDiseaseDef",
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
                "TimeAdjust": "ApiTimeAdjust", "TimeCardRule": "ApiTimeCardRule", "MedLabFacility": "ApiMedLabFacility", "Transaction": "ApiTransaction", "TransactionInvoice": "ApiTransactionInvoice",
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


def parse_rows(text, source="rows.txt"):
    """rows.txt: a table class name a line, and below it "Class.Column reason" for a column of the class the API does not serve, and "Class+Field what
    it is" for a field that its create or update takes beside the columns; "Class?Filter reason" for a filter that is made although no index serves it or
    the specification describes it in words only; "Class!save why" for a table that is only read: none of its saves is described; "Class=Column why" for a
    column of the table that the API gives in its own words (x-computed): it is read, and no save sends it. Returns the classes in
    order, each with its {column: reason}, {"+field": what}, {"?filter": reason}, {"=column": why} and {"!save": why}."""
    rows = {}
    for number, line in enumerate(text.splitlines(), 1):
        line = line.split("#", 1)[0].strip()
        if not line:
            continue
        m = re.match(r"^([A-Za-z]\w*)(?:([.+?=]|!(?=save\s))([A-Za-z]\w*)\s+(\S.*))?$", line)
        if not m:
            sys.exit(source + ", line " + str(number) + ": neither a table class nor \"Class.Column reason\" nor \"Class+Field what\" nor \"Class?Filter reason\" nor \"Class=Column why\" nor \"Class!save why\": " + line)
        name, sign, column, reason = m.groups()
        column = sign + column if sign in ("+", "?", "!", "=") else column
        if column is None:
            if name in rows:
                sys.exit(source + " names a table twice: " + name)
            rows[name] = {}
            continue
        if name not in rows:
            sys.exit(source + ", line " + str(number) + ": " + name + " is not named above its column " + column + ".")
        if column in rows[name]:
            sys.exit(source + " names a column twice: " + name + "." + column)
        rows[name][column] = reason
    return rows


def read_rows():
    with open(ROWS, encoding="utf-8") as f:
        return parse_rows(f.read())


def parse_saved(text):
    """saved.txt: "Class.Column Create,Update" for each column of a table that the program saves with a whole window while the specification has no plain save for it (any more): which columns the window's save
    sends for a new row and for one that is changed, and compares with what somebody else changed. "Class.Column None" for one that no save sends. Returns {class: {column: [uses]}}."""
    saved = {}
    for number, line in enumerate(text.splitlines(), 1):
        line = line.split("#", 1)[0].strip()
        if not line:
            continue
        m = re.match(r"^([A-Za-z]\w*)\.([A-Za-z]\w*)\s+(None|Create|Update|Create,Update)$", line)
        if not m:
            sys.exit("saved.txt, line " + str(number) + ": not \"Class.Column\" with None, Create, Update or Create,Update: " + line)
        columns = saved.setdefault(m.group(1), {})
        if m.group(2) in columns:
            sys.exit("saved.txt names a column twice: " + m.group(1) + "." + m.group(2))
        columns[m.group(2)] = [] if m.group(3) == "None" else m.group(3).split(",")
    return saved


def read_saved():
    with open(SAVED, encoding="utf-8") as f:
        return parse_saved(f.read())


def lost_saves(text_before, tables, saved):
    """["Class.Column Use"] of what the client had that is written over, and this one has not: the saves of whole windows take their columns from these descriptions, so without it a window would send less and write
    over somebody else's change, and nothing would say so (2026-12-29: 21 tables, when their plain saves left the specification)."""
    now = {table["name"]: {column[0]: column[4] for column in table["columns"]} for table in tables}
    lost, name = [], None
    for line in text_before.splitlines():
        m = re.search(r"new ApiRowTable\(typeof\(global::OpenPmsDentalBusiness\.(\w+)\)", line)
        if m:
            name = m.group(1)
            continue
        m = re.search(r'new ApiRowColumn\("(\w+)",[^,]+,((?:ApiRowUse\.\w+\|?)+)', line)
        if not m or name not in now:
            continue
        for use in re.findall(r"ApiRowUse\.(\w+)", m.group(2)):
            if use != "None" and use not in now[name].get(m.group(1), []) and m.group(1) not in saved.get(name, {}):
                lost.append(name + "." + m.group(1) + " " + use)
    return lost


def read_lists():
    with open(LISTS, encoding="utf-8") as f:
        return parse_lists(f.read())


def parse_lists(text):
    """lists.txt: the columns as in rows.txt, and "-List reason" for a list that the program does not take. Returns (the classes, {list: reason})."""
    not_taken = dict(re.findall(r"^-([A-Za-z]\w*)[ \t]+(\S.*)$", text, re.M))
    return parse_rows(re.sub(r"^-[A-Za-z]\w*[ \t]+\S.*$", "", text, flags=re.M), "lists.txt"), not_taken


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


# The specification's words for a member that came later than its schema.
LEFT_OUT_BEFORE = re.compile(r"Left\s+out\s+by\s+a\s+server\s+from\s+before\s+it\b|An\s+earlier\s+version\s+leaves\s+it\s+out\b")
# Operations whose body came later, and is optional: server 1.0.0 takes none (ApiOperation.IsBodyOptional; ShownRecords sends it where AsReadCompared is served).
LATER_BODY = {"breakPatientClones", "disbandSuperFamily"}
# Operations that take an If-Match only since a later server, and without which they work as before: never demanded; ShownRecords sends it where AsReadCompared is served.
LATER_IF_MATCH = {"deleteMedLabReport", "deleteRecallTypeRecalls", "dropDiscountPlanSub", "saveProcedureInsuranceHistory"}
# Which success answer the program asks for, where an operation has two of different types: 200 is a preview (PreviewOnly), which a caller reads as a JsonObject.
ANSWERS = {"runFinanceCharges": "202", "runLateCharges": "202", "runFamilyBalancer": "202"}


class Generator:
    def __init__(self, bundle):
        self.bundle = bundle
        self.schemas = bundle["components"].get("schemas", {})
        self.classes = {}  # name -> list of (json name, C# type, required, attributes)
        self.order = []
        self.screens = None  # the reads that a save can answer with, once they were asked for
        self.nullable_fields = {}  # API-1: request type -> the JSON names whose schema allows null (ApiNullableFields)

    def is_marked(self, schema, mark):
        """Whether a member has this x- word, itself (beside its $ref too) or in the schema that it names."""
        return bool(schema.get(mark) or self.resolve(schema).get(mark))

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
            # What an older server does not send is not required of an answer: the program works with the server from before it too.
            is_required = json_name in required and not LEFT_OUT_BEFORE.search(str(props[json_name].get("description") or ""))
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
            "idempotency": "Idempotency-Key" in headers, "signers": len(headers & {"Openpms-Signer", "Openpms-Signer2"}), "ifmatch": "If-Match" in headers and op["operationId"] not in LATER_IF_MATCH, "token": any("bearerToken" in s for s in security),
            "permission": ",".join(str(x) for x in (op.get("x-permission") or [])), "request": None, "response": None,
            "reads": self.reads_only(method, op, headers), "asof": (method == "get" or op.get("x-reads-only") is True) and ("x-changed-by" in op or "x-lists" in op),
            "secret": any(self.holds_secret(x) for status, x in (op.get("responses") or {}).items() if str(status).startswith("2")),
            "once": op["operationId"] in NEVER_REPEATED,
            "screens": [str(x) for x in op.get("x-screens") or []], "changed": self.changed_by(op), "personal": self.personal(op, params),
        }

    def personal(self, op, params):
        """x-personal: what may stand in no header (ApiOperation.Personal). Of a read by POST the specification marks it for the saves that can answer with that read (x-screens);
        of one that no save names, none marked says nothing: None, as for a GET without a mark."""
        if not op.get("x-reads-only"):
            return [x["name"] for x in params if self.is_personal(x) or self.is_personal(x.get("schema", {}))] or None
        body = self.json_body(self.resolve(op.get("requestBody", {})))
        marked = sorted(x for x, schema in self.flatten(body)[0].items() if self.is_personal(schema)) if body else []
        if self.screens is None:
            self.screens = {str(x) for item in self.bundle.get("paths", {}).values() for y in item.values() if isinstance(y, dict) for x in y.get("x-screens") or []}
        return marked if marked or op["operationId"] in self.screens else None

    def is_personal(self, node):
        return node.get("x-personal") is True or "$ref" in node and self.resolve(node).get("x-personal") is True

    def holds_secret(self, node, seen=None):
        """Whether an answer has a member with x-secret, in a schema that it refers to as well."""
        seen = set() if seen is None else seen
        if isinstance(node, list):
            return any(self.holds_secret(x, seen) for x in node)
        if not isinstance(node, dict):
            return False
        if "$ref" in node:
            if node["$ref"] in seen:
                return False
            seen.add(node["$ref"])
            return self.holds_secret(self.resolve(node), seen)
        return node.get("x-secret") is True or any(self.holds_secret(x, seen) for x in node.values())

    def reads_only(self, method, op, headers):
        """x-reads-only: a POST that only reads, since what it is asked is personal and stands in no address."""
        if not op.get("x-reads-only"):
            return False
        if method.upper() != "POST" or headers & {"Idempotency-Key", "If-Match", "Openpms-Signer"}:
            sys.exit(op["operationId"] + ": x-reads-only is for a POST that takes nothing of a save.")
        return True

    def changed_by(self, op):
        """What makes the operation's answer out of date (the specification's docs/style.md, x-changed-by): (events as (By, types, When, With, parts of the answer in When), flags, preferences), or
        None when it says nothing. A word that this program does not know is written as unknown and warned of: the screen then counts as concerned, and the program's test fails, so that
        no screen stays old without a word. What cannot be written at all stops."""
        declared = op.get("x-changed-by")
        if declared is None:
            return None
        where = op["operationId"] + ": x-changed-by"
        if not isinstance(declared, dict):
            sys.exit(where + " has a form that the generator does not know.")
        unknown = [str(x) for x in declared if x not in ("Events", "Also", "Preferences")]
        parameters = {x["name"]: x for x in map(self.resolve, op.get("parameters", []) or []) if x.get("in") == "query"}
        # Where the server chooses the parts of the answer, When can name one that its member Parts names.
        items = self.resolve(((self.resolve(self.answer_schema(op) or {}).get("properties") or {}).get("Parts") or {})).get("items") or {}
        parts = self.resolve(items).get("enum") or []
        events = []
        for item in declared.get("Events") or []:
            if not isinstance(item, dict) or not isinstance(item.get("Types"), list) or not item["Types"] or [x for x in item["Types"] if not RX_EVENT.match(str(x))]:
                sys.exit(where + " has an event that the generator does not know: " + str(item)[:200])
            by, when, asks = item.get("By"), item.get("When", []), item.get("With")
            if (by not in CHANGED_BY or set(item) - {"Types", "By", "When", "With"} or not isinstance(when, list) or ("When" in item and not when)
                    or [x for x in when if x not in parameters and x not in (declared.get("Preferences") or []) and x not in parts]
                    or ("With" in item and self.resolve(parameters.get(asks, {}).get("schema", {})).get("type") != "array")):
                warn(where + " has an event that the generator does not know: " + str(item)[:200])
                by, when, asks = "Unknown", [], None
            of_answer = [x for x in when if x not in parameters and x not in (declared.get("Preferences") or [])]
            events.append((by, [str(x) for x in item["Types"]], [x for x in when if x not in of_answer], asks, of_answer))
        also = [str(x) for x in declared.get("Also") or []]
        preferences = [str(x) for x in declared.get("Preferences") or []]
        unknown += [x for x in also if x not in CHANGED_ALSO]
        if not (events or also or unknown) or bool(preferences) != ("Preferences" in also):
            sys.exit(where + " names no event, or preferences without saying so.")
        flags = [{"NewRows": "isNewRows"}.get(x, "isBy" + x) for x in also if x in CHANGED_ALSO and x != "Preferences"]
        if [x for x in events if x[0] == "UserNum"] and "UserNums" not in self.flatten(self.answer_schema(op) or {})[0]:
            flags.append("isUserOfCaller")
        if unknown:
            warn(where + " has " + ", ".join(unknown) + ", which the generator does not know.")
            flags.append("isUnknown")
        return events, flags, preferences

    def answer_schema(self, op):
        """The JSON schema of the operation's first success answer that has one, or None. A save that answers 204, and with a screen alone when the call asks for one
        (Openpms-Screen), has none: its callers wait for no body, and the transport refuses another type."""
        for status in sorted(op.get("responses", {})):
            if str(status).startswith("2") and str(status) == ANSWERS.get(op.get("operationId"), str(status)):
                schema = self.json_body(self.resolve(op["responses"][status]))
                if schema is not None and not ("204" in op["responses"] and set(schema.get("properties") or {}) == {"Screen"}):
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
                found[op_id] = dict(self.describe(path, item, method, op), request=request, response=response, later_body=op_id in LATER_BODY)
        missing = [x for x in wanted if x not in found]
        if missing:
            sys.exit("Not in the specification: " + ", ".join(missing))
        return [found[x] for x in wanted]


# The types that keep the name of a table class, from before the rule that a new one gets its own: their files tell the two apart by an alias.
SAME_NAMES = set("""Claim ClaimAttach ClaimCondCodeLog ClaimPayment ClaimProc ClaimSnapshot ClaimTracking ClaimValCodeLog Dunning Ebill EhrLabClinicalInfo EhrLabNote
EhrLabResultsCopyTo EhrLabSpecimenCondition EhrLabSpecimenRejectReason EmailAddress EmailAttach EmailAutograph EmailMessage EmailTemplate Etrans Etrans835 Etrans835Attach
EtransMessageText MaintField MaintItem MaintRecord MaintRecordValue MaintStep MedLab PayPlan Recall RecallTrigger RecallType Statement StatementProd""".split())


def check_names(names, table_classes):
    """A generated type with the name of a table class would hide the table's in every file of the API's namespace: a new one gets a name in CLASS_NAMES."""
    same = sorted((set(names) & set(table_classes)) - SAME_NAMES)
    if same:
        sys.exit("The program has a table class of the same name; give the type a name of its own in CLASS_NAMES: " + ", ".join(same) + ".")


def read_table_classes():
    return [name[:-3] for _, _, names in os.walk(TABLE_TYPES) for name in names if name.endswith(".cs")]


def read_enum_type(class_name, column):
    """The C# type of a table class's field, for a filter by its enum."""
    for folder, _, names in os.walk(TABLE_TYPES):
        if class_name + ".cs" in names:
            with open(os.path.join(folder, class_name + ".cs"), encoding="utf-8-sig") as f:
                found = re.findall(r"^\s*public\s+([A-Za-z_][\w.]*)\s+" + column + r"\s*[;=]", f.read(), re.M)
            if len(found) == 1:
                return found[0]
    sys.exit("The type of " + class_name + "." + column + " cannot be read from the class.")


class RowTables:
    """API-ROWS: the description of the rows of the tables of rows.txt, from the core schemas (x-table, x-key, x-color, x-money, x-references,
    x-enum-values) and the resource's operations."""

    def __init__(self, generator, rows, enum_type=read_enum_type, saved=None):
        self.generator = generator
        self.saved = saved or {}
        self.enum_type = enum_type
        self.schemas = generator.schemas
        self.paths = generator.bundle["paths"]
        self.enums = {}  # enum schema name -> [(member, value)], in the specification's order
        self.enum_columns = {}  # enum schema name -> the first (table class, column) that is one
        for name in self.saved:
            if name not in rows:
                sys.exit("saved.txt: " + name + " is no table of rows.txt.")
        self.tables = [self.table(name, not_served) for name, not_served in rows.items()]
        for table in self.tables:  # once all enums are known: a filter may be by an enum of another table
            table["filters"], table["private"], table["unsaid"], table["slow"] = self.filters(table)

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
        either = g.null_branch(schema)
        if either is not None and not g.is_object(either):  # "Null in an old row that holds no status": 0 in the program's row
            kind, enum_name, _ = self.kind(name, either, key, where)
            return kind, enum_name, True
        if where in ENUM_TEXTS and "enum" not in g.resolve(schema):
            schema = {"$ref": "#/components/schemas/" + ENUM_TEXTS[where]}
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
        if kind == "object" and enum_name == "Interval":
            return "Interval", "", nullable
        if kind == "string" and "enum" in node:
            if where in ENUM_NUMBERS and "x-enum-values" not in node:
                node = dict(node, **{"x-enum-values": {x: ENUM_NUMBERS[where].get(x) for x in node["enum"]}})
                enum_name = where.replace(".", "")
            return "Enum", self.enum(enum_name or where.replace(".", ""), node, where), nullable
        if kind == "string" and fmt is None:
            return "Text", "", nullable
        if kind == "string" and fmt in ("date", "date-time", "duration-hms"):
            return {"date": "Date", "date-time": "DateTime", "duration-hms": "Time"}[fmt], "", nullable
        if kind == "integer" and "x-color" in node:
            if node["x-color"] == "ARGB":
                return "Colour", "", nullable
        elif kind == "integer":
            # A key of another row is null when it points to none. One that can't be null is served and saved as 0 then, a whole number (PaySplit.FSplitNum).
            is_key = name == key or (nullable and ("x-references" in node or fmt == "int64"))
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
        not_served = {column: reason for column, reason in lines.items() if column[0] not in "+?!="}
        schema = self.schemas.get(name)
        # What the API computes and a list in memory has as a member of the class (Userod+IsFromCentralManager): no column of the row, and no save sends it.
        computed = [column[1:] for column in lines if column.startswith("+") and self.is_computed(schema, column[1:])]
        beside = [column[1:] for column in lines if column.startswith("+") and column[1:] not in computed]
        worded = [column[1:] for column in lines if column.startswith("=")]
        for column in worded:
            if not self.is_computed(schema, column):
                sys.exit("rows.txt: " + name + "=" + column + " is not computed by the API; take its line out.")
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
            if op is None or ("!save" in lines and method != "get"):
                ops[use] = None
                continue
            info = g.describe(path, item, method, op)
            info["request"] = "JsonObject" if op.get("requestBody") else None
            info["response"] = "JsonObject" if g.answer_schema(op) is not None else None
            ops[use] = info
            if use in ("Create", "Update"):
                fields[use] = g.flatten(g.json_body(g.resolve(op["requestBody"])))[0]
        op = coll.get("get")
        ops["List"] = None
        page = 0
        if op is not None:
            _, item_schema = self.items_of(g.answer_schema(op), name, "its list")
            if not self.is_schema(item_schema, name):
                sys.exit("rows.txt: " + name + ": an item of its list is not its row.")
            ops["List"] = dict(g.describe(collection, coll, "get", op), request=None, response="JsonObject")
            limits = [g.resolve(x["schema"]) for x in self.query_parameters(collection) if x["name"] == "Limit"]
            if len(limits) != 1 or not limits[0].get("maximum"):
                sys.exit("rows.txt: " + name + ": its list has no Limit with a maximum.")
            page = int(limits[0]["maximum"])
        saved = self.saved.get(name)
        if "!save" not in lines and saved is None and not any(ops[use] for use in ("Create", "Update", "Delete", "ReplaceAll")):
            sys.exit("rows.txt: " + name + ": the specification has no plain save for it. A window that saves it as a part of something needs its columns in saved.txt; else name it " + name + "!save.")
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
        kept_beside = [x for x, x_schema in props.items() if g.is_marked(x_schema, "x-beside")]
        for column, column_schema in props.items():
            if column in kept_beside:
                continue
            where = name + "." + column
            if not RX_NAME.match(column):
                sys.exit("rows.txt: " + where + " is not a column name.")
            if g.resolve(column_schema).get("x-computed") and column not in worded:
                continue  # the API's own, no column of the table
            kind, enum_name, nullable = self.kind(column, column_schema, key, where)
            uses = [u for u in ("Create", "Update", "Replace") if column in fields[u] and column != key and column not in worded]
            if saved is not None and column != key:
                uses = self.saved_uses(saved, column, uses, ops, where)
            columns.append((column, kind, enum_name, nullable, uses))
            if kind == "Enum":
                self.enum_columns.setdefault(enum_name, (name, column))
        for column in saved or {}:
            if column not in [x[0] for x in columns] or column == key:
                sys.exit("saved.txt: " + name + "." + column + " is no column that is served; take its line out.")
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
                "not_served": not_served, "computed": computed + worded, "page": page, "asked": {column[1:]: reason for column, reason in lines.items() if column.startswith("?")}}

    def saved_uses(self, saved, column, uses, ops, where):
        """The uses of a column of saved.txt. Where the specification still has the plain save, both must say the same."""
        if column not in saved:
            sys.exit("saved.txt: " + where + " has no line: say whether the window that saves this table sends it (None, Create, Update or Create,Update).")
        for use in ("Create", "Update"):
            if ops[use] and (use in uses) != (use in saved[column]):
                sys.exit("saved.txt: " + where + ": the specification's " + ops[use]["id"] + " says otherwise about " + use + ".")
        return [u for u in ("Create", "Update", "Replace") if u in saved[column] or u in uses]

    def is_computed(self, schema, field):
        props = self.generator.flatten(schema)[0] if schema else {}
        return field in props and self.generator.is_marked(props[field], "x-computed")

    def query_parameters(self, collection):
        item = self.paths[collection]
        found = [self.generator.resolve(x) for x in (item.get("parameters") or []) + (item["get"].get("parameters") or [])]
        return [x for x in found if x.get("in") == "query"]

    def comparison(self, table, parameter, where):
        """What a filter compares, by its x-filter: (column, comparison of COMPARISONS, whether it takes many of the table's own keys, whether an index
        serves it), or None when the specification says it in words only (Special) or not at all. Nothing is guessed from a name."""
        declared = parameter.get("x-filter", "Special")
        if declared == "Special":
            return None
        # What this program does not know yet stops it: a filter is never sent on a guess.
        unknown = [x for x in declared if x not in ("Column", "Compare", "Key")] if isinstance(declared, dict) else ["its form"]
        if unknown:
            sys.exit(where + ": x-filter has " + ", ".join(unknown) + ", which the generator does not know.")
        column, comparison, index = declared.get("Column"), declared.get("Compare"), declared.get("Key")
        if column not in [x[0] for x in table["columns"]] and column not in table["not_served"]:
            sys.exit(where + ": x-filter names " + str(column) + ", which is no column of the table.")
        if comparison not in COMPARISONS:
            sys.exit(where + ": x-filter compares by " + str(comparison) + ", which the generator does not know.")
        kind = self.plain(parameter.get("schema", {}), where)["type"]
        if (kind == "array") != (comparison == "In") or (comparison in ("IsSet", "IsNotSet") and kind != "boolean") \
                or (comparison in ("StartsWith", "Contains") and kind != "string") or not isinstance(index, str) or not index:
            sys.exit(where + ": x-filter does not fit the filter.")
        return column, comparison, comparison == "In" and column == table["key"], index != "none"

    def filters(self, table):
        """([(name, C# type, arguments of ApiRowQuery.Add after the name and the value, whether it is required, what it compares)], [names of the
        personal ones], [names of those whose comparison the specification says in words only], [names of those that no index serves]) of a table's list."""
        made, private, unsaid, slow = [], [], [], []
        asked = dict(table["asked"])
        if not table["ops"]["List"]:
            if asked:
                sys.exit("rows.txt: " + table["name"] + "?" + list(asked)[0] + ": the table has no list.")
            return made, private, unsaid, slow
        for parameter in self.query_parameters(table["collection"]):
            name = parameter["name"]
            if name in PAGING:
                continue
            where = "rows.txt: the filter " + name + " of " + table["name"]
            if not RX_NAME.match(name) or name in [x[0] for x in made]:
                sys.exit(where + " cannot be a C# member.")
            node = self.plain(parameter.get("schema", {}), where)
            if parameter.get("x-personal"):  # a server writes addresses into its logs; no index and no line of rows.txt brings it back
                if parameter.get("required"):
                    sys.exit(where + " is required and takes something personal: this list can't be read by GET.")
                private.append(name)
                continue
            compares = self.comparison(table, parameter, where)
            if (compares is None or not compares[3]) and name not in asked:
                if parameter.get("required"):
                    sys.exit(where + " is required, and " + ("the specification says in words only what it compares." if compares is None else "no index serves it.")
                             + " Read what it does, and name it: " + table["name"] + "?" + name + " reason.")
                (unsaid if compares is None else slow).append(name)
                continue
            if compares is not None and compares[3] and name in asked:
                sys.exit(where + " is made without its line; take it out.")
            compares = compares or (name, asked[name], False, False)
            asked.pop(name, None)
            args = []
            if node["type"] == "array":
                if parameter.get("explode") or parameter.get("style", "form") != "form":  # ApiRowQuery sends one value with commas
                    sys.exit(where + " takes its values in another form than one text with commas.")
                cs_type, args = self.filter_value(node["items"], where)
                cs_type = "IReadOnlyCollection<" + cs_type + ">"
                if "maxItems" in node:
                    args = args + ["maxItems:" + str(int(node["maxItems"]))]
            else:
                cs_type, args = self.filter_value(node, where)
            made.append((name, cs_type, args, bool(parameter.get("required")), compares))
        if asked:
            sys.exit("rows.txt: " + table["name"] + "?" + list(asked)[0] + " is no filter that can be made; take its line out.")
        return made, private, unsaid, slow

    def plain(self, schema, where):
        """The schema itself, with its one type and the enum's name (x-name)."""
        g = self.generator
        schema = g.null_branch(schema) or schema  # a filter that may be null is the same filter
        node = g.resolve(schema)
        name = g.ref_name(schema)
        parts = node.get("allOf")
        if isinstance(parts, list) and len(parts) == 1:
            name = g.ref_name(parts[0])
            node = dict(g.resolve(parts[0]), **{k: v for k, v in node.items() if k != "allOf"})
        types = node.get("type")
        types = [t for t in (types if isinstance(types, list) else [types]) if t != "null"]
        if len(types) != 1 or types[0] is None:
            sys.exit(where + " is of a kind the generator cannot tell (" + str(node)[:200] + ").")
        node = dict(node, type=types[0])
        return dict(node, **{"x-name": name}) if name else node

    def filter_value(self, schema, where):
        """(C# type, arguments) of one value of a filter."""
        node = self.plain(schema, where)
        kind, fmt = node["type"], node.get("format")
        if kind == "string" and "enum" in node:
            name = node.get("x-name")
            if name in self.enums and name in self.enum_columns:
                self.enum(name, node, where)
                cs_type = self.enum_type(*self.enum_columns[name])
                return "global::OpenPmsDentalBusiness." + cs_type, ["ApiRowTables._enum" + name]
            return "string", ["arrayNames:new[] { " + ",".join(cs_string(str(x)) for x in node["enum"]) + " }"]  # the program has no enum for it
        if kind == "string" and fmt is None:
            return "string", [arg + ":" + str(int(node[key])) for key, arg in (("minLength", "minLength"), ("maxLength", "maxLength")) if key in node]
        if kind == "string" and fmt == "date":
            return "DateTime", ["hasTime:false"]
        if kind == "string" and fmt == "date-time":
            return "DateTime", ["hasTime:true"]
        if kind == "integer":
            return "long", [arg + ":" + str(int(node[key])) for key, arg in (("minimum", "minimum"), ("maximum", "maximum")) if key in node]
        if kind == "boolean":
            return "bool", []
        sys.exit(where + " is of a kind the generator cannot tell (" + str(node)[:200] + ").")


class ReferenceLists:
    """API-READS, L1: the lists of getReferenceData (x-lists), each with the description of its rows."""
    KNOWN = ("Name", "Row", "Rows", "Order", "Without", "Fields", "WithoutRows", "OnlyRows", "PerUser", "Events")

    def __init__(self, row_tables, lines):
        self.row_tables = row_tables
        self.lists = []
        found = [op for item in row_tables.paths.values() for op in item.values() if isinstance(op, dict) and "x-lists" in op]
        if len(found) != 1:
            sys.exit("lists.txt: the specification has " + str(len(found)) + " operations with x-lists, not one.")
        names = row_tables.schemas.get("ReferenceListName", {}).get("enum")
        if [x.get("Name") for x in found[0]["x-lists"]] != names:
            sys.exit("lists.txt: the table of lists (x-lists) does not have the names of ReferenceListName.")
        lines, not_taken = dict(lines[0]), lines[1]
        self.count = len(names)
        for name in not_taken:
            if name not in names:
                sys.exit("lists.txt: the specification has no list " + name + "; take its line out.")
        for item in found[0]["x-lists"]:
            if item["Name"] not in not_taken:
                self.lists.append(self.describe(item, lines))
        if lines:
            sys.exit("lists.txt: " + list(lines)[0] + " is the row of no list, or of one that rows.txt describes; take its lines out.")

    def describe(self, item, lines):
        name, row = item["Name"], item.get("Row")
        where = "lists.txt: the list " + name
        unknown = [x for x in item if x not in self.KNOWN]
        if unknown:
            sys.exit(where + " has " + ", ".join(unknown) + ", which the generator does not know.")
        schema = self.row_tables.schemas.get(row)
        if schema is None or not item.get("Events") or ("Without" in item and "Fields" in item):
            sys.exit(where + " has no row or no events, or two ways to leave fields out.")
        class_name, table = LIST_CLASSES.get(row, (row, schema.get("x-table")))
        key = schema.get("x-key", "")
        if not table or not (key or row in LIST_CLASSES):
            sys.exit(where + ": " + row + " has no table or no key.")
        props = self.row_tables.generator.flatten(schema)[0]
        described = [x for x in self.row_tables.tables if x["name"] == class_name]
        not_served = dict(described[0]["not_served"], **{"+" + x: "" for x in described[0]["computed"]}) if described else dict(lines.pop(class_name, {}))
        computed = [x[1:] for x in not_served if x[0] == "+"]
        not_served = {x: y for x, y in not_served.items() if x[0] != "+"}
        left_out = item.get("Without") or [x for x in props if "Fields" in item and x not in item["Fields"]]
        for column in left_out + item.get("Fields", []) + [x.split(" ")[0] for x in item.get("Order", [])]:
            if column not in props:
                sys.exit(where + " names " + column + ", which its row does not have.")
        for column in not_served:
            if column in props or column[0] == "?":
                sys.exit(where + ": " + class_name + "." + column + " is served; take its line out.")
        columns = []
        # What the API computes or keeps beside the table is no column of the program's class: neither served nor left out. Those that lists.txt names are members of the class.
        no_columns = [x for x in props if any(self.row_tables.generator.is_marked(props[x], y) for y in ("x-beside", "x-computed"))]
        for member in computed:
            if member not in no_columns or member in left_out:
                sys.exit(where + ": " + class_name + "+" + member + " is not computed for a row of the list; take its line out.")
        no_columns = [x for x in no_columns if x not in computed]
        left_out = [x for x in left_out if x not in no_columns]
        for column, column_schema in props.items():
            if column in left_out or column in no_columns or (row == "GroupPermission" and column == "GroupPermKey"):
                continue
            kind, enum_name, nullable = self.row_tables.kind(column, column_schema, key, row + "." + column)
            is_null_unknown = column in computed and kind == "Enum"
            columns.append((column, kind, enum_name, nullable or is_null_unknown, is_null_unknown))
        return {"name": name, "class": class_name, "table": table, "key": key, "columns": columns, "not_served": not_served, "left_out": left_out,
                "order": item.get("Order", []), "events": item["Events"], "rows_left_out": item.get("WithoutRows", []), "only_rows": item.get("OnlyRows", []), "per_user": bool(item.get("PerUser"))}


def cs_string(s):
    return '"' + s.replace("\\", "\\\\").replace('"', '\\"') + '"'


def warn(text):
    print("WARNING: " + text, file=sys.stderr)


def cs_operation(op):
    return "new ApiOperation(" + ",".join([
        cs_string(op["id"]), cs_string(op["method"]), cs_string(op["path"]), cs_string(op["since"]),
        "needsToken:" + ("true" if op["token"] else "false"),
        "takesIdempotencyKey:" + ("true" if op["idempotency"] else "false"),
        "requiresIfMatch:" + ("true" if op["ifmatch"] else "false"),
        "permission:" + cs_string(op["permission"]),
        "typeRequest:" + ("typeof(" + op["request"] + ")" if op["request"] else "null"),
        "typeResponse:" + ("typeof(" + op["response"] + ")" if op["response"] else "null"),
    ] + (["signers:" + str(op["signers"])] if op["signers"] else [])
      + (["isReadsOnly:true"] if op["reads"] else []) + (["isAsOfAlways:true"] if op["asof"] else [])
      + (["isAnswerSecret:true"] if op["secret"] else []) + (["isNeverRepeated:true"] if op["once"] else []) + (["isBodyOptional:true"] if op.get("later_body") else [])
      + (["screens:new[] { " + ",".join(cs_string(x) for x in op["screens"]) + " }"] if op["screens"] else [])
      + (["changedBy:" + cs_changed_by(*op["changed"])] if op["changed"] else [])
      + (["personal:" + cs_strings(op["personal"])] if op["personal"] is not None else [])) + ")"


def cs_strings(items):
    return "new[] { " + ",".join(cs_string(x) for x in items) + " }" if items else "new string[0]"


def cs_changed_by(events, flags, preferences):
    """The program's own class (Api/ApiChangedBy.cs), whose constructor refuses a type that is no event's."""
    return "new ApiChangedBy(new ApiChangedByEvents[] { " + ",".join(
        "new ApiChangedByEvents(ApiChangedByMember." + by + "," + ",".join(cs_string(x) for x in types) + ")" + (" { " + ",".join(
            (["When=new[] { " + ",".join(cs_string(x) for x in when) + " }"] if when else []) + (["With=" + cs_string(asks)] if asks else [])
            + (["WhenParts=new[] { " + ",".join(cs_string(x) for x in of_answer) + " }"] if of_answer else [])) + " }" if when or asks or of_answer else "")
        for by, types, when, asks, of_answer in events) + " }" + "".join("," + x + ":true" for x in flags) + (
        ",preferences:new[] { " + ",".join(cs_string(x) for x in preferences) + " }" if preferences else "") + ")"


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
        w("\t\tinternal static readonly ApiRowEnum _enum" + name + "=new ApiRowEnum(" + cs_string(name) + ","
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
                for use in ("Get", "List", "Create", "Update", "Delete", "GetAll", "ReplaceAll") if table["ops"][use]]
        if table["ops"]["List"]:
            args.append("rowsOfPage:" + str(table["page"]))
        for name, _, filter_args, _, compares in table["filters"]:
            if compares[2]:  # many rows by their own keys (GetMany)
                args.append("keysFilter:" + cs_string(name))
                args += [x.replace("maxItems", "keysMaximum") for x in filter_args if x.startswith("maxItems:")]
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


def render_lists(pin, reference_lists):
    """Generated/ApiReferenceLists.g.cs (API-READS, L1)."""
    lines = []
    w = lines.append
    write_head(w, pin, "lists.txt")
    w("using System.Collections.Generic;")
    w("")
    w("namespace OpenPmsDentalBusiness.Api.Rows {")
    w("\t///<summary>The lists that getReferenceData answers, in its order.</summary>")
    w("\tpublic static partial class ApiReferenceLists {")
    w("\t\t///<summary>How many lists the specification has: a call that names none is answered with them all, also with those that this program does not take (lists.txt).</summary>")
    w("\t\tinternal const int CountOfSpecification=" + str(reference_lists.count) + ";")
    w("")
    w("\t\tprivate static ApiReferenceList[] MakeAll() {")
    w("\t\t\treturn new[] {")
    for item in reference_lists.lists:
        w("\t\t\t\tnew ApiReferenceList(" + cs_string(item["name"]) + ",new ApiRowTable(typeof(global::OpenPmsDentalBusiness." + item["class"] + "),"
          + cs_string(item["table"]) + ",\"/referencedata\"," + cs_string(item["key"]) + ",new[] {")
        for column, kind, enum_name, nullable, is_null_unknown in item["columns"]:
            w("\t\t\t\t\tnew ApiRowColumn(" + cs_string(column) + ",ApiRowKind." + kind + ",ApiRowUse.None"
              + (",isNullable:true" if nullable else "") + (",apiRowEnum:ApiRowTables._enum" + enum_name if enum_name else "") + (",isNullUnknown:true" if is_null_unknown else "") + "),")
        gone = dict(item["not_served"], **{x: "the list comes without it" for x in item["left_out"]})
        if gone:
            w("\t\t\t\t},notServed:new Dictionary<string,string> {")
            for column, reason in gone.items():
                w("\t\t\t\t\t[" + cs_string(column) + "]=" + cs_string(reason) + ",")
        args = ["new[] { " + ",".join(cs_string(x) for x in item["events"]) + " }"]
        for name, values in (("arrayOrder", item["order"]), ("arrayRowsLeftOut", item["rows_left_out"]), ("arrayOnlyRows", item["only_rows"])):
            if values:
                args.append(name + ":new[] { " + ",".join(cs_string(x) for x in values) + " }")
        if item["per_user"]:
            args.append("isPerUser:true")
        w("\t\t\t\t})," + ",".join(args) + "),")
    w("\t\t\t};")
    w("\t\t}")
    w("\t}")
    w("}")
    return "\r\n".join(lines) + "\r\n"


def render_filters(pin, row_tables):
    """Generated/ApiRowFilters.g.cs (API-READS)."""
    lines = []
    w = lines.append
    write_head(w, pin, "rows.txt")
    w("using System;")
    w("using System.Collections.Generic;")
    w("")
    w("namespace OpenPmsDentalBusiness.Api.Rows {")
    is_first = True
    for table in row_tables.tables:
        if not table["ops"]["List"]:
            continue
        if not is_first:
            w("")
        is_first = False
        w("\t///<summary>The filters of " + table["ops"]["List"]["id"] + "; one that is null is not asked for."
          + (" Not made, since an address holds nothing personal: " + ", ".join(table["private"]) + "." if table["private"] else "")
          + (" Not made, since the specification says in words only what they compare: " + ", ".join(table["unsaid"]) + "." if table["unsaid"] else "")
          + (" Not made, since no index serves them: " + ", ".join(table["slow"]) + "." if table["slow"] else "") + "</summary>")
        w("\tpublic sealed class " + table["name"] + "Filter:ApiRowFilter<global::OpenPmsDentalBusiness." + table["name"] + "> {")
        for name, cs_type, _, _, (column, comparison, _, _) in table["filters"]:
            if comparison != "Equals" or column != name:
                w("\t\t///<summary>" + (column + " " + COMPARISONS[comparison] if comparison in COMPARISONS else comparison) + ".</summary>")
            w("\t\tpublic " + cs_type + "? " + name + " { get; set; }")
        if table["filters"]:
            w("")
        w("\t\tpublic override void Fill(ApiRowQuery apiRowQuery) {")
        for name, _, args, required, _ in table["filters"]:
            w("\t\t\tapiRowQuery.Add(" + ",".join(["nameof(" + name + ")", name] + args) + (",isRequired:true" if required else "") + ");")
        w("\t\t}")
        w("\t}")
    w("}")
    return "\r\n".join(lines) + "\r\n"


UNKNOWN_AMOUNTS = "UnknownAmounts"
UNKNOWN_TEXTS = ("Value",)  # what an ERA says beside its amounts, a figure as text


def get_guarded(members):
    """The amounts of a type that names those nobody knows (UnknownAmounts). They are 0 in the answer, so reading one has to fail. Its whole numbers are places and keys."""
    if not any(json_name == UNKNOWN_AMOUNTS for json_name, _, _, _, _ in members):
        return set()
    return {cs_name for json_name, cs_name, cs_type, _, _ in members if cs_type == "decimal" or cs_type == "string" and json_name in UNKNOWN_TEXTS}


def write_guarded(w, json_name, cs_name, cs_type, is_required, optional):
    """One such amount: the JSON's own value for the serializer alone, the member that fails when it isn't known, and the one that is null then."""
    cs_type_member = cs_type + ("?" if optional else "")
    w("\t\t[JsonInclude]")
    if is_required:
        w("\t\t[JsonRequired]")
    w("\t\t[JsonPropertyName(" + cs_string(json_name) + ")]")
    w("\t\tinternal " + cs_type_member + " " + cs_name + "AsAnswered { get; set; }" + ('="";' if cs_type_member == "string" else ""))
    w("\t\t///<summary>Throws when UnknownAmounts names it.</summary>")
    w("\t\t[JsonIgnore]")
    w("\t\tpublic " + cs_type_member + " " + cs_name + " { get { return UnknownAmount.GetKnown(" + cs_name + "AsAnswered," + cs_string(json_name) + "," + UNKNOWN_AMOUNTS
      + "); } set { " + cs_name + "AsAnswered=value; } }")
    w("\t\t///<summary>Null when UnknownAmounts names it.</summary>")
    w("\t\t[JsonIgnore]")
    w("\t\tpublic " + cs_type + "? " + cs_name + "IfKnown { get { return UnknownAmount.IsKnown(" + cs_string(json_name) + "," + UNKNOWN_AMOUNTS + ") ? " + cs_name + "AsAnswered : (" + cs_type + "?)null; } }")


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
        guarded = get_guarded(generator.classes[name])
        w("\tpublic partial class " + name + " {")
        for json_name, cs_name, cs_type, is_required, nullable in generator.classes[name]:
            optional = nullable or not is_required
            if cs_name in guarded:
                write_guarded(w, json_name, cs_name, cs_type, is_required, optional)
                continue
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
    parser.add_argument("--allow-lost", action="store_true", help="write although a column is no longer saved: only when no window saves it")
    args = parser.parse_args()
    pin = read_pin()
    wanted = read_operations()
    bundle = load_bundle(pin, args.spec)
    generator = Generator(bundle)
    ops = generator.operations(wanted)
    generator.add_class("Problem", {"$ref": "#/components/schemas/Problem"})
    # API-SESSION-END (section 3.14): refreshAuthSession's 401 is a Problem with the ended session's EndedReason.
    generator.add_class("AuthRefreshRefused", {"$ref": "#/components/schemas/AuthRefreshRefused"})
    check_names(generator.order, read_table_classes())
    row_tables = RowTables(generator, read_rows(), saved=read_saved())
    if not args.check and not args.allow_lost and os.path.exists(OUT_ROWS):
        with open(OUT_ROWS, encoding="utf-8-sig") as f:
            lost = lost_saves(f.read(), row_tables.tables, row_tables.saved)
        if lost:
            sys.exit("Nothing was written. The saves of whole windows would no longer send, nor compare, " + str(len(lost)) + " columns: " + "; ".join(lost[:12]) + (" ..." if len(lost) > 12 else "")
                     + ". Give their tables lines in saved.txt; --allow-lost when nothing saves them any more.")
    reference_lists = ReferenceLists(row_tables, read_lists())  # before the tables are written: it adds enums
    is_different = False
    for path, text in ((OUT, render(pin, generator, ops)), (OUT_ROWS, render_rows(pin, row_tables)), (OUT_FILTERS, render_filters(pin, row_tables)),
                       (OUT_LISTS, render_lists(pin, reference_lists))):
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
        print(str(len(ops)) + " operations, " + str(len(generator.order)) + " types, " + str(len(row_tables.tables)) + " tables' rows, "
              + str(sum(len(x["filters"]) for x in row_tables.tables)) + " filters of their lists, "
              + str(len(reference_lists.lists)) + " lists in memory.")
        for table in row_tables.tables:
            if table["private"]:
                print("Not made, since an address holds nothing personal: " + table["name"] + "." + ", ".join(table["private"]))
        print("Not made, since the specification says in words only what they compare: " + str(sum(len(x["unsaid"]) for x in row_tables.tables))
              + "; since no index serves them: " + str(sum(len(x["slow"]) for x in row_tables.tables)) + ".")
    return 1 if is_different else 0


if __name__ == "__main__":
    sys.exit(main())

// READS-CLINICAL (docs/port-notes/READS-CLINICAL.md, sections 1 to 3): the window Medical with a scratch database and the stand-in of the API: it looks the same read from either, with and without the EHR features; one call
// fills it, and none is made for a check box, another size or a save that brings the window along; what is typed stays. Then the alerts of a prescription and the rules for clinical decisions. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Threading;
using System.Windows.Forms;
using BPROCTests;
using CodeBase;
using DataConnectionBase;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clinical;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;
using Crud=OpenPmsDentalBusiness.Crud;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class MedicalWindowTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.FlattenHierarchy;
		private const long PATNUM=901;
		private const string OTHER_STATUS="999000222";
		private static readonly string _dbName=ScratchDb.NewName();
		private static string? _skipReason;
		private static string _folderTemp="";

		#region The practice
		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			_skipReason=ScratchDb.GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			if(!B.Prefs.DictIsNull()) {
				B.Prefs.ClearCache();//the tests without a database may have filled it with a few values
			}
			_folderTemp=Directory.CreateTempSubdirectory("OpmsMedicalWindow").FullName;
			B.LocalWindowSizes.PathOverride=Path.Combine(_folderTemp,"WindowSizes.txt");//not this computer's own
			ScratchDb.Create(_dbName);
			string yesterday=DateTime.Today.AddDays(-1).ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
			string now=DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture);
			string Code(string oid,string code,string system,string description) => "INSERT INTO ehrcode (MeasureIds,ValueSetName,ValueSetOID,QDMCategory,CodeValue,Description,CodeSystem,CodeSystemOID) VALUES ('','Synthetic','"
				+oid+"','','"+code+"','"+description+"','"+system+"','')";
			foreach(string command in new[] {
				"INSERT INTO patient (PatNum,LName,FName,Guarantor,PatStatus,PriProv,Premed,MedUrgNote,SmokingSnoMed,Birthdate,Gender,AddrNote,FamFinUrgNote) VALUES ("+PATNUM+",'Sampleton','Ann',"+PATNUM+",0,1,1,'Urgent','"+OTHER_STATUS
					+"','1990-02-03',1,'','')",
				"INSERT INTO patientnote (PatNum,FamFinancial,Medical,Service,MedicalComp,Treatment) VALUES ("+PATNUM+",'','Medical one','Service one','Medical whole\r\nin two lines','')",
				"INSERT INTO medication (MedicationNum,MedName,GenericNum,Notes,RxCui) VALUES (911,'Samplolol',911,'Generic notes',777),(912,'Sample Brand',911,'',0),(913,'Samplicillin',913,'',0)",
				"INSERT INTO medicationpat (MedicationPatNum,PatNum,MedicationNum,PatNote,MedDescript,DateStart,DateStop,RxCui,ErxGuid) VALUES (901,"+PATNUM+",912,'Brand','','2026-01-02','0001-01-01',0,''),(902,"+PATNUM
					+",913,'Ended','','0001-01-01','"+yesterday+"',0,''),(903,"+PATNUM+",0,'By code','From a service','2026-02-03','0001-01-01',888,''),(904,"+PATNUM+",99999,'Gone','','0001-01-01','0001-01-01',0,'')",
				"INSERT INTO diseasedef (DiseaseDefNum,DiseaseName,ItemOrder,ICD9Code,SnomedCode,Icd10Code) VALUES (921,'Sample problem',901,'','',''),(922,'Sample old problem',902,'','','')",
				"INSERT INTO disease (DiseaseNum,PatNum,DiseaseDefNum,PatNote,ProbStatus) VALUES (901,"+PATNUM+",921,'Active one',0),(902,"+PATNUM+",922,'Resolved one',1),(903,"+PATNUM+",922,'Inactive one',2)",
				"INSERT INTO allergydef (AllergyDefNum,Description,SnomedType,MedicationNum,UniiCode) VALUES (931,'Sample pollen',0,0,''),(932,'Sample latex',0,0,'')",
				"INSERT INTO allergy (AllergyNum,AllergyDefNum,PatNum,Reaction,StatusIsActive,DateAdverseReaction) VALUES (901,931,"+PATNUM+",'Rash',1,'2026-01-05'),(902,932,"+PATNUM+",'Old',0,'0001-01-01'),(903,99999,"+PATNUM
					+",'No definition',1,'0001-01-01')",
				"INSERT INTO vitalsign (VitalsignNum,PatNum,Height,Weight,BpSystolic,BpDiastolic,DateTaken,Documentation,Pulse) VALUES (901,"+PATNUM+",64.5,150.3,120,80,'2026-02-01','First',70),(902,"+PATNUM+",0,0,0,0,'2026-01-01','Before',0)",
				"INSERT INTO familyhealth (FamilyHealthNum,PatNum,Relationship,DiseaseDefNum,PersonName) VALUES (901,"+PATNUM+",0,921,'Pat Sampleton')",
				"INSERT INTO snomed (SnomedCode,Description) VALUES ('"+OTHER_STATUS+"','Synthetic smoking status'),('266919005','Never smoked tobacco'),('999000401','Uses tobacco'),('999000402','Uses none')",
				"INSERT INTO loinc (LoincCode,NameLongCommon,NameShort) VALUES ('99901-1','Synthetic tobacco screening','Screening')",
				"INSERT INTO cpt (CptCode,Description) VALUES ('99906','Synthetic counseling')",
				"INSERT INTO rxnorm (RxCui,MmslCode,Description) VALUES ('888','','Samplenicotine 14 mg patch')",
				Code(B.CqmCatalog.OID_TOBACCO_SCREENING,"99901-1","LOINC","Synthetic screening"),Code(B.CqmCatalog.OID_TOBACCO_USER,"999000401","SNOMEDCT","User"),
				Code(B.CqmCatalog.OID_TOBACCO_NON_USER,"999000402","SNOMEDCT","Non-user"),Code(B.CqmCatalog.OID_TOBACCO_COUNSELING,"99906","CPT","Counseling"),
				Code(B.CqmCatalog.OID_TOBACCO_PHARMACOTHERAPY,"888","RXNORM","Nicotine patch"),
				"INSERT INTO ehrmeasureevent (EhrMeasureEventNum,DateTEvent,EventType,PatNum,MoreInfo,CodeValueEvent,CodeSystemEvent,CodeValueResult,CodeSystemResult) VALUES (901,'2026-01-03 10:00:00',"+(int)B.EhrMeasureEventType.TobaccoUseAssessed
					+","+PATNUM+",'Asked','99901-1','LOINC','999000401','SNOMEDCT'),(902,'2026-02-03 10:00:00',"+(int)B.EhrMeasureEventType.TobaccoUseAssessed+","+PATNUM+",'','','','"+OTHER_STATUS+"','SNOMEDCT'),(903,'"+now+"',"
					+(int)B.EhrMeasureEventType.CurrentMedsDocumented+","+PATNUM+",'','','','','')",
				"INSERT INTO intervention (InterventionNum,PatNum,ProvNum,CodeValue,CodeSystem,Note,DateEntry,CodeSet,IsPatDeclined) VALUES (901,"+PATNUM+",1,'99906','CPT','Advised','2026-01-04',"+(int)B.InterventionCodeSet.TobaccoCessation
					+",0),(902,"+PATNUM+",1,'888','RXNORM','Declined it','2026-01-05',"+(int)B.InterventionCodeSet.TobaccoCessation+",1),(903,"+PATNUM+",1,'unknown','SNOMEDCT','Not in the list','2026-01-06',"
					+(int)B.InterventionCodeSet.TobaccoCessation+",0)",
				"INSERT INTO procedurelog (ProcNum,PatNum,CodeNum,ProvNum,ProcStatus,ProcDate,DateTP,DateComplete,ToothNum,Surf) SELECT 901,"+PATNUM+",MIN(CodeNum),1,1,'2026-03-01','2026-03-01','0001-01-01','3','' FROM procedurecode",
				"INSERT INTO procedurelog (ProcNum,PatNum,CodeNum,ProvNum,ProcStatus,ProcDate,DateTP,DateComplete,ToothNum,Surf) SELECT 902,"+PATNUM+",MIN(CodeNum),1,2,'2026-02-01','2026-01-01','2026-02-01','4','' FROM procedurecode",
				"INSERT INTO procedurelog (ProcNum,PatNum,CodeNum,ProvNum,ProcStatus,ProcDate,DateTP,DateComplete,ToothNum,Surf) SELECT 903,"+PATNUM+",MIN(CodeNum),1,2,'2024-02-01','2024-01-01','2024-02-01','5','' FROM procedurecode",
				"INSERT INTO rxpat (RxNum,PatNum,RxDate,Drug,Sig,Disp,Refills,Notes,ProvNum,ProcNum,IsProcRequired,DaysOfSupply,PatientInstruction) VALUES (901,"+PATNUM+",'2026-03-04','Samplicillin','One a day','10','1','Note',1,902,1,5,'With food')",
				"INSERT INTO rxdef (RxDefNum,Drug,Sig,Disp,Refills,Notes,PatientInstruction) VALUES (941,'Sample drug','','','','','')",
				"INSERT INTO rxalert (RxAlertNum,RxDefNum,DiseaseDefNum,AllergyDefNum,MedicationNum,NotificationMsg,IsHighSignificance) VALUES (901,941,921,0,0,'',0),(902,941,922,0,0,'Not active',1),(903,941,0,931,0,'Own words',0),"
					+"(904,941,0,0,912,'',1),(905,941,0,0,913,'',1),(906,941,0,932,0,'',1)",
			}) {
				B.DataCore.NonQ(command);
			}
			B.Cache.Refresh(B.InvalidType.AllLocal);
			B.EhrCodes.UpdateList();
			B.EhrCodes.Listt.ForEach(x => x.IsInDb=true);//as with whole lists of codes
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			if(_skipReason==null) {
				ScratchDb.Drop(_dbName);
				B.LocalWindowSizes.PathOverride=null;
				Directory.Delete(_folderTemp,recursive:true);
			}
			B.EhrCodes.ClearList();
			B.Prefs.ClearCache();//the other tests of this assembly have no database
			B.Security.CurUser=null;
		}

		[TestInitialize]
		public void TestInitialize() {
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
		}
		#endregion The practice

		private sealed class Disposable:IDisposable {
			private readonly Action _action;

			public Disposable(Action action) {
				_action=action;
			}

			public void Dispose() => _action();
		}

		#region The stand-in
		[ThreadStatic]
		private static Exception? _exceptionOfWindow;

		///<summary>What a window throws while it draws an answer is the test's, not a message box.</summary>
		private static void CatchOfWindow() {
			_exceptionOfWindow=null;
			Application.ThreadException+=(sender,e) => _exceptionOfWindow??=e.Exception;//of this thread
		}

		///<summary>getMedicalHistory by the words of the specification, made while the program still reads the database.</summary>
		private sealed class MedicalPractice:ScreenPractice {
			public readonly JsonObject History;

			public MedicalPractice(PatientsKit patientsKit):base(patientsKit.Server) {
				History=MakeHistory();
				patientsKit.Lists.Serve(ApiOperations.SaveMedicalHistory,call => new JsonObject { ["MedsNotRecorded"]=false,["EhrMeasureEventNum"]=null,["PatientETag"]="\"p\"",["PatientNoteETag"]="\"n\"" });
				patientsKit.Lists.Serve(ApiOperations.GetPatient,call => new JsonObject { ["PatNum"]=PATNUM,["MedUrgNote"]=History["Patient"]!["MedUrgNote"]!.DeepClone(),
					["SmokingSnoMed"]=History["Patient"]!["SmokingSnoMed"]?.DeepClone() });
				patientsKit.Lists.Serve(ApiOperations.GetPatientNote,call => History["PatientNote"]!.DeepClone());
				patientsKit.Lists.Serve(ApiRowTables.Get<B.EhrMeasureEvent>().Create!,call => {
					Change();
					JsonObject jsonObject=ClinicalKit.ToJson(new B.EhrMeasureEvent { EhrMeasureEventNum=950,PatNum=PATNUM,DateTEvent=DateTime.Now,EventType=B.EhrMeasureEventType.TobaccoUseAssessed,CodeValueEvent="99901-1",
						CodeSystemEvent="LOINC",CodeValueResult="266919005",CodeSystemResult="SNOMEDCT",MoreInfo="" });
					JsonObject jsonObjectShown=jsonObject.DeepClone().AsObject();
					jsonObjectShown["EventDescription"]="Synthetic tobacco screening";
					jsonObjectShown["ResultDescription"]="Never smoked tobacco";
					History["Tobacco"]!["Assessments"]!.AsArray().Add(jsonObjectShown);
					return jsonObject;
				},call => "");
			}

			private static JsonArray ToRows<T>(IEnumerable<T> listRows,Action<T,JsonObject>? action=null) where T:B.TableBase {
				return ToArray(listRows.Select(x => {
					JsonObject jsonObject=ClinicalKit.ToJson(x);
					action?.Invoke(x,jsonObject);
					return jsonObject;
				}));
			}

			private static JsonArray ToCodes(params (string code,string system,string description)[] arrayCodes) {
				return ToArray(arrayCodes.Select(x => new JsonObject { ["CodeValue"]=x.code,["CodeSystem"]=x.system,["Description"]=x.description }));
			}

			private static JsonObject MakeHistory() {
				B.Patient patient=B.Patients.GetPat(PATNUM);
				List<B.MedicationPat> listMedicationPats=Crud.MedicationPatCrud.SelectMany("SELECT * FROM medicationpat ORDER BY MedicationPatNum");
				string? NameOf(string? code) => code switch { "999000401" => "Uses tobacco",OTHER_STATUS => "Synthetic smoking status",_ => null };
				return new JsonObject { ["PatNum"]=PATNUM,["Patient"]=new JsonObject { ["Premed"]=patient.Premed,["MedUrgNote"]=patient.MedUrgNote,["SmokingSnoMed"]=patient.SmokingSnoMed },
					["PatientNote"]=ClinicalKit.ToJson(B.PatientNotes.Refresh(PATNUM,PATNUM)),["Medications"]=ToRows(listMedicationPats),
					["Problems"]=ToRows(Crud.DiseaseCrud.SelectMany("SELECT * FROM disease ORDER BY DiseaseNum")),
					["Allergies"]=ToRows(Crud.AllergyCrud.SelectMany("SELECT * FROM allergy ORDER BY AllergyNum"),(x,y) => y["Description"]=x.AllergyDefNum switch { 931 => "Sample pollen",932 => "Sample latex",_ => null }),
					["Vitalsigns"]=ToRows(Crud.VitalsignCrud.SelectMany("SELECT * FROM vitalsign ORDER BY DateTaken,VitalsignNum")),
					["DocumentedToday"]=new JsonObject { ["EhrMeasureEventNum"]=903,["EhrNotPerformedNum"]=null },["ETags"]=new JsonArray(),["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(PATNUM) },
					["FamilyHealths"]=ToRows(Crud.FamilyHealthCrud.SelectMany("SELECT * FROM familyhealth")),
					["Tobacco"]=new JsonObject {
						["SmokingStatuses"]=ToArray(Enum.GetNames(typeof(B.SmokingSnoMed)).Select(x => x.Substring(1)).Append(OTHER_STATUS)
							.Select(x => new JsonObject { ["SnomedCode"]=x,["Description"]=x=="266919005" ? "Never smoked tobacco" : NameOf(x) })),
						["Assessments"]=ToRows(Crud.EhrMeasureEventCrud.SelectMany("SELECT * FROM ehrmeasureevent WHERE EhrMeasureEventNum IN (901,902) ORDER BY DateTEvent"),(x,y) => {
							y["EventDescription"]=x.CodeValueEvent=="99901-1" ? "Synthetic tobacco screening" : null;
							y["ResultDescription"]=NameOf(x.CodeValueResult);
						}),
						["Interventions"]=ToRows(Crud.InterventionCrud.SelectMany("SELECT * FROM intervention ORDER BY InterventionNum"),
							(x,y) => y["CodeDescription"]=x.CodeValue switch { "99906" => "Synthetic counseling","888" => "Samplenicotine 14 mg patch",_ => null }),
						["CessationMedications"]=ToArray(new[] { new JsonObject { ["MedicationPatNum"]=903,["CodeDescription"]="Samplenicotine 14 mg patch" } }),
						["AssessmentCodes"]=ToCodes(("99901-1","LOINC","Synthetic screening")),["UserCodes"]=ToCodes(("999000401","SNOMEDCT","User")),["NonUserCodes"]=ToCodes(("999000402","SNOMEDCT","Non-user")),
						["UsedStatusCodes"]=ToCodes((OTHER_STATUS,"SNOMEDCT","Synthetic smoking status"),("999000401","SNOMEDCT","User")),["CounselingCodes"]=ToCodes(("99906","CPT","Counseling")),
						["MedicationCodes"]=ToCodes(("888","RXNORM","Nicotine patch")),["UsedInterventionCodes"]=ToCodes(("99906","CPT","Counseling"),("888","RXNORM","Nicotine patch")),
					} };
			}

			protected override bool IsOfScreen(string path) => path.EndsWith("/MedicalHistory",StringComparison.Ordinal);

			protected override JsonObject? Make(string path,Dictionary<string,string> dictQuery,JsonObject? jsonObjectSaved) {
				if(path!="" && !path.EndsWith("/chartmodules/"+PATNUM+"/MedicalHistory",StringComparison.Ordinal)) {
					return null;
				}
				JsonObject jsonObject=History.DeepClone().AsObject();
				foreach((string part,string name) in new[] { ("FamilyHealth","FamilyHealths"),("Tobacco","Tobacco") }) {
					if(!dictQuery.GetValueOrDefault("Parts","").Split(',').Contains(part)) {
						jsonObject.Remove(name);
					}
				}
				return jsonObject;
			}
		}

		///<summary>What the user is shown of rules: nothing, as for one who has no row.</summary>
		private static void ServePermissions(PatientsKit patientsKit) {
			patientsKit.Lists.Serve(ApiRowTables.Get<B.CDSPermission>().List!,call => new JsonObject { ["Items"]=new JsonArray(),["Next"]=null });
		}

		private sealed class Rig:IDisposable {
			private readonly PatientsKit? _kit;
			private readonly ApiEventStream? _apiEventStream;
			public readonly MedicalPractice? Practice;
			public readonly FormMedical Window;

			public Rig(bool isApi,bool isEhr=true,bool isWaited=true,Action<MedicalPractice>? actionBefore=null) {
				ScratchDb.Connect(_dbName);
				CatchOfWindow();
				B.Prefs.UpdateBool(B.PrefName.ShowFeatureEhr,isEhr);
				B.Cache.Refresh(B.InvalidType.Prefs);
				B.Patient patient=B.Patients.GetPat(PATNUM);
				B.PatientNote patientNote=B.PatientNotes.Refresh(PATNUM,PATNUM);
				if(isApi) {
					_kit=new PatientsKit();
					Practice=new MedicalPractice(_kit);
					ServePermissions(_kit);
					ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Clinical;
					_apiEventStream=new ApiEventStream((x,y) => throw new InvalidOperationException(),TimeProvider.System,isPosition:true,_ => { });
					_apiEventStream.History.NotePosition(new ApiEventPosition("s1",Practice.Num,DateTimeOffset.Now),out _);
					ApiScreenSurroundings.FuncGetStreamOverride=_ => System.Threading.Tasks.Task.FromResult(_apiEventStream);
					PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.Local,true);
					patient=new B.Patient { PatNum=PATNUM,Guarantor=PATNUM,PriProv=1,LName="Sampleton",FName="Ann" };//the Chart's answer has nothing of the rest
					patientNote=new B.PatientNote { PatNum=PATNUM };
					ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Clinical;
					actionBefore?.Invoke(Practice);
					_=new MedicalHistoryData(new MedicalHistoryQuestion(PATNUM,isEhr:true),Practice.History);//what is wrong with it is said here
				}
				B.Security.CurUser=null;//the kit's is not in the database
				B.Cache.Refresh(B.InvalidType.Security);
				B.Security.CurUser=B.Userods.GetFirstOrDefault(x => !x.IsHidden);
				Window=new FormMedical(patientNote,patient) { FuncDictationHost=() => null,ShowInTaskbar=false,Opacity=0 };
				Window.Show();
				if(isWaited) {
					WaitUntil(() => Grid("gridMeds").ListGridRows.Count>0,"the medications");
				}
				Pump(50);
			}

			public GridOD Grid(string name) => WindowRig.Get<GridOD>(Window,name);

			public Control Find(string name) => (Control)typeof(FormMedical).GetField(name,FLAGS)!.GetValue(Window)!;

			private static IEnumerable<Control> GetAll(Control control) => control.Controls.Cast<Control>().SelectMany(x => new[] { x }.Concat(GetAll(x)));

			public static void WaitUntil(Func<bool> func,string what) {
				DateTime dateTimeEnd=DateTime.Now.AddSeconds(20);
				while(!func()) {
					if(_exceptionOfWindow!=null) {
						System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(_exceptionOfWindow);
					}
					Assert.IsTrue(DateTime.Now<dateTimeEnd,"Did not happen: "+what+". "+string.Join(" | ",Application.OpenForms.Cast<Form>().SelectMany(x => GetAll(x)).OfType<ScreenNoticePanel>().Select(x => x.Text)));
					Application.DoEvents();
					Thread.Sleep(5);
				}
			}

			public static void Pump(int ms) {
				DateTime dateTimeEnd=DateTime.Now.AddMilliseconds(ms);
				while(DateTime.Now<dateTimeEnd) {
					Application.DoEvents();
					Thread.Sleep(5);
				}
			}

			///<summary>Somebody else changed something of the patient, and the event of it comes.</summary>
			public void Happens() {
				Practice!.Change();
				ApiEvent apiEvent=new ApiEvent { EventNum=Practice.Num,Type="medicationpat.updated",PatNum=PATNUM };
				if(_apiEventStream!.History.Add(apiEvent,out _)) {
					(WindowRig.Get<CoveredWindowReads<MedicalHistoryQuestion,MedicalHistoryData>>(Window,"_windowReads").Saved as IApiEventFollower)?.Hear(new ApiEventNews(ApiEventNewsKind.Event,apiEvent,"s1"));
				}
			}

			public List<string> TakeCalls() {
				List<string> listCalls=_kit!.Server.GetRequests().Select(x => x.Method+" "+Uri.UnescapeDataString(x.PathAndQuery.Substring("/api/v1".Length))).ToList();
				_kit.Server.ClearRequests();
				return listCalls;
			}

			public JsonObject GetBody() => JsonNode.Parse(_kit!.Server.GetRequests().Last(x => x.Body!="").Body)!.AsObject();

			public string GetText() {
				List<string> listLines=WindowRig.Get<OpenPmsDental.UI.TabControl>(Window,"tabControlFormMedical").TabPages.Select(x => x.Name+" "+x.Enabled).ToList();
				foreach(FieldInfo fieldInfo in typeof(FormMedical).GetFields(FLAGS).OrderBy(x => x.Name)) {
					object? value=fieldInfo.GetValue(Window);
					string? text=value switch {
						GridOD gridOD => string.Join("\n",gridOD.ListGridRows.Select(x => string.Join(" | ",x.Cells.Select(y => y.Text)))),
						System.Windows.Forms.ComboBox comboBox => string.Join(", ",comboBox.Items.Cast<object>())+" selected "+comboBox.SelectedIndex,
						OpenPmsDental.UI.CheckBox checkBox => checkBox.Checked.ToString(),
						RadioButton radioButton => radioButton.Checked.ToString(),
						TextBoxBase textBoxBase => fieldInfo.Name.StartsWith("textDate",StringComparison.Ordinal) ? "" : textBoxBase.Text,
						_ => null,
					};
					if(text!=null) {
						listLines.Add(fieldInfo.Name+": "+text.Replace("\r",""));
					}
				}
				return string.Join("\n",listLines);
			}

			public void Dispose() {
				Window.Dispose();
				ApiScreenSurroundings.FuncGetStreamOverride=null;
				PracticeClock.FuncGetPracticeTimeOverride=null;
				ApiRouting.FuncIsReadRoutedOverride=null;
				_apiEventStream?.Dispose();
				_kit?.Dispose();
			}
		}
		#endregion The stand-in

		#region Medical
		[TestMethod]
		[Timeout(180000)]
		public void Medical_LooksTheSame_BothWays_WithEveryBox() {
			WindowRig.Run(() => {
				foreach(bool isEhr in new[] { true,false }) {
					List<string> listTexts=new List<string>();
					foreach(bool isApi in new[] { false,true }) {
						using Rig rig=new Rig(isApi,isEhr);
						string text=rig.GetText();
						foreach(string name in new[] { "checkDiscontinued","checkShowInactiveProblems","checkShowInactiveAllergies" }) {
							((OpenPmsDental.UI.CheckBox)rig.Find(name)).Checked=true;
							typeof(FormMedical).GetMethods(FLAGS).Single(x => x.Name.StartsWith(name+"_Check",StringComparison.Ordinal)).Invoke(rig.Window,new object?[] { null,EventArgs.Empty });
						}
						listTexts.Add(text+"\n\n"+rig.GetText());
					}
					Assert.AreEqual(listTexts[0],listTexts[1]);
					StringAssert.Contains(listTexts[1],"Sample Brand (Samplolol) | Generic notes | Brand | Active");
					StringAssert.Contains(listTexts[1],"MISSING ALLERGY | No definition | Active");
					StringAssert.Contains(listTexts[1],"Ended | Inactive");
					if(isEhr) {
						StringAssert.Contains(listTexts[1],"Synthetic tobacco screening | Uses tobacco | Asked");
						StringAssert.Contains(listTexts[1],"TobaccoCessation Medication | Samplenicotine 14 mg patch |  | By code");
						StringAssert.Contains(listTexts[1],"Synthetic smoking status selected 9");
						StringAssert.Contains(listTexts[1],"radioMedsDocumentedYes: True");
					}
				}
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void Opening_IsOneCall_ABoxAndAnotherSizeNone_AndNothingAsksTheDatabase() {
			WindowRig.Run(() => {
				using Rig rig=new Rig(isApi:true);
				Assert.AreEqual("GET /chartmodules/"+PATNUM+"/MedicalHistory?Parts=FamilyHealth,Tobacco",string.Join(", ",rig.TakeCalls().Where(x => !x.Contains("cdspermissions"))));
				List<string> listCommands=new List<string>();
				QueryMonitor queryMonitor=new QueryMonitor { IsMonitoring=true };
				queryMonitor.Fired+=e => listCommands.Add((e.Tag as DbQueryObj)?.Command??"");
				QueryMonitor.Monitor=queryMonitor;
				try {
					((OpenPmsDental.UI.CheckBox)rig.Find("checkDiscontinued")).Checked=true;
					WindowRig.Call(rig.Window,"checkDiscontinued_CheckChanged");
					WindowRig.Call(rig.Window,"FormMedical_ResizeEnd");
					Rig.Pump(200);
				}
				finally {
					QueryMonitor.Monitor=null;//this thread's own
				}
				Assert.AreEqual(4,rig.Grid("gridMeds").ListGridRows.Count);
				Assert.AreEqual("",string.Join("\n",listCommands));
				Assert.AreEqual("",string.Join(", ",rig.TakeCalls()));
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void ASmokingStatusChosen_IsOneSave_AndItsAnswerBringsTheAssessment() {
			WindowRig.Run(() => {
				using Rig rig=new Rig(isApi:true);
				rig.TakeCalls();
				((System.Windows.Forms.ComboBox)rig.Find("comboSmokeStatus")).SelectedIndex=(int)B.SmokingSnoMed._266919005+1;
				WindowRig.Call(rig.Window,"comboSmokeStatus_SelectionChangeCommitted");
				Rig.WaitUntil(() => rig.Grid("gridAssessments").ListGridRows.Count==3,"the assessment");
				Rig.Pump(300);
				Assert.AreEqual("POST /ehrmeasureevents",string.Join(", ",rig.TakeCalls()));
				Assert.AreEqual("Never smoked tobacco",rig.Grid("gridAssessments").ListGridRows[2].Cells[2].Text);
				Assert.AreEqual((int)B.SmokingSnoMed._266919005+1,((System.Windows.Forms.ComboBox)rig.Find("comboSmokeStatus")).SelectedIndex,"What was chosen and is not saved yet stays.");
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void ChangedElsewhere_ItShowsByItself_ButNeverOverWhatIsTyped_AndSaveAsksBeforeItReplacesIt() {
			List<string> listAsked=new List<string>();
			bool isYes=false;
			WindowRig.Run(() => {
				using Rig rig=new Rig(isApi:true);
				ChangedElsewhereL.FuncAskOverride=x => {
					listAsked.Add(x);
					return isYes;
				};
				using Disposable disposable=new Disposable(() => ChangedElsewhereL.FuncAskOverride=null);
				rig.Grid("gridMeds").SetSelected(1,true);
				rig.Find("textMedical").Text="Being typed";
				rig.Practice!.History["Medications"]!.AsArray().RemoveAt(0);
				rig.Practice.History["PatientNote"]!["Medical"]="Changed elsewhere";
				rig.Practice.History["PatientNote"]!["Service"]="Service two";
				rig.Practice.History["Patient"]!["SmokingSnoMed"]="";
				rig.Happens();
				Rig.WaitUntil(() => rig.Grid("gridMeds").ListGridRows.Count==2,"the medications");
				Assert.AreEqual("By code",rig.Grid("gridMeds").ListGridRows[rig.Grid("gridMeds").GetSelectedIndex()].Cells.Select(x => x.Text).Single(x => x=="By code"),"The row selected stays so.");
				Assert.AreEqual("Being typed",rig.Find("textMedical").Text);
				Assert.AreEqual("Service two",rig.Find("textService").Text);
				Assert.AreEqual(0,((System.Windows.Forms.ComboBox)rig.Find("comboSmokeStatus")).SelectedIndex);
				rig.TakeCalls();
				WindowRig.Call(rig.Window,"butSave_Click");
				StringAssert.Contains(listAsked.Single(),"Medical Summary: Changed elsewhere");
				Assert.IsFalse(rig.TakeCalls().Any(x => x.StartsWith("POST ",StringComparison.Ordinal)),"No: nothing is saved");
				Assert.AreEqual(DialogResult.None,rig.Window.DialogResult);
				Assert.AreEqual("Being typed",rig.Find("textMedical").Text);
				isYes=true;
				WindowRig.Call(rig.Window,"butSave_Click");
				Assert.AreEqual(2,listAsked.Count);
				ClinicalKit.AssertJson("{\"Medical\":\"Being typed\"}",rig.GetBody());
				Assert.AreEqual(DialogResult.OK,rig.Window.DialogResult);
			});
		}

		///<summary>The change that the question is about brings a new answer of its own, while the question is open.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void AnAnswerThatComesDuringTheQuestion_NeverTakesTheTypedNote() {
			WindowRig.Run(() => {
				using Rig rig=new Rig(isApi:true);
				int countAsked=0;
				bool isYes=false;
				ChangedElsewhereL.FuncAskOverride=x => {
					countAsked++;
					rig.Practice!.History["PatientNote"]!["Service"]="Service "+countAsked;
					rig.Happens();
					Rig.WaitUntil(() => rig.Find("textService").Text=="Service "+countAsked,"the answer during the question");
					return isYes;
				};
				using Disposable disposable=new Disposable(() => ChangedElsewhereL.FuncAskOverride=null);
				rig.Find("textMedical").Text="Being typed";
				rig.Find("textMedUrgNote").Text="Urgent, being typed";
				rig.Practice!.History["PatientNote"]!["Medical"]="Changed elsewhere";
				rig.Practice.History["Patient"]!["MedUrgNote"]="Urgent elsewhere";
				WindowRig.Call(rig.Window,"butSave_Click");
				Assert.AreEqual(1,countAsked);
				Assert.AreEqual(DialogResult.None,rig.Window.DialogResult);
				Assert.AreEqual("Being typed",rig.Find("textMedical").Text);
				Assert.AreEqual("Urgent, being typed",rig.Find("textMedUrgNote").Text);
				isYes=true;
				rig.TakeCalls();
				WindowRig.Call(rig.Window,"butSave_Click");
				Assert.AreEqual(2,countAsked,"a No is no Yes for the next time");
				ClinicalKit.AssertJson("{\"Medical\":\"Being typed\",\"MedUrgNote\":\"Urgent, being typed\"}",rig.GetBody());
				Assert.AreEqual(DialogResult.OK,rig.Window.DialogResult);
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void NoAnswer_NothingCanBeSaved_AndTheHistoryComesLater() {
			WindowRig.Run(() => {
				using Rig rig=new Rig(isApi:true,isWaited:false,actionBefore:x => x.IsDown=true);
				Rig.Pump(800);
				Assert.IsFalse(rig.Find("butSave").Enabled);
				WindowRig.Call(rig.Window,"FormMedical_ResizeEnd");
				Assert.AreEqual(0,rig.Grid("gridMeds").ListGridRows.Count);
				rig.Practice!.IsDown=false;
				Rig.WaitUntil(() => rig.Grid("gridMeds").ListGridRows.Count==3,"the medications");
				Rig.Pump(100);
				Assert.IsTrue(rig.Find("butSave").Enabled);
			});
		}

		[TestMethod]
		public void AnAnswerWithoutAPartThatWasAskedFor_IsRefused() {
			WindowRig.Run(() => {
				using Rig rig=new Rig(isApi:true);
				foreach(string name in new[] { "FamilyHealths","Tobacco","Allergies","PatientNote","DocumentedToday" }) {
					JsonObject jsonObject=rig.Practice!.History.DeepClone().AsObject();
					jsonObject.Remove(name);
					Assert.ThrowsExactly<ApiException>(() => new MedicalHistoryData(new MedicalHistoryQuestion(PATNUM,isEhr:true),jsonObject),name);
				}
			});
		}
		#endregion Medical

		#region One prescription
		private sealed class RxPractice:ScreenPractice {
			private readonly string _path;
			private readonly JsonObject _jsonObject;

			public RxPractice(PatientsKit patientsKit,string path,JsonObject jsonObject):base(patientsKit.Server) {
				_path=path;
				_jsonObject=jsonObject;
			}

			protected override bool IsOfScreen(string path) => path.EndsWith("EditData",StringComparison.Ordinal);

			protected override JsonObject? Make(string path,Dictionary<string,string> dictQuery,JsonObject? jsonObjectSaved) => path.EndsWith(_path,StringComparison.Ordinal) ? _jsonObject.DeepClone().AsObject() : null;
		}

		///<summary>By the words of the specification: those planned, those completed within a year before, and the one it names.</summary>
		private static JsonObject MakeRx(bool isNew) {
			JsonObject MakeProcedure(long procNum,bool isInProcess) {
				B.Procedure procedure=B.Procedures.GetOneProc(procNum,false);
				string? ToText(DateTime date) => date.Year<1880 ? null : date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
				return new JsonObject { ["ProcNum"]=procNum,["CodeNum"]=procedure.CodeNum,["ProcStatus"]=procedure.ProcStatus.ToString(),["DateTP"]=ToText(procedure.DateTP),["DateComplete"]=ToText(procedure.DateComplete),
					["ToothNum"]=procedure.ToothNum,["Surf"]=procedure.Surf,["IsInProcess"]=isInProcess };
			}
			return new JsonObject { ["PatNum"]=PATNUM,["RxPat"]=isNew ? null : ClinicalKit.ToJson(B.RxPats.GetRx(901)),["RowETag"]=isNew ? null : "\"r\"",["SheetNum"]=null,["PatientClinicNum"]=null,["PriProv"]=1,
				["Procedures"]=new JsonArray(MakeProcedure(902,isInProcess:false),MakeProcedure(901,isInProcess:false)),["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(PATNUM) } };
		}

		[TestMethod]
		[Timeout(180000)]
		public void APrescription_LooksTheSame_BothWays_StoredAndNew_ByOneCall() {
			WindowRig.Run(() => {
				ScratchDb.Connect(_dbName);
				CatchOfWindow();
				B.Cache.Refresh(B.InvalidType.AllLocal);
				B.Prefs.UpdateBool(B.PrefName.RxHasProc,true);
				B.Security.CurUser=B.Userods.GetFirstOrDefault(x => !x.IsHidden);
				foreach(bool isNew in new[] { false,true }) {
					List<string> listTexts=new List<string>();
					foreach(bool isApi in new[] { false,true }) {
						B.Userod userod=B.Security.CurUser;
						B.RxPat rxPat=isNew ? new B.RxPat { PatNum=PATNUM,RxDate=new DateTime(2026,3,5),Drug="Sample new" } : isApi ? new B.RxPat { RxNum=901,PatNum=PATNUM } : B.RxPats.GetRx(901);
						B.Patient patient=B.Patients.GetPat(PATNUM);
						PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.Local,true);
						JsonObject jsonObject=MakeRx(isNew);
						ApiRouting.FuncIsRoutedOverride=x => false;//the kit of the way before took its own away
						using PatientsKit? patientsKit=isApi ? new PatientsKit() : null;
						using ApiEventStream apiEventStream=new ApiEventStream((x,y) => throw new InvalidOperationException(),TimeProvider.System,isPosition:true,_ => { });
						try {
							if(patientsKit!=null) {
								_=new RxPatEditData(new RxPatEditQuestion(isNew ? 0 : 901,PATNUM),jsonObject);
								ServePermissions(patientsKit);
								RxPractice rxPractice=new RxPractice(patientsKit,isNew ? "/rxpats/NewEditData" : "/rxpats/901/EditData",jsonObject);
								ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Clinical;
								apiEventStream.History.NotePosition(new ApiEventPosition("s1",rxPractice.Num,DateTimeOffset.Now),out _);
								ApiScreenSurroundings.FuncGetStreamOverride=_ => System.Threading.Tasks.Task.FromResult(apiEventStream);
								ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Clinical;
								B.Security.CurUser=userod;
							}
							B.RxAllergies.FuncReadOverride=_ => new B.RxAllergies(new B.RxAllergy[0],isNoneEntered:true);//two reads of their own, in the background: looked at in BPROCTests
							using FormRxEdit formRxEdit=new FormRxEdit(patient,rxPat) { IsNew=isNew,ShowInTaskbar=false,Opacity=0 };
							formRxEdit.Show();
							Rig.WaitUntil(() => WindowRig.Get<Control>(formRxEdit,"textDrug").Text!="","the prescription");
							Rig.WaitUntil(() => WindowRig.Get<Control>(formRxEdit,"textAllergies").Text=="No known allergies","the allergies");
							Rig.Pump(50);
							listTexts.Add(string.Join("\n",typeof(FormRxEdit).GetFields(FLAGS).OrderBy(x => x.Name).Select(x => (x.Name,value: x.GetValue(formRxEdit))).Select(x => x.Name+": "+(x.value switch {
								System.Windows.Forms.ComboBox comboBox => string.Join(", ",comboBox.Items.Cast<object>())+" selected "+comboBox.SelectedIndex,
								OpenPmsDental.UI.ComboBox comboBox => comboBox.Items.Count+" selected "+comboBox.SelectedIndex+" "+comboBox.Items.GetTextShowingAt(comboBox.SelectedIndex),
								TextBoxBase textBoxBase => textBoxBase.Text,
								System.Windows.Forms.CheckBox checkBox => checkBox.Checked.ToString(),
								OpenPmsDental.UI.CheckBox checkBox => checkBox.Checked.ToString(),
								Control { Visible: true } => "shown",
								_ => "",
							}))));
							if(patientsKit!=null) {
								Assert.AreEqual(isNew ? "GET /rxpats/NewEditData?PatNum=901" : "GET /rxpats/901/EditData",string.Join(", ",patientsKit.Server.GetRequests().Select(x => x.Method+" "+x.PathAndQuery.Substring("/api/v1".Length))));
							}
						}
						finally {
							B.RxAllergies.FuncReadOverride=null;
							ApiScreenSurroundings.FuncGetStreamOverride=null;
							PracticeClock.FuncGetPracticeTimeOverride=null;
							ApiRouting.FuncIsReadRoutedOverride=null;
						}
						B.Security.CurUser=userod;
					}
					Assert.AreEqual(listTexts[0],listTexts[1]);
					StringAssert.Contains(listTexts[1],isNew ? "textDrug: Sample new" : "textDrug: Samplicillin");
				}
				B.Prefs.UpdateBool(B.PrefName.RxHasProc,false);
				ApiRouting.FuncIsRoutedOverride=null;
			});
		}

		///<summary>RX-ALLERGIES: with a server that asks, the window doesn't ask beside it: the words are the server's, a No saves and prints nothing, and a Yes goes with the save.</summary>
		[TestMethod]
		[Timeout(180000)]
		[DataRow("print",false)]
		[DataRow("save",false)]
		[DataRow("save",true)]
		public void APrescription_AgainstTheAllergies_IsAskedAboutByTheServer(string way,bool isYes) {
			const string QUESTION="Samplicillin: this patient is allergic to Samplicillin (the server's words). Prescribe it anyway?";
			List<string> listBodies=new List<string>();
			DialogResult dialogResult=DialogResult.None;
			List<string> listShown=WindowRig.Run(() => {
				ScratchDb.Connect(_dbName);
				CatchOfWindow();
				B.Cache.Refresh(B.InvalidType.AllLocal);
				B.Security.CurUser=B.Userods.GetFirstOrDefault(x => !x.IsHidden);
				B.Userod userod=B.Security.CurUser;
				B.Patient patient=B.Patients.GetPat(PATNUM);
				B.RxPat rxPat=B.RxPats.GetRx(901);
				rxPat.ProvNum=B.Providers.GetFirst(true).ProvNum;
				ApiRouting.FuncIsRoutedOverride=x => false;
				using PatientsKit patientsKit=new PatientsKit();
				try {
					ServePermissions(patientsKit);
					B.Security.CurUser=userod;
					B.RxAllergies.FuncReadOverride=_ => new B.RxAllergies(new[] { new B.RxAllergy(11,"Samplicillin","the window's words") },isNoneEntered:false);
					patientsKit.Lists.Documents["/rxpats/901"]=ClinicalKit.ToJson(rxPat);
					void Carry(FakeSetupListsApi.Call call) {
						listBodies.Add(call.Body["CheckOnly"]?.ToJsonString()+call.Body["Answers"]?.ToJsonString());
						if(call.Body["Answers"]?["rx_allergy"]==null) {
							throw new FakeSetupListsApi.Refusal(409,"question","A question",x => x["question"]=new JsonObject { ["code"]="rx_allergy",["text"]=QUESTION,
								["choices"]=new JsonArray(new JsonObject { ["label"]="Yes",["value"]="Yes" },new JsonObject { ["label"]="No",["value"]="No" }) });
						}
					}
					patientsKit.Lists.Serve(ApiOperations.PrintRxPats,call => {
						Carry(call);
						return new JsonObject { ["Items"]=new JsonArray(),["Skipped"]=new JsonArray() };
					});
					patientsKit.Lists.Serve(ApiRowTables.Get<B.RxPat>().Update!,call => {
						Carry(call);
						return ClinicalKit.ToJson(rxPat);
					},call => "/rxpats/901");
					using FormRxEdit formRxEdit=new FormRxEdit(patient,rxPat) { ShowInTaskbar=false,Opacity=0 };
					Assert.AreNotEqual(IntPtr.Zero,formRxEdit.Handle);
					WindowRig.Call(formRxEdit,"FormRxEdit_Load");
					ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Clinical;//the save alone is looked at here
					OpenPmsDentalBusiness.Api.Clinical.PrescriptionSaves.FuncIsAllergyAskedOverride=() => true;
					if(way=="save") {
						WindowRig.Get<Control>(formRxEdit,"textDrug").Text="Samplicillin 250 mg";
					}
					WindowRig.Call(formRxEdit,way=="save" ? "butSave_Click" : "butPrint_Click");
					dialogResult=formRxEdit.DialogResult;
				}
				finally {
					OpenPmsDentalBusiness.Api.Clinical.PrescriptionSaves.FuncIsAllergyAskedOverride=null;
					B.RxAllergies.FuncReadOverride=null;
				}
			},form => {
				if(isYes && form.Controls.Cast<Control>().Any(x => x.Text.Contains("allergic"))) {
					WindowRig.CallThis(form,"Answer",DialogResult.Yes);
					return true;
				}
				return false;//closed: No
			});
			listShown=listShown.FindAll(x => x.Contains("allergic"));//the test's user may have no right to edit one, which the window says as it opens
			Assert.AreEqual(1,listShown.Count,string.Join(" | ",listShown));
			StringAssert.Contains(listShown[0],QUESTION);
			CollectionAssert.AreEqual(way=="print" ? new[] { "true{}" } : isYes ? new[] { "{}","{\"rx_allergy\":\"Yes\"}" } : new[] { "{}" },listBodies,string.Join(" | ",listBodies));
			Assert.AreEqual(isYes ? DialogResult.OK : DialogResult.None,dialogResult);
		}
		#endregion One prescription

		///<summary>What the patient answered and somebody has to look at stands above the list, and the list begins below it; when it is done, the list is where it was.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void Medical_SaysWhatWaitsOfAForm() {
			WindowRig.Run(() => {
				JsonObject MakeWaiting() => new JsonObject { ["Allergies"]=2,["Problems"]=0,["Medications"]=1,["Forms"]=new JsonArray(new JsonObject { ["EFormNum"]=71,["Description"]="Synthetic",["DateTimeShown"]="2026-03-04T10:00:00-08:00",
					["Allergies"]=new JsonArray(new JsonObject { ["Name"]="Walked kiwi",["Reason"]="not_in_list",["AllergyNum"]=7,["Likely"]=new JsonObject { ["DefNum"]=9,["Name"]="Kiwi" } },new JsonObject { ["Name"]="Latex",["Reason"]="none_while_active" }),
					["Problems"]=new JsonArray(),["Medications"]=new JsonArray(new JsonObject { ["Name"]="Samplolol",["Reason"]="a_later_one" }) }) };
				using Rig rig=new Rig(isApi:true,isEhr:false,actionBefore:practice => practice.History["HealthWaiting"]=MakeWaiting());
				LinkLabel linkLabel=rig.Window.Controls.Find("linkWaitingAllergies",true).OfType<LinkLabel>().Single();
				Assert.AreEqual("On the form of 3/4/2026, to look at: Walked kiwi (added as Other, maybe Kiwi), Latex (the form says no)",linkLabel.Text);
				Assert.AreEqual(71L,linkLabel.Links[0].LinkData);
				Assert.AreEqual("On the form of 3/4/2026, to look at: Samplolol (a later one)",rig.Window.Controls.Find("linkWaitingMedications",true).Single().Text);
				Assert.AreEqual(0,rig.Window.Controls.Find("linkWaitingProblems",true).Length);
				GridOD gridOD=rig.Grid("gridAllergies");
				Assert.IsTrue(linkLabel.Bottom<gridOD.Top,linkLabel.Bounds+" "+gridOD.Bounds);
				int bottom=gridOD.Bottom;
				rig.Practice!.History["HealthWaiting"]=new JsonObject { ["Allergies"]=0,["Problems"]=0,["Medications"]=0,["Forms"]=new JsonArray() };
				rig.Happens();
				Rig.WaitUntil(() => rig.Window.Controls.Find("linkWaitingAllergies",true).Length==0,"the line goes");
				Assert.AreEqual((rig.Grid("gridDiseases").Top,bottom),(gridOD.Top,gridOD.Bottom));
			});
		}

		///<summary>The window without and with the line, for the owner. Opt-in: OPMS_HEALTH_WAITING_GALLERY names the folder.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void Gallery_WhatWaitsOfAForm() {
			string folder=Environment.GetEnvironmentVariable("OPMS_HEALTH_WAITING_GALLERY")??"";
			if(folder=="") {
				Assert.Inconclusive("Opt-in: OPMS_HEALTH_WAITING_GALLERY names the folder for the pictures.");
			}
			Directory.CreateDirectory(folder);
			int zoomOld=B.ComputerPrefs.LocalComputer.Zoom;
			try {
				WindowRig.Run(() => {
					foreach((int percent,bool isWaiting) in new[] { (100,false),(100,true),(150,false),(150,true) }) {
						B.ComputerPrefs.LocalComputer.Zoom=percent;
						using Rig rig=new Rig(isApi:true,isEhr:false,actionBefore:practice => {
							if(isWaiting) {
								practice.History["HealthWaiting"]=new JsonObject { ["Allergies"]=2,["Problems"]=0,["Medications"]=0,["Forms"]=new JsonArray(new JsonObject { ["EFormNum"]=71,["Description"]="Synthetic",
									["DateTimeShown"]="2026-03-04T10:00:00-08:00",["Problems"]=new JsonArray(),["Medications"]=new JsonArray(),["Allergies"]=new JsonArray(
										new JsonObject { ["Name"]="Sample dust",["Reason"]="not_in_list",["AllergyNum"]=7 },new JsonObject { ["Name"]="Sample latex",["Reason"]="none_while_active" }) }) };
							}
						});
						WindowRig.Get<OpenPmsDental.UI.TabControl>(rig.Window,"tabControlFormMedical").SelectTab("tabAllergies");
						Rig.Pump(200);
						Panel panel=rig.Window.PanelClient;
						using System.Drawing.Bitmap bitmap=new System.Drawing.Bitmap(panel.Width,panel.Height);
						panel.DrawToBitmap(bitmap,new System.Drawing.Rectangle(System.Drawing.Point.Empty,panel.Size));
						bitmap.Save(Path.Combine(folder,"medical-"+(isWaiting ? "after" : "before")+"-"+percent+".png"));
					}
				});
			}
			finally {
				B.ComputerPrefs.LocalComputer.Zoom=zoomOld;
			}
		}

		///<summary>A user who may not read the form gets the number alone; a server that says nothing, no line.</summary>
		[TestMethod]
		public void WhatWaits_WithoutTheForms_IsTheNumber() {
			Assert.AreEqual("Answers of a form to look at: 2",HealthWaitingLines.Get(new HealthWaiting { Problems=2 },HealthWaitingKind.Problems).Single().Text);
			Assert.AreEqual(0,HealthWaitingLines.Get(new HealthWaiting { Problems=2 },HealthWaitingKind.Allergies).Count);
			Assert.AreEqual(0,HealthWaitingLines.Get(null,HealthWaitingKind.Allergies).Count);
			HealthWaitingForm healthWaitingForm=new HealthWaitingForm { EFormNum=71,Allergies=new List<HealthWaitingAnswer> { new HealthWaitingAnswer { Name="Latex",Reason="newer_in_chart",AllergyNum=7 } } };
			Assert.AreEqual("On a form, to look at: Latex (changed in the chart after the form was filled out)",
				HealthWaitingLines.Get(new HealthWaiting { Allergies=1,Forms=new List<HealthWaitingForm> { healthWaitingForm } },HealthWaitingKind.Allergies).Single().Text);
			healthWaitingForm.Allergies[0]=new HealthWaitingAnswer { Name="Latex",Reason="by_hand" };//an answer that is neither a clear Yes nor a clear No
			Assert.AreEqual("On a form, to look at: Latex (to be decided)",
				HealthWaitingLines.Get(new HealthWaiting { Allergies=1,Forms=new List<HealthWaitingForm> { healthWaitingForm } },HealthWaitingKind.Allergies).Single().Text);
			healthWaitingForm.Allergies[0]=new HealthWaitingAnswer { Name="",Reason="none_and_named" };
			healthWaitingForm.Problems=healthWaitingForm.Allergies;
			HealthWaiting healthWaiting=new HealthWaiting { Allergies=1,Problems=1,Forms=new List<HealthWaitingForm> { healthWaitingForm } };
			Assert.AreEqual("On a form, to look at: (the form also says: no allergies)",HealthWaitingLines.Get(healthWaiting,HealthWaitingKind.Allergies).Single().Text);
			Assert.AreEqual("On a form, to look at: (the form also says: no problems)",HealthWaitingLines.Get(healthWaiting,HealthWaitingKind.Problems).Single().Text);
		}

		#region Alerts and rules
		[TestMethod]
		public void AlertsOfAPrescription_AreTheSame_BothWays_InOneCall() {
			ScratchDb.Connect(_dbName);
			B.Cache.Refresh(B.InvalidType.AllLocal);
			string GetAlerts() => string.Join("\n",RxAlertOfPatient.Get(PATNUM,941).Select(x => x.Kind+" | "+x.Name+" | "+x.Message+" | "+x.IsHighSignificance));
			string expected=GetAlerts();
			Assert.AreEqual("Problem | Sample problem |  | False\nAllergy | Sample pollen | Own words | False\nMedication | Sample Brand |  | True",expected,"Not the resolved problem, the inactive allergy and the medication that ended.");
			using AreaKit areaKit=new AreaKit(ApiArea.Clinical);
			areaKit.Api.Serve(ApiOperations.ListRxAlertMatches,call => new JsonObject { ["Items"]=new JsonArray(
				new JsonObject { ["RxAlertNum"]=901,["Kind"]="Problem",["DefNum"]=921,["RowNum"]=901,["Name"]="Sample problem",["NotificationMsg"]="",["IsHighSignificance"]=false },
				new JsonObject { ["RxAlertNum"]=903,["Kind"]="Allergy",["DefNum"]=931,["RowNum"]=901,["Name"]="Sample pollen",["NotificationMsg"]="Own words",["IsHighSignificance"]=false },
				new JsonObject { ["RxAlertNum"]=904,["Kind"]="Medication",["DefNum"]=912,["RowNum"]=901,["Name"]="Sample Brand",["NotificationMsg"]="",["IsHighSignificance"]=true }) });
			try {
				ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Clinical;
				Assert.AreEqual(expected,GetAlerts());
			}
			finally {
				ApiRouting.FuncIsReadRoutedOverride=null;
			}
			Assert.AreEqual("GET /rxdefs/941/AlertMatches?PatNum="+PATNUM,string.Join(", ",areaKit.TakeRequests()));
		}

		///<summary>The API gives the name of the list; the words come from the patient's own entries, asked for only when there is an "Other".</summary>
		[TestMethod]
		public void AlertsOnAnOther_SayThePatientsWords() {
			ScratchDb.Connect(_dbName);
			using AreaKit areaKit=new AreaKit(ApiArea.Clinical);
			long allergyNum=areaKit.Rows.Add(ApiRowTables.Get<B.Allergy>(),ClinicalKit.ToJson(new B.Allergy { PatNum=PATNUM,AllergyDefNum=939,Reaction="Walked kiwi",StatusIsActive=true }));
			long diseaseNum=areaKit.Rows.Add(ApiRowTables.Get<B.Disease>(),ClinicalKit.ToJson(new B.Disease { PatNum=PATNUM,DiseaseDefNum=929,PatNote="Sleepy knee",ProbStatus=B.ProblemStatus.Active }));
			areaKit.Api.Serve(ApiOperations.ListRxAlertMatches,call => new JsonObject { ["Items"]=new JsonArray(
				new JsonObject { ["RxAlertNum"]=901,["Kind"]="Problem",["DefNum"]=929,["RowNum"]=diseaseNum,["Name"]="Other",["NotificationMsg"]="",["IsHighSignificance"]=false },
				new JsonObject { ["RxAlertNum"]=903,["Kind"]="Allergy",["DefNum"]=939,["RowNum"]=allergyNum,["Name"]="Other",["NotificationMsg"]="",["IsHighSignificance"]=false },
				new JsonObject { ["RxAlertNum"]=903,["Kind"]="Allergy",["DefNum"]=939,["RowNum"]=allergyNum+50,["Name"]="Other",["NotificationMsg"]="",["IsHighSignificance"]=false }) });
			try {
				ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Clinical;
				Assert.AreEqual("Other (Sleepy knee), Other (Walked kiwi), Other",string.Join(", ",RxAlertOfPatient.Get(PATNUM,941).Select(x => x.Name)),"One that was taken out meanwhile goes by its name.");
			}
			finally {
				ApiRouting.FuncIsReadRoutedOverride=null;
			}
			Assert.AreEqual(3,areaKit.TakeRequests().Count,"Each list once.");
		}

		///<summary>What is entered together is asked about in one question, and one whose definition is gone is passed over in its place.</summary>
		[TestMethod]
		public void Rules_AreAskedForOnce_EachInItsPlace() {
			ScratchDb.Connect(_dbName);
			using AreaKit areaKit=new AreaKit(ApiArea.Clinical);
			B.EhrTrigger ehrTrigger=new B.EhrTrigger { EhrTriggerNum=5,Description="Sample rule",Instructions="Ask",Bibliography="Source",Cardinality=B.MatchCardinality.One,ProblemDefNumList="",ProblemIcd9List="",ProblemIcd10List="",
				ProblemSnomedList="",MedicationNumList="",RxCuiList="",CvxList="",AllergyDefNumList=" 931 ",DemographicsList="",LabLoincList="",VitalLoincList="" };
			JsonObject jsonObjectRule=new JsonObject { ["EhrTrigger"]=ClinicalKit.ToJson(ehrTrigger),["InterventionMessage"]="Sample rule:\r\n  -(Allergy) Sample pollen\r\n",
				["References"]=new JsonArray(new JsonObject { ["Type"]="Allergy",["Code"]="931",["CodeSystem"]="AllergyDef",["Description"]="Sample pollen" }) };
			areaKit.Api.Serve(ApiOperations.MatchEhrTriggers,call => new JsonObject { ["Items"]=new JsonArray(JsonNode.Parse(areaKit.Server.GetRequests().Last().Body)!["Items"]!.AsArray()
				.Select(x => (JsonNode)new JsonObject { ["Rules"]=(long?)x!["AllergyDefNum"]==931 ? new JsonArray(jsonObjectRule.DeepClone()) : new JsonArray() }).ToArray()) });
			B.Patient patient=new B.Patient { PatNum=PATNUM };
			try {
				ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Clinical;
				using(DatabaseGuard.On()) {
					List<List<B.CDSIntervention>> listRules=B.EhrTriggers.TriggerMatchEach(new object?[] { new B.AllergyDef { AllergyDefNum=932 },null,new B.AllergyDef { AllergyDefNum=931 } },patient);
					Assert.AreEqual(3,listRules.Count);
					Assert.AreEqual(0,listRules[0].Count);
					Assert.AreEqual(0,listRules[1].Count);
					B.CDSIntervention cdsIntervention=listRules[2].Single();
					Assert.AreEqual("Ask",cdsIntervention.EhrTrigger.Instructions);
					Assert.AreEqual("Sample rule:\r\n  -(Allergy) Sample pollen\r\n",cdsIntervention.InterventionMessage);
					Assert.AreEqual("Allergy 931 AllergyDef Sample pollen",cdsIntervention.TriggerObjects.Select(x => x.Type+" "+x.Code+" "+x.CodeSystem+" "+x.Description).Single());
					ClinicalKit.AssertJson("{\"Items\":[{\"AllergyDefNum\":932,\"Kind\":\"Allergy\"},{\"AllergyDefNum\":931,\"Kind\":\"Allergy\"}],\"PatNum\":901}",areaKit.GetBody());
					Assert.AreEqual("POST /ehrtriggers/Match",string.Join(", ",areaKit.TakeRequests()));
					Assert.AreEqual(0,B.EhrTriggers.TriggerMatch(new B.Medication { MedicationNum=912 },patient,isNew:true).Count);
					ClinicalKit.AssertJson("{\"Items\":[{\"IsNew\":true,\"Kind\":\"Medication\",\"MedicationNum\":912}],\"PatNum\":901}",areaKit.GetBody());
					Assert.AreEqual(0,B.EhrTriggers.TriggerMatch(new B.Vitalsign { VitalsignNum=901,Height=64.5f,Weight=150.3f },patient).Count);
					ClinicalKit.AssertJson("{\"Items\":[{\"Height\":64.5,\"Kind\":\"VitalSign\",\"Weight\":150.3}],\"PatNum\":901}",areaKit.GetBody());
				}
			}
			finally {
				ApiRouting.FuncIsReadRoutedOverride=null;
			}
		}
		#endregion Alerts and rules
	}
}

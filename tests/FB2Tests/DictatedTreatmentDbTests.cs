// Dictated treatment added to the chart (SCRIBE-4; docs/port-notes/SCRIBE-4.md), on the scratch database (Fb2Db): every row it writes is compared with what the Chart module's own
// buttons and its right-click Set Complete write for the same thing; what the Chart refuses is refused with the Chart's words; and nothing is ever completed twice, or without a
// planned procedure. Synthetic patients, made-up procedure codes and phrases only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using CodeBase;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;
using OpenPmsDentalBusiness.Speech.Charting;
using UnitTestsCore;
using ClaimProc=OpenPmsDentalBusiness.ClaimProc;

namespace FB2Tests {
	[TestClass]
	public class DictatedTreatmentDbTests {
		internal const string CROWN="Y4101";
		private const string FILLING_ONE="Y4102";
		internal const string FILLING_TWO="Y4103";
		private const string SCALING="Y4104";
		private const string DENTURE="Y4105";
		internal const string MOUTH="Y4106";
		private const string EXTRACTION="Y4107";
		private const string RANGE="Y4108";
		private const string FINDING="Y4109";
		private const string SAID="Said of it: two carpules lidocaine with epi, shade A2";
		private const ToothNumberingNomenclature UNIVERSAL=ToothNumberingNomenclature.Universal;
		///<summary>Keys, times and the patient: what differs between two patients' rows for the same thing.</summary>
		private static readonly string[] _arrayColumnsOwn={ "ProcNum","PatNum","DateTStamp","SecDateEntry","SecDateTEdit","SecDateTEntry","ClaimProcNum","InsSubNum","PlanNum","TreatPlanNum",
			"TreatPlanAttachNum","RecallNum","ProcNoteNum","EntryDateTime","ProcGroupItemNum","GroupNum","ToothInitialNum","AptNum","EncounterNum","ProcMultiVisitNum",
			"GroupProcMultiVisitNum","DateEntryC" };
		private static bool _isSetUp;
		private static long _priorityNum;
		private static long _prognosisNum;
		private static long _feeSchedNum;
		private static int _countProviders;

		[TestInitialize]
		public void TestInitialize() {
			Fb2Db.Begin();
			Fb2Db.LogInWith(EnumPermType.Setup,EnumPermType.ProcComplCreate);
			if(!_isSetUp) {
				SetUp();
			}
			PrefT.UpdateBool(PrefName.AllowSettingProcsComplete,true);
		}

		private static void SetUp() {
			ProcedureCodeT.CreateProcCode(CROWN,treatmentArea:TreatmentArea.Tooth,defaultNote:"Crown seated.",defaultTPNote:"Crown planned.");
			ProcedureCodeT.CreateProcCode(FILLING_ONE,treatmentArea:TreatmentArea.Surf);
			ProcedureCodeT.CreateProcCode(FILLING_TWO,treatmentArea:TreatmentArea.Surf,defaultNote:"Filling placed.");
			ProcedureCodeT.CreateProcCode(SCALING,treatmentArea:TreatmentArea.Quad,isTreatmentAreaAlsoToothRange:true);
			ProcedureCodeT.CreateProcCode(DENTURE,treatmentArea:TreatmentArea.Arch);
			ProcedureCodeT.CreateProcCode(MOUTH,treatmentArea:TreatmentArea.Mouth);
			ProcedureCodeT.CreateProcCode(EXTRACTION,treatmentArea:TreatmentArea.Tooth,paintType:ToothPaintingType.Extraction);
			ProcedureCodeT.CreateProcCode(RANGE,treatmentArea:TreatmentArea.ToothRange);
			ProcedureCodeT.CreateProcCode(FINDING,treatmentArea:TreatmentArea.Tooth);
			_priorityNum=DefT.CreateDefinition(DefCat.TxPriorities,"One for SCRIBE-4").DefNum;
			_prognosisNum=DefT.CreateDefinition(DefCat.Prognosis,"Good for SCRIBE-4").DefNum;
			_feeSchedNum=FeeSchedT.CreateFeeSched(FeeScheduleType.Normal,"SCRIBE-4");
			int fee=100;
			foreach(string procCode in new[] { CROWN,FILLING_ONE,FILLING_TWO,SCALING,DENTURE,MOUTH,EXTRACTION,RANGE,FINDING }) {
				FeeT.CreateFee(_feeSchedNum,CodeNum(procCode),fee+=50);
			}
			AutoCode autoCode=AutoCodeT.CreateAutoCode("SCRIBE-4 filling");
			foreach((string procCode,AutoCondition autoCondition) in new[] { (FILLING_ONE,AutoCondition.One_Surf),(FILLING_TWO,AutoCondition.Two_Surf) }) {
				AutoCodeItem autoCodeItem=AutoCodeItemT.CreateAutoCodeItem(autoCode.AutoCodeNum,CodeNum(procCode));
				AutoCodeConds.Insert(new AutoCodeCond { AutoCodeItemNum=autoCodeItem.AutoCodeItemNum,Cond=autoCondition });
			}
			Cache.Refresh(InvalidType.AllLocal);
			_isSetUp=true;
		}

		private static long CodeNum(string procCode) {
			return ProcedureCodes.GetCodeNum(procCode);
		}

		internal static long NewProvider() {
			_countProviders++;
			return ProviderT.CreateProvider("T4"+_countProviders.ToString(CultureInfo.InvariantCulture),feeSchedNum:_feeSchedNum);
		}

		///<summary>With insurance: a deductible and an annual maximum that the planned treatment reaches, so the estimates depend on each other.</summary>
		internal static long NewPatient(long provNum) {
			Patient patient=PatientT.CreatePatient(lName:"Synthetic",fName:"Treatment",priProvNum:provNum,birthDate:new DateTime(1980,1,1));
			InsuranceInfo insuranceInfo=InsuranceT.AddInsurance(patient,"Fictional Carrier");
			long planNum=insuranceInfo.ListInsPlans[0].PlanNum;
			foreach(string procCode in new[] { CROWN,FILLING_ONE,FILLING_TWO,SCALING,EXTRACTION }) {
				BenefitT.CreatePercentForProc(planNum,CodeNum(procCode),50);
			}
			BenefitT.CreateDeductibleGeneral(planNum,BenefitCoverageLevel.Individual,50);
			BenefitT.CreateAnnualMax(planNum,BenefitCoverageLevel.Individual,120);
			return patient.PatNum;
		}

		#region Drafts
		private static JsonObject Quote(string text) {
			return new JsonObject { ["Text"]=text,["Verified"]=true,["Offset"]=SAID.IndexOf(text,StringComparison.Ordinal),["Length"]=text.Length,["Start"]=null };
		}

		private static JsonObject Item(string kind,string procCode,string teeth="",string surfaces="",string area="",string note="",long priorityNum=0,long prognosisNum=0,
			string words="",bool isDoneHere=false)
		{
			return new JsonObject { ["Kind"]=kind,["ToothNum"]=teeth,["Surfaces"]=surfaces,["Area"]=area,["CodeNum"]=CodeNum(procCode),["Units"]=1,["PriorityDefNum"]=priorityNum,
				["PrognosisDefNum"]=prognosisNum,["Words"]=words,["DoneHere"]=isDoneHere,["DoneHereQuote"]=isDoneHere ? Quote("Said of it") : null,["Note"]=note,["Question"]="",
				["Quotes"]=new JsonArray(Quote(SAID)),["Verified"]=true };
		}

		internal static JsonObject Planned(string procCode,string teeth="",string surfaces="",string area="",string note="",long priorityNum=0,long prognosisNum=0) {
			return Item("PlannedTreatment",procCode,teeth,surfaces,area,note,priorityNum,prognosisNum);
		}

		private static JsonObject Completed(string procCode,string teeth="",string surfaces="",string area="",string note="") {
			JsonObject jsonObject=Item("CompletedTreatment",procCode,teeth,surfaces,area,note);
			jsonObject["Said"]=SayCompleted(procCode,teeth,surfaces,area);
			return jsonObject;
		}

		///<summary>What is said of it, plainly: "Completed M O on 3".</summary>
		internal static string SayCompleted(string procCode,string teeth,string surfaces,string area="") {
			if(teeth=="" && area=="") {
				return "Completed all of the mouth";
			}
			return ((procCode==EXTRACTION ? "Extracted " : "Completed ")+string.Join(" ",surfaces.ToCharArray())+(teeth=="" ? "" : " on "+teeth)+" "
				+area.Replace("U","upper ").Replace("R","right").Replace("L","left")).Trim();
		}

		private static int _jobNum;

		internal static ObservationItems Dictate(long patNum,params JsonObject[] arrayItems) {
			ObservationItems observationItems=new ObservationItems(patNum,new ConditionCodes(PracticeCodes.Load(),new WorkCodeChoices(),FINDING),ChartFacts.Load(patNum));
			Assert.IsTrue(observationItems.AddDraft(ReadDraft(arrayItems),++_jobNum));
			return observationItems;
		}

		private static TreatmentDraft ReadDraft(params JsonObject[] arrayItems) {
			TreatmentDraftLists lists=TreatmentDraftLists.Load();
			DictationDraftRequest dictationDraftRequest=DictationDraftRequest.ForTreatment(lists);
			string said=string.Join(". ",new[] { SAID }.Concat(arrayItems.Select(x => (string?)x["Said"]??"").Where(x => x!="")));
			foreach(JsonObject jsonObjectItem in arrayItems.Where(x => x["Said"]!=null)) {
				string text=(string)jsonObjectItem["Said"]!;
				jsonObjectItem["Quotes"]=new JsonArray(new JsonObject { ["Text"]=text,["Verified"]=true,["Offset"]=said.IndexOf(text,StringComparison.Ordinal),["Length"]=text.Length,["Start"]=null });
				jsonObjectItem.Remove("Said");
			}
			JsonObject jsonObject=new JsonObject { ["Items"]=new JsonArray(arrayItems),["Note"]=null,["Sentences"]=new JsonArray(),["Questions"]=new JsonArray() };
			SpeechDraft speechDraft=new SpeechDraft { Kind=dictationDraftRequest.Kind,Content=JsonSerializer.SerializeToElement(jsonObject) };
			return DictationDraftReader.ReadTreatment(speechDraft,dictationDraftRequest,said);
		}

		///<summary>The Chart's side, without its windows.</summary>
		internal sealed class FakeUi:IProcStatusChangeUi {
			public readonly List<string> ListCompleted=new List<string>();
			public readonly List<string> ListShown=new List<string>();
			public Action<Procedure>? ActionChanging;
			public Action? ActionCompleted;

			public void Show(string text) {
				ListShown.Add(text);
			}

			public bool AskYesNo(string text) {
				throw new AssertFailedException("Asked: "+text);
			}

			public void Changing(Procedure procedureNew,Procedure procedureOld) {
				Assert.AreEqual(ProcStat.C,procedureNew.ProcStatus);
				ActionChanging?.Invoke(procedureNew);
			}

			public void Completed(List<string> listProcCodes,long patNum) {
				ListCompleted.AddRange(listProcCodes);
				ActionCompleted?.Invoke();
			}
		}

		private static ObservationSaveResult Save(ObservationItems observationItems,long provNum,FakeUi? fakeUi=null) {
			return new ObservationSaver(provNum,DateTime.Today,UNIVERSAL,fakeUi??new FakeUi()).Save(observationItems);
		}

		internal static void SaveAll(ObservationItems observationItems,long provNum,FakeUi? fakeUi=null) {
			Assert.AreEqual("",string.Join("/",observationItems.ListItems.Where(x => !x.IsTicked).Select(x => x.Marks)));
			int count=observationItems.ListItems.Count;
			ObservationSaveResult result=Save(observationItems,provNum,fakeUi);
			Assert.AreEqual("",result.Error+string.Join("/",observationItems.ListItems.Select(x => x.SaveError))+string.Join("/",result.ListWarnings));
			Assert.AreEqual(count,result.CountSaved);
			Assert.IsFalse(observationItems.HasPending);
		}
		#endregion Drafts

		#region Rows
		private static string Rows(string query) {
			DataTable dataTable=DataCore.GetTable(query);
			return string.Join("\n",dataTable.Rows.Cast<DataRow>().Select(x => string.Join("|",dataTable.Columns.Cast<DataColumn>().Where(y => !_arrayColumnsOwn.Contains(y.ColumnName))
				.Select(y => y.ColumnName+"="+x[y]))));
		}

		///<summary>All that is written for a patient's treatment, without its keys and times; every column of each table.</summary>
		internal static string GetAll(long patNum) {
			string pat=POut.Long(patNum);
			return string.Join("\n\n",new[] {
				Rows("SELECT * FROM procedurelog WHERE PatNum="+pat+" ORDER BY ProcNum"),
				Rows("SELECT * FROM claimproc WHERE PatNum="+pat+" ORDER BY ProcNum,ClaimProcNum"),
				Rows("SELECT * FROM treatplan WHERE PatNum="+pat+" ORDER BY TreatPlanNum"),
				Rows("SELECT treatplanattach.*,procedurelog.CodeNum FROM treatplanattach INNER JOIN procedurelog ON procedurelog.ProcNum=treatplanattach.ProcNum WHERE PatNum="+pat
					+" ORDER BY procedurelog.ProcNum"),
				Rows("SELECT * FROM recall WHERE PatNum="+pat+" ORDER BY RecallTypeNum"),
				Rows("SELECT * FROM toothinitial WHERE PatNum="+pat+" ORDER BY ToothInitialNum"),
				Rows("SELECT * FROM procnote WHERE PatNum="+pat+" ORDER BY ProcNoteNum"),
				Rows("SELECT procgroupitem.*,procedurelog.CodeNum FROM procgroupitem INNER JOIN procedurelog ON procedurelog.ProcNum=procgroupitem.ProcNum WHERE PatNum="+pat
					+" ORDER BY ProcGroupItemNum"),
				Rows("SELECT * FROM encounter WHERE PatNum="+pat+" ORDER BY EncounterNum"),
				Rows("SELECT * FROM procmultivisit WHERE PatNum="+pat+" ORDER BY ProcMultiVisitNum"),
				Rows("SELECT * FROM adjustment WHERE PatNum="+pat),
				Rows("SELECT DateFirstVisit FROM patient WHERE PatNum="+pat),
				Rows("SELECT PermType,LogText,UserNum FROM securitylog WHERE PatNum="+pat+" AND PermType<>"+POut.Int((int)EnumPermType.ChartModule)//the Chart was opened
					+" AND LogText NOT LIKE '%entered from dictation.' ORDER BY SecurityLogNum"),
			});
		}

		internal static string Statuses(long patNum) {
			return string.Join("; ",Procedures.Refresh(patNum).OrderBy(x => x.ProcNum).Where(x => x.CodeNum!=CodeNum(ProcedureCodes.GroupProcCode))
				.Select(x => ProcedureCodes.GetStringProcCode(x.CodeNum)+" "+x.ProcStatus));
		}

		private static long ProcNum(long patNum,string procCode) {
			return Procedures.Refresh(patNum).Single(x => x.CodeNum==CodeNum(procCode)).ProcNum;
		}
		#endregion Rows

		#region Beside the Chart
		///<summary>Set Complete of the right-click menu, of one procedure.</summary>
		internal static void SetComplete(ControlChart controlChart,string procCode) {
			GridOld gridProg=DictatedExamDbTests.GetField<GridOld>(controlChart,"gridProg");
			gridProg.SetAll(false);
			for(int i=0;i<gridProg.ListGridRows.Count;i++) {
				if(gridProg.ListGridRows[i].Tag is DataRow dataRow && dataRow["ProcCode"].ToString()==procCode && dataRow["ProcNum"].ToString()!="0") {
					gridProg.SetSelected(i,true);
					break;
				}
			}
			Assert.AreEqual(1,gridProg.SelectedIndices.Length,procCode);
			DictatedExamDbTests.Call(controlChart,"MenuItemSetSelectedProcsStatus",ProcStat.C);
		}

		///<summary>The same treatment on two patients, one entered with the Chart's buttons and set complete with its menu, one dictated: the same rows in every table, every column.
		///actionBetween: once it is planned, on each patient.</summary>
		private static void AreTheChartsOwn(Action<ControlChart> actionPlan,string[] arrayCompleted,JsonObject[] arrayPlanned,JsonObject[] arrayDone,Action<long>? actionBetween=null) {
			StaRunner.Run(() => {
				Fb2Db.Begin();//the culture and the connection of this thread
				Fb2Db.LogInWith(EnumPermType.Setup,EnumPermType.ProcComplCreate);
				long provNum=NewProvider();
				long patNumChart=NewPatient(provNum);
				long patNumDictated=NewPatient(provNum);
				DictatedExamDbTests.RunChart(patNumChart,controlChart => actionPlan(controlChart));
				actionBetween?.Invoke(patNumChart);
				DictatedExamDbTests.RunChart(patNumChart,controlChart => {
					foreach(string procCode in arrayCompleted) {
						SetComplete(controlChart,procCode);
					}
				});
				SaveAll(Dictate(patNumDictated,arrayPlanned),provNum);
				actionBetween?.Invoke(patNumDictated);
				FakeUi fakeUi=new FakeUi();
				if(arrayDone.Length>0) {
					ObservationItems observationItems=Dictate(patNumDictated,arrayDone);
					foreach(ObservationItem item in observationItems.ListItems.Where(x => x.Marks==ObservationMark.OtherDate)) {
						Assert.IsTrue(observationItems.SetTicked(item.Id,true));
					}
					SaveAll(observationItems,provNum,fakeUi);
				}
				CollectionAssert.AreEqual(arrayCompleted,fakeUi.ListCompleted);
				Assert.AreEqual(0,fakeUi.ListShown.Count);
				Assert.IsTrue(Procedures.Refresh(patNumChart).Count>=arrayPlanned.Length);
				Assert.AreEqual(arrayCompleted.Length,Procedures.Refresh(patNumChart).Count(x => x.ProcStatus==ProcStat.C));
				Assert.AreEqual(GetAll(patNumChart),GetAll(patNumDictated));
			});
		}

		private static void Press(ControlChart controlChart,string procCode,string surfaces,params string[] arrayTeeth) {
			DictatedExamDbTests.Press(controlChart,procCode,ProcStat.TP,surfaces,arrayTeeth);
		}

		///<summary>Fees, estimates that share a deductible and a maximum, treatment plans, priorities, dates, default notes into the group note, recalls and the log.</summary>
		[TestMethod]
		public void PlannedAndSetComplete() {
			AreTheChartsOwn(controlChart => {
				DictatedExamDbTests.GetField<OpenPmsDental.UI.ComboBox>(controlChart,"comboPriority").SetSelectedDefNum(_priorityNum);
				DictatedExamDbTests.GetField<OpenPmsDental.UI.ComboBox>(controlChart,"comboPrognosis").SetSelectedDefNum(_prognosisNum);
				Press(controlChart,FILLING_TWO,"MO","3");
				DictatedExamDbTests.GetField<OpenPmsDental.UI.ComboBox>(controlChart,"comboPriority").SelectedIndex=0;
				DictatedExamDbTests.GetField<OpenPmsDental.UI.ComboBox>(controlChart,"comboPrognosis").SelectedIndex=0;
				Press(controlChart,CROWN,"","14","30");
				Press(controlChart,SCALING,"","2","3","4");
				Press(controlChart,DENTURE,"","20");
				Press(controlChart,MOUTH,"");
			},new[] { SCALING,FILLING_TWO,MOUTH },new[] {
				Planned(FILLING_TWO,"3","MO",priorityNum:_priorityNum,prognosisNum:_prognosisNum),Planned(CROWN,"14,30"),Planned(SCALING,"2-4",area:"UR"),Planned(DENTURE,area:"L"),Planned(MOUTH) },
				new[] { Completed(SCALING,area:"UR"),Completed(FILLING_TWO,"3","OM"),Completed(MOUTH) });
		}

		///<summary>The tooth is missing then.</summary>
		[TestMethod]
		public void AnExtraction() {
			AreTheChartsOwn(controlChart => Press(controlChart,EXTRACTION,"","17"),new[] { EXTRACTION },new[] { Planned(EXTRACTION,"17") },new[] { Completed(EXTRACTION,"17") });
		}

		///<summary>On an appointment, of today and of another day: its date and clinic.</summary>
		[TestMethod]
		[DataRow(0)]
		[DataRow(-20)]
		public void OnAnAppointment(int days) {
			AreTheChartsOwn(controlChart => Press(controlChart,CROWN,"","14"),new[] { CROWN },new[] { Planned(CROWN,"14") },new[] { Completed(CROWN,"14") },patNum => {
				Appointment appointment=AppointmentT.CreateAppointment(patNum,DateTime.Today.AddDays(days).AddHours(9),1,Patients.GetPat(patNum).PriProv);
				Fb2Db.Execute("UPDATE procedurelog SET AptNum="+appointment.AptNum+" WHERE PatNum="+patNum);
			});
		}

		///<summary>One of the procedures of a multi-visit group: the group is in process.</summary>
		[TestMethod]
		public void OfAMultiVisitGroup() {
			AreTheChartsOwn(controlChart => {
				Press(controlChart,CROWN,"","14");
				Press(controlChart,MOUTH,"");
			},new[] { CROWN },new[] { Planned(CROWN,"14"),Planned(MOUTH) },new[] { Completed(CROWN,"14") },patNum => ProcMultiVisits.CreateGroup(Procedures.Refresh(patNum)));
		}
		#endregion Beside the Chart

		#region Planned
		[TestMethod]
		public void PlannedTreatment_TheProviderSpeaking_ThePriorityAndPrognosis_AndTheWords() {
			long provNumPatient=NewProvider();
			long provNumSpeaking=NewProvider();
			long patNum=NewPatient(provNumPatient);
			ObservationItems observationItems=Dictate(patNum,Planned(CROWN,"14",note:"shade A2",priorityNum:_priorityNum,prognosisNum:_prognosisNum),Planned(RANGE,"18-20"),
				Item("Finding",FINDING,"19",words:"shade A2"),Item("ExistingWork",CROWN,"15",isDoneHere:true),Item("ExistingWork",CROWN,"13"));
			ObservationSaveResult result=Save(observationItems,provNumSpeaking);
			Assert.AreEqual(5,result.CountSaved,string.Join("/",observationItems.ListItems.Select(x => x.Marks+x.SaveError)));
			//Existing work, the finding, then what is planned.
			Assert.AreEqual(CROWN+" EC; "+CROWN+" EO; "+FINDING+" Cn; "+CROWN+" TP; "+RANGE+" TP",Statuses(patNum));
			List<Procedure> listProcedures=result.ListProcNums.Select(x => Procedures.GetOneProc(x,true)).ToList();
			Assert.IsTrue(listProcedures.TrueForAll(x => x.ProvNum==provNumSpeaking));
			CollectionAssert.AreEqual(listProcedures.Where(x => x.ProcStatus==ProcStat.TP).Select(x => x.ProcNum).ToArray(),result.ListProcNumsPlanned.ToArray());
			Procedure procedureCrown=listProcedures[3];
			Assert.AreEqual(_priorityNum+" "+_prognosisNum,procedureCrown.Priority+" "+procedureCrown.Prognosis);
			Assert.AreEqual(DateTime.Today,procedureCrown.DateTP);
			Assert.AreEqual(150d,procedureCrown.ProcFee,"By the fee schedule of the provider speaking");
			Assert.IsTrue(ClaimProcs.RefreshForProc(procedureCrown.ProcNum).TrueForAll(x => x.ProvNum==provNumSpeaking));
			Assert.AreEqual("18,19,20",listProcedures[4].ToothRange);
			Assert.AreEqual("",procedureCrown.Note,"The program shows no planned procedure's note: the words go into the visit's.");
			CollectionAssert.AreEqual(new[] { "#19: shade A2","#14 "+CROWN+", planned: shade A2" },result.ListNoteLines.ToArray());
			Assert.IsTrue(result.ListVisitLines.All(x => x.DateVisit==DateTime.Today && x.ProcNum!=0));
			List<string> listLogTexts=Fb2Db.GetLogTexts(EnumPermType.ProcEdit,"#").FindAll(x => x.EndsWith("entered from dictation.",StringComparison.Ordinal));
			CollectionAssert.IsSubsetOf(new[] { "#14, "+CROWN+", TP, entered from dictation.","#18, 19, 20, "+RANGE+", TP, entered from dictation." },listLogTexts);
			Assert.AreEqual("0",Fb2Db.Scalar("SELECT COUNT(*) FROM securitylog WHERE LogText LIKE '%shade%' OR LogText LIKE '%carpule%'"),"No words said in the log");
		}

		///<summary>The Chart charting into the treatment plans selected there: an inactive one makes the procedure TPi.</summary>
		[TestMethod]
		public void IntoTheTreatmentPlansSelected() {
			long provNum=NewProvider();
			long patNum=NewPatient(provNum);
			TreatPlanT.CreateTreatPlan(patNum);
			TreatPlan treatPlan=TreatPlanT.CreateTreatPlan(patNum,"Another",treatPlanStatus:TreatPlanStatus.Inactive);
			ObservationItems observationItems=Dictate(patNum,Planned(CROWN,"14"),Planned(CROWN,"15"));
			Assert.AreEqual(2,new ObservationSaver(provNum,DateTime.Today,UNIVERSAL,listTreatPlanNums:new[] { treatPlan.TreatPlanNum }).Save(observationItems).CountSaved);
			Assert.AreEqual(CROWN+" TPi; "+CROWN+" TPi",Statuses(patNum));
			Assert.AreEqual("2",Fb2Db.Scalar("SELECT COUNT(*) FROM treatplanattach WHERE TreatPlanNum="+treatPlan.TreatPlanNum));
		}
		#endregion Planned

		#region Completed
		///<summary>What was planned with another provider is done by the one speaking: the charge and its estimates are of that provider.</summary>
		[TestMethod]
		public void Completed_TheProviderSpeaking_AndTheWords() {
			long provNumPatient=NewProvider();
			long provNumSpeaking=NewProvider();
			long patNum=NewPatient(provNumPatient);
			SaveAll(Dictate(patNum,Planned(FILLING_TWO,"3","MO"),Planned(CROWN,"14")),provNumPatient);
			long procNum=ProcNum(patNum,FILLING_TWO);
			double fee=Procedures.GetOneProc(procNum,false).ProcFee;
			List<long> listProcNumsNotified=new List<long>();
			Action<long> actionCompleted=listProcNumsNotified.Add;
			InventoryTracking.ProcCompleted+=actionCompleted;
			ObservationSaveResult result;
			try {
				result=Save(Dictate(patNum,Completed(FILLING_TWO,"3","MO",note:"two carpules lidocaine with epi, shade A2.")),provNumSpeaking);
			}
			finally {
				InventoryTracking.ProcCompleted-=actionCompleted;
			}
			Assert.AreEqual(1,result.CountSaved);
			CollectionAssert.AreEqual(new[] { procNum },result.ListProcNumsCompleted.ToArray());
			Assert.AreEqual(0,result.ListProcNums.Count);
			CollectionAssert.AreEqual(new[] { procNum },listProcNumsNotified,"The attachment prompt and Materials used follow it.");
			Procedure procedure=Procedures.GetOneProc(procNum,true);
			Assert.AreEqual(ProcStat.C,procedure.ProcStatus);
			Assert.AreEqual(provNumSpeaking,procedure.ProvNum);
			Assert.AreEqual(fee,procedure.ProcFee);
			Assert.AreEqual("",procedure.Note);
			List<ClaimProc> listClaimProcs=ClaimProcs.RefreshForProc(procNum);
			Assert.IsTrue(listClaimProcs.Count>0 && listClaimProcs.TrueForAll(x => x.ProvNum==provNumSpeaking));
			Assert.AreEqual(FILLING_TWO+" C; "+CROWN+" TP",Statuses(patNum));
			ObservationNoteLine observationNoteLine=result.ListVisitLines.Single();
			Assert.AreEqual("#3 MO "+FILLING_TWO+", completed: two carpules lidocaine with epi, shade A2",observationNoteLine.Text);
			Assert.AreEqual(procNum,observationNoteLine.ProcNum);
			Assert.AreEqual("Filling placed.",Fb2Db.Scalar("SELECT Note FROM procnote WHERE PatNum="+patNum),"Its default note is in the visit's group note.");
		}

		///<summary>Said to be done, and nothing planned matches: existing work of the one speaking. Never a charge.</summary>
		[TestMethod]
		public void WithoutAPlannedProcedure_ItIsExistingWork() {
			long provNum=NewProvider();
			long patNum=NewPatient(provNum);
			long patNumOther=NewPatient(provNum);
			SaveAll(Dictate(patNumOther,Planned(CROWN,"14")),provNum);
			string rowsOther=GetAll(patNumOther);
			FakeUi fakeUi=new FakeUi();
			ObservationItems observationItems=Dictate(patNum,Completed(CROWN,"14",note:"shade A2"));
			Assert.AreEqual(ObservationMark.NotPlanned,observationItems.ListItems[0].Marks);
			Assert.AreEqual(0,Save(observationItems,provNum,fakeUi).CountSaved,"Not without a tick");
			Assert.IsTrue(observationItems.SetTicked(observationItems.ListItems[0].Id,true));
			ObservationSaveResult result=Save(observationItems,provNum,fakeUi);
			Assert.AreEqual(1,result.CountSaved);
			Assert.AreEqual(CROWN+" EC",Statuses(patNum));
			Assert.AreEqual("0",Fb2Db.Scalar("SELECT ProcFee FROM procedurelog WHERE PatNum="+patNum));
			Assert.AreEqual(0,fakeUi.ListCompleted.Count);
			CollectionAssert.AreEqual(new[] { "#14 "+CROWN+", existing: shade A2" },result.ListNoteLines.ToArray());
			Assert.AreEqual(rowsOther,GetAll(patNumOther),"Another patient's planned crown is not touched.");
		}

		///<summary>What the Chart refuses is refused with its words, the line stays, the others are saved, and the planned procedure is as it was.</summary>
		[TestMethod]
		[DataRow("permission","Not authorized.")]
		[DataRow("locked date","Locked by Administrator before ")]
		[DataRow("preference","Only single appointments and tasks may be set complete.")]
		[DataRow("future appointment","Not allowed because a procedure is attached to a future appointment with a date of ")]
		[DataRow("locked procedure","Locked procedures cannot be edited.")]
		[DataRow("hidden category","Procedure is in a hidden category:")]
		public void WhatTheChartRefuses(string why,string text) {
			long provNum=NewProvider();
			long patNum=NewPatient(provNum);
			SaveAll(Dictate(patNum,Planned(CROWN,"14")),provNum);
			long procNum=ProcNum(patNum,CROWN);
			ObservationItems observationItems=Dictate(patNum,Completed(CROWN,"14"),Planned(MOUTH));
			Assert.IsTrue(observationItems.ListItems.All(x => x.IsTicked));
			long procCatBefore=ProcedureCodes.GetProcCode(CROWN).ProcCat;
			try {
				switch(why) {
					case "permission":
						Fb2Db.LogInWith(EnumPermType.Setup);
						break;
					case "locked date":
						PrefT.UpdateString(PrefName.SecurityLockDate,POut.Date(DateTime.Today,false));
						break;
					case "preference":
						PrefT.UpdateBool(PrefName.AllowSettingProcsComplete,false);
						break;
					case "future appointment":
						Fb2Db.Execute("UPDATE procedurelog SET AptNum="+AppointmentT.CreateAppointment(patNum,DateTime.Today.AddDays(3),1,provNum).AptNum+" WHERE ProcNum="+procNum);
						observationItems.SetChartFacts(ChartFacts.Load(patNum));
						Assert.AreEqual(ObservationMark.OtherDate,observationItems.ListItems[0].Marks);
						observationItems.SetTicked(observationItems.ListItems[0].Id,true);
						break;
					case "locked procedure":
						Fb2Db.Execute("UPDATE procedurelog SET IsLocked=1 WHERE ProcNum="+procNum);
						break;
					case "hidden category":
						Fb2Db.Execute("UPDATE procedurecode SET ProcCat="+DefT.CreateDefinition(DefCat.ProcCodeCats,"Hidden for SCRIBE-4",isHidden:true).DefNum+" WHERE ProcCode='"+CROWN+"'");
						Cache.Refresh(InvalidType.ProcCodes,InvalidType.Defs);
						break;
				}
				string rowBefore=Rows("SELECT * FROM procedurelog WHERE ProcNum="+procNum);
				FakeUi fakeUi=new FakeUi();
				ObservationSaveResult result=Save(observationItems,provNum,fakeUi);
				Assert.AreEqual(1,result.CountSaved);
				Assert.AreEqual(1,result.CountFailed);
				StringAssert.StartsWith(observationItems.ListItems.Single().SaveError,text);
				Assert.IsFalse(observationItems.ListItems.Single().IsTicked);
				Assert.AreEqual(0,fakeUi.ListShown.Count+fakeUi.ListCompleted.Count,"The reason is on the line, not in a box.");
				Assert.AreEqual(rowBefore,Rows("SELECT * FROM procedurelog WHERE ProcNum="+procNum));
				Assert.AreEqual(CROWN+" TP; "+MOUTH+" TP",Statuses(patNum));
				//The Chart itself says the same.
				PatientData patientData=new PatientData();
				patientData.SetPatNum(patNum);
				patientData.FillIfNeeded(EnumPdTable.Patient);
				Assert.IsFalse(ProcStatusChange.CanChange(patientData,ProcStat.C,procNum,CROWN,CodeNum(CROWN),DateTime.MinValue,isCheckDb:true,isSilent:false,fakeUi));
				Assert.AreEqual(observationItems.ListItems.Single().SaveError,fakeUi.ListShown.Single());
			}
			finally {
				PrefT.UpdateString(PrefName.SecurityLockDate,"");
				PrefT.UpdateBool(PrefName.AllowSettingProcsComplete,true);
				Fb2Db.Execute("UPDATE procedurecode SET ProcCat="+procCatBefore+" WHERE ProcCode='"+CROWN+"'");
				Cache.Refresh(InvalidType.ProcCodes);
			}
		}

		///<summary>Another computer completed, deleted or changed the planned procedure after the list was made.</summary>
		[TestMethod]
		[DataRow("ProcStatus=2")]
		[DataRow("ProcStatus=6")]
		[DataRow("ToothNum='15'")]
		public void ChangedMeanwhile_NothingIsDone(string change) {
			long provNum=NewProvider();
			long patNum=NewPatient(provNum);
			SaveAll(Dictate(patNum,Planned(CROWN,"14"),Planned(FILLING_TWO,"3","MO")),provNum);
			//Before Add to Chart is pressed
			ObservationItems observationItems=Dictate(patNum,Completed(CROWN,"14"));
			Fb2Db.Execute("UPDATE procedurelog SET "+change+" WHERE ProcNum="+ProcNum(patNum,CROWN));
			string rowsBefore=GetAll(patNum);
			ObservationSaveResult result=Save(observationItems,provNum);
			Assert.AreEqual(0,result.CountSaved);
			Assert.AreEqual("The chart has changed. Look at this line again.",observationItems.ListItems.Single().SaveError);
			Assert.AreEqual(rowsBefore,GetAll(patNum));
			//While the lines before it are saved
			patNum=NewPatient(provNum);
			SaveAll(Dictate(patNum,Planned(CROWN,"14"),Planned(FILLING_TWO,"3","MO")),provNum);
			observationItems=Dictate(patNum,Completed(FILLING_TWO,"3","MO"),Completed(CROWN,"14"));
			long procNum=ProcNum(patNum,CROWN);
			FakeUi fakeUi=new FakeUi();
			fakeUi.ActionCompleted=() => Fb2Db.Execute("UPDATE procedurelog SET "+change+" WHERE ProcNum="+procNum);
			result=Save(observationItems,provNum,fakeUi);
			Assert.AreEqual(1,result.CountSaved);
			Assert.AreEqual("The planned procedure was completed, changed or deleted meanwhile. Look at this line again.",observationItems.ListItems.Single().SaveError);
			CollectionAssert.AreEqual(new[] { FILLING_TWO },fakeUi.ListCompleted);
			Assert.AreEqual("0",Fb2Db.Scalar("SELECT COUNT(*) FROM securitylog WHERE PatNum="+patNum+" AND PermType="+(int)EnumPermType.ProcComplCreate+" AND LogText LIKE '"+CROWN+"%'"));
		}

		///<summary>Two planned procedures match equally, and the one that was picked is gone: the other one is not completed in its place.</summary>
		[TestMethod]
		public void TheOnePickedIsGone_AnotherIsNotTaken() {
			long provNum=NewProvider();
			long patNum=NewPatient(provNum);
			SaveAll(Dictate(patNum,Planned(CROWN,"14")),provNum);
			long procNum=ProcNum(patNum,CROWN);
			ObservationItems observationItems=Dictate(patNum,Planned(CROWN,"14"));
			observationItems.SetTicked(observationItems.ListItems[0].Id,true);
			Assert.AreEqual(1,Save(observationItems,provNum).CountSaved);
			observationItems=Dictate(patNum,Completed(CROWN,"14"));
			Assert.AreEqual(ObservationMark.SeveralPlanned,observationItems.ListItems[0].Marks);
			observationItems.SetPlanned(observationItems.ListItems[0].Id,procNum);
			Assert.IsTrue(observationItems.ListItems[0].IsTicked);
			Fb2Db.Execute("UPDATE procedurelog SET ProcStatus=6 WHERE ProcNum="+procNum);
			Assert.AreEqual(0,Save(observationItems,provNum).CountSaved);
			Assert.AreEqual("The chart has changed. Look at this line again.",observationItems.ListItems[0].SaveError);
			Assert.AreEqual("0",Fb2Db.Scalar("SELECT COUNT(*) FROM procedurelog WHERE ProcStatus=2 AND PatNum="+patNum));
		}

		#region Only what was ticked when the button was pressed
		///<summary>Add to Chart reads the chart again, and another computer's change takes away the only mark of three lines, which then tick themselves: a planned crown, a completed
		///one, which would be a charge, and existing work. Nobody ticked them.</summary>
		[TestMethod]
		public void ALineThatTicksItselfUnderTheButton_IsNotSaved() {
			long provNum=NewProvider();
			long patNum=NewPatient(provNum);
			ObservationItems observationItems=Dictate(patNum,Planned(CROWN,"14"),Planned(CROWN,"14"),Planned(CROWN,"3"),Item("ExistingWork",CROWN,"5"));
			foreach(ObservationItem item in observationItems.ListItems) {
				observationItems.SetTicked(item.Id,true);
			}
			Assert.AreEqual(4,Save(observationItems,provNum).CountSaved);
			observationItems=Dictate(patNum,Completed(CROWN,"14"),Planned(CROWN,"3"),Item("ExistingWork",CROWN,"5"),Planned(MOUTH));
			Assert.AreEqual("SeveralPlanned/AlreadyPlanned/AlreadyOnChart/None",string.Join("/",observationItems.ListItems.Select(x => x.Marks)));
			Assert.AreEqual(MOUTH,ProcedureCodes.GetStringProcCode(observationItems.ListItems.Single(x => x.IsTicked).CodeNum));
			List<Procedure> listProcedures=Procedures.Refresh(patNum).OrderBy(x => x.ProcNum).ToList();
			foreach(Procedure procedure in new[] { listProcedures.First(x => x.ToothNum=="14"),listProcedures.Single(x => x.ToothNum=="3"),listProcedures.Single(x => x.ToothNum=="5") }) {
				Fb2Db.Execute("UPDATE procedurelog SET ProcStatus="+POut.Int((int)ProcStat.D)+" WHERE ProcNum="+procedure.ProcNum);
			}
			FakeUi fakeUi=new FakeUi();
			ObservationSaveResult result=Save(observationItems,provNum,fakeUi);
			Assert.AreEqual(1,result.CountSaved);
			Assert.AreEqual(0,result.CountFailed);
			Assert.AreEqual(0,fakeUi.ListCompleted.Count);
			Assert.AreEqual("0",Fb2Db.Scalar("SELECT COUNT(*) FROM procedurelog WHERE ProcStatus=2 AND PatNum="+patNum),"No charge that nobody ticked");
			Assert.AreEqual(CROWN+" TP; "+MOUTH+" TP",Statuses(patNum));
			Assert.AreEqual(3,observationItems.ListItems.Count,"They wait, to be seen.");
			ObservationItem itemAsked=observationItems.ListItems[0];
			Assert.AreEqual(ObservationMark.SeveralPlanned,itemAsked.Marks,"Which crown it was stays a question, though one is left.");
			observationItems.SetPlanned(itemAsked.Id,itemAsked.ListCandidates.Single().ProcNum);
			SaveAll(observationItems,provNum,fakeUi);
			CollectionAssert.AreEqual(new[] { CROWN },fakeUi.ListCompleted,"The next press is about them.");
		}

		///<summary>The first procedure is complete, its automation shows a window, and the user goes on in the list meanwhile.</summary>
		[TestMethod]
		public void LinesRemovedUntickedOrChangedUnderAPrompt_AreNotSaved() {
			long provNum=NewProvider();
			long patNum=NewPatient(provNum);
			SaveAll(Dictate(patNum,Planned(CROWN,"14"),Planned(CROWN,"15"),Planned(CROWN,"13"),Planned(FILLING_TWO,"3","MO"),Planned(MOUTH)),provNum);
			ObservationItems observationItems=Dictate(patNum,Completed(CROWN,"14",note:"shade A2"),Completed(CROWN,"15"),Completed(CROWN,"13"),Completed(FILLING_TWO,"3","MO"),Completed(MOUTH));
			List<int> listIds=observationItems.ListItems.Select(x => x.Id).ToList();
			FakeUi fakeUi=new FakeUi();
			fakeUi.ActionCompleted=() => {
				fakeUi.ActionCompleted=null;
				observationItems.Remove(listIds[1]);
				observationItems.SetTicked(listIds[2],false);
				observationItems.SetTooth(listIds[3],"4");
			};
			ObservationSaveResult result=Save(observationItems,provNum,fakeUi);
			CollectionAssert.AreEqual(new[] { CROWN,MOUTH },fakeUi.ListCompleted);
			Assert.AreEqual(2,result.CountSaved);
			Assert.AreEqual(2,result.ListProcNumsCompleted.Count);
			Assert.AreEqual(1,result.CountFailed,"The changed one, which is to be looked at");
			CollectionAssert.AreEqual(new[] { "#14 "+CROWN+", completed: shade A2" },result.ListNoteLines.ToArray());
			CollectionAssert.AreEqual(new[] { listIds[2],listIds[3] },observationItems.ListItems.Select(x => x.Id).ToArray());
			Assert.AreEqual("",observationItems.ListItems[0].SaveError);
			Assert.AreEqual("This line was changed while others were added. Look at it again.",observationItems.ListItems[1].SaveError);
			Assert.AreEqual("2",Fb2Db.Scalar("SELECT COUNT(*) FROM procedurelog WHERE ProcStatus=2 AND PatNum="+patNum));
		}

		///<summary>All of the list thrown away under a prompt of the first line, or the chart read again: what is on the chart is told, and the dictation is not taken in again.</summary>
		[TestMethod]
		[DataRow(true)]
		[DataRow(false)]
		public void WhatIsSaved_IsTold_WhateverHappensToTheList(bool isThrownAway) {
			long provNum=NewProvider();
			long patNum=NewPatient(provNum);
			SaveAll(Dictate(patNum,Planned(CROWN,"14"),Planned(CROWN,"15")),provNum);
			ObservationItems observationItems=Dictate(patNum,Completed(CROWN,"14",note:"shade A2"),Completed(CROWN,"15"));
			long jobNum=observationItems.ListItems[0].JobNum;
			FakeUi fakeUi=new FakeUi();
			fakeUi.ActionCompleted=() => {
				fakeUi.ActionCompleted=null;
				if(isThrownAway) {
					observationItems.Clear();
				}
				else {
					observationItems.SetChartFacts(ChartFacts.Load(patNum));
				}
				throw new InvalidOperationException("after");
			};
			ObservationSaveResult result=Save(observationItems,provNum,fakeUi);
			Assert.AreEqual(isThrownAway ? 1 : 2,result.CountSaved);
			Assert.AreEqual(result.CountSaved,result.ListProcNumsCompleted.Count);
			CollectionAssert.AreEqual(new[] { "#14 "+CROWN+", completed: shade A2" },result.ListNoteLines.ToArray());
			Assert.AreEqual("#14: set complete, but what follows it was not finished. Open the procedure and save it.",result.ListWarnings.Single());
			Assert.IsFalse(observationItems.HasPending);
			Assert.AreEqual(isThrownAway,observationItems.AddDraft(ReadDraft(Planned(CROWN,"13")),jobNum),"Not while it is in the list");
			observationItems.Clear();
			observationItems.AddDraft(ReadDraft(Planned(CROWN,"13")),jobNum);
			Assert.AreEqual(ObservationMark.AddedBefore,observationItems.ListItems.Single().Marks,"Some of it is on the chart: a person looks at the rest.");
			Assert.IsFalse(observationItems.ListItems.Single().IsTicked);
			Assert.AreEqual(result.CountSaved.ToString(CultureInfo.InvariantCulture),Fb2Db.Scalar("SELECT COUNT(*) FROM procedurelog WHERE ProcStatus=2 AND PatNum="+patNum));
		}

		///<summary>Under a prompt that comes before anything is changed (a plugin's), its own line is removed.</summary>
		[TestMethod]
		public void ALineRemovedBeforeItsOwnChange_IsNotDone() {
			long provNum=NewProvider();
			long patNum=NewPatient(provNum);
			SaveAll(Dictate(patNum,Planned(CROWN,"14"),Planned(CROWN,"15")),provNum);
			ObservationItems observationItems=Dictate(patNum,Completed(CROWN,"14"),Completed(CROWN,"15"));
			FakeUi fakeUi=new FakeUi();
			fakeUi.ActionChanging=x => {
				if(x.ToothNum=="14") {
					observationItems.Remove(observationItems.ListItems.Single(y => y.ToothNum=="14").Id);
				}
			};
			ObservationSaveResult result=Save(observationItems,provNum,fakeUi);
			Assert.AreEqual("1 0",result.CountSaved+" "+result.CountFailed);
			Assert.AreEqual(CROWN+" TP; "+CROWN+" C",Statuses(patNum));
			Assert.IsFalse(observationItems.HasPending);
		}
		#endregion Only what was ticked when the button was pressed

		[TestMethod]
		public void TwoPresses_OneCharge() {
			long provNum=NewProvider();
			long patNum=NewPatient(provNum);
			SaveAll(Dictate(patNum,Planned(CROWN,"14"),Planned(CROWN,"15")),provNum);
			ObservationItems observationItems=Dictate(patNum,Completed(CROWN,"14"),Completed(CROWN,"15"),Planned(MOUTH));
			FakeUi fakeUi=new FakeUi();
			int countPresses=0;
			//A window of the completion is open, and Add to Chart is pressed again.
			fakeUi.ActionChanging=x => {
				countPresses++;
				ObservationSaveResult resultSecond=Save(observationItems,provNum,fakeUi);
				Assert.AreEqual(0,resultSecond.CountSaved+resultSecond.CountFailed);
				Assert.AreEqual("They are being added already.",resultSecond.Error);
			};
			Assert.AreEqual(3,Save(observationItems,provNum,fakeUi).CountSaved);
			Assert.AreEqual(2,countPresses);
			Assert.AreEqual(0,Save(observationItems,provNum,fakeUi).CountSaved);
			Assert.AreEqual(CROWN+" C; "+CROWN+" C; "+MOUTH+" TP",Statuses(patNum));
			CollectionAssert.AreEqual(new[] { CROWN,CROWN },fakeUi.ListCompleted);
		}

		///<summary>Something fails after the procedure is complete: it is complete, with a warning, and is not tried again. Something fails before: it stays.</summary>
		[TestMethod]
		public void AFailure_BeforeAndAfterTheChange() {
			long provNum=NewProvider();
			long patNum=NewPatient(provNum);
			SaveAll(Dictate(patNum,Planned(CROWN,"14"),Planned(CROWN,"15")),provNum);
			ObservationItems observationItems=Dictate(patNum,Completed(CROWN,"14"),Completed(CROWN,"15"));
			FakeUi fakeUi=new FakeUi();
			fakeUi.ActionChanging=x => {
				if(x.ToothNum=="14") {
					throw new InvalidOperationException("before");
				}
			};
			fakeUi.ActionCompleted=() => throw new InvalidOperationException("after");
			ObservationSaveResult result=Save(observationItems,provNum,fakeUi);
			Assert.AreEqual(1,result.CountSaved);
			Assert.AreEqual(1,result.CountFailed);
			Assert.AreEqual("#15: set complete, but what follows it was not finished. Open the procedure and save it.",result.ListWarnings.Single());
			Assert.AreEqual("It could not be saved. Try again.",observationItems.ListItems.Single().SaveError);
			Assert.AreEqual("1",Fb2Db.Scalar("SELECT COUNT(*) FROM procedurelog WHERE ProcStatus=2 AND PatNum="+patNum));
			Assert.IsTrue(observationItems.SetTicked(observationItems.ListItems.Single().Id,true));
			SaveAll(observationItems,provNum);
			Assert.AreEqual("2",Fb2Db.Scalar("SELECT COUNT(*) FROM procedurelog WHERE ProcStatus=2 AND PatNum="+patNum));
		}

		///<summary>Existing work, findings and planned treatment are on the chart before anything is set complete.</summary>
		[TestMethod]
		public void CompletedComesLast() {
			long provNum=NewProvider();
			long patNum=NewPatient(provNum);
			SaveAll(Dictate(patNum,Planned(CROWN,"14")),provNum);
			ObservationItems observationItems=Dictate(patNum,Completed(CROWN,"14"),Planned(MOUTH),Item("Finding",FINDING,"19",words:"shade A2"),Item("ExistingWork",CROWN,"13"));
			string statuses="";
			FakeUi fakeUi=new FakeUi { ActionChanging=x => statuses=Statuses(patNum) };
			SaveAll(observationItems,provNum,fakeUi);
			Assert.AreEqual(CROWN+" TP; "+CROWN+" EO; "+FINDING+" Cn; "+MOUTH+" TP",statuses);
			Assert.AreEqual(CROWN+" C; "+CROWN+" EO; "+FINDING+" Cn; "+MOUTH+" TP",Statuses(patNum));
		}

		[TestMethod]
		public void WithoutTheChartsSide_NothingIsTried() {
			long provNum=NewProvider();
			long patNum=NewPatient(provNum);
			SaveAll(Dictate(patNum,Planned(CROWN,"14")),provNum);
			ObservationItems observationItems=Dictate(patNum,Completed(CROWN,"14"),Planned(MOUTH));
			Assert.ThrowsExactly<InvalidOperationException>(() => new ObservationSaver(provNum,DateTime.Today,UNIVERSAL).Save(observationItems));
			Assert.AreEqual(CROWN+" TP",Statuses(patNum));
		}
		#endregion Completed

		///<summary>What is asked with is the practice's, whoever is on the chart: byte for byte the same, and quickly made.</summary>
		[TestMethod]
		public void TheListsSent_HoldNothingOfThePatient() {
			long provNum=NewProvider();
			string before=JsonSerializer.Serialize(DictationDraftRequest.ForTreatment(TreatmentDraftLists.Load()).Context);
			PatientT.CreatePatient(lName:"Recognisable",fName:"Xaviera",priProvNum:provNum,birthDate:new DateTime(1980,1,1));
			System.Diagnostics.Stopwatch stopwatch=System.Diagnostics.Stopwatch.StartNew();
			TreatmentDraftLists lists=TreatmentDraftLists.Load();
			Console.WriteLine("Lists of "+lists.Context.ProcedureCodes!.Count+" codes, "+lists.CountCharacters+" characters, in "+stopwatch.ElapsedMilliseconds+" ms");
			string json=JsonSerializer.Serialize(DictationDraftRequest.ForTreatment(lists).Context);
			Assert.AreEqual(before,json);
			Assert.IsFalse(json.Contains("Recognisable",StringComparison.OrdinalIgnoreCase) || json.Contains("Xaviera",StringComparison.OrdinalIgnoreCase));
			Assert.IsTrue(lists.HasCode(CodeNum(CROWN)) && lists.HasPriority(_priorityNum) && lists.HasPrognosis(_prognosisNum));
			//Refreshed with the caches
			ProcedureCodeT.CreateProcCode("Y4199",treatmentArea:TreatmentArea.Tooth);
			Cache.Refresh(InvalidType.ProcCodes);
			Assert.IsTrue(TreatmentDraftLists.Load().HasCode(CodeNum("Y4199")));
		}
	}
}

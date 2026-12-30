// The made-up cases of AutomationCases.json: which automations happen for a trigger (Automations.IsMet), with every kind of condition.
// Each case has its own rows on the scratch database. The OpenPMS API can run the same file. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using UnitTestsCore;
using Crud=OpenPmsDentalBusiness.Crud;

namespace ODOPTSTests {
	[TestClass]
	public class AutomationCasesTests {
		private static readonly string[] _arrayTables=new[] { "automationcondition.AutomationConditionNum","automation.AutomationNum","sheet.SheetNum","disease.DiseaseNum","diseasedef.DiseaseDefNum",
			"medicationpat.MedicationPatNum","medication.MedicationNum","allergy.AllergyNum","allergydef.AllergyDefNum","labresult.LabResultNum","labpanel.LabPanelNum","patplan.PatPlanNum","inssub.InsSubNum",
			"insplan.PlanNum","carrier.CarrierNum","procedurelog.ProcNum","procedurecode.CodeNum","patient.PatNum","clinic.ClinicNum","definition.DefNum" };

		[TestInitialize]
		public void TestInitialize() {
			ScratchDb.Begin();
		}

		[TestMethod]
		public void EveryCase_HasTheAutomationsExpected() {
			using Stream stream=typeof(AutomationCasesTests).Assembly.GetManifestResourceStream("AutomationCases.json")!;
			using JsonDocument jsonDocument=JsonDocument.Parse(stream);
			List<string> listWrong=new List<string>();
			HashSet<string> hashSetNames=new HashSet<string>();
			HashSet<string> hashSetFields=new HashSet<string>();
			try {
				foreach(JsonElement jsonElement in jsonDocument.RootElement.GetProperty("Cases").EnumerateArray()) {
					string name=GetText(jsonElement,"Name")!;
					Assert.IsTrue(hashSetNames.Add(name),"Two cases have one name: "+name);
					hashSetFields.UnionWith(GetItems(jsonElement,"Automations").SelectMany(x => GetItems(x,"Conditions")).Select(x => GetText(x,"CompareField")!));
					string expected=string.Join(", ",jsonElement.GetProperty("Expected").EnumerateArray().Select(x => x.GetString()));
					string actual;
					try {
						actual=new AutomationCase(jsonElement).Run();
					}
					catch(Exception ex) when(ex is not UnitTestAssertException) {
						actual=ex.GetType().Name+" "+ex.Message+" "+ex.StackTrace!.Split('\n').FirstOrDefault(x => x.Contains("OpenPmsDentalBusiness"))?.Trim();
					}
					if(actual!=expected) {
						listWrong.Add(name+": expected ["+expected+"], is ["+actual+"]");
					}
				}
			}
			finally {
				PrefT.UpdateBool(PrefName.EasyNoClinics,true);
				RefreshCaches();
			}
			CollectionAssert.AreEquivalent(Array.Empty<string>(),Enum.GetNames<AutoCondField>().Where(x => !hashSetFields.Contains(x)).ToList(),"A condition without a case.");
			Assert.AreEqual("",string.Join("\r\n",listWrong));
		}

		private static void RefreshCaches() {
			Prefs.RefreshCache();
			Defs.RefreshCache();
			Clinics.RefreshCache();
			DiseaseDefs.RefreshCache();
			ProcedureCodes.RefreshCache();
			Automations.RefreshCache();
			AutomationConditions.RefreshCache();
		}

		private static string? GetText(JsonElement jsonElement,string name) {
			return jsonElement.TryGetProperty(name,out JsonElement jsonElementValue) ? jsonElementValue.GetString() : null;
		}

		private static IEnumerable<JsonElement> GetItems(JsonElement jsonElement,string name) {
			return jsonElement.TryGetProperty(name,out JsonElement jsonElementValue) ? jsonElementValue.EnumerateArray() : Enumerable.Empty<JsonElement>();
		}

		private static bool IsTrue(JsonElement jsonElement,string name,bool valueLeftOut=false) {
			return jsonElement.TryGetProperty(name,out JsonElement jsonElementValue) ? jsonElementValue.GetBoolean() : valueLeftOut;
		}

		///<summary>today, today-1d, today-17y, today-18y+1d; none or left out is no date.</summary>
		private static DateTime GetDay(JsonElement jsonElement,string name,string valueLeftOut="none") {
			string text=GetText(jsonElement,name)??valueLeftOut;
			if(text=="none") {
				return DateTime.MinValue;
			}
			Match match=Regex.Match(text,@"^today(?<years>[+-]\d+y)?(?<days>[+-]\d+d)?$");
			Assert.IsTrue(match.Success,"Not a day: "+text);
			int GetNumber(string group) {
				return match.Groups[group].Success ? int.Parse(match.Groups[group].Value.TrimEnd('y','d'),NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture) : 0;
			}
			return DateTime.Today.AddYears(GetNumber("years")).AddDays(GetNumber("days"));
		}

		///<summary>One case: its rows, the trigger, and the names of the automations that are met.</summary>
		private sealed class AutomationCase {
			private readonly JsonElement _jsonElement;
			private readonly Dictionary<string,long> _dictClinics=new Dictionary<string,long>();
			private readonly Dictionary<string,long> _dictNumbers=new Dictionary<string,long>();
			private long _patNum;

			public AutomationCase(JsonElement jsonElement) {
				_jsonElement=jsonElement;
			}

			public string Run() {
				Dictionary<string,long> dictLast=_arrayTables.ToDictionary(x => x,x => PIn.Long(DataCore.GetScalar("SELECT COALESCE(MAX("+x.Split('.')[1]+"),0) FROM "+x.Split('.')[0])));
				try {
					Insert();
					EnumAutomationTrigger automationTrigger=Enum.Parse<EnumAutomationTrigger>(GetText(_jsonElement,"Trigger")!);
					List<string>? listProcCodes=_jsonElement.TryGetProperty("ProcCodes",out JsonElement _) ? GetItems(_jsonElement,"ProcCodes").Select(x => x.GetString()!).ToList() : null;
					object? triggerObj=GetTriggerObj();
					return string.Join(", ",Automations.GetDeepCopy().OrderBy(x => x.AutomationNum).Where(x => Automations.IsMet(x,automationTrigger,listProcCodes,_patNum,triggerObj)).Select(x => x.Description));
				}
				finally {
					foreach(string table in _arrayTables) {
						DataCore.NonQ("DELETE FROM "+table.Split('.')[0]+" WHERE "+table.Split('.')[1]+">"+dictLast[table]);
					}
				}
			}

			///<summary>What the callers hand over: the prescriptions written, or the lines of the claim.</summary>
			private object? GetTriggerObj() {
				bool hasControlledWithoutRx=IsTrue(_jsonElement,"HasControlledWithoutRx");
				if(hasControlledWithoutRx || _jsonElement.TryGetProperty("Prescriptions",out JsonElement _)) {
					List<RxPat> listRxPats=GetItems(_jsonElement,"Prescriptions").Select(x => new RxPat { PatNum=_patNum,IsProcRequired=IsTrue(x,"IsProcRequired"),IsControlled=IsTrue(x,"IsControlled"),
						PatientInstruction=GetText(x,"PatientInstruction") }).ToList();
					if(hasControlledWithoutRx) {
						listRxPats.Add(new RxPat { PatNum=_patNum,IsControlled=true });
					}
					return listRxPats;
				}
				if(_jsonElement.TryGetProperty("ClaimProcCodes",out JsonElement _)) {
					return GetItems(_jsonElement,"ClaimProcCodes").Select(x => new ClaimProc { PatNum=_patNum,ProcNum=InsertProcedure(x.GetString()!) }).ToList();
				}
				return null;
			}

			private void Insert() {
				PrefT.UpdateBool(PrefName.EasyNoClinics,!_jsonElement.TryGetProperty("Clinics",out JsonElement _));
				foreach(JsonElement clinic in GetItems(_jsonElement,"Clinics").Concat(GetItems(_jsonElement,"ClinicsBefore"))) {
					_dictClinics.Add(clinic.GetString()!,Crud.ClinicCrud.Insert(new Clinic { Description=clinic.GetString(),Abbr=clinic.GetString() }));
				}
				InsertPatient();
				foreach(JsonElement sheet in GetItems(_jsonElement,"Sheets")) {
					Crud.SheetCrud.Insert(new Sheet { PatNum=IsTrue(sheet,"IsOtherPatient") ? _patNum+1000 : _patNum,Description=GetText(sheet,"Description"),DateTimeSheet=GetDay(sheet,"Day","today").AddHours(1),
						IsDeleted=IsTrue(sheet,"IsDeleted") });
				}
				foreach(JsonElement problem in GetItems(_jsonElement,"Problems")) {
					long diseaseDefNum=Crud.DiseaseDefCrud.Insert(new DiseaseDef { DiseaseName=GetText(problem,"Name"),IsHidden=IsTrue(problem,"IsHidden") });
					Crud.DiseaseCrud.Insert(new Disease { PatNum=_patNum,DiseaseDefNum=diseaseDefNum,ProbStatus=Enum.Parse<ProblemStatus>(GetText(problem,"ProbStatus")??"Active") });
				}
				foreach(JsonElement medication in GetItems(_jsonElement,"Medications")) {
					string? name=GetText(medication,"Name");
					long medicationNum=name==null ? 0 : Crud.MedicationCrud.Insert(new Medication { MedName=name });
					Crud.MedicationPatCrud.Insert(new MedicationPat { PatNum=_patNum,MedicationNum=medicationNum,MedDescript=GetText(medication,"MedDescript"),DateStop=GetDay(medication,"DateStop") });
				}
				foreach(JsonElement allergy in GetItems(_jsonElement,"Allergies")) {
					long allergyDefNum=Crud.AllergyDefCrud.Insert(new AllergyDef { Description=GetText(allergy,"Name") });
					Crud.AllergyCrud.Insert(new Allergy { PatNum=_patNum,AllergyDefNum=allergyDefNum,StatusIsActive=IsTrue(allergy,"IsActive",valueLeftOut:true) });
				}
				foreach(JsonElement labResult in GetItems(_jsonElement,"LabResults")) {
					Crud.LabResultCrud.Insert(new LabResult { LabPanelNum=Crud.LabPanelCrud.Insert(new LabPanel { PatNum=_patNum }),TestName=GetText(labResult,"TestName") });
				}
				foreach(JsonElement plan in GetItems(_jsonElement,"Plans")) {
					long planNum=InsertPlan(plan);
					long insSubNum=Crud.InsSubCrud.Insert(new InsSub { PlanNum=planNum,Subscriber=_patNum,SubscriberID="0101",DateEffective=GetDay(plan,"DateEffective"),DateTerm=GetDay(plan,"DateTerm") });
					Crud.PatPlanCrud.Insert(new PatPlan { PatNum=_patNum,InsSubNum=insSubNum,Ordinal=plan.GetProperty("Ordinal").GetByte() });
				}
				foreach(JsonElement plan in GetItems(_jsonElement,"OtherPlans")) {
					InsertPlan(plan);
				}
				foreach(JsonElement procedure in GetItems(_jsonElement,"Procedures")) {
					InsertProcedure(GetText(procedure,"ProcCode")!,procedure);
				}
				foreach(JsonElement automation in GetItems(_jsonElement,"Automations")) {
					long automationNum=Crud.AutomationCrud.Insert(new Automation { Description=GetText(automation,"Name"),Autotrigger=Enum.Parse<EnumAutomationTrigger>(GetText(automation,"Trigger")!),
						ProcCodes=GetText(automation,"ProcCodes")??"",AutoAction=AutomationAction.PopUp,MessageContent="Synthetic" });
					foreach(JsonElement condition in GetItems(automation,"Conditions")) {
						string compareString=Regex.Replace(GetText(condition,"CompareString")??"",@"\{(.+?)\}",x => _dictNumbers[x.Groups[1].Value].ToString(CultureInfo.InvariantCulture));
						Crud.AutomationConditionCrud.Insert(new AutomationCondition { AutomationNum=automationNum,CompareField=Enum.Parse<AutoCondField>(GetText(condition,"CompareField")!),
							Comparison=Enum.Parse<AutoCondComparison>(GetText(condition,"Comparison")!),CompareString=compareString });
					}
				}
				RefreshCaches();
			}

			private void InsertPatient() {
				Patient patient=new Patient { LName="Synthetic",FName="Case",Birthdate=DateTime.Today.AddYears(-30),Gender=PatientGender.Female };
				string? billingType="Standard Account";
				if(_jsonElement.TryGetProperty("Patient",out JsonElement jsonElementPatient)) {
					patient.Birthdate=GetDay(jsonElementPatient,"Birthdate","today-30y");
					patient.Gender=Enum.Parse<PatientGender>(GetText(jsonElementPatient,"Gender")??"Female");
					patient.ClinicNum=_dictClinics.GetValueOrDefault(GetText(jsonElementPatient,"Clinic")??"");
					billingType=jsonElementPatient.TryGetProperty("BillingType",out JsonElement _) ? GetText(jsonElementPatient,"BillingType") : billingType;
				}
				patient.BillingType=billingType==null ? 9999999 : Crud.DefCrud.Insert(new Def { Category=DefCat.BillingTypes,ItemName=billingType,ItemOrder=900,ItemValue="" });
				_patNum=Crud.PatientCrud.Insert(patient);
			}

			private long InsertPlan(JsonElement plan) {
				string carrier=GetText(plan,"Carrier")!;
				if(!_dictNumbers.ContainsKey(carrier)) {
					_dictNumbers.Add(carrier,Crud.CarrierCrud.Insert(new Carrier { CarrierName=carrier }));
				}
				long planNum=Crud.InsPlanCrud.Insert(new InsPlan { CarrierNum=_dictNumbers[carrier] });
				_dictNumbers.Add(GetText(plan,"Plan")!,planNum);
				return planNum;
			}

			private long InsertProcedure(string procCode,JsonElement? jsonElement=null) {
				long codeNum=PIn.Long(DataCore.GetScalar("SELECT COALESCE(MAX(CodeNum),0) FROM procedurecode WHERE ProcCode='"+POut.String(procCode)+"'"));
				if(codeNum==0) {
					codeNum=Crud.ProcedureCodeCrud.Insert(new ProcedureCode { ProcCode=procCode,Descript="Synthetic",AbbrDesc="Synthetic" });
				}
				Procedure procedure=new Procedure { PatNum=_patNum,CodeNum=codeNum,ProcStatus=ProcStat.C,ProcDate=DateTime.Today,DateComplete=DateTime.Today };
				if(jsonElement!=null) {
					procedure.ProcStatus=Enum.Parse<ProcStat>(GetText(jsonElement.Value,"ProcStatus")??"C");
					procedure.ProcDate=GetDay(jsonElement.Value,"ProcDate","today");
					procedure.DateComplete=GetDay(jsonElement.Value,"DateComplete","today");
					procedure.ClinicNum=_dictClinics.GetValueOrDefault(GetText(jsonElement.Value,"Clinic")??"");
				}
				return Crud.ProcedureCrud.Insert(procedure);
			}
		}
	}
}

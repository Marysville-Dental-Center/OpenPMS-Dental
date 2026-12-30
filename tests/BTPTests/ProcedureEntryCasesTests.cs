// READS-TP (docs/port-notes/READS-TP.md, "The buttons"): the made-up cases of ProcedureEntryCases.json, through the program's own code: which provider, clinic, place of service, codes and fee a new procedure gets when only
// what was entered is known. The OpenPMS API runs the same file, so that both give the same. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BTPTests {
	[TestClass]
	public class ProcedureEntryCasesTests {
		private readonly Dictionary<string,long> _dictFeeScheds=new Dictionary<string,long> { [""]=0 };
		private readonly Dictionary<string,long> _dictProviders=new Dictionary<string,long> { [""]=0 };
		private readonly Dictionary<string,long> _dictClinics=new Dictionary<string,long> { [""]=0 };
		private readonly Dictionary<string,long> _dictSites=new Dictionary<string,long> { [""]=0 };
		private readonly Dictionary<string,string> _dictPrefsBefore=new Dictionary<string,string>();
		private JsonObject _file=new JsonObject();

		[TestMethod]
		public void EveryCase_GivesWhatIsExpected() {
			TpDb.Begin();
			using Stream stream=typeof(ProcedureEntryCasesTests).Assembly.GetManifestResourceStream("ProcedureEntryCases.json")!;
			_file=JsonNode.Parse(stream)!.AsObject();
			Userod userod=Security.CurUser;
			List<string> listWrong=new List<string>();
			int count=0;
			try {
				MakePractice(_file["Practice"]!.AsObject());
				foreach(JsonObject jsonObjectCase in _file["Cases"]!.AsArray().Select(x => x!.AsObject())) {
					string wayOfCase=GetText(GetEntry(jsonObjectCase),"Way");
					foreach(string way in wayOfCase=="Both" ? new[] { "TreatmentPlan","Chart" } : new[] { wayOfCase }) {
						count++;
						string expected=jsonObjectCase["Expected"]!.ToJsonString();
						string actual;
						try {
							actual=Run(jsonObjectCase,way,count).ToJsonString();
						}
						catch(Exception ex) {
							actual=new JsonObject { ["Error"]=ex.GetType().Name }.ToJsonString();
						}
						finally {
							Security.CurUser=userod;
						}
						if(actual!=expected) {
							listWrong.Add(GetText(jsonObjectCase,"Name")+" ("+way+")"+"\r\nexpected "+expected+"\r\nis       "+actual);
						}
					}
				}
			}
			finally {
				TakePracticeAway();
			}
			Assert.IsTrue(count>150,count.ToString());
			Assert.AreEqual("",string.Join("\r\n",listWrong));
		}

		#region The practice
		private void MakePractice(JsonObject practice) {
			foreach(JsonObject x in GetRows(practice,"FeeSchedules")) {
				_dictFeeScheds.Add(GetText(x,"Name"),FeeSchedT.CreateFeeSched(FeeScheduleType.Normal,"Entry"+GetText(x,"Name"),isGlobal:IsTrue(x,"Global")));
			}
			foreach(JsonObject x in GetRows(practice,"Providers")) {
				string name=GetText(x,"Name");
				if(IsTrue(x,"Missing")) {
					_dictProviders.Add(name,99000001);
					continue;
				}
				_dictProviders.Add(name,ProviderT.CreateProvider("Zq"+name,"Synthetic","Entry"+name,_dictFeeScheds[GetText(x,"FeeSchedule")],isSecondary:IsTrue(x,"Hygienist"),isHidden:IsTrue(x,"Hidden")));
				if(IsTrue(x,"EhrKey")) {
					EhrProvKeys.Insert(new EhrProvKey { LName="Entry"+name,FName="Synthetic",ProvKey="",Notes="" });
				}
			}
			foreach(JsonObject x in GetRows(practice,"Clinics")) {
				Clinic clinic=ClinicT.CreateClinic("Entry "+GetText(x,"Name"));
				clinic.DefaultProv=_dictProviders[GetText(x,"DefaultProvider")];
				clinic.DefaultPlaceService=Enum.Parse<PlaceOfService>(GetText(x,"PlaceService"));
				Clinics.Update(clinic);
				_dictClinics.Add(GetText(x,"Name"),clinic.ClinicNum);
			}
			Clinics.RefreshCache();
			foreach(string site in practice["Sites"]!.AsArray().Select(x => (string)x!)) {
				_dictSites.Add(site,Sites.Insert(new Site { Description=site,Note="" }));
			}
			Sites.RefreshCache();
			foreach(JsonObject x in GetRows(practice,"Codes")) {
				ProcedureCodeT.CreateProcCode(GetText(x,"Code"),treatmentArea:TreatmentArea.Mouth,descript:"Synthetic code for entry",abbrDesc:"Entry",isHygiene:IsTrue(x,"Hygiene"),medicalCode:GetText(x,"MedicalCode"),
					provNumDefault:_dictProviders[GetText(x,"OwnProvider")],baseUnits:(int?)x["BaseUnits"]??0,revenueCodeDefault:GetText(x,"RevenueCode"),diagnosticCodes:GetText(x,"DiagnosticCodes"));
			}
			foreach(JsonObject x in GetRows(practice,"Fees")) {
				Fees.Insert(new Fee { FeeSched=_dictFeeScheds[GetText(x,"Schedule")],CodeNum=GetCodeNum(GetText(x,"Code")),Amount=(double)x["Amount"]!,ClinicNum=_dictClinics[GetText(x,"Clinic")],
					ProvNum=_dictProviders[GetText(x,"Provider")],DateEffective=x["FromDay"]==null ? DateTime.MinValue : GetDay(x,"FromDay") });
			}
		}

		private void SetPreferences(JsonObject preferences) {
			foreach(KeyValuePair<string,JsonNode?> keyValuePair in preferences) {
				string value=(string)keyValuePair.Value!;
				value=keyValuePair.Key==nameof(PrefName.PracticeDefaultProv) ? _dictProviders[value].ToString()
					: keyValuePair.Key==nameof(PrefName.DefaultProcedurePlaceService) ? ((int)Enum.Parse<PlaceOfService>(value)).ToString() : value;
				_dictPrefsBefore.TryAdd(keyValuePair.Key,Prefs.GetPref(keyValuePair.Key).ValueString);
				Prefs.UpdateRaw(keyValuePair.Key,value);
			}
			Prefs.RefreshCache();
		}

		///<summary>The other tests of this database are to find no clinic and no provider more than before.</summary>
		private void TakePracticeAway() {
			foreach(KeyValuePair<string,string> keyValuePair in _dictPrefsBefore) {
				Prefs.UpdateRaw(keyValuePair.Key,keyValuePair.Value);
			}
			DataCore.NonQ("DELETE FROM clinic WHERE Description LIKE 'Entry %'");
			DataCore.NonQ("DELETE FROM provider WHERE Abbr LIKE 'Zq%'");
			DataCore.NonQ("DELETE FROM ehrprovkey WHERE LName LIKE 'Entry%'");
			Prefs.RefreshCache();
			Clinics.RefreshCache();
			Providers.RefreshCache();
		}
		#endregion The practice

		#region A case
		private JsonObject Run(JsonObject jsonObjectCase,string way,int number) {
			SetPreferences(_file["Practice"]!["Preferences"]!.AsObject());
			if(jsonObjectCase["Preferences"]!=null) {
				SetPreferences(jsonObjectCase["Preferences"]!.AsObject());
			}
			JsonObject patientOfCase=WithUsual(jsonObjectCase,"Patient");
			Patient patient=PatientT.CreatePatient(number.ToString(),_dictProviders[GetText(patientOfCase,"Primary")],_dictClinics[GetText(patientOfCase,"Clinic")],lName:"Entry",fName:"Synthetic",
				secProvNum:_dictProviders[GetText(patientOfCase,"Secondary")]);
			Patient patientOld=patient.Copy();
			patient.FeeSched=_dictFeeScheds[GetText(patientOfCase,"FeeSchedule")];
			patient.SiteNum=_dictSites[GetText(patientOfCase,"Site")];
			Patients.Update(patient,patientOld);
			foreach(JsonObject x in GetRows(jsonObjectCase,"Visits")) {
				AppointmentT.CreateAppointment(patient.PatNum,GetDay(x,"Day").AddHours((int)x["Hour"]!),0,_dictProviders[GetText(x,"Provider")],_dictProviders[GetText(x,"Hygienist")],clinicNum:_dictClinics[GetText(x,"Clinic")],
					aptStatus:Enum.Parse<ApptStatus>(GetText(x,"Status")));
				if(GetText(x,"Provider")=="") {//the program itself never makes one without; an old or imported row can be so
					DataCore.NonQ("UPDATE appointment SET ProvNum=0 WHERE PatNum="+POut.Long(patient.PatNum));
				}
			}
			byte ordinal=0;
			foreach(JsonObject x in GetRows(jsonObjectCase,"Coverage")) {
				ordinal++;
				InsPlan insPlan=InsPlanT.CreateInsPlan(CarrierT.CreateCarrier("Entry carrier").CarrierNum,feeSched:_dictFeeScheds[GetText(x,"FeeSchedule")],isMedical:IsTrue(x,"Medical"),planType:GetText(x,"PlanType"));
				if(GetText(x,"ExclusionFeeRule")!="") {
					insPlan.ExclusionFeeRule=Enum.Parse<ExclusionRule>(GetText(x,"ExclusionFeeRule"));
					InsPlans.Update(insPlan);
				}
				foreach(string code in new[] { "Z7201","Z7202","Z7204","Z7206" }) {
					BenefitT.CreatePercentForProc(insPlan.PlanNum,GetCodeNum(code),50);
				}
				if(GetText(x,"Excluded")!="") {
					BenefitT.CreateExclusion(insPlan.PlanNum,GetCodeNum(GetText(x,"Excluded")));
				}
				PatPlanT.CreatePatPlan(ordinal,patient.PatNum,InsSubT.CreateInsSub(patient.PatNum,insPlan.PlanNum).InsSubNum);
			}
			if(jsonObjectCase["DiscountPlan"] is JsonObject discountPlan) {
				DiscountPlanSubT.CreateDiscountPlanSub(patient.PatNum,DiscountPlanT.CreateDiscountPlan("Entry plan",feeSchedNum:_dictFeeScheds[GetText(discountPlan,"FeeSchedule")],examFreqLimit:(int?)discountPlan["ExamLimit"]??-1)
					.DiscountPlanNum,discountPlan["FromDay"]==null ? DateTime.MinValue : GetDay(discountPlan,"FromDay"));
			}
			foreach(string code in (jsonObjectCase["CompletedToday"]?.AsArray()??new JsonArray()).Select(x => (string)x!)) {
				Procedures.Insert(new Procedure { PatNum=patient.PatNum,CodeNum=GetCodeNum(code),ProcStatus=ProcStat.C,DateTP=DateTime.Today,ProcDate=DateTime.Today,ProvNum=patient.PriProv,Note="" });
			}
			JsonObject entry=GetEntry(jsonObjectCase);
			if(GetText(entry,"User")!="") {
				Security.CurUser=Security.CurUser.Copy();
				Security.CurUser.ProvNum=_dictProviders[GetText(entry,"User")];
			}
			long codeNum=GetCodeNum(GetText(entry,"Code"));
			DateTime dateTP=GetDay(entry,"Day");
			if(way=="Chart") {
				EnterInChart(patient.PatNum,codeNum,dateTP,Enum.Parse<ProcStat>(GetText(entry,"Status")));
			}
			else if(way=="Appointment") {
				JsonObject shown=entry["Shown"]!.AsObject();
				EnterInAppointment(new Appointment { PatNum=patient.PatNum,AptStatus=ApptStatus.Scheduled,AptDateTime=GetDay(entry,"AptDay").AddHours(9),ProvNum=_dictProviders[GetText(shown,"Provider")],
					ProvHyg=_dictProviders[GetText(shown,"Hygienist")],ClinicNum=_dictClinics[GetText(shown,"Clinic")] },codeNum);
			}
			else {
				ProcAddHelper.AddToActivePlan(patient.PatNum,0,new List<ProcAddEntry> { new ProcAddEntry { CodeNum=codeNum } },0,dateTP);
			}
			return ToExpected(Procedures.Refresh(patient.PatNum).OrderBy(x => x.ProcNum).Last());
		}

		///<summary>As the Chart (through the OpenPMS API) and dictation enter one: the status comes with the entry, and is not on the row yet.</summary>
		private static void EnterInChart(long patNum,long codeNum,DateTime dateTP,ProcStat procStat) {
			PatientData patientData=new PatientData();
			patientData.SetPatNum(patNum);
			patientData.FillIfNeeded(EnumPdTable.Patient,EnumPdTable.InsSub,EnumPdTable.InsPlan,EnumPdTable.PatPlan,EnumPdTable.Benefit,EnumPdTable.ClaimProcHist,EnumPdTable.Appointment,EnumPdTable.Procedure);
			List<SubstitutionLink> listSubstitutionLinks=SubstitutionLinks.GetAllForPlans(patientData.ListInsPlans);
			List<Fee> listFees=Fees.GetListFromObjects(new List<ProcedureCode> { ProcedureCodes.GetProcCode(codeNum) },null,null,patientData.Patient.PriProv,patientData.Patient.SecProv,patientData.Patient.FeeSched,patientData.ListInsPlans,
				new List<long> { patientData.Patient.ClinicNum },patientData.ListAppointments,listSubstitutionLinks,DiscountPlanSubs.GetDiscountPlanNumForPat(patNum));
			List<ClaimProc> listClaimProcs=new List<ClaimProc>();
			List<ClaimProcHist> listClaimProcHistsLoop=new List<ClaimProcHist>();
			Assert.IsTrue(ChartModules.AddProcHelper(new Procedure { CodeNum=codeNum,DateTP=dateTP },listFees,patientData,procStat,null,TreatPlans.GetAllCurrentForPat(patNum),listSubstitutionLinks,0,new List<long>(),
				ref listClaimProcs,ref listClaimProcHistsLoop,0,0));
		}

		///<summary>As Quick Add of Edit Appointment enters one (ApptEdit.QuickAddProcs).</summary>
		private static void EnterInAppointment(Appointment appointment,long codeNum) {
			PatientData patientData=new PatientData();
			patientData.SetPatNum(appointment.PatNum);
			patientData.FillIfNeeded(EnumPdTable.Patient,EnumPdTable.InsSub,EnumPdTable.InsPlan,EnumPdTable.PatPlan);
			List<Fee> listFees=Fees.GetListFromObjects(new List<ProcedureCode> { ProcedureCodes.GetProcCode(codeNum) },null,new List<long> { appointment.ProvNum,appointment.ProvHyg },patientData.Patient.PriProv,
				patientData.Patient.SecProv,patientData.Patient.FeeSched,patientData.ListInsPlans,new List<long> { appointment.ClinicNum },null,SubstitutionLinks.GetAllForPlans(patientData.ListInsPlans),
				DiscountPlanSubs.GetDiscountPlanNumForPat(appointment.PatNum,appointment.AptDateTime));
			Procedures.Insert(Procedures.ConstructProcedureForAppt(codeNum,appointment,patientData.Patient,patientData.ListPatPlans,patientData.ListInsPlans,patientData.ListInsSubs,listFees));
		}

		private JsonObject ToExpected(Procedure procedure) {
			return new JsonObject { ["Provider"]=GetName(_dictProviders,procedure.ProvNum),["Clinic"]=GetName(_dictClinics,procedure.ClinicNum),["PlaceService"]=procedure.PlaceService.ToString(),["MedicalCode"]=procedure.MedicalCode,
				["ProcFee"]=procedure.ProcFee,["DiscountPlanAmt"]=procedure.DiscountPlanAmt,["BaseUnits"]=procedure.BaseUnits,["UnitQty"]=procedure.UnitQty,["RevCode"]=procedure.RevCode,
				["DiagnosticCodes"]=new JsonArray(new[] { procedure.DiagnosticCode,procedure.DiagnosticCode2,procedure.DiagnosticCode3,procedure.DiagnosticCode4 }.Where(x => !string.IsNullOrEmpty(x))
					.Select(x => (JsonNode)JsonValue.Create(x)!).ToArray()),
				["IcdVersion"]=(int)procedure.IcdVersion,
				["ProcDay"]=procedure.ProcDate.Year<1880 ? null : JsonValue.Create((procedure.ProcDate.Date-DateTime.Today).Days),["Site"]=GetName(_dictSites,procedure.SiteNum),["IsCpoe"]=procedure.IsCpoe };
		}
		#endregion A case

		#region Out of the file
		private JsonObject GetEntry(JsonObject jsonObjectCase) {
			return WithUsual(jsonObjectCase,"Entry");
		}

		private JsonObject WithUsual(JsonObject jsonObjectCase,string name) {
			JsonObject jsonObject=_file["Usual"]![name]!.DeepClone().AsObject();
			foreach(KeyValuePair<string,JsonNode?> keyValuePair in jsonObjectCase[name]?.AsObject()??new JsonObject()) {
				Assert.IsTrue(jsonObject.ContainsKey(keyValuePair.Key),keyValuePair.Key);
				jsonObject[keyValuePair.Key]=keyValuePair.Value!.DeepClone();
			}
			return jsonObject;
		}

		private static IEnumerable<JsonObject> GetRows(JsonObject jsonObject,string name) {
			return (jsonObject[name]?.AsArray()??new JsonArray()).Select(x => x!.AsObject());
		}

		private static string GetText(JsonObject jsonObject,string name) {
			return (string?)jsonObject[name]??"";
		}

		private static bool IsTrue(JsonObject jsonObject,string name) {
			return (bool?)jsonObject[name]??false;
		}

		private static DateTime GetDay(JsonObject jsonObject,string name) {
			return DateTime.Today.AddDays((int)jsonObject[name]!);
		}

		private static string GetName(Dictionary<string,long> dictionary,long key) {
			return dictionary.Where(x => x.Value==key).Select(x => x.Key).FirstOrDefault()??"number "+key;
		}

		private static long GetCodeNum(string procCode) {
			return ProcedureCodes.GetCodeNum(procCode);
		}
		#endregion Out of the file
	}
}

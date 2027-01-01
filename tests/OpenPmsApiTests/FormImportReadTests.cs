// READS-FORMS (docs/port-notes/READS-FORMS.md, section 9): the window that imports a filled form, with the patient's records from a scratch database and from the stand-in of the API: the same rows; a birth date and a
// number that the user may not see; and no answer. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using BPROCTests;
using DataConnectionBase;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Api.Rows;
using static OpenPmsApi.Tests.ListWindowRig;
using Allergy=OpenPmsDentalBusiness.Allergy;
using AllergyDef=OpenPmsDentalBusiness.AllergyDef;
using Carrier=OpenPmsDentalBusiness.Carrier;
using Crud=OpenPmsDentalBusiness.Crud;
using EForm=OpenPmsDentalBusiness.EForm;
using EFormField=OpenPmsDentalBusiness.EFormField;
using Employer=OpenPmsDentalBusiness.Employer;
using InsPending=OpenPmsDentalBusiness.InsPending;
using InsPlan=OpenPmsDentalBusiness.InsPlan;
using InsSub=OpenPmsDentalBusiness.InsSub;
using PatField=OpenPmsDentalBusiness.PatField;
using PatFieldDef=OpenPmsDentalBusiness.PatFieldDef;
using Patient=OpenPmsDentalBusiness.Patient;
using PatientNote=OpenPmsDentalBusiness.PatientNote;
using PatPlan=OpenPmsDentalBusiness.PatPlan;
using RefAttach=OpenPmsDentalBusiness.RefAttach;
using Referral=OpenPmsDentalBusiness.Referral;
using Sheet=OpenPmsDentalBusiness.Sheet;
using SheetField=OpenPmsDentalBusiness.SheetField;
using Vitalsign=OpenPmsDentalBusiness.Vitalsign;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class FormImportReadTests {
		private const BindingFlags MEMBER=BindingFlags.Instance|BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public;
		private const long FORM_NUM=71;
		private static readonly string _dbName=ScratchDb.NewName();
		private static string? _skipReason;
		private static string _folderTemp="";
		private static Patient _patient=null!;
		private static Patient _patientMember=null!;
		private static Patient _patientOutside=null!;
		private static PatPlan _patPlan=null!;
		private static InsSub _insSub=null!;
		private static InsPlan _insPlan=null!;
		private static Carrier _carrier=null!;
		private static Referral _referral=null!;
		private static PatField _patField=null!;
		private static Vitalsign _vitalsign=null!;
		private static InsPending _insPending=null!;

		#region The practice
		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			_skipReason=ScratchDb.GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			if(!Prefs.DictIsNull()) {
				Prefs.ClearCache();
			}
			_folderTemp=Directory.CreateTempSubdirectory("OpmsFormImport").FullName;
			LocalWindowSizes.PathOverride=Path.Combine(_folderTemp,"WindowSizes.txt");//not this computer's own
			ScratchDb.Create(_dbName);
			_patient=AddPatient("Alex",0,x => { x.Birthdate=new DateTime(1984,10,12);x.SSN="000001234";x.Address="1 Sample St";x.City="Testville";x.State="CA";x.Zip="90001";x.HmPhone="(555)555-0101";
				x.Email="alex@example.com";x.WkPhone="(555)555-0102"; });
			_patientMember=AddPatient("Robin",_patient.PatNum,x => x.Address="2 Other St");
			_patientOutside=AddPatient("Kim",0,_ => { });
			PatientNotes.Refresh(_patient.PatNum,_patient.PatNum);
			DataCore.NonQ("UPDATE patientnote SET ICEName='Robin Sample',ICEPhone='(555)555-0109' WHERE PatNum="+_patient.PatNum);
			_carrier=new Carrier { CarrierName="Sample Dental",Phone="(555)555-0199" };
			_carrier.CarrierNum=Crud.CarrierCrud.Insert(_carrier);
			long employerNum=Crud.EmployerCrud.Insert(new Employer { EmpName="Sample Works" });
			_insPlan=new InsPlan { CarrierNum=_carrier.CarrierNum,EmployerNum=employerNum,GroupName="Sample group",GroupNum="G-1",PlanType="" };
			_insPlan.PlanNum=Crud.InsPlanCrud.Insert(_insPlan);
			_insSub=new InsSub { PlanNum=_insPlan.PlanNum,Subscriber=_patientOutside.PatNum,SubscriberID="ID1" };
			_insSub.InsSubNum=Crud.InsSubCrud.Insert(_insSub);
			_patPlan=new PatPlan { PatNum=_patient.PatNum,InsSubNum=_insSub.InsSubNum,Ordinal=1,Relationship=Relat.Child };
			_patPlan.PatPlanNum=Crud.PatPlanCrud.Insert(_patPlan);
			_referral=new Referral { LName="Referrer",FName="Pat" };
			_referral.ReferralNum=Crud.ReferralCrud.Insert(_referral);
			Crud.RefAttachCrud.Insert(new RefAttach { PatNum=_patient.PatNum,ReferralNum=_referral.ReferralNum,RefType=ReferralType.RefFrom,ItemOrder=1 });
			Crud.PatFieldDefCrud.Insert(new PatFieldDef { FieldName="Pharmacy",FieldType=PatFieldType.Text });
			_patField=new PatField { PatNum=_patient.PatNum,FieldName="Pharmacy",FieldValue="Corner" };
			_patField.PatFieldNum=Crud.PatFieldCrud.Insert(_patField);
			_vitalsign=new Vitalsign { PatNum=_patient.PatNum,DateTaken=new DateTime(2026,3,4),Height=66,Weight=150.5f,Pulse=70 };
			_vitalsign.VitalsignNum=Crud.VitalsignCrud.Insert(_vitalsign);
			_insPending=new InsPending { PatNum=_patient.PatNum,PatNumSubscriber=_patient.PatNum,Ordinal=2,CarrierName="Pending Dental",SubscriberID="P1" };
			_insPending.InsPendingNum=Crud.InsPendingCrud.Insert(_insPending);
			long allergyDefNum=Crud.AllergyDefCrud.Insert(new AllergyDef { Description="Sample latex",IsHidden=true });
			Crud.AllergyCrud.Insert(new Allergy { PatNum=_patient.PatNum,AllergyDefNum=allergyDefNum,StatusIsActive=true });
			Crud.MedicationPatCrud.Insert(new MedicationPat { PatNum=_patient.PatNum,MedDescript="Samplecillin",PatNote="5 mg" });
			Cache.Refresh(InvalidType.AllLocal);
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			LocalWindowSizes.PathOverride=null;
			if(_skipReason==null) {
				ScratchDb.Drop(_dbName);
				Directory.Delete(_folderTemp,recursive:true);
			}
		}

		[TestInitialize]
		public void TestInitialize() {
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
		}

		private static Patient AddPatient(string fName,long guarantor,Action<Patient> actionSet) {
			Patient patient=new Patient { LName="Sample",FName=fName,PatStatus=PatientStatus.Patient,Guarantor=guarantor };
			actionSet(patient);
			patient.PatNum=Crud.PatientCrud.Insert(patient);
			if(guarantor==0) {
				patient.Guarantor=patient.PatNum;
				Crud.PatientCrud.Update(patient);
			}
			return patient;
		}

		private static JsonObject MakeNames(Patient patient,bool isMember) {
			JsonObject jsonObject=new JsonObject { ["PatNum"]=patient.PatNum,["LName"]=patient.LName,["FName"]=patient.FName,["MiddleI"]="",["Preferred"]="" };
			if(isMember) {
				jsonObject["PatStatus"]=patient.PatStatus.ToString();
			}
			return jsonObject;
		}

		private static string ToMoment(DateTime dateTime) {
			return new DateTimeOffset(DateTime.SpecifyKind(dateTime,DateTimeKind.Local)).ToString("yyyy-MM-ddTHH:mm:sszzz",System.Globalization.CultureInfo.InvariantCulture);
		}

		///<summary>getPatientFormImport. isHidden: for a user who may see neither the birth date nor the number.</summary>
		private static JsonObject MakeAnswer(bool isHidden) {
			JsonObject jsonObjectWhole=ApiRowValues.ToJson(ApiRowTables.Get<Patient>(),Crud.PatientCrud.SelectOne(_patient.PatNum));
			JsonObject jsonObjectPatient=new JsonObject();
			foreach(string column in new[] { "PatStatus","LName","FName","MiddleI","Preferred","Gender","Position","Birthdate","SSN","WkPhone","WirelessPhone","Email","PreferContactMethod","PreferConfirmMethod",
				"PreferRecallMethod","StudentStatus","Address","Address2","City","State","Zip","HmPhone" })
			{
				jsonObjectPatient[column]=jsonObjectWhole[column]?.DeepClone()??(column=="Birthdate" ? null : "");
			}
			if(isHidden) {
				jsonObjectPatient.Remove("Birthdate");
				jsonObjectPatient["SSN"]="xxxxx1234";
			}
			JsonObject jsonObject=new JsonObject { ["PatNum"]=_patient.PatNum,["Patient"]=jsonObjectPatient,["Note"]=new JsonObject { ["ICEName"]="Robin Sample",["ICEPhone"]="(555)555-0109" },
				["IsAddressSameForFamily"]=false,["Members"]=new JsonArray(MakeNames(_patient,true),MakeNames(_patientMember,true)),["OtherPatients"]=new JsonArray(MakeNames(_patientOutside,false)),
				["Coverages"]=new JsonArray(new JsonObject { ["PatPlanNum"]=_patPlan.PatPlanNum,["Ordinal"]=1,["Relationship"]="Child",["InsSubNum"]=_insSub.InsSubNum,["Subscriber"]=_patientOutside.PatNum,
					["SubscriberID"]="ID1",["PlanNum"]=_insPlan.PlanNum,["GroupName"]="Sample group",["GroupNum"]="G-1",["CarrierNum"]=_carrier.CarrierNum,["CarrierName"]="Sample Dental",
					["CarrierPhone"]="(555)555-0199",["EmployerNum"]=_insPlan.EmployerNum,["EmployerName"]="Sample Works" }),
				["InsPendings"]=new JsonArray(ApiRowValues.ToJson(ApiRowTables.Get<InsPending>(),_insPending)),["InsuranceCards"]=new JsonArray(),["Allergies"]=new JsonArray(Allergies.GetAll(_patient.PatNum,showInactive:true).Select(x => (JsonNode?)new JsonObject {
					["AllergyNum"]=x.AllergyNum,["AllergyDefNum"]=x.AllergyDefNum,["Description"]="Sample latex",["Reaction"]=x.Reaction,["IsActive"]=x.StatusIsActive,["DateTStamp"]=ToMoment(x.DateTStamp) }).ToArray()),
				["Problems"]=new JsonArray(),["Medications"]=new JsonArray(MedicationPats.Refresh(_patient.PatNum,includeDiscontinued:true).Select(x => (JsonNode?)new JsonObject { ["MedicationPatNum"]=x.MedicationPatNum,
					["MedicationNum"]=null,["MedName"]=x.MedDescript,["GenericName"]=null,["RxCui"]=null,["PatNote"]=x.PatNote,["DateStart"]=null,["DateStop"]=null,["IsActive"]=true,["DateTStamp"]=ToMoment(x.DateTStamp) }).ToArray()),
				["ReferredFrom"]=new JsonObject { ["RefAttachNum"]=1,["ReferralNum"]=_referral.ReferralNum },
				["PatFields"]=new JsonArray(new JsonObject { ["PatFieldNum"]=_patField.PatFieldNum,["FieldName"]="Pharmacy",["FieldValue"]="Corner" }),
				["Vitalsign"]=new JsonObject { ["VitalsignNum"]=_vitalsign.VitalsignNum,["DateTaken"]="2026-03-04",["Height"]=66,["Weight"]=150.5,["BpSystolic"]=null,["BpDiastolic"]=null,["Pulse"]=70 },
				["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(_patient.PatNum) } };
			jsonObject["BirthdateDiffers"]=true;//the forms here have others
			jsonObject["SSNDiffers"]=true;
			return jsonObject;
		}
		#endregion The practice

		#region The forms
		private static readonly (string name,string value)[] _arrayTyped=new[] { ("LName","Sample"),("FName","Alexis"),("Birthdate","10/13/1984"),("SSN","000-00-5678"),("WkPhone","(555)555-0102"),
			("Email","alexis@example.com"),("Address","3 New St"),("City","Testville"),("State","CA"),("Zip","90001"),("HmPhone","(555)555-0101"),("referredFrom","Someone else"),("ICEName","Kim"),
			("ICEPhone","(555)555-0109"),("ins1SubscriberNameF","Kim"),("ins1SubscriberID","ID2"),("ins1CarrierName","Sample Dental"),("ins1CarrierPhone","(555)555-0199"),("ins1EmployerName","Sample Works"),
			("ins1GroupName","Other group"),("ins1GroupNum","G-1"),("ins2SubscriberID","ID3") };

		private static Sheet MakeSheet() {
			return new Sheet { SheetNum=FORM_NUM,SheetType=SheetTypeEnum.PatientForm,PatNum=_patient.PatNum,DateTimeSheet=DateTime.Now,Description="Registration",
				SheetFields=_arrayTyped.Select((x,i) => new SheetField { SheetFieldNum=i+1,FieldType=SheetFieldType.InputField,FieldName=x.name,FieldValue=x.value }).ToList() };
		}

		private static EFormField Field(string dbLink,string value,EnumEFormFieldType enumEFormFieldType=EnumEFormFieldType.TextField,string label="") {
			return new EFormField { FieldType=enumEFormFieldType,DbLink=dbLink,ValueString=value,ValueLabel=label,ConditionalParent="",ConditionalValue="",PickListVis="",PickListVisEnglish="" };
		}

		private static EForm MakeEForm() {
			List<EFormField> listEFormFields=_arrayTyped.Where(x => !x.name.StartsWith("ins",StringComparison.Ordinal)).Select(x => Field(x.name,x.value)).ToList();
			listEFormFields.AddRange(new[] { Field("allergiesOther","Sample dust"),Field("allergy:Sample latex","",EnumEFormFieldType.CheckBox),Field("problemsOther","Sample asthma"),
				Field("","[{\"MedName\":\"Samplecillin\",\"StrengthFreq\":\"10 mg\"}]",EnumEFormFieldType.MedicationList,Newtonsoft.Json.JsonConvert.SerializeObject(new EFormMedListLayout())),
				Field(EFormPatFields.PREFIX+"Pharmacy","Main Street"),Field(EFormVitalSigns.DBLINK_WEIGHT,"152"),
				Field(EFormInsPick.DBLINK_INS2,EFormInsPick.ToValueInsPending(_insPending.InsPendingNum),EnumEFormFieldType.InsPick,"Second insurance") });
			return new EForm { EFormNum=FORM_NUM,PatNum=_patient.PatNum,Description="Registration",DateTimeShown=DateTime.Now.AddMinutes(1),ListEFormFields=listEFormFields };
		}

		private static string PathImport => "/api/v1/patients/"+_patient.PatNum+"/FormImport";

		private static FormSheetImport MakeWindow(bool isEForm) {
			System.Threading.SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());//what an await comes back to; the thread ends with the window
			return isEForm ? new FormSheetImport { EFormCur=MakeEForm() } : new FormSheetImport { SheetCur=MakeSheet() };
		}

		private static string GetText(FormSheetImport form) {
			GridOD grid=WindowRig.Get<GridOD>(form,"gridMain");
			WaitUntil(() => grid.ListGridRows.Count>0,"the rows");
			return string.Join("\n",GetRows(grid));
		}
		#endregion The forms

		///<summary>Every row, with what is stored, entered and ticked. The API is asked once for the window.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void TheRows_AreTheSame_BothWays() {
			foreach(bool isEForm in new[] { false,true }) {
				string[] arrayTexts=new string[2];
				for(int i=0;i<2;i++) {
					using ListWindowRig rig=new ListWindowRig(_dbName,ApiArea.Patients,i==1);
					string asked="";
					if(i==1) {
						rig.Practice.DictLists[PathImport]=x => {
							asked+=string.Join("&",x.Select(y => y.Key+"="+y.Value));
							return MakeAnswer(isHidden:false);
						};
					}
					CollectionAssert.AreEqual(Array.Empty<string>(),InWindow(() => MakeWindow(isEForm),"FormSheetImport_Load",form => arrayTexts[i]=GetText(form)));
					if(i==1) {
						Assert.AreEqual((isEForm ? "EFormNum=" : "SheetNum=")+FORM_NUM,asked);
					}
				}
				Assert.AreEqual(arrayTexts[0],arrayTexts[1]);
				foreach(string part in isEForm ? new[] { "Pat Referrer","Corner|Main Street","150.5 (3/4/2026)|152","Sample latex","Samplecillin (5 mg)","Pending Dental","Robin Sample|Kim" }
					: new[] { "1 Sample St|3 New St|3 New St|X","Pat Referrer","Subscriber|Kim|Kim|","Sample Dental|Sample Dental|","Employer|Sample Works|Sample Works|","Sample group|Other group","ID1|ID2" })
				{
					StringAssert.Contains(arrayTexts[1],part);
				}
			}
		}

		///<summary>For a user who may see neither: the API says that they differ, the window has a mask, and a form that is blank there takes them away only when it is imported.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ABirthDateAndANumberThatTheUserMayNotSee_AreComparedByTheApi() {
			foreach((string value,bool differs) in new[] { ("",true),("same",false) }) {
				using ListWindowRig rig=new ListWindowRig(_dbName,ApiArea.Patients,isApi:true);
				rig.Practice.DictLists[PathImport]=_ => {
					JsonObject jsonObject=MakeAnswer(isHidden:true);
					jsonObject["BirthdateDiffers"]=differs;
					jsonObject["SSNDiffers"]=differs;
					return jsonObject;
				};
				InWindow(() => {
					FormSheetImport form=MakeWindow(isEForm:false);
					form.SheetCur.SheetFields.Find(x => x.FieldName=="Birthdate")!.FieldValue=value=="" ? "" : "10/12/1984";
					form.SheetCur.SheetFields.Find(x => x.FieldName=="SSN")!.FieldValue=value=="" ? "" : "000001234";
					return form;
				},"FormSheetImport_Load",form => {
					GetText(form);
					List<GridRow> listRows=WindowRig.Get<GridOD>(form,"gridMain").ListGridRows.Where(x => x.Cells[0].Text=="Birthdate" || x.Cells[0].Text=="SSN").ToList();
					Assert.AreEqual(2,listRows.Count);
					foreach(GridRow gridRow in listRows) {
						Assert.AreEqual(differs ? "X" : "",gridRow.Cells[4].Text,gridRow.Cells[0].Text);
						StringAssert.StartsWith(gridRow.Cells[1].Text,"xx",gridRow.Cells[0].Text);
					}
					List<string> listCleared=(List<string>)typeof(FormSheetImport).GetMethod("GetHiddenCleared",MEMBER)!.Invoke(form,null)!;
					Assert.AreEqual(differs ? "Birthdate,SSN" : "",string.Join(",",listCleared));
					Patient patientOld=WindowRig.Get<Patient>(form,"_patientOld");
					PatientFormSave patientFormSave=new PatientFormSave(form,PatientFormSource.Sheet,FORM_NUM,patientOld.Copy(),patientOld) { HiddenCleared=listCleared };
					JsonObject jsonObjectBody=(JsonObject)typeof(PatientImports).GetMethod("ToBody",MEMBER)!.Invoke(null,new object[] { patientFormSave,false })!;
					Assert.AreEqual(differs ? "{\"Birthdate\":null,\"SSN\":\"\"}" : null,jsonObjectBody["Patient"]?.ToJsonString());
				});
			}
		}

		///<summary>What an eForm offers to choose from, and what it says of the one chosen: from the database and from one answer.</summary>
		[TestMethod]
		public void TheFamilyAndItsInsurance_ThatAnEFormOffers_AreTheSame() {
			string Show(Func<List<EFormInsPickChoice>> funcChoices,Func<string,string> funcSummary,Func<long,string> funcName) {
				return string.Join("\n",funcChoices().Select(x => x.Value+" "+x.Display+" "+x.IsPending+" "+funcSummary(x.Value)))+"\n"+funcName(_patientMember.PatNum)+funcSummary("New")+funcSummary("");
			}
			long planNumHidden=Crud.InsPlanCrud.Insert(new InsPlan { CarrierNum=_carrier.CarrierNum,IsHidden=true,PlanType="" });
			long insSubNumHidden=Crud.InsSubCrud.Insert(new InsSub { PlanNum=planNumHidden,Subscriber=_patient.PatNum,SubscriberID="ID9",DateEffective=new DateTime(2026,1,1) });
			long insPendingNumSame=Crud.InsPendingCrud.Insert(new InsPending { PatNum=_patientMember.PatNum,PatNumSubscriber=_patient.PatNum,Ordinal=1,CarrierName="PENDING dental",SubscriberID="p-1" });
			try {
				string textDirect="";
				string summaryHidden="";
				using(new ListWindowRig(_dbName,ApiArea.InsuranceSetup,isApi:false)) {
					textDirect=Show(() => EFormInsPick.GetExistingChoices(_patient.PatNum),EFormInsPick.GetExistingSummary,EFormInsPick.GetNameFirstLast);
					summaryHidden=EFormInsPick.GetExistingSummary(EFormInsPick.ToValueInsSub(insSubNumHidden));
				}
				using ListWindowRig rig=new ListWindowRig(_dbName,ApiArea.InsuranceSetup,isApi:true);
				string path="/api/v1/patients/"+_patient.PatNum+"/InsPlansToChoose";
				JsonObject MakeSub(InsSub insSub,Patient patient,bool isHidden) => new JsonObject { ["InsSubNum"]=insSub.InsSubNum,["PlanNum"]=insSub.PlanNum,["Subscriber"]=patient.PatNum,["SubscriberName"]=MakeNames(patient,false),
					["SubscriberID"]=insSub.SubscriberID,["CarrierNum"]=_carrier.CarrierNum,["CarrierName"]="Sample Dental",["ClaimFormNum"]=null,["DateEffective"]=null,["DateTerm"]=null,["IsMedical"]=false,
					["IsOfPatient"]=true,["IsPlanGone"]=false,["IsPlanHidden"]=isHidden,["PatPlanCount"]=1 };
				JsonObject MakePending(InsPending insPending) => new JsonObject { ["InsPendingNum"]=insPending.InsPendingNum,["PatNum"]=insPending.PatNum,["Ordinal"]=insPending.Ordinal,["CarrierName"]=insPending.CarrierName,
					["SubscriberID"]=insPending.SubscriberID,["PatNumSubscriber"]=insPending.PatNumSubscriber,["SubscriberName"]=MakeNames(_patient,false) };
				rig.Practice.DictLists[path]=x => {
					Assert.AreEqual("true",x["ForForm"]);
					return new JsonObject { ["PatNum"]=_patient.PatNum,["PatPlans"]=new JsonArray(),["InsSubs"]=new JsonArray(MakeSub(_insSub,_patientOutside,false),MakeSub(InsSubsOf(insSubNumHidden),_patient,true)),
						["InsPendings"]=new JsonArray(MakePending(_insPending),MakePending(Crud.InsPendingCrud.SelectOne(insPendingNumSame))),["Family"]=new JsonArray(MakeNames(_patient,false),MakeNames(_patientMember,false)),
						["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(_patient.PatNum) },["ServerDateTime"]="2026-12-28T09:00:00Z" };
				};
				OpenPmsDentalBusiness.Api.ImagesArea.EFormFamily eFormFamily=OpenPmsDentalBusiness.Api.ImagesArea.EFormFamily.Read(_patient.PatNum);
				Assert.AreEqual(textDirect,Show(eFormFamily.GetExistingChoices,eFormFamily.GetSummary,eFormFamily.GetNameFirstLast));
				Assert.AreEqual(summaryHidden,eFormFamily.GetSummary(EFormInsPick.ToValueInsSub(insSubNumHidden)),"It can be the one that was chosen before.");
				StringAssert.Contains(textDirect,"Sample Dental - subscriber: Kim Sample - ID: ID1");
				Assert.AreEqual(3,textDirect.Split('\n').Length,"One subscription, one pending insurance and the name.");
			}
			finally {
				DataCore.NonQ("DELETE FROM inspending WHERE InsPendingNum="+insPendingNumSame);
				DataCore.NonQ("DELETE FROM inssub WHERE InsSubNum="+insSubNumHidden);
				DataCore.NonQ("DELETE FROM insplan WHERE PlanNum="+planNumHidden);
			}
		}

		///<summary>What an eForm imports by itself, with the save that first stores it: with everything switched on, no question to the database and no line of the program's own in the Audit Trail. The API is told
		///the form and the number of changes (all of it: FormImportToldDbTests).</summary>
		[TestMethod]
		public void WhatAnEFormImportsByItself_AsksTheDatabaseNothing_AndTheApiWritesTheLines() {
			ScratchDb.Connect(_dbName);
			Cache.Refresh(InvalidType.AllLocal);
			using PatientsKit patientsKit=new PatientsKit();
			patientsKit.AddDocument(ApiRowTables.Get<Patient>(),ApiOperations.UpdatePatient,Crud.PatientCrud.SelectOne(_patient.PatNum));
			List<JsonObject> listBodies=patientsKit.Serve(ApiOperations.ImportPatientForm,new JsonObject { ["PatNum"]=_patient.PatNum,["Changed"]=new JsonArray("WirelessPhone"),["IsEmailLeftOut"]=false,["IsReferralAttached"]=false,
				["MembersChanged"]=new JsonArray() });
			ApiConnection.AuditLines.EndSignIn(TimeSpan.FromSeconds(10));//as at log off: a line that a class before could not send waits for its next try, up to minutes, and this one would wait behind it
			EFormField eFormField=Field("WirelessPhone","(555)555-0177");
			eFormField.AutoImport=true;
			ApiRouting.FuncIsRoutedOverride=x => true;
			ApiRouting.FuncIsReadRoutedOverride=x => true;
			List<string> listTold=new List<string>();
			OpenPmsDentalBusiness.Api.SecurityArea.SecurityCalls.FuncAnswerOverride=x => {
				listTold.Add(x.Operation.OperationId+" "+((JsonObject)x.Body!)["Lines"]!.ToJsonString());
				return null;
			};
			try {
				using DatabaseGuard.Scope scope=DatabaseGuard.On();
				List<string> listChanges=EFormImport.ImportAutoFields(new EForm { EFormNum=FORM_NUM,PatNum=_patient.PatNum,Description="Registration",ListEFormFields=new List<EFormField> { eFormField } },out List<string> listNotImported);
				Assert.AreEqual("",string.Join("\n",scope.Refusals.Where(x => !x.Contains(nameof(FakeDatabaseRows),StringComparison.Ordinal))),"But for the stand-in, which makes its rows of the scratch database.");
				Assert.AreEqual((1,0),(listChanges.Count,listNotImported.Count),string.Join(" | ",listChanges.Concat(listNotImported)));
				Assert.IsTrue(System.Threading.SpinWait.SpinUntil(() => ApiConnection.AuditLines.CountQueued()==0,TimeSpan.FromSeconds(30)),"The line is on its way still.");
			}
			finally {
				ApiConnection.AuditLines.EndSignIn(TimeSpan.FromSeconds(10));//nothing is asked of the server that the next test starts
				OpenPmsDentalBusiness.Api.SecurityArea.SecurityCalls.FuncAnswerOverride=null;
				ApiRouting.FuncIsReadRoutedOverride=null;
			}
			Assert.AreEqual("logAuditLines [{\"Count\":1,\"EFormNum\":71,\"Kind\":\"EFormImported\"}]",listTold.Single());
			Assert.AreEqual(("EFormAuto","(555)555-0177"),((string?)listBodies.Single()["Source"],(string?)listBodies.Single()["Patient"]!["WirelessPhone"]));
		}

		///<summary>The patient's fields are saved, then nothing answers. The next try leaves them alone: somebody may have corrected them in the chart meanwhile.</summary>
		[TestMethod]
		public void AnImportTriedAgain_DoesNotRepeatWhatWasDone() {
			ScratchDb.Connect(_dbName);
			Cache.Refresh(InvalidType.AllLocal);
			using PatientsKit patientsKit=new PatientsKit();
			patientsKit.AddDocument(ApiRowTables.Get<Patient>(),ApiOperations.UpdatePatient,Crud.PatientCrud.SelectOne(_patient.PatNum));
			List<JsonObject> listBodies=patientsKit.Serve(ApiOperations.ImportPatientForm,new JsonObject { ["PatNum"]=_patient.PatNum,["Changed"]=new JsonArray("WirelessPhone"),["IsEmailLeftOut"]=false,
				["IsReferralAttached"]=false,["MembersChanged"]=new JsonArray() });
			Func<RecordedRequest,FakeRawAnswer?>? funcRaw=patientsKit.Server.FuncRaw;
			patientsKit.Server.FuncRaw=x => x.PathAndQuery.Contains("/allergies",StringComparison.Ordinal)
				? new FakeRawAnswer { Status=503,ContentType="application/problem+json",Body=System.Text.Encoding.UTF8.GetBytes("{\"title\":\"Not now.\",\"status\":503}") } : funcRaw?.Invoke(x);
			EFormField eFormFieldPhone=Field("WirelessPhone","(555)555-0177");
			eFormFieldPhone.AutoImport=true;
			EFormField eFormFieldAllergy=Field("allergiesOther","Sample dust");
			eFormFieldAllergy.AutoImport=true;
			EForm eForm=new EForm { EFormNum=FORM_NUM,PatNum=_patient.PatNum,Description="Registration",ListEFormFields=new List<EFormField> { eFormFieldPhone,eFormFieldAllergy } };
			ApiRouting.FuncIsRoutedOverride=x => true;
			ApiRouting.FuncIsReadRoutedOverride=x => true;
			try {
				EFormAutoImportProgress progress=new EFormAutoImportProgress();
				for(int i=1;i<=2;i++) {
					Assert.AreEqual(503,Assert.Throws<ApiException>(() => EFormImport.ImportAutoFields(eForm,progress,out List<string> _)).Status);
					Assert.AreEqual(1,listBodies.Count,"Try "+i);
				}
			}
			finally {
				ApiRouting.FuncIsReadRoutedOverride=null;
			}
		}

		///<summary>The first try gets no answer: it was stored, it never got through, it is running still, or it was cut off as the server stopped. Before the next one somebody corrects the phone in the chart: it stays.
		///The form's other answer is in the chart and nobody reads anything, but after the one that was cut off: the API refuses the next one with the same words as when the first is stored, and staff are told to look.
		///</summary>
		[TestMethod]
		[DataRow("stored")]
		[DataRow("away")]
		[DataRow("running")]
		[DataRow("cut off")]
		public void AnImportTriedAgain_AfterALostAnswer_LeavesWhatWasEnteredSince(string whatBecameOfTheFirst) {
			bool isAnswerLost=whatBecameOfTheFirst=="stored" || whatBecameOfTheFirst=="cut off";
			bool isCutOff=whatBecameOfTheFirst=="cut off";
			ScratchDb.Connect(_dbName);
			Cache.Refresh(InvalidType.AllLocal);
			using PatientsKit patientsKit=new PatientsKit();
			JsonObject jsonObjectChart=patientsKit.AddDocument(ApiRowTables.Get<Patient>(),ApiOperations.UpdatePatient,Crud.PatientCrud.SelectOne(_patient.PatNum));
			int countStored=0;
			patientsKit.Lists.Serve(ApiOperations.ImportPatientForm,call => {
				countStored++;
				foreach(KeyValuePair<string,JsonNode?> pair in isCutOff ? new JsonObject() : call.Body["Patient"]!.AsObject()) {
					jsonObjectChart[pair.Key]=pair.Value?.DeepClone();
				}
				return new JsonObject { ["PatNum"]=_patient.PatNum,["Changed"]=new JsonArray(),["IsEmailLeftOut"]=false,["IsReferralAttached"]=false,["MembersChanged"]=new JsonArray() };
			});
			FakeRawAnswer notNow=new FakeRawAnswer { Status=503,ContentType="application/problem+json",Body=System.Text.Encoding.UTF8.GetBytes("{\"title\":\"Not now.\",\"status\":503}") };
			//With its type, as the service sends it: the program reads no code out of a refusal that lacks a part.
			FakeRawAnswer noImport=whatBecameOfTheFirst!="running" ? notNow : new FakeRawAnswer { Status=409,ContentType="application/problem+json",
				Body=System.Text.Encoding.UTF8.GetBytes(FakeApiServer.Problem(409,"idempotency_in_progress","The first request is still running").Item2) };
			bool isAway=!isAnswerLost;
			Func<RecordedRequest,FakeRawAnswer?>? funcRaw=patientsKit.Server.FuncRaw;
			//The allergies never answer: the patient's part is over when they are asked for.
			patientsKit.Server.FuncRaw=x => x.PathAndQuery.Contains("/allergies",StringComparison.Ordinal) ? notNow
				: isAway && x.PathAndQuery.Contains("/ImportForm",StringComparison.Ordinal) ? noImport : funcRaw?.Invoke(x);
			List<EFormField> listEFormFields=new List<EFormField> { Field("WirelessPhone","(555)555-0177"),Field("WkPhone","(555)555-0178"),Field("allergiesOther","Sample dust") };
			listEFormFields.ForEach(x => x.AutoImport=true);
			EForm eForm=new EForm { EFormNum=FORM_NUM,PatNum=_patient.PatNum,Description="Registration",ListEFormFields=listEFormFields };
			ApiRouting.FuncIsRoutedOverride=x => true;
			ApiRouting.FuncIsReadRoutedOverride=x => true;
			try {
				EFormAutoImportProgress progress=new EFormAutoImportProgress();
				patientsKit.Lists.CountAnswersToLose=isAnswerLost ? 5 : 0;//the transport sends it again by itself
				Assert.Throws<ApiException>(() => EFormImport.ImportAutoFields(eForm,progress,out List<string> _));
				Assert.AreEqual(isAnswerLost ? 1 : 0,countStored);
				Assert.IsFalse(WindowRig.Get<bool>(progress,"IsPatientDone"),"No refusal: it is tried again.");
				string? phoneWorkBefore=(string?)jsonObjectChart["WkPhone"];
				patientsKit.Lists.CountAnswersToLose=0;
				isAway=false;
				jsonObjectChart["WirelessPhone"]="(555)555-0199";
				Assert.Throws<ApiException>(() => EFormImport.ImportAutoFields(eForm,progress,out List<string> _));
				Assert.AreEqual(("(555)555-0199",isCutOff ? phoneWorkBefore : "(555)555-0178"),((string?)jsonObjectChart["WirelessPhone"],(string?)jsonObjectChart["WkPhone"]));
				Assert.AreEqual(1,countStored);
				string notImported=string.Join("\n",WindowRig.Get<List<string>>(progress,"ListNotImported"));
				if(isCutOff) {
					StringAssert.StartsWith(notImported,"Patient information may be missing in the chart: ");
				}
				else {
					Assert.AreEqual("",notImported);
				}
				Assert.IsTrue(WindowRig.Get<bool>(progress,"IsPatientDone"));
			}
			finally {
				ApiRouting.FuncIsReadRoutedOverride=null;
			}
		}

		private static InsSub InsSubsOf(long insSubNum) => Crud.InsSubCrud.SelectOne(insSubNum);

		[TestMethod]
		[Timeout(180000)]
		public void WithoutAnAnswer_ItSaysSo_AndCloses() {
			using ListWindowRig rig=new ListWindowRig(_dbName,ApiArea.Patients,isApi:true);
			rig.Practice.DictLists[PathImport]=_ => MakeAnswer(isHidden:false);
			rig.Practice.IsDown=true;
			List<string> listShown=InWindow(() => MakeWindow(isEForm:true),"FormSheetImport_Load",form => {
				WaitUntil(() => form.DialogResult==DialogResult.Cancel,"the window's end");
				Assert.AreEqual(0,WindowRig.Get<GridOD>(form,"gridMain").ListGridRows.Count);
			});
			Assert.AreEqual(1,listShown.Count);
		}
	}
}

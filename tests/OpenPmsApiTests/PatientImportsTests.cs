// MA-ROUTE-ROWS (docs/specs/api-patients.md, 7.1): a filled form's part of the patient, Database Maintenance's checks that write patients, and the line of a masked number
// that staff looked at, through the OpenPMS API against the fake one. No database exists in this suite, so a routed path that wrote one would fail. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clinical;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class PatientImportsTests {
		private PatientsKit _kit=null!;
		private Patient _patient=null!;
		private Patient _patientOld=null!;
		private PatientNote _patientNote=null!;
		private PatientNote _patientNoteOld=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new PatientsKit();
			_patient=PatientsKit.MakePatient();
			_patientOld=_patient.Copy();
			_kit.AddDocument(ApiRowTables.Get<Patient>(),ApiOperations.UpdatePatient,_patient);
			_patientNote=(PatientNote)ApiRowValues.FromJson(ApiRowTables.Get<PatientNote>(),ApiRowValues.ToJson(ApiRowTables.Get<PatientNote>(),new PatientNote { PatNum=10,ICEName="Bea" }),"test");
			_patientNote.ApptPhone="";
			_patientNoteOld=_patientNote.Copy();
			_kit.AddDocument(ApiRowTables.Get<PatientNote>(),ApiOperations.UpdatePatientNote,_patientNote);
		}

		[TestCleanup]
		public void TestCleanup() {
			_kit.Dispose();
		}

		private static JsonObject Imported(bool isEmailLeftOut=false,bool isReferralAttached=false) {
			return new JsonObject { ["PatNum"]=10,["Changed"]=new JsonArray(),["IsEmailLeftOut"]=isEmailLeftOut,["IsReferralAttached"]=isReferralAttached,["MembersChanged"]=new JsonArray() };
		}

		private PatientFormSave MakeSave(PatientFormSource patientFormSource=PatientFormSource.EForm) {
			return new PatientFormSave(this,patientFormSource,31,_patient,_patientOld) { PatientNote=_patientNote,PatientNoteOld=_patientNoteOld };
		}

		#region A filled form
		///<summary>EFORM-SERVER: the form alone is sent, no answer of it. What waits comes back, also by a reason and members that this version does not know.</summary>
		[TestMethod]
		public void AnEForm_ImportedFromTheStoredForm() {
			using IDisposable played=ReleasedServer.PlayLater("importPatientForm FromForm");
			List<JsonObject> listBodies=_kit.Serve(ApiOperations.ImportPatientForm,new JsonObject { ["PatNum"]=51,["Changed"]=new JsonArray(),["MembersChanged"]=new JsonArray(),["IsRepeated"]=true,
				["Waits"]=new JsonArray(new JsonObject { ["EFormFieldNum"]=3,["Reason"]="would_overwrite" },new JsonObject { ["EFormFieldNum"]=4,["Reason"]="later",["Name"]="Latex",["AllergyNum"]=7,["More"]=1 }) });
			List<PatientFormWaiting> listWaits=PatientImports.ImportFromForm(51,12);
			Assert.AreEqual("{\"Source\":\"EFormAuto\",\"EFormNum\":12,\"FromForm\":true}",listBodies.Single().ToJsonString());
			Assert.AreEqual("3 would_overwrite  0|4 later Latex 7",string.Join("|",listWaits.Select(x => x.EFormFieldNum+" "+x.Reason+" "+x.Name+" "+x.AllergyNum)));
		}

		[TestMethod]
		public void Form_IsOneSave_OfWhatIsNew() {
			List<JsonObject> listBodies=_kit.Serve(ApiOperations.ImportPatientForm,Imported());
			Assert.IsNull(PatientImports.ImportForm(MakeSave()));
			_kit.AssertRequests();//the form says nothing new
			_patient.City="Newtown";
			_patient.Gender=PatientGender.Female;
			_patientNote.ICEPhone="(555)555-0199";
			PatientFormSave patientFormSave=MakeSave();
			patientFormSave.IsAddressSameForFamily=true;
			patientFormSave.PatFields.Add(("Hobby","chess"));
			patientFormSave.PatFields.Add(("Nickname",""));
			patientFormSave.ReferralNum=8;
			Assert.AreEqual(10L,PatientImports.ImportForm(patientFormSave)!.PatNum);
			ProceduresApiKit.AssertJson("{'Source':'EForm','EFormNum':31,'Patient':{'Gender':'Female','City':'Newtown'},'Note':{'ICEPhone':'(555)555-0199'},'IsAddressSameForFamily':true,"
				+"'PatFields':[{'FieldName':'Hobby','FieldValue':'chess'},{'FieldName':'Nickname','FieldValue':''}],'ReferralNum':8}",listBodies.Single());
			_kit.AssertRequests("GET /patients/10","GET /patientnotes/10","POST /patients/10/ImportForm");
		}

		///<summary>READS-SETUP: with the form alone; the API writes the line of the Audit Trail by which the form counts as imported.</summary>
		[TestMethod]
		public void Form_CountsAsImported_WithTheFormAlone() {
			List<JsonObject> listBodies=_kit.Serve(ApiOperations.ImportPatientForm,Imported());
			PatientImports.MarkImported(10,PatientFormSource.EForm,31);
			PatientImports.MarkImported(10,PatientFormSource.Sheet,32);
			ProceduresApiKit.AssertJson("{'Source':'EForm','EFormNum':31,'IsImported':true}",listBodies[0]);
			ProceduresApiKit.AssertJson("{'Source':'Sheet','SheetNum':32,'IsImported':true}",listBodies[1]);
			_kit.AssertRequests("POST /patients/10/ImportForm","POST /patients/10/ImportForm");
		}

		[TestMethod]
		public void Form_ASheet_SendsItsNumber_AndWhatIsStoredAlreadyIsNoChange() {
			List<JsonObject> listBodies=_kit.Serve(ApiOperations.ImportPatientForm,Imported());
			_patient.City="Newtown";
			_kit.Lists.Documents["/patients/10"]["City"]="Newtown";//someone else typed it from the same form
			Assert.IsNull(PatientImports.ImportForm(MakeSave(PatientFormSource.Sheet)));
			_patient.Zip="99999";
			PatientImports.ImportForm(MakeSave(PatientFormSource.Sheet));
			ProceduresApiKit.AssertJson("{'Source':'Sheet','SheetNum':31,'Patient':{'Zip':'99999'}}",listBodies.Single());
		}

		[TestMethod]
		public void Form_AFieldChangedElsewhere_IsRefusedWithItsName_AndNothingIsSent() {
			_kit.Serve(ApiOperations.ImportPatientForm,Imported());
			_patient.City="Newtown";
			_kit.Lists.Documents["/patients/10"]["City"]="Othertown";
			ApiException ex=Assert.ThrowsExactly<ApiPreconditionFailedException>(() => PatientImports.ImportForm(MakeSave()));
			StringAssert.Contains(ex.Message,"(city)");
			_kit.AssertRequests("GET /patients/10");
		}

		[TestMethod]
		public void Form_AfterALostAnswer_GoesAgainWithItsKey_AndASourceIsAttachedOnce() {
			int countImported=0;
			_kit.Lists.Serve(ApiOperations.ImportPatientForm,call => {
				countImported++;
				_kit.Lists.Documents["/patients/10"]["City"]=call.Body["Patient"]!["City"]!.DeepClone();
				return Imported(isReferralAttached:true);
			});
			_patient.City="Newtown";
			PatientFormSave patientFormSave=MakeSave();
			patientFormSave.ReferralNum=8;
			_kit.Lists.CountAnswersToLose=5;//the transport sends it again by itself
			Assert.ThrowsExactly<ApiUnavailableException>(() => PatientImports.ImportForm(patientFormSave));
			_kit.Lists.CountAnswersToLose=0;
			_kit.TakeRequests();
			Assert.IsTrue(PatientImports.ImportForm(patientFormSave)!.IsReferralAttached);
			_kit.AssertRequests("POST /patients/10/ImportForm");
			Assert.AreEqual(1,countImported);
		}

		[TestMethod]
		public void Form_WhatTheOperationDoesNotTake_IsNeverDroppedInSilence() {
			_patient.BillingType=41;
			Assert.ThrowsExactly<InvalidOperationException>(() => PatientImports.ImportForm(MakeSave()));
			_kit.AssertRequests();
			foreach(string fieldName in new[] { "LName","StateNoValidation","referredFrom","ICEName" }) {
				Assert.IsTrue(PatientImports.IsField(fieldName),fieldName);
			}
			Assert.IsFalse(PatientImports.IsField("ins1Relat"));
		}

		///<summary>With the chart area through the API too, all of a form is one save and one line of the Audit Trail.</summary>
		[TestMethod]
		public void Form_WithItsHistory_AndTheRowsSavedBefore_IsOneSave() {
			JsonObject imported=Imported();
			imported["Health"]=new JsonObject { ["Allergies"]=new JsonArray(new JsonObject { ["Result"]="Added",["Key"]=5 }),["Problems"]=new JsonArray(),["Medications"]=new JsonArray(),
				["VitalsignNum"]=91,["VitalsAlreadyThere"]=false,["Changes"]=new JsonArray("Allergy added: Latex","Vital signs added"),["NotImported"]=new JsonArray() };
			List<JsonObject> listBodies=_kit.Serve(ApiOperations.ImportPatientForm,imported);
			_patient.City="Newtown";
			PatientFormSave patientFormSave=MakeSave();
			patientFormSave.OtherChanges.Add(("Group Num","","G100"));
			patientFormSave.OtherChanges.Add(("SSN","000000002","000000004"));
			patientFormSave.Health=HealthImports.MakeRequest("EForm",eFormNum:31);
			patientFormSave.Health.Allergies!.Add(new HealthImportAllergy { Do=HealthImports.DoAdd,Name="Latex",Unlisted=HealthImports.UnlistedOther });
			patientFormSave.Health.Vitals=HealthImports.MakeVitals(new Vitalsign { DateTaken=new DateTime(2026,3,4),Pulse=60 });
			PatientFormImported patientFormImported=PatientImports.ImportForm(patientFormSave)!;
			ProceduresApiKit.AssertJson("{'Source':'EForm','EFormNum':31,'Patient':{'City':'Newtown'},"
				+"'OtherChanges':[{'Field':'Group Num','From':'','To':'G100'},{'Field':'SSN','From':'','To':''}],"
				+"'Health':{'Allergies':[{'Do':'Add','Name':'Latex','Unlisted':'Other'}],'Vitals':{'DateTaken':'2026-03-04','Pulse':60}}}",listBodies.Single());
			_kit.AssertRequests("GET /patients/10","POST /patients/10/ImportForm");
			EFormVitalImportResult result=HealthImports.ToVitalResult(new DateTime(2026,3,4),patientFormImported.Health!.VitalsignNum,patientFormImported.Health.VitalsAlreadyThere,
				patientFormImported.Health.Changes);
			Assert.AreEqual(91L,result.VitalsignNum);
			Assert.AreEqual("Vital signs added",result.Description);
		}

		[TestMethod]
		public void Form_AHistoryAlone_IsSent_AnEmptyOneIsNothing() {
			List<JsonObject> listBodies=_kit.Serve(ApiOperations.ImportPatientForm,Imported());
			PatientFormSave patientFormSave=MakeSave(PatientFormSource.Sheet);
			patientFormSave.Health=HealthImports.MakeRequest("Sheet",sheetNum:31);
			Assert.IsNull(PatientImports.ImportForm(patientFormSave));
			_kit.AssertRequests();
			patientFormSave.Health.Problems!.Add(new HealthImportProblem { Do=HealthImports.DoStop,DiseaseNum=8 });
			PatientImports.ImportForm(patientFormSave);
			ProceduresApiKit.AssertJson("{'Source':'Sheet','SheetNum':31,'Health':{'Problems':[{'DiseaseNum':8,'Do':'Stop'}]}}",listBodies.Single());
			_kit.AssertRequests("POST /patients/10/ImportForm");
		}

		[TestMethod]
		public void Form_RowsTheApiDoesNotTakeForItsLine_StayTheProgramsToLog() {
			Assert.IsTrue(PatientImports.CanLogOther(Enumerable.Repeat(("Carrier","",new string('x',4000)),200).ToList()));
			Assert.IsFalse(PatientImports.CanLogOther(Enumerable.Repeat(("Carrier","",""),201).ToList()));
			Assert.IsFalse(PatientImports.CanLogOther(new List<(string,string,string)> { ("","","x") }));
			Assert.IsFalse(PatientImports.CanLogOther(new List<(string,string,string)> { ("Carrier",new string('x',4001),"") }));
		}

		#region The import window
		private const BindingFlags MEMBER=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		///<summary>The window with these rows marked for import, as FillRows would have them, and nothing loaded.</summary>
		private FormSheetImport MakeWindow(params (string name,string? display,Type type,string valueOld,string valueNew)[] arrayRows) {
			FormSheetImport formSheetImport=new FormSheetImport { EFormCur=new EForm { EFormNum=31,Description="Synthetic" } };
			void Set(string name,object value) {
				typeof(FormSheetImport).GetField(name,MEMBER)!.SetValue(formSheetImport,value);
			}
			Set("_patient",_patient);
			Set("_patientOld",_patientOld);
			Set("_patientNoteOld",_patientNoteOld);
			Set("_hasSectionAllergies",true);
			FormImportRecords formImportRecords=(FormImportRecords)Activator.CreateInstance(typeof(FormImportRecords),nonPublic:true)!;
			typeof(FormImportRecords).GetField("_listAllergyDefs",MEMBER)!.SetValue(formImportRecords,new List<AllergyDef> { new AllergyDef { Description="Other" },new AllergyDef { Description="Latec" } });
			Set("_formImportRecords",formImportRecords);
			//The practice's list has a name that looks almost like the form's: the window says so, and it is no part of what is sent.
			((Dictionary<Type,HealthNames>)typeof(FormSheetImport).GetField("_dictionaryNames",MEMBER)!.GetValue(formSheetImport)!).Add(typeof(Allergy),
				HealthNames.ForAllergies(new List<Allergy>(),new List<AllergyDef> { new AllergyDef { Description="Latec" } }));
			Type typeRow=typeof(FormSheetImport).GetNestedType("ImportRow",MEMBER)!;
			System.Collections.IList listImportRows=(System.Collections.IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(typeRow))!;
			Set("_listImportRows",listImportRows);
			foreach((string name,string? display,Type type,string valueOld,string valueNew) in arrayRows) {
				object row=Activator.CreateInstance(typeRow,nonPublic:true)!;
				void SetRow(string field,object? value) {
					typeRow.GetField(field,MEMBER)!.SetValue(row,value);
				}
				SetRow("FieldName",name);
				SetRow("FieldDisplay",display);
				SetRow("TypeObj",type);
				SetRow("OldValDisplay",valueOld);
				SetRow("NewValDisplay",valueNew);
				SetRow("ImpValDisplay",valueNew);
				SetRow("DoImport",true);
				SetRow("DoAdd",type==typeof(Allergy));
				listImportRows.Add(row);
			}
			typeof(FormSheetImport).GetMethod("FillGrid",MEMBER)!.Invoke(formSheetImport,null);
			OpenPmsDental.UI.GridOD gridMain=(OpenPmsDental.UI.GridOD)typeof(FormSheetImport).GetField("gridMain",MEMBER)!.GetValue(formSheetImport)!;
			Assert.AreEqual(1,gridMain.ListGridRows.Count(x => x.Cells.Any(y => y.Text.Contains("Looks almost like \"Latec\" in the list."))));
			return formSheetImport;
		}

		private static bool ImportRouted(FormSheetImport formSheetImport) {
			return (bool)typeof(FormSheetImport).GetMethod("ImportPatientRouted",MEMBER)!.Invoke(formSheetImport,new object[] { 0L })!;
		}

		///<summary>The names of the rows the program still writes a line for.</summary>
		private static string[] GetRowsToLog(FormSheetImport formSheetImport) {
			return ((List<OpenPmsDental.UI.GridRow>)typeof(FormSheetImport).GetMethod("GetGridRowsToLog",MEMBER)!.Invoke(formSheetImport,null)!).Select(x => x.Cells[0].Text).ToArray();
		}

		private static readonly (string,string?,Type,string,string)[] _arrayRowsOfForm=new (string,string?,Type,string,string)[] { ("City",null,typeof(string),"Sampletown","Newtown"),
			("ins1GroupNum","Group Num",typeof(string),"","G100"),("ins1CarrierName","Carrier",typeof(string),"Example Dental","Example Dental"),("","Allergies",typeof(Allergy),"","Latex") };

		///<summary>Both areas on: the window's one save has everything, an unchanged row is not named, and no line is left for the program.</summary>
		[TestMethod]
		public void Window_BothAreasOn_IsOneSave_AndOneLine() {
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Patients || x==ApiArea.Clinical;
			SynchronizationContext? synchronizationContext=SynchronizationContext.Current;
			SetupListsL.ActionShowOverride=x => Assert.Fail(x);
			try {
				List<JsonObject> listBodies=_kit.Serve(ApiOperations.ImportPatientForm,Imported());
				_patient.City="Newtown";
				using FormSheetImport formSheetImport=MakeWindow(_arrayRowsOfForm);
				Assert.IsTrue(ImportRouted(formSheetImport));
				ProceduresApiKit.AssertJson("{'Source':'EForm','EFormNum':31,'Patient':{'City':'Newtown'},'OtherChanges':[{'Field':'Group Num','From':'','To':'G100'}],"
					+"'Health':{'Allergies':[{'Do':'Add','Name':'Latex','Unlisted':'Other'}]}}",listBodies.Single());
				_kit.AssertRequests("GET /patients/10","POST /patients/10/ImportForm");
				Assert.AreEqual(0,GetRowsToLog(formSheetImport).Length);
			}
			finally {
				SetupListsL.ActionShowOverride=null;
				SynchronizationContext.SetSynchronizationContext(synchronizationContext);
			}
		}

		///<summary>The chart area off: the medical history is saved by the program after the form's save, so it is in neither the request nor its line.</summary>
		[TestMethod]
		public void Window_TheChartAreaOff_TheHistoryStaysTheProgramsToSave() {
			SynchronizationContext? synchronizationContext=SynchronizationContext.Current;
			SetupListsL.ActionShowOverride=x => Assert.Fail(x);
			try {
				List<JsonObject> listBodies=_kit.Serve(ApiOperations.ImportPatientForm,Imported());
				_patient.City="Newtown";
				using FormSheetImport formSheetImport=MakeWindow(_arrayRowsOfForm);
				Assert.IsTrue(ImportRouted(formSheetImport));
				CollectionAssert.AreEquivalent(new[] { "Source","EFormNum","Patient","OtherChanges" },listBodies.Single().Select(x => x.Key).ToList());
				Assert.AreEqual(1,listBodies.Single()["OtherChanges"]!.AsArray().Count);
				CollectionAssert.AreEqual(new[] { "Allergies" },GetRowsToLog(formSheetImport));
			}
			finally {
				SetupListsL.ActionShowOverride=null;
				SynchronizationContext.SetSynchronizationContext(synchronizationContext);
			}
		}

		///<summary>Nothing of the form is entered (FormImportUnclearDbTests): the API gets the form alone, and ends its waiting.</summary>
		[TestMethod]
		public void Window_MarkedAlone_SendsNothingElse() {
			ApiRouting.FuncIsRoutedOverride=x => true;
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Security;
			SynchronizationContext? synchronizationContext=SynchronizationContext.Current;
			SetupListsL.ActionShowOverride=x => Assert.Fail(x);
			try {
				List<JsonObject> listBodies=_kit.Serve(ApiOperations.ImportPatientForm,Imported());
				using FormSheetImport formSheetImport=MakeWindow(_arrayRowsOfForm);
				Assert.IsTrue((bool)typeof(FormSheetImport).GetMethod("MarkAsImported",MEMBER)!.Invoke(formSheetImport,null)!);
				ProceduresApiKit.AssertJson("{'Source':'EForm','EFormNum':31,'IsImported':true}",listBodies.Single());
				_kit.AssertRequests("POST /patients/10/ImportForm");
			}
			finally {
				SetupListsL.ActionShowOverride=null;
				ApiRouting.FuncIsReadRoutedOverride=null;
				SynchronizationContext.SetSynchronizationContext(synchronizationContext);
			}
		}
		#endregion The import window

		[TestMethod]
		public void AutoImport_LeavesATakenEmailOut_AndSaysWhatItDid() {
			Referral referral=new Referral { ReferralNum=8,LName="Sample",FName="Cleo",MName="",Title="" };
			_kit.Serve(ApiOperations.ImportPatientForm,Imported(isEmailLeftOut:true,isReferralAttached:true));
			_patient.City="Newtown";
			_patient.Email="new@example.com";
			List<string> listNotImported=new List<string>();
			List<string> listChanges=EFormImport.ImportPatientRouted(new EForm { EFormNum=31 },_patient,_patientOld,_patientNote,_patientNoteOld,
				new List<string> { "City changed from 'Sampletown' to 'Newtown'","Email changed from 'ann@example.com' to 'new@example.com'" },referral,listNotImported);
			CollectionAssert.AreEqual(new[] { "City changed from 'Sampletown' to 'Newtown'","Referred From "+referral.GetNameFL() },listChanges);
			CollectionAssert.AreEqual(new[] { EFormImport.GetEmailNotImportedText() },listNotImported);
			Assert.AreEqual("EFormAuto",(string?)_kit.GetBody()["Source"]);
		}

		///<summary>Whoever saves the form may not see the birth date and the Social Security number, so the patient comes without them. The program ended with an error after the form was saved, and nothing of it was
		///ever imported. The form's own two go to the API, which compares them; a mask on the form says nothing.</summary>
		[TestMethod]
		[DataRow(false)]
		[DataRow(true)]
		public void AutoImport_ByAUserWhoMayNotSeeTheTwo_SendsWhatTheFormHas(bool isMaskOnForm) {
			List<JsonObject> listBodies=_kit.Serve(ApiOperations.ImportPatientForm,Imported());
			_kit.Lists.Documents["/patients/10"].Remove(nameof(Patient.Birthdate));
			_kit.Lists.Documents["/patients/10"][nameof(Patient.SSN)]="xxxxx1234";
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Patients;
			try {
				Patient patientOld=Patients.GetPat(10);
				Assert.IsTrue(!patientOld.IsBirthdateTold && patientOld.IsSsnMasked);
				Patient patient=patientOld.Copy();
				EFormField MakeField(string dbLink,string value,EnumEFormFieldType enumEFormFieldType=EnumEFormFieldType.TextField) => new EFormField { FieldType=enumEFormFieldType,DbLink=dbLink,ValueString=value,AutoImport=true };
				List<string> listChanges=EFormImport.ApplyPatientFields(new List<EFormField> { MakeField("Birthdate",isMaskOnForm ? "xx/xx/xxxx" : "10/12/1984",EnumEFormFieldType.DateField),
					MakeField("SSN",isMaskOnForm ? "xxx-xx-1234" : "000-45-1234"),MakeField("WirelessPhone","(555)555-0177") },patient,_patientNote);
				Assert.IsFalse(string.Join("\n",listChanges).Contains("1984") || string.Join("\n",listChanges).Contains("1234"),"Neither is written into a line.");
				List<string> listNotImported=new List<string>();
				EFormImport.ImportPatientRouted(new EForm { EFormNum=31 },patient,patientOld,_patientNote,_patientNoteOld,listChanges,null,listNotImported);
				Assert.AreEqual("",string.Join("\n",listNotImported));
				JsonObject jsonObjectPatient=listBodies.Single()["Patient"]!.AsObject();
				Assert.AreEqual("(555)555-0177",(string?)jsonObjectPatient["WirelessPhone"]);
				Assert.AreEqual(isMaskOnForm ? "WirelessPhone" : "Birthdate,SSN,WirelessPhone",string.Join(",",jsonObjectPatient.Select(x => x.Key).OrderBy(x => x,StringComparer.Ordinal)));
				if(!isMaskOnForm) {
					Assert.AreEqual("1984-10-12 000451234",(string?)jsonObjectPatient["Birthdate"]+" "+(string?)jsonObjectPatient["SSN"]);
				}
			}
			finally {
				ApiRouting.FuncIsReadRoutedOverride=null;
			}
		}

		[TestMethod]
		public void AutoImport_ARefusal_IsALineOfWhatWasNotImported() {
			_kit.Serve(ApiOperations.ImportPatientForm,Imported());
			_kit.Lists.RefusalNext=new FakeSetupListsApi.Refusal(409,"patient_deleted","The patient is deleted");
			_patient.City="Newtown";
			List<string> listNotImported=new List<string>();
			List<string> listChanges=EFormImport.ImportPatientRouted(new EForm { EFormNum=31 },_patient,_patientOld,_patientNote,_patientNoteOld,new List<string> { "City changed" },null,listNotImported);
			Assert.AreEqual(0,listChanges.Count);
			StringAssert.StartsWith(listNotImported.Single(),"Patient information not imported: ");
			Assert.IsFalse(_kit.ListLog.Any(x => x.Contains("Newtown")));
		}
		#endregion A filled form

		#region A masked number shown
		[TestMethod]
		public void MaskedNumber_ItsLineIsTheApis_AndARefusalKeepsItMasked() {
			_kit.Serve(ApiOperations.LogPatientFieldView,null);
			Patients.LogSsnView(10,PatientImports.FieldViewPlace.PatientEdit);
			ProceduresApiKit.AssertJson("{'Field':'SSN','Place':'PatientEdit'}",_kit.GetBody());
			Patients.LogBirthdateView(10,PatientImports.FieldViewPlace.PatientSelect);
			ProceduresApiKit.AssertJson("{'Field':'Birthdate','Place':'PatientSelect'}",_kit.GetBody());
			_kit.AssertRequests("POST /patients/10/LogFieldView","POST /patients/10/LogFieldView");
			//In Canada too: the API knows the practice's country, and what the number is called there.
			System.Globalization.CultureInfo cultureInfo=System.Globalization.CultureInfo.CurrentCulture;
			try {
				System.Globalization.CultureInfo.CurrentCulture=new System.Globalization.CultureInfo("en-CA");
				Patients.LogSsnView(10,PatientImports.FieldViewPlace.FamilyModule);
			}
			finally {
				System.Globalization.CultureInfo.CurrentCulture=cultureInfo;
			}
			ProceduresApiKit.AssertJson("{'Field':'SSN','Place':'FamilyModule'}",_kit.GetBody());
			_kit.AssertRequests("POST /patients/10/LogFieldView");
			_kit.Lists.RefusalNext=new FakeSetupListsApi.Refusal(403,"forbidden","Not authorized");
			Assert.ThrowsExactly<ApiForbiddenException>(() => Patients.LogSsnView(10,PatientImports.FieldViewPlace.ChartModule));
		}
		#endregion A masked number shown

		#region Database maintenance
		[TestMethod]
		public void Maintenance_AFixIsTheApis_WithTheProgramsLogText() {
			List<JsonObject> listBodies=_kit.Serve(ApiOperations.RunPatientsMaintenanceCheck,new JsonObject { ["Check"]="x",["Mode"]="Fix",["NumberFound"]=2,["Log"]="Fixed: 2\r\n" });
			Dictionary<string,Func<bool,DbmMode,string>> dictChecks=new Dictionary<string,Func<bool,DbmMode,string>> {
				["InsSubInvalidSubscriber"]=DatabaseMaintenances.InsSubInvalidSubscriber,["PatFieldsDeleteDuplicates"]=DatabaseMaintenances.PatFieldsDeleteDuplicates,
				["PatientBadGuarantor"]=DatabaseMaintenances.PatientBadGuarantor,["PatientBadGuarantorWithAnotherGuarantor"]=DatabaseMaintenances.PatientBadGuarantorWithAnotherGuarantor,
				["PatientDeletedWithClinicNumSet"]=DatabaseMaintenances.PatientDeletedWithClinicNumSet,["PatientInvalidGradeLevel"]=DatabaseMaintenances.PatientInvalidGradeLevel,
				["PatientInvalidSuperFamilyHead"]=DatabaseMaintenances.PatientInvalidSuperFamilyHead,["PatientPriProvMissing"]=DatabaseMaintenances.PatientPriProvMissing,
				["PatientUnDeleteWithBalance"]=DatabaseMaintenances.PatientUnDeleteWithBalance,["PhoneNumbersWithEmptyDigits"]=DatabaseMaintenances.PhoneNumbersWithEmptyDigits,
				["RefAttachDeleteWithInvalidReferral"]=DatabaseMaintenances.RefAttachDeleteWithInvalidReferral,["RefAttachesWithDuplicateOrder"]=DatabaseMaintenances.RefAttachesWithDuplicateOrder,
			};
			foreach(KeyValuePair<string,Func<bool,DbmMode,string>> keyValuePair in dictChecks) {
				Assert.AreEqual("Fixed: 2\r\n",keyValuePair.Value(true,DbmMode.Fix),keyValuePair.Key);
			}
			CollectionAssert.AreEqual(dictChecks.Keys.Select(x => x+" Fix true").ToArray(),listBodies.Select(x => x["Check"]+" "+x["Mode"]+" "+x["Verbose"]).ToArray());
			listBodies.Clear();
			DatabaseMaintenances.PatientMissing();
			DatabaseMaintenances.ClaimPaymentCheckAmt(false,DbmMode.Breakdown);
			ProceduresApiKit.AssertJson("{'Check':'PatientMissing','Mode':'Fix'}",listBodies[0]);
			ProceduresApiKit.AssertJson("{'Check':'ClaimPaymentCheckAmt','Mode':'Breakdown'}",listBodies[1]);
		}

		[TestMethod]
		public void Maintenance_ARefusalIsALineOfTheResult_AndACheckReadsAsBefore() {
			_kit.Lists.RefusalNext=new FakeSetupListsApi.Refusal(422,"no_billing_type","The practice has no billing type");
			_kit.Serve(ApiOperations.RunPatientsMaintenanceCheck,null);
			Assert.AreEqual("PatientMissing: not fixed: The practice has no billing type\r\n",DatabaseMaintenances.PatientMissing());
			foreach(DbmMode dbmMode in new[] { DbmMode.Check,DbmMode.Breakdown }) {
				Assert.IsFalse(PatientImports.IsMaintenanceRouted(dbmMode),"It only reads.");
			}
			ApiRouting.FuncIsRoutedOverride=x => false;
			Assert.IsFalse(PatientImports.IsMaintenanceRouted(DbmMode.Fix));
		}
		#endregion Database maintenance
	}
}
